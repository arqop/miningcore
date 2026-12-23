using System;
using Miningcore.Blockchain.Equihash;
using Miningcore.Configuration;
using Xunit;

namespace Miningcore.Tests.Blockchain.Equihash;

public class EquihashTargetTests
{
    [Theory]
    [InlineData(1, "1000")]
    [InlineData(1.5, "0aaa")]
    [InlineData(0.5, "2000")]
    [InlineData(1d / 1024, "400000")]
    public void EncodesTheFloorOfTheExactTarget(double difficulty, string target)
    {
        var network = new EquihashCoinTemplate.EquihashNetworkParams { Diff1 = "1000" };
        Assert.Equal(target.PadLeft(64, '0'), EquihashUtils.EncodeTarget(difficulty, network));
    }

    [Fact]
    public void RejectsDifficultyWhoseExactTargetRoundsToZero()
    {
        var network = new EquihashCoinTemplate.EquihashNetworkParams { Diff1 = "1000" };
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            EquihashUtils.EncodeTarget(double.MaxValue, network));
    }

    [Fact]
    public void SaturatesRatherThanWrappingAtTheWireLimit()
    {
        var network = new EquihashCoinTemplate.EquihashNetworkParams { Diff1 = "1000" };
        Assert.Equal(new string('f', 64), EquihashUtils.EncodeTarget(double.Epsilon, network));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void RejectsInvalidDifficulty(double difficulty)
    {
        var network = new EquihashCoinTemplate.EquihashNetworkParams { Diff1 = "1000" };
        Assert.Throws<ArgumentOutOfRangeException>(() => EquihashUtils.EncodeTarget(difficulty, network));
    }
}
