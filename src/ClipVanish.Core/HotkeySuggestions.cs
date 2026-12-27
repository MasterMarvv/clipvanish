namespace ClipVanish.Core;

/// <summary>Alternatives to a shortcut that is already taken, best first. Whether they are free has to be tested.</summary>
public static class HotkeySuggestions
{
    private const HotkeyModifiers Ctrl = HotkeyModifiers.Control, Alt = HotkeyModifiers.Alt, Shift = HotkeyModifiers.Shift;

    public static IEnumerable<Hotkey> For(Hotkey wanted) =>
        ModifiersFor(wanted.VirtualKey).Select(modifiers => new Hotkey(modifiers, wanted.VirtualKey))
            .Concat(ModifiersFor(Hotkey.VkPrintScreen).Select(modifiers => new Hotkey(modifiers, Hotkey.VkPrintScreen)))
            .Where(hotkey => hotkey != wanted && hotkey.Check() == HotkeyProblem.None)
            .Distinct();

    private static HotkeyModifiers[] ModifiersFor(int key) => key switch
    {
        Hotkey.VkPrintScreen => [Ctrl, Ctrl | Shift, Ctrl | Alt, Shift, Ctrl | Alt | Shift],
        // Together with Ctrl, Windows reports Pause and Scroll Lock as a different key (Break).
        0x13 or 0x91 => [Shift],
        // Many programs use Ctrl+Shift with letters and digits, for example to reopen a tab.
        (>= '0' and <= '9') or (>= 'A' and <= 'Z') => [Ctrl | Alt, Ctrl | Alt | Shift],
        // Together with Shift, the number pad acts as arrow keys.
        >= 0x60 and <= 0x6F => [Ctrl | Alt],
        _ => [Ctrl | Shift, Ctrl | Alt, Ctrl | Alt | Shift],
    };
}
