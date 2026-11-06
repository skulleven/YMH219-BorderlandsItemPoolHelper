using System;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using BorderlandsItemPoolHelper.Core;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BorderlandsItemPoolHelper.GameHook;

#pragma warning disable CA1848
public sealed class MemoryLocationProvider : ILocationProvider
{
    private readonly IProcessLocator _locator;
    private readonly GameHookOptions _options;
    private readonly ILogger<MemoryLocationProvider> _logger;

    private IProcessMemory? _memory;
    private Ue3ObjectWalker? _walker;
    private CancellationTokenSource? _cts;
    private Task? _loopTask;
    private string? _currentMapCode;
    private GameHookStatus _status = GameHookStatus.WaitingForProcess;
    private bool _disposed;

    public MemoryLocationProvider(IProcessLocator locator, IOptions<GameHookOptions> options, ILogger<MemoryLocationProvider> logger)
    {
        ArgumentNullException.ThrowIfNull(locator);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(logger);
        _locator = locator;
        _options = options.Value ?? throw new ArgumentException("Options value must not be null.", nameof(options));
        _logger = logger;
    }

    public event EventHandler<GameLocation>? LocationChanged;
    public event EventHandler<GameHookStatus>? StatusChanged;

    public GameHookStatus Status => _status;
    public string? CurrentMapCode => _currentMapCode;

    private void SetStatus(GameHookStatus next)
    {
        if (_status == next)
        {
            return;
        }

        _status = next;
        StatusChanged?.Invoke(this, next);
    }

    public bool StepOnce()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_memory is null)
        {
            SetStatus(GameHookStatus.WaitingForProcess);
            IProcessMemory? attached;
            try
            {
                attached = _locator.TryAttach(_options.ProcessName);
            }
            catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
            {
                _logger.LogError(ex, "Failed to attach to process {ProcessName}.", _options.ProcessName);
                SetStatus(GameHookStatus.Faulted);
                return false;
            }

            if (attached is null)
            {
                return false;
            }

            _memory = attached;
            SetStatus(GameHookStatus.Attached);
            SetStatus(GameHookStatus.ResolvingSymbols);

            try
            {
                _walker = new Ue3ObjectWalker(_memory, _options);
            }
            catch (Exception ex) when (ex is InvalidOperationException or FormatException)
            {
                _logger.LogError(ex, "Failed to resolve UE3 symbols.");
                _memory.Dispose();
                _memory = null;
                _walker = null;
                SetStatus(GameHookStatus.Faulted);
                return false;
            }

            SetStatus(GameHookStatus.Ready);
        }

        return StepReady();
    }

    private bool StepReady()
    {
        var memory = _memory!;
        var walker = _walker!;

        if (!memory.IsAlive)
        {
            _logger.LogInformation("Game process exited.");
            memory.Dispose();
            _memory = null;
            _walker = null;
            _currentMapCode = null;
            SetStatus(GameHookStatus.ProcessExited);
            return false;
        }

        var mapCode = walker.FindPersistentMapCode();
        if (mapCode is not null && !string.Equals(mapCode, _currentMapCode, StringComparison.OrdinalIgnoreCase))
        {
            _currentMapCode = mapCode;
            LocationChanged?.Invoke(this, new GameLocation(mapCode, DateTimeOffset.UtcNow));
        }

        return true;
    }

    public Task StartAsync(CancellationToken ct)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _loopTask = RunLoopAsync(_cts.Token);
        return Task.CompletedTask;
    }

    private async Task RunLoopAsync(CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                StepOnce();
                var delay = _status == GameHookStatus.Ready ? _options.PollIntervalMs : _options.AttachRetryIntervalMs;
                if (delay < 10)
                {
                    delay = 10;
                }

                await Task.Delay(delay, ct).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // Clean shutdown.
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        if (_cts is not null)
        {
            await _cts.CancelAsync().ConfigureAwait(false);
        }

        if (_loopTask is not null)
        {
            try
            {
                await _loopTask.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // Expected during shutdown.
            }
        }

        _memory?.Dispose();
        _memory = null;
        _walker = null;
        _cts?.Dispose();
        _cts = null;
    }
}
#pragma warning restore CA1848

