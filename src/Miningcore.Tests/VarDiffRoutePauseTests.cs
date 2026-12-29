using System;
using Miningcore.Configuration;
using Miningcore.Mining;
using Miningcore.Tests.Util;
using Miningcore.Time;
using Miningcore.VarDiff;
using Xunit;

namespace Miningcore.Tests;

public class VarDiffRoutePauseTests
{
    [Fact]
    public void PauseResume_ExcludesInactiveTimeFromIdleAndShareIntervals()
    {
        var (worker, options, clock, time) = Fixture();
        options.TargetTime = 10;
        options.RetargetTime = 1;
        options.VariancePercent = 0;

        time.AdvanceMonotonic(TimeSpan.FromSeconds(5));
        VarDiffManager.Pause(worker);
        time.AdvanceMonotonic(TimeSpan.FromSeconds(90));

        Assert.True(worker.VarDiff.IsRoutePaused);
        Assert.Null(VarDiffManager.IdleUpdate(worker, options, clock));
        Assert.Equal(10, worker.Difficulty);

        VarDiffManager.Resume(worker);
        Assert.False(worker.VarDiff.IsRoutePaused);
        time.AdvanceMonotonic(TimeSpan.FromSeconds(5));

        // Five active seconds before pause plus five after resume form a ten
        // second sample. The 90 seconds away from this route are excluded.
        Assert.Null(VarDiffManager.Update(worker, options, clock));
        Assert.Equal(10, worker.Difficulty);
    }

    [Fact]
    public void AcceptedLateShareDuringPause_IsIncludedUsingActiveTime()
    {
        var (worker, options, clock, time) = Fixture();
        options.TargetTime = 10;
        options.RetargetTime = 1;
        options.VariancePercent = 0;

        time.AdvanceMonotonic(TimeSpan.FromSeconds(5));
        VarDiffManager.Pause(worker);
        time.AdvanceMonotonic(TimeSpan.FromSeconds(90));

        // This represents a share already in flight on the upstream TCP stream.
        Assert.Null(VarDiffManager.Update(worker, options, clock));
        Assert.Equal(10, worker.Difficulty);

        VarDiffManager.Resume(worker);
        Assert.Single(worker.VarDiff.TimeBuffer);
        Assert.Equal(5, worker.VarDiff.TimeBuffer[0], 9);

        time.AdvanceMonotonic(TimeSpan.FromSeconds(5));
        Assert.Equal(20, VarDiffManager.Update(worker, options, clock));
    }

    [Fact]
    public void AcceptedLateShareDuringPause_IsIncludedInConfiguredEstimator()
    {
        var (worker, options, clock, time) = Fixture();
        options.TargetTime = 10;
        options.RetargetTime = 1;
        options.VariancePercent = 0;
        var profile = new VarDiffSamplingProfile(8, 4);

        time.AdvanceMonotonic(TimeSpan.FromSeconds(5));
        VarDiffManager.Pause(worker);
        time.AdvanceMonotonic(TimeSpan.FromSeconds(90));
        Assert.Null(VarDiffManager.Update(worker, options, clock, samplingProfile: profile));

        VarDiffManager.Resume(worker, profile);

        Assert.Single(worker.VarDiff.EstimatorSamples);
        Assert.Equal(5, worker.VarDiff.EstimatorSamples[0].ElapsedSeconds, 9);
        Assert.Equal(10, worker.VarDiff.EstimatorSamples[0].Difficulty);
    }

    private static (WorkerContextBase Worker, VarDiffConfig Options, MockMasterClock Clock, ManualTimeProvider Time)
        Fixture()
    {
        var clock = new MockMasterClock { CurrentTime = DateTime.UnixEpoch.AddSeconds(1000) };
        var options = new VarDiffConfig { MinDiff = 1, TargetTime = 10, RetargetTime = 10, VariancePercent = 0 };
        var worker = new WorkerContextBase();
        var time = new ManualTimeProvider();
        worker.Init(10, options, clock, time);
        worker.VarDiff.LastShareTimestamp = time.GetTimestamp();
        worker.VarDiff.LastRetargetTimestamp = time.GetTimestamp();
        return (worker, options, clock, time);
    }
}
