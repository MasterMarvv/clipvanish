using ClipVanish.Core;

namespace ClipVanish.Tests;

public class ShellLinkTests
{
    /// <summary>Start of a real .lnk file with the given key combination.</summary>
    private static byte[] Header(byte key, byte modifiers)
    {
        var header = new byte[ShellLink.HeaderSize];
        Convert.FromHexString("4C0000000114020000000000C000000000000046").CopyTo(header, 0);
        header[0x40] = key;
        header[0x41] = modifiers;
        return header;
    }

    [Theory]
    [InlineData('K', 6, "Ctrl+Alt+K")]
    [InlineData(0x78, 3, "Ctrl+Shift+F9")]
    [InlineData(0x2C, 7, "Ctrl+Alt+Shift+PrintScreen")]
    public void ReadsHotkey(byte key, byte modifiers, string expected) =>
        Assert.Equal(expected, ShellLink.ReadHotkey(Header(key, modifiers))?.ToString());

    [Fact]
    public void IgnoresLinksWithoutHotkeyAndOtherFiles()
    {
        Assert.Null(ShellLink.ReadHotkey(Header(0, 0)));
        Assert.Null(ShellLink.ReadHotkey(Header((byte)'K', 6).AsSpan(0, 60)));
        Assert.Null(ShellLink.ReadHotkey(new byte[ShellLink.HeaderSize]));
        byte[] foreign = Header((byte)'K', 6);
        foreign[4] ^= 1;
        Assert.Null(ShellLink.ReadHotkey(foreign));
    }

    [Theory]
    [InlineData(0xA2, HotkeyModifiers.Control)]
    [InlineData(0xA5, HotkeyModifiers.Alt)]
    [InlineData(0x5C, HotkeyModifiers.Win)]
    [InlineData(0xA0, HotkeyModifiers.Shift)]
    [InlineData('A', HotkeyModifiers.None)]
    public void KnowsModifierKeys(int key, HotkeyModifiers expected) => Assert.Equal(expected, Hotkey.ModifierOf(key));
}
