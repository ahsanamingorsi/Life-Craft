using LifeOS.App.Services;
using LifeOS.MVC.Services;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Media.Core;
using Windows.Media.Playback;
using Button = Microsoft.UI.Xaml.Controls.Button;
using Window = Microsoft.UI.Xaml.Window;
using Color = Windows.UI.Color;
using TextAlignment = Microsoft.UI.Xaml.TextAlignment;
using HorizontalAlignment = Microsoft.UI.Xaml.HorizontalAlignment;
using VerticalAlignment = Microsoft.UI.Xaml.VerticalAlignment;
using Thickness = Microsoft.UI.Xaml.Thickness;
using Visibility = Microsoft.UI.Xaml.Visibility;
using CornerRadius = Microsoft.UI.Xaml.CornerRadius;
using AutomationProperties = Microsoft.UI.Xaml.Automation.AutomationProperties;
using LinearGradientBrush = Microsoft.UI.Xaml.Media.LinearGradientBrush;
using GradientStop = Microsoft.UI.Xaml.Media.GradientStop;
using SolidColorBrush = Microsoft.UI.Xaml.Media.SolidColorBrush;
using Grid = Microsoft.UI.Xaml.Controls.Grid;

namespace LifeOS.App.WinUI;

public enum AlarmAnswer { Start, Snooze, Skip }

/// <summary>
/// The alarm on the PC: covers the whole screen, stays on top and rings until you choose
/// Start, Snooze (twice at most) or Skip with a written reason.
/// </summary>
internal sealed class AlarmWindow
{
    /// <summary>The sound stops by itself after this long; the window stays.</summary>
    private static readonly TimeSpan RingFor = TimeSpan.FromMinutes(5);

    private readonly Window _window = new() { Title = "Life Craft alarm" };
    private readonly Func<StrictAlarm, AlarmAnswer, string, Task> _answer;
    private MediaPlayer? _player;
    private DateTime _since;
    private int _seconds;
    private bool _answered;
    private bool _allowClose;

    public StrictAlarm Alarm { get; }

    public AlarmWindow(StrictAlarm alarm, int? snoozesLeft, Func<StrictAlarm, AlarmAnswer, string, Task> answer)
    {
        Alarm = alarm;
        _answer = answer;
        _window.Content = Page(snoozesLeft);
        // Alt+F4 must not close the alarm.
        _window.AppWindow.Closing += (_, args) => args.Cancel = !_allowClose;
    }

    public void Open()
    {
        if (_window.AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.SetBorderAndTitleBar(false, false);
            presenter.IsAlwaysOnTop = true;
            presenter.IsMinimizable = false;
            presenter.IsMaximizable = false;
            presenter.IsResizable = false;
        }
        var screen = DisplayArea.GetFromWindowId(_window.AppWindow.Id, DisplayAreaFallback.Primary).OuterBounds;
        // A little larger than the screen, so the thin window edge is not seen.
        _window.AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(screen.X - 4, screen.Y - 4, screen.Width + 8, screen.Height + 8));
        _window.Activate();
        DesktopShell.SetForegroundWindow(DesktopShell.Handle(_window));
        _since = DateTime.Now;
        StartSound();
    }

    /// <summary>Called every second.</summary>
    public void Tick()
    {
        if (_player != null && DateTime.Now - _since > RingFor) StopSound();
        // Win+D and the like can still push it away: bring it back.
        if (++_seconds % 5 == 0 && _window.AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized } presenter)
        {
            presenter.Restore();
            _window.Activate();
        }
    }

    public void CloseForGood()
    {
        StopSound();
        if (_allowClose) return;
        _allowClose = true;
        _window.Close();
    }

    private void StartSound()
    {
        try
        {
            var file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Media", "Alarm01.wav");
            if (!File.Exists(file)) return;
            _player = new MediaPlayer
            {
                AudioCategory = MediaPlayerAudioCategory.Alerts,
                IsLoopingEnabled = true,
                Source = MediaSource.CreateFromUri(new Uri(file)),
            };
            _player.MediaFailed += (_, e) => WindowsStrictAlarms.Log("Alarm sound failed: " + e.ErrorMessage);
            _player.Play();
        }
        catch (Exception ex) { WindowsStrictAlarms.Log("Alarm sound failed: " + ex.Message); }
    }

    private void StopSound()
    {
        _player?.Dispose();
        _player = null;
    }

    private async void Choose(AlarmAnswer answer, string reason = "")
    {
        // The window appears while you may be typing: a key or click in that first moment must not answer it.
        if (_answered || DateTime.Now - _since < TimeSpan.FromSeconds(1.5)) return;
        _answered = true;
        StopSound();
        await _answer(Alarm, answer, reason);
    }

    // ── what is on the window ───────────────────────────────────────

    private UIElement Page(int? snoozesLeft)
    {
        var page = new StackPanel { Width = 440, Spacing = 12, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        page.Children.Add(Label($"{Alarm.At:h:mm tt}  ·  STRICT ALARM", 14, Theme.Alarm, true));
        page.Children.Add(Label(Alarm.Title, 42, Theme.Text, true));
        page.Children.Add(Label(Alarm.Detail, 16, Theme.Muted, false));

        var choices = new StackPanel { Spacing = 12, Margin = new Thickness(0, 24, 0, 0) };
        var skipping = new StackPanel { Spacing = 12, Margin = new Thickness(0, 24, 0, 0), Visibility = Visibility.Collapsed };

        choices.Children.Add(Theme.Button("Start now", Theme.Go, Theme.OnGo, () => Choose(AlarmAnswer.Start)));
        var snooze = Theme.Button(
            snoozesLeft == null ? $"Snooze {DaySystem.SnoozeMinutes} min"
            : snoozesLeft == 0 ? "No snoozes left"
            : $"Snooze {DaySystem.SnoozeMinutes} min ({snoozesLeft} left)",
            Theme.Panel, Theme.Text, () => Choose(AlarmAnswer.Snooze));
        snooze.IsEnabled = snoozesLeft != 0;
        choices.Children.Add(snooze);

        var reason = new TextBox
        {
            PlaceholderText = "Write the real reason",
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            MinHeight = 96,
            MaxLength = 500,
            FontSize = 16,
        };
        AutomationProperties.SetName(reason, "Why are you skipping?");

        choices.Children.Add(Theme.Button("Skip…", Theme.Panel, Theme.Text, () =>
        {
            choices.Visibility = Visibility.Collapsed;
            skipping.Visibility = Visibility.Visible;
            reason.Focus(FocusState.Programmatic);
        }));
        choices.Children.Add(Label("This window stays until you choose.", 13, Theme.Muted, false));

        skipping.Children.Add(Label("Why are you skipping?", 22, Theme.Text, true));
        skipping.Children.Add(reason);
        skipping.Children.Add(Label($"At least {DaySystem.MinReasonLength} letters.", 13, Theme.Muted, false));
        var skip = Theme.Button("Skip it", Theme.Alarm, Theme.OnAlarm, () => Choose(AlarmAnswer.Skip, reason.Text));
        skip.IsEnabled = false;
        reason.TextChanged += (_, _) => skip.IsEnabled = reason.Text.Trim().Length >= DaySystem.MinReasonLength;
        skipping.Children.Add(skip);
        skipping.Children.Add(Theme.Button("Go back, I will do it", Theme.Panel, Theme.Text, () =>
        {
            skipping.Visibility = Visibility.Collapsed;
            choices.Visibility = Visibility.Visible;
        }));

        page.Children.Add(choices);
        page.Children.Add(skipping);

        var background = new LinearGradientBrush { StartPoint = new(0, 0), EndPoint = new(0, 1) };
        background.GradientStops.Add(new GradientStop { Color = Color.FromArgb(255, 0x4A, 0x15, 0x07), Offset = 0 });
        background.GradientStops.Add(new GradientStop { Color = Color.FromArgb(255, 0x0D, 0x05, 0x03), Offset = 1 });
        // The keyboard starts on the page, not on a button, so Enter or Space does nothing by accident.
        var scroll = new ScrollViewer { Content = page, Padding = new Thickness(24), IsTabStop = true, UseSystemFocusVisuals = false };
        scroll.Loaded += (_, _) => scroll.Focus(FocusState.Programmatic);
        return new Grid
        {
            RequestedTheme = ElementTheme.Dark,
            Background = background,
            Children = { scroll },
        };
    }

    private static TextBlock Label(string text, double size, Color color, bool bold) => new()
    {
        Text = text,
        FontSize = size,
        FontWeight = bold ? Microsoft.UI.Text.FontWeights.Bold : Microsoft.UI.Text.FontWeights.Normal,
        Foreground = new SolidColorBrush(color),
        TextAlignment = TextAlignment.Center,
        TextWrapping = TextWrapping.Wrap,
        HorizontalAlignment = HorizontalAlignment.Stretch,
    };
}

/// <summary>The colours of the alarm window and the timer bar (the same as on the phone).</summary>
internal static class Theme
{
    public static readonly Color Go = Color.FromArgb(255, 0x9D, 0xEE, 0x4F);
    public static readonly Color OnGo = Color.FromArgb(255, 0x0B, 0x16, 0x02);
    public static readonly Color Alarm = Color.FromArgb(255, 0xFF, 0x6A, 0x45);
    public static readonly Color OnAlarm = Color.FromArgb(255, 0x1D, 0x06, 0x00);
    public static readonly Color Panel = Color.FromArgb(255, 0x1C, 0x23, 0x2B);
    public static readonly Color Surface = Color.FromArgb(255, 0x10, 0x15, 0x19);
    public static readonly Color Text = Color.FromArgb(255, 0xEE, 0xF4, 0xF1);
    public static readonly Color Muted = Color.FromArgb(255, 0xA7, 0xB6, 0xBD);

    public static Button Button(string text, Color background, Color color, Action clicked)
    {
        var button = new Button
        {
            Content = text,
            FontSize = 17,
            FontWeight = Microsoft.UI.Text.FontWeights.Bold,
            MinHeight = 52,
            CornerRadius = new CornerRadius(14),
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        // Windows swaps the colours on hover and press, so those are set too.
        var back = new SolidColorBrush(background);
        var front = new SolidColorBrush(color);
        var faded = new SolidColorBrush(Color.FromArgb(110, background.R, background.G, background.B));
        button.Resources["ButtonBackground"] = back;
        button.Resources["ButtonBackgroundPointerOver"] = new SolidColorBrush(Color.FromArgb(220, background.R, background.G, background.B));
        button.Resources["ButtonBackgroundPressed"] = new SolidColorBrush(Color.FromArgb(185, background.R, background.G, background.B));
        button.Resources["ButtonBackgroundDisabled"] = faded;
        button.Resources["ButtonForeground"] = front;
        button.Resources["ButtonForegroundPointerOver"] = front;
        button.Resources["ButtonForegroundPressed"] = front;
        button.Resources["ButtonForegroundDisabled"] = new SolidColorBrush(Color.FromArgb(150, Text.R, Text.G, Text.B));
        button.Click += (_, _) => clicked();
        return button;
    }
}
