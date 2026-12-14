using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

internal enum GameMicMode { PushToTalk, AlwaysOpen, Disabled }

internal static class GamePushToTalk
{
    internal const string RawSend = "Strip[0].B2", EffectSend = "Strip[1].B2";
    internal const string GlobalTarget = "*";
    private const int V = 0x56, Control = 0x11, Alt = 0x12, LeftWin = 0x5B, RightWin = 0x5C;
    private static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Voicemeeter Gaming Ducking");
    private static readonly string TargetFile = Path.Combine(Folder, "GamePushToTalk.txt");
    private static readonly string MutedFile = Path.Combine(Folder, "GamePushToTalk.muted");
    private static readonly string ModeFile = Path.Combine(Folder, "GameMicMode.txt");

    internal static string ReadTarget()
    {
        try { return File.Exists(TargetFile) ? File.ReadAllText(TargetFile).Trim() : ""; }
        catch (IOException) { return ""; }
        catch (UnauthorizedAccessException) { return ""; }
    }

    internal static GameMicMode ReadMode()
    {
        if (!File.Exists(ModeFile))
            return File.Exists(MutedFile) ? GameMicMode.Disabled : GameMicMode.PushToTalk;
        try
        {
            using (var stream = new FileStream(ModeFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(stream))
            {
                switch (reader.ReadLine())
                {
                    case "PushToTalk": return GameMicMode.PushToTalk;
                    case "AlwaysOpen": return GameMicMode.AlwaysOpen;
                    default: return GameMicMode.Disabled;
                }
            }
        }
        catch (IOException) { return GameMicMode.Disabled; }
        catch (UnauthorizedAccessException) { return GameMicMode.Disabled; }
    }

    internal static GameMicMode NextMode(GameMicMode mode)
    {
        switch (mode)
        {
            case GameMicMode.PushToTalk: return GameMicMode.AlwaysOpen;
            case GameMicMode.AlwaysOpen: return GameMicMode.Disabled;
            default: return GameMicMode.PushToTalk;
        }
    }

    internal static void SetMode(GameMicMode mode)
    {
        string temporary = ModeFile + ".tmp";
        File.WriteAllText(temporary, mode.ToString());
        if (File.Exists(ModeFile)) File.Replace(temporary, ModeFile, null);
        else File.Move(temporary, ModeFile);
    }

    internal static int FindTarget(string name, int sessionId)
    {
        if (String.IsNullOrEmpty(name)) return 0;
        var matches = Process.GetProcessesByName(name);
        try
        {
            foreach (var process in matches)
                if (!process.HasExited && process.SessionId == sessionId) return process.Id;
            return 0;
        }
        finally
        {
            foreach (var process in matches) process.Dispose();
        }
    }

    internal static bool GameHasInputFocus(int targetPid)
    {
        uint foregroundPid;
        var window = GetForegroundWindow();
        if (window == IntPtr.Zero || GetWindowThreadProcessId(window, out foregroundPid) == 0
            || foregroundPid != targetPid) return false;

        CursorClip clip;
        return GetClipCursor(out clip) && clip.Right - clip.Left <= 1 && clip.Bottom - clip.Top <= 1;
    }

    internal static bool KeyHeld()
    {
        return Down(V) && !Down(Control) && !Down(Alt) && !Down(LeftWin) && !Down(RightWin);
    }

    internal static bool ShouldOpen(GameMicMode mode, bool held, bool micAvailable)
    {
        return micAvailable && (mode == GameMicMode.AlwaysOpen || (mode == GameMicMode.PushToTalk && held));
    }

    internal static string VoiceSends(bool effects, bool enabled)
    {
        if (!enabled) return RawSend + "=0;" + EffectSend + "=0;";
        return effects ? RawSend + "=0;" + EffectSend + "=1;" : EffectSend + "=0;" + RawSend + "=1;";
    }

    private static bool Down(int key) { return (GetAsyncKeyState(key) & 0x8000) != 0; }

    [StructLayout(LayoutKind.Sequential)]
    private struct CursorClip { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] private static extern bool GetClipCursor(out CursorClip rect);
}
