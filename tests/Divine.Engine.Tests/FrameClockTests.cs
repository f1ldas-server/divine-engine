using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Divine.Engine.Tests;

[TestClass]
public sealed class FrameClockTests
{
    private sealed class ManualTime : TimeProvider
    {
        private long _ticks;
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => _ticks;
        public void Advance(long ticks) => _ticks += ticks;
    }

    [TestMethod]
    public void FpsCountsIntervalsOverActualElapsedTime()
    {
        var time = new ManualTime();
        var clock = new FrameClock(time);
        Assert.IsFalse(clock.Presented());
        Assert.AreEqual(new FrameTiming(1, TimeSpan.Zero, 0), clock.Current);

        time.Advance(2_000_000);
        Assert.IsFalse(clock.Presented());
        Assert.AreEqual(TimeSpan.FromMilliseconds(200), clock.Current.Delta);
        time.Advance(6_000_000);
        Assert.IsTrue(clock.Presented());
        Assert.AreEqual(new FrameTiming(3, TimeSpan.FromMilliseconds(600), 2.5), clock.Current);

        time.Advance(1_000_000);
        Assert.IsFalse(clock.Presented());
        Assert.AreEqual(2.5, clock.Current.FramesPerSecond);
        time.Advance(4_000_000);
        Assert.IsTrue(clock.Presented());
        Assert.AreEqual(4.0, clock.Current.FramesPerSecond);
    }

    [TestMethod]
    public void ResumeExcludesIdleTimeAndRetainsFrameNumber()
    {
        var time = new ManualTime();
        var clock = new FrameClock(time) { Limit = 60 };
        clock.Presented();
        time.Advance(TimeSpan.TicksPerSecond);
        clock.Presented();
        clock.Reset();
        time.Advance(TimeSpan.TicksPerHour);
        Assert.AreEqual(TimeSpan.Zero, clock.Remaining);
        Assert.IsFalse(clock.Presented());
        Assert.AreEqual(new FrameTiming(3, TimeSpan.Zero, 0), clock.Current);
    }

    [TestMethod]
    public void LimitAccountsForWorkAndDoesNotBankLateFrames()
    {
        var time = new ManualTime();
        var clock = new FrameClock(time) { Limit = 144 };
        Assert.AreEqual(TimeSpan.Zero, clock.Remaining);
        clock.Presented();
        Assert.AreEqual(TimeSpan.FromTicks(69_445), clock.Remaining);
        time.Advance(60_000);
        Assert.AreEqual(TimeSpan.FromTicks(9_445), clock.Remaining);
        time.Advance(TimeSpan.TicksPerSecond);
        Assert.AreEqual(TimeSpan.Zero, clock.Remaining);
        clock.Presented();
        Assert.AreEqual(TimeSpan.FromTicks(69_445), clock.Remaining);
    }

    [TestMethod]
    public void VSyncAndUnlimitedModesDoNotAddSoftwareDelays()
    {
        var clock = new FrameClock(new ManualTime());
        Assert.IsNull(clock.Limit);
        clock.Presented();
        Assert.AreEqual(TimeSpan.Zero, clock.Remaining);
        clock.Limit = 60;
        clock.Presented();
        clock.Limit = 0;
        clock.Presented();
        Assert.AreEqual(TimeSpan.Zero, clock.Remaining);
        Assert.AreEqual(TimeSpan.Zero, clock.Current.Delta);
        Assert.AreEqual(0.0, clock.Current.FramesPerSecond);
    }

    [TestMethod]
    public void InvalidLimitsLeaveTheExistingSettingIntact()
    {
        var clock = new FrameClock(new ManualTime()) { Limit = 60 };
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => clock.Limit = -1);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => clock.Limit = 1001);
        Assert.AreEqual(60, clock.Limit);
    }
}
