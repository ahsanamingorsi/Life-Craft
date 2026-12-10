using LifeOS.App.Services;
using LifeOS.MVC.Data;
using LifeOS.MVC.Models;
using LifeOS.MVC.Services;

namespace LifeOS.App.WinUI;

/// <summary>
/// Strict alarms on the PC. Life Craft watches the clock itself (it stays running near the clock), and shows
/// the alarm window when a time comes. It also keeps the small timer bar of the block you are doing.
/// </summary>
public sealed class WindowsStrictAlarms : IStrictAlarms
{
    /// <summary>An alarm that is later than this (the PC was asleep) is not rung any more.</summary>
    private static readonly TimeSpan TooLate = TimeSpan.FromMinutes(15);

    private readonly IServiceScopeFactory _scopes;
    private readonly object _lock = new();
    private List<StrictAlarm> _waiting = new();
    private StrictAlarm? _test;
    private readonly HashSet<string> _rung = new();
    private readonly System.Threading.Timer _tick;

    // Only touched on the screen's thread.
    private AlarmWindow? _window;
    private TimerBarWindow? _bar;
    private SystemBlock? _active;
    private DateTime _activeRead = DateTime.MinValue;
    private bool _busy;
    private bool _closed;

    public WindowsStrictAlarms(IServiceScopeFactory scopes, AppUi ui)
    {
        _scopes = scopes;
        ui.DataChanged += () => MainThread.BeginInvokeOnMainThread(() =>
        {
            _activeRead = DateTime.MinValue; // read the running block again
            _ = CloseIfAnsweredAsync();
        });
        DesktopShell.Closing += () =>
        {
            _closed = true;
            _window?.CloseForGood();
            _bar?.CloseForGood();
        };
        _tick = new System.Threading.Timer(_ => MainThread.BeginInvokeOnMainThread(() => _ = TickAsync()),
            null, TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(1));
    }

    public bool Supported => true;
    public bool HasPermissions => false;
    public AlarmAccess Access => new(true, true, true, true);
    public void Open(AlarmPermission permission) { }

    public void ReplaceAll(IReadOnlyList<StrictAlarm> alarms)
    {
        lock (_lock)
        {
            var now = DateTime.Now;
            // One whose time came this very moment must not be lost by the new list.
            var due = _waiting.Where(a => a.At <= now && now - a.At < TimeSpan.FromMinutes(1) && !_rung.Contains(Id(a))).ToList();
            _waiting = due.Concat(alarms).ToList();
        }
    }

    public void Test(int seconds)
    {
        lock (_lock)
            _test = new StrictAlarm(DateTime.Now.AddSeconds(seconds), StrictAlarm.TestKey, "Test alarm", "This is how a strict alarm looks and sounds.");
    }

    private static string Id(StrictAlarm a) => a.Key + "|" + a.At.Ticks;

    private async Task TickAsync()
    {
        if (_busy || _closed) return;
        _busy = true;
        try
        {
            await RingDueAsync();
            _window?.Tick();
            await UpdateBarAsync();
        }
        catch (Exception ex) { Log("Alarm check failed: " + ex); }
        finally { _busy = false; }
    }

    private async Task RingDueAsync()
    {
        var now = DateTime.Now;
        List<StrictAlarm> due;
        lock (_lock)
        {
            due = _waiting.Where(a => a.At <= now && !_rung.Contains(Id(a))).ToList();
            if (_test != null && _test.At <= now)
            {
                due.Add(_test);
                _test = null;
            }
            foreach (var a in due) _rung.Add(Id(a));
        }

        // With more than one at once, the newest is shown.
        foreach (var alarm in due.Where(a => now - a.At < TooLate).OrderByDescending(a => a.At))
        {
            int? snoozesLeft = null;
            if (alarm.Key != StrictAlarm.TestKey)
            {
                var block = await BlockAsync(alarm.At.Date, alarm.Key);
                // Already done, skipped, started, deleted or moved to later: stay quiet.
                if (block == null || block.State is not (BlockState.Waiting or BlockState.Missed)
                    || alarm.At.Date.AddMinutes(block.AlarmAt) > DateTime.Now.AddMinutes(1)) continue;
                snoozesLeft = Math.Max(0, DaySystem.MaxSnoozes - block.Snoozes);
            }
            Show(alarm, snoozesLeft);
            break;
        }
    }

    private void Show(StrictAlarm alarm, int? snoozesLeft)
    {
        _window?.CloseForGood();
        _window = new AlarmWindow(alarm, snoozesLeft, AnswerAsync);
        _window.Open();
    }

    /// <summary>What the user chose on the alarm window.</summary>
    private async Task AnswerAsync(StrictAlarm alarm, AlarmAnswer answer, string reason)
    {
        try
        {
            if (alarm.Key != StrictAlarm.TestKey)
            {
                var services = IPlatformApplication.Current!.Services;
                using (var scope = _scopes.CreateScope())
                {
                    var sp = scope.ServiceProvider;
                    var db = sp.GetRequiredService<AppDbContext>();
                    var block = (await DaySystem.BuildAsync(db, alarm.At.Date, DateTime.Now)).Blocks.FirstOrDefault(b => b.Key == alarm.Key);
                    if (block != null)
                    {
                        if (answer == AlarmAnswer.Start) await SystemActions.StartNowAsync(sp, alarm.At.Date, block);
                        else if (answer == AlarmAnswer.Snooze) await DaySystem.SnoozeAsync(db, alarm.At.Date, block, DateTime.Now);
                        else await DaySystem.SkipAsync(db, alarm.At.Date, block, reason);
                    }
                }
                // Open pages and the next alarms follow.
                services.GetRequiredService<AppUi>().NotifyDataChanged();
                await services.GetRequiredService<ReminderScheduler>().RefreshAsync();
            }
        }
        catch (Exception ex) { Log("Alarm answer failed: " + ex); }
        finally
        {
            // Never trap the user: the window closes even when saving failed.
            _window?.CloseForGood();
            _window = null;
            if (answer == AlarmAnswer.Start)
            {
                DesktopShell.ShowMain();
                LaunchRequests.Add(new LaunchRequests.Request("page", ""));
            }
        }
    }

    /// <summary>Answered somewhere else (for example on the phone, then synced): the window goes away.</summary>
    private async Task CloseIfAnsweredAsync()
    {
        var window = _window;
        if (window == null || window.Alarm.Key == StrictAlarm.TestKey) return;
        try
        {
            var block = await BlockAsync(window.Alarm.At.Date, window.Alarm.Key);
            if (window == _window && (block == null || block.State is BlockState.Done or BlockState.Skipped or BlockState.Active))
            {
                window.CloseForGood();
                _window = null;
            }
        }
        catch (Exception ex) { Log("Alarm check failed: " + ex); }
    }

    // ── the small timer bar ─────────────────────────────────────────

    private async Task UpdateBarAsync()
    {
        if (DateTime.Now - _activeRead > TimeSpan.FromSeconds(10))
        {
            _activeRead = DateTime.Now;
            using var scope = _scopes.CreateScope();
            var day = await DaySystem.BuildAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>(), DateTime.Today, DateTime.Now);
            _active = day.Active;
        }

        // Only needed while you work in another program.
        if (_active == null || _window != null || DesktopShell.MainOnScreen)
        {
            _bar?.Hide();
            return;
        }
        _bar ??= new TimerBarWindow(DoneAsync, DesktopShell.ShowMain);
        _bar.Show(_active);
    }

    private async Task DoneAsync(SystemBlock block)
    {
        try
        {
            using (var scope = _scopes.CreateScope())
                await SystemActions.DoneAsync(scope.ServiceProvider, DateTime.Today, block);
            _active = null;
            _bar?.Hide();
            IPlatformApplication.Current!.Services.GetRequiredService<AppUi>().NotifyDataChanged();
        }
        catch (Exception ex) { Log("Done from the timer bar failed: " + ex); }
    }

    private async Task<SystemBlock?> BlockAsync(DateTime day, string key)
    {
        using var scope = _scopes.CreateScope();
        return (await DaySystem.BuildAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>(), day, DateTime.Now))
            .Blocks.FirstOrDefault(b => b.Key == key);
    }

    internal static void Log(string text)
    {
        try { File.AppendAllText(Path.Combine(AppPaths.DataDirectory, "alarm.log"), DateTime.Now + " " + text + Environment.NewLine); }
        catch { }
    }
}
