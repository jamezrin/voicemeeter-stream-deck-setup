
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

internal static class Program
{
    internal static readonly string Folder = AppDomain.CurrentDomain.BaseDirectory;
    internal static readonly string VolumePath = Path.Combine(Folder, "BroadcastVolume.txt");
    private const string Instance = @"Local\VoicemeeterGamingDucking-";
    private const double MinMusicLevel = -60, MaxMusicLevel = 12;
    internal static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

    [STAThread]
    private static void Main(string[] args)
    {
        try
        {
            if (args.Length != 0)
            {
                if (args.Length != 1) throw new ArgumentException("Expected one switch.");
                switch (args[0])
                {
                    case "--stop":
                        EventWaitHandle existing;
                        if (EventWaitHandle.TryOpenExisting(Instance + "Stop", out existing))
                            using (existing) existing.Set();
                        return;
                    case "--volume-up": AdjustVolume(2); return;
                    case "--volume-down": AdjustVolume(-2); return;
                    default: throw new ArgumentException("Unknown switch: " + args[0]);
                }
            }

            bool ownsMutex;
            using (var mutex = new Mutex(true, Instance + "Run", out ownsMutex))
            {
                if (!ownsMutex) return;
                using (var stop = new EventWaitHandle(false, EventResetMode.ManualReset, Instance + "Stop"))
                using (var bridge = new DuckingBridge(stop, new Settings(Path.Combine(Folder, "Ducking.ini"))))
                    Application.Run(bridge);
            }
        }
        catch (Exception ex) { Log(ex.GetType().Name + ": " + ex.Message); }
    }

    internal static void AdjustVolume(int delta)
    {
        using (var mutex = new Mutex(false, Instance + "Volume"))
        {
            try { mutex.WaitOne(); }
            catch (AbandonedMutexException) { }
            try
            {
                var volume = Math.Max(MinMusicLevel, Math.Min(MaxMusicLevel, ReadVolume() + delta));
                var temp = VolumePath + ".tmp";
                File.WriteAllText(temp, volume.ToString("0.#", Culture) + Environment.NewLine);
                File.Replace(temp, VolumePath, null);
                Log("Normal broadcast level set to " + volume.ToString(Culture) + " dB.");
            }
            finally { mutex.ReleaseMutex(); }
        }
    }

    internal static double ReadVolume()
    {
        double value;
        if (!Double.TryParse(File.ReadAllText(VolumePath).Trim(), NumberStyles.Float, Culture, out value)
            || Double.IsNaN(value) || value < MinMusicLevel || value > MaxMusicLevel)
            throw new FormatException("BroadcastVolume.txt must contain one dB value from -60 to +12.");
        return value;
    }

    internal static void Log(string message)
    {
        try
        {
            var path = Path.Combine(Folder, "Ducking.log");
            if (File.Exists(path) && new FileInfo(path).Length > 262144)
                File.WriteAllText(path, String.Empty);
            File.AppendAllText(path, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", Culture)
                + " " + message + Environment.NewLine);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}

internal sealed class Settings
{
    internal readonly DuckEnvelope Envelope;

    internal Settings(string path)
    {
        var entries = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in File.ReadAllLines(path))
        {
            var text = line.Trim();
            if (text.Length == 0 || text.StartsWith("#")) continue;
            var pair = text.Split(new[]{'='}, 2);
            if (pair.Length != 2) throw new FormatException("Invalid setting: " + text);
            entries.Add(pair[0].Trim(), pair[1].Trim());
        }
        var thresholdIn = Get(entries, "ThresholdInDb", -75, 0);
        var thresholdOut = Get(entries, "ThresholdOutDb", -80, 0);
        if (thresholdOut > thresholdIn) throw new FormatException("ThresholdOutDb must be at or below ThresholdInDb.");
        Envelope = new DuckEnvelope(thresholdIn, thresholdOut,
            Get(entries, "AttackMs", 25, 3000), Get(entries, "HoldMs", 0, 10000),
            Get(entries, "ReleaseMs", 25, 10000), Get(entries, "DepthDb", 0, 40));
    }

    private static double Get(Dictionary<string, string> entries, string key, double min, double max)
    {
        string str;
        double value;
        if (!entries.TryGetValue(key, out str) || !Double.TryParse(str, NumberStyles.Float, Program.Culture, out value)
            || Double.IsNaN(value) || value < min || value > max)
            throw new FormatException(key + " is missing or out of range.");
        return value;
    }
}

internal sealed class DuckingBridge : ApplicationContext
{
    private const string Layer = "Strip[6].GainLayer[6]";
    private const string Broadcast = "Strip[6].B2";
    private const int DuckButton = 0;
    private const int BroadcastButton = 1;
    private const int DefaultButtonState = 0;
    private const int DisplayOnly = 2;
    private const int Potato = 3;
    private const int PostMute = 2;
    private const string Microphone = DeviceNames.Microphone;
    private readonly DuckEnvelope envelope;
    private readonly EventWaitHandle stop;
    private readonly System.Windows.Forms.Timer timer;
    private readonly EndSessionWindow endSession;
    private readonly Stopwatch time = Stopwatch.StartNew();
    private double normal = -12;
    private long nextVolumeRead, nextDeviceRead;
    private readonly int sessionId;
    private readonly string pushToTalkTarget = GamePushToTalk.ReadTarget();
    private int mixerPid;
    private int pushToTalkPid;
    private long nextGameRead;
    private bool managesGameMic;
    private bool connected, rightSetup, volumeError;
    private float? previousUp, previousDown;
    private string lastError;

    internal DuckingBridge(EventWaitHandle stop, Settings settings)
    {
        this.stop = stop;
        using (var process = Process.GetCurrentProcess()) sessionId = process.SessionId;
        envelope = settings.Envelope;
        endSession = new EndSessionWindow(Restore);
        timer = new System.Windows.Forms.Timer { Interval = 60 };
        timer.Tick += Tick;
        timer.Start();
    }

    private void Tick(object sender, EventArgs e)
    {
        if (stop.WaitOne(0))
        {
            ExitThread();
            return;
        }

        long now = time.ElapsedMilliseconds;
        ReadVolume(now);
        try
        {
            if (!connected && !Connect())
            {
                timer.Interval = 900;
                return;
            }

            RefreshParameters();
            if (now >= nextDeviceRead)
            {
                ValidateDevice();
                nextDeviceRead = now + 900;
            }
            if (!rightSetup)
            {
                timer.Interval = 500;
                return;
            }

            UpdatePushToTalk(now);
            bool broadcasting = Read(Broadcast) > 0;
            bool enabled = ReadControls(now);
            bool active = broadcasting && enabled;
            bool muted = active && (Read("Strip[0].Mute") > 0 ||
                (Read("Strip[0].B2") == 0 && Read("Strip[1].B2") == 0));
            double level = active && !muted ? MeterDb() : -120;
            double value = envelope.Step(now, normal, broadcasting, enabled, muted, level);
            WriteLayerWhenChanged(value);
            lastError = null;
            timer.Interval = active || managesGameMic ? 20 : 100;
        }
        catch (InvalidOperationException ex)
        {
            if (lastError != ex.Message) Program.Log(ex.Message);
            lastError = ex.Message;
            if (managesGameMic)
                Native.VBVMR_SetParameters(GamePushToTalk.VoiceSends(false, false));
            Disconnect();
            timer.Interval = 650;
        }
    }

    private void UpdatePushToTalk(long now)
    {
        if (pushToTalkTarget.Length == 0) return;
        bool global = pushToTalkTarget == GamePushToTalk.GlobalTarget;
        if (!global && now >= nextGameRead)
        {
            pushToTalkPid = GamePushToTalk.FindTarget(pushToTalkTarget, sessionId);
            nextGameRead = now + 250;
        }
        bool targetActive = global || pushToTalkPid != 0;
        if (!targetActive && !managesGameMic) return;

        var mode = targetActive ? GamePushToTalk.ReadMode() : GameMicMode.Disabled;
        bool held = mode == GameMicMode.PushToTalk
            && (global || GamePushToTalk.GameHasInputFocus(pushToTalkPid)) && GamePushToTalk.KeyHeld();
        bool enabled = GamePushToTalk.ShouldOpen(mode, held, Read("Strip[0].Mute") == 0);
        bool effects = enabled && Read("Strip[1].B1") > 0;
        bool rawOpen = Read(GamePushToTalk.RawSend) > 0;
        bool effectsOpen = Read(GamePushToTalk.EffectSend) > 0;
        if (rawOpen != (enabled && !effects) || effectsOpen != (enabled && effects))
            Require(Native.VBVMR_SetParameters(GamePushToTalk.VoiceSends(effects, enabled)), "update game mic mode");
        managesGameMic = targetActive;
    }

    private bool ReadControls(long now)
    {
        float disabled, up, down;
        if (Native.VBVMR_MacroButton_IsDirty() < 0 ||
            Native.VBVMR_MacroButton_GetStatus(DuckButton, out disabled, DefaultButtonState) != 0 ||
            Native.VBVMR_MacroButton_GetStatus(10, out up, DefaultButtonState) != 0 ||
            Native.VBVMR_MacroButton_GetStatus(11, out down, DefaultButtonState) != 0)
        {
            previousUp = previousDown = null;
            return false;
        }
        int delta = 0;
        if (previousUp.HasValue && previousUp.Value != up) delta += 2;
        if (previousDown.HasValue && previousDown.Value != down) delta -= 2;
        previousUp = up;
        previousDown = down;
        if (delta != 0)
        {
            try { Program.AdjustVolume(delta); }
            catch (Exception ex)
            {
                if (!(ex is IOException || ex is UnauthorizedAccessException || ex is FormatException)) throw;
                Program.Log("Could not change the broadcast volume: " + ex.Message);
            }
            nextVolumeRead = 0;
            ReadVolume(now);
        }
        return disabled == 0;
    }

    private bool Connect()
    {
        int result = Native.VBVMR_Login();
        if (result != 0)
        {
            if (result == 1) Native.VBVMR_Logout();
            return false;
        }
        connected = true;
        RefreshParameters();
        ValidateDevice();
        return true;
    }

    private void ValidateDevice()
    {
        int type;
        if (Native.VBVMR_GetVoicemeeterType(out type) != 0)
            throw new InvalidOperationException("Waiting for Voicemeeter.");
        var device = new StringBuilder(1024);
        rightSetup = type == Potato && Native.VBVMR_GetParameterStringW("Strip[0].Device.Name", device) == 0
            && String.Equals(device.ToString(), Microphone, StringComparison.OrdinalIgnoreCase);
        if (!rightSetup) return;

        int currentPid = 0;
        foreach (var process in Process.GetProcessesByName("voicemeeter8x64"))
        {
            using (process)
                if (process.SessionId == sessionId)
                    currentPid = process.Id;
        }
        if (currentPid != 0 && currentPid != mixerPid)
        {
            // Potato saves live routes on exit. Force the music send off for each new mixer process.
            Require(Native.VBVMR_SetParameterFloat(Broadcast, 0), "reset AUX broadcast at startup");
            Native.VBVMR_MacroButton_SetStatus(BroadcastButton, 0, DisplayOnly);
            mixerPid = currentPid;
            envelope.Step(time.ElapsedMilliseconds, normal, false, false, true, -120);
            Program.Log("Attached to Potato " + mixerPid + "; AUX broadcast initialized off.");
        }
    }

    private void ReadVolume(long now)
    {
        if (now < nextVolumeRead) return;
        nextVolumeRead = now + 450;
        try { normal = Program.ReadVolume(); volumeError = false; }
        catch (Exception ex)
        {
            if (!(ex is IOException || ex is UnauthorizedAccessException || ex is FormatException)) throw;
            if (!volumeError) Program.Log("Using last valid broadcast volume: " + ex.Message);
            volumeError = true;
        }
    }

    private static double MeterDb()
    {
        float left, right;
        Require(Native.VBVMR_GetLevel(PostMute, 0, out left), "read FIFINE left meter");
        Require(Native.VBVMR_GetLevel(PostMute, 1, out right), "read FIFINE right meter");
        return 20 * Math.Log10(Math.Max(0.000001, Math.Max(left, right)));
    }

    private static void WriteLayerWhenChanged(double normalOrDucked)
    {
        var gain = (float)Math.Round(normalOrDucked, 1);
        if (Math.Abs(Read(Layer) - gain) >= 0.049f)
            Require(Native.VBVMR_SetParameterFloat(Layer, gain), "write AUX-to-B2 layer");
    }

    private static float Read(string name)
    {
        float value;
        Require(Native.VBVMR_GetParameterFloat(name, out value), "read " + name);
        return value;
    }

    private static void RefreshParameters()
    {
        int result = Native.VBVMR_IsParametersDirty();
        if (result < 0) Require(result, "synchronize with Voicemeeter");
    }

    private static void Require(int status, string action)
    {
        if (status != 0)
            throw new InvalidOperationException("Could not " + action + " (Remote API " + status + ").");
    }

    private void Restore()
    {
        if (connected && rightSetup)
        {
            if (managesGameMic)
                Native.VBVMR_SetParameters(GamePushToTalk.VoiceSends(false, false));
            Native.VBVMR_SetParameterFloat(Layer, (float)normal);
            Program.Log("Restored normal AUX-to-B2 gain on shutdown.");
        }
    }

    private void Disconnect()
    {
        if (connected) Native.VBVMR_Logout();
        connected = rightSetup = false;
        nextDeviceRead = 0;
    }

    protected override void ExitThreadCore()
    {
        timer.Stop();
        Restore();
        Disconnect();
        base.ExitThreadCore();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            timer.Dispose();
            endSession.DestroyHandle();
            Disconnect();
        }
        base.Dispose(disposing);
    }

    private sealed class EndSessionWindow : NativeWindow
    {
        private readonly Action restore;
        internal EndSessionWindow(Action restore)
        {
            this.restore = restore;
            CreateHandle(new CreateParams());
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == 0x0011) // WM_QUERYENDSESSION
            {
                restore();
                message.Result = new IntPtr(1);
                return;
            }
            base.WndProc(ref message);
        }
    }
}

internal static class Native
{
    private const string Dll = @"C:\Program Files (x86)\VB\Voicemeeter\VoicemeeterRemote64.dll";
    [DllImport(Dll)] internal static extern int VBVMR_Login();
    [DllImport(Dll)] internal static extern int VBVMR_Logout();
    [DllImport(Dll)] internal static extern int VBVMR_GetVoicemeeterType(out int type);
    [DllImport(Dll)] internal static extern int VBVMR_IsParametersDirty();
    [DllImport(Dll, CharSet = CharSet.Ansi)] internal static extern int VBVMR_GetParameterFloat(string name, out float value);
    [DllImport(Dll, CharSet = CharSet.Ansi)] internal static extern int VBVMR_SetParameterFloat(string name, float value);
    [DllImport(Dll, CharSet = CharSet.Ansi)] internal static extern int VBVMR_SetParameters(string script);
    [DllImport(Dll, CharSet = CharSet.Unicode, ExactSpelling = true)]
    internal static extern int VBVMR_GetParameterStringW([MarshalAs(UnmanagedType.LPStr)] string name, StringBuilder value);
    [DllImport(Dll)] internal static extern int VBVMR_GetLevel(int mode, int channel, out float value);
    [DllImport(Dll)] internal static extern int VBVMR_MacroButton_IsDirty();
    [DllImport(Dll)] internal static extern int VBVMR_MacroButton_GetStatus(int index, out float value, int mode);
    [DllImport(Dll)] internal static extern int VBVMR_MacroButton_SetStatus(int index, float value, int mode);
}
