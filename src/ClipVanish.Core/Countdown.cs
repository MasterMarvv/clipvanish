namespace ClipVanish.Core;

/// <summary>
/// Time left until the clipboard has to be cleared. The clock is passed in as milliseconds and must
/// keep running during sleep, so that a screenshot does not survive closing the laptop lid.
/// </summary>
public sealed class Countdown(Func<long> clock)
{
    private long _end;
    private long _total;

    public bool IsRunning { get; private set; }

    public long MillisecondsLeft => IsRunning ? Math.Max(0, _end - clock()) : 0;

    public int SecondsLeft => (int)((MillisecondsLeft + 999) / 1000);

    /// <summary>1 at the start, 0 when due.</summary>
    public double Fraction => IsRunning && _total > 0 ? Math.Clamp((double)MillisecondsLeft / _total, 0, 1) : 0;

    public bool IsDue => IsRunning && MillisecondsLeft == 0;

    public void Start(TimeSpan total) => Start(total, total);

    public void Start(TimeSpan total, TimeSpan left)
    {
        _total = (long)total.TotalMilliseconds;
        _end = clock() + (long)left.TotalMilliseconds;
        IsRunning = true;
    }

    public void ExpireNow()
    {
        if (IsRunning) _end = clock();
    }

    public void Stop() => IsRunning = false;
}
