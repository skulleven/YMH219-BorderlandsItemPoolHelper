using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using Avalonia;
using BorderlandsItemPoolHelper.App.Linux.Gpu;
using BorderlandsItemPoolHelper.App.Linux.Views;
using BorderlandsItemPoolHelper.App.Linux.Wayland;
using BorderlandsItemPoolHelper.Core;

namespace BorderlandsItemPoolHelper.App.Linux.Tests;

public sealed class WaylandAndGpuTests
{
    [Fact]
    public void WaylandMessageWriter_EncodesHeaderAndPayloadWith4ByteStringPadding()
    {
        var writer = new WaylandMessageWriter();
        writer.WriteUInt(42u);
        writer.WriteString("zwlr_layer_shell_v1");
        writer.WriteInt(-1);

        byte[] buffer = writer.Build(objectId: 6, opcode: 0);

        Assert.Equal(40, buffer.Length);
        Assert.Equal(6u, BinaryPrimitives.ReadUInt32LittleEndian(buffer.AsSpan(0, 4)));
        Assert.Equal((40u << 16) | 0u, BinaryPrimitives.ReadUInt32LittleEndian(buffer.AsSpan(4, 4)));

        Assert.True(WaylandMessageReader.TryReadMessage(buffer, out WaylandIncomingMessage msg, out int consumed));
        Assert.Equal(6u, msg.ObjectId);
        Assert.Equal((ushort)0, msg.Opcode);
        Assert.Equal(40, consumed);

        int offset = 0;
        Assert.Equal(42u, WaylandMessageReader.ReadUInt(msg.Payload, ref offset));
        Assert.Equal("zwlr_layer_shell_v1", WaylandMessageReader.ReadString(msg.Payload, ref offset));
        Assert.Equal(-1, WaylandMessageReader.ReadInt(msg.Payload, ref offset));
        Assert.Equal(msg.Payload.Length, offset);
    }

    [Fact]
    public void WaylandMessageReader_TruncatedBuffer_ReturnsFalse()
    {
        byte[] partialHeader = new byte[7];
        Assert.False(WaylandMessageReader.TryReadMessage(partialHeader, out _, out int consumedHeader));
        Assert.Equal(0, consumedHeader);

        byte[] shortPayload = new byte[12];
        BinaryPrimitives.WriteUInt32LittleEndian(shortPayload.AsSpan(0, 4), 1u);
        BinaryPrimitives.WriteUInt32LittleEndian(shortPayload.AsSpan(4, 4), (20u << 16) | 0u);
        Assert.False(WaylandMessageReader.TryReadMessage(shortPayload, out _, out int consumedPayload));
        Assert.Equal(0, consumedPayload);
    }

    [Theory]
    [InlineData(OverlayCorner.TopRight, 9u)]
    [InlineData(OverlayCorner.TopLeft, 5u)]
    [InlineData(OverlayCorner.BottomRight, 10u)]
    [InlineData(OverlayCorner.BottomLeft, 6u)]
    public void WaylandLayerShellSurface_GetAnchorMask_ReturnsExpectedBits(OverlayCorner corner, uint expectedMask)
    {
        Assert.Equal(expectedMask, WaylandLayerShellSurface.GetAnchorMask(corner));
    }

    [Theory]
    [InlineData(0u, false)]
    [InlineData(1u, true)]
    [InlineData(2u, false)]
    [InlineData(3u, true)]
    [InlineData(4u, false)]
    [InlineData(7u, true)]
    public void WaylandLayerShellSurface_HasPointerCapability_ChecksPointerBit(uint capabilities, bool expected)
    {
        Assert.Equal(expected, WaylandLayerShellSurface.HasPointerCapability(capabilities));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(256, 1)]
    [InlineData(25600, 100)]
    [InlineData(-256, -1)]
    [InlineData(-25600, -100)]
    [InlineData(384, 1)]
    [InlineData(-384, -2)]
    public void WaylandLayerShellSurface_FixedToInt_Converts24_8FixedPoint(int wlFixed, int expected)
    {
        Assert.Equal(expected, WaylandLayerShellSurface.FixedToInt(wlFixed));
    }

    [Theory]
    [InlineData(100, 100, 50, -30, 150, 70)]
    [InlineData(10, 20, -50, -50, 0, 0)]
    [InlineData(0, 0, 0, 0, 0, 0)]
    [InlineData(200, 150, -200, 100, 0, 250)]
    public void WaylandLayerShellSurface_ApplyDragDelta_ClampsNegativeMarginsToZero(
        int currentLeft,
        int currentTop,
        int dx,
        int dy,
        int expectedLeft,
        int expectedTop)
    {
        (int left, int top) = WaylandLayerShellSurface.ApplyDragDelta(currentLeft, currentTop, dx, dy);
        Assert.Equal(expectedLeft, left);
        Assert.Equal(expectedTop, top);
    }

    [Theory]
    [InlineData("0x8086", GpuVendor.Intel)]
    [InlineData("0x10de", GpuVendor.Nvidia)]
    [InlineData(" 0x10DE \n", GpuVendor.Nvidia)]
    [InlineData("0x1002", GpuVendor.Amd)]
    [InlineData("0x1234", GpuVendor.Unknown)]
    [InlineData("", GpuVendor.Unknown)]
    [InlineData(null, GpuVendor.Unknown)]
    public void LinuxGpuConfiguration_ParseVendorId_RecognizesIntelNvidiaAmdAndUnknown(string? vendorHex, GpuVendor expected)
    {
        Assert.Equal(expected, LinuxGpuConfiguration.ParseVendorId(vendorHex));
    }

    [Fact]
    public void LinuxGpuConfiguration_ClassifyTopology_DetectsHybridNvidiaIntel()
    {
        DrmGpuDevice[] devices =
        [
            new("card0", GpuVendor.Intel, "0x8086", IsBootVga: true),
            new("card1", GpuVendor.Nvidia, "0x10de", IsBootVga: false),
        ];

        Assert.Equal(GpuTopology.HybridNvidiaIntel, LinuxGpuConfiguration.ClassifyTopology(devices));
    }

    [Fact]
    public void LinuxGpuConfiguration_ClassifyTopology_DetectsHybridNvidiaAmdAndSingleGpus()
    {
        Assert.Equal(
            GpuTopology.HybridNvidiaAmd,
            LinuxGpuConfiguration.ClassifyTopology(
            [
                new("card0", GpuVendor.Amd, "0x1002", IsBootVga: true),
                new("card1", GpuVendor.Nvidia, "0x10de", IsBootVga: false),
            ]));

        Assert.Equal(
            GpuTopology.SingleNvidia,
            LinuxGpuConfiguration.ClassifyTopology([new("card0", GpuVendor.Nvidia, "0x10de", IsBootVga: true)]));

        Assert.Equal(
            GpuTopology.SingleIntel,
            LinuxGpuConfiguration.ClassifyTopology([new("card0", GpuVendor.Intel, "0x8086", IsBootVga: true)]));

        Assert.Equal(
            GpuTopology.SingleAmd,
            LinuxGpuConfiguration.ClassifyTopology([new("card0", GpuVendor.Amd, "0x1002", IsBootVga: true)]));

        Assert.Equal(GpuTopology.Unknown, LinuxGpuConfiguration.ClassifyTopology(Array.Empty<DrmGpuDevice>()));
    }

    [Theory]
    [InlineData("555.58.02\n", 555)]
    [InlineData("565.77", 565)]
    [InlineData("535.183.01", 535)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void LinuxGpuConfiguration_ParseNvidiaDriverMajor_ParsesVersion(string? input, int? expected)
    {
        Assert.Equal(expected, LinuxGpuConfiguration.ParseNvidiaDriverMajor(input));
    }

    [Fact]
    public void LinuxGpuConfiguration_ParsePreference_CliOverridesEnv()
    {
        Assert.Equal(GpuPreference.NvidiaOffload, LinuxGpuConfiguration.ParsePreference(["--gpu=nvidia"], "integrated"));
        Assert.Equal(GpuPreference.Integrated, LinuxGpuConfiguration.ParsePreference(["--gpu", "intel"], "nvidia"));
        Assert.Equal(GpuPreference.Software, LinuxGpuConfiguration.ParsePreference(["--gpu=software"], "nvidia"));
        Assert.Equal(GpuPreference.Integrated, LinuxGpuConfiguration.ParsePreference([], "integrated"));
        Assert.Equal(GpuPreference.Auto, LinuxGpuConfiguration.ParsePreference([], null));
    }

    [Fact]
    public void LinuxGpuConfiguration_BuildX11PlatformOptions_HybridAutoPrefersSoftwareFirst()
    {
        var hybridProfile = new GpuProfile(
            GpuTopology.HybridNvidiaIntel,
            [
                new("card0", GpuVendor.Intel, "0x8086", IsBootVga: true),
                new("card1", GpuVendor.Nvidia, "0x10de", IsBootVga: false),
            ],
            565,
            ExplicitSyncSupported: true,
            PrimeOffloadEnvActive: false,
            "Hybrid Intel + NVIDIA");

        X11PlatformOptions auto = LinuxGpuConfiguration.BuildX11PlatformOptions(hybridProfile, GpuPreference.Auto);
        Assert.NotNull(auto.RenderingMode);
        Assert.Equal(X11RenderingMode.Software, auto.RenderingMode[0]);

        X11PlatformOptions offload = LinuxGpuConfiguration.BuildX11PlatformOptions(hybridProfile, GpuPreference.NvidiaOffload);
        Assert.NotNull(offload.RenderingMode);
        Assert.Equal(X11RenderingMode.Glx, offload.RenderingMode[0]);

        X11PlatformOptions software = LinuxGpuConfiguration.BuildX11PlatformOptions(hybridProfile, GpuPreference.Software);
        Assert.NotNull(software.RenderingMode);
        Assert.Single(software.RenderingMode);
        Assert.Equal(X11RenderingMode.Software, software.RenderingMode[0]);
    }

    [Fact]
    public void OverlayWindow_BuildRows_CombinesCurrentMapDropsBoldAndOffMapHuntNormal()
    {
        const string currentMapCode = "Grass_A_P";
        DropEntry harold = new(
            1, "Unkempt Harold", Rarity.Legendary, ItemType.Pistol, "Torgue",
            10, "Savage Lee", EnemyKind.MiniBoss, "Grass_A_P", "Three Horns - Divide",
            0.10m, 0.10m, Verification.Verified);
        DropEntry bee = new(
            2, "Bee", Rarity.Legendary, ItemType.Shield, "Hyperion",
            20, "Hunter Hellquist", EnemyKind.Named, "Interlude_P", "Arid Nexus - Boneyard",
            0.10m, 0.10m, Verification.Verified);

        IReadOnlyList<LinuxOverlayRow> rows = OverlayWindow.BuildRows([harold, bee], [harold], currentMapCode);

        Assert.Equal(2, rows.Count);
        Assert.Equal("Unkempt Harold", rows[0].ItemName);
        Assert.True(rows[0].IsInCurrentLocation);
        Assert.Equal("Bee", rows[1].ItemName);
        Assert.False(rows[1].IsInCurrentLocation);
        Assert.Contains("Arid Nexus - Boneyard", rows[1].EnemyDisplay, StringComparison.Ordinal);
    }

    [Fact]
    public void OverlayWindow_BuildRows_HuntedNonLegendaryInCurrentMap_IsMarkedInCurrentLocation()
    {
        DropEntry badge = new(
            3, "Sheriff's Badge", Rarity.Unique, ItemType.Relic, null,
            30, "Sheriff of Lynchwood", EnemyKind.MiniBoss, "Grass_Lynchwood_P", "Lynchwood",
            0.33m, 0.33m, Verification.Verified);

        IReadOnlyList<LinuxOverlayRow> rows = OverlayWindow.BuildRows([badge], Array.Empty<DropEntry>(), "Grass_Lynchwood_P");

        LinuxOverlayRow row = Assert.Single(rows);
        Assert.Equal("Sheriff's Badge", row.ItemName);
        Assert.True(row.IsInCurrentLocation);
    }
}

