using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BorderlandsItemPoolHelper.App.Chat;

public sealed class GeminiChatOptions
{
    public const string SectionName = "GeminiChat";

    public string Model { get; set; } = "gemini-3.6-flash";

    public string EndpointBase { get; set; } = "https://generativelanguage.googleapis.com/v1beta/models";

    public string GroqModel { get; set; } = "qwen/qwen3.8-27b";

    public string GroqEndpoint { get; set; } = "https://api.groq.com/openai/v1/chat/completions";

    public int MaxOutputTokens { get; set; } = 512;

    public double Temperature { get; set; } = 0.35;

    public int RequestTimeoutSeconds { get; set; } = 300;

    public int PerAttemptTimeoutSeconds { get; set; } = 45;

    public int ThinkingBudget { get; set; }

    public int MaxRetryAttempts { get; set; } = 3;

    public int InitialRetryDelayMs { get; set; } = 1000;
}

public sealed record ChatTurn(string Role, string Text);

public sealed record ChatReply(bool Success, string Text, int MatchedDbRows, int RemainingSessionRequests);

public sealed partial class GeminiChatService : IDisposable
{
    private const string SystemPrompt =
        "You are the Borderlands 2 Loot Assistant embedded in a desktop loot-pool helper tool.\n" +
        "STRICT SCOPE RULES:\n" +
        "1. ONLY answer questions about Borderlands 2: loot pools, drop chances, bosses, locations, " +
        "weapons, shields, class mods, builds, characters, skills, quests, DLCs, and game mechanics.\n" +
        "2. Politely refuse anything outside Borderlands 2 (coding, general trivia, politics, homework, " +
        "personal advice, creative writing, etc.) in ONE short sentence, then stop.\n" +
        "3. When [SQLITE_LOOT_DB_CONTEXT] is present, treat it as the AUTHORITATIVE source of truth for " +
        "drop sources, locations, drop chances, and 50%/90% kill counts. Never invent or contradict those numbers.\n" +
        "4. If a loot-pool question has no matching rows in [SQLITE_LOOT_DB_CONTEXT], explicitly state that it " +
        "was not found in the local SQLite loot database before giving any general Borderlands 2 guidance.\n" +
        "5. Keep answers concise, direct, and in plain text without heavy markdown clutter.";

    private readonly GeminiApiKeyStore _keyStore;
    private readonly ChatGuardrails _guardrails;
    private readonly LootContextRetriever _contextRetriever;
    private readonly GeminiChatOptions _options;
    private readonly HttpClient _httpClient;
    private readonly bool _ownsHttpClient;
    private readonly ILogger<GeminiChatService> _logger;
    private readonly SemaphoreSlim _inFlightLock = new(1, 1);
    private readonly object _historyLock = new();
    private readonly List<ChatTurn> _history = new();
    private LlmProvider _activeProvider;
    private int _requestTimeoutSeconds;
    private bool _disposed;

    public GeminiChatService(
        GeminiApiKeyStore keyStore,
        ChatGuardrails guardrails,
        LootContextRetriever contextRetriever,
        IOptions<GeminiChatOptions> options,
        ILogger<GeminiChatService> logger)
        : this(
            keyStore,
            guardrails,
            contextRetriever,
            options?.Value ?? new GeminiChatOptions(),
            new HttpClient { Timeout = Timeout.InfiniteTimeSpan },
            ownsHttpClient: true,
            logger)
    {
    }

    public GeminiChatService(
        GeminiApiKeyStore keyStore,
        ChatGuardrails guardrails,
        LootContextRetriever contextRetriever,
        GeminiChatOptions options,
        HttpClient httpClient,
        bool ownsHttpClient,
        ILogger<GeminiChatService> logger)
    {
        _keyStore = keyStore ?? throw new ArgumentNullException(nameof(keyStore));
        _guardrails = guardrails ?? throw new ArgumentNullException(nameof(guardrails));
        _contextRetriever = contextRetriever ?? throw new ArgumentNullException(nameof(contextRetriever));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _ownsHttpClient = ownsHttpClient;
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _activeProvider = _keyStore.GetSelectedProvider();
        _requestTimeoutSeconds = _keyStore.GetRequestTimeoutSeconds();
    }

    public event EventHandler<LlmProvider>? ActiveProviderChanged;

    public LlmProvider ActiveProvider => _activeProvider;

    public int RequestTimeoutSeconds => Volatile.Read(ref _requestTimeoutSeconds);

    public void SetRequestTimeoutSeconds(int seconds, bool persist = true)
    {
        int clamped = GeminiApiKeyStore.ClampTimeoutSeconds(seconds);
        Volatile.Write(ref _requestTimeoutSeconds, clamped);
        if (persist)
        {
            _keyStore.SaveRequestTimeoutSeconds(clamped);
        }
    }

    public bool IsApiKeyConfigured => _keyStore.HasConfiguredKey(_activeProvider);

    public int RemainingSessionRequests => _guardrails.RemainingSessionRequests;

    public int MaxSessionRequests => _guardrails.MaxSessionRequests;

    public string ModelName => _activeProvider == LlmProvider.Groq
        ? $"GROQ // {_options.GroqModel}"
        : _options.Model;

    public void SetActiveProvider(LlmProvider provider, bool persist = true)
    {
        if (_activeProvider == provider)
        {
            return;
        }

        _activeProvider = provider;
        if (persist)
        {
            _keyStore.SaveSelectedProvider(provider);
        }

        ClearHistory();
        ActiveProviderChanged?.Invoke(this, provider);
    }

    public void ClearHistory()
    {
        lock (_historyLock)
        {
            _history.Clear();
        }
    }

    public async Task<ChatReply> AskAsync(string prompt, string? currentMapCode, CancellationToken ct)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!await _inFlightLock.WaitAsync(0, ct).ConfigureAwait(false))
        {
            return new ChatReply(false, "A request is already in progress. Please wait.", 0, RemainingSessionRequests);
        }

        try
        {
            LlmProvider provider = _activeProvider;
            string providerLabel = provider == LlmProvider.Groq ? "Groq" : "Google AI Studio";

            string? apiKey = _keyStore.TryGetApiKey(provider);
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                string keyHint = provider == LlmProvider.Groq
                    ? "Open the SETTINGS tab or place your key in groq.apikey.txt (see groq.apikey.example.txt) or set GROQ_API_KEY."
                    : "Open the SETTINGS tab or place your key in gemini.apikey.txt (see gemini.apikey.example.txt) or set GEMINI_API_KEY.";
                return new ChatReply(false, $"{providerLabel} API key not configured. {keyHint}", 0, RemainingSessionRequests);
            }

            GuardrailDecision decision = _guardrails.ValidateAndConsume(prompt, DateTimeOffset.UtcNow);
            if (!decision.Allowed)
            {
                return new ChatReply(false, decision.RejectionReason ?? "Request rejected.", 0, RemainingSessionRequests);
            }

            string trimmedPrompt = prompt.Trim();
            LootContextResult ctx = await RetrieveContextSafeAsync(trimmedPrompt, currentMapCode, ct).ConfigureAwait(false);
            string userTurnText = BuildUserTurnText(trimmedPrompt, ctx, currentMapCode);
            List<ChatTurn> history = SnapshotHistory();

            string url = provider == LlmProvider.Groq ? BuildGroqRequestUrl() : BuildGeminiRequestUrl();
            string requestBody = provider == LlmProvider.Groq
                ? BuildGroqRequestBody(history, userTurnText)
                : BuildGeminiRequestBody(history, userTurnText);

            HttpStatusCode statusCode;
            string body;
            try
            {
                (statusCode, body) = await SendWithRetriesAsync(provider, url, requestBody, apiKey, ct).ConfigureAwait(false);
            }
            catch (TaskCanceledException) when (!ct.IsCancellationRequested)
            {
#pragma warning disable CA1848
                _logger.LogWarning("{Provider} request timed out after retries.", providerLabel);
#pragma warning restore CA1848
                if (ctx.MatchedRowCount > 0)
                {
                    return new ChatReply(true, FormatLocalFallback(ctx, $"{providerLabel} timed out"), ctx.MatchedRowCount, RemainingSessionRequests);
                }

                return new ChatReply(false, $"{providerLabel} timed out after retrying. Please try again in a moment.", 0, RemainingSessionRequests);
            }
            catch (HttpRequestException ex)
            {
#pragma warning disable CA1848
                _logger.LogWarning(ex, "{Provider} request failed with network error.", providerLabel);
#pragma warning restore CA1848
                if (ctx.MatchedRowCount > 0)
                {
                    return new ChatReply(true, FormatLocalFallback(ctx, $"Network error contacting {providerLabel}"), ctx.MatchedRowCount, RemainingSessionRequests);
                }

                return new ChatReply(false, $"Network error while contacting {providerLabel}. Please try again.", 0, RemainingSessionRequests);
            }

            if (IsTransientStatus(statusCode))
            {
#pragma warning disable CA1848
                _logger.LogWarning("{Provider} request still failed with HTTP {StatusCode} after retries.", providerLabel, (int)statusCode);
#pragma warning restore CA1848
                if (ctx.MatchedRowCount > 0)
                {
                    return new ChatReply(true, FormatLocalFallback(ctx, $"{providerLabel} is temporarily overloaded (HTTP {(int)statusCode})"), ctx.MatchedRowCount, RemainingSessionRequests);
                }

                return new ChatReply(false, MapHttpFailure(providerLabel, statusCode, body), 0, RemainingSessionRequests);
            }

            if ((int)statusCode is < 200 or >= 300)
            {
#pragma warning disable CA1848
                _logger.LogWarning("{Provider} request failed with HTTP {StatusCode}.", providerLabel, (int)statusCode);
#pragma warning restore CA1848
                return new ChatReply(false, MapHttpFailure(providerLabel, statusCode, body), 0, RemainingSessionRequests);
            }

            string? replyText = provider == LlmProvider.Groq ? ParseGroqReplyText(body) : ParseGeminiReplyText(body);
            if (string.IsNullOrWhiteSpace(replyText))
            {
                return new ChatReply(false, $"{providerLabel} returned an empty response.", ctx.MatchedRowCount, RemainingSessionRequests);
            }

            string finalText = replyText.Trim();
            AppendTurn("user", trimmedPrompt);
            AppendTurn("model", finalText);
            return new ChatReply(true, finalText, ctx.MatchedRowCount, RemainingSessionRequests);
        }
        finally
        {
            _inFlightLock.Release();
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _inFlightLock.Dispose();
        if (_ownsHttpClient)
        {
            _httpClient.Dispose();
        }
    }

    public static string? ParseGroqReplyText(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            JsonNode? root = JsonNode.Parse(json);
            string? content = root?["choices"]?[0]?["message"]?["content"]?.GetValue<string>();
            return content is null ? null : StripThinkBlocks(content);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static string StripThinkBlocks(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        string stripped = ThinkBlockRegex().Replace(text, string.Empty);
        stripped = UnclosedThinkRegex().Replace(stripped, string.Empty);
        return stripped.Trim();
    }

    [GeneratedRegex(@"<\s*think\s*>.*?<\s*/\s*think\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex ThinkBlockRegex();

    [GeneratedRegex(@"<\s*think\s*>.*$", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex UnclosedThinkRegex();

    private async Task<LootContextResult> RetrieveContextSafeAsync(string prompt, string? currentMapCode, CancellationToken ct)
    {
        try
        {
            return await _contextRetriever
                .RetrieveAsync(prompt, currentMapCode, ChatGuardrails.MaxDbContextRows, ct)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
#pragma warning disable CA1848
            _logger.LogWarning(ex, "SQLite loot context retrieval failed.");
#pragma warning restore CA1848
            return new LootContextResult(string.Empty, 0);
        }
    }

    private string BuildGeminiRequestUrl()
    {
        string baseUrl = string.IsNullOrWhiteSpace(_options.EndpointBase)
            ? "https://generativelanguage.googleapis.com/v1beta/models"
            : _options.EndpointBase.TrimEnd('/');
        string model = string.IsNullOrWhiteSpace(_options.Model) ? "gemini-3.6-flash" : _options.Model;
        return $"{baseUrl}/{model}:generateContent";
    }

    private string BuildGroqRequestUrl() =>
        string.IsNullOrWhiteSpace(_options.GroqEndpoint)
            ? "https://api.groq.com/openai/v1/chat/completions"
            : _options.GroqEndpoint.Trim();

    private static string BuildUserTurnText(string prompt, LootContextResult ctx, string? currentMapCode)
    {
        StringBuilder sb = new(prompt);
        if (!string.IsNullOrWhiteSpace(currentMapCode))
        {
            sb.Append("\n\n[CURRENT_IN_GAME_MAP]: ").Append(currentMapCode.Trim());
        }

        if (ctx.MatchedRowCount > 0 && !string.IsNullOrWhiteSpace(ctx.ContextBlock))
        {
            sb.Append("\n\n[SQLITE_LOOT_DB_CONTEXT]\n").Append(ctx.ContextBlock.Trim());
        }

        return sb.ToString();
    }

    private string BuildGeminiRequestBody(List<ChatTurn> historySnapshot, string currentUserTurnText)
    {
        JsonArray contents = [];
        foreach (ChatTurn turn in historySnapshot)
        {
            contents.Add(BuildContentNode(turn.Role, turn.Text));
        }

        contents.Add(BuildContentNode("user", currentUserTurnText));

        JsonObject generationConfig = new()
        {
            ["maxOutputTokens"] = _options.MaxOutputTokens,
            ["temperature"] = _options.Temperature,
            ["thinkingConfig"] = new JsonObject
            {
                ["thinkingBudget"] = Math.Max(0, _options.ThinkingBudget),
            },
        };

        JsonObject payload = new()
        {
            ["systemInstruction"] = new JsonObject
            {
                ["parts"] = new JsonArray { new JsonObject { ["text"] = SystemPrompt } },
            },
            ["contents"] = contents,
            ["generationConfig"] = generationConfig,
        };

        return payload.ToJsonString();
    }

    private string BuildGroqRequestBody(List<ChatTurn> historySnapshot, string currentUserTurnText)
    {
        JsonArray messages =
        [
            new JsonObject { ["role"] = "system", ["content"] = SystemPrompt },
        ];

        foreach (ChatTurn turn in historySnapshot)
        {
            string role = string.Equals(turn.Role, "model", StringComparison.OrdinalIgnoreCase)
                ? "assistant"
                : turn.Role;
            messages.Add(new JsonObject { ["role"] = role, ["content"] = turn.Text });
        }

        messages.Add(new JsonObject { ["role"] = "user", ["content"] = currentUserTurnText });

        JsonObject payload = new()
        {
            ["model"] = string.IsNullOrWhiteSpace(_options.GroqModel) ? "qwen/qwen3.8-27b" : _options.GroqModel,
            ["messages"] = messages,
            ["max_completion_tokens"] = _options.MaxOutputTokens,
            ["temperature"] = _options.Temperature,
        };

        return payload.ToJsonString();
    }

    private static JsonObject BuildContentNode(string role, string text) => new()
    {
        ["role"] = role,
        ["parts"] = new JsonArray { new JsonObject { ["text"] = text } },
    };

    private List<ChatTurn> SnapshotHistory()
    {
        lock (_historyLock)
        {
            int start = Math.Max(0, _history.Count - ChatGuardrails.MaxHistoryTurns);
            return _history.Skip(start).ToList();
        }
    }

    private void AppendTurn(string role, string text)
    {
        lock (_historyLock)
        {
            _history.Add(new ChatTurn(role, text));
            int excess = _history.Count - ChatGuardrails.MaxHistoryTurns;
            if (excess > 0)
            {
                _history.RemoveRange(0, excess);
            }
        }
    }

    private static string? ParseGeminiReplyText(string json)
    {
        try
        {
            JsonNode? root = JsonNode.Parse(json);
            if (root?["candidates"]?[0]?["content"]?["parts"] is not JsonArray parts || parts.Count == 0)
            {
                return null;
            }

            StringBuilder sb = new();
            foreach (JsonNode? part in parts)
            {
                string? chunk = part?["text"]?.GetValue<string>();
                if (!string.IsNullOrEmpty(chunk))
                {
                    if (sb.Length > 0)
                    {
                        sb.Append('\n');
                    }

                    sb.Append(chunk);
                }
            }

            return sb.Length == 0 ? null : sb.ToString();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private async Task<(HttpStatusCode StatusCode, string Body)> SendWithRetriesAsync(
        LlmProvider provider,
        string url,
        string requestBody,
        string apiKey,
        CancellationToken ct)
    {
        int maxAttempts = Math.Max(1, _options.MaxRetryAttempts);
        int initialDelayMs = Math.Max(1, _options.InitialRetryDelayMs);
        int totalTimeoutSeconds = RequestTimeoutSeconds;
        int perAttemptSeconds = Math.Clamp(_options.PerAttemptTimeoutSeconds, 5, Math.Max(5, totalTimeoutSeconds));

        using CancellationTokenSource overallCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        overallCts.CancelAfter(TimeSpan.FromSeconds(totalTimeoutSeconds));

        for (int attempt = 0; attempt < maxAttempts; attempt++)
        {
            overallCts.Token.ThrowIfCancellationRequested();
            bool lastAttempt = attempt >= maxAttempts - 1;
            using CancellationTokenSource attemptCts = CancellationTokenSource.CreateLinkedTokenSource(overallCts.Token);
            attemptCts.CancelAfter(TimeSpan.FromSeconds(perAttemptSeconds));

            using HttpRequestMessage request = new(HttpMethod.Post, url)
            {
                Content = new StringContent(requestBody, Encoding.UTF8, "application/json"),
            };

            if (provider == LlmProvider.Groq)
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            }
            else
            {
                request.Headers.TryAddWithoutValidation("x-goog-api-key", apiKey);
            }

            HttpResponseMessage response;
            try
            {
                response = await _httpClient
                    .SendAsync(request, HttpCompletionOption.ResponseContentRead, attemptCts.Token)
                    .ConfigureAwait(false);
            }
            catch (TaskCanceledException) when (!overallCts.IsCancellationRequested && !lastAttempt)
            {
                int timeoutDelayMs = Math.Clamp(initialDelayMs * (1 << attempt), 1, 8000);
#pragma warning disable CA1848
                _logger.LogWarning(
                    "{Provider} attempt {Attempt}/{MaxAttempts} timed out after {Seconds}s; retrying in {DelayMs}ms.",
                    provider,
                    attempt + 1,
                    maxAttempts,
                    perAttemptSeconds,
                    timeoutDelayMs);
#pragma warning restore CA1848
                await Task.Delay(timeoutDelayMs, ct).ConfigureAwait(false);
                continue;
            }

            using (response)
            {
                string body = await response.Content.ReadAsStringAsync(attemptCts.Token).ConfigureAwait(false);
                if (response.IsSuccessStatusCode || !IsTransientStatus(response.StatusCode) || lastAttempt)
                {
                    return (response.StatusCode, body);
                }

                TimeSpan? retryAfter = response.Headers.RetryAfter?.Delta;
                int delayMs = retryAfter.HasValue
                    ? (int)Math.Clamp(retryAfter.Value.TotalMilliseconds, 100d, 8000d)
                    : Math.Clamp(initialDelayMs * (1 << attempt), 1, 8000);

#pragma warning disable CA1848
                _logger.LogWarning(
                    "{Provider} transient HTTP {StatusCode} on attempt {Attempt}/{MaxAttempts}; retrying in {DelayMs}ms.",
                    provider,
                    (int)response.StatusCode,
                    attempt + 1,
                    maxAttempts,
                    delayMs);
#pragma warning restore CA1848

                await Task.Delay(delayMs, ct).ConfigureAwait(false);
            }
        }

        return (HttpStatusCode.ServiceUnavailable, string.Empty);
    }

    private static bool IsTransientStatus(HttpStatusCode statusCode) => statusCode is
        HttpStatusCode.ServiceUnavailable
        or HttpStatusCode.InternalServerError
        or HttpStatusCode.BadGateway
        or HttpStatusCode.GatewayTimeout;

    private static string FormatLocalFallback(LootContextResult ctx, string reason) =>
        $"{reason}, so here are the matching rows directly from your local SQLite loot database:\n\n{ctx.ContextBlock}";

    private static string MapHttpFailure(string providerLabel, HttpStatusCode statusCode, string? responseBody = null)
    {
        string? apiMessage = TryExtractApiErrorMessage(responseBody);
        return (int)statusCode switch
        {
            401 or 403 => $"{providerLabel} rejected the request: the API key is invalid or lacks permission.",
            404 => string.IsNullOrWhiteSpace(apiMessage)
                ? $"{providerLabel} reported HTTP 404 (model not found)."
                : $"{providerLabel} HTTP 404: {apiMessage}",
            429 => $"{providerLabel} rate limit exceeded. Wait a moment and try again.",
            503 => $"{providerLabel} is temporarily overloaded (HTTP 503) after retrying. Please try again in a moment.",
            int code => string.IsNullOrWhiteSpace(apiMessage)
                ? $"{providerLabel} returned HTTP {code}. Please try again later."
                : $"{providerLabel} HTTP {code}: {apiMessage}",
        };
    }

    private static string? TryExtractApiErrorMessage(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            JsonNode? root = JsonNode.Parse(json);
            return root?["error"]?["message"]?.GetValue<string>();
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
