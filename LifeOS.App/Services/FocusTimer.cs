using LifeOS.MVC.Data;
using LifeOS.MVC.Models;
using Microsoft.Extensions.DependencyInjection;

namespace LifeOS.App.Services
{
    public enum TimerMode { Countdown, Stopwatch }

    /// <summary>Shows the running timer outside the app window (Android: a live notification). Optional per platform.</summary>
    public interface ITimerOngoing
    {
        void Update(TimerOngoingState state);
        void Hide();
    }

    public record TimerOngoingState(string Title, bool Running, bool Countdown, long ChronometerBaseMs, string DisplayText);

    /// <summary>
    /// Focus timer / stopwatch shared by the whole app. It works from real clock times, so it stays correct while you move
    /// between pages. Time you focused is saved as a FocusSession, and also as study / skill / job hours when linked to one.
    /// </summary>
    public sealed class FocusTimer : IDisposable
    {
        private readonly System.Threading.Timer _tick;
        private readonly IServiceScopeFactory _scopes;
        private readonly INotifier? _notifier;
        private readonly ITimerOngoing? _ongoing;

        private double _accumulated;       // seconds from earlier running segments
        private DateTime? _segmentStart;   // UtcNow when the current segment started (null when paused)
        private DateTime? _startedAt;      // local time of the first start (for the saved session)
        private string _lastShown = "";

        public FocusTimer(IServiceScopeFactory scopes, INotifier? notifier = null, ITimerOngoing? ongoing = null)
        {
            _scopes = scopes;
            _notifier = notifier;
            _ongoing = ongoing;
            _tick = new System.Threading.Timer(_ => OnTick(), null, Timeout.Infinite, Timeout.Infinite);
        }

        public TimerMode Mode { get; private set; } = TimerMode.Countdown;
        /// <summary>Length of the countdown.</summary>
        public int TotalSeconds { get; private set; } = 25 * 60;
        public bool IsRunning { get; private set; }
        public bool IsOpen { get; private set; }
        public bool JustFinished { get; private set; }
        public string Label { get; set; } = "";

        /// <summary>Free | Task | ProjectTask | StudyTask | StudySubject | Skill | Job</summary>
        public string Kind { get; private set; } = "Free";
        public int? RefId { get; private set; }

        /// <summary>Seconds focused so far and not yet saved (a finished countdown is saved at once, so it counts 0).</summary>
        public int ElapsedSeconds
        {
            get
            {
                if (JustFinished) return 0;
                double e = _accumulated + (_segmentStart.HasValue ? (DateTime.UtcNow - _segmentStart.Value).TotalSeconds : 0);
                return (int)Math.Floor(e);
            }
        }

        public int RemainingSeconds => Mode == TimerMode.Countdown ? Math.Max(0, TotalSeconds - (JustFinished ? TotalSeconds : ElapsedSeconds)) : 0;

        /// <summary>Something is counting, or paused part-way (so it should stay visible).</summary>
        public bool IsActive => IsRunning || ElapsedSeconds > 0;

        public event Action? Changed;
        /// <summary>Raised after a focus block was saved (message for a toast).</summary>
        public event Action<string>? Logged;

        /// <summary>Big text: countdown shows what is left, stopwatch shows what has passed.</summary>
        public string Display
        {
            get
            {
                int s = Mode == TimerMode.Countdown ? RemainingSeconds : ElapsedSeconds;
                return s >= 3600 ? $"{s / 3600}:{s / 60 % 60:00}:{s % 60:00}" : $"{s / 60:00}:{s % 60:00}";
            }
        }

        /// <summary>1 = full ring, 0 = empty (countdown only).</summary>
        public double Fraction => Mode == TimerMode.Countdown && TotalSeconds > 0 ? (double)RemainingSeconds / TotalSeconds : 1;

        public string StatusText => JustFinished ? "Done! Take a break."
            : IsRunning ? (Mode == TimerMode.Stopwatch ? "Counting…" : "Focusing…")
            : ElapsedSeconds > 0 ? "Paused" : "Ready";

        public void Toggle() { IsOpen = !IsOpen; Changed?.Invoke(); }
        public void Close() { IsOpen = false; Changed?.Invoke(); }

        /// <summary>Switch between countdown and stopwatch. Any time already counted is saved first.</summary>
        public void SetMode(TimerMode mode)
        {
            if (mode == Mode) return;
            Stop(save: true);
            Mode = mode;
            Changed?.Invoke();
        }

        /// <summary>Links the timer to something (only while it is not running).</summary>
        public void SetTarget(string kind, int? refId, string label)
        {
            if (IsRunning) return;
            Stop(save: true);
            Kind = kind; RefId = refId; Label = label;
            Changed?.Invoke();
        }

        public void SetMinutes(int minutes)
        {
            minutes = Math.Clamp(minutes, 1, 600);
            Stop(save: true);
            Mode = TimerMode.Countdown;
            TotalSeconds = minutes * 60;
            Changed?.Invoke();
        }

        public void Start()
        {
            if (JustFinished) { JustFinished = false; _accumulated = 0; _segmentStart = null; }
            _startedAt ??= DateTime.Now;
            _segmentStart = DateTime.UtcNow;
            IsRunning = true;
            _tick.Change(250, 250);
            PushOngoing();
            Changed?.Invoke();
        }

        public void Pause()
        {
            if (!IsRunning) return;
            _accumulated += (DateTime.UtcNow - _segmentStart!.Value).TotalSeconds;
            _segmentStart = null;
            IsRunning = false;
            _tick.Change(Timeout.Infinite, Timeout.Infinite);
            PushOngoing();
            Changed?.Invoke();
        }

        /// <summary>Stops counting, saves the time (if at least a minute) and resets to zero.</summary>
        public void Reset() => Stop(save: true);

        /// <summary>Stops and resets. With save = false the time counted so far is thrown away.</summary>
        public void Stop(bool save)
        {
            int elapsed = ElapsedSeconds;
            bool wasFinished = JustFinished;
            _tick.Change(Timeout.Infinite, Timeout.Infinite);
            IsRunning = false;
            string kind = Kind, label = Label; int? refId = RefId; var started = _startedAt;
            _accumulated = 0; _segmentStart = null; _startedAt = null;
            JustFinished = false;
            if (save && !wasFinished && elapsed > 0) _ = SaveAsync(elapsed, kind, refId, label, started);
            _ongoing?.Hide();
            Changed?.Invoke();
        }

        private void OnTick()
        {
            if (!IsRunning) return;
            if (Mode == TimerMode.Countdown && ElapsedSeconds >= TotalSeconds)
            {
                _tick.Change(Timeout.Infinite, Timeout.Infinite);
                IsRunning = false;
                JustFinished = true;
                IsOpen = true;
                var started = _startedAt;
                string kind = Kind, label = Label; int? refId = RefId; int total = TotalSeconds;
                _accumulated = 0; _segmentStart = null; _startedAt = null;
                _ = SaveAsync(total, kind, refId, label, started);
                _notifier?.Show("Focus finished", $"{(string.IsNullOrWhiteSpace(label) ? "Your focus block" : label)}: {total / 60} min done. Take a break.");
                _ongoing?.Hide();
                Changed?.Invoke();
                return;
            }
            // Only wake the screen when the shown text changes (once a second).
            var shown = Display;
            if (shown != _lastShown) { _lastShown = shown; Changed?.Invoke(); }
        }

        private void PushOngoing()
        {
            if (_ongoing == null) return;
            bool countdown = Mode == TimerMode.Countdown;
            long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            // The notification counts by itself: a countdown to the end time, or a stopwatch from a back-dated start.
            long baseMs = countdown ? nowMs + RemainingSeconds * 1000L : nowMs - ElapsedSeconds * 1000L;
            string title = string.IsNullOrWhiteSpace(Label) ? (countdown ? "Focus timer" : "Stopwatch") : Label;
            _ongoing.Update(new TimerOngoingState(title, IsRunning, countdown, baseMs, Display));
        }

        /// <summary>Saves a focus block. Blocks under one minute are ignored.</summary>
        private async Task SaveAsync(int seconds, string kind, int? refId, string label, DateTime? started)
        {
            int minutes = seconds / 60;
            if (minutes < 1) return;
            var begin = started ?? DateTime.Now.AddMinutes(-minutes);
            label = (label ?? "").Trim();
            try
            {
                using var scope = _scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                db.FocusSessions.Add(new FocusSession
                {
                    StartedAt = begin, Minutes = minutes, Kind = kind, RefId = refId,
                    Label = label.Length == 0 ? null : (label.Length > 200 ? label[..200] : label),
                });
                double hours = Math.Round(minutes / 60.0, 2);
                if (kind == "StudySubject" && refId is int sid && await db.StudySubjects.FindAsync(sid) != null)
                    db.StudySessions.Add(new StudySession { StudySubjectId = sid, SessionDate = DateTime.Today, DurationHours = hours, TopicCovered = "Focus timer", FocusRating = 7 });
                else if (kind == "Job" && refId is int jid && await db.Jobs.FindAsync(jid) != null)
                {
                    db.JobLogs.Add(new JobLog { JobId = jid, LogDate = DateTime.Today, Hours = hours, Note = Mode == TimerMode.Stopwatch ? "Stopwatch" : "Focus timer" });
                    await db.SaveChangesAsync();
                    await JobProgress.RecalculateAsync(db, jid);
                }
                else if (kind == "Skill" && refId is int kid && await db.TechSkills.FindAsync(kid) != null)
                    db.TechSkillLogs.Add(new TechSkillLog { TechSkillId = kid, LogDate = DateTime.Today, Hours = hours, TopicCovered = "Focus timer" });
                await db.SaveChangesAsync();
                Logged?.Invoke($"Saved {minutes} min" + (label.Length > 0 ? $" on {label}" : ""));
            }
            catch
            {
                // Never let a save problem break the timer.
            }
        }

        public void Dispose() => _tick.Dispose();
    }
}
