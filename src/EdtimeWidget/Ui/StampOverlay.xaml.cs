using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using EdtimeWidget.Api;
using EdtimeWidget.State;

namespace EdtimeWidget.Ui;

public enum OverlayKind
{
    /// <summary>On a break: shows the running break with a button to end it.</summary>
    Break,

    /// <summary>Logged in to Windows but not clocked in yet today: reminds to start work.</summary>
    StartWork,
}

/// <summary>Dims one screen with the current state and the one stamp action that fits it.</summary>
public partial class StampOverlay : Window
{
    private readonly System.Drawing.Rectangle _bounds;

    public OverlayKind Kind { get; }

    public event Action? ActionRequested;
    public event Action? DismissRequested;

    /// <param name="bounds">The screen's full bounds in physical pixels.</param>
    public StampOverlay(OverlayKind kind, System.Drawing.Rectangle bounds)
    {
        Kind = kind;
        _bounds = bounds;
        InitializeComponent();
        Left = -10000;
        DismissButton.ToolTip = kind == OverlayKind.Break
            ? "Bis zur nächsten Pause ausblenden (Esc)"
            : "Erinnerung ausblenden (Esc)";
        SourceInitialized += (_, _) =>
        {
            Native.AddExStyle(new WindowInteropHelper(this).Handle, Native.WS_EX_TOOLWINDOW);
            Place();
        };
        // Moving onto a screen with another scale makes WPF resize the window; cover the screen again afterwards.
        DpiChanged += (_, _) => Dispatcher.BeginInvoke(Place);
    }

    private void Place()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero) return;
        Native.SetWindowPos(hwnd, Native.HWND_TOPMOST, _bounds.X, _bounds.Y, _bounds.Width, _bounds.Height, 0);
    }

    public void Render(StatusService service)
    {
        var s = service.Current;
        var now = DateTimeOffset.Now;

        if (Kind == OverlayKind.Break)
        {
            Glyph.Text = Theme.GlyphBreak;
            Glyph.Foreground = new SolidColorBrush(Theme.Break);
            StateText.Text = s?.State == WorkState.SmokerBreak ? "Raucherpause" : "Pause";
            TimerText.Text = Theme.FormatHm(s?.CurrentBreakAt(now) ?? TimeSpan.Zero);
            DetailText.Text = (s?.BreakStart is { } bs ? $"Pause seit {bs.ToLocalTime():HH:mm}  ·  " : string.Empty)
                + $"Arbeitszeit {Theme.FormatHm(s?.WorkedAt(now) ?? TimeSpan.Zero)}";
        }
        else
        {
            Glyph.Text = Theme.GlyphWork;
            Glyph.Foreground = new SolidColorBrush(Theme.Working);
            StateText.Text = "Noch nicht eingestempelt";
            TimerText.Text = $"{now:HH:mm}";
            DetailText.Text = "Arbeitszeit beginnen?";
        }

        ActionButton.IsEnabled = !service.Busy;
        ActionButton.Content = service.Busy ? "Wird gesendet…"
            : Kind == OverlayKind.Break ? "Pause beenden" : "Arbeit beginnen";
        ActionButton.Background = new SolidColorBrush(Theme.Working);

        ErrorText.Text = service.Error ?? string.Empty;
        ErrorText.Visibility = service.Error is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Action_Click(object sender, RoutedEventArgs e) => ActionRequested?.Invoke();

    private void Dismiss_Click(object sender, RoutedEventArgs e) => DismissRequested?.Invoke();

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) DismissRequested?.Invoke();
    }
}
