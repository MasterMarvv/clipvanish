using ClipVanish.Core;

namespace ClipVanish.Platform;

/// <summary>Registers the shortcuts with Windows and remembers which ones were refused.</summary>
internal sealed class HotkeyRegistrar(IntPtr hwnd)
{
    private readonly HashSet<SnapAction> _registered = [];

    public IReadOnlySet<SnapAction> Refused { get; private set; } = new HashSet<SnapAction>();

    public void Apply(AppSettings settings)
    {
        Release();
        var refused = new HashSet<SnapAction>();
        foreach (SnapAction action in Enum.GetValues<SnapAction>())
        {
            if (settings.HotkeyFor(action) is not { } hotkey) continue;
            if (Register((int)action, hotkey))
                _registered.Add(action);
            else
                refused.Add(action);
        }
        Refused = refused;
    }

    /// <summary>Tests whether Windows would accept the shortcut. Call while the own ones are released.</summary>
    public bool IsFree(Hotkey hotkey)
    {
        const int probe = 0x100;
        if (!Register(probe, hotkey)) return false;
        Native.UnregisterHotKey(hwnd, probe);
        return true;
    }

    private bool Register(int id, Hotkey hotkey) =>
        Native.RegisterHotKey(hwnd, id, (uint)hotkey.Modifiers | Native.MOD_NOREPEAT, (uint)hotkey.VirtualKey);

    public void Release()
    {
        foreach (SnapAction action in _registered) Native.UnregisterHotKey(hwnd, (int)action);
        _registered.Clear();
    }
}
