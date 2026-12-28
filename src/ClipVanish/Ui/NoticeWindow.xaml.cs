using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using ClipVanish.Platform;

namespace ClipVanish.Ui;

/// <param name="Run">Called after the notice has disappeared.</param>
internal sealed record NoticeButton(string Text, Action Run);

/// <summary>
/// Small message in the corner of the current screen. Unlike a Windows notification it leaves no
/// entry in the notification center, and it never takes the keyboard focus.
/// </summary>
internal sealed partial class NoticeWindow : Window
{
    private static readonly Brush InfoBrush = new SolidColorBrush(Color.FromRgb(0x4C, 0xC2, 0xFF));
    private static readonly Brush ErrorBrush = new SolidColorBrush(Color.FromRgb(0xFF, 0x99, 0x66));

    private readonly DispatcherTimer _hide = new();
    private Action? _onClick;

    public NoticeWindow()
    {
        InitializeComponent();
        _hide.Tick += (_, _) => Hide();
        IsVisibleChanged += (_, _) =>
        {
            if (!IsVisible) _hide.Stop();
        };
    }

    /// <param name="untilHidden">Stay until <see cref="Window.Hide"/> instead of disappearing after a few seconds.</param>
    public void Show(string heading, string details, bool isError, Action? onClick = null, bool untilHidden = false,
        IReadOnlyList<NoticeButton>? buttons = null)
    {
        Heading.Text = heading;
        Details.Text = details;
        Details.Visibility = details.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        Stripe.Background = isError ? ErrorBrush : InfoBrush;
        Buttons.ItemsSource = buttons;
        Buttons.Visibility = buttons is null ? Visibility.Collapsed : Visibility.Visible;
        _onClick = onClick;

        IntPtr handle = new WindowInteropHelper(this).EnsureHandle();
        var (_, work, _) = Native.MonitorAt(Native.CursorPosition);
        // First move to the right screen so that WPF uses its scaling, then measure and align.
        Native.SetWindowPos(handle, Native.HWND_TOPMOST, work.X, work.Y, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
        Show();
        UpdateLayout();
        Native.GetWindowRect(handle, out Native.RECT rect);
        System.Drawing.Size size = rect.ToRectangle().Size;
        Native.SetWindowPos(handle, Native.HWND_TOPMOST, work.Right - size.Width, work.Bottom - size.Height, 0, 0,
            Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);

        _hide.Stop();
        _hide.Interval = TimeSpan.FromSeconds(isError ? 8 : 2.5);
        if (!untilHidden) _hide.Start();
    }

    public void SetHeading(string text) => Heading.Text = text;

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        IntPtr handle = new WindowInteropHelper(this).Handle;
        nint style = Native.GetWindowLongPtr(handle, Native.GWL_EXSTYLE);
        Native.SetWindowLongPtr(handle, Native.GWL_EXSTYLE, style | Native.WS_EX_NOACTIVATE | Native.WS_EX_TOOLWINDOW);
        // Keeps the notice out of screenshots, also those of other programs. Needs Windows 10 2004.
        Native.SetWindowDisplayAffinity(handle, Native.WDA_EXCLUDEFROMCAPTURE);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        Hide();
        _onClick?.Invoke();
    }

    private void OnButtonClick(object sender, RoutedEventArgs e)
    {
        Hide();
        ((NoticeButton)((FrameworkElement)sender).DataContext).Run();
    }
}
