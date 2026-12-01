using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Fastfood.Playback
{
    /// <summary>A scenario folder that has both events.csv and meta.json.</summary>
    public class ScenarioInfo
    {
        public string Name;
        public SimMeta Meta;
        public string Label;
    }

    /// <summary>
    /// Lists the scenario folders under StreamingAssets (#8), e.g. ot2_base … ot4_drive50.
    /// Labels only repeat what meta.json says; nothing is simulated or estimated here.
    /// </summary>
    public static class ScenarioCatalog
    {
        public const string MockName = "mock";

        /// <summary>Folders under <paramref name="root"/> with events.csv + meta.json, sorted by name, mock last.</summary>
        public static List<ScenarioInfo> Find(string root)
        {
            var result = new List<ScenarioInfo>();
            if (!Directory.Exists(root)) return result;

            foreach (string dir in Directory.GetDirectories(root))
            {
                string metaPath = Path.Combine(dir, "meta.json");
                if (!File.Exists(metaPath) || !File.Exists(Path.Combine(dir, "events.csv"))) continue;

                string name = Path.GetFileName(dir);
                SimMeta meta;
                try
                {
                    meta = JsonUtility.FromJson<SimMeta>(File.ReadAllText(metaPath));
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"ScenarioCatalog: skipping '{name}', meta.json unreadable ({ex.Message})");
                    continue;
                }
                if (meta == null) continue;
                result.Add(new ScenarioInfo { Name = name, Meta = meta, Label = Label(name, meta) });
            }

            return result
                .OrderBy(s => s.Name == MockName)
                .ThenBy(s => s.Name, StringComparer.Ordinal)
                .ToList();
        }

        /// <summary>e.g. "ot3_base · 3 kasa · drive %45".</summary>
        public static string Label(string name, SimMeta meta)
        {
            string label = $"{name} · {meta.order_takers} kasa";
            float share = DriveShare(meta);
            if (share >= 0f)
                label += " · drive %" + Mathf.RoundToInt(share * 100f).ToString(CultureInfo.InvariantCulture);
            return label;
        }

        /// <summary>
        /// Drive-through share of arrivals as set in meta.json:
        /// (1/drive_mean) / (1/walk_mean + 1/drive_mean). Returns -1 if the means are missing.
        /// </summary>
        public static float DriveShare(SimMeta meta)
        {
            if (meta == null || meta.walk_mean_interarrival <= 0f || meta.drive_mean_interarrival <= 0f) return -1f;
            float walkRate = 1f / meta.walk_mean_interarrival;
            float driveRate = 1f / meta.drive_mean_interarrival;
            return driveRate / (walkRate + driveRate);
        }
    }
}
