using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace LiveTranslatorOverlay.Core.Auth
{
    public sealed class GoogleAccountSession
    {
        private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerOptions.Default) { WriteIndented = true };

        public string UserId { get; set; } = "";
        public string Email { get; set; } = "";
        public string DisplayName { get; set; } = "";
        public string GivenName { get; set; } = "";
        public string PictureUrl { get; set; } = "";
        public string CachedAvatarFile { get; set; } = "";
        public bool EmailVerified { get; set; }
        public DateTime SignedInUtc { get; set; } = DateTime.UtcNow;
        public DateTime AccessTokenExpiresUtc { get; set; } = DateTime.MinValue;

        [JsonIgnore]
        public string AccessToken { get; set; } = "";

        [JsonIgnore]
        public string RefreshToken { get; set; } = "";

        public static string GetSessionPath(string? dataDirectory = null) =>
            Path.Combine(string.IsNullOrWhiteSpace(dataDirectory) ? AppSettings.DataDirectory : dataDirectory, "google-account.json");

        public static GoogleAccountSession? Load(string? dataDirectory = null)
        {
            string path = GetSessionPath(dataDirectory);
            if (!File.Exists(path)) return null;
            try
            {
                if (JsonNode.Parse(File.ReadAllText(path)) is not JsonObject json) return null;
                var session = json.Deserialize<GoogleAccountSession>();
                if (session == null || string.IsNullOrWhiteSpace(session.UserId)) return null;

                if (OperatingSystem.IsWindows())
                {
                    string accessProt = json["AccessTokenProtected"]?.GetValue<string>() ?? "";
                    string refreshProt = json["RefreshTokenProtected"]?.GetValue<string>() ?? "";
                    if (!string.IsNullOrWhiteSpace(accessProt))
                        session.AccessToken = GoogleOAuthConfig.UnprotectSecret(accessProt);
                    if (!string.IsNullOrWhiteSpace(refreshProt))
                        session.RefreshToken = GoogleOAuthConfig.UnprotectSecret(refreshProt);
                }
                else
                {
                    session.AccessToken = json["AccessToken"]?.GetValue<string>() ?? "";
                    session.RefreshToken = json["RefreshToken"]?.GetValue<string>() ?? "";
                }
                return session;
            }
            catch
            {
                return null;
            }
        }

        public void Save()
        {
            var node = (JsonObject)JsonSerializer.SerializeToNode(this, JsonOptions)!;
            if (OperatingSystem.IsWindows())
            {
                if (!string.IsNullOrWhiteSpace(AccessToken))
                    node["AccessTokenProtected"] = GoogleOAuthConfig.ProtectSecret(AccessToken);
                if (!string.IsNullOrWhiteSpace(RefreshToken))
                    node["RefreshTokenProtected"] = GoogleOAuthConfig.ProtectSecret(RefreshToken);
            }
            else
            {
                if (!string.IsNullOrWhiteSpace(AccessToken)) node["AccessToken"] = AccessToken;
                if (!string.IsNullOrWhiteSpace(RefreshToken)) node["RefreshToken"] = RefreshToken;
            }

            string path = GetSessionPath();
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

        public static void DeleteStoredSession()
        {
            string path = GetSessionPath();
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
