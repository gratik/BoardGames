using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// A two-player game clock. Nothing runs until the first move is made; after that, the clock of the
/// player to move runs, and whoever hands the turn over gains the increment. When a clock reaches zero
/// it stops and <c>flagged</c> is called (on a timer thread) with the player who ran out.
/// Thread-safe: moves arrive on a circuit, the time-out on the timer.
/// </summary>
public sealed class GameClock : IDisposable
{
    private readonly object _lock = new();
    private readonly TimeProvider _time;
    private readonly Action<Player> _flagged;
    private TimeSpan _x, _o;
    private Player _running = Player.None;
    private long _since;
    private ITimer? _timer;
    private bool _disposed;

    public GameClock(TimeControl control, TimeProvider time, Action<Player> flagged)
    {
        Control = control;
        _time = time;
        _flagged = flagged;
        _x = _o = control.Initial;
    }

    public TimeControl Control { get; }

    /// <summary>Whose clock is running, or <see cref="Player.None"/> before the first move and after the game.</summary>
    public Player Running { get { lock (_lock) return _running; } }

    /// <summary>The time <paramref name="player"/> has left, counting down live while their clock runs.</summary>
    public TimeSpan Remaining(Player player)
    {
        lock (_lock)
        {
            var left = player == Player.X ? _x : _o;
            if (player == _running) left -= _time.GetElapsedTime(_since);
            return left < TimeSpan.Zero ? TimeSpan.Zero : left;
        }
    }

    /// <summary>
    /// A move by <paramref name="mover"/> has been made and <paramref name="next"/> is to play. The mover's
    /// time is charged; if the turn passes, the mover gains the increment and the next player's clock starts.
    /// </summary>
    public void MoveMade(Player mover, Player next)
    {
        lock (_lock)
        {
            if (_disposed) return;
            if (_running == mover) Charge(mover);
            if (_running != Player.None || next != mover) // the first move starts the clock; it isn't timed
            {
                if (next != mover && _running == mover) Add(mover, Control.Increment);
                Start(next);
            }
        }
    }

    /// <summary>Stops both clocks (the game is over).</summary>
    public void Stop()
    {
        lock (_lock)
        {
            if (_running != Player.None) Charge(_running);
            _running = Player.None;
            _timer?.Dispose();
            _timer = null;
        }
    }

    /// <summary>Sets both players' remaining time, stopped (restoring a saved game); the next move restarts it.</summary>
    public void Set(TimeSpan x, TimeSpan o)
    {
        Stop();
        lock (_lock)
        {
            _x = Clamp(x);
            _o = Clamp(o);
        }
    }

    /// <summary>Restarts the clock for <paramref name="player"/>, e.g. after a saved game is restored mid-turn.</summary>
    public void Resume(Player player)
    {
        lock (_lock)
        {
            if (_disposed || _running != Player.None || player is not (Player.X or Player.O)) return;
            Start(player);
        }
    }

    private TimeSpan Clamp(TimeSpan t) => t < TimeSpan.Zero ? TimeSpan.Zero : t > Control.Initial * 4 ? Control.Initial * 4 : t;

    private void Charge(Player player) => Add(player, -_time.GetElapsedTime(_since));

    private void Add(Player player, TimeSpan amount)
    {
        if (player == Player.X) _x += amount; else _o += amount;
    }

    private void Start(Player player)
    {
        _running = player;
        _since = _time.GetTimestamp();
        var left = player == Player.X ? _x : _o;
        _timer?.Dispose();
        _timer = _time.CreateTimer(_ => Expire(player), null, left < TimeSpan.Zero ? TimeSpan.Zero : left, Timeout.InfiniteTimeSpan);
    }

    private void Expire(Player player)
    {
        lock (_lock)
        {
            if (_disposed || _running != player) return;
            var left = (player == Player.X ? _x : _o) - _time.GetElapsedTime(_since);
            if (left > TimeSpan.Zero) // woke a little early: wait for the rest
            {
                _timer?.Change(left, Timeout.InfiniteTimeSpan);
                return;
            }
            if (player == Player.X) _x = TimeSpan.Zero; else _o = TimeSpan.Zero;
            _running = Player.None;
        }
        _flagged(player);
    }

    public void Dispose()
    {
        lock (_lock)
        {
            _disposed = true;
            _running = Player.None;
            _timer?.Dispose();
            _timer = null;
        }
    }
}
