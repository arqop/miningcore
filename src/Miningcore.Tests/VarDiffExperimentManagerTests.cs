using System;
using Miningcore.VarDiff;
using Xunit;

namespace Miningcore.Tests;

public class VarDiffExperimentManagerTests
{
    [Fact]
    public void AssignmentAndProfileEdits_AreVisibleToConnectedWorkerLookups()
    {
        var manager = new VarDiffExperimentManager();
        const string pool = "bitcoin";
        const int port = 3333;
        const string miner = "bc1qminer";
        const string worker = "worker-9";

        Assert.Equal(new VarDiffSamplingProfile(30, 10), manager.Resolve(pool, port, miner, worker));
        manager.SetProfiles(pool, port, new(12, 0), new(40, 20));
        Assert.Equal(new VarDiffSamplingProfile(12, 0), manager.Resolve(pool, port, miner, worker));

        manager.Assign(pool, port, miner, worker, VarDiffExperimentProfileName.Candidate);
        Assert.Equal(new VarDiffSamplingProfile(40, 20), manager.Resolve(pool, port, miner, worker));
        Assert.Equal(new VarDiffSamplingProfile(12, 0), manager.Resolve(pool, port, miner, "other"));

        manager.SetProfiles(pool, port, new(15, 0), new(60, 30));
        Assert.Equal(new VarDiffSamplingProfile(60, 30), manager.Resolve(pool, port, miner, worker));
        Assert.Equal(new VarDiffSamplingProfile(30, 10), manager.Resolve(pool, 3334, miner, worker));

        manager.RemoveAssignment(pool, port, miner, worker);
        Assert.Equal(new VarDiffSamplingProfile(15, 0), manager.Resolve(pool, port, miner, worker));
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(257, 0)]
    [InlineData(10, -1)]
    [InlineData(10, 1001)]
    public void InvalidProfileParameters_AreRejected(int sampleCount, double halfLifeShares)
    {
        var manager = new VarDiffExperimentManager();
        Assert.Throws<ArgumentOutOfRangeException>(() => manager.SetProfiles(
            "bitcoin", 3333, new(sampleCount, halfLifeShares), new(30, 10)));
    }
}
