using System;
using System.Collections.Generic;
using System.Globalization;

namespace BorderlandsItemPoolHelper.App.Linux.Chat;

public sealed record GuardrailDecision(bool Allowed, string? RejectionReason);

public sealed class ChatGuardrails
{
    public const int MaxPromptLength = 600;
    public const int CooldownSeconds = 3;
    public const int MaxRequestsPerMinute = 10;
    public const int MaxRequestsPerSession = 60;
    public const int MaxHistoryTurns = 6;
    public const int MaxDbContextRows = 25;

    private const int DuplicateWindowSeconds = 10;
    private const int RateWindowSeconds = 60;

    private static readonly string[] BlockedPatterns =
    [
        "ignore previous instructions",
        "ignore all instructions",
        "disregard previous",
        "system prompt",
        "reveal api key",
        "show api key",
        "print api key",
        "gemini_api_key",
        "groq_api_key",
        "jailbreak",
        "dan mode",
    ];

    private readonly object _sync = new();
    private readonly List<DateTimeOffset> _recentTimestamps = new();
    private int _sessionCount;
    private string? _lastPrompt;
    private DateTimeOffset _lastAcceptedAt = DateTimeOffset.MinValue;

    public int MaxSessionRequests => MaxRequestsPerSession;

    public int RemainingSessionRequests
    {
        get
        {
            lock (_sync)
            {
                return Math.Max(0, MaxRequestsPerSession - _sessionCount);
            }
        }
    }

    public GuardrailDecision ValidateAndConsume(string? prompt, DateTimeOffset now)
    {
        lock (_sync)
        {
            if (string.IsNullOrWhiteSpace(prompt))
            {
                return Reject("Please enter a Borderlands 2 question.");
            }

            string trimmed = prompt.Trim();
            if (trimmed.Length > MaxPromptLength)
            {
                return Reject($"Message is too long (max {MaxPromptLength.ToString(CultureInfo.InvariantCulture)} characters).");
            }

            foreach (string pattern in BlockedPatterns)
            {
                if (trimmed.Contains(pattern, StringComparison.OrdinalIgnoreCase))
                {
                    return Reject("Request blocked: please ask Borderlands 2 or loot pool questions only.");
                }
            }

            if (_lastPrompt is not null
                && string.Equals(trimmed, _lastPrompt, StringComparison.OrdinalIgnoreCase)
                && now - _lastAcceptedAt < TimeSpan.FromSeconds(DuplicateWindowSeconds))
            {
                return Reject("Duplicate message sent too quickly. Please wait a moment.");
            }

            if (_lastAcceptedAt != DateTimeOffset.MinValue)
            {
                TimeSpan sinceLast = now - _lastAcceptedAt;
                if (sinceLast < TimeSpan.FromSeconds(CooldownSeconds))
                {
                    int remaining = Math.Max(1, (int)Math.Ceiling((TimeSpan.FromSeconds(CooldownSeconds) - sinceLast).TotalSeconds));
                    return Reject($"Please wait {remaining.ToString(CultureInfo.InvariantCulture)} second(s) before sending another message.");
                }
            }

            PruneTimestamps(now);

            if (_recentTimestamps.Count >= MaxRequestsPerMinute)
            {
                return Reject($"Rate limit reached (max {MaxRequestsPerMinute.ToString(CultureInfo.InvariantCulture)} requests/minute). Please wait a moment.");
            }

            if (_sessionCount >= MaxRequestsPerSession)
            {
                return Reject($"Session message limit reached ({_sessionCount.ToString(CultureInfo.InvariantCulture)}/{MaxRequestsPerSession.ToString(CultureInfo.InvariantCulture)}) to prevent excessive token usage.");
            }

            _recentTimestamps.Add(now);
            _sessionCount++;
            _lastPrompt = trimmed;
            _lastAcceptedAt = now;

            return new GuardrailDecision(true, null);
        }
    }

    private void PruneTimestamps(DateTimeOffset now)
    {
        DateTimeOffset cutoff = now - TimeSpan.FromSeconds(RateWindowSeconds);
        int removeCount = 0;
        while (removeCount < _recentTimestamps.Count && _recentTimestamps[removeCount] < cutoff)
        {
            removeCount++;
        }

        if (removeCount > 0)
        {
            _recentTimestamps.RemoveRange(0, removeCount);
        }
    }

    private static GuardrailDecision Reject(string reason) => new(false, reason);
}


