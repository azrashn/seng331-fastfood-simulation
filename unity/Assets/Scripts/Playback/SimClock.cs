using System;
using UnityEngine;

namespace Fastfood.Playback
{
    /// <summary>
    /// Simulation clock in minutes. Speed = simulated minutes per real second,
    /// so 1× plays a 480-minute shift in 8 real minutes and 60× in 8 seconds.
    /// </summary>
    public class SimClock : MonoBehaviour
    {
        public static readonly float[] SpeedPresets = { 1f, 5f, 20f, 60f };

        [Tooltip("Simulated minutes per real second.")]
        [SerializeField] float speed = 5f;
        [SerializeField] bool playOnStart = true;

        public float SimTime { get; private set; }
        public float EndTime { get; private set; } = float.PositiveInfinity;
        public bool IsPlaying { get; private set; }
        public float Speed => speed;
        public bool IsFinished => SimTime >= EndTime;

        public event Action<float> Ticked;

        void Start()
        {
            if (playOnStart) Play();
        }

        void Update()
        {
            if (IsPlaying) Advance(Time.deltaTime * speed);
        }

        /// <summary>Moves the clock forward by simulated minutes (also used by tests).</summary>
        public void Advance(float simMinutes)
        {
            if (simMinutes <= 0f || IsFinished) return;
            SimTime = Mathf.Min(SimTime + simMinutes, EndTime);
            Ticked?.Invoke(SimTime);
            if (IsFinished) IsPlaying = false;
        }

        public void SetEndTime(float minutes) => EndTime = minutes;
        public void Play() { if (!IsFinished) IsPlaying = true; }
        public void Pause() => IsPlaying = false;
        public void TogglePlay() { if (IsPlaying) Pause(); else Play(); }
        public void SetSpeed(float simMinutesPerSecond) => speed = Mathf.Max(0f, simMinutesPerSecond);

        /// <summary>Back to t = 0. Play/pause state is kept, so loading a scenario does not stop playback.</summary>
        public void ResetClock() => SimTime = 0f;
    }
}
