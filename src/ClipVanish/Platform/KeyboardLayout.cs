using ClipVanish.Core;

namespace ClipVanish.Platform;

/// <summary>Answers questions that depend on the active keyboard layout.</summary>
internal static class KeyboardLayout
{
    /// <summary>Label of a punctuation key, for example "Ü" on a German keyboard.</summary>
    public static string? KeyName(int virtualKey)
    {
        const uint virtualKeyToChar = 2;
        uint mapped = Native.MapVirtualKeyExW((uint)virtualKey, virtualKeyToChar, Native.GetKeyboardLayout(0));
        char c = (char)(mapped & 0xFFFF);
        return c < ' ' ? null : char.ToUpperInvariant(c).ToString();
    }

    /// <summary>
    /// Ctrl+Alt is the same as AltGr. Returns the character that would become impossible to type,
    /// for example "@" for Ctrl+Alt+Q on a German keyboard, or null.
    /// </summary>
    public static string? AltGrCharacter(Hotkey hotkey)
    {
        const HotkeyModifiers altGr = HotkeyModifiers.Control | HotkeyModifiers.Alt;
        if ((hotkey.Modifiers & altGr) != altGr || hotkey.Modifiers.HasFlag(HotkeyModifiers.Win)) return null;

        IntPtr layout = Native.GetKeyboardLayout(0);
        var state = new byte[256];
        state[0x11] = state[0x12] = 0x80;
        if (hotkey.Modifiers.HasFlag(HotkeyModifiers.Shift)) state[0x10] = 0x80;
        var buffer = new char[8];
        uint scanCode = Native.MapVirtualKeyExW((uint)hotkey.VirtualKey, 0, layout);
        const uint keepKeyboardState = 1 << 2;
        int length = Native.ToUnicodeEx((uint)hotkey.VirtualKey, scanCode, state, buffer, buffer.Length, keepKeyboardState, layout);
        // A negative length is a dead key such as "~", which is typed as well.
        return length != 0 && buffer[0] > ' ' ? buffer[0].ToString() : null;
    }
}
