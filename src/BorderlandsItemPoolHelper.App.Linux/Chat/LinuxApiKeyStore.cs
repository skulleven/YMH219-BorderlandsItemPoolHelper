using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace BorderlandsItemPoolHelper.App.Linux.Chat;

public enum LlmProvider
{
    Gemini,
    Groq,
}

public enum ApiKeySource
{
    None,
    EnvironmentVariable,
    TextFile,
    ProtectedStore,
}

public sealed record ApiKeyLookupResult(string? Key, ApiKeySource Source, string? SourceDetail);

public sealed class LinuxApiKeyStore
{
    public const string EnvVarName = "GEMINI_API_KEY";
    public const string KeyFileName = "gemini.apikey.txt";
    public const string GroqEnvVarName = "GROQ_API_KEY";
    public const string GroqKeyFileName = "groq.apikey.txt";

    public const int DefaultTimeoutSeconds = 300;
    public const int MinTimeoutSeconds = 10;
    public const int MaxTimeoutSeconds = 600;

    private const string ProviderFileName = "ai_provider.txt";
    private const string TimeoutFileName = "ai_timeout_seconds.txt";
    private const string GeminiEncFileName = "gemini.key.enc";
    private const string GroqEncFileName = "groq.key.enc";
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private const int MinKeyLength = 10;

    private readonly string _storageDirectory;
    private readonly string[] _searchDirectories;

    public LinuxApiKeyStore()
        : this(
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "BorderlandsItemPoolHelper"))
    {
    }

    public LinuxApiKeyStore(string storageDirectory, string[]? searchDirectories = null)
    {
        if (string.IsNullOrWhiteSpace(storageDirectory))
        {
            throw new ArgumentException("Storage directory must be provided.", nameof(storageDirectory));
        }

        _storageDirectory = storageDirectory;

        List<string> candidates = [];
        if (searchDirectories is not null)
        {
            foreach (string dir in searchDirectories)
            {
                if (!string.IsNullOrWhiteSpace(dir))
                {
                    candidates.Add(dir);
                }
            }
        }
        else
        {
            candidates.Add(AppContext.BaseDirectory);
            candidates.Add(Directory.GetCurrentDirectory());
        }

        candidates.Add(_storageDirectory);

        StringComparer comparer = OperatingSystem.IsWindows()
            ? StringComparer.OrdinalIgnoreCase
            : StringComparer.Ordinal;

        _searchDirectories = candidates
            .Select(static d => d.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
            .Where(static d => d.Length > 0)
            .Distinct(comparer)
            .ToArray();
    }

    public static string? ParseKeyFromText(string? rawText)
    {
        if (string.IsNullOrWhiteSpace(rawText))
        {
            return null;
        }

        string key = ExtractFirstValue(rawText);
        if (key.Length < MinKeyLength
            || key.Contains("YOUR_", StringComparison.OrdinalIgnoreCase)
            || key.Contains('<', StringComparison.Ordinal)
            || key.Contains('>', StringComparison.Ordinal))
        {
            return null;
        }

        return key;
    }

    public static int ClampTimeoutSeconds(int seconds) => Math.Clamp(seconds, MinTimeoutSeconds, MaxTimeoutSeconds);

    public int GetRequestTimeoutSeconds()
    {
        try
        {
            string path = Path.Combine(_storageDirectory, TimeoutFileName);
            if (File.Exists(path))
            {
                string text = File.ReadAllText(path, Encoding.UTF8).Trim();
                if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
                {
                    return ClampTimeoutSeconds(parsed);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }

        return DefaultTimeoutSeconds;
    }

    public void SaveRequestTimeoutSeconds(int seconds)
    {
        int clamped = ClampTimeoutSeconds(seconds);
        Directory.CreateDirectory(_storageDirectory);
        string path = Path.Combine(_storageDirectory, TimeoutFileName);
        File.WriteAllText(path, clamped.ToString(CultureInfo.InvariantCulture), Encoding.UTF8);
        ApplyUnixFileMode(path);
    }

    public LlmProvider GetSelectedProvider()
    {
        try
        {
            string path = Path.Combine(_storageDirectory, ProviderFileName);
            if (File.Exists(path))
            {
                string text = File.ReadAllText(path, Encoding.UTF8).Trim();
                if (Enum.TryParse<LlmProvider>(text, ignoreCase: true, out LlmProvider provider)
                    && Enum.IsDefined(provider))
                {
                    return provider;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }

        return LlmProvider.Gemini;
    }

    public void SaveSelectedProvider(LlmProvider provider)
    {
        Directory.CreateDirectory(_storageDirectory);
        string path = Path.Combine(_storageDirectory, ProviderFileName);
        File.WriteAllText(path, provider.ToString(), Encoding.UTF8);
        ApplyUnixFileMode(path);
    }

    public bool HasConfiguredKey(LlmProvider provider) => GetApiKeyWithSource(provider).Key is not null;

    public string? GetApiKey(LlmProvider provider) => GetApiKeyWithSource(provider).Key;

    public string? TryGetApiKey(LlmProvider provider) => GetApiKeyWithSource(provider).Key;

    public ApiKeyLookupResult GetApiKeyWithSource(LlmProvider provider)
    {
        string textFileName = provider == LlmProvider.Groq ? GroqKeyFileName : KeyFileName;
        foreach (string dir in _searchDirectories)
        {
            try
            {
                string candidatePath = Path.Combine(dir, textFileName);
                if (!File.Exists(candidatePath))
                {
                    continue;
                }

                string? parsed = ParseKeyFromText(File.ReadAllText(candidatePath, Encoding.UTF8));
                if (parsed is null)
                {
                    continue;
                }

                try
                {
                    SaveProtectedKey(provider, parsed);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException)
                {
                }

                return new ApiKeyLookupResult(parsed, ApiKeySource.TextFile, candidatePath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }
        }

        try
        {
            string encPath = GetProtectedStorePath(provider);
            if (File.Exists(encPath))
            {
                string? decrypted = Decrypt(File.ReadAllBytes(encPath));
                string? parsed = ParseKeyFromText(decrypted);
                if (parsed is not null)
                {
                    return new ApiKeyLookupResult(parsed, ApiKeySource.ProtectedStore, encPath);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException)
        {
        }

        string envName = provider == LlmProvider.Groq ? GroqEnvVarName : EnvVarName;
        string? envParsed = ParseKeyFromText(Environment.GetEnvironmentVariable(envName));
        if (envParsed is not null)
        {
            return new ApiKeyLookupResult(envParsed, ApiKeySource.EnvironmentVariable, envName);
        }

        return new ApiKeyLookupResult(null, ApiKeySource.None, null);
    }

    public void SaveProtectedKey(LlmProvider provider, string apiKey)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new ArgumentException("API key must be provided.", nameof(apiKey));
        }

        Directory.CreateDirectory(_storageDirectory);
        byte[] encrypted = Encrypt(apiKey.Trim());
        string path = GetProtectedStorePath(provider);
        File.WriteAllBytes(path, encrypted);
        ApplyUnixFileMode(path);
    }

    public void DeleteProtectedKey(LlmProvider provider)
    {
        string path = GetProtectedStorePath(provider);
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    private string GetProtectedStorePath(LlmProvider provider)
    {
        string fileName = provider == LlmProvider.Groq ? GroqEncFileName : GeminiEncFileName;
        return Path.Combine(_storageDirectory, fileName);
    }

    private static string ExtractFirstValue(string rawText)
    {
        using var reader = new StringReader(rawText);
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            string trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed.StartsWith('#'))
            {
                continue;
            }

            int commentIndex = trimmed.IndexOf('#', StringComparison.Ordinal);
            if (commentIndex >= 0)
            {
                trimmed = trimmed[..commentIndex].Trim();
            }

            if (trimmed.Length > 0)
            {
                return trimmed;
            }
        }

        return string.Empty;
    }

    private static byte[] DeriveMachineUserKey()
    {
        string machineId = ReadMachineIdOrEmpty();
        string material = $"{Environment.UserName}|{Environment.MachineName}|{machineId}|bl2-echo-linux-v1";
        return SHA256.HashData(Encoding.UTF8.GetBytes(material));
    }

    private static string ReadMachineIdOrEmpty()
    {
        if (!OperatingSystem.IsLinux())
        {
            return string.Empty;
        }

        try
        {
            if (File.Exists("/etc/machine-id"))
            {
                return File.ReadAllText("/etc/machine-id", Encoding.UTF8).Trim();
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }

        return string.Empty;
    }

    private static byte[] Encrypt(string plaintext)
    {
        byte[] key = DeriveMachineUserKey();
        byte[] plainBytes = Encoding.UTF8.GetBytes(plaintext);
        byte[] nonce = RandomNumberGenerator.GetBytes(NonceSize);
        byte[] tag = new byte[TagSize];
        byte[] cipher = new byte[plainBytes.Length];

        try
        {
            using var aes = new AesGcm(key, TagSize);
            aes.Encrypt(nonce, plainBytes, cipher, tag);

            byte[] output = new byte[NonceSize + TagSize + cipher.Length];
            Buffer.BlockCopy(nonce, 0, output, 0, NonceSize);
            Buffer.BlockCopy(tag, 0, output, NonceSize, TagSize);
            Buffer.BlockCopy(cipher, 0, output, NonceSize + TagSize, cipher.Length);
            return output;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
            CryptographicOperations.ZeroMemory(plainBytes);
        }
    }

    private static string? Decrypt(byte[] payload)
    {
        if (payload.Length <= NonceSize + TagSize)
        {
            return null;
        }

        byte[] key = DeriveMachineUserKey();
        ReadOnlySpan<byte> span = payload;
        ReadOnlySpan<byte> nonce = span[..NonceSize];
        ReadOnlySpan<byte> tag = span.Slice(NonceSize, TagSize);
        ReadOnlySpan<byte> cipher = span[(NonceSize + TagSize)..];
        byte[] plainBytes = new byte[cipher.Length];

        try
        {
            using var aes = new AesGcm(key, TagSize);
            aes.Decrypt(nonce, cipher, tag, plainBytes);
            return Encoding.UTF8.GetString(plainBytes);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
            CryptographicOperations.ZeroMemory(plainBytes);
        }
    }

    private static void ApplyUnixFileMode(string path)
    {
        if (OperatingSystem.IsLinux())
        {
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }
    }
}
