using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace LiveTranslatorOverlay.Core.Auth
{
    public sealed class GoogleOAuthConfig
    {
        private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerOptions.Default) { WriteIndented = true };

        public string ClientId { get; set; } = "";

        [JsonIgnore]
        public string ClientSecret { get; set; } = "";

        public string ClientSecretProtected { get; set; } = "";

        [JsonIgnore]
        public bool IsConfigured => !string.IsNullOrWhiteSpace(ClientId);

        public static string GetUserConfigPath() => Path.Combine(AppSettings.DataDirectory, "google-oauth.json");

        // Public Desktop ID distributed by the publisher. No downloaded OAuth JSON in the package.
        public static GoogleOAuthConfig FromPublicId(string id)
        {
            string clean = id.Trim();
            return System.Text.RegularExpressions.Regex.IsMatch(clean, @"\A[0-9]+-[A-Za-z0-9_-]+\.apps\.googleusercontent\.com\z")
                ? new GoogleOAuthConfig { ClientId = clean } : new GoogleOAuthConfig();
        }

        public static GoogleOAuthConfig Load()
        {
            string userPath = GetUserConfigPath();
            if (File.Exists(userPath))
            {
                try
                {
                    var parsed = ParseJson(File.ReadAllText(userPath));
                    if (parsed.IsConfigured) return parsed;
                }
                catch { }
            }

            string? envClientId = Environment.GetEnvironmentVariable("LIVE_TRANSLATOR_GOOGLE_CLIENT_ID");
            if (!string.IsNullOrWhiteSpace(envClientId))
            {
                return new GoogleOAuthConfig
                {
                    ClientId = envClientId.Trim(),
                    ClientSecret = (Environment.GetEnvironmentVariable("LIVE_TRANSLATOR_GOOGLE_CLIENT_SECRET") ?? "").Trim()
                };
            }

            string publicPath = Path.Combine(AppContext.BaseDirectory, "google-client-id.txt");
            try
            {
                if (File.Exists(publicPath) && FromPublicId(File.ReadAllText(publicPath)) is { IsConfigured: true } app)
                    return app;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }

            string bundledPath = Path.Combine(AppContext.BaseDirectory, "google-oauth.json");
            if (File.Exists(bundledPath))
            {
                try
                {
                    var parsed = ParseJson(File.ReadAllText(bundledPath));
                    if (parsed.IsConfigured) return parsed;
                }
                catch { }
            }

            return new GoogleOAuthConfig();
        }

        public static GoogleOAuthConfig ParseJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
                throw new InvalidDataException("Google OAuth JSON is empty.");

            if (JsonNode.Parse(json) is not JsonObject root)
                throw new InvalidDataException("Invalid JSON object.");

            JsonObject source = root["installed"] as JsonObject
                ?? root["web"] as JsonObject
                ?? root;

            string clientId = ReadAny(source, "client_id", "ClientId", "clientId");
            string clientSecret = ReadAny(source, "client_secret", "ClientSecret", "clientSecret");
            string protectedSecret = ReadAny(source, "ClientSecretProtected", "clientSecretProtected");

            if (string.IsNullOrWhiteSpace(clientSecret) && !string.IsNullOrWhiteSpace(protectedSecret) && OperatingSystem.IsWindows())
            {
                clientSecret = UnprotectSecret(protectedSecret);
            }

            return new GoogleOAuthConfig
            {
                ClientId = clientId.Trim(),
                ClientSecret = clientSecret.Trim(),
                ClientSecretProtected = protectedSecret
            };
        }

        public static void SaveUserConfig(string clientId, string? clientSecret = null)
        {
            string cleanId = (clientId ?? "").Trim();
            if (string.IsNullOrWhiteSpace(cleanId))
                throw new ArgumentException("Google OAuth Client ID is required.", nameof(clientId));

            string cleanSecret = (clientSecret ?? "").Trim();
            var node = new JsonObject
            {
                ["ClientId"] = cleanId
            };

            if (!string.IsNullOrWhiteSpace(cleanSecret))
            {
                if (OperatingSystem.IsWindows())
                    node["ClientSecretProtected"] = ProtectSecret(cleanSecret);
                else
                    node["ClientSecret"] = cleanSecret;
            }

            string path = GetUserConfigPath();
            Directory.CreateDirectory(AppSettings.DataDirectory);
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, node.ToJsonString(JsonOptions));
                File.Move(temp, path, overwrite: true);
            }
            finally
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
        }

        public static void ClearUserConfig()
        {
            string path = GetUserConfigPath();
            if (File.Exists(path)) File.Delete(path);
        }

        private static string ReadAny(JsonObject obj, params string[] keys)
        {
            foreach (var key in keys)
            {
                if (obj[key] is JsonValue val && val.TryGetValue<string>(out var s) && !string.IsNullOrWhiteSpace(s))
                    return s;
            }
            return "";
        }

        [System.Runtime.Versioning.SupportedOSPlatform("windows")]
        internal static string ProtectSecret(string plain)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(plain);
            try { return Convert.ToBase64String(ProtectedData.Protect(bytes, null, DataProtectionScope.CurrentUser)); }
            finally { CryptographicOperations.ZeroMemory(bytes); }
        }

        [System.Runtime.Versioning.SupportedOSPlatform("windows")]
        internal static string UnprotectSecret(string protectedBase64)
        {
            try
            {
                byte[] bytes = ProtectedData.Unprotect(Convert.FromBase64String(protectedBase64), null, DataProtectionScope.CurrentUser);
                try { return Encoding.UTF8.GetString(bytes); }
                finally { CryptographicOperations.ZeroMemory(bytes); }
            }
            catch
            {
                return "";
            }
        }
    }
}
