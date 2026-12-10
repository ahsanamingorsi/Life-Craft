using System.Runtime.InteropServices;
using LifeOS.App.Services;
using LifeOS.MVC.Data;
using Microsoft.UI.Windowing;
using Xaml = Microsoft.UI.Xaml;

namespace LifeOS.App.WinUI;

/// <summary>
/// How Life Craft lives on the PC: only one copy runs, it has an icon next to the clock, and while strict
/// alarms are on, closing the window only hides it, so the alarms can still ring.
/// </summary>
public static class DesktopShell
{
    private static Mutex? _single;
    private static EventWaitHandle? _show;
    private static Xaml.Window? _main;
    private static TrayIcon? _tray;
    private static bool _quitting;
    private static bool _toldAboutTray;

    /// <summary>Raised just before the app really closes.</summary>
    public static event Action? Closing;

    /// <summary>False when Life Craft already runs: that copy is asked to show itself.</summary>
    public static bool ClaimSingleInstance()
    {
        // One per data folder, so a test copy does not collide with the real app.
        var id = "LifeCraft-" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(AppPaths.DataDirectory.ToLowerInvariant())))[..16];
        _single = new Mutex(true, id, out bool first);
        _show = new EventWaitHandle(false, EventResetMode.AutoReset, id + "-show");
        if (!first)
        {
            if (!Environment.GetCommandLineArgs().Contains("--minimized")) _show.Set();
            return false;
        }

        var wait = new Thread(() =>
        {
            while (_show.WaitOne()) MainThread.BeginInvokeOnMainThread(ShowMain);
        })
        { IsBackground = true };
        wait.Start();
        return true;
    }

    public static void Attach(Xaml.Window window)
    {
        if (_main != null) return;
        _main = window;
        _tray = new TrayIcon(Handle(window), ShowMain, Quit);
        window.AppWindow.Closing += (_, args) =>
        {
            if (!_quitting && AlarmsOn())
            {
                args.Cancel = true;
                window.AppWindow.Hide();
                if (!_toldAboutTray)
                {
                    _toldAboutTray = true;
                    IPlatformApplication.Current?.Services.GetService<INotifier>()?
                        .Show("Life Craft is still running", "Your alarms stay on. Right-click the icon near the clock to quit.");
                }
                return;
            }
            Leave();
        };
    }

    /// <summary>The main window is on the screen (not hidden in the tray and not minimized).</summary>
    public static bool MainOnScreen =>
        _main != null && _main.AppWindow.IsVisible
        && _main.AppWindow.Presenter is not OverlappedPresenter { State: OverlappedPresenterState.Minimized };

    public static void ShowMain()
    {
        if (_main == null) return;
        _main.AppWindow.Show();
        if (_main.AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized } presenter)
            presenter.Restore();
        _main.Activate();
        SetForegroundWindow(Handle(_main));
    }

    public static void Quit()
    {
        _quitting = true;
        Leave();
        Xaml.Application.Current.Exit();
    }

    private static void Leave()
    {
        Closing?.Invoke();
        _tray?.Dispose();
        _tray = null;
    }

    private static bool AlarmsOn()
    {
        try
        {
            using var scope = IPlatformApplication.Current!.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            return db.AppSettings.Any(s => s.Key == StrictAlarmPlan.EnabledKey && s.Value == "1");
        }
        catch { return false; }
    }

    public static IntPtr Handle(Xaml.Window window) => WinRT.Interop.WindowNative.GetWindowHandle(window);

    [DllImport("user32.dll")]
    public static extern bool SetForegroundWindow(IntPtr window);

    [DllImport("user32.dll")]
    public static extern uint GetDpiForWindow(IntPtr window);
}

/// <summary>The icon next to the Windows clock: click to open, right-click for a small menu.</summary>
internal sealed class TrayIcon : IDisposable
{
    private const uint CallbackMessage = 0x8001; // WM_APP + 1
    private const int LeftUp = 0x0202, RightUp = 0x0205;
    private const uint Add = 0, Delete = 2;
    private const int OpenCommand = 1, QuitCommand = 2;

    private readonly IntPtr _window;
    private readonly Action _open;
    private readonly Action _quit;
    private readonly SubclassProc _proc; // kept so it is not collected while Windows uses it
    private readonly uint _taskbarCreated = RegisterWindowMessage("TaskbarCreated");
    private IconData _data;

    public TrayIcon(IntPtr window, Action open, Action quit)
    {
        _window = window;
        _open = open;
        _quit = quit;
        _proc = Receive;
        SetWindowSubclass(window, _proc, 1, 0);

        var file = Path.Combine(AppContext.BaseDirectory, "appicon.ico");
        var icon = File.Exists(file) ? LoadImage(IntPtr.Zero, file, 1, 32, 32, 0x10) : IntPtr.Zero;
        if (icon == IntPtr.Zero) icon = LoadIcon(IntPtr.Zero, 32512); // the standard program icon

        _data = new IconData
        {
            Size = Marshal.SizeOf<IconData>(),
            Window = window,
            Id = 1,
            Flags = 1 | 2 | 4, // message, icon, tip
            Message = CallbackMessage,
            Icon = icon,
            Tip = "Life Craft",
            Info = "",
            InfoTitle = "",
        };
        Shell_NotifyIcon(Add, ref _data);
    }

    private IntPtr Receive(IntPtr window, uint message, IntPtr wParam, IntPtr lParam, IntPtr id, IntPtr data)
    {
        if (message == CallbackMessage)
        {
            int what = (int)(lParam.ToInt64() & 0xFFFF);
            if (what == LeftUp) _open();
            else if (what == RightUp) Menu();
        }
        // Windows Explorer restarted: put the icon back.
        else if (message == _taskbarCreated) Shell_NotifyIcon(Add, ref _data);
        return DefSubclassProc(window, message, wParam, lParam);
    }

    private void Menu()
    {
        var menu = CreatePopupMenu();
        AppendMenu(menu, 0, OpenCommand, "Open Life Craft");
        AppendMenu(menu, 0, QuitCommand, "Quit (alarms stop)");
        GetCursorPos(out var at);
        DesktopShell.SetForegroundWindow(_window);
        int choice = TrackPopupMenu(menu, 0x100 | 0x2, at.X, at.Y, 0, _window, IntPtr.Zero); // return the choice
        DestroyMenu(menu);
        if (choice == OpenCommand) _open();
        else if (choice == QuitCommand) _quit();
    }

    public void Dispose()
    {
        Shell_NotifyIcon(Delete, ref _data);
        RemoveWindowSubclass(_window, _proc, 1);
    }

    private delegate IntPtr SubclassProc(IntPtr window, uint message, IntPtr wParam, IntPtr lParam, IntPtr id, IntPtr data);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct IconData
    {
        public int Size;
        public IntPtr Window;
        public int Id;
        public int Flags;
        public uint Message;
        public IntPtr Icon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Tip;
        public int State;
        public int StateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Info;
        public int Version;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string InfoTitle;
        public int InfoFlags;
        public Guid Guid;
        public IntPtr BalloonIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point { public int X; public int Y; }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "Shell_NotifyIconW")]
    private static extern bool Shell_NotifyIcon(uint action, ref IconData data);
    [DllImport("comctl32.dll")]
    private static extern bool SetWindowSubclass(IntPtr window, SubclassProc proc, IntPtr id, IntPtr data);
    [DllImport("comctl32.dll")]
    private static extern bool RemoveWindowSubclass(IntPtr window, SubclassProc proc, IntPtr id);
    [DllImport("comctl32.dll")]
    private static extern IntPtr DefSubclassProc(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint RegisterWindowMessage(string name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr LoadImage(IntPtr instance, string name, uint type, int width, int height, uint flags);
    [DllImport("user32.dll")]
    private static extern IntPtr LoadIcon(IntPtr instance, IntPtr name);
    [DllImport("user32.dll")]
    private static extern IntPtr CreatePopupMenu();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool AppendMenu(IntPtr menu, uint flags, IntPtr id, string text);
    [DllImport("user32.dll")]
    private static extern int TrackPopupMenu(IntPtr menu, uint flags, int x, int y, int reserved, IntPtr window, IntPtr rect);
    [DllImport("user32.dll")]
    private static extern bool DestroyMenu(IntPtr menu);
    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out Point point);
}
