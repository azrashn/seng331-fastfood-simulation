using UnityEngine;

namespace Fastfood.View
{
    /// <summary>
    /// A customer shape that glides to wherever the playback puts it.
    /// Purely visual: positions come from events, never from simulated durations.
    /// </summary>
    public class CustomerAgent : MonoBehaviour
    {
        /// <summary>Every move finishes within this many real seconds, so fast playback never leaves agents behind.</summary>
        public const float MaxTravelSeconds = 0.25f;
        const float MinSpeed = 4f; // world units per real second for short hops

        public int CustomerId { get; private set; }
        public Fastfood.Playback.Channel Channel { get; private set; }
        public Vector3 Target { get; private set; }
        public bool IsExiting { get; private set; }

        float speed;
        Renderer[] renderers;

        public void Init(int customerId, Fastfood.Playback.Channel channel, Vector3 spawn)
        {
            CustomerId = customerId;
            Channel = channel;
            name = $"{channel}_{customerId}";
            transform.position = spawn;
            Target = spawn;
            renderers = GetComponentsInChildren<Renderer>(true);
        }

        public void MoveTo(Vector3 target)
        {
            Target = target;
            float distance = Vector3.Distance(transform.position, target);
            speed = Mathf.Max(MinSpeed, distance / MaxTravelSeconds);
        }

        /// <summary>Walk to the exit, then disappear.</summary>
        public void ExitTo(Vector3 exit)
        {
            IsExiting = true;
            SetVisible(true);
            MoveTo(exit);
        }

        /// <summary>Jump straight to the target (used for screenshots and tests).</summary>
        public void Snap()
        {
            transform.position = Target;
            if (IsExiting) Despawn();
        }

        void Despawn()
        {
            if (Application.isPlaying) Destroy(gameObject);
            else DestroyImmediate(gameObject); // edit-mode tests and screenshots
        }

        public void SetVisible(bool visible)
        {
            if (renderers == null) renderers = GetComponentsInChildren<Renderer>(true);
            foreach (var r in renderers) r.enabled = visible;
        }

        public bool IsVisible => renderers != null && renderers.Length > 0 && renderers[0].enabled;

        void Update()
        {
            transform.position = Vector3.MoveTowards(transform.position, Target, speed * Time.deltaTime);
            if (IsExiting && transform.position == Target) Despawn();
        }
    }
}
