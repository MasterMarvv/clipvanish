using ClipVanish.Core;

namespace ClipVanish.Tests;

public class HotkeySuggestionsTests
{
    private static string[] For(string text)
    {
        Assert.True(Hotkey.TryParse(text, out Hotkey hotkey));
        return [.. HotkeySuggestions.For(hotkey).Select(h => h.ToString())];
    }

    [Theory]
    [InlineData("Ctrl+Shift+S", "Ctrl+Alt+S", "Ctrl+Alt+Shift+S", "Ctrl+PrintScreen")]
    [InlineData("Ctrl+Alt+S", "Ctrl+Alt+Shift+S", "Ctrl+PrintScreen", "Ctrl+Shift+PrintScreen")]
    [InlineData("PrintScreen", "Ctrl+PrintScreen", "Ctrl+Shift+PrintScreen", "Ctrl+Alt+PrintScreen")]
    [InlineData("F9", "Ctrl+Shift+F9", "Ctrl+Alt+F9", "Ctrl+Alt+Shift+F9")]
    [InlineData("Ctrl+Num5", "Ctrl+Alt+Num5", "Ctrl+PrintScreen", "Ctrl+Shift+PrintScreen")]
    public void StartsWithTheSameKey(string wanted, params string[] expected) => Assert.Equal(expected, For(wanted)[..3]);

    [Fact]
    public void EverySuggestionCanBeAssigned()
    {
        for (int key = 0; key < 256; key++)
        {
            if (!Hotkey.IsSupportedKey(key)) continue;
            var wanted = new Hotkey(HotkeyModifiers.Control, key);
            List<Hotkey> suggestions = [.. HotkeySuggestions.For(wanted)];
            Assert.True(suggestions.Count >= 4, wanted.ToString());
            Assert.Equal(suggestions.Distinct(), suggestions);
            Assert.DoesNotContain(wanted, suggestions);
            Assert.All(suggestions, s => Assert.Equal(HotkeyProblem.None, s.Check()));
        }
    }
}
