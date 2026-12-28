using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using LiveTranslatorOverlay.Core.Auth;

namespace LiveTranslatorOverlay.Core.Profiles
{
    public sealed class ProfileStoreData
    {
        public int SchemaVersion { get; set; } = 3;
        public string ActiveProfileId { get; set; } = "default";
        public Dictionary<string, string> AccountActiveProfileMap { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        public List<UserProfile> Profiles { get; set; } = new();
    }

    public sealed class ProfileManager
    {
        private static readonly Lazy<ProfileManager> _instance = new(() => new ProfileManager());
        public static ProfileManager Instance => _instance.Value;

        private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerOptions.Default)
        {
            WriteIndented = true
        };

        private readonly object _lock = new();
        private ProfileStoreData? _cached;
        private string? _cachedDataDir;

        public event EventHandler<UserProfile>? ActiveProfileChanged;
        public event EventHandler? ProfilesChanged;

        public static string GetProfilesPath() => Path.Combine(AppSettings.DataDirectory, "profiles.json");
        public static string GetAvatarsDirectory() => Path.Combine(AppSettings.DataDirectory, "avatars");

        public ProfileStoreData LoadStore()
        {
            lock (_lock)
            {
                return LoadOrInitializeLocked();
            }
        }

        public IReadOnlyList<UserProfile> GetAllProfiles()
        {
            lock (_lock)
            {
                var store = LoadOrInitializeLocked();
                return store.Profiles.Select(p => p.Clone(p.Id, p.Name)).ToList();
            }
        }

        public IReadOnlyList<UserProfile> GetVisibleProfiles(string? accountId)
        {
            lock (_lock)
            {
                var store = LoadOrInitializeLocked();
                string normalizedAccount = (accountId ?? "").Trim();
                return store.Profiles
                    .Where(p => string.IsNullOrEmpty(p.OwnerAccountId) ||
                                string.Equals(p.OwnerAccountId, normalizedAccount, StringComparison.OrdinalIgnoreCase))
                    .Select(p => p.Clone(p.Id, p.Name))
                    .ToList();
            }
        }

        public UserProfile GetActiveProfile()
        {
            lock (_lock)
            {
                var store = LoadOrInitializeLocked();
                var active = store.Profiles.FirstOrDefault(p => string.Equals(p.Id, store.ActiveProfileId, StringComparison.OrdinalIgnoreCase))
                             ?? store.Profiles[0];
                return active.Clone(active.Id, active.Name);
            }
        }

        public UserProfile SwitchProfile(string profileId, string? currentAccountId = null)
        {
            UserProfile activated;
            lock (_lock)
            {
                var store = LoadOrInitializeLocked();
                var target = store.Profiles.FirstOrDefault(p => string.Equals(p.Id, profileId, StringComparison.OrdinalIgnoreCase));
                if (target == null)
                    throw new KeyNotFoundException($"Profile '{profileId}' was not found.");

                store.ActiveProfileId = target.Id;
                string accountKey = (currentAccountId ?? "").Trim();
                store.AccountActiveProfileMap[accountKey] = target.Id;
                SaveLocked(store);
                SyncActiveProfileToAppSettings(target);
                activated = target.Clone(target.Id, target.Name);
            }

            ActiveProfileChanged?.Invoke(this, activated);
            ProfilesChanged?.Invoke(this, EventArgs.Empty);
            return activated;
        }

        public UserProfile CreateFromTemplate(string templateId, string name, string? ownerAccountId = null, bool activate = true)
        {
            UserProfile created;
            lock (_lock)
            {
                var store = LoadOrInitializeLocked();
                created = ProfileCatalog.CreateFromTemplate(templateId, name, ownerAccountId);
                created.Id = GenerateUniqueId(store, created.Name);
                created.CreatedUtc = DateTime.UtcNow;
                created.UpdatedUtc = DateTime.UtcNow;
                created.Normalize();
                store.Profiles.Add(created);
                if (activate)
                {
                    store.ActiveProfileId = created.Id;
                    store.AccountActiveProfileMap[(ownerAccountId ?? "").Trim()] = created.Id;
                    SyncActiveProfileToAppSettings(created);
                }
                SaveLocked(store);
                created = created.Clone(created.Id, created.Name);
            }

            ProfilesChanged?.Invoke(this, EventArgs.Empty);
            if (activate) ActiveProfileChanged?.Invoke(this, created);
            return created;
        }

        public UserProfile DuplicateProfile(string sourceProfileId, string? newName = null, string? ownerAccountId = null)
        {
            UserProfile copy;
            lock (_lock)
            {
                var store = LoadOrInitializeLocked();
                var source = store.Profiles.FirstOrDefault(p => string.Equals(p.Id, sourceProfileId, StringComparison.OrdinalIgnoreCase))
                             ?? throw new KeyNotFoundException($"Profile '{sourceProfileId}' was not found.");
                string targetName = string.IsNullOrWhiteSpace(newName) ? $"{source.Name} Copy" : newName.Trim();
                copy = source.Clone(GenerateUniqueId(store, targetName), targetName);
                if (ownerAccountId != null) copy.OwnerAccountId = ownerAccountId.Trim();
                copy.CreatedUtc = DateTime.UtcNow;
                copy.UpdatedUtc = DateTime.UtcNow;
                copy.Normalize();
                store.Profiles.Add(copy);
                SaveLocked(store);
                copy = copy.Clone(copy.Id, copy.Name);
            }

            ProfilesChanged?.Invoke(this, EventArgs.Empty);
            return copy;
        }

        public UserProfile SaveProfile(UserProfile profile, bool activate = false)
        {
            if (profile == null) throw new ArgumentNullException(nameof(profile));
            UserProfile saved;
            bool wasActive;
            lock (_lock)
            {
                var store = LoadOrInitializeLocked();
                var sanitized = profile.Clone(profile.Id, profile.Name);
                sanitized.UpdatedUtc = DateTime.UtcNow;
                sanitized.Normalize();

                int index = store.Profiles.FindIndex(p => string.Equals(p.Id, sanitized.Id, StringComparison.OrdinalIgnoreCase));
                if (index >= 0)
                {
                    sanitized.CreatedUtc = store.Profiles[index].CreatedUtc;
                    store.Profiles[index] = sanitized;
                }
                else
                {
                    if (string.IsNullOrWhiteSpace(sanitized.Id))
                        sanitized.Id = GenerateUniqueId(store, sanitized.Name);
                    sanitized.CreatedUtc = DateTime.UtcNow;
                    store.Profiles.Add(sanitized);
                }

                wasActive = activate || string.Equals(store.ActiveProfileId, sanitized.Id, StringComparison.OrdinalIgnoreCase);
                if (activate)
                {
                    store.ActiveProfileId = sanitized.Id;
                    store.AccountActiveProfileMap[sanitized.OwnerAccountId] = sanitized.Id;
                }

                SaveLocked(store);
                if (wasActive)
                    SyncActiveProfileToAppSettings(sanitized);

                saved = sanitized.Clone(sanitized.Id, sanitized.Name);
            }

            ProfilesChanged?.Invoke(this, EventArgs.Empty);
            if (wasActive) ActiveProfileChanged?.Invoke(this, saved);
            return saved;
        }

        public UserProfile ResetToTemplate(string profileId)
        {
            UserProfile reset;
            bool isActive;
            lock (_lock)
            {
                var store = LoadOrInitializeLocked();
                int index = store.Profiles.FindIndex(p => string.Equals(p.Id, profileId, StringComparison.OrdinalIgnoreCase));
                if (index < 0) throw new KeyNotFoundException($"Profile '{profileId}' was not found.");

                var current = store.Profiles[index];
                reset = ProfileCatalog.CreateDefaultPublicProfile(current.Name, current.OwnerAccountId);
                reset.Id = current.Id;
                reset.CreatedUtc = current.CreatedUtc;
                reset.UpdatedUtc = DateTime.UtcNow;
                reset.Normalize();
                store.Profiles[index] = reset;

                isActive = string.Equals(store.ActiveProfileId, reset.Id, StringComparison.OrdinalIgnoreCase);
                SaveLocked(store);
                if (isActive) SyncActiveProfileToAppSettings(reset);
                reset = reset.Clone(reset.Id, reset.Name);
            }

            ProfilesChanged?.Invoke(this, EventArgs.Empty);
            if (isActive) ActiveProfileChanged?.Invoke(this, reset);
            return reset;
        }

        public bool DeleteProfile(string profileId)
        {
            UserProfile? newActive = null;
            lock (_lock)
            {
                var store = LoadOrInitializeLocked();
                if (store.Profiles.Count <= 1) return false;

                int index = store.Profiles.FindIndex(p => string.Equals(p.Id, profileId, StringComparison.OrdinalIgnoreCase));
                if (index < 0) return false;

                bool deletingActive = string.Equals(store.ActiveProfileId, profileId, StringComparison.OrdinalIgnoreCase);
                store.Profiles.RemoveAt(index);

                foreach (var key in store.AccountActiveProfileMap.Where(kv => string.Equals(kv.Value, profileId, StringComparison.OrdinalIgnoreCase)).Select(kv => kv.Key).ToList())
                {
                    store.AccountActiveProfileMap[key] = store.Profiles[0].Id;
                }

                if (deletingActive)
                {
                    store.ActiveProfileId = store.Profiles[0].Id;
                    newActive = store.Profiles[0].Clone(store.Profiles[0].Id, store.Profiles[0].Name);
                    SyncActiveProfileToAppSettings(store.Profiles[0]);
                }
                SaveLocked(store);
            }

            ProfilesChanged?.Invoke(this, EventArgs.Empty);
            if (newActive != null) ActiveProfileChanged?.Invoke(this, newActive);
            return true;
        }

        public UserProfile EnsureGoogleAccountProfile(GoogleAccountSession account)
        {
            if (account == null) throw new ArgumentNullException(nameof(account));
            UserProfile activated;
            lock (_lock)
            {
                var store = LoadOrInitializeLocked();
                string userId = (account.UserId ?? "").Trim();

                if (store.AccountActiveProfileMap.TryGetValue(userId, out string? mappedId))
                {
                    var mapped = store.Profiles.FirstOrDefault(p => string.Equals(p.Id, mappedId, StringComparison.OrdinalIgnoreCase));
                    if (mapped != null)
                    {
                        if (!string.IsNullOrWhiteSpace(account.CachedAvatarFile) && mapped.AvatarKind == "google")
                            mapped.AvatarValue = account.CachedAvatarFile;
                        store.ActiveProfileId = mapped.Id;
                        SaveLocked(store);
                        SyncActiveProfileToAppSettings(mapped);
                        activated = mapped.Clone(mapped.Id, mapped.Name);
                        goto Notify;
                    }
                }

                var existingOwned = store.Profiles.FirstOrDefault(p => string.Equals(p.OwnerAccountId, userId, StringComparison.OrdinalIgnoreCase));
                if (existingOwned != null)
                {
                    if (!string.IsNullOrWhiteSpace(account.CachedAvatarFile) && existingOwned.AvatarKind == "google")
                        existingOwned.AvatarValue = account.CachedAvatarFile;
                    store.ActiveProfileId = existingOwned.Id;
                    store.AccountActiveProfileMap[userId] = existingOwned.Id;
                    SaveLocked(store);
                    SyncActiveProfileToAppSettings(existingOwned);
                    activated = existingOwned.Clone(existingOwned.Id, existingOwned.Name);
                    goto Notify;
                }

                var current = store.Profiles.FirstOrDefault(p => string.Equals(p.Id, store.ActiveProfileId, StringComparison.OrdinalIgnoreCase))
                              ?? store.Profiles[0];
                string displayName = string.IsNullOrWhiteSpace(account.DisplayName)
                    ? (string.IsNullOrWhiteSpace(account.Email) ? "Google Profile" : account.Email.Split('@')[0])
                    : account.DisplayName;

                var personal = current.Clone(GenerateUniqueId(store, displayName), displayName);
                personal.OwnerAccountId = userId;
                if (string.IsNullOrWhiteSpace(personal.Bio))
                    personal.Bio = "EN / JP / ID live subtitles";
                personal.CreatedUtc = DateTime.UtcNow;
                personal.UpdatedUtc = DateTime.UtcNow;
                if (!string.IsNullOrWhiteSpace(account.CachedAvatarFile))
                {
                    personal.AvatarKind = "google";
                    personal.AvatarValue = account.CachedAvatarFile;
                }
                personal.Normalize();
                store.Profiles.Add(personal);
                store.ActiveProfileId = personal.Id;
                store.AccountActiveProfileMap[userId] = personal.Id;
                SaveLocked(store);
                SyncActiveProfileToAppSettings(personal);
                activated = personal.Clone(personal.Id, personal.Name);
            }

        Notify:
            ProfilesChanged?.Invoke(this, EventArgs.Empty);
            ActiveProfileChanged?.Invoke(this, activated);
            return activated;
        }

        public UserProfile ActivateLocalGuestFallback()
        {
            UserProfile activated;
            lock (_lock)
            {
                var store = LoadOrInitializeLocked();
                UserProfile? target = null;
                if (store.AccountActiveProfileMap.TryGetValue("", out string? localId))
                    target = store.Profiles.FirstOrDefault(p => string.Equals(p.Id, localId, StringComparison.OrdinalIgnoreCase) && string.IsNullOrEmpty(p.OwnerAccountId));
                target ??= store.Profiles.FirstOrDefault(p => string.IsNullOrEmpty(p.OwnerAccountId)) ?? store.Profiles[0];

                store.ActiveProfileId = target.Id;
                store.AccountActiveProfileMap[""] = target.Id;
                SaveLocked(store);
                SyncActiveProfileToAppSettings(target);
                activated = target.Clone(target.Id, target.Name);
            }

            ProfilesChanged?.Invoke(this, EventArgs.Empty);
            ActiveProfileChanged?.Invoke(this, activated);
            return activated;
        }

        public UserProfile? RecordAudioUsage(string? profileId, TimeSpan elapsed, DateTimeOffset? utcNow = null)
        {
            long addedSeconds = (long)Math.Floor(elapsed.TotalSeconds);
            if (elapsed > TimeSpan.Zero && addedSeconds <= 0)
            {
                // Round sub-second intervals >= 0.5s up to 1s; ignore tiny noise.
                if (elapsed.TotalSeconds < 0.5) return null;
                addedSeconds = 1;
            }
            if (addedSeconds <= 0) return null;

            DateTimeOffset now = utcNow ?? DateTimeOffset.UtcNow;
            string currentMonthUtc = now.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture);

            UserProfile updated;
            lock (_lock)
            {
                var store = LoadOrInitializeLocked();
                var target = string.IsNullOrWhiteSpace(profileId)
                    ? (store.Profiles.FirstOrDefault(p => string.Equals(p.Id, store.ActiveProfileId, StringComparison.OrdinalIgnoreCase)) ?? store.Profiles[0])
                    : (store.Profiles.FirstOrDefault(p => string.Equals(p.Id, profileId, StringComparison.OrdinalIgnoreCase))
                        ?? store.Profiles.FirstOrDefault(p => string.Equals(p.Id, store.ActiveProfileId, StringComparison.OrdinalIgnoreCase))
                        ?? store.Profiles[0]);

                if (!string.Equals(target.UsageMonthUtc, currentMonthUtc, StringComparison.Ordinal))
                {
                    target.UsageMonthUtc = currentMonthUtc;
                    target.MonthlyAudioSeconds = 0;
                }

                target.TotalAudioSeconds += addedSeconds;
                target.MonthlyAudioSeconds += addedSeconds;
                target.UpdatedUtc = now.UtcDateTime;
                target.Normalize();
                SaveLocked(store);
                updated = target.Clone(target.Id, target.Name);
            }

            ProfilesChanged?.Invoke(this, EventArgs.Empty);
            return updated;
        }

        public static string ImportCustomAvatar(string sourceImagePath)
        {
            if (string.IsNullOrWhiteSpace(sourceImagePath) || !File.Exists(sourceImagePath))
                throw new FileNotFoundException("Avatar image file was not found.", sourceImagePath);

            string ext = Path.GetExtension(sourceImagePath).ToLowerInvariant();
            if (ext is not (".png" or ".jpg" or ".jpeg" or ".bmp" or ".webp"))
                throw new InvalidDataException("Unsupported image format. Choose PNG, JPG, BMP, or WEBP.");

            string avatarsDir = GetAvatarsDirectory();
            Directory.CreateDirectory(avatarsDir);
            string fileName = $"custom-{Guid.NewGuid():N}{ext}";
            string destPath = Path.Combine(avatarsDir, fileName);
            File.Copy(sourceImagePath, destPath, overwrite: true);
            return fileName;
        }

        public static string? ResolveAvatarFilePath(UserProfile? profile)
        {
            if (profile == null || profile.AvatarKind == "builtin" || string.IsNullOrWhiteSpace(profile.AvatarValue))
                return null;
            string candidate = Path.Combine(GetAvatarsDirectory(), Path.GetFileName(profile.AvatarValue));
            return File.Exists(candidate) ? candidate : null;
        }

        public string ExportProfileJson(string profileId)
        {
            lock (_lock)
            {
                var store = LoadOrInitializeLocked();
                var target = store.Profiles.FirstOrDefault(p => string.Equals(p.Id, profileId, StringComparison.OrdinalIgnoreCase))
                             ?? throw new KeyNotFoundException($"Profile '{profileId}' was not found.");
                var copy = target.Clone(target.Id, target.Name);
                copy.OwnerAccountId = ""; // Do not leak Google account ID into shared profile exports.
                copy.CoverImage = "";
                return JsonSerializer.Serialize(copy, JsonOptions);
            }
        }

        public UserProfile ImportProfileJson(string json, string? ownerAccountId = null, bool activate = true)
        {
            if (string.IsNullOrWhiteSpace(json)) throw new InvalidDataException("Profile JSON is empty.");
            var parsed = JsonSerializer.Deserialize<UserProfile>(json, JsonOptions)
                         ?? throw new InvalidDataException("Could not parse profile JSON.");

            UserProfile imported;
            lock (_lock)
            {
                var store = LoadOrInitializeLocked();
                imported = parsed.Clone(GenerateUniqueId(store, parsed.Name), parsed.Name);
                imported.OwnerAccountId = (ownerAccountId ?? "").Trim();
                imported.CoverImage = "";
                if (imported.AvatarKind is "custom" or "google")
                {
                    string? path = ResolveAvatarFilePath(imported);
                    if (path == null)
                    {
                        imported.AvatarKind = "illustrated";
                        imported.AvatarValue = "";
                    }
                }
                else
                {
                    imported.AvatarKind = "illustrated";
                }
                imported.CreatedUtc = DateTime.UtcNow;
                imported.UpdatedUtc = DateTime.UtcNow;
                imported.Normalize();
                store.Profiles.Add(imported);
                if (activate)
                {
                    store.ActiveProfileId = imported.Id;
                    store.AccountActiveProfileMap[imported.OwnerAccountId] = imported.Id;
                    SyncActiveProfileToAppSettings(imported);
                }
                SaveLocked(store);
                imported = imported.Clone(imported.Id, imported.Name);
            }

            ProfilesChanged?.Invoke(this, EventArgs.Empty);
            if (activate) ActiveProfileChanged?.Invoke(this, imported);
            return imported;
        }

        /// <summary>
        /// Public profiles are decoupled from local app translation, STT, and overlay settings.
        /// Keeps local AppSettings untouched when creating, editing, or switching public profiles.
        /// </summary>
        public static void SyncActiveProfileToAppSettings(UserProfile profile)
        {
            _ = profile;
        }

        internal void ResetCacheForTests()
        {
            lock (_lock)
            {
                _cached = null;
                _cachedDataDir = null;
            }
        }

        private ProfileStoreData LoadOrInitializeLocked()
        {
            string currentDataDir = AppSettings.DataDirectory;
            if (_cached != null && string.Equals(_cachedDataDir, currentDataDir, StringComparison.OrdinalIgnoreCase))
                return _cached;

            string path = GetProfilesPath();
            if (File.Exists(path))
            {
                try
                {
                    var loaded = JsonSerializer.Deserialize<ProfileStoreData>(File.ReadAllText(path), JsonOptions);
                    if (loaded != null && loaded.Profiles is { Count: > 0 })
                    {
                        foreach (var p in loaded.Profiles) p.Normalize();
                        if (!loaded.Profiles.Any(p => string.Equals(p.Id, loaded.ActiveProfileId, StringComparison.OrdinalIgnoreCase)))
                            loaded.ActiveProfileId = loaded.Profiles[0].Id;
                        loaded.AccountActiveProfileMap ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                        _cached = loaded;
                        _cachedDataDir = currentDataDir;
                        return loaded;
                    }
                }
                catch
                {
                    // Fall through to clean public profile initialization if corrupted.
                }
            }

            // Ensure AppSettings exists cleanly (preserving any existing DeviceId) without coupling it to public profile fields.
            _ = AppSettings.Load();
            var starterProfiles = ProfileCatalog.CreateStarterProfiles();
            var primary = starterProfiles[0];

            var fresh = new ProfileStoreData
            {
                SchemaVersion = 3,
                ActiveProfileId = primary.Id,
                AccountActiveProfileMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    [""] = primary.Id
                },
                Profiles = starterProfiles
            };
            SaveLocked(fresh);
            _cached = fresh;
            _cachedDataDir = currentDataDir;
            return fresh;
        }

        private void SaveLocked(ProfileStoreData store)
        {
            string path = GetProfilesPath();
            Directory.CreateDirectory(AppSettings.DataDirectory);
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, JsonSerializer.Serialize(store, JsonOptions));
                File.Move(temp, path, overwrite: true);
                _cached = store;
                _cachedDataDir = AppSettings.DataDirectory;
            }
            finally
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
        }

        private static string GenerateUniqueId(ProfileStoreData store, string name)
        {
            string slug = new string((name ?? "profile").ToLowerInvariant().Where(c => char.IsLetterOrDigit(c) || c == '-').ToArray());
            if (string.IsNullOrWhiteSpace(slug)) slug = "profile";
            if (slug.Length > 18) slug = slug[..18];
            string candidate = $"{slug}-{Guid.NewGuid().ToString("N")[..6]}";
            while (store.Profiles.Any(p => string.Equals(p.Id, candidate, StringComparison.OrdinalIgnoreCase)))
                candidate = $"{slug}-{Guid.NewGuid().ToString("N")[..6]}";
            return candidate;
        }
    }
}
