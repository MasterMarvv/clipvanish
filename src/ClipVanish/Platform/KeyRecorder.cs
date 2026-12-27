using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using ClipVanish.Core;

namespace ClipVanish.Platform;

/// <summary>
/// Receives the keyboard while a new shortcut is being recorded. A normal window never sees a
/// combination that another program has registered: Windows hands it to that program only. This hook
/// comes first, so the conflict can be reported and the other program does not react.
/// It exists during recording only and keeps nothing but the keys currently held down.
/// </summary>
internal sealed class KeyRecorder : IDisposable
{
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private readonly Native.LowLevelKeyboardProc _callback;
    private readonly HashSet<int> _down = [];
    private readonly Action<Hotkey> _pressed;
    private IntPtr _hook;
    private bool _finishing;

    /// <exception cref="Win32Exception">Windows or a security program refused the hook.</exception>
    public KeyRecorder(Action<Hotkey> pressed)
    {
        _pressed = pressed;
        _callback = OnKey;
        _hook = Native.SetWindowsHookExW(Native.WH_KEYBOARD_LL, _callback, Native.GetModuleHandleW(null), 0);
        if (_hook == IntPtr.Zero) throw new Win32Exception();
    }

    /// <summary>Stops reporting, but swallows keys until all are released. Otherwise the button that has the focus would react to them.</summary>
    public void Finish()
    {
        _finishing = true;
        if (_down.Count == 0)
        {
            Dispose();
            return;
        }
        var limit = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        limit.Tick += (_, _) =>
        {
            limit.Stop();
            Dispose();
        };
        limit.Start();
    }

    // Windows waits for this method on every key press, so it only takes notes.
    private IntPtr OnKey(int code, IntPtr message, IntPtr data)
    {
        if (code < 0) return Native.CallNextHookEx(IntPtr.Zero, code, message, data);

        int key = Marshal.ReadInt32(data);
        if (message is Native.WM_KEYUP or Native.WM_SYSKEYUP)
        {
            // The release of a key that was pressed before recording belongs to someone else.
            bool ours = _down.Remove(key);
            if (_finishing && _down.Count == 0) _dispatcher.BeginInvoke(Dispose);
            return ours ? 1 : Native.CallNextHookEx(IntPtr.Zero, code, message, data);
        }

        bool isRepeat = !_down.Add(key);
        if (!isRepeat && !_finishing && Hotkey.ModifierOf(key) == HotkeyModifiers.None)
        {
            HotkeyModifiers modifiers = _down.Aggregate(HotkeyModifiers.None, (all, held) => all | Hotkey.ModifierOf(held));
            _dispatcher.BeginInvoke(() =>
            {
                if (!_finishing) _pressed(new Hotkey(modifiers, key));
            });
        }
        return 1;
    }

    public void Dispose()
    {
        _finishing = true;
        if (_hook != IntPtr.Zero) Native.UnhookWindowsHookEx(_hook);
        _hook = IntPtr.Zero;
    }
}
