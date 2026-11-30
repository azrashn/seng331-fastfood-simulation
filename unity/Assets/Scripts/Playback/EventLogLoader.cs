using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Fastfood.Playback
{
    public class EventLog
    {
        public SimMeta Meta;
        public IReadOnlyList<SimEvent> Events;
    }

    /// <summary>Reads output/&lt;scenario&gt;/events.csv + meta.json copied into StreamingAssets.</summary>
    public static class EventLogLoader
    {
        public const string Header = "time,customer_id,channel,event,server_id";

        /// <summary>Loads StreamingAssets/&lt;scenario&gt;/.</summary>
        public static EventLog LoadScenario(string scenario) =>
            LoadFolder(Path.Combine(Application.streamingAssetsPath, scenario));

        public static EventLog LoadFolder(string folder)
        {
            string metaPath = Path.Combine(folder, "meta.json");
            string csvPath = Path.Combine(folder, "events.csv");
            if (!File.Exists(metaPath)) throw new FileNotFoundException("meta.json not found", metaPath);
            if (!File.Exists(csvPath)) throw new FileNotFoundException("events.csv not found", csvPath);

            var meta = JsonUtility.FromJson<SimMeta>(File.ReadAllText(metaPath));
            var events = ParseCsv(File.ReadAllLines(csvPath));
            return new EventLog { Meta = meta, Events = events };
        }

        /// <summary>Parses events.csv lines (header included). Throws FormatException with the line number.</summary>
        public static List<SimEvent> ParseCsv(IReadOnlyList<string> lines)
        {
            if (lines.Count == 0 || lines[0].Trim().TrimStart('﻿') != Header)
                throw new FormatException($"events.csv line 1: header must be '{Header}'");

            var events = new List<SimEvent>(lines.Count - 1);
            bool sorted = true;
            for (int i = 1; i < lines.Count; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0) continue;
                int lineNo = i + 1;
                string[] f = line.Split(',');
                if (f.Length != 5)
                    throw new FormatException($"events.csv line {lineNo}: expected 5 columns, got {f.Length}");

                var e = new SimEvent(
                    ParseFloat(f[0], lineNo),
                    ParseInt(f[1], lineNo),
                    ParseChannel(f[2], lineNo),
                    ParseType(f[3], lineNo),
                    ParseInt(f[4], lineNo),
                    events.Count);
                if (events.Count > 0 && e.Time < events[events.Count - 1].Time) sorted = false;
                events.Add(e);
            }

            // The format says rows are already sorted. If not, sort by time but keep
            // the written order for equal times (OrderBy is stable), per the same-time rule.
            if (!sorted)
            {
                Debug.LogWarning("events.csv is not sorted by time; sorting (stable).");
                events = events.OrderBy(e => e.Time).ToList();
            }
            return events;
        }

        static float ParseFloat(string s, int line) =>
            float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float v)
                ? v : throw new FormatException($"events.csv line {line}: bad time '{s}'");

        static int ParseInt(string s, int line) =>
            int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v)
                ? v : throw new FormatException($"events.csv line {line}: bad integer '{s}'");

        static Channel ParseChannel(string s, int line) => s switch
        {
            "WALK" => Channel.Walk,
            "DRIVE" => Channel.Drive,
            _ => throw new FormatException($"events.csv line {line}: unknown channel '{s}'"),
        };

        static SimEventType ParseType(string s, int line) => s switch
        {
            "ARRIVE" => SimEventType.Arrive,
            "ORDER_START" => SimEventType.OrderStart,
            "ORDER_END" => SimEventType.OrderEnd,
            "FULFILL_START" => SimEventType.FulfillStart,
            "FULFILL_END" => SimEventType.FulfillEnd,
            _ => throw new FormatException($"events.csv line {line}: unknown event '{s}'"),
        };
    }
}
