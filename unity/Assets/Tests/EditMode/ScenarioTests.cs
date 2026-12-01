using System.Collections.Generic;
using System.IO;
using System.Linq;
using Fastfood.Hud;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Fastfood.Playback.Tests
{
    /// <summary>#8: scenario list and switching. Fake scenarios live in a temp folder, never in StreamingAssets.</summary>
    public class ScenarioTests
    {
        string root;
        readonly List<GameObject> created = new List<GameObject>();

        static string MockFolder => Path.Combine(Application.streamingAssetsPath, "mock");

        [SetUp]
        public void SetUp()
        {
            root = Path.Combine(Path.GetTempPath(), "fastfood-scenarios-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var go in created) if (go != null) Object.DestroyImmediate(go);
            created.Clear();
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }

        T New<T>(string name) where T : Component
        {
            var go = new GameObject(name);
            created.Add(go);
            return go.AddComponent<T>();
        }

        /// <summary>A scenario folder with the mock events and a meta.json changed by <paramref name="edit"/>.</summary>
        void MakeScenario(string name, System.Action<SimMeta> edit = null, bool csv = true)
        {
            string dir = Path.Combine(root, name);
            Directory.CreateDirectory(dir);
            var meta = JsonUtility.FromJson<SimMeta>(File.ReadAllText(Path.Combine(MockFolder, "meta.json")));
            meta.scenario = name;
            edit?.Invoke(meta);
            File.WriteAllText(Path.Combine(dir, "meta.json"), JsonUtility.ToJson(meta));
            if (csv) File.Copy(Path.Combine(MockFolder, "events.csv"), Path.Combine(dir, "events.csv"));
        }

        [Test]
        public void Find_ListsCompleteFoldersSortedWithMockLast()
        {
            MakeScenario("ot3_base");
            MakeScenario("mock");
            MakeScenario("ot2_drive25");
            MakeScenario("only_meta", csv: false);

            var names = ScenarioCatalog.Find(root).Select(s => s.Name).ToArray();

            CollectionAssert.AreEqual(new[] { "ot2_drive25", "ot3_base", "mock" }, names);
        }

        [Test]
        public void Find_MissingRoot_IsEmpty()
        {
            Assert.IsEmpty(ScenarioCatalog.Find(Path.Combine(root, "nope")));
        }

        [Test]
        public void Label_RepeatsMetaValues()
        {
            // mock: walk 2.5, drive 3.0 → drive share = (1/3) / (1/2.5 + 1/3) ≈ 0.4545
            var meta = JsonUtility.FromJson<SimMeta>(File.ReadAllText(Path.Combine(MockFolder, "meta.json")));
            Assert.AreEqual("mock · 3 kasa · drive %45", ScenarioCatalog.Label("mock", meta));

            meta.order_takers = 4;
            meta.walk_mean_interarrival = 1f / (0.733f * 0.75f);
            meta.drive_mean_interarrival = 1f / (0.733f * 0.25f);
            Assert.AreEqual("ot4_drive25 · 4 kasa · drive %25", ScenarioCatalog.Label("ot4_drive25", meta));

            meta.drive_mean_interarrival = 0f;
            Assert.AreEqual("x · 4 kasa", ScenarioCatalog.Label("x", meta), "no share without both means");
        }

        ScenarioSelector NewSelector(out EventPlayer player, out SimClock clock, out Dropdown dropdown)
        {
            player = New<EventPlayer>("Player");
            clock = New<SimClock>("Clock");
            dropdown = New<Dropdown>("Dropdown");
            var selector = New<ScenarioSelector>("Selector");
            selector.Configure(player, clock, dropdown);
            return selector;
        }

        [Test]
        public void Select_LoadsTheChosenScenarioFromTheStart()
        {
            MakeScenario("ot3_base");
            MakeScenario("ot4_base", m => m.order_takers = 4);
            var selector = NewSelector(out var player, out var clock, out var dropdown);
            player.LoadScenario("ot3_base", root);
            player.AdvanceTo(10f);
            clock.Pause();

            selector.Populate(root);
            Assert.AreEqual(new[] { "ot3_base · 3 kasa · drive %45", "ot4_base · 4 kasa · drive %45" },
                dropdown.options.Select(o => o.text).ToArray());
            Assert.AreEqual(0, dropdown.value, "dropdown shows the scenario that is playing");

            selector.Select(1);

            Assert.AreEqual("ot4_base", player.Scenario);
            Assert.AreEqual(4, player.Log.Meta.order_takers);
            Assert.AreEqual(0, player.NextIndex, "new scenario starts from its first event");
            Assert.IsTrue(clock.IsPlaying);
        }

        [Test]
        public void Select_BrokenScenario_KeepsTheOldOne()
        {
            MakeScenario("ot3_base");
            MakeScenario("ot2_base", m => m.order_takers = 2);
            File.WriteAllText(Path.Combine(root, "ot2_base", "events.csv"), "not,a,header\n");
            var selector = NewSelector(out var player, out _, out var dropdown);
            player.LoadScenario("ot3_base", root);
            selector.Populate(root);
            Assert.AreEqual(1, dropdown.value);

            UnityEngine.TestTools.LogAssert.Expect(LogType.Error,
                new System.Text.RegularExpressions.Regex("could not load 'ot2_base'"));
            selector.Select(0);

            Assert.AreEqual("ot3_base", player.Scenario);
            Assert.AreEqual(3, player.Log.Meta.order_takers);
            Assert.AreEqual(1, dropdown.value, "dropdown goes back to the playing scenario");
        }
    }
}
