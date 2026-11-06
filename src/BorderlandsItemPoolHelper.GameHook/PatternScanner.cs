using System;
using System.Globalization;

namespace BorderlandsItemPoolHelper.GameHook;

public sealed class PatternScanner
{
    public static nint? Find(ReadOnlySpan<byte> module, string pattern)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pattern);

        string[] tokens = pattern.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (tokens.Length == 0)
        {
            throw new FormatException($"Invalid pattern token '' in pattern '{pattern}'.");
        }

        byte[] values = new byte[tokens.Length];
        bool[] wildcards = new bool[tokens.Length];

        for (int t = 0; t < tokens.Length; t++)
        {
            string token = tokens[t];
            if (token == "??" || token == "?")
            {
                wildcards[t] = true;
                values[t] = 0;
                continue;
            }

            if (token.Length == 2 &&
                byte.TryParse(token, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte parsed))
            {
                values[t] = parsed;
                continue;
            }

            throw new FormatException($"Invalid pattern token '{token}' in pattern '{pattern}'.");
        }

        if (module.Length < tokens.Length)
        {
            return null;
        }

        int lastStart = module.Length - tokens.Length;
        for (int i = 0; i <= lastStart; i++)
        {
            if (Matches(module, i, values, wildcards))
            {
                return (nint)i;
            }
        }

        return null;
    }

    private static bool Matches(ReadOnlySpan<byte> module, int offset, byte[] values, bool[] wildcards)
    {
        for (int t = 0; t < values.Length; t++)
        {
            if (wildcards[t])
            {
                continue;
            }

            if (module[offset + t] != values[t])
            {
                return false;
            }
        }

        return true;
    }
}

