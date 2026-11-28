using SnapShelf.Core.Models;
using SnapShelf.Core.Services;
using Xunit;

namespace SnapShelf.Core.Tests;

public sealed class ShakeDetectorTests
{
    [Fact]
    public void Feed_WhenNotDragging_NeverTriggers()
    {
        ShakeDetector detector = new();
        long t = 1000;
        for (int i = 0; i < 12; i++)
        {
            int x = (i % 2 == 0) ? 100 : 250;
            Assert.False(detector.Feed(x, 200, t + i * 40, isDragging: false));
        }
    }

    [Fact]
    public void Feed_StraightLineDrag_DoesNotTrigger()
    {
        ShakeDetector detector = new();
        long t = 1000;
        for (int i = 0; i < 20; i++)
        {
            Assert.False(detector.Feed(100 + i * 25, 200, t + i * 20, isDragging: true));
        }
    }

    [Fact]
    public void Feed_RapidBackAndForthDrag_TriggersOnceWithCooldown()
    {
        ShakeDetector detector = new() { Sensitivity = ShakeSensitivity.Balanced };
        int[] xs = [100, 180, 110, 185, 105, 190, 100];
        bool triggered = false;
        long t = 1000;

        foreach (int x in xs)
        {
            if (detector.Feed(x, 300, t, isDragging: true))
            {
                triggered = true;
                break;
            }
            t += 55;
        }

        Assert.True(triggered);

        // Immediate follow-up within cooldown window must not re-trigger
        Assert.False(detector.Feed(200, 300, t + 40, isDragging: true));
        Assert.False(detector.Feed(100, 300, t + 80, isDragging: true));
    }
}
