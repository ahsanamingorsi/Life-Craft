using LifeOS.MVC.Services;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Window = Microsoft.UI.Xaml.Window;
using Grid = Microsoft.UI.Xaml.Controls.Grid;
using VerticalAlignment = Microsoft.UI.Xaml.VerticalAlignment;
using Thickness = Microsoft.UI.Xaml.Thickness;
using SolidColorBrush = Microsoft.UI.Xaml.Media.SolidColorBrush;
using ColumnDefinition = Microsoft.UI.Xaml.Controls.ColumnDefinition;
using GridLength = Microsoft.UI.Xaml.GridLength;
using GridUnitType = Microsoft.UI.Xaml.GridUnitType;

namespace LifeOS.App.WinUI;

/// <summary>
/// A small bar in the bottom corner, on top of other programs: what you are doing now and the time left.
/// </summary>
internal sealed class TimerBarWindow
{
    private const int Width = 400, Height = 76, Gap = 12;

    private readonly Window _window = new() { Title = "Life Craft timer" };
    private readonly TextBlock _title = Line(13, Theme.Muted);
    private readonly TextBlock _time = Line(24, Theme.Text);
    private SystemBlock? _block;
    private bool _visible;
    private bool _allowClose;

    public TimerBarWindow(Func<SystemBlock, Task> done, Action open)
    {
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(_title);
        text.Children.Add(_time);

        var finish = Theme.Button("Done", Theme.Go, Theme.OnGo, () => { if (_block != null) _ = done(_block); });
        var show = Theme.Button("Open", Theme.Panel, Theme.Text, open);
        foreach (var button in new[] { finish, show })
        {
            button.MinHeight = 40;
            button.FontSize = 14;
            button.VerticalAlignment = VerticalAlignment.Center;
        }

        var row = new Grid
        {
            RequestedTheme = ElementTheme.Dark,
            Background = new SolidColorBrush(Theme.Surface),
            Padding = new Thickness(14, 0, 14, 0),
            ColumnSpacing = 8,
        };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(finish, 1);
        Grid.SetColumn(show, 2);
        row.Children.Add(text);
        row.Children.Add(finish);
        row.Children.Add(show);
        _window.Content = row;

        if (_window.AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.SetBorderAndTitleBar(true, false);
            presenter.IsAlwaysOnTop = true;
            presenter.IsMinimizable = false;
            presenter.IsMaximizable = false;
            presenter.IsResizable = false;
        }
        _window.AppWindow.IsShownInSwitchers = false;
        _window.AppWindow.Closing += (_, args) => args.Cancel = !_allowClose;
    }

    /// <summary>Shows the bar and updates the time. Called every second while a block runs.</summary>
    public void Show(SystemBlock block)
    {
        _block = block;
        _title.Text = block.Title;
        var left = DateTime.Today.AddMinutes(block.End) - DateTime.Now;
        int s = Math.Max(0, (int)left.TotalSeconds);
        _time.Text = s == 0 ? "Time is up" : s >= 3600 ? $"{s / 3600}:{s / 60 % 60:00}:{s % 60:00}" : $"{s / 60:00}:{s % 60:00}";

        if (_visible) return;
        _visible = true;
        double scale = DesktopShell.GetDpiForWindow(DesktopShell.Handle(_window)) / 96.0;
        int width = (int)(Width * scale), height = (int)(Height * scale), gap = (int)(Gap * scale);
        var area = DisplayArea.GetFromWindowId(_window.AppWindow.Id, DisplayAreaFallback.Primary).WorkArea;
        _window.AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(
            area.X + area.Width - width - gap, area.Y + area.Height - height - gap, width, height));
        // Without taking the keyboard away from the program you are typing in.
        _window.AppWindow.Show(false);
    }

    public void Hide()
    {
        if (!_visible) return;
        _visible = false;
        _window.AppWindow.Hide();
    }

    public void CloseForGood()
    {
        if (_allowClose) return;
        _allowClose = true;
        _window.Close();
    }

    private static TextBlock Line(double size, Windows.UI.Color color) => new()
    {
        FontSize = size,
        FontWeight = Microsoft.UI.Text.FontWeights.Bold,
        Foreground = new SolidColorBrush(color),
        TextTrimming = TextTrimming.CharacterEllipsis,
    };
}
