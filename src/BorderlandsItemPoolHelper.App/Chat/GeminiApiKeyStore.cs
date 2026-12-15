using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace BorderlandsItemPoolHelper.App.Chat;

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

    private const string Placeholder = "PASTE_YOUR_GOOGLE_AI_STUDIO_API_KEY_HERE";
    private const string GeminiKeyPrefix = "GEMINI_API_KEY=";

    private readonly object _sync = new();
    private readonly string _protectedKeyPath;

    public GeminiApiKeyStore()
    {
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string dir = Path.Combine(localAppData, "BorderlandsItemPoolHelper");
        _protectedKeyPath = Path.Combine(dir, ProtectedKeyFileName);
    }

    public string ProtectedKeyPath => _protectedKeyPath;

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

            string value = line.StartsWith(GeminiKeyPrefix, StringComparison.OrdinalIgnoreCase)
                ? line[GeminiKeyPrefix.Length..].Trim()
                : line;

            value = TrimQuotes(value);
            if (value.Length < 10 || string.Equals(value, Placeholder, StringComparison.Ordinal))
            {
                continue;
            }

            return value;
        }

        return null;
    }

    public string? TryGetApiKey()
    {
        lock (_sync)
        {
            string? env = Environment.GetEnvironmentVariable(EnvVarName);
            string? envKey = ParseKeyFromText(env);
            if (!string.IsNullOrWhiteSpace(envKey))
            {
                return envKey;
            }

            foreach (string directory in EnumerateSearchDirectories())
            {
                string candidate = Path.Combine(directory, KeyFileName);
                if (!File.Exists(candidate))
                {
                    continue;
                }

                string? content = TryReadText(candidate);
                string? fileKey = ParseKeyFromText(content);
                if (string.IsNullOrWhiteSpace(fileKey))
                {
                    continue;
                }

                TrySealKey(fileKey);
                return fileKey;
            }

            return TryReadProtectedKey();
        }
    }

    public bool HasConfiguredKey() => TryGetApiKey() is not null;

    public void SaveProtectedKey(string apiKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(apiKey);

        lock (_sync)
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

            string? dir = Path.GetDirectoryName(_protectedKeyPath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            string tempPath = _protectedKeyPath + ".tmp";
            File.WriteAllBytes(tempPath, protectedBytes);
            File.Move(tempPath, _protectedKeyPath, overwrite: true);
        }
    }

    private void TrySealKey(string apiKey)
    {
        try
        {
            SaveProtectedKey(apiKey);
        }
        catch (Exception)
        {
        }
    }

    private string? TryReadProtectedKey()
    {
        if (!File.Exists(_protectedKeyPath))
        {
            return null;
        }

        byte[] plaintext;
        try
        {
            byte[] blob = File.ReadAllBytes(_protectedKeyPath);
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
            return File.ReadAllText(path, Encoding.UTF8);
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

