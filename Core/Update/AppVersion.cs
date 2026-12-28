using System;

namespace LiveTranslatorOverlay.Core.Update
{
    public static class AppVersion
    {
        public static readonly Version Current = Version.Parse(typeof(AppVersion).Assembly.GetName().Version!.ToString(3));
        public static string DisplayString => $"v{Current.Major}.{Current.Minor}.{Current.Build}-beta";

        public static bool IsNewerThanCurrent(string tagOrVersion)
        {
            if (string.IsNullOrWhiteSpace(tagOrVersion)) return false;
            string clean = tagOrVersion.Trim().TrimStart('v', 'V');
            if (Version.TryParse(clean, out var remoteVersion))
            {
                return remoteVersion > Current;
            }
            return false;
        }
    }
}
