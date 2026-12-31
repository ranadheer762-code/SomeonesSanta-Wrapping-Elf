using System.Collections.Generic;
using UnityEngine;

namespace SomeoneSanta.WrappingLine
{
    /// <summary>
    /// Gift storage: receives completed gifts and parks them in free slots.
    /// Never stores the same gift twice and never assigns a slot twice.
    /// Phase 08 fixes:
    ///  - ResetStorage() empties the rack between rounds (D2);
    ///  - when every slot is occupied the oldest stored gift is delivered (FIFO recycle)
    ///    so a 180 s round with 20-40 wraps can never jam the line behind a 4-slot rack (D3).
    /// </summary>
    public class GiftStorage : MonoBehaviour
    {
        [SerializeField] private Transform[] slots;

        private bool[] occupied;
        private readonly Dictionary<int, Gift> stored = new Dictionary<int, Gift>();
        private readonly Dictionary<int, int> slotByGift = new Dictionary<int, int>();
        private readonly List<int> insertionOrder = new List<int>();

        public int Capacity => slots != null ? slots.Length : 0;
        public int Count => stored.Count;
        public IReadOnlyDictionary<int, Gift> Stored => stored;

        public void Configure(Transform[] storageSlots)
        {
            slots = storageSlots;
            occupied = new bool[slots.Length];
        }

        private void Awake()
        {
            if (slots != null && (occupied == null || occupied.Length != slots.Length))
                occupied = new bool[slots.Length];
        }

        /// <summary>Empties the rack tracking (round restart). Does not destroy gift objects.</summary>
        public void ResetStorage()
        {
            if (slots != null) occupied = new bool[slots.Length];
            stored.Clear();
            slotByGift.Clear();
            insertionOrder.Clear();
        }

        /// <summary>
        /// Stores a wrapped gift in the first free slot. When the rack is full the oldest
        /// stored gift is delivered (removed from the rack) and its slot is reused.
        /// Returns false for unfinished gifts, duplicates, or when no slots are configured.
        /// </summary>
        public bool Store(Gift gift)
        {
            if (gift == null || !gift.Processed) return false;
            if (stored.ContainsKey(gift.GiftId)) return false;
            if (slots == null || occupied == null || slots.Length == 0) return false;

            int free = -1;
            for (int i = 0; i < slots.Length; i++)
            {
                if (occupied[i] || slots[i] == null) continue;
                free = i;
                break;
            }

            if (free < 0)
            {
                // Rack full: deliver the oldest stored gift and recycle its slot (FIFO).
                while (insertionOrder.Count > 0 && free < 0)
                {
                    int oldestId = insertionOrder[0];
                    insertionOrder.RemoveAt(0);

                    int recycledSlot = -1;
                    if (slotByGift.TryGetValue(oldestId, out int s)) { slotByGift.Remove(oldestId); recycledSlot = s; }

                    if (stored.TryGetValue(oldestId, out Gift oldest))
                    {
                        stored.Remove(oldestId);
                        if (oldest != null) Destroy(oldest.gameObject);
                    }

                    if (recycledSlot >= 0 && recycledSlot < occupied.Length)
                    {
                        occupied[recycledSlot] = false;
                        free = recycledSlot;
                    }
                }
            }

            if (free < 0 || free >= slots.Length || slots[free] == null) return false;

            occupied[free] = true;
            stored.Add(gift.GiftId, gift);
            slotByGift.Add(gift.GiftId, free);
            insertionOrder.Add(gift.GiftId);
            gift.transform.SetPositionAndRotation(slots[free].position, slots[free].rotation);
            gift.State = GiftState.Stored;
            return true;
        }
    }
}
