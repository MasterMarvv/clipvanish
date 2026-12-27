using System.Globalization;
using ClipVanish.Core;

namespace ClipVanish.Tests;

public class HotkeyTests
{
    [Theory]
    [InlineData("Ctrl+PrintScreen", HotkeyModifiers.Control, 0x2C)]
    [InlineData("ctrl + shift + a", HotkeyModifiers.Control | HotkeyModifiers.Shift, 'A')]
    [InlineData("Win+Alt+F24", HotkeyModifiers.Win | HotkeyModifiers.Alt, 0x87)]
    [InlineData("PrintScreen", HotkeyModifiers.None, 0x2C)]
    [InlineData("Ctrl+NumAdd", HotkeyModifiers.Control, 0x6B)]
    [InlineData("Ctrl+VkBA", HotkeyModifiers.Control, 0xBA)]
    public void Parses(string text, HotkeyModifiers modifiers, int key)
    {
        Assert.True(Hotkey.TryParse(text, out Hotkey hotkey));
        Assert.Equal(new Hotkey(modifiers, key), hotkey);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Ctrl")]
    [InlineData("Ctrl+")]
    [InlineData("+A")]
    [InlineData("Hyper+A")]
    [InlineData("Ctrl+Banana")]
    public void RejectsNonsense(string? text) => Assert.False(Hotkey.TryParse(text, out _));

    [Fact]
    public void EveryKeySurvivesSavingAndLoading()
    {
        for (int key = 0; key < 256; key++)
        {
            if (!Hotkey.IsSupportedKey(key)) continue;
            var hotkey = new Hotkey(HotkeyModifiers.Control | HotkeyModifiers.Alt | HotkeyModifiers.Shift | HotkeyModifiers.Win, key);
            Assert.True(Hotkey.TryParse(hotkey.ToString(), out Hotkey parsed), hotkey.ToString());
            Assert.Equal(hotkey, parsed);
        }
    }

    [Theory]
    [InlineData("A", HotkeyProblem.NeedsModifier)]
    [InlineData("Shift+A", HotkeyProblem.NeedsModifier)]
    [InlineData("Delete", HotkeyProblem.NeedsModifier)]
    [InlineData("Win+L", HotkeyProblem.Reserved)]
    [InlineData("Ctrl+Alt+Delete", HotkeyProblem.Reserved)]
    [InlineData("Alt+F4", HotkeyProblem.Reserved)]
    [InlineData("F12", HotkeyProblem.Reserved)]
    [InlineData("F9", HotkeyProblem.None)]
    [InlineData("Shift+PrintScreen", HotkeyProblem.None)]
    [InlineData("Ctrl+Shift+S", HotkeyProblem.None)]
    public void ChecksCombination(string text, HotkeyProblem expected)
    {
        Assert.True(Hotkey.TryParse(text, out Hotkey hotkey));
        Assert.Equal(expected, hotkey.Check());
    }

    [Fact]
    public void ShowsLocalizedNames()
    {
        Hotkey.TryParse("Ctrl+Shift+PrintScreen", out Hotkey hotkey);
        Assert.Equal("Strg + Umschalt + Druck", Texts.German.Show(hotkey));
        Assert.Equal("Ctrl + Shift + Print Screen", Texts.English.Show(hotkey));

        Hotkey.TryParse("Ctrl+VkBA", out Hotkey umlaut);
        Assert.Equal("Strg + Ü", Texts.German.Show(umlaut, _ => "Ü"));
        Assert.Equal("Strg + VkBA", Texts.German.Show(umlaut, _ => null));
    }

    [Theory]
    [InlineData("system", "de-AT", "German")]
    [InlineData("system", "fr-FR", "English")]
    [InlineData("en", "de-DE", "English")]
    [InlineData("de", "en-US", "German")]
    public void PicksLanguage(string setting, string system, string expected) =>
        Assert.Same(expected == "German" ? Texts.German : Texts.English, Texts.For(setting, CultureInfo.GetCultureInfo(system)));

    [Fact]
    public void EveryActionIsNamedInEveryLanguage()
    {
        foreach (Texts texts in new[] { Texts.German, Texts.English })
            foreach (SnapAction action in Enum.GetValues<SnapAction>())
            {
                Assert.False(string.IsNullOrWhiteSpace(texts.Actions[action]));
                Assert.False(string.IsNullOrWhiteSpace(texts.ActionHints[action]));
            }
    }
}
