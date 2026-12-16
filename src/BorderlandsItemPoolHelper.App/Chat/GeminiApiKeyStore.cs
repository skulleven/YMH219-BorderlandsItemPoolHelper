using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace BorderlandsItemPoolHelper.App.Chat;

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
    DpapiProtected,
}

public sealed record ApiKeyLookupResult(string? Key, ApiKeySource Source, string? SourceDetail);

internal static partial class NativeDpapi
{
    public const int CRYPTPROTECT_UI_FORBIDDEN = 0x1;

    [StructLayout(LayoutKind.Sequential)]
    public struct DATA_BLOB
    {
        public int cbData;
        public IntPtr pbData;
    }

    [LibraryImport("crypt32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool CryptProtectData(
        ref DATA_BLOB pDataIn,
        IntPtr szDataDescr,
        IntPtr pOptionalEntropy,
        IntPtr pvReserved,
        IntPtr pPromptStruct,
        int dwFlags,
        out DATA_BLOB pDataOut);

    [LibraryImport("crypt32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool CryptUnprotectData(
        ref DATA_BLOB pDataIn,
        IntPtr ppszDataDescr,
        IntPtr pOptionalEntropy,
        IntPtr pvReserved,
        IntPtr pPromptStruct,
        int dwFlags,
        out DATA_BLOB pDataOut);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    public static partial IntPtr LocalFree(IntPtr hMem);
}

public static class DpapiBytes
{
    public static byte[] ProtectBytes(ReadOnlySpan<byte> plaintext)
    {
        if (plaintext.IsEmpty)
        {
            return Array.Empty<byte>();
        }

        byte[] inputCopy = plaintext.ToArray();
        IntPtr inPtr = IntPtr.Zero;
        NativeDpapi.DATA_BLOB inBlob = default;
        NativeDpapi.DATA_BLOB outBlob = default;
        try
        {
            inPtr = Marshal.AllocHGlobal(inputCopy.Length);
            Marshal.Copy(inputCopy, 0, inPtr, inputCopy.Length);
            inBlob.cbData = inputCopy.Length;
            inBlob.pbData = inPtr;

            bool ok = NativeDpapi.CryptProtectData(
                ref inBlob,
                IntPtr.Zero,
                IntPtr.Zero,
                IntPtr.Zero,
                IntPtr.Zero,
                NativeDpapi.CRYPTPROTECT_UI_FORBIDDEN,
                out outBlob);

            if (!ok)
            {
                throw new InvalidOperationException(
                    "CryptProtectData failed with Win32 error " + Marshal.GetLastPInvokeError().ToString(CultureInfo.InvariantCulture));
            }

            byte[] result = new byte[outBlob.cbData];
            Marshal.Copy(outBlob.pbData, result, 0, outBlob.cbData);
            return result;
        }
        finally
        {
            Array.Clear(inputCopy, 0, inputCopy.Length);
            if (inPtr != IntPtr.Zero)
            {
                unsafe
                {
                    new Span<byte>((void*)inPtr, inBlob.cbData).Clear();
                }

                Marshal.FreeHGlobal(inPtr);
            }

            if (outBlob.pbData != IntPtr.Zero)
            {
                _ = NativeDpapi.LocalFree(outBlob.pbData);
            }
        }
    }

    public static byte[] UnprotectBytes(ReadOnlySpan<byte> protectedBlob)
    {
        if (protectedBlob.IsEmpty)
        {
            return Array.Empty<byte>();
        }

        byte[] inputCopy = protectedBlob.ToArray();
        IntPtr inPtr = IntPtr.Zero;
        NativeDpapi.DATA_BLOB inBlob = default;
        NativeDpapi.DATA_BLOB outBlob = default;
        try
        {
            inPtr = Marshal.AllocHGlobal(inputCopy.Length);
            Marshal.Copy(inputCopy, 0, inPtr, inputCopy.Length);
            inBlob.cbData = inputCopy.Length;
            inBlob.pbData = inPtr;

            bool ok = NativeDpapi.CryptUnprotectData(
                ref inBlob,
                IntPtr.Zero,
                IntPtr.Zero,
                IntPtr.Zero,
                IntPtr.Zero,
                NativeDpapi.CRYPTPROTECT_UI_FORBIDDEN,
                out outBlob);

            if (!ok)
            {
                throw new InvalidOperationException(
                    "CryptUnprotectData failed with Win32 error " + Marshal.GetLastPInvokeError().ToString(CultureInfo.InvariantCulture));
            }

            byte[] result = new byte[outBlob.cbData];
            Marshal.Copy(outBlob.pbData, result, 0, outBlob.cbData);
            return result;
        }
        finally
        {
            Array.Clear(inputCopy, 0, inputCopy.Length);
            if (inPtr != IntPtr.Zero)
            {
                unsafe
                {
                    new Span<byte>((void*)inPtr, inBlob.cbData).Clear();
                }

                Marshal.FreeHGlobal(inPtr);
            }

            if (outBlob.pbData != IntPtr.Zero)
            {
                _ = NativeDpapi.LocalFree(outBlob.pbData);
            }
        }
    }
}

public sealed class GeminiApiKeyStore
{
    public const string EnvVarName = "GEMINI_API_KEY";
    public const string KeyFileName = "gemini.apikey.txt";
    public const string ProtectedKeyFileName = "gemini.key.dpapi";

    public const string GroqEnvVarName = "GROQ_API_KEY";
    public const string GroqKeyFileName = "groq.apikey.txt";
    public const string GroqProtectedKeyFileName = "groq.key.dpapi";

    public const string ProviderPreferenceFileName = "llm.provider.txt";

    private const string GeminiPlaceholder = "PASTE_YOUR_GOOGLE_AI_STUDIO_API_KEY_HERE";
    private const string GroqPlaceholder = "PASTE_YOUR_GROQ_API_KEY_HERE";

    private readonly object _sync = new();
    private readonly string _storageDirectory;

    public GeminiApiKeyStore()
        : this(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "BorderlandsItemPoolHelper"))
    {
    }

    public GeminiApiKeyStore(string storageDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(storageDirectory);
        _storageDirectory = storageDirectory;
    }

    public string ProtectedKeyPath => GetProtectedKeyPath(LlmProvider.Gemini);

    public string GetProtectedKeyPath(LlmProvider provider) =>
        Path.Combine(_storageDirectory, provider == LlmProvider.Groq ? GroqProtectedKeyFileName : ProtectedKeyFileName);

    public static string? ParseKeyFromText(string? content)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return null;
        }

        foreach (string rawLine in content.Split('\n'))
        {
            string line = rawLine.Trim().TrimEnd('\r');
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            string value = line;
            if (line.StartsWith(EnvVarName + "=", StringComparison.OrdinalIgnoreCase))
            {
                value = line[(EnvVarName.Length + 1)..].Trim();
            }
            else if (line.StartsWith(GroqEnvVarName + "=", StringComparison.OrdinalIgnoreCase))
            {
                value = line[(GroqEnvVarName.Length + 1)..].Trim();
            }

            value = TrimQuotes(value);
            if (value.Length < 10
                || string.Equals(value, GeminiPlaceholder, StringComparison.OrdinalIgnoreCase)
                || string.Equals(value, GroqPlaceholder, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            return value;
        }

        return null;
    }

    public ApiKeyLookupResult GetApiKeyWithSource(LlmProvider provider)
    {
        lock (_sync)
        {
            string envName = provider == LlmProvider.Groq ? GroqEnvVarName : EnvVarName;
            string? envKey = ParseKeyFromText(Environment.GetEnvironmentVariable(envName));
            if (!string.IsNullOrWhiteSpace(envKey))
            {
                return new ApiKeyLookupResult(envKey, ApiKeySource.EnvironmentVariable, envName);
            }

            string keyFileName = provider == LlmProvider.Groq ? GroqKeyFileName : KeyFileName;
            foreach (string directory in EnumerateSearchDirectories())
            {
                string candidate = Path.Combine(directory, keyFileName);
                if (!File.Exists(candidate))
                {
                    continue;
                }

                string? fileKey = ParseKeyFromText(TryReadText(candidate));
                if (string.IsNullOrWhiteSpace(fileKey))
                {
                    continue;
                }

                TrySealKeyLocked(provider, fileKey);
                return new ApiKeyLookupResult(fileKey, ApiKeySource.TextFile, candidate);
            }

            string dpapiPath = GetProtectedKeyPath(provider);
            string? protectedKey = TryReadProtectedKeyLocked(dpapiPath);
            if (!string.IsNullOrWhiteSpace(protectedKey))
            {
                return new ApiKeyLookupResult(protectedKey, ApiKeySource.DpapiProtected, dpapiPath);
            }

            return new ApiKeyLookupResult(null, ApiKeySource.None, null);
        }
    }

    public string? TryGetApiKey() => GetApiKeyWithSource(LlmProvider.Gemini).Key;

    public string? TryGetApiKey(LlmProvider provider) => GetApiKeyWithSource(provider).Key;

    public bool HasConfiguredKey() => TryGetApiKey(LlmProvider.Gemini) is not null;

    public bool HasConfiguredKey(LlmProvider provider) => TryGetApiKey(provider) is not null;

    public void SaveProtectedKey(string apiKey) => SaveProtectedKey(LlmProvider.Gemini, apiKey);

    public void SaveProtectedKey(LlmProvider provider, string apiKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(apiKey);

        lock (_sync)
        {
            SaveProtectedKeyLocked(provider, apiKey);
        }
    }

    public void DeleteProtectedKey(LlmProvider provider)
    {
        lock (_sync)
        {
            string path = GetProtectedKeyPath(provider);
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    public const int DefaultTimeoutSeconds = 300;
    public const int MinTimeoutSeconds = 10;
    public const int MaxTimeoutSeconds = 600;

    private const string TimeoutPreferenceFileName = "ai_timeout_seconds.txt";

    public static int ClampTimeoutSeconds(int seconds) => Math.Clamp(seconds, MinTimeoutSeconds, MaxTimeoutSeconds);

    public int GetRequestTimeoutSeconds()
    {
        lock (_sync)
        {
            string path = Path.Combine(_storageDirectory, TimeoutPreferenceFileName);
            string? raw = TryReadText(path);
            if (int.TryParse(raw?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
            {
                return ClampTimeoutSeconds(parsed);
            }

            return DefaultTimeoutSeconds;
        }
    }

    public void SaveRequestTimeoutSeconds(int seconds)
    {
        int clamped = ClampTimeoutSeconds(seconds);
        lock (_sync)
        {
            Directory.CreateDirectory(_storageDirectory);
            string path = Path.Combine(_storageDirectory, TimeoutPreferenceFileName);
            File.WriteAllText(path, clamped.ToString(CultureInfo.InvariantCulture), Encoding.UTF8);
        }
    }

    public LlmProvider GetSelectedProvider()
    {
        lock (_sync)
        {
            string path = Path.Combine(_storageDirectory, ProviderPreferenceFileName);
            string? raw = TryReadText(path);
            return string.Equals(raw?.Trim(), nameof(LlmProvider.Groq), StringComparison.OrdinalIgnoreCase)
                ? LlmProvider.Groq
                : LlmProvider.Gemini;
        }
    }

    public void SaveSelectedProvider(LlmProvider provider)
    {
        lock (_sync)
        {
            Directory.CreateDirectory(_storageDirectory);
            string path = Path.Combine(_storageDirectory, ProviderPreferenceFileName);
            File.WriteAllText(path, provider.ToString(), Encoding.UTF8);
        }
    }

    private void SaveProtectedKeyLocked(LlmProvider provider, string apiKey)
    {
        byte[] plaintext = Encoding.UTF8.GetBytes(apiKey.Trim());
        byte[] protectedBytes;
        try
        {
            protectedBytes = DpapiBytes.ProtectBytes(plaintext);
        }
        finally
        {
            Array.Clear(plaintext, 0, plaintext.Length);
        }

        Directory.CreateDirectory(_storageDirectory);
        string targetPath = GetProtectedKeyPath(provider);
        string tempPath = targetPath + ".tmp";
        File.WriteAllBytes(tempPath, protectedBytes);
        File.Move(tempPath, targetPath, overwrite: true);
    }

    private void TrySealKeyLocked(LlmProvider provider, string apiKey)
    {
        try
        {
            SaveProtectedKeyLocked(provider, apiKey);
        }
        catch (Exception)
        {
        }
    }

    private static string? TryReadProtectedKeyLocked(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        byte[] plaintext;
        try
        {
            byte[] blob = File.ReadAllBytes(path);
            plaintext = DpapiBytes.UnprotectBytes(blob);
        }
        catch (Exception)
        {
            return null;
        }

        try
        {
            string key = Encoding.UTF8.GetString(plaintext).Trim();
            return ParseKeyFromText(key);
        }
        finally
        {
            Array.Clear(plaintext, 0, plaintext.Length);
        }
    }

    private static string? TryReadText(string path)
    {
        try
        {
            return File.Exists(path) ? File.ReadAllText(path, Encoding.UTF8) : null;
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static string TrimQuotes(string value)
    {
        if (value.Length >= 2)
        {
            char first = value[0];
            char last = value[^1];
            if ((first == '"' && last == '"') || (first == '\'' && last == '\''))
            {
                return value[1..^1].Trim();
            }
        }

        return value;
    }

    private static IEnumerable<string> EnumerateSearchDirectories()
    {
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);

        if (!string.IsNullOrEmpty(AppContext.BaseDirectory) && seen.Add(AppContext.BaseDirectory))
        {
            yield return AppContext.BaseDirectory;
        }

        string currentDir = Directory.GetCurrentDirectory();
        if (!string.IsNullOrEmpty(currentDir) && seen.Add(currentDir))
        {
            yield return currentDir;
        }

        DirectoryInfo? info = new DirectoryInfo(AppContext.BaseDirectory);
        for (int i = 0; i < 6 && info?.Parent is not null; i++)
        {
            info = info.Parent;
            if (seen.Add(info.FullName))
            {
                yield return info.FullName;
            }
        }
    }
}
