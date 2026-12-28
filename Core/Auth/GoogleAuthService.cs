using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using LiveTranslatorOverlay.Core.Profiles;

namespace LiveTranslatorOverlay.Core.Auth
{
    public sealed class GoogleClientConfigurationException : InvalidOperationException
    {
        public GoogleClientConfigurationException() : base("Google rejected the desktop client configuration.") { }
    }

    public sealed class GoogleOAuthNotConfiguredException : InvalidOperationException
    {
        public GoogleOAuthNotConfiguredException()
            : base("Google sign-in is unavailable in this build.")
        {
        }
    }

    public sealed class GoogleAuthService
    {
        private static readonly Lazy<GoogleAuthService> _instance = new(() => new GoogleAuthService());
        public static GoogleAuthService Instance => _instance.Value;

        internal const string DefaultAuthEndpoint = "https://accounts.google.com/o/oauth2/v2/auth";
        internal const string DefaultTokenEndpoint = "https://oauth2.googleapis.com/token";
        internal const string DefaultUserInfoEndpoint = "https://openidconnect.googleapis.com/v1/userinfo";
        internal const string DefaultRevokeEndpoint = "https://oauth2.googleapis.com/revoke";

        private readonly object _lock = new();
        private HttpClient _httpClient;
        private GoogleAccountSession? _currentSession;
        private string? _loadedFromDir;

        public string AuthEndpoint { get; set; } = DefaultAuthEndpoint;
        public string TokenEndpoint { get; set; } = DefaultTokenEndpoint;
        public string UserInfoEndpoint { get; set; } = DefaultUserInfoEndpoint;
        public string RevokeEndpoint { get; set; } = DefaultRevokeEndpoint;

        public event EventHandler<GoogleAccountSession?>? SessionChanged;

        public GoogleAuthService(HttpClient? httpClient = null)
        {
            _httpClient = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(25) };
        }

        public GoogleAccountSession? CurrentSession
        {
            get
            {
                lock (_lock)
                {
                    string dir = AppSettings.DataDirectory;
                    if (!string.Equals(_loadedFromDir, dir, StringComparison.OrdinalIgnoreCase))
                    {
                        _currentSession = GoogleAccountSession.Load();
                        _loadedFromDir = dir;
                    }
                    return _currentSession;
                }
            }
        }

        public bool IsSignedIn => CurrentSession != null && !string.IsNullOrWhiteSpace(CurrentSession.UserId);

        public static string CreateCodeVerifier()
        {
            byte[] random = RandomNumberGenerator.GetBytes(32);
            return Base64UrlEncode(random);
        }

        public static string ComputeCodeChallenge(string codeVerifier)
        {
            if (string.IsNullOrWhiteSpace(codeVerifier))
                throw new ArgumentException("Code verifier cannot be empty.", nameof(codeVerifier));
            byte[] hash = SHA256.HashData(Encoding.ASCII.GetBytes(codeVerifier));
            return Base64UrlEncode(hash);
        }

        public static string Base64UrlEncode(byte[] bytes) =>
            Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        public string BuildAuthorizationUri(string clientId, string redirectUri, string codeChallenge, string state, bool forceAccountPicker = true)
        {
            var query = new List<string>
            {
                $"client_id={Uri.EscapeDataString(clientId)}",
                $"redirect_uri={Uri.EscapeDataString(redirectUri)}",
                "response_type=code",
                $"scope={Uri.EscapeDataString("openid profile email")}",
                $"code_challenge={Uri.EscapeDataString(codeChallenge)}",
                "code_challenge_method=S256",
                $"state={Uri.EscapeDataString(state)}",
                "access_type=offline"
            };
            if (forceAccountPicker)
                query.Add("prompt=select_account");

            return $"{AuthEndpoint}?{string.Join("&", query)}";
        }

        public static string ValidateCallback(NameValueCollection query, string expectedState)
        {
            string? error = query["error"];
            if (!string.IsNullOrWhiteSpace(error))
            {
                string desc = query["error_description"] ?? error;
                throw new InvalidOperationException($"Google sign-in failed: {desc}");
            }

            string? state = query["state"];
            if (!string.Equals(state, expectedState, StringComparison.Ordinal))
                throw new InvalidOperationException("OAuth state verification failed.");

            string? code = query["code"];
            if (string.IsNullOrWhiteSpace(code))
                throw new InvalidOperationException("Authorization code missing from Google callback.");

            return code;
        }

        public async Task<GoogleAccountSession> SignInAsync(CancellationToken cancellationToken = default, bool forceAccountPicker = true)
        {
            var config = GoogleOAuthConfig.Load();
            if (!config.IsConfigured)
                throw new GoogleOAuthNotConfiguredException();

            int port = GetFreeLoopbackPort();
            string redirectUri = $"http://127.0.0.1:{port}/callback/";
            string state = Base64UrlEncode(RandomNumberGenerator.GetBytes(24));
            string verifier = CreateCodeVerifier();
            string challenge = ComputeCodeChallenge(verifier);
            string authUrl = BuildAuthorizationUri(config.ClientId, redirectUri, challenge, state, forceAccountPicker);

            using var listener = new HttpListener();
            listener.Prefixes.Add(redirectUri);
            listener.Start();

            using var reg = cancellationToken.Register(() =>
            {
                try { listener.Stop(); } catch { }
            });

            Process.Start(new ProcessStartInfo(authUrl) { UseShellExecute = true });

            HttpListenerContext context;
            try
            {
                context = await listener.GetContextAsync().WaitAsync(cancellationToken);
            }
            catch (Exception ex) when (cancellationToken.IsCancellationRequested &&
                ex is HttpListenerException or ObjectDisposedException)
            {
                throw new OperationCanceledException(cancellationToken);
            }

            string code;
            try
            {
                code = ValidateCallback(context.Request.QueryString, state);
                var session = await CompleteCodeExchangeAsync(config, code, redirectUri, verifier, cancellationToken);
                try { await WriteCallbackHtmlAsync(context.Response, true, "Connected. You can close this tab and return to Live Translator Overlay."); }
                catch (Exception ex) when (ex is IOException or HttpListenerException or ObjectDisposedException) { }
                return session;
            }
            catch (Exception ex)
            {
                string reason = ex is OperationCanceledException ? "Sign-in canceled." : "Return to the app to check your connection and try again.";
                try { await WriteCallbackHtmlAsync(context.Response, success: false, reason); } catch { }
                throw;
            }
            finally
            {
                try { listener.Stop(); } catch { }
            }
        }

        internal async Task<GoogleAccountSession> CompleteCodeExchangeAsync(
            GoogleOAuthConfig config,
            string authorizationCode,
            string redirectUri,
            string codeVerifier,
            CancellationToken cancellationToken = default)
        {
            var form = new Dictionary<string, string>
            {
                ["code"] = authorizationCode,
                ["client_id"] = config.ClientId,
                ["redirect_uri"] = redirectUri,
                ["grant_type"] = "authorization_code",
                ["code_verifier"] = codeVerifier
            };
            if (!string.IsNullOrWhiteSpace(config.ClientSecret))
                form["client_secret"] = config.ClientSecret;

            using var tokenRequest = new HttpRequestMessage(HttpMethod.Post, TokenEndpoint)
            {
                Content = new FormUrlEncodedContent(form)
            };
            using var tokenResponse = await _httpClient.SendAsync(tokenRequest, cancellationToken);
            string tokenJson = await tokenResponse.Content.ReadAsStringAsync(cancellationToken);
            if (!tokenResponse.IsSuccessStatusCode)
            {
                string error = ExtractOAuthError(tokenJson);
                if (error.StartsWith("invalid_client", StringComparison.Ordinal) ||
                    error.Contains("client_secret", StringComparison.OrdinalIgnoreCase))
                    throw new GoogleClientConfigurationException();
                throw new InvalidOperationException($"Google token exchange failed ({(int)tokenResponse.StatusCode}): {error}");
            }

            using var tokenDoc = JsonDocument.Parse(tokenJson);
            string accessToken = tokenDoc.RootElement.GetProperty("access_token").GetString()
                                 ?? throw new InvalidOperationException("Google token response omitted access_token.");
            string refreshToken = tokenDoc.RootElement.TryGetProperty("refresh_token", out var rtProp) ? rtProp.GetString() ?? "" : "";
            int expiresIn = tokenDoc.RootElement.TryGetProperty("expires_in", out var expProp) && expProp.TryGetInt32(out int sec) ? sec : 3600;

            using var userReq = new HttpRequestMessage(HttpMethod.Get, UserInfoEndpoint);
            userReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            using var userResp = await _httpClient.SendAsync(userReq, cancellationToken);
            string userJson = await userResp.Content.ReadAsStringAsync(cancellationToken);
            if (!userResp.IsSuccessStatusCode)
                throw new InvalidOperationException($"Failed to read Google profile ({(int)userResp.StatusCode}).");

            using var userDoc = JsonDocument.Parse(userJson);
            var root = userDoc.RootElement;
            string userId = root.TryGetProperty("sub", out var sub) ? sub.GetString() ?? "" : "";
            if (string.IsNullOrWhiteSpace(userId))
                throw new InvalidOperationException("Google profile response omitted user identifier.");

            var session = new GoogleAccountSession
            {
                UserId = userId,
                Email = root.TryGetProperty("email", out var em) ? em.GetString() ?? "" : "",
                DisplayName = root.TryGetProperty("name", out var nm) ? nm.GetString() ?? "" : "",
                GivenName = root.TryGetProperty("given_name", out var gn) ? gn.GetString() ?? "" : "",
                PictureUrl = root.TryGetProperty("picture", out var pic) ? pic.GetString() ?? "" : "",
                EmailVerified = root.TryGetProperty("email_verified", out var ev) && ev.ValueKind == JsonValueKind.True,
                SignedInUtc = DateTime.UtcNow,
                AccessTokenExpiresUtc = DateTime.UtcNow.AddSeconds(Math.Max(60, expiresIn - 60)),
                AccessToken = accessToken,
                RefreshToken = refreshToken
            };

            if (!string.IsNullOrWhiteSpace(session.PictureUrl))
            {
                session.CachedAvatarFile = await TryDownloadAvatarAsync(session.UserId, session.PictureUrl, cancellationToken);
            }

            cancellationToken.ThrowIfCancellationRequested();
            SetCurrentSession(session);
            return session;
        }

        public async Task<bool> RefreshSessionIfNeededAsync(CancellationToken cancellationToken = default)
        {
            var session = CurrentSession;
            if (session == null) return false;
            if (DateTime.UtcNow < session.AccessTokenExpiresUtc && !string.IsNullOrWhiteSpace(session.AccessToken))
                return true;
            if (string.IsNullOrWhiteSpace(session.RefreshToken))
                return false;

            var config = GoogleOAuthConfig.Load();
            if (!config.IsConfigured) return false;

            var form = new Dictionary<string, string>
            {
                ["client_id"] = config.ClientId,
                ["refresh_token"] = session.RefreshToken,
                ["grant_type"] = "refresh_token"
            };
            if (!string.IsNullOrWhiteSpace(config.ClientSecret))
                form["client_secret"] = config.ClientSecret;

            using var req = new HttpRequestMessage(HttpMethod.Post, TokenEndpoint) { Content = new FormUrlEncodedContent(form) };
            using var resp = await _httpClient.SendAsync(req, cancellationToken);
            if (!resp.IsSuccessStatusCode) return false;

            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(cancellationToken));
            if (!doc.RootElement.TryGetProperty("access_token", out var at)) return false;

            session.AccessToken = at.GetString() ?? "";
            int expiresIn = doc.RootElement.TryGetProperty("expires_in", out var exp) && exp.TryGetInt32(out int sec) ? sec : 3600;
            session.AccessTokenExpiresUtc = DateTime.UtcNow.AddSeconds(Math.Max(60, expiresIn - 60));
            SetCurrentSession(session);
            return true;
        }

        public async Task SignOutAsync(CancellationToken cancellationToken = default)
        {
            var session = CurrentSession;
            string tokenToRevoke = !string.IsNullOrWhiteSpace(session?.RefreshToken)
                ? session!.RefreshToken
                : session?.AccessToken ?? "";

            if (!string.IsNullOrWhiteSpace(tokenToRevoke))
            {
                try
                {
                    using var req = new HttpRequestMessage(HttpMethod.Post, RevokeEndpoint)
                    {
                        Content = new FormUrlEncodedContent(new Dictionary<string, string> { ["token"] = tokenToRevoke })
                    };
                    await _httpClient.SendAsync(req, cancellationToken);
                }
                catch { }
            }

            lock (_lock)
            {
                _currentSession = null;
                _loadedFromDir = AppSettings.DataDirectory;
                GoogleAccountSession.DeleteStoredSession();
            }

            SessionChanged?.Invoke(this, null);
        }

        private void SetCurrentSession(GoogleAccountSession session)
        {
            lock (_lock)
            {
                session.Save();
                _currentSession = session;
                _loadedFromDir = AppSettings.DataDirectory;
            }
            SessionChanged?.Invoke(this, session);
        }

        private async Task<string> TryDownloadAvatarAsync(string userId, string pictureUrl, CancellationToken cancellationToken)
        {
            try
            {
                if (!Uri.TryCreate(pictureUrl, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
                    return "";
                using var resp = await _httpClient.GetAsync(uri, cancellationToken);
                if (!resp.IsSuccessStatusCode) return "";
                byte[] bytes = await resp.Content.ReadAsByteArrayAsync(cancellationToken);
                if (bytes.Length == 0 || bytes.Length > 4 * 1024 * 1024) return "";

                string ext = resp.Content.Headers.ContentType?.MediaType switch
                {
                    "image/png" => ".png",
                    "image/webp" => ".webp",
                    _ => ".jpg"
                };
                string hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(userId)))[..12].ToLowerInvariant();
                string fileName = $"google-{hash}{ext}";
                string dir = ProfileManager.GetAvatarsDirectory();
                Directory.CreateDirectory(dir);
                await File.WriteAllBytesAsync(Path.Combine(dir, fileName), bytes, cancellationToken);
                return fileName;
            }
            catch
            {
                return "";
            }
        }

        internal void ResetForTests(HttpClient? httpClient = null)
        {
            lock (_lock)
            {
                _currentSession = null;
                _loadedFromDir = null;
                if (httpClient != null)
                {
                    _httpClient.Dispose();
                    _httpClient = httpClient;
                }
            }
        }

        private static int GetFreeLoopbackPort()
        {
            using var socket = new TcpListener(IPAddress.Loopback, 0);
            socket.Start();
            int port = ((IPEndPoint)socket.LocalEndpoint).Port;
            socket.Stop();
            return port;
        }

        private static string ExtractOAuthError(string json)
        {
            try
            {
                using var doc = JsonDocument.Parse(json);
                string err = doc.RootElement.TryGetProperty("error", out var e) ? e.GetString() ?? "" : "";
                string desc = doc.RootElement.TryGetProperty("error_description", out var d) ? d.GetString() ?? "" : "";
                return string.IsNullOrWhiteSpace(desc) ? err : $"{err}: {desc}";
            }
            catch
            {
                return "Unexpected token endpoint response.";
            }
        }

        private static async Task WriteCallbackHtmlAsync(HttpListenerResponse response, bool success, string message)
        {
            string safeMessage = WebUtility.HtmlEncode(message);
            string accent = success ? "#30D158" : "#FF453A";
            string title = success ? "Signed in to Live Translator" : "Sign-in could not complete";
            string html = $$"""
<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8">
<title>{{title}}</title>
<style>
  body { margin:0; min-height:100vh; display:flex; align-items:center; justify-content:center; background:#0B0C10; color:#F4F4F8; font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',sans-serif; }
  .card { max-width:420px; padding:32px; border-radius:16px; background:#15161C; border:1px solid rgba(255,255,255,0.12); box-shadow:0 24px 60px rgba(0,0,0,0.6); text-align:center; }
  .dot { width:12px; height:12px; border-radius:999px; background:{{accent}}; display:inline-block; margin-bottom:14px; }
  h1 { font-size:20px; margin:0 0 10px 0; font-weight:600; }
  p { font-size:14px; line-height:1.5; color:#A8A8B3; margin:0; }
</style>
</head>
<body>
  <div class="card">
    <span class="dot"></span>
    <h1>{{title}}</h1>
    <p>{{safeMessage}}</p>
  </div>
</body>
</html>
""";
            byte[] buffer = Encoding.UTF8.GetBytes(html);
            response.StatusCode = success ? 200 : 400;
            response.ContentType = "text/html; charset=utf-8";
            response.ContentLength64 = buffer.Length;
            await response.OutputStream.WriteAsync(buffer);
            response.OutputStream.Close();
        }
    }
}
