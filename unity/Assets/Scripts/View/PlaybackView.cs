using System.Collections.Generic;
using Fastfood.Playback;
using UnityEngine;

namespace Fastfood.View
{
    /// <summary>
    /// Turns replayed events into what is on screen (docs/event-log-format.md):
    /// ARRIVE → order queue, ORDER_START → order taker, ORDER_END → channel queue,
    /// FULFILL_START → channel worker, FULFILL_END → exit.
    /// Counts exposed here are derived only from events (used by the HUD, #7).
    /// </summary>
    public class PlaybackView : MonoBehaviour
    {
        [SerializeField] EventPlayer player;
        [SerializeField] Transform customersParent;
        [SerializeField] CustomerAgent walkPrefab;
        [SerializeField] CustomerAgent carPrefab;

        [SerializeField] Transform walkDoor;
        [SerializeField] Transform driveEntry;
        [SerializeField] Transform walkExit;
        [SerializeField] Transform driveExit;

        [SerializeField] QueueLane orderQueue;
        [SerializeField] QueueLane walkQueue;
        [SerializeField] QueueLane driveQueue;

        [SerializeField] ServerStation[] orderTakers;
        [SerializeField] ServerStation[] walkServers;
        [SerializeField] ServerStation[] driveServers;

        readonly Dictionary<int, CustomerAgent> agents = new Dictionary<int, CustomerAgent>();

        public int CompletedWalk { get; private set; }
        public int CompletedDrive { get; private set; }
        public QueueLane OrderQueue => orderQueue;
        public QueueLane WalkQueue => walkQueue;
        public QueueLane DriveQueue => driveQueue;
        public int BusyOrderTakers => CountBusy(orderTakers);
        public int BusyWalkServers => CountBusy(walkServers);
        public int BusyDriveServers => CountBusy(driveServers);
        /// <summary>Customers currently in the system (not yet at FULFILL_END).</summary>
        public int InSystem => agents.Count;

        void Awake()
        {
            if (player == null) player = GetComponent<EventPlayer>();
        }

        void OnEnable()
        {
            if (player == null) return;
            player.Loaded += OnLoaded;
            player.EventFired += Handle;
            if (player.Log != null) OnLoaded(player.Log);
        }

        void OnDisable()
        {
            if (player == null) return;
            player.Loaded -= OnLoaded;
            player.EventFired -= Handle;
        }

        /// <summary>Sets every reference at once (SceneBuilder and tests).</summary>
        public void Configure(EventPlayer player, Transform customersParent,
            CustomerAgent walkPrefab, CustomerAgent carPrefab,
            Transform walkDoor, Transform driveEntry, Transform walkExit, Transform driveExit,
            QueueLane orderQueue, QueueLane walkQueue, QueueLane driveQueue,
            ServerStation[] orderTakers, ServerStation[] walkServers, ServerStation[] driveServers)
        {
            this.player = player;
            this.customersParent = customersParent;
            this.walkPrefab = walkPrefab;
            this.carPrefab = carPrefab;
            this.walkDoor = walkDoor;
            this.driveEntry = driveEntry;
            this.walkExit = walkExit;
            this.driveExit = driveExit;
            this.orderQueue = orderQueue;
            this.walkQueue = walkQueue;
            this.driveQueue = driveQueue;
            this.orderTakers = orderTakers;
            this.walkServers = walkServers;
            this.driveServers = driveServers;
        }

        /// <summary>New scenario: clear the floor and show as many stations as meta.json says.</summary>
        public void OnLoaded(EventLog log)
        {
            foreach (var a in agents.Values)
                if (a != null) Despawn(a.gameObject);
            agents.Clear();
            orderQueue.Clear();
            walkQueue.Clear();
            driveQueue.Clear();
            ResetStations(orderTakers, log.Meta != null ? log.Meta.order_takers : orderTakers.Length);
            ResetStations(walkServers, log.Meta != null ? log.Meta.walk_servers : walkServers.Length);
            ResetStations(driveServers, log.Meta != null ? log.Meta.drive_servers : driveServers.Length);
            CompletedWalk = CompletedDrive = 0;
        }

        public void Handle(SimEvent e)
        {
            switch (e.Type)
            {
                case SimEventType.Arrive:
                {
                    if (agents.ContainsKey(e.CustomerId)) { Warn(e, "arrived twice"); return; }
                    var agent = Spawn(e);
                    agents[e.CustomerId] = agent;
                    orderQueue.Enqueue(agent);
                    break;
                }
                case SimEventType.OrderStart:
                {
                    if (!TryGet(e, out var agent) || !TryStation(orderTakers, e, out var station)) return;
                    if (!orderQueue.Remove(agent)) Warn(e, "was not in the order queue");
                    station.Assign(agent);
                    break;
                }
                case SimEventType.OrderEnd:
                {
                    if (!TryGet(e, out var agent) || !TryStation(orderTakers, e, out var station)) return;
                    station.Release();
                    LaneFor(e.Channel).Enqueue(agent);
                    break;
                }
                case SimEventType.FulfillStart:
                {
                    if (!TryGet(e, out var agent) || !TryStation(ServersFor(e.Channel), e, out var station)) return;
                    if (!LaneFor(e.Channel).Remove(agent)) Warn(e, "was not in its channel queue");
                    station.Assign(agent);
                    break;
                }
                case SimEventType.FulfillEnd:
                {
                    if (!TryGet(e, out var agent) || !TryStation(ServersFor(e.Channel), e, out var station)) return;
                    station.Release();
                    agents.Remove(e.CustomerId);
                    agent.ExitTo((e.Channel == Channel.Walk ? walkExit : driveExit).position);
                    if (e.Channel == Channel.Walk) CompletedWalk++; else CompletedDrive++;
                    break;
                }
            }
        }

        /// <summary>Puts every agent at its target immediately (screenshots, tests).</summary>
        public void SnapAll()
        {
            foreach (var a in customersParent.GetComponentsInChildren<CustomerAgent>(true)) a.Snap();
        }

        CustomerAgent Spawn(SimEvent e)
        {
            bool walk = e.Channel == Channel.Walk;
            var prefab = walk ? walkPrefab : carPrefab;
            var agent = Instantiate(prefab, customersParent);
            agent.Init(e.CustomerId, e.Channel, (walk ? walkDoor : driveEntry).position);
            return agent;
        }

        QueueLane LaneFor(Channel c) => c == Channel.Walk ? walkQueue : driveQueue;
        ServerStation[] ServersFor(Channel c) => c == Channel.Walk ? walkServers : driveServers;

        bool TryGet(SimEvent e, out CustomerAgent agent)
        {
            if (agents.TryGetValue(e.CustomerId, out agent)) return true;
            Warn(e, "is unknown (no ARRIVE before it)");
            return false;
        }

        bool TryStation(ServerStation[] stations, SimEvent e, out ServerStation station)
        {
            station = null;
            if (e.ServerId < 0 || e.ServerId >= stations.Length || !stations[e.ServerId].gameObject.activeSelf)
            {
                Warn(e, $"uses server {e.ServerId}, which is not in the scene");
                return false;
            }
            station = stations[e.ServerId];
            return true;
        }

        static void ResetStations(ServerStation[] stations, int active)
        {
            if (active > stations.Length)
                Debug.LogWarning($"meta.json asks for {active} servers but the scene has {stations.Length}.");
            for (int i = 0; i < stations.Length; i++)
            {
                stations[i].gameObject.SetActive(i < active);
                stations[i].Release();
            }
        }

        static int CountBusy(ServerStation[] stations)
        {
            int n = 0;
            foreach (var s in stations) if (s.gameObject.activeSelf && s.IsBusy) n++;
            return n;
        }

        static void Despawn(GameObject go)
        {
            if (Application.isPlaying) Destroy(go);
            else DestroyImmediate(go);
        }

        static void Warn(SimEvent e, string problem) =>
            Debug.LogWarning($"PlaybackView: customer {e.CustomerId} ({e}) {problem}; event skipped.");
    }
}
