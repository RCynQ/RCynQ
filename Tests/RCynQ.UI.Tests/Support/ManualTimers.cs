namespace RCynQ.UI.Tests.Support;

/// <summary>
/// A clock whose time and timers move only when a test moves them: waits made with it
/// (<see cref="Task.Delay(TimeSpan, TimeProvider, CancellationToken)"/>) end when the test advances the clock past them.
/// </summary>
public sealed class ManualTimers : TimeProvider
{
    /// <summary>Guards the time and the timers.</summary>
    private readonly object _sync = new();

    /// <summary>The timers that may still fire.</summary>
    private readonly List<ManualTimer> _timers = new();

    /// <summary>The time since the start of the clock, in ticks.</summary>
    private long _elapsed;

    /// <inheritdoc />
    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    /// <summary>
    /// Gets the number of timers that wait to fire.
    /// </summary>
    public int Armed
    {
        get
        {
            lock (_sync)
            {
                return _timers.Count(timer => timer.DueAt is not null);
            }
        }
    }

    /// <summary>
    /// Tells whether a timer waits to fire exactly this long from now: which wait a waiting caller is in.
    /// </summary>
    /// <param name="remaining">The time left until the timer fires.</param>
    /// <returns><see langword="true"/> when such a timer is armed.</returns>
    public bool IsDueIn(TimeSpan remaining)
    {
        lock (_sync)
        {
            return _timers.Any(timer => timer.DueAt == _elapsed + remaining.Ticks);
        }
    }

    /// <inheritdoc />
    public override long GetTimestamp()
    {
        lock (_sync)
        {
            return _elapsed;
        }
    }

    /// <inheritdoc />
    public override DateTimeOffset GetUtcNow() => DateTimeOffset.UnixEpoch + TimeSpan.FromTicks(GetTimestamp());

    /// <inheritdoc />
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = new ManualTimer(this, callback, state);
        lock (_sync)
        {
            _timers.Add(timer);
        }

        timer.Change(dueTime, period);
        return timer;
    }

    /// <summary>
    /// Moves the clock forward and fires the timers that became due, outside the lock.
    /// </summary>
    /// <param name="by">How far.</param>
    public void Advance(TimeSpan by)
    {
        var due = new List<ManualTimer>();
        lock (_sync)
        {
            _elapsed += by.Ticks;
            foreach (var timer in _timers.Where(timer => timer.DueAt is { } at && at <= _elapsed))
            {
                due.Add(timer);
                timer.DueAt = timer.Period is { } period ? timer.DueAt + period : null;
            }
        }

        foreach (var timer in due)
        {
            timer.Fire();
        }
    }

    /// <summary>
    /// A timer of the clock.
    /// </summary>
    private sealed class ManualTimer : ITimer
    {
        /// <summary>The clock.</summary>
        private readonly ManualTimers _owner;

        /// <summary>What the timer calls.</summary>
        private readonly TimerCallback _callback;

        /// <summary>The argument of the call.</summary>
        private readonly object? _state;

        /// <summary>
        /// Initializes a new instance of the <see cref="ManualTimer"/> class.
        /// </summary>
        /// <param name="owner">The clock.</param>
        /// <param name="callback">What the timer calls.</param>
        /// <param name="state">The argument of the call.</param>
        public ManualTimer(ManualTimers owner, TimerCallback callback, object? state)
        {
            _owner = owner;
            _callback = callback;
            _state = state;
        }

        /// <summary>Gets or sets when the timer fires next, in ticks of the clock, or <see langword="null"/> when it does not.</summary>
        public long? DueAt { get; set; }

        /// <summary>Gets the period in ticks, or <see langword="null"/> for a timer that fires once.</summary>
        public long? Period { get; private set; }

        /// <inheritdoc />
        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            lock (_owner._sync)
            {
                DueAt = dueTime == Timeout.InfiniteTimeSpan ? null : _owner._elapsed + dueTime.Ticks;
                Period = period == Timeout.InfiniteTimeSpan || period == TimeSpan.Zero ? null : period.Ticks;
            }

            return true;
        }

        /// <summary>
        /// Calls the callback.
        /// </summary>
        public void Fire() => _callback(_state);

        /// <inheritdoc />
        public void Dispose()
        {
            lock (_owner._sync)
            {
                DueAt = null;
                _owner._timers.Remove(this);
            }
        }

        /// <inheritdoc />
        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
