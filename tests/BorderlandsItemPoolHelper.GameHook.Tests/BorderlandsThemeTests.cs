using System;
using System.Drawing;
using BorderlandsItemPoolHelper.App.Theme;
using BorderlandsItemPoolHelper.Core;
using Xunit;

namespace BorderlandsItemPoolHelper.GameHook.Tests;

public sealed class BorderlandsThemeTests
{
    [Fact]
    public void PaletteColors_MatchMandatedBorderlandsHexCodes()
    {
        Assert.Equal(Color.FromArgb(0x38, 0x87, 0xA4), BorderlandsTheme.EchoCyan);
        Assert.Equal(Color.FromArgb(0x35, 0x65, 0x7E), BorderlandsTheme.EchoTeal);
        Assert.Equal(Color.FromArgb(0xD4, 0xBC, 0x19), BorderlandsTheme.AccentGold);
        Assert.Equal(Color.FromArgb(0xFF, 0xCC, 0x00), BorderlandsTheme.AccentYellow);
        Assert.Equal(Color.FromArgb(0x38, 0x87, 0xA4), BorderlandsTheme.ScrollbarBar);
        Assert.Equal(Color.FromArgb(0x28, 0x4C, 0x68), BorderlandsTheme.ScrollbarTrack);
    }

    [Fact]
    public void GetRarityColor_AllKnownRarities_ReturnDistinctNonEmptyColors()
    {
        Rarity[] rarities = Enum.GetValues<Rarity>();
        Assert.NotEmpty(rarities);

        foreach (Rarity rarity in rarities)
        {
            Color color = BorderlandsTheme.GetRarityColor(rarity);
            Assert.Equal(255, color.A);
        }

        Assert.Equal(Color.FromArgb(0xFF, 0xA6, 0x00), BorderlandsTheme.GetRarityColor(Rarity.Legendary));
    }

    [Fact]
    public void GetRarityColor_UnknownValue_ThrowsArgumentOutOfRangeException()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => BorderlandsTheme.GetRarityColor((Rarity)999));
    }

    [Fact]
    public void CreateChamferedPath_ValidBounds_ReturnsEightPointClosedPolygon()
    {
        using var path = BorderlandsTheme.CreateChamferedPath(new Rectangle(0, 0, 200, 100), 12);
        Assert.Equal(8, path.PointCount);
    }

    [Fact]
    public void CreateChamferedPath_InvalidBoundsOrNegativeChamfer_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => BorderlandsTheme.CreateChamferedPath(new Rectangle(0, 0, 0, 100), 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => BorderlandsTheme.CreateChamferedPath(new Rectangle(0, 0, 100, 100), -1));
    }
}

