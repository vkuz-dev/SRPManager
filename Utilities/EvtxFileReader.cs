using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.IO;
using System.Threading;

namespace AWLM.Utilities
{
    /// <summary>
    /// Reads AppLocker events from a saved .evtx file in one forward pass with no query filter,
    /// like Get-WinEvent -Path. Backwards and filtered queries on a large saved file were suspected
    /// of crashing the Event Log service, so all filtering happens here instead.
    /// </summary>
    public static class EvtxFileReader
    {
        private const string Provider = "Microsoft-Windows-AppLocker";
        private const int MinPruneAt = 10000;

        public sealed class Result
        {
            /// <summary>Sorted newest first.</summary>
            public List<AppLockerFileEvent> FileEvents { get; } = new List<AppLockerFileEvent>();
            /// <summary>Sorted newest first.</summary>
            public List<AppLockerAppxEvent> AppxEvents { get; } = new List<AppLockerAppxEvent>();
            /// <summary>Time of the newest AppLocker event in the file, or null if there is none.</summary>
            public DateTime? Newest { get; internal set; }
        }

        /// <param name="days">Days to keep, counted back from the newest AppLocker event; 0 keeps all.</param>
        /// <remarks>Errors opening or reading the file propagate; a single unreadable event is skipped.</remarks>
        public static Result Read(
            string evtxPath,
            int days,
            CancellationToken ct = default,
            IProgress<ParseProgress> progress = null)
        {
            var result = new Result();
            string fileName = Path.GetFileName(evtxPath);
            int recordsRead = 0;
            int pruneAt = MinPruneAt;
            progress?.Report(new ParseProgress { Channel = fileName, EventsRead = 0 });

            using (var reader = new EventLogReader(new EventLogQuery(evtxPath, PathType.FilePath, "*")))
            {
                EventRecord record;
                while ((record = reader.ReadEvent()) != null)
                {
                    ct.ThrowIfCancellationRequested();
                    using (record)
                    {
                        if (++recordsRead % 1000 == 0)
                            progress?.Report(new ParseProgress { Channel = fileName, EventsRead = recordsRead });

                        try
                        {
                            // A saved log can hold other providers that reuse these event IDs.
                            if (record.ProviderName != Provider) continue;
                            bool isFile = GetAppLockerFileLogs.WatchedEventIds.Contains(record.Id);
                            if (!isFile && !GetAppLockerAppxLogs.WatchedEventIds.Contains(record.Id)) continue;

                            DateTime? time = record.TimeCreated;
                            if (time != null && (result.Newest == null || time > result.Newest))
                                result.Newest = time;

                            // Skip parsing events already outside the window; an event without a time can't be placed in it.
                            if (days > 0 && (time == null || time < result.Newest.Value.AddDays(-days))) continue;

                            if (isFile) result.FileEvents.Add(GetAppLockerFileLogs.ParseEvent(record));
                            else result.AppxEvents.Add(GetAppLockerAppxLogs.ParseEvent(record));

                            // As the newest time moves forward, kept events can fall out of the window.
                            // Doubling the threshold keeps pruning cheap when everything stays in it.
                            int kept = result.FileEvents.Count + result.AppxEvents.Count;
                            if (days > 0 && kept >= pruneAt)
                                pruneAt = Math.Max(MinPruneAt, 2 * Prune(result, days));
                        }
                        catch (Exception ex)
                        {
                            Debug.WriteLine("[EvtxFileReader] Skipping event: " + ex.Message);
                        }
                    }
                }
            }

            if (days > 0) Prune(result, days);
            result.FileEvents.Sort((a, b) => b.TimeCreated.CompareTo(a.TimeCreated));
            result.AppxEvents.Sort((a, b) => b.TimeCreated.CompareTo(a.TimeCreated));
            return result;
        }

        /// <summary>Drops events older than the window and returns how many are left.</summary>
        private static int Prune(Result result, int days)
        {
            if (result.Newest != null)
            {
                DateTime cutoff = result.Newest.Value.AddDays(-days);
                result.FileEvents.RemoveAll(e => e.TimeCreated < cutoff);
                result.AppxEvents.RemoveAll(e => e.TimeCreated < cutoff);
            }
            return result.FileEvents.Count + result.AppxEvents.Count;
        }
    }
}
