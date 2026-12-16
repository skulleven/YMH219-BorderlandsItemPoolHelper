using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using BorderlandsItemPoolHelper.Core;

namespace BorderlandsItemPoolHelper.App.Linux.Chat;

public sealed record LootContextResult(string ContextBlock, int MatchedRowCount);

public sealed class LootContextRetriever
{
    private static readonly HashSet<string> Stopwords = new(StringComparer.OrdinalIgnoreCase)
    {
        "where", "what", "when", "which", "who", "how", "does", "drop", "drops", "dropped",
        "from", "the", "and", "for", "can", "get", "find", "farm", "farming", "borderlands",
        "bl2", "loot", "pool", "pools", "chance", "rate", "odds", "item", "items", "weapon",
        "weapons", "gun", "guns", "boss", "enemy", "location", "map", "with", "this", "that",
        "have", "best", "good", "tell", "about", "please", "show", "list", "are", "you", "your",
    };

    private static readonly Dictionary<string, string> CampaignKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        ["scarlett"] = "SCARLETT",
        ["torgue"] = "TORGUE",
        ["hammerlock"] = "HAMMERLOCK",
        ["tina"] = "TINA",
        ["dragon keep"] = "TINA",
        ["lilith"] = "LILITH",
        ["sanctuary"] = "LILITH",
        ["headhunter"] = "HEADHUNTER",
    };

    private static readonly Dictionary<string, Rarity> RarityKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        ["seraph"] = Rarity.Seraph,
        ["pearlescent"] = Rarity.Pearlescent,
        ["effervescent"] = Rarity.Effervescent,
        ["legendary"] = Rarity.Legendary,
        ["unique"] = Rarity.Unique,
        ["e-tech"] = Rarity.ETech,
    };

    private static readonly string[] CurrentMapPhrases = ["this map", "current map", "here", "my location"];
    private static readonly string[] HuntPhrases = ["hunt", "hunting"];

    private readonly IDropRepository _repository;

    public LootContextRetriever(IDropRepository repository)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
    }

    public static IReadOnlyList<string> ExtractSearchTerms(string question)
    {
        if (string.IsNullOrWhiteSpace(question))
        {
            return Array.Empty<string>();
        }

        List<string> tokens = [];
        StringBuilder current = new();
        foreach (char ch in question)
        {
            if (char.IsLetterOrDigit(ch) || ch is '-' or '_')
            {
                current.Append(char.ToLowerInvariant(ch));
            }
            else if (current.Length > 0)
            {
                tokens.Add(current.ToString());
                current.Clear();
            }
        }

        if (current.Length > 0)
        {
            tokens.Add(current.ToString());
        }

        List<string> distinct = [];
        HashSet<string> seen = new(StringComparer.Ordinal);
        foreach (string token in tokens)
        {
            if (token.Length < 3 || Stopwords.Contains(token) || !seen.Add(token))
            {
                continue;
            }

            distinct.Add(token);
            if (distinct.Count >= 6)
            {
                break;
            }
        }

        return distinct;
    }

    public async Task<LootContextResult> RetrieveAsync(string question, string? currentMapCode, int maxRows, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(question))
        {
            return new LootContextResult(string.Empty, 0);
        }

        int effectiveMaxRows = maxRows <= 0 ? 25 : Math.Min(maxRows, 25);
        string lowerQuestion = question.ToLowerInvariant();
        var accumulator = new Dictionary<(int ItemId, int EnemyId), (DropEntry Entry, int Score)>();

        if (!string.IsNullOrWhiteSpace(currentMapCode) && ContainsAny(lowerQuestion, CurrentMapPhrases))
        {
            IReadOnlyList<DropEntry> mapDrops = await _repository.GetDropsForMapAsync(currentMapCode, Rarity.Common, ct).ConfigureAwait(false);
            Accumulate(accumulator, mapDrops, 3);
        }

        if (ContainsAny(lowerQuestion, HuntPhrases))
        {
            IReadOnlyList<DropEntry> huntDrops = await _repository.GetActiveHuntDropsAsync(ct).ConfigureAwait(false);
            Accumulate(accumulator, huntDrops, 2);
        }

        string? campaignCode = CampaignKeywords.FirstOrDefault(p => lowerQuestion.Contains(p.Key, StringComparison.Ordinal)).Value;
        Rarity? exactRarity = RarityKeywords.TryGetValue(
            RarityKeywords.Keys.FirstOrDefault(k => lowerQuestion.Contains(k, StringComparison.Ordinal)) ?? string.Empty,
            out Rarity matchedRarity)
            ? matchedRarity
            : null;

        if (campaignCode is not null || exactRarity is not null)
        {
            var filter = new DropSearchFilter(ExactRarity: exactRarity, CampaignCode: campaignCode);
            IReadOnlyList<DropEntry> filtered = await _repository.SearchFilteredAsync(filter, ct).ConfigureAwait(false);
            Accumulate(accumulator, filtered, 1);
        }

        foreach (string term in ExtractSearchTerms(question))
        {
            IReadOnlyList<DropEntry> termDrops = await _repository.SearchAsync(term, Rarity.Common, ct).ConfigureAwait(false);
            foreach (DropEntry entry in termDrops)
            {
                int bonus = MatchesFullTerm(entry, term) ? 4 : 0;
                AddScore(accumulator, (entry.ItemId, entry.EnemyId), entry, 2 + bonus);
            }
        }

        if (accumulator.Count == 0)
        {
            return new LootContextResult(string.Empty, 0);
        }

        List<DropEntry> ordered = accumulator.Values
            .OrderByDescending(v => v.Score)
            .ThenByDescending(v => v.Entry.ItemDropChance)
            .ThenBy(v => v.Entry.ItemName, StringComparer.OrdinalIgnoreCase)
            .Take(effectiveMaxRows)
            .Select(v => v.Entry)
            .ToList();

        var builder = new StringBuilder();
        builder.AppendLine("Item | Rarity | Type | Enemy | Location (MapCode) | Chance/Kill | 50% Kills | 90% Kills | Verification");
        foreach (DropEntry entry in ordered)
        {
            AppendLine(builder, entry);
        }

        return new LootContextResult(builder.ToString().TrimEnd(), ordered.Count);
    }

    private static bool ContainsAny(string question, string[] phrases)
        => phrases.Any(p => question.Contains(p, StringComparison.Ordinal));

    private static void Accumulate(
        Dictionary<(int ItemId, int EnemyId), (DropEntry Entry, int Score)> accumulator,
        IReadOnlyList<DropEntry> entries,
        int score)
    {
        foreach (DropEntry entry in entries)
        {
            AddScore(accumulator, (entry.ItemId, entry.EnemyId), entry, score);
        }
    }

    private static void AddScore(
        Dictionary<(int ItemId, int EnemyId), (DropEntry Entry, int Score)> accumulator,
        (int ItemId, int EnemyId) key,
        DropEntry entry,
        int score)
    {
        accumulator[key] = accumulator.TryGetValue(key, out (DropEntry Entry, int Score) existing)
            ? (existing.Entry, existing.Score + score)
            : (entry, score);
    }

    private static bool MatchesFullTerm(DropEntry entry, string term)
        => entry.ItemName.Contains(term, StringComparison.OrdinalIgnoreCase)
        || entry.EnemyName.Contains(term, StringComparison.OrdinalIgnoreCase)
        || entry.LocationName.Contains(term, StringComparison.OrdinalIgnoreCase);

    private static void AppendLine(StringBuilder builder, DropEntry entry)
    {
        string pct = (entry.ItemDropChance * 100m).ToString("0.##", CultureInfo.InvariantCulture) + "%";
        string k50 = DropMath.KillsForConfidence(entry.ItemDropChance, 0.5).ToString(CultureInfo.InvariantCulture);
        string k90 = DropMath.KillsForConfidence(entry.ItemDropChance, 0.9).ToString(CultureInfo.InvariantCulture);
        builder.AppendLine(
            $"{entry.ItemName} | {entry.Rarity} | {entry.ItemType} | {entry.EnemyName} | {entry.LocationName} ({entry.MapCode}) | {pct} | {k50} | {k90} | {entry.Verification}");
    }
}


