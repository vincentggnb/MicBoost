using System.Text.Json;
using System.Windows.Forms;

namespace MicBoost;

internal sealed class AppConfig
{
    public string DeviceId { get; set; } = string.Empty;
    public string OutputDeviceId { get; set; } = string.Empty;
    public string OpenHotkey { get; set; } = "F8";
    public string CloseHotkey { get; set; } = "F9";
    public double GainDb { get; set; } = 10;
    public bool PreampRunning { get; set; } = true;
    public bool AutoSwitchDefaultMic { get; set; } = true;
    public bool FirstRunNoticeShown { get; set; }

    private static string ConfigPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "MicBoost",
        "config.json");

    public static AppConfig Load()
    {
        try
        {
            if (!File.Exists(ConfigPath)) return new AppConfig();
            return JsonSerializer.Deserialize<AppConfig>(File.ReadAllText(ConfigPath)) ?? new AppConfig();
        }
        catch
        {
            return new AppConfig();
        }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath)!);
            File.WriteAllText(ConfigPath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch
        {
            // Configuration is a convenience; never let a failed save break the app.
        }
    }
}

/// <summary>Global hotkey definition. Single keys are fully supported.</summary>
internal readonly record struct HotkeyCombo(int Modifiers, Keys Key)
{
    private const int MOD_ALT = 0x0001;
    private const int MOD_CONTROL = 0x0002;
    private const int MOD_SHIFT = 0x0004;
    private const int MOD_WIN = 0x0008;
    public const int MOD_NOREPEAT = 0x4000;

    public bool IsValid => Key != Keys.None && !IsModifierKey(Key);
    public int NativeModifiers => Modifiers | MOD_NOREPEAT;

    private static bool IsModifierKey(Keys key) =>
        key is Keys.ShiftKey or Keys.ControlKey or Keys.Menu or Keys.LWin or Keys.RWin;

    public static HotkeyCombo FromInput(Keys key, Keys modifiers)
    {
        if (IsModifierKey(key)) return None;

        int mods = 0;
        if ((modifiers & Keys.Alt) != 0) mods |= MOD_ALT;
        if ((modifiers & Keys.Control) != 0) mods |= MOD_CONTROL;
        if ((modifiers & Keys.Shift) != 0) mods |= MOD_SHIFT;
        return new HotkeyCombo(mods, key);
    }

    public static bool TryParse(string? text, out HotkeyCombo combo)
    {
        combo = None;
        if (string.IsNullOrWhiteSpace(text)) return false;

        int mods = 0;
        var parts = text.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return false;

        for (int i = 0; i < parts.Length - 1; i++)
        {
            switch (parts[i].ToLowerInvariant())
            {
                case "ctrl": case "control": mods |= MOD_CONTROL; break;
                case "alt": mods |= MOD_ALT; break;
                case "shift": mods |= MOD_SHIFT; break;
                case "win": mods |= MOD_WIN; break;
                default: return false;
            }
        }

        if (!TryParseKey(parts[^1], out var key)) return false;
        combo = new HotkeyCombo(mods, key);
        return combo.IsValid;
    }

    private static bool TryParseKey(string token, out Keys key)
    {
        key = Keys.None;
        if (string.IsNullOrEmpty(token)) return false;
        if (token.Length == 1)
        {
            char c = char.ToUpperInvariant(token[0]);
            if (c is >= 'A' and <= 'Z') { key = (Keys)c; return true; }
            if (c is >= '0' and <= '9') { key = (Keys)((int)Keys.D0 + c - '0'); return true; }
        }
        if (Enum.TryParse(token, true, out Keys parsed) && parsed != Keys.None)
        {
            key = parsed;
            return true;
        }
        return false;
    }

    public override string ToString()
    {
        var sb = new System.Text.StringBuilder();
        if ((Modifiers & MOD_CONTROL) != 0) sb.Append("Ctrl+");
        if ((Modifiers & MOD_ALT) != 0) sb.Append("Alt+");
        if ((Modifiers & MOD_SHIFT) != 0) sb.Append("Shift+");
        if ((Modifiers & MOD_WIN) != 0) sb.Append("Win+");

        if (Key >= Keys.A && Key <= Keys.Z) sb.Append((char)Key);
        else if (Key >= Keys.D0 && Key <= Keys.D9) sb.Append((char)('0' + (Key - Keys.D0)));
        else sb.Append(Key);
        return sb.ToString();
    }

    public static readonly HotkeyCombo None = new(0, Keys.None);
}
