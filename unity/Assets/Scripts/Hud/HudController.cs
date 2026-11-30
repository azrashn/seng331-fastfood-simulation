using System.Globalization;
using System.Text;
using Fastfood.Playback;
using Fastfood.View;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Fastfood.Hud
{
    /// <summary>
    /// Status panel and playback controls (#7). Every number shown comes from replayed
    /// events or meta.json; nothing is estimated or computed from distributions.
    /// Keys: Space play/pause, R restart, 1-4 speed presets.
    /// </summary>
    public class HudController : MonoBehaviour
    {
        static readonly Color ButtonIdle = new Color(1f, 1f, 1f, 0.9f);
        static readonly Color ButtonActive = new Color(0.30f, 0.70f, 0.35f, 1f);

        [SerializeField] EventPlayer player;
        [SerializeField] SimClock clock;
        [SerializeField] PlaybackView view;
        [SerializeField] Text status;
        [SerializeField] Button playButton;
        [SerializeField] Text playLabel;
        [SerializeField] Button restartButton;
        [SerializeField] Button[] speedButtons;

        public void Configure(EventPlayer player, SimClock clock, PlaybackView view, Text status,
            Button playButton, Text playLabel, Button restartButton, Button[] speedButtons)
        {
            this.player = player;
            this.clock = clock;
            this.view = view;
            this.status = status;
            this.playButton = playButton;
            this.playLabel = playLabel;
            this.restartButton = restartButton;
            this.speedButtons = speedButtons;
        }

        void Awake()
        {
            playButton.onClick.AddListener(TogglePlay);
            restartButton.onClick.AddListener(Restart);
            for (int i = 0; i < speedButtons.Length && i < SimClock.SpeedPresets.Length; i++)
            {
                float speed = SimClock.SpeedPresets[i];
                speedButtons[i].onClick.AddListener(() => clock.SetSpeed(speed));
            }
        }

        void Update()
        {
            HandleKeys();
            status.text = BuildStatus(player, clock, view);
            playLabel.text = clock.IsPlaying ? "Durdur" : clock.IsFinished ? "Bitti" : "Oynat";
            for (int i = 0; i < speedButtons.Length && i < SimClock.SpeedPresets.Length; i++)
                speedButtons[i].image.color =
                    Mathf.Approximately(clock.Speed, SimClock.SpeedPresets[i]) ? ButtonActive : ButtonIdle;
        }

        void HandleKeys()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.spaceKey.wasPressedThisFrame) TogglePlay();
            if (kb.rKey.wasPressedThisFrame) Restart();
            if (kb.digit1Key.wasPressedThisFrame) clock.SetSpeed(SimClock.SpeedPresets[0]);
            if (kb.digit2Key.wasPressedThisFrame) clock.SetSpeed(SimClock.SpeedPresets[1]);
            if (kb.digit3Key.wasPressedThisFrame) clock.SetSpeed(SimClock.SpeedPresets[2]);
            if (kb.digit4Key.wasPressedThisFrame) clock.SetSpeed(SimClock.SpeedPresets[3]);
        }

        void TogglePlay() => clock.TogglePlay();

        void Restart()
        {
            player.Restart();
            clock.Play();
        }

        /// <summary>Minutes since start as hh:mm, e.g. 125.4 → "02:05".</summary>
        public static string FormatClock(float minutes)
        {
            int total = Mathf.FloorToInt(Mathf.Max(0f, minutes) + 1e-4f);
            return string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}", total / 60, total % 60);
        }

        public static string FormatSpeed(float speed) =>
            speed.ToString("0.##", CultureInfo.InvariantCulture) + "×";

        public static string BuildStatus(EventPlayer player, SimClock clock, PlaybackView view)
        {
            var meta = player.Log?.Meta;
            var sb = new StringBuilder();
            string end = meta != null ? FormatClock(meta.sim_length_min) : "--:--";
            sb.Append("Senaryo: ").Append(meta != null ? meta.scenario : player.Scenario)
              .Append("    Saat ").Append(FormatClock(clock.SimTime)).Append(" / ").Append(end)
              .Append("    Hız ").Append(FormatSpeed(clock.Speed))
              .Append("    ").Append(clock.IsPlaying ? "oynuyor" : clock.IsFinished ? "bitti" : "duraklatıldı");
            if (meta != null && clock.SimTime < meta.warmup_min) sb.Append("    (ısınma dönemi)");
            sb.AppendLine();

            int takers = meta != null ? meta.order_takers : 0;
            int walkServers = meta != null ? meta.walk_servers : 0;
            int driveServers = meta != null ? meta.drive_servers : 0;
            sb.AppendLine($"Kuyruk — sipariş: {view.OrderQueue.Count} · walk-in: {view.WalkQueue.Count} · drive: {view.DriveQueue.Count}");
            sb.AppendLine($"Meşgul — kasa: {view.BusyOrderTakers}/{takers} · walk-in çalışan: {view.BusyWalkServers}/{walkServers} · drive çalışan: {view.BusyDriveServers}/{driveServers}");
            sb.Append($"Tamamlanan — walk-in: {view.CompletedWalk} · drive: {view.CompletedDrive} · sistemde: {view.InSystem}");
            return sb.ToString();
        }
    }
}
