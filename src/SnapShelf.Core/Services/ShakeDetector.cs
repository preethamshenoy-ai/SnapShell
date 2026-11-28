using SnapShelf.Core.Models;

namespace SnapShelf.Core.Services;

/// <summary>
/// Stateful velocity-reversal detector for mouse drag-shake gestures.
/// Designed to run inside WH_MOUSE_LL callbacks with O(1) allocation per sample.
/// </summary>
public sealed class ShakeDetector
{
    private readonly record struct Sample(int X, int Y, long TimestampMs);

    private readonly Queue<Sample> _samples = new();
    private long? _lastTriggerMs;
    private int _lastSignX;
    private int _lastSignY;
    private int _lastAnchorX;
    private int _lastAnchorY;
    private bool _hasAnchor;
    private readonly List<long> _reversalTimestamps = [];

    public ShakeSensitivity Sensitivity { get; set; } = ShakeSensitivity.Balanced;

    public void Reset()
    {
        _samples.Clear();
        _reversalTimestamps.Clear();
        _lastSignX = 0;
        _lastSignY = 0;
        _hasAnchor = false;
    }

    /// <summary>
    /// Feeds a pointer sample. Returns true when a valid drag-shake gesture is detected.
    /// </summary>
    public bool Feed(int x, int y, long timestampMs, bool isDragging)
    {
        if (!isDragging)
        {
            if (_samples.Count > 0 || _hasAnchor)
            {
                Reset();
            }
            return false;
        }

        if (_lastTriggerMs.HasValue && timestampMs - _lastTriggerMs.Value < 900)
        {
            return false;
        }

        var (minSegmentPx, windowMs, requiredReversals) = Sensitivity switch
        {
            ShakeSensitivity.Low => (42, 520L, 4),
            ShakeSensitivity.High => (22, 650L, 3),
            _ => (30, 580L, 3)
        };

        _samples.Enqueue(new Sample(x, y, timestampMs));
        while (_samples.Count > 0 && timestampMs - _samples.Peek().TimestampMs > windowMs)
        {
            _samples.Dequeue();
        }

        if (!_hasAnchor)
        {
            _lastAnchorX = x;
            _lastAnchorY = y;
            _hasAnchor = true;
            return false;
        }

        int dx = x - _lastAnchorX;
        int dy = y - _lastAnchorY;

        bool reversed = false;

        if (Math.Abs(dx) >= minSegmentPx)
        {
            int signX = Math.Sign(dx);
            if (_lastSignX != 0 && signX != _lastSignX)
            {
                reversed = true;
            }
            _lastSignX = signX;
            _lastAnchorX = x;
        }

        if (Math.Abs(dy) >= minSegmentPx)
        {
            int signY = Math.Sign(dy);
            if (_lastSignY != 0 && signY != _lastSignY)
            {
                reversed = true;
            }
            _lastSignY = signY;
            _lastAnchorY = y;
        }

        if (reversed)
        {
            _reversalTimestamps.Add(timestampMs);
        }

        _reversalTimestamps.RemoveAll(t => timestampMs - t > windowMs);

        if (_reversalTimestamps.Count >= requiredReversals)
        {
            _lastTriggerMs = timestampMs;
            Reset();
            return true;
        }

        return false;
    }
}
