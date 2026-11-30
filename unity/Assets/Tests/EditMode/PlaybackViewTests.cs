using System.Collections.Generic;
using System.IO;
using Fastfood.Hud;
using Fastfood.View;
using NUnit.Framework;
using UnityEngine;

namespace Fastfood.Playback.Tests
{
    public class PlaybackViewTests
    {
        readonly List<GameObject> created = new List<GameObject>();
        ServerStation[] orderTakers;

        [TearDown]
        public void TearDown()
        {
            foreach (var go in created) if (go != null) Object.DestroyImmediate(go);
            created.Clear();
        }

        GameObject New(string name, Transform parent = null)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            else created.Add(go);
            return go;
        }

        QueueLane Lane(string name, Vector2 head, int slots, out TextMesh label)
        {
            var go = New(name);
            for (int i = 0; i < slots; i++)
                New($"Slot_{i:00}", go.transform).transform.position = head + Vector2.left * (0.5f * i);
            label = New("Overflow", go.transform).AddComponent<TextMesh>();
            var lane = go.AddComponent<QueueLane>();
            lane.SetOverflowLabel(label);
            return lane;
        }

        ServerStation Station(string name, Vector2 pos)
        {
            var go = New(name);
            go.transform.position = pos;
            go.AddComponent<SpriteRenderer>();
            return go.AddComponent<ServerStation>();
        }

        CustomerAgent AgentTemplate(string name)
        {
            var go = New(name);
            go.AddComponent<SpriteRenderer>();
            return go.AddComponent<CustomerAgent>();
        }

        PlaybackView NewView(int slots = 10)
        {
            orderTakers = new[]
            {
                Station("OT0", new Vector2(-1.8f, 1.8f)), Station("OT1", new Vector2(-1.8f, 0.6f)),
                Station("OT2", new Vector2(-1.8f, -0.6f)), Station("OT3", new Vector2(-1.8f, -1.8f)),
            };
            var walk = new[] { Station("W0", new Vector2(6.2f, 3.2f)), Station("W1", new Vector2(6.2f, 2f)) };
            var drive = new[] { Station("D0", new Vector2(6.2f, -2f)), Station("D1", new Vector2(6.2f, -3.2f)) };

            var view = New("View").AddComponent<PlaybackView>();
            view.Configure(null, New("Customers").transform,
                AgentTemplate("WalkTemplate"), AgentTemplate("CarTemplate"),
                New("WalkDoor").transform, New("DriveEntry").transform,
                New("WalkExit").transform, New("DriveExit").transform,
                Lane("OrderQueue", new Vector2(-3.2f, 0f), slots, out _),
                Lane("WalkQueue", new Vector2(4.6f, 2.6f), slots, out _),
                Lane("DriveQueue", new Vector2(4.6f, -2.6f), slots, out _),
                orderTakers, walk, drive);
            return view;
        }

        static EventLog Mock() =>
            EventLogLoader.LoadFolder(Path.Combine(Application.streamingAssetsPath, "mock"));

        [Test]
        public void Mock_CountsMatchEventsAfterEveryRow()
        {
            var log = Mock();
            var view = NewView();
            view.OnLoaded(log);

            int qOrder = 0, bOrder = 0;
            var q = new Dictionary<Channel, int> { [Channel.Walk] = 0, [Channel.Drive] = 0 };
            var b = new Dictionary<Channel, int> { [Channel.Walk] = 0, [Channel.Drive] = 0 };

            foreach (var e in log.Events)
            {
                view.Handle(e);
                switch (e.Type)
                {
                    case SimEventType.Arrive: qOrder++; break;
                    case SimEventType.OrderStart: qOrder--; bOrder++; break;
                    case SimEventType.OrderEnd: bOrder--; q[e.Channel]++; break;
                    case SimEventType.FulfillStart: q[e.Channel]--; b[e.Channel]++; break;
                    case SimEventType.FulfillEnd: b[e.Channel]--; break;
                }
                Assert.AreEqual(qOrder, view.OrderQueue.Count, $"Q_order after {e}");
                Assert.AreEqual(bOrder, view.BusyOrderTakers, $"B_order after {e}");
                Assert.AreEqual(q[Channel.Walk], view.WalkQueue.Count, $"Q_walk after {e}");
                Assert.AreEqual(q[Channel.Drive], view.DriveQueue.Count, $"Q_drive after {e}");
                Assert.AreEqual(b[Channel.Walk], view.BusyWalkServers, $"B_walk after {e}");
                Assert.AreEqual(b[Channel.Drive], view.BusyDriveServers, $"B_drive after {e}");
            }

            Assert.AreEqual(0, view.InSystem);
            Assert.AreEqual(3, view.CompletedWalk);
            Assert.AreEqual(1, view.CompletedDrive);
        }

        [Test]
        public void Mock_CustomersStandWhereTheEventsPutThem()
        {
            var log = Mock();
            var view = NewView();
            view.OnLoaded(log);

            // Up to t = 6.21: #4 has finished ordering and waits at the head of the walk-in queue
            // because both walk-in workers are busy with #1 and #3.
            foreach (var e in log.Events) if (e.Time <= 6.21f) view.Handle(e);
            view.SnapAll();

            var agents = Object.FindObjectsByType<CustomerAgent>(FindObjectsSortMode.None);
            CustomerAgent Find(int id) => System.Array.Find(agents, a => a.CustomerId == id && a.name.Contains("_"));

            Assert.AreEqual(view.WalkQueue.Members[0], Find(4));
            Assert.AreEqual((Vector3)new Vector2(4.6f, 2.6f), Find(4).transform.position, "#4 at walk queue head");
            Assert.AreEqual(new Vector3(6.2f - 0.75f, 3.2f, 0f), Find(1).transform.position, "#1 at walk worker 0");
            Assert.AreEqual(new Vector3(6.2f - 0.75f, -2f, 0f), Find(2).transform.position, "#2 at drive worker 0");
        }

        [Test]
        public void Lane_Overflow_HidesExtrasAndShowsPlusN()
        {
            var lane = Lane("Small", Vector2.zero, 3, out var label);
            var agents = new List<CustomerAgent>();
            for (int i = 0; i < 5; i++)
            {
                var a = AgentTemplate($"A{i}");
                a.Init(i, Channel.Walk, Vector3.zero);
                agents.Add(a);
                lane.Enqueue(a);
            }

            Assert.AreEqual(5, lane.Count);
            Assert.AreEqual(2, lane.OverflowCount);
            Assert.IsTrue(label.gameObject.activeSelf);
            Assert.AreEqual("+2", label.text);
            Assert.IsTrue(agents[2].IsVisible);
            Assert.IsFalse(agents[3].IsVisible);

            lane.Remove(agents[0]);

            Assert.AreEqual("+1", label.text);
            Assert.IsTrue(agents[3].IsVisible, "next customer moves into the freed slot");
            Assert.AreEqual(Vector3.zero, agents[1].Target, "everyone shifts forward");

            lane.Remove(agents[1]);
            Assert.IsFalse(label.gameObject.activeSelf);
        }

        [Test]
        public void Loaded_ShowsFourthOrderTakerOnlyForFour()
        {
            var view = NewView();
            var log = Mock();

            view.OnLoaded(log);
            Assert.IsFalse(orderTakers[3].gameObject.activeSelf);

            log.Meta.order_takers = 4;
            view.OnLoaded(log);
            Assert.IsTrue(orderTakers[3].gameObject.activeSelf);
        }

        [Test]
        public void UnknownServer_IsSkippedWithWarning()
        {
            var view = NewView();
            view.OnLoaded(Mock());
            view.Handle(new SimEvent(0f, 1, Channel.Walk, SimEventType.Arrive, -1, 0));

            UnityEngine.TestTools.LogAssert.Expect(LogType.Warning,
                new System.Text.RegularExpressions.Regex("uses server 3, which is not in the scene"));
            view.Handle(new SimEvent(0f, 1, Channel.Walk, SimEventType.OrderStart, 3, 1));

            Assert.AreEqual(1, view.OrderQueue.Count, "customer stays in the queue");
        }

        [Test]
        public void Hud_FormatsClockAndSpeed()
        {
            Assert.AreEqual("00:00", HudController.FormatClock(0f));
            Assert.AreEqual("02:05", HudController.FormatClock(125.4f));
            Assert.AreEqual("08:00", HudController.FormatClock(480f));
            Assert.AreEqual("5×", HudController.FormatSpeed(5f));
        }

        [Test]
        public void Hud_StatusAtMock621_ShowsEventCounts()
        {
            var log = Mock();
            var view = NewView();
            view.OnLoaded(log);
            foreach (var e in log.Events) if (e.Time <= 6.21f) view.Handle(e);

            var player = New("Player").AddComponent<EventPlayer>();
            player.Load(log);
            var clock = New("Clock").AddComponent<SimClock>();
            clock.Advance(6.21f);

            string text = HudController.BuildStatus(player, clock, view);

            StringAssert.Contains("Senaryo: mock", text);
            StringAssert.Contains("Saat 00:06 / 00:15", text);
            StringAssert.Contains("Kuyruk — sipariş: 0 · walk-in: 1 · drive: 0", text);
            StringAssert.Contains("Meşgul — kasa: 0/3 · walk-in çalışan: 2/2 · drive çalışan: 1/2", text);
            StringAssert.Contains("Tamamlanan — walk-in: 0 · drive: 0 · sistemde: 4", text);
            StringAssert.DoesNotContain("ısınma", text, "mock has warmup_min = 0");
        }

        [Test]
        public void Hud_ShowsWarmupWhileClockIsBeforeIt()
        {
            var log = Mock();
            log.Meta.warmup_min = 60f;
            var view = NewView();
            view.OnLoaded(log);
            var player = New("Player").AddComponent<EventPlayer>();
            player.Load(log);
            var clock = New("Clock").AddComponent<SimClock>();
            clock.Advance(10f);

            StringAssert.Contains("(ısınma dönemi)", HudController.BuildStatus(player, clock, view));
        }
    }
}
