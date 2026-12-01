using System;
using System.Collections.Generic;
using UnityEngine;

namespace Fastfood.Playback
{
    /// <summary>
    /// Loads a scenario and fires its events in file order as the SimClock passes them.
    /// Visual components (#6, #7) subscribe to EventFired; nothing here computes durations.
    /// </summary>
    public class EventPlayer : MonoBehaviour
    {
        [Tooltip("Folder under StreamingAssets, e.g. mock or ot3_base.")]
        [SerializeField] string scenario = "mock";
        [SerializeField] SimClock clock;

        public EventLog Log { get; private set; }
        public int NextIndex { get; private set; }
        public bool IsComplete => Log != null && NextIndex >= Log.Events.Count;

        /// <summary>Raised once per event, in order.</summary>
        public event Action<SimEvent> EventFired;
        /// <summary>Raised after a new scenario is loaded (before any events fire).</summary>
        public event Action<EventLog> Loaded;

        public string Scenario => scenario;
        public SimClock Clock => clock;

        void Awake()
        {
            if (clock == null) clock = GetComponent<SimClock>();
        }

        void OnEnable()
        {
            if (clock != null) clock.Ticked += AdvanceTo;
        }

        void OnDisable()
        {
            if (clock != null) clock.Ticked -= AdvanceTo;
        }

        void Start()
        {
            if (Log == null) LoadScenario(scenario);
        }

        public void LoadScenario(string name) => LoadScenario(name, Application.streamingAssetsPath);

        /// <summary>Loads &lt;root&gt;/&lt;name&gt;/ and restarts from t = 0. Throws if the folder is invalid.</summary>
        public void LoadScenario(string name, string root)
        {
            var log = EventLogLoader.LoadFolder(System.IO.Path.Combine(root, name));
            scenario = name;
            Load(log);
            Debug.Log($"EventPlayer: loaded '{name}' ({Log.Events.Count} events, {Log.Meta.sim_length_min} min)");
        }

        /// <summary>Starts playback of an already parsed log from t = 0 (also used by tests).</summary>
        public void Load(EventLog log)
        {
            Log = log;
            NextIndex = 0;
            if (clock != null)
            {
                clock.ResetClock();
                clock.SetEndTime(log.Meta != null && log.Meta.sim_length_min > 0
                    ? log.Meta.sim_length_min
                    : LastTime(log.Events));
            }
            Loaded?.Invoke(log);
        }

        /// <summary>Back to t = 0 with the same scenario (HUD "Baştan başlat").</summary>
        public void Restart()
        {
            if (Log != null) Load(Log);
        }

        /// <summary>Fires every event with Time &lt;= simTime that has not fired yet, in order.</summary>
        public void AdvanceTo(float simTime)
        {
            if (Log == null) return;
            var events = Log.Events;
            while (NextIndex < events.Count && events[NextIndex].Time <= simTime)
            {
                EventFired?.Invoke(events[NextIndex]);
                NextIndex++;
            }
        }

        static float LastTime(IReadOnlyList<SimEvent> events) =>
            events.Count == 0 ? 0f : events[events.Count - 1].Time;
    }
}
