using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Fastfood.View
{
    /// <summary>
    /// FIFO queue shown on slot points (children named Slot_00.., Slot_00 = head).
    /// Customers beyond the last slot are hidden and counted on a "+N" label.
    /// </summary>
    public class QueueLane : MonoBehaviour
    {
        [SerializeField] TextMesh overflowLabel;

        readonly List<CustomerAgent> members = new List<CustomerAgent>();
        Transform[] slots;

        public int Count => members.Count;
        public int SlotCount => Slots.Length;
        public int OverflowCount => Mathf.Max(0, members.Count - SlotCount);
        public IReadOnlyList<CustomerAgent> Members => members;

        Transform[] Slots => slots ??= transform.Cast<Transform>()
            .Where(t => t.name.StartsWith("Slot_"))
            .OrderBy(t => t.name)
            .ToArray();

        public void SetOverflowLabel(TextMesh label) => overflowLabel = label;

        public void Enqueue(CustomerAgent agent)
        {
            members.Add(agent);
            Relayout();
        }

        /// <summary>Removes the agent (normally the head) and moves everyone behind it forward.</summary>
        public bool Remove(CustomerAgent agent)
        {
            bool removed = members.Remove(agent);
            if (removed)
            {
                agent.SetVisible(true);
                Relayout();
            }
            return removed;
        }

        public void Clear()
        {
            members.Clear();
            Relayout();
        }

        void Relayout()
        {
            var s = Slots;
            for (int i = 0; i < members.Count; i++)
            {
                bool shown = i < s.Length;
                var agent = members[i];
                agent.SetVisible(shown);
                agent.MoveTo(s[Mathf.Min(i, s.Length - 1)].position);
            }

            if (overflowLabel != null)
            {
                int extra = OverflowCount;
                overflowLabel.gameObject.SetActive(extra > 0);
                overflowLabel.text = $"+{extra}";
            }
        }
    }
}
