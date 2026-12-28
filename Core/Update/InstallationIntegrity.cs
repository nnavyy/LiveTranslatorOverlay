using System.IO;
using System.Security.Cryptography;
using System.Text.Json;

namespace LiveTranslatorOverlay.Core.Update;

internal static class InstallationIntegrity
{
    // Only shipped application files. User data, models and credentials are outside this check.
    private static readonly string[] Files =
    [
        "LiveTranslatorOverlay.exe",
        "LiveTranslatorOverlay.dll",
        "LiveTranslatorOverlay.Shared.dll",
        "LiveTranslatorOverlay.deps.json",
        "LiveTranslatorOverlay.runtimeconfig.json",
        "runtime/speech_worker.py",
        "runtime/translation_worker.py",
        "runtimes/win-x64/whisper.dll",
        "runtimes/noavx/win-x64/whisper.dll"
    ];

    public static Task<string> CheckAsync() => Task.Run(Check);

    private static string Check()
    {
        const string manifestName = "app-integrity.json";
        try
        {
            using var manifest = File.OpenRead(GetLocalPath(manifestName));
            if (manifest.Length is < 1 or > 8192) return "The installation manifest is invalid.";
            using var data = JsonDocument.Parse(manifest);
            var root = data.RootElement;
            if (!root.TryGetProperty("build", out var build) || build.GetString() != AppVersion.Current + ".0" ||
                !root.TryGetProperty("files", out var hashes) || hashes.ValueKind != JsonValueKind.Object)
                return "The installation manifest does not match this app version.";

            var expected = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var entry in hashes.EnumerateObject())
            {
                if (!Files.Contains(entry.Name, StringComparer.Ordinal) || entry.Value.ValueKind != JsonValueKind.String ||
                    entry.Value.GetString() is not { Length: 64 } hash || !hash.All(Uri.IsHexDigit) ||
                    !expected.TryAdd(entry.Name, hash))
                    return "The installation manifest is invalid.";
            }
            if (expected.Count != Files.Length) return "The installation manifest is incomplete.";

            manifest.Position = 0;
            string manifestHash = Convert.ToHexString(SHA256.HashData(manifest));
            var differences = new List<string>();
            foreach (string name in Files)
            {
                try
                {
                    using var file = File.OpenRead(GetLocalPath(name));
                    if (!Convert.ToHexString(SHA256.HashData(file)).Equals(expected[name], StringComparison.OrdinalIgnoreCase))
                        differences.Add($"Different: {name}");
                }
                catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
                {
                    differences.Add($"Missing: {name}");
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    differences.Add($"Could not read: {name}");
                }
            }

            string summary = differences.Count == 0
                ? $"All {Files.Length} checked files match the installation manifest."
                : string.Join("\n", differences);
            return $"{summary}\nManifest SHA-256: {manifestHash}";
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            return "No installation manifest was found. Use a packaged Windows build.";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            return "The installation manifest could not be checked.";
        }
    }

    private static string GetLocalPath(string name)
    {
        string path = AppContext.BaseDirectory;
        foreach (string component in name.Split('/'))
        {
            path = Path.Combine(path, component);
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("The check does not follow file or folder links.");
        }
        return path;
    }
}
