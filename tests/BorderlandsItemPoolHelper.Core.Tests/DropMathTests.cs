using System;
using Xunit;

namespace BorderlandsItemPoolHelper.Core.Tests;

public sealed class DropMathTests
{
    [Theory]
    [InlineData(0.05, 0.5, 14)]
    [InlineData(0.05, 0.9, 45)]
    public void KillsForConfidence_ReturnsExpectedKills(double perKillChance, double confidence, int expected)
    {
        int actual = DropMath.KillsForConfidence((decimal)perKillChance, confidence);

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void KillsForConfidence_GuaranteedDrop_ReturnsOne()
    {
        int actual = DropMath.KillsForConfidence(1m, 0.9);

        Assert.Equal(1, actual);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-0.1)]
    [InlineData(1.1)]
    public void KillsForConfidence_InvalidPerKillChance_Throws(double perKillChance)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => DropMath.KillsForConfidence((decimal)perKillChance, 0.5));
    }

    [Theory]
    [InlineData(1.0)]
    [InlineData(0.0)]
    [InlineData(double.NaN)]
    public void KillsForConfidence_InvalidConfidence_Throws(double confidence)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => DropMath.KillsForConfidence(0.1m, confidence));
    }

    [Fact]
    public void ChanceAfterKills_ZeroKills_ReturnsZero()
    {
        decimal actual = DropMath.ChanceAfterKills(0.1m, 0);

        Assert.Equal(0m, actual);
    }

    [Fact]
    public void ChanceAfterKills_TwoKillsAtHalf_ReturnsThreeQuarters()
    {
        decimal actual = DropMath.ChanceAfterKills(0.5m, 2);

        Assert.Equal(0.75m, actual);
    }

    [Fact]
    public void ChanceAfterKills_NegativeKills_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => DropMath.ChanceAfterKills(0.5m, -1));
    }

    [Fact]
    public void ChanceAfterKills_NegativePerKillChance_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => DropMath.ChanceAfterKills(-0.1m, 2));
    }
}

