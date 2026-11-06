namespace BorderlandsItemPoolHelper.Core;

/// <summary>
/// Pure math helpers for computing drop probabilities over repeated kills.
/// </summary>
public static class DropMath
{
    /// <summary>
    /// Computes the number of kills required to reach the given cumulative confidence
    /// that at least one drop occurs, given a per-kill drop chance.
    /// </summary>
    /// <param name="perKillChance">Per-kill drop chance in the range (0, 1].</param>
    /// <param name="confidence">Desired cumulative confidence in the range (0, 1).</param>
    /// <returns>The minimum number of kills (>= 1) to reach the confidence.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Thrown when <paramref name="perKillChance"/> is not in (0, 1] or
    /// <paramref name="confidence"/> is NaN or not in (0, 1).
    /// </exception>
    public static int KillsForConfidence(decimal perKillChance, double confidence)
    {
        if (perKillChance <= 0m || perKillChance > 1m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(perKillChance),
                perKillChance,
                "Per-kill chance must be greater than 0 and at most 1.");
        }

        if (double.IsNaN(confidence) || confidence <= 0.0 || confidence >= 1.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(confidence),
                confidence,
                "Confidence must be greater than 0 and less than 1.");
        }

        if (perKillChance == 1m)
        {
            return 1;
        }

        double perKill = (double)perKillChance;
        double raw = Math.Log(1.0 - confidence) / Math.Log(1.0 - perKill);
        int kills = (int)Math.Ceiling(raw);

        return kills < 1 ? 1 : kills;
    }

    /// <summary>
    /// Computes the cumulative probability of at least one drop after the given number of kills.
    /// </summary>
    /// <param name="perKillChance">Per-kill drop chance in the range [0, 1].</param>
    /// <param name="kills">Number of kills (>= 0).</param>
    /// <returns>The cumulative chance, rounded to 6 decimal places.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Thrown when <paramref name="perKillChance"/> is not in [0, 1] or <paramref name="kills"/> is negative.
    /// </exception>
    public static decimal ChanceAfterKills(decimal perKillChance, int kills)
    {
        if (perKillChance < 0m || perKillChance > 1m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(perKillChance),
                perKillChance,
                "Per-kill chance must be between 0 and 1 inclusive.");
        }

        if (kills < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(kills),
                kills,
                "Number of kills must be non-negative.");
        }

        if (kills == 0 || perKillChance == 0m)
        {
            return 0m;
        }

        if (perKillChance == 1m)
        {
            return 1m;
        }

        double perKill = (double)perKillChance;
        decimal chance = 1m - (decimal)Math.Pow(1.0 - perKill, kills);

        return Math.Round(chance, 6, MidpointRounding.AwayFromZero);
    }
}

