using System.Buffers.Binary;

namespace ClipVanish.Core;

/// <summary>
/// Shortcuts on the desktop and in the start menu can have a key combination of their own.
/// It is stored in the file header, see [MS-SHLLINK] 2.1.
/// </summary>
public static class ShellLink
{
    public const int HeaderSize = 0x4C;
    private const int HotkeyOffset = 0x40;
    private static readonly Guid ClassId = new("00021401-0000-0000-C000-000000000046");

    /// <param name="header">The first <see cref="HeaderSize"/> bytes of an .lnk file.</param>
    /// <returns>The key combination, or null if the shortcut has none.</returns>
    public static Hotkey? ReadHotkey(ReadOnlySpan<byte> header)
    {
        if (header.Length < HeaderSize
            || BinaryPrimitives.ReadInt32LittleEndian(header) != HeaderSize
            || new Guid(header.Slice(4, 16)) != ClassId)
            return null;

        int key = header[HotkeyOffset], flags = header[HotkeyOffset + 1];
        if (key == 0) return null;
        var modifiers = HotkeyModifiers.None;
        if ((flags & 1) != 0) modifiers |= HotkeyModifiers.Shift;
        if ((flags & 2) != 0) modifiers |= HotkeyModifiers.Control;
        if ((flags & 4) != 0) modifiers |= HotkeyModifiers.Alt;
        return new Hotkey(modifiers, key);
    }
}
