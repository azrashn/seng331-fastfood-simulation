using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Fastfood.Playback.Tests
{
    public class PlaybackTests
    {
        static string MockFolder => Path.Combine(Application.streamingAssetsPath, "mock");

        readonly List<GameObject> created = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in created) UnityEngine.Object.DestroyImmediate(go);
            created.Clear();
        }

        EventPlayer NewPlayer(out List<SimEvent> fired)
        {
            var go = new GameObject("TestPlayer");
            created.Add(go);
            var player = go.AddComponent<EventPlayer>();
            var list = new List<SimEvent>();
            player.EventFired += list.Add;
            fired = list;
            return player;
        }

        [Test]
        public void Mock_LoadsAllRowsAndMeta()
        {
            var log = EventLogLoader.LoadFolder(MockFolder);

            Assert.AreEqual(20, log.Events.Count);
            Assert.AreEqual("mock", log.Meta.scenario);
            Assert.AreEqual(3, log.Meta.order_takers);
            Assert.AreEqual(15f, log.Meta.sim_length_min);

            var first = log.Events[0];
            Assert.AreEqual(0.812f, first.Time, 1e-6f);
            Assert.AreEqual(1, first.CustomerId);
            Assert.AreEqual(Channel.Walk, first.Channel);
            Assert.AreEqual(SimEventType.Arrive, first.Type);
            Assert.AreEqual(-1, first.ServerId);
        }

        [Test]
        public void Player_FiresInFileOrder_NeverEarly_AndOnTheFirstTickAfterItsTime()
        {
            var log = EventLogLoader.LoadFolder(MockFolder);
            var player = NewPlayer(out var fired);
            player.Load(log);

            const float step = 0.25f;
            float prev = 0f;
            for (float t = step; t <= 15f + 1e-4f; t += step)
            {
                int before = fired.Count;
                player.AdvanceTo(t);
                for (int i = before; i < fired.Count; i++)
                {
                    Assert.LessOrEqual(fired[i].Time, t, $"{fired[i]} fired early at {t}");
                    Assert.Greater(fired[i].Time, prev, $"{fired[i]} fired late at {t}");
                }
                prev = t;
            }

            Assert.AreEqual(log.Events.Count, fired.Count);
            for (int i = 0; i < fired.Count; i++) Assert.AreEqual(i, fired[i].Row);
            Assert.IsTrue(player.IsComplete);
        }

        [Test]
        public void Player_BigJump_FiresEverythingOnceInOrder()
        {
            var log = EventLogLoader.LoadFolder(MockFolder);
            var player = NewPlayer(out var fired);
            player.Load(log);

            player.AdvanceTo(1000f);
            player.AdvanceTo(1000f);

            Assert.AreEqual(log.Events.Count, fired.Count);
            for (int i = 0; i < fired.Count; i++) Assert.AreEqual(i, fired[i].Row);
        }

        [Test]
        public void Player_SameTimeRows_KeepWrittenOrder()
        {
            var log = EventLogLoader.LoadFolder(MockFolder);
            var player = NewPlayer(out var fired);
            player.Load(log);

            player.AdvanceTo(8.02f);
            var lastTwo = fired.GetRange(fired.Count - 2, 2);

            Assert.AreEqual(SimEventType.FulfillEnd, lastTwo[0].Type);
            Assert.AreEqual(1, lastTwo[0].CustomerId);
            Assert.AreEqual(SimEventType.FulfillStart, lastTwo[1].Type);
            Assert.AreEqual(4, lastTwo[1].CustomerId);
        }

        [Test]
        public void Parse_UnsortedRows_SortedStably()
        {
            var lines = new[]
            {
                EventLogLoader.Header,
                "2.0,1,WALK,ARRIVE,-1",
                "1.0,2,WALK,ARRIVE,-1",
                "1.0,3,DRIVE,ARRIVE,-1",
            };
            UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, "events.csv is not sorted by time; sorting (stable).");

            var events = EventLogLoader.ParseCsv(lines);

            CollectionAssert.AreEqual(new[] { 2, 3, 1 }, events.ConvertAll(e => e.CustomerId));
        }

        [Test]
        public void Parse_HandlesBomAndCarriageReturns()
        {
            var lines = new[] { "﻿" + EventLogLoader.Header + "\r", "0.5,1,DRIVE,ARRIVE,-1\r" };

            var events = EventLogLoader.ParseCsv(lines);

            Assert.AreEqual(1, events.Count);
            Assert.AreEqual(Channel.Drive, events[0].Channel);
        }

        [Test]
        public void Parse_BadInput_ReportsLineNumber()
        {
            Assert.Throws<FormatException>(() => EventLogLoader.ParseCsv(new[] { "time,id" }));

            var ex = Assert.Throws<FormatException>(() => EventLogLoader.ParseCsv(new[]
            {
                EventLogLoader.Header,
                "0.5,1,WALK,ARRIVE,-1",
                "0.9,2,BIKE,ARRIVE,-1",
            }));
            StringAssert.Contains("line 3", ex.Message);

            ex = Assert.Throws<FormatException>(() => EventLogLoader.ParseCsv(new[]
            {
                EventLogLoader.Header,
                "0,5,1,WALK,ARRIVE,-1",
            }));
            StringAssert.Contains("line 2", ex.Message);
        }

        [Test]
        public void ToString_UsesDotEvenOnTurkishSystem()
        {
            var saved = System.Threading.Thread.CurrentThread.CurrentCulture;
            try
            {
                System.Threading.Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("tr-TR");
                var e = new SimEvent(0.812f, 1, Channel.Walk, SimEventType.Arrive, -1, 0);

                Assert.AreEqual("t=0.812 #1 Walk Arrive server=-1", e.ToString());

                // Parsing must not depend on the system language either.
                var parsed = EventLogLoader.ParseCsv(new[] { EventLogLoader.Header, "0.812,1,WALK,ARRIVE,-1" });
                Assert.AreEqual(0.812f, parsed[0].Time, 1e-6f);
            }
            finally
            {
                System.Threading.Thread.CurrentThread.CurrentCulture = saved;
            }
        }

        [Test]
        public void Clock_StopsAtEndTime()
        {
            var go = new GameObject("TestClock");
            created.Add(go);
            var clock = go.AddComponent<SimClock>();
            clock.SetEndTime(10f);
            clock.Play();

            clock.Advance(4f);
            Assert.AreEqual(4f, clock.SimTime, 1e-6f);
            Assert.IsTrue(clock.IsPlaying);

            clock.Advance(100f);
            Assert.AreEqual(10f, clock.SimTime, 1e-6f);
            Assert.IsTrue(clock.IsFinished);
            Assert.IsFalse(clock.IsPlaying);

            clock.Play();
            Assert.IsFalse(clock.IsPlaying, "a finished clock does not start again");
        }
    }
}
