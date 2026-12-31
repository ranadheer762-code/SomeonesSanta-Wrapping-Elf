using System.Collections.Generic;
using UnityEngine;

namespace SomeoneSanta.WrappingLine
{
    /// <summary>
    /// Orchestrates the wrapping line: spawns gifts, moves them along the belt,
    /// enforces spacing (no overlapping gifts), feeds the wrapping machine one
    /// gift at a time, releases wrapped gifts and hands them to storage.
    /// Phase 08 fixes:
    ///  - the spawn gate counts LIVE gifts (on the belt or at the station) instead of
    ///    all-time spawns, so the line keeps delivering for a whole 180 s round (D1);
    ///  - destroyed gifts (missed / failed) are pruned from the tracking list (D1);
    ///  - a released gift that storage cannot take is destroyed at the exit instead of
    ///    sliding down the belt forever (D3).
    /// </summary>
    public class WrappingLineManager : MonoBehaviour
    {
        [SerializeField] private ConveyorSystem conveyor;
        [SerializeField] private WrappingMachine machine;
        [SerializeField] private GiftStorage storage;
        [SerializeField] private Gift giftPrefab;
        [SerializeField] private float giftSpawnScale = 1.22f; // Phase 14C P4: bigger conveyor gift
        [SerializeField] private Transform entryPoint;
        [SerializeField] private Transform wrapPoint;
        [SerializeField] private Transform exitPoint;
        [SerializeField] private float spawnInterval = 2f;
        [SerializeField] private int maxGifts = 6;
        [SerializeField] private float minSpacing = 0.8f;
        [SerializeField] private float wrapApproachTolerance = 0.05f;

        private readonly List<Gift> gifts = new List<Gift>();
        private Gift activeGift;
        private float spawnTimer;
        private int nextGiftId = 1;

        public ConveyorSystem Conveyor => conveyor;
        public WrappingMachine Machine => machine;
        public GiftStorage Storage => storage;
        public Transform WrapPoint => wrapPoint;
        public IReadOnlyList<Gift> Gifts => gifts;
        public Gift ActiveGift => activeGift;
        public int SpawnedTotal { get; private set; }

        /// <summary>Changing the pacing re-arms the spawn timer so difficulty steps apply immediately.</summary>
        public float SpawnInterval
        {
            get => spawnInterval;
            set { spawnInterval = Mathf.Max(0.05f, value); spawnTimer = spawnInterval; }
        }
        public int MaxGifts { get => maxGifts; set => maxGifts = Mathf.Max(1, value); }

        /// <summary>
        /// Optional gate checked before the machine accepts a gift.
        /// Null (default) preserves the original Phase 05 auto-wrap behaviour.
        /// </summary>
        public System.Func<Gift, bool> WrapGate { get; set; }

        /// <summary>
        /// Phase 08 fix (D10): in the real scene the machine is wired through serialized fields,
        /// so Configure() is never called at runtime and the WrappingCompleted subscription was
        /// missing. A completed wrap then stayed pinned at the station (state Completed, activeGift
        /// never cleared) and the line jammed forever after the first gift. Subscribe here.
        /// </summary>
        private void Awake()
        {
            if (machine != null)
            {
                machine.WrappingCompleted -= OnWrappingCompleted;
                machine.WrappingCompleted += OnWrappingCompleted;
            }
        }

        private void Start()
        {
            // Re-sync in case the machine reference was assigned after Awake (builder / tests).
            if (machine != null)
            {
                machine.WrappingCompleted -= OnWrappingCompleted;
                machine.WrappingCompleted += OnWrappingCompleted;
            }
        }

        public void Configure(ConveyorSystem conveyorSystem, WrappingMachine wrappingMachine, GiftStorage giftStorage,
                              Gift prefab, Transform entry, Transform wrap, Transform exit)
        {
            if (machine != null) machine.WrappingCompleted -= OnWrappingCompleted;

            conveyor = conveyorSystem;
            machine = wrappingMachine;
            storage = giftStorage;
            giftPrefab = prefab;
            entryPoint = entry;
            wrapPoint = wrap;
            exitPoint = exit;

            if (machine != null) machine.WrappingCompleted += OnWrappingCompleted;

            // First automatic spawn only after one full interval.
            spawnTimer = spawnInterval;
        }

        private void OnDestroy()
        {
            if (machine != null) machine.WrappingCompleted -= OnWrappingCompleted;
        }

        private void OnWrappingCompleted(Gift gift)
        {
            if (gift == null) return;
            gift.State = GiftState.Released;
            if (activeGift == gift) activeGift = null;
        }

        public Gift SpawnGift()
        {
            if (giftPrefab == null || entryPoint == null) return null;

            Gift gift = Instantiate(giftPrefab, entryPoint.position, entryPoint.rotation, transform);
            // Phase 14C (P4): bigger gift as the visual focus; children are lifted by the scale delta so
            // the box still rests exactly on the belt (handlers place their models with the same lift).
            float s = Mathf.Max(1f, giftSpawnScale);
            if (s > 1.0001f)
            {
                gift.transform.localScale = Vector3.one * s;
                float lift = 0.225f * (s - 1f) / s;
                for (int ci = 0; ci < gift.transform.childCount; ci++)
                {
                    var ch = gift.transform.GetChild(ci);
                    ch.localPosition += new Vector3(0f, lift, 0f);
                }
            }
            gift.gameObject.SetActive(true);
            gift.SetId(nextGiftId++);
            gift.State = GiftState.Waiting;
            gifts.Add(gift);
            SpawnedTotal++;
            return gift;
        }

        /// <summary>Gifts currently on the belt or at the station (excludes stored and destroyed).</summary>
        public int CountLiveGifts()
        {
            int n = 0;
            for (int i = 0; i < gifts.Count; i++)
            {
                Gift g = gifts[i];
                if (g != null && g.State != GiftState.Stored) n++;
            }
            return n;
        }

        /// <summary>Empties the line: destroys every gift still present and clears tracking (round restart).</summary>
        public void ClearGifts()
        {
            for (int i = 0; i < gifts.Count; i++)
            {
                Gift g = gifts[i];
                if (g != null) Destroy(g.gameObject);
            }
            gifts.Clear();
            activeGift = null;
        }

        private void Update()
        {
            if (conveyor == null) return;

            PruneGoneGifts();

            // Spawn on the belt while the conveyor runs. Phase 08 fix (D1): the cap applies to
            // gifts actually in play, not to the all-time spawn count.
            if (conveyor.IsRunning && giftPrefab != null && entryPoint != null && CountLiveGifts() < maxGifts)
            {
                spawnTimer -= Time.deltaTime;
                if (spawnTimer <= 0f)
                {
                    SpawnGift();
                    spawnTimer = spawnInterval;
                }
            }

            // Front-to-back ordering along +X.
            gifts.Sort((a, b) =>
                (a == null || b == null) ? 0 : a.transform.position.x.CompareTo(b.transform.position.x));

            float step = conveyor.IsRunning ? conveyor.Speed * Time.deltaTime : 0f;

            for (int i = 0; i < gifts.Count; i++)
            {
                Gift gift = gifts[i];
                if (gift == null || gift.State == GiftState.Stored) continue;

                // Closest gift ahead limits how far this one may move.
                float frontLimit = float.MaxValue;
                for (int j = i + 1; j < gifts.Count; j++)
                {
                    if (gifts[j] != null && gifts[j].State != GiftState.Stored)
                    {
                        frontLimit = gifts[j].transform.position.x - minSpacing;
                        break;
                    }
                }

                switch (gift.State)
                {
                    case GiftState.Waiting:
                    case GiftState.Detected:
                    case GiftState.Released:
                        MoveAlongBelt(gift, step, frontLimit);
                        break;

                    case GiftState.Positioning:
                    case GiftState.ReadyToWrap:
                        PositionAtStation(gift, step, frontLimit);
                        break;

                    case GiftState.Wrapping:
                    case GiftState.Completed:
                        // Machine owns the gift; keep it pinned to the station.
                        if (wrapPoint != null)
                            gift.transform.position = Vector3.MoveTowards(
                                gift.transform.position, wrapPoint.position, 5f * Time.deltaTime);
                        break;
                }

                // Station hand-off: front unprocessed gift that reached the station.
                if ((gift.State == GiftState.Waiting || gift.State == GiftState.Detected)
                    && wrapPoint != null && !gift.Processed && activeGift == null
                    && gift.transform.position.x >= wrapPoint.position.x - 0.6f)
                {
                    gift.State = GiftState.Positioning;
                }

                // Release finished gifts to storage. Phase 08 fix (D3): when storage cannot take
                // the gift (no slots configured) it is removed from the line instead of
                // sliding down the belt forever.
                if (gift.State == GiftState.Released && storage != null && exitPoint != null
                    && gift.transform.position.x >= exitPoint.position.x)
                {
                    if (!storage.Store(gift))
                        Destroy(gift.gameObject);
                }
            }
        }

        private void PruneGoneGifts()
        {
            for (int i = gifts.Count - 1; i >= 0; i--)
                if (gifts[i] == null) gifts.RemoveAt(i);
        }

        private void MoveAlongBelt(Gift gift, float step, float frontLimit)
        {
            if (step <= 0f) return;
            Vector3 pos = gift.transform.position;
            float newX = Mathf.Min(pos.x + step, frontLimit);
            if (newX < pos.x) newX = pos.x;   // never move backwards
            gift.transform.position = new Vector3(newX, pos.y, pos.z);
        }

        private void PositionAtStation(Gift gift, float step, float frontLimit)
        {
            if (wrapPoint == null) return;

            // Never close in on the gift ahead while positioning.
            float maxX = Mathf.Max(frontLimit, gift.transform.position.x);
            Vector3 target = new Vector3(Mathf.Min(wrapPoint.position.x, maxX),
                                         wrapPoint.position.y, wrapPoint.position.z);

            if (step > 0f)
                gift.transform.position = Vector3.MoveTowards(gift.transform.position, target, step * 2f);

            bool atPoint = maxX >= wrapPoint.position.x - wrapApproachTolerance
                           && (gift.transform.position - wrapPoint.position).sqrMagnitude
                              < wrapApproachTolerance * wrapApproachTolerance;

            gift.State = atPoint ? GiftState.ReadyToWrap : GiftState.Positioning;

            // Phase 06 addition: optional gate so gameplay can require a player request
            // before the machine takes a gift. Null gate keeps the original Phase 05 behaviour.
            if (atPoint && !gift.Processed && machine != null && !machine.Busy && activeGift == null
                && (WrapGate == null || WrapGate(gift)))
            {
                if (machine.StartWrapping(gift))
                    activeGift = gift;
            }
        }
    }
}
