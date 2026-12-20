
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.WebSockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

internal static class DeskAudio
{
    private static readonly JavaScriptSerializer Json = new JavaScriptSerializer();
    private const string Prefix = "io.github.jamezrin.voicemeeterdesk.";
    private static readonly Dictionary<string, string> Images = new Dictionary<string, string>();
    private static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;

    private sealed class Key
    {
        internal readonly string Action;
        internal string Image;
        internal long PressedAt = -1;
        internal Key(string action) { Action = action; }
    }

    private static int Main(string[] args)
    {
        try
        {
            if (args.Length == 1 && args[0] == "--check")
            {
                using (var vm = new Mixer())
                {
                    if (!vm.Refresh()) return 2;
                    Console.WriteLine(Json.Serialize(vm.Status()));
                }
                return 0;
            }

            var options = new Dictionary<string, string>();
            for (int i = 0; i + 1 < args.Length; i += 2)
                options[args[i]] = args[i + 1];
            int port = Int32.Parse(options["-port"]);
            using (var socket = new ClientWebSocket())
            using (var vm = new Mixer())
            {
                using (var timeout = new CancellationTokenSource(5000))
                    socket.ConnectAsync(new Uri("ws://127.0.0.1:" + port), timeout.Token).GetAwaiter().GetResult();
                Send(socket, new { @event = options["-registerEvent"], uuid = options["-pluginUUID"] });
                Run(socket, vm);
            }
            return 0;
        }
        catch (Exception ex)
        {
            File.AppendAllText(Path.Combine(Root, "DeskAudio.log"),
                DateTime.Now.ToString("s") + " " + ex.GetBaseException().Message + Environment.NewLine);
            return 1;
        }
    }

    private static void Run(ClientWebSocket socket, Mixer vm)
    {
        var keys = new Dictionary<string, Key>();
        var timer = Stopwatch.StartNew();
        long nextRefresh = 0;
        Task<string> receive = Receive(socket);
        while (socket.State == WebSocketState.Open)
        {
            if (receive.Wait(150))
            {
                string raw = receive.Result;
                if (raw == null) return;
                receive = Receive(socket);
                var message = Json.Deserialize<Dictionary<string, object>>(raw);
                string name = Field(message, "event");
                string context = Field(message, "context");
                string action = Field(message, "action");
                if (context == null || action == null || !action.StartsWith(Prefix, StringComparison.Ordinal)) continue;
                action = action.Substring(Prefix.Length);
                Key key;
                switch (name)
                {
                    case "willAppear":
                        if (action != "voicemod-clean") keys[context] = new Key(action);
                        nextRefresh = 0;
                        break;
                    case "willDisappear":
                        keys.Remove(context);
                        break;
                    case "keyDown":
                        if (keys.TryGetValue(context, out key))
                            key.PressedAt = timer.ElapsedMilliseconds;
                        break;
                    case "keyUp":
                        if (action == "voicemod-clean")
                        {
                            if (!vm.Perform(action)) Send(socket, new { @event = "showAlert", context = context });
                            nextRefresh = 0;
                            break;
                        }
                        if (!keys.TryGetValue(context, out key) || key.PressedAt < 0) break;
                        long held = timer.ElapsedMilliseconds - key.PressedAt;
                        key.PressedAt = -1;
                        if (action == "restart" && held < 750) break;
                        bool ok = vm.Perform(action);
                        if (!ok || action == "restart" || IsMusicLevelKey(action))
                            Send(socket, new { @event = ok ? "showOk" : "showAlert", context = context });
                        nextRefresh = 0;
                        break;
                }
            }

            if (keys.Count == 0 || timer.ElapsedMilliseconds < nextRefresh) continue;
            nextRefresh = timer.ElapsedMilliseconds + 250;
            bool chooser = keys.Values.Any(key => key.Action == "output-select");
            bool ready = vm.Refresh();
            if (ready) vm.RestoreCleanVoiceIfUnavailable();
            var status = ready ? vm.Status(chooser || keys.Values.Any(key => key.Action == "airpods")) :
                new Dictionary<string, bool>();
            string choice = ready && chooser ? vm.BrowseOutput(0) : null;
            string duckingImage = keys.Values.Any(key => key.Action == "ducking")
                ? (ready ? vm.DuckingImage(timer.ElapsedMilliseconds) : "ducking-offline") : null;
            double? musicLevel = ready && keys.Values.Any(key => IsMusicLevelKey(key.Action) && !IsMonitorMusicKey(key.Action))
                ? vm.MusicLevel() : null;
            double? monitorLevel = ready && keys.Values.Any(key => IsMonitorMusicKey(key.Action))
                ? vm.MonitorMusicLevel() : null;
            foreach (var pair in keys)
            {
                var key = pair.Value;
                if (key.Action == "output-select")
                {
                    bool selected = choice != null && ready && vm.OutputSelected(choice);
                    string signature = choice + "|" + selected;
                    if (key.Image != signature)
                    {
                        key.Image = signature;
                        string picture = choice == null ? LoadImage("output-select") : PickerImage(choice, selected);
                        Send(socket, new { @event = "setImage", context = pair.Key, payload = new { image = picture } });
                    }
                    continue;
                }
                if (IsMusicLevelKey(key.Action))
                {
                    bool monitor = IsMonitorMusicKey(key.Action);
                    bool raise = key.Action.EndsWith("-up", StringComparison.Ordinal);
                    string level = MusicLevelLabel(monitor ? monitorLevel : musicLevel, raise);
                    if (key.Image != level)
                    {
                        key.Image = level;
                        using (var buffer = new MemoryStream())
                        {
                            DeskArt.Render(buffer, raise ? "note-plus" : "note-minus",
                                monitor ? "MY MUSIC" : "GAME LEVEL", level, monitor ? "#CBB6FF" : "#75E8DF", false);
                            string picture = "data:image/png;base64," + Convert.ToBase64String(buffer.ToArray());
                            Send(socket, new { @event = "setImage", context = pair.Key, payload = new { image = picture } });
                        }
                    }
                    continue;
                }
                bool pttReady;
                if (key.Action == "game-mic" && status.TryGetValue("game-ptt-ready", out pttReady))
                {
                    bool ptt = status["game-mic-push-to-talk"];
                    bool alwaysOpen = status["game-mic-always-open"];
                    bool available = pttReady && status["mic"] && (ptt || alwaysOpen);
                    bool live = available && status.ContainsKey("game-mic") && status["game-mic"];
                    string label = !pttReady ? "UNAVAILABLE"
                        : alwaysOpen ? "ALWAYS OPEN" : ptt ? (live ? "TALKING" : "HOLD V") : "DISABLED";
                    string signature = label + "|" + available + "|" + live;
                    if (key.Image != signature)
                    {
                        key.Image = signature;
                        using (var buffer = new MemoryStream())
                        {
                            DeskArt.Render(buffer, available ? "mic" : "mic-off",
                                "GAME MIC", label, available ? "#75E8DF" : "#FA8490", live);
                            string picture = "data:image/png;base64," + Convert.ToBase64String(buffer.ToArray());
                            Send(socket, new { @event = "setImage", context = pair.Key, payload = new { image = picture } });
                        }
                    }
                    continue;
                }
                string image = key.Action;
                bool active;
                if (key.Action == "ducking")
                    image = duckingImage;
                else if (key.Action == "game-mic" && status.TryGetValue(key.Action, out active) && active &&
                    status.TryGetValue("mic", out active) && !active)
                    image = "game-mic-all-muted";
                else if (status.TryGetValue(key.Action, out active))
                    image = key.Action + (active ? "-on" : "");
                else if (key.Action != "restart" && key.Action != "output-prev" && key.Action != "output-next")
                    image = key.Action + "-offline";
                if (key.Image == image) continue;
                key.Image = image;
                Send(socket, new { @event = "setImage", context = pair.Key, payload = new { image = LoadImage(image) } });
            }
        }
    }

    private static bool IsMusicLevelKey(string action)
    {
        return action == "music-down" || action == "music-up" || IsMonitorMusicKey(action);
    }

    private static bool IsMonitorMusicKey(string action)
    {
        return action == "monitor-music-down" || action == "monitor-music-up";
    }

    private static string MusicLevelLabel(double? level, bool raise)
    {
        if (!level.HasValue) return "UNAVAILABLE";
        string value = level.Value.ToString("+0.#;-0.#;0", CultureInfo.InvariantCulture).Replace("-", "\u2212") + " dB";
        if (raise && level.Value == Mixer.MaxMusicLevel) return value + " MAX";
        if (!raise && level.Value == Mixer.MinMusicLevel) return value + " MIN";
        return value;
    }

    private static string Field(Dictionary<string, object> value, string key)
    {
        object item;
        return value.TryGetValue(key, out item) ? item as string : null;
    }

    private static string LoadImage(string name)
    {
        string encoded;
        if (Images.TryGetValue(name, out encoded)) return encoded;
        encoded = "data:image/png;base64," +
            Convert.ToBase64String(File.ReadAllBytes(Path.Combine(Root, "icons", name + ".png")));
        Images.Add(name, encoded);
        return encoded;
    }

    private static string PickerImage(string name, bool selected)
    {
        using (var buffer = new MemoryStream())
        {
            DeskArt.Render(buffer, "sound", OutputChoices.ShortLabel(name),
                selected ? "SELECTED" : "TAP TO SWITCH", "#75E8DF", selected);
            return "data:image/png;base64," + Convert.ToBase64String(buffer.ToArray());
        }
    }

    private static void Send(ClientWebSocket socket, object message)
    {
        var bytes = Encoding.UTF8.GetBytes(Json.Serialize(message));
        socket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true,
            CancellationToken.None).GetAwaiter().GetResult();
    }

    private static async Task<string> Receive(ClientWebSocket socket)
    {
        var buffer = new byte[8192];
        using (var body = new MemoryStream())
        {
            WebSocketReceiveResult result;
            do
            {
                result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None);
                if (result.MessageType == WebSocketMessageType.Close) return null;
                body.Write(buffer, 0, result.Count);
                if (body.Length > 1024 * 1024) throw new InvalidDataException("Stream Deck message is too large.");
            } while (!result.EndOfMessage);
            return Encoding.UTF8.GetString(body.ToArray());
        }
    }
}

internal sealed class Mixer : IDisposable
{
    private const string Dll = @"C:\Program Files (x86)\VB\Voicemeeter\VoicemeeterRemote64.dll";
    private const string Phone = DeviceNames.Headset;
    private const string Speakers = DeviceNames.Speakers;
    private const string Mic = DeviceNames.Microphone;
    // A1 only drives the engine's timing: a muted, wired clock device, or empty for the internal clock.
    // The listening device is on A2.
    private const string ClockBus = "Bus[0]", ListenBus = "Bus[1]";
    private const string Clock = DeviceNames.ClockDevice;
    private const string Output = ListenBus + ".Device.Name", MicDevice = "Strip[0].Device.Name";
    private const string Music = "Strip[6].B2", Muted = "Strip[0].Mute";
    private const string MusicGainLayer = "Strip[6].GainLayer[6]";
    private const string MonitorMusicGain = "Strip[6].GainLayer[1]";
    internal const double MinMusicLevel = -60, MaxMusicLevel = 12;
    private const int PostMute = 2, AuxLeft = 18, AuxRight = 19;
    private const float MusicSignalFloor = 0.00056f; // About -65 dBFS.
    private const string VoicemodDevice = "Strip[1].Device.Name";
    private const string VoicemodMic = DeviceNames.VoicemodMicrophone;
    private const string RawGameSend = GamePushToTalk.RawSend, FxGameSend = GamePushToTalk.EffectSend;
    private const int Potato = 3, Wdm = 3, DuckButton = 0, MusicButton = 1, DisplayOnly = 2;
    private static readonly string Helper = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Voicemeeter Gaming Ducking", "GamingDucking.exe");
    private static readonly string MusicVolumeFile = Path.Combine(Path.GetDirectoryName(Helper), "BroadcastVolume.txt");
    private bool connected;
    private DateTime retry, nextScan;
    private List<string> availableOutputs = new List<string>();
    private string browsedOutput;
    private long lastMusicSignal = -1;
    private readonly string pushToTalkTarget = GamePushToTalk.ReadTarget();

    internal bool Refresh()
    {
        if (!connected)
        {
            if (DateTime.UtcNow < retry) return false;
            retry = DateTime.UtcNow.AddSeconds(1);
            int ret = VBVMR_Login();
            if (ret == 1) VBVMR_Logout();
            if (ret != 0) return false;
            connected = true;
        }

        int type;
        if (VBVMR_IsParametersDirty() >= 0 &&
            VBVMR_GetVoicemeeterType(out type) == 0 && type == Potato)
            return true;
        Dispose();
        return false;
    }

    internal Dictionary<string, bool> Status(bool listOutputs = false)
    {
        var states = new Dictionary<string, bool>();
        float value;
        if (Same(Device(MicDevice), Mic) && VBVMR_GetParameterFloat(Muted, out value) == 0)
        {
            states["mic"] = value == 0;
            bool gameMicLive;
            if (TryGameVoice(out gameMicLive)) states["game-mic"] = gameMicLive;
            if (PushToTalkActive())
            {
                bool helperReady = IsRunning("GamingDucking");
                states["game-ptt-ready"] = helperReady;
                var mode = GamePushToTalk.ReadMode();
                states["game-mic-push-to-talk"] = mode == GameMicMode.PushToTalk;
                states["game-mic-always-open"] = mode == GameMicMode.AlwaysOpen;
                if (!helperReady && gameMicLive)
                    VBVMR_SetParameters(GamePushToTalk.VoiceSends(false, false));
            }
        }
        if (VBVMR_GetParameterFloat(Music, out value) == 0)
            states["game-music"] = value > 0;
        if (IsRunning("GamingDucking") && IsRunning("VoicemeeterMacroButtons") && Button(DuckButton, out value))
            states["ducking"] = value == 0;
        if (VoicemodReady())
            states["voicemod-route"] = ProcessedVoiceActive();
        string device = Device(Output);
        if (!String.IsNullOrEmpty(device))
        {
            states["headset"] = Same(device, Phone);
            states["speakers"] = Same(device, Speakers);
        }
        if (listOutputs)
        {
            var choices = AvailableOutputs(false);
            AddOutputState(states, choices, device, "airpods");
            foreach (string key in OutputChoices.Fixed.Keys)
                AddOutputState(states, choices, device, key);
        }
        return states;
    }

    internal string DuckingImage(long now)
    {
        float broadcast, bypass;
        if (VBVMR_GetParameterFloat(Music, out broadcast) != 0) return "ducking-offline";
        if (broadcast <= 0)
        {
            lastMusicSignal = -1;
            return DuckingImageFor(false, false, false, false);
        }
        bool gameMicLive;
        if (!TryGameVoice(out gameMicLive)) return "ducking-offline";
        if (!gameMicLive) return "ducking-game-mic-off";
        if (!IsRunning("GamingDucking") || !IsRunning("VoicemeeterMacroButtons") || !Button(DuckButton, out bypass))
            return "ducking-offline";
        if (bypass != 0) return DuckingImageFor(true, false, false, false);

        float left, right, appliedGain;
        if (VBVMR_GetLevel(PostMute, AuxLeft, out left) != 0 || VBVMR_GetLevel(PostMute, AuxRight, out right) != 0)
            return "ducking-offline";
        if (Math.Max(left, right) >= MusicSignalFloor) lastMusicSignal = now;
        bool hasMusic = lastMusicSignal >= 0 && now - lastMusicSignal <= 1200;
        if (!hasMusic) return DuckingImageFor(true, true, false, false);
        double normalGain;
        if (VBVMR_GetParameterFloat(MusicGainLayer, out appliedGain) != 0 || !ReadMusicVolume(out normalGain))
            return "ducking-offline";
        return DuckingImageFor(true, true, true, appliedGain < normalGain - 0.5);
    }

    private static string DuckingImageFor(bool broadcasting, bool enabled, bool hasMusic, bool reduced)
    {
        if (!broadcasting) return "ducking-music-off";
        if (!enabled) return "ducking";
        if (!hasMusic) return "ducking-wait";
        return reduced ? "ducking-active" : "ducking-on";
    }

    private static bool ReadMusicVolume(out double gain)
    {
        gain = 0;
        try
        {
            return Double.TryParse(File.ReadAllText(MusicVolumeFile).Trim(), NumberStyles.Float,
                CultureInfo.InvariantCulture, out gain) && gain >= MinMusicLevel && gain <= MaxMusicLevel;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    internal double? MusicLevel()
    {
        double value;
        if (IsRunning("GamingDucking") && ReadMusicVolume(out value)) return value;
        return null;
    }

    internal double? MonitorMusicLevel()
    {
        float value;
        if (VBVMR_GetParameterFloat(MonitorMusicGain, out value) == 0) return value;
        return null;
    }

    internal bool Perform(string action)
    {
        if (!Refresh()) return false;
        float value;
        switch (action)
        {
            case "mic":
                return Same(Device(MicDevice), Mic) && VBVMR_GetParameterFloat(Muted, out value) == 0
                    && VBVMR_SetParameterFloat(Muted, value > 0 ? 0 : 1) == 0;
            case "game-mic":
                if (!Same(Device(MicDevice), Mic)) return false;
                if (PushToTalkActive())
                {
                    if (!IsRunning("GamingDucking")) return false;
                    try { GamePushToTalk.SetMode(GamePushToTalk.NextMode(GamePushToTalk.ReadMode())); }
                    catch (IOException) { return false; }
                    catch (UnauthorizedAccessException) { return false; }
                    return true;
                }
                bool gameMicLive;
                return TryGameVoice(out gameMicLive)
                    && VBVMR_SetParameters(GamePushToTalk.VoiceSends(ProcessedVoiceActive(), !gameMicLive)) == 0;
            case "game-music":
                if (VBVMR_GetParameterFloat(Music, out value) != 0) return false;
                float next = value > 0 ? 0 : 1;
                if (VBVMR_SetParameterFloat(Music, next) != 0) return false;
                VBVMR_MacroButton_SetStatus(MusicButton, next, DisplayOnly);
                return true;
            case "ducking":
                return IsRunning("GamingDucking") && IsRunning("VoicemeeterMacroButtons") && Button(DuckButton, out value)
                    && VBVMR_MacroButton_SetStatus(DuckButton, value > 0 ? 0 : 1, 0) == 0;
            case "voicemod-route":
                if (!Same(Device(MicDevice), Mic)) return false;
                if (ProcessedVoiceActive()) return ChangeVoiceRoute(false);
                return VoicemodReady() && ChangeVoiceRoute(true);
            case "voicemod-clean":
                return Same(Device(MicDevice), Mic) && VoicemodStripConfigured()
                    && ChangeVoiceRoute(false);
            case "headset": return ChooseOutput(Phone);
            case "speakers": return ChooseOutput(Speakers);
            case "music-down": return ChangeVolume("--volume-down");
            case "music-up": return ChangeVolume("--volume-up");
            case "monitor-music-down": return VBVMR_SetParameters(MonitorMusicGain + " -= 2;") == 0;
            case "monitor-music-up": return VBVMR_SetParameters(MonitorMusicGain + " += 2;") == 0;
            case "restart": return VBVMR_SetParameterFloat("Command.Restart", 1) == 0;
            case "output-prev": return BrowseOutput(-1) != null;
            case "output-next": return BrowseOutput(1) != null;
            case "output-select":
                string choice = browsedOutput;
                return choice != null && AvailableOutputs(true).Contains(choice) && ChooseOutput(choice);
            default:
                if (action != "airpods" && !OutputChoices.Fixed.ContainsKey(action)) return false;
                string output = OutputChoices.Pinned(action, AvailableOutputs(true));
                return output != null && ChooseOutput(output);
        }
    }

    private static void AddOutputState(Dictionary<string, bool> states, List<string> available, string current, string key)
    {
        string device = OutputChoices.Pinned(key, available);
        if (device != null) states[key] = OutputChoices.Same(current, device);
    }

    internal void RestoreCleanVoiceIfUnavailable()
    {
        if (Same(Device(MicDevice), Mic) && ProcessedVoiceActive() && !VoicemodReady())
            ChangeVoiceRoute(false);
    }

    private static bool TryGameVoice(out bool enabled)
    {
        enabled = false;
        float raw, fx;
        if (VBVMR_GetParameterFloat(RawGameSend, out raw) != 0 ||
            VBVMR_GetParameterFloat(FxGameSend, out fx) != 0) return false;
        enabled = raw > 0 || fx > 0;
        return true;
    }

    private bool PushToTalkActive()
    {
        return pushToTalkTarget == GamePushToTalk.GlobalTarget
            || (pushToTalkTarget.Length > 0 && IsRunning(pushToTalkTarget));
    }

    private bool ChangeVoiceRoute(bool processed)
    {
        bool gameMicLive;
        if (!TryGameVoice(out gameMicLive)) return false;
        string discord = processed ? "Strip[0].B1=0;Strip[1].B1=1;" : "Strip[1].B1=0;Strip[0].B1=1;";
        string game = PushToTalkActive() ? "" : GamePushToTalk.VoiceSends(processed, gameMicLive);
        return VBVMR_SetParameters(game + discord) == 0;
    }

    private static bool ProcessedVoiceActive()
    {
        return VoicemodStripConfigured() && (SendEnabled("Strip[1].B1") || SendEnabled("Strip[1].B2"));
    }

    private static bool VoicemodStripConfigured()
    {
        string device = Device(VoicemodDevice);
        return Same(device, VoicemodMic)
            || (device.Length == 0 && Same(Device("Strip[1].Label"), "Voicemod FX"));
    }

    private static bool VoicemodReady()
    {
        if (!Same(Device(MicDevice), Mic) || !Same(Device(VoicemodDevice), VoicemodMic)
            || !SendEnabled("Strip[0].B3") || !IsRunning("Voicemod")) return false;
        for (int strip = 1; strip < 8; strip++)
        {
            float send;
            if (VBVMR_GetParameterFloat("Strip[" + strip + "].B3", out send) != 0 || send > 0) return false;
        }
        return true;
    }

    private static bool SendEnabled(string parameter)
    {
        float enabled;
        return VBVMR_GetParameterFloat(parameter, out enabled) == 0 && enabled > 0;
    }

    internal bool OutputSelected(string choice) { return OutputChoices.Same(Device(Output), choice); }

    internal string BrowseOutput(int movement)
    {
        var outputs = AvailableOutputs(movement != 0);
        browsedOutput = OutputChoices.Browse(outputs, browsedOutput ?? Device(Output), movement);
        return browsedOutput;
    }

    private List<string> AvailableOutputs(bool force)
    {
        if (!force && DateTime.UtcNow < nextScan) return availableOutputs;
        var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int count = VBVMR_Output_GetDeviceNumber();
        var name = new StringBuilder(1024);
        var hardware = new StringBuilder(1024);
        for (int i = 0; i < count; i++)
        {
            int type;
            if (VBVMR_Output_GetDeviceDescW(i, out type, name, hardware) == 0 && type == Wdm &&
                OutputChoices.Physical(name.ToString(), hardware.ToString()))
                found.Add(name.ToString());
        }
        availableOutputs = found.OrderBy(value => value, StringComparer.CurrentCultureIgnoreCase).ToList();
        nextScan = DateTime.UtcNow.AddSeconds(1);
        return availableOutputs;
    }

    private static string Device(string parameter)
    {
        var name = new StringBuilder(1024);
        return VBVMR_GetParameterStringW(parameter, name) == 0 ? name.ToString() : "";
    }

    private static bool Same(string a, string b) { return String.Equals(a, b, StringComparison.OrdinalIgnoreCase); }

    private static bool IsRunning(string name)
    {
        Process[] processes = Process.GetProcessesByName(name);
        foreach (Process proc in processes) proc.Dispose();
        return processes.Length > 0;
    }

    private static bool Button(int id, out float value)
    {
        value = 0;
        return VBVMR_MacroButton_IsDirty() >= 0 && VBVMR_MacroButton_GetStatus(id, out value, 0) == 0;
    }

    private static bool ChooseOutput(string name)
    {
        // Send the requested output even if the cached name still reflects an earlier switch.
        if (!WdmOutputExists(name)) return false;
        if (Clock.Length == 0) return Listen(name);
        // Keep the configured clock device on A1, muted. When it is also the chosen listening device,
        // or it is unavailable, leave A1 empty so the engine falls back to its internal clock.
        // Release a device from one bus before assigning it to the other.
        string clock = Same(name, Clock) || !WdmOutputExists(Clock) ? "" : Clock;
        return clock.Length == 0 ? SetClock(clock) && Listen(name) : Listen(name) && SetClock(clock);
    }

    private static bool Listen(string name)
    {
        return VBVMR_SetParameterStringW(ListenBus + ".Device.WDM", name) == 0;
    }

    private static bool SetClock(string device)
    {
        if (Same(Device(ClockBus + ".Device.Name"), device)) return true;
        return VBVMR_SetParameterFloat(ClockBus + ".Mute", 1) == 0
            && VBVMR_SetParameterStringW(ClockBus + ".Device.WDM", device) == 0;
    }

    private static bool WdmOutputExists(string name)
    {
        int count = VBVMR_Output_GetDeviceNumber();
        var candidate = new StringBuilder(1024);
        var id = new StringBuilder(1024);
        for (int i = 0; i < count; i++)
        {
            int type;
            if (VBVMR_Output_GetDeviceDescW(i, out type, candidate, id) == 0 &&
                type == Wdm && Same(candidate.ToString(), name))
                return true;
        }
        return false;
    }

    private static bool ChangeVolume(string argument)
    {
        if (!File.Exists(Helper) || !IsRunning("GamingDucking")) return false;
        var info = new ProcessStartInfo(Helper, argument) { UseShellExecute = false, CreateNoWindow = true };
        using (var process = Process.Start(info)) return process.WaitForExit(1500) && process.ExitCode == 0;
    }

    public void Dispose()
    {
        if (connected) VBVMR_Logout();
        connected = false;
        nextScan = DateTime.MinValue;
    }

    [DllImport(Dll)] private static extern int VBVMR_Login();
    [DllImport(Dll)] private static extern int VBVMR_Logout();
    [DllImport(Dll)] private static extern int VBVMR_IsParametersDirty();
    [DllImport(Dll)] private static extern int VBVMR_GetVoicemeeterType(out int type);
    [DllImport(Dll)] private static extern int VBVMR_GetLevel(int mode, int channel, out float value);
    [DllImport(Dll, CharSet = CharSet.Ansi)] private static extern int VBVMR_GetParameterFloat(string name, out float value);
    [DllImport(Dll, CharSet = CharSet.Ansi)] private static extern int VBVMR_SetParameterFloat(string name, float value);
    [DllImport(Dll, CharSet = CharSet.Ansi)] private static extern int VBVMR_SetParameters(string script);
    [DllImport(Dll, CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int VBVMR_GetParameterStringW([MarshalAs(UnmanagedType.LPStr)] string name, StringBuilder value);
    [DllImport(Dll, CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int VBVMR_SetParameterStringW([MarshalAs(UnmanagedType.LPStr)] string name, string value);
    [DllImport(Dll)] private static extern int VBVMR_Output_GetDeviceNumber();
    [DllImport(Dll, CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int VBVMR_Output_GetDeviceDescW(int index, out int type, StringBuilder name, StringBuilder id);
    [DllImport(Dll)] private static extern int VBVMR_MacroButton_IsDirty();
    [DllImport(Dll)] private static extern int VBVMR_MacroButton_GetStatus(int index, out float value, int mode);
    [DllImport(Dll)] private static extern int VBVMR_MacroButton_SetStatus(int index, float value, int mode);
}
