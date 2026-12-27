using System.Runtime.InteropServices;
using ClipVanish.Core;

namespace ClipVanish.Platform;

internal enum ClearResult
{
    Cleared,
    /// <summary>The clipboard is empty or holds something that did not come from ClipVanish.</summary>
    NotOurs,
    /// <summary>Another program has the clipboard open. Try again.</summary>
    Busy,
}

/// <summary>Puts screenshots on the clipboard and removes them, but never touches foreign content.</summary>
internal sealed class ClipboardGuard(IntPtr owner)
{
    private readonly uint _png = Native.RegisterClipboardFormatW("PNG");
    private readonly uint _marker = Native.RegisterClipboardFormatW(ClipMarker.FormatName);

    // Without these, Windows would keep a copy in the history (Win+V) and could sync it to other
    // devices, and deleting the clipboard would not delete the screenshot.
    // https://learn.microsoft.com/windows/win32/dataxchg/clipboard-formats#cloud-clipboard-and-clipboard-history-formats
    private readonly uint[] _keepOut =
    [
        Native.RegisterClipboardFormatW("ExcludeClipboardContentFromMonitorProcessing"),
        Native.RegisterClipboardFormatW("CanIncludeInClipboardHistory"),
        Native.RegisterClipboardFormatW("CanUploadToCloudClipboard"),
        // Convention that several clipboard managers follow.
        Native.RegisterClipboardFormatW("Clipboard Viewer Ignore"),
    ];

    /// <summary>All or nothing: if one format fails, the clipboard is emptied again.</summary>
    /// <returns>False if another program blocks the clipboard.</returns>
    public bool TryPut(byte[] dib, byte[] png, ClipMarker marker)
    {
        if (!Native.OpenClipboard(owner)) return false;
        try
        {
            if (!Native.EmptyClipboard()) return false;
            bool complete = _keepOut.All(format => Set(format, new byte[4]))
                && Set(_marker, marker.ToBytes())
                && Set(Native.CF_DIB, dib)
                && Set(_png, png);
            if (!complete) Native.EmptyClipboard();
            return complete;
        }
        finally
        {
            Native.CloseClipboard();
        }
    }

    /// <summary>Check and deletion happen while the clipboard is open, so nobody can slip in between.</summary>
    public ClearResult Clear()
    {
        if (!Native.IsClipboardFormatAvailable(_marker)) return ClearResult.NotOurs;
        if (!Native.OpenClipboard(owner)) return ClearResult.Busy;
        try
        {
            if (!Native.IsClipboardFormatAvailable(_marker)) return ClearResult.NotOurs;
            return Native.EmptyClipboard() ? ClearResult.Cleared : ClearResult.Busy;
        }
        finally
        {
            Native.CloseClipboard();
        }
    }

    /// <summary>Cheap check without opening the clipboard.</summary>
    public bool HoldsScreenshot => Native.IsClipboardFormatAvailable(_marker);

    /// <summary>Finds a screenshot left behind by an earlier run. Null if there is none or it is unreadable.</summary>
    public ClipMarker? FindMarker()
    {
        if (!HoldsScreenshot || !Native.OpenClipboard(owner)) return null;
        try { return ReadMarker(); }
        finally { Native.CloseClipboard(); }
    }

    private unsafe ClipMarker? ReadMarker()
    {
        IntPtr handle = Native.GetClipboardData(_marker);
        if (handle == IntPtr.Zero) return null;
        IntPtr data = Native.GlobalLock(handle);
        if (data == IntPtr.Zero) return null;
        try
        {
            var bytes = new ReadOnlySpan<byte>((void*)data, checked((int)Native.GlobalSize(handle)));
            return ClipMarker.TryRead(bytes, out ClipMarker marker) ? marker : null;
        }
        finally
        {
            Native.GlobalUnlock(handle);
        }
    }

    private static bool Set(uint format, byte[] data)
    {
        if (format == 0) return false;
        IntPtr handle = Native.GlobalAlloc(Native.GMEM_MOVEABLE, (nuint)data.Length);
        if (handle == IntPtr.Zero) return false;
        IntPtr target = Native.GlobalLock(handle);
        if (target != IntPtr.Zero)
        {
            Marshal.Copy(data, 0, target, data.Length);
            Native.GlobalUnlock(handle);
            // On success the memory belongs to the system.
            if (Native.SetClipboardData(format, handle) != IntPtr.Zero) return true;
        }
        Native.GlobalFree(handle);
        return false;
    }
}
