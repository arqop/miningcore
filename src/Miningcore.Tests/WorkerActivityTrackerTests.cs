using System;
using System.IO;
using System.Linq;
using Miningcore.Configuration;
using Miningcore.Mining;
using Xunit;

namespace Miningcore.Tests;

public class WorkerActivityTrackerTests
{
    [Fact]
    public void CacheDurationDefaultsToThirtyMinutes()
    {
        Assert.Equal(1800, new ClusterConfig().MinerActivityCacheDurationSeconds);
    }

    [Fact]
    public void IdentityIncludesPoolMinerAndWorkerButNotUserAgent()
    {
        var tracker = new WorkerActivityTracker(new ClusterConfig { MinerActivityCacheDurationSeconds = 1800 });
        var first = Context("address", "rig1", "bitaxe/v1");
        tracker.Update("btc", "one", 3333, first);
        var firstKey = Assert.Single(tracker.GetPool("btc")).IdentityKey;

        tracker.Update("btc", "two", 3333, Context("address", "rig1", "bitaxe/v2"));
        var second = tracker.GetPool("btc");
        Assert.Equal(firstKey, second.Single(x => x.ConnectionId == "two").IdentityKey);
        Assert.All(second, x => Assert.True(x.Ambiguous));

        tracker.Update("btc", "three", 3333, Context("address", "rig2", "bitaxe/v2"));
        Assert.NotEqual(firstKey, tracker.GetPool("btc").Single(x => x.ConnectionId == "three").IdentityKey);
        tracker.Update("other", "four", 3333, Context("address", "rig1", "bitaxe/v2"));
        Assert.NotEqual(firstKey, Assert.Single(tracker.GetPool("other")).IdentityKey);
    }

    [Fact]
    public void ZeroRetentionRemovesDisconnectedSessions()
    {
        var tracker = new WorkerActivityTracker(new ClusterConfig { MinerActivityCacheDurationSeconds = 0 });
        tracker.Update("btc", "one", 3333, Context("address", "", "bitaxe/v1"));
        tracker.Disconnect("one");
        tracker.Update("btc", "two", 3333, Context("another", "", "bitaxe/v1"));
        Assert.DoesNotContain(tracker.GetPool("btc"), x => x.ConnectionId == "one");
    }

    [Fact]
    public void ReconnectRestoresTheLastUnambiguousDisconnectedDifficulty()
    {
        var tracker = new WorkerActivityTracker(new ClusterConfig { MinerActivityCacheDurationSeconds = 1800 });
        tracker.Update("btc", "old", 3333, Context("address", "rig", "bitaxe/v1"));
        var oldContext = Context("address", "rig", "bitaxe/v1");
        oldContext.Difficulty = 4321;
        tracker.Update("btc", "old", 3333, oldContext);
        tracker.Disconnect("old");

        Assert.True(tracker.TryGetReconnectDifficulty("btc", "address", "rig", out var difficulty));
        Assert.Equal(4321, difficulty);
        Assert.False(tracker.TryGetReconnectDifficulty("btc", "address", "other", out _));
    }

    [Fact]
    public void PersistedReconnectDifficultySurvivesTrackerRestart()
    {
        var path = Path.Combine(Path.GetTempPath(), $"miningcore-worker-cache-{Guid.NewGuid():N}.json");
        var config = new ClusterConfig
        {
            MinerActivityCacheDurationSeconds = 1800,
            MinerActivityCacheFile = path
        };

        try
        {
            using(var tracker = new WorkerActivityTracker(config))
            {
                var context = Context("address", "rig", "bitaxe/v1");
                context.Difficulty = 4321;
                tracker.Update("btc", "old", 3333, context);
                tracker.Disconnect("old");
            }

            var persistedText = File.ReadAllText(path);
            Assert.False(persistedText.Contains("address", StringComparison.Ordinal));
            Assert.False(persistedText.Contains("rig", StringComparison.Ordinal));

            using var restarted = new WorkerActivityTracker(config);
            Assert.True(restarted.TryGetReconnectDifficulty("btc", "address", "rig", out var difficulty));
            Assert.Equal(4321, difficulty);
        }
        finally
        {
            if(File.Exists(path))
                File.Delete(path);
        }
    }

    [Fact]
    public void ActiveDifficultySurvivesTrackerShutdown()
    {
        var path = Path.Combine(Path.GetTempPath(), $"miningcore-worker-cache-{Guid.NewGuid():N}.json");
        var config = new ClusterConfig
        {
            MinerActivityCacheDurationSeconds = 1800,
            MinerActivityCacheFile = path
        };

        try
        {
            using(var tracker = new WorkerActivityTracker(config))
            {
                var context = Context("address", "rig", "bitaxe/v1");
                context.Difficulty = 4321;
                tracker.Update("btc", "old", 3333, context);
            }

            using var restarted = new WorkerActivityTracker(config);
            Assert.True(restarted.TryGetReconnectDifficulty("btc", "address", "rig", out var difficulty));
            Assert.Equal(4321, difficulty);
        }
        finally
        {
            if(File.Exists(path))
                File.Delete(path);
        }
    }

    [Fact]
    public void CachedReconnectDifficultyOverridesTheMinerStartupSuggestion()
    {
        var context = new WorkerContextBase { Difficulty = 2500, CachedReconnectDifficulty = 4321 };

        Assert.True(context.ApplyCachedReconnectDifficulty(out var effectiveDifficulty));
        Assert.Equal(4321, effectiveDifficulty);
        Assert.Equal(4321, context.Difficulty);
    }

    [Fact]
    public void MissingCachedReconnectDifficultyLeavesTheMinerSeedAvailable()
    {
        var context = new WorkerContextBase { Difficulty = 2500 };

        Assert.False(context.ApplyCachedReconnectDifficulty(out _));
        Assert.Equal(2500, context.Difficulty);
    }

    private static WorkerContextBase Context(string miner, string worker, string userAgent) => new()
    {
        IsAuthorized = true,
        Miner = miner,
        Worker = worker,
        UserAgent = userAgent,
        Difficulty = 100,
        LastActivity = DateTime.UtcNow
    };
}
