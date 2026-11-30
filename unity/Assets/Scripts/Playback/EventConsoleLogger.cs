using UnityEngine;

namespace Fastfood.Playback
{
    /// <summary>Writes every fired event to the Console with the clock time it fired at (#5 check).</summary>
    public class EventConsoleLogger : MonoBehaviour
    {
        [SerializeField] EventPlayer player;

        void Awake()
        {
            if (player == null) player = GetComponent<EventPlayer>();
        }

        void OnEnable() { if (player != null) player.EventFired += Log; }
        void OnDisable() { if (player != null) player.EventFired -= Log; }

        void Log(SimEvent e)
        {
            float clock = player.Clock != null ? player.Clock.SimTime : e.Time;
            Debug.Log(System.FormattableString.Invariant($"[clock {clock,8:F3}] {e}"));
        }
    }
}
