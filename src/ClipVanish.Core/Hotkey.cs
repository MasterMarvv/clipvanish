namespace ClipVanish.Core;

/// <summary>Values match the MOD_* flags of the Win32 function RegisterHotKey.</summary>
[Flags]
public enum HotkeyModifiers
{
    None = 0,
    Alt = 1,
    Control = 2,
    Shift = 4,
    Win = 8,
}

public enum HotkeyProblem
{
    None,
    /// <summary>The key alone would block normal typing.</summary>
    NeedsModifier,
    /// <summary>Windows keeps this combination for itself.</summary>
    Reserved,
}

/// <summary>A key combination. Stored as text such as <c>Ctrl+Shift+PrintScreen</c>.</summary>
public readonly record struct Hotkey(HotkeyModifiers Modifiers, int VirtualKey)
{
    public const int VkPrintScreen = 0x2C;
    private const int VkF1 = 0x70, VkF12 = 0x7B, VkF24 = 0x87;

    private static readonly Dictionary<int, string> Names = BuildNames();
    private static readonly Dictionary<string, int> Keys =
        Names.ToDictionary(p => p.Value, p => p.Key, StringComparer.OrdinalIgnoreCase);

    private static Dictionary<int, string> BuildNames()
    {
        var names = new Dictionary<int, string>
        {
            [0x13] = "Pause",
            [0x20] = "Space",
            [0x21] = "PageUp",
            [0x22] = "PageDown",
            [0x23] = "End",
            [0x24] = "Home",
            [0x25] = "Left",
            [0x26] = "Up",
            [0x27] = "Right",
            [0x28] = "Down",
            [VkPrintScreen] = "PrintScreen",
            [0x2D] = "Insert",
            [0x2E] = "Delete",
            [0x6A] = "NumMultiply",
            [0x6B] = "NumAdd",
            [0x6D] = "NumSubtract",
            [0x6E] = "NumDecimal",
            [0x6F] = "NumDivide",
            [0x91] = "ScrollLock",
        };
        for (int vk = '0'; vk <= '9'; vk++) names[vk] = ((char)vk).ToString();
        for (int vk = 'A'; vk <= 'Z'; vk++) names[vk] = ((char)vk).ToString();
        for (int i = 0; i <= 9; i++) names[0x60 + i] = $"Num{i}";
        for (int vk = VkF1; vk <= VkF24; vk++) names[vk] = $"F{vk - VkF1 + 1}";
        // Punctuation keys depend on the keyboard layout, so they are stored by code.
        foreach (int vk in new[] { 0xBA, 0xBB, 0xBC, 0xBD, 0xBE, 0xBF, 0xC0, 0xDB, 0xDC, 0xDD, 0xDE, 0xDF, 0xE2 })
            names[vk] = $"Vk{vk:X2}";
        return names;
    }

    public static HotkeyModifiers ModifierOf(int virtualKey) => virtualKey switch
    {
        0x10 or 0xA0 or 0xA1 => HotkeyModifiers.Shift,
        0x11 or 0xA2 or 0xA3 => HotkeyModifiers.Control,
        0x12 or 0xA4 or 0xA5 => HotkeyModifiers.Alt,
        0x5B or 0x5C => HotkeyModifiers.Win,
        _ => HotkeyModifiers.None,
    };

    public static bool IsSupportedKey(int virtualKey) => Names.ContainsKey(virtualKey);

    /// <summary>Punctuation keys whose label has to come from the active keyboard layout.</summary>
    public bool IsLayoutKey => VirtualKey >= 0xBA;

    public string KeyName => Names.GetValueOrDefault(VirtualKey, $"Vk{VirtualKey:X2}");

    public HotkeyProblem Check()
    {
        bool strong = (Modifiers & (HotkeyModifiers.Control | HotkeyModifiers.Alt | HotkeyModifiers.Win)) != 0;
        bool harmlessAlone = VirtualKey is VkPrintScreen or 0x13 or 0x91 or (>= VkF1 and <= VkF24);
        if (!strong && !harmlessAlone) return HotkeyProblem.NeedsModifier;

        bool reserved =
            // RegisterHotKey documentation: F12 belongs to the debugger.
            (VirtualKey == VkF12 && Modifiers == HotkeyModifiers.None)
            || (VirtualKey == 'L' && Modifiers == HotkeyModifiers.Win)
            || (VirtualKey == 0x2E && Modifiers == (HotkeyModifiers.Control | HotkeyModifiers.Alt))
            || (VirtualKey == 0x73 && Modifiers == HotkeyModifiers.Alt);
        return reserved ? HotkeyProblem.Reserved : HotkeyProblem.None;
    }

    public override string ToString()
    {
        var parts = new List<string>(5);
        if (Modifiers.HasFlag(HotkeyModifiers.Win)) parts.Add("Win");
        if (Modifiers.HasFlag(HotkeyModifiers.Control)) parts.Add("Ctrl");
        if (Modifiers.HasFlag(HotkeyModifiers.Alt)) parts.Add("Alt");
        if (Modifiers.HasFlag(HotkeyModifiers.Shift)) parts.Add("Shift");
        parts.Add(KeyName);
        return string.Join('+', parts);
    }

    public static bool TryParse(string? text, out Hotkey hotkey)
    {
        hotkey = default;
        if (string.IsNullOrWhiteSpace(text)) return false;

        string[] parts = text.Split('+', StringSplitOptions.TrimEntries);
        var modifiers = HotkeyModifiers.None;
        foreach (string part in parts[..^1])
        {
            HotkeyModifiers? modifier = part.ToLowerInvariant() switch
            {
                "win" => HotkeyModifiers.Win,
                "ctrl" => HotkeyModifiers.Control,
                "alt" => HotkeyModifiers.Alt,
                "shift" => HotkeyModifiers.Shift,
                _ => null,
            };
            if (modifier is null) return false;
            modifiers |= modifier.Value;
        }
        if (!Keys.TryGetValue(parts[^1], out int key)) return false;
        hotkey = new Hotkey(modifiers, key);
        return true;
    }
}
