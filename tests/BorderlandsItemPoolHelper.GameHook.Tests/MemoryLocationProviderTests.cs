using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using BorderlandsItemPoolHelper.Core;
using BorderlandsItemPoolHelper.GameHook;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace BorderlandsItemPoolHelper.GameHook.Tests;

public sealed class MemoryLocationProviderTests
{
    private static MemoryLocationProvider CreateProvider(IProcessLocator locator)
    {
        return new MemoryLocationProvider(
            locator,
            Options.Create(new GameHookOptions { PollIntervalMs = 15, AttachRetryIntervalMs = 15 }),
            NullLogger<MemoryLocationProvider>.Instance);
    }

    [Fact]
    public async Task StepOnce_WhenLocatorThrows_TransitionsToFaulted()
    {
        var locator = new FakeProcessLocator { NextException = new InvalidOperationException("boom") };
        await using var provider = CreateProvider(locator);

        GameHookStatus? observed = null;
        provider.StatusChanged += (_, s) => observed = s;

        bool stepped = provider.StepOnce();

        Assert.False(stepped);
        Assert.Equal(GameHookStatus.Faulted, provider.Status);
        Assert.Equal(GameHookStatus.Faulted, observed);
        Assert.Null(provider.CurrentMapCode);
    }

    [Fact]
    public async Task StepOnce_WhenNoProcess_StaysWaitingForProcess()
    {
        var locator = new FakeProcessLocator { NextMemory = null };
        await using var provider = CreateProvider(locator);

        bool stepped = provider.StepOnce();

        Assert.False(stepped);
        Assert.Equal(GameHookStatus.WaitingForProcess, provider.Status);
        Assert.Null(provider.CurrentMapCode);
    }

    [Fact]
    public async Task StepOnce_WhenAttached_TransitionsToReady_AndEmitsLocationChangedOnce()
    {
        var memory = Ue3ObjectWalkerTests.BuildStandardMemory("Glacial_P");
        var locator = new FakeProcessLocator { NextMemory = memory };
        await using var provider = CreateProvider(locator);

        var statuses = new List<GameHookStatus>();
        provider.StatusChanged += (_, s) => statuses.Add(s);

        int locationEvents = 0;
        GameLocation? reported = null;
        provider.LocationChanged += (_, loc) =>
        {
            locationEvents++;
            reported = loc;
        };

        Assert.True(provider.StepOnce());
        Assert.True(provider.StepOnce());

        Assert.Equal(GameHookStatus.Ready, provider.Status);
        Assert.Contains(GameHookStatus.Attached, statuses);
        Assert.Contains(GameHookStatus.ResolvingSymbols, statuses);
        Assert.Contains(GameHookStatus.Ready, statuses);
        Assert.Equal(1, locationEvents);
        Assert.NotNull(reported);
        Assert.Equal("Glacial_P", reported!.MapCode);
    }

    [Fact]
    public async Task StepOnce_WhenMapChanges_RaisesLocationChanged()
    {
        var memory = Ue3ObjectWalkerTests.BuildStandardMemory("Glacial_P");
        var locator = new FakeProcessLocator { NextMemory = memory };
        await using var provider = CreateProvider(locator);

        Assert.True(provider.StepOnce());
        Assert.Equal("Glacial_P", provider.CurrentMapCode);

        Ue3ObjectWalkerTests.OverwriteOuterMapName(memory, "Boss_Cliffs_P");

        GameLocation? reported = null;
        provider.LocationChanged += (_, loc) => reported = loc;

        var stepped = provider.StepOnce();

        Assert.True(stepped);
        Assert.Equal("Boss_Cliffs_P", provider.CurrentMapCode);
        Assert.NotNull(reported);
        Assert.Equal("Boss_Cliffs_P", reported!.MapCode);
    }

    [Fact]
    public async Task StepOnce_WhenProcessExits_TransitionsToProcessExited_AndDisposesMemory()
    {
        var memory = Ue3ObjectWalkerTests.BuildStandardMemory("Glacial_P");
        var locator = new FakeProcessLocator { NextMemory = memory };
        await using var provider = CreateProvider(locator);

        Assert.True(provider.StepOnce());
        Assert.Equal(GameHookStatus.Ready, provider.Status);

        memory.IsAlive = false;
        Assert.False(provider.StepOnce());

        Assert.Equal(GameHookStatus.ProcessExited, provider.Status);
        Assert.True(memory.Disposed);
    }

    [Fact]
    public async Task StepOnce_WhenSignaturesMissing_TransitionsToFaulted_AndDisposesMemory()
    {
        var memory = new FakeProcessMemory();
        var locator = new FakeProcessLocator { NextMemory = memory };
        await using var provider = CreateProvider(locator);

        Assert.False(provider.StepOnce());

        Assert.Equal(GameHookStatus.Faulted, provider.Status);
        Assert.True(memory.Disposed);
    }

    [Fact]
    public async Task StartAsync_AndDisposeAsync_StopsFurtherSteppingAndReleasesMemory()
    {
        var memory = Ue3ObjectWalkerTests.BuildStandardMemory("Glacial_P");
        var locator = new FakeProcessLocator { NextMemory = memory };
        var provider = CreateProvider(locator);

        await provider.StartAsync(CancellationToken.None);
        await Task.Delay(40);
        await provider.DisposeAsync();

        Assert.True(memory.Disposed);
        Assert.Throws<ObjectDisposedException>(() => provider.StepOnce());
    }

    private sealed class FakeProcessLocator : IProcessLocator
    {
        public IProcessMemory? NextMemory { get; set; }
        public Exception? NextException { get; set; }

        public IProcessMemory? TryAttach(string processName)
        {
            if (NextException is not null)
            {
                throw NextException;
            }

            return NextMemory;
        }
    }
}

