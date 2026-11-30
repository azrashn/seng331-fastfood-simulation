using UnityEngine;

namespace Fastfood.View
{
    /// <summary>An order taker or worker: gray when idle, green when serving.</summary>
    public class ServerStation : MonoBehaviour
    {
        public static readonly Color IdleColor = new Color(0.60f, 0.60f, 0.60f);
        public static readonly Color BusyColor = new Color(0.30f, 0.70f, 0.35f);

        [Tooltip("Where the served customer stands, relative to the station.")]
        [SerializeField] Vector3 serviceOffset = new Vector3(-0.75f, 0f, 0f);

        SpriteRenderer sprite;

        public CustomerAgent Current { get; private set; }
        public bool IsBusy => Current != null;
        public Vector3 ServicePoint => transform.position + serviceOffset;

        void Awake() => sprite = GetComponent<SpriteRenderer>();

        public void Assign(CustomerAgent agent)
        {
            Current = agent;
            agent.MoveTo(ServicePoint);
            Paint();
        }

        public CustomerAgent Release()
        {
            var agent = Current;
            Current = null;
            Paint();
            return agent;
        }

        void Paint()
        {
            if (sprite == null) sprite = GetComponent<SpriteRenderer>();
            if (sprite != null) sprite.color = IsBusy ? BusyColor : IdleColor;
        }
    }
}
