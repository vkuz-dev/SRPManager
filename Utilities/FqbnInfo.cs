using System;
using System.Text.RegularExpressions;

namespace AWLM.Utilities
{
    /// <summary>
    /// A fully qualified binary name from an AppLocker event, split into the fields of a
    /// publisher rule: PUBLISHER\PRODUCT NAME\FILE NAME\VERSION.
    /// </summary>
    public sealed class FqbnInfo
    {
        public string Publisher { get; private set; }
        public string ProductName { get; private set; }
        public string FileName { get; private set; }
        public string FileVersion { get; private set; }

        /// <summary>CN of the publisher, or null when the subject has none (file events start at O=).</summary>
        public string CommonName
        {
            get
            {
                // A quoted value may contain commas: CN="CONTOSO, INC", O=...
                Match match = Regex.Match(Publisher, "(?:^|, )CN=(?:\"(?<cn>[^\"]*)\"|(?<cn>[^,]*))", RegexOptions.IgnoreCase);
                return match.Success ? match.Groups["cn"].Value.Trim() : null;
            }
        }

        /// <summary>Returns null when there is no publisher; unsigned files are logged as "-".</summary>
        public static FqbnInfo TryParse(string fqbn)
        {
            if (string.IsNullOrEmpty(fqbn)) return null;

            // The event log writes quotes as %22, but publisher rules need the real character.
            string[] parts = fqbn.Replace("%22", "\"").Split('\\');
            int last = parts.Length - 1;
            if (last < 3) return null;

            return new FqbnInfo
            {
                Publisher = parts[0].Trim(),
                // Only the product name is free text, so any extra backslash belongs to it.
                ProductName = string.Join("\\", parts, 1, last - 2).Trim(),
                FileName = parts[last - 1].Trim(),
                FileVersion = NormalizeVersion(parts[last].Trim())
            };
        }

        // The event log zero-pads the last part: 2.52.0.1 is written as 2.52.0.01.
        private static string NormalizeVersion(string version) =>
            Version.TryParse(version, out Version parsed) ? parsed.ToString() : version;
    }
}
