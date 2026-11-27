using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Security.Principal;

using Microsoft.Win32;

namespace AWLM.Utilities
{
    /// <summary>
    /// Thread-safe cache for SID → account-name translation.
    /// Repeated SIDs (SYSTEM, common domain users) are resolved only once.
    /// </summary>
    public static class SidResolver
    {
        private static readonly ConcurrentDictionary<string, string> _cache =
            new ConcurrentDictionary<string, string>();

        /// <summary>
        /// Extracts a SID string from an event-log property selector result value.
        /// <c>Event/System/Security/@UserID</c> returns a <see cref="SecurityIdentifier"/> object,
        /// while UserData text fields return a plain string.  This method handles both.
        /// </summary>
        public static string ExtractSid(object propValue)
        {
            if (propValue is SecurityIdentifier si) return si.Value;
            return propValue as string;
        }

        /// <summary>
        /// Translates <paramref name="sid"/> to a display name.
        /// If Windows cannot translate it, falls back to this PC's user profiles, then to the
        /// raw SID string. Returns null if the input is empty.
        /// </summary>
        public static string Resolve(string sid)
        {
            if (string.IsNullOrWhiteSpace(sid)) return null;
            return _cache.GetOrAdd(sid, s =>
            {
                try
                {
                    return new SecurityIdentifier(s)
                        .Translate(typeof(NTAccount))
                        .ToString();
                }
                catch
                {
                    return ResolveFromLocalProfile(s) ?? s;
                }
            });
        }

        // The suffix marks a folder name, which is not necessarily the account name.
        private static string ResolveFromLocalProfile(string sid)
        {
            try
            {
                // Parsing first keeps arbitrary text from a saved log out of the registry path.
                string key = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList\"
                             + new SecurityIdentifier(sid).Value;

                using RegistryKey profile = Registry.LocalMachine.OpenSubKey(key);
                string folder = Path.GetFileName(profile?.GetValue("ProfileImagePath") as string);

                return string.IsNullOrEmpty(folder) ? null : folder + " (profile)";
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[SidResolver] Profile lookup failed for " + sid + ": " + ex.Message);
                return null;
            }
        }

        /// <summary>
        /// Translates a SID to a display name, passing through a value that is already a name.
        /// Falls back to the input if translation fails. Use this for values that may be either,
        /// such as a rule's UserOrGroupSid.
        /// </summary>
        public static string ResolveDisplayName(string sidOrName)
        {
            if (string.IsNullOrWhiteSpace(sidOrName)) return sidOrName;
            if (!sidOrName.StartsWith("S-1-", StringComparison.Ordinal)) return sidOrName;

            return Resolve(sidOrName) ?? sidOrName;
        }
    }
}
