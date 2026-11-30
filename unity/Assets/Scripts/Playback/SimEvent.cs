// Event log types (docs/event-log-format.md). Unity only replays these;
// no simulation, random numbers or service times are computed here.

using System;

namespace Fastfood.Playback
{
    public enum Channel { Walk, Drive }

    public enum SimEventType { Arrive, OrderStart, OrderEnd, FulfillStart, FulfillEnd }

    /// <summary>One row of events.csv.</summary>
    public readonly struct SimEvent
    {
        /// <summary>Minutes since simulation start.</summary>
        public readonly float Time;
        public readonly int CustomerId;
        public readonly Channel Channel;
        public readonly SimEventType Type;
        /// <summary>Order taker (ORDER_*) or channel worker (FULFILL_*) index; -1 for ARRIVE.</summary>
        public readonly int ServerId;
        /// <summary>0-based row index in the file; keeps same-time rows in written order.</summary>
        public readonly int Row;

        public SimEvent(float time, int customerId, Channel channel, SimEventType type, int serverId, int row)
        {
            Time = time;
            CustomerId = customerId;
            Channel = channel;
            Type = type;
            ServerId = serverId;
            Row = row;
        }

        // Invariant culture: "0.812" like events.csv, not "0,812" on a Turkish system.
        public override string ToString() =>
            FormattableString.Invariant($"t={Time:F3} #{CustomerId} {Channel} {Type} server={ServerId}");
    }

    /// <summary>meta.json. Field names match the file so JsonUtility can fill them.</summary>
    [Serializable]
    public class SimMeta
    {
        public string scenario;
        public int seed;
        public float sim_length_min;
        public float warmup_min;
        public int order_takers;
        public int walk_servers;
        public int drive_servers;
        public float walk_mean_interarrival;
        public float drive_mean_interarrival;
    }
}
