using System;
using System.Collections.Generic;
using System.Linq;
using Fastfood.Playback;
using UnityEngine;
using UnityEngine.UI;

namespace Fastfood.Hud
{
    /// <summary>
    /// Scenario dropdown (#8). Lists the StreamingAssets scenario folders and, on selection,
    /// loads that events.csv + meta.json from t = 0. PlaybackView reacts to the load by
    /// clearing the scene and switching order takers 2/3/4 on or off from meta.json.
    /// </summary>
    public class ScenarioSelector : MonoBehaviour
    {
        [SerializeField] EventPlayer player;
        [SerializeField] SimClock clock;
        [SerializeField] Dropdown dropdown;

        string root;
        readonly List<ScenarioInfo> scenarios = new List<ScenarioInfo>();

        public IReadOnlyList<ScenarioInfo> Scenarios => scenarios;

        public void Configure(EventPlayer player, SimClock clock, Dropdown dropdown)
        {
            this.player = player;
            this.clock = clock;
            this.dropdown = dropdown;
        }

        void Start()
        {
            Populate(Application.streamingAssetsPath);
            dropdown.onValueChanged.AddListener(Select);
        }

        /// <summary>Fills the dropdown from the folders under root and marks the scenario that is playing.</summary>
        public void Populate(string root)
        {
            this.root = root;
            scenarios.Clear();
            scenarios.AddRange(ScenarioCatalog.Find(root));

            dropdown.ClearOptions();
            dropdown.AddOptions(scenarios.Select(s => s.Label).ToList());
            int current = scenarios.FindIndex(s => s.Name == player.Scenario);
            if (current >= 0) dropdown.SetValueWithoutNotify(current);
            dropdown.interactable = scenarios.Count > 1;
        }

        /// <summary>Loads the scenario at this dropdown index and starts playing it from t = 0.</summary>
        public void Select(int index)
        {
            if (index < 0 || index >= scenarios.Count) return;
            try
            {
                player.LoadScenario(scenarios[index].Name, root);
                clock.Play();
            }
            catch (Exception ex)
            {
                // Keep playing the old scenario and put the dropdown back on it.
                Debug.LogError($"ScenarioSelector: could not load '{scenarios[index].Name}': {ex.Message}");
                int current = scenarios.FindIndex(s => s.Name == player.Scenario);
                if (current >= 0) dropdown.SetValueWithoutNotify(current);
            }
        }
    }
}
