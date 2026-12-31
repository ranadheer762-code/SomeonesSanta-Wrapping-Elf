using System;
using System.Collections.Generic;
using UnityEngine;
using SomeoneSanta.WrappingLine;

namespace SomeoneSanta.Gameplay
{
    /// <summary>
    /// Tracks the player's score. Every award is keyed by (gift id, event) so the
    /// same event can never be scored twice for one gift, while a penalty and a
    /// later success for the same gift can both count.
    /// </summary>
    public class ScoreSystem : MonoBehaviour
    {
        [SerializeField] private ScoreConfig config = new ScoreConfig();

        private readonly HashSet<(int giftId, ScoreEvent evt)> awarded = new HashSet<(int, ScoreEvent)>();

        public ScoreConfig Config => config;
        public int TotalScore { get; private set; }
        public int SuccessCount { get; private set; }
        public int PenaltyCount { get; private set; }
        public int MissedCount { get; private set; }

        /// <summary>(delta, reason) for the HUD.</summary>
        public event Action<int, string> ScoreChanged;

        /// <summary>Phase 15: raised after a penalty is applied (used for elf escape reactions).</summary>
        public event Action<ScoreEvent> Penalized;

        public void Configure(ScoreConfig newConfig) => config = newConfig;

        /// <summary>Awards points for a gift event once. Returns false when it was already awarded.</summary>
        public bool AwardForGift(Gift gift, ScoreEvent evt)
        {
            int giftId = gift != null ? gift.GiftId : -1;
            if (!awarded.Add((giftId, evt))) return false;

            int delta = config.PointsFor(evt);
            Apply(delta, evt.ToString());
            return true;
        }

        /// <summary>Awards points not tied to a specific gift (used by handlers).</summary>
        public void Penalize(ScoreEvent evt, string message)
        {
            int delta = config.PointsFor(evt);
            Apply(delta, evt.ToString());
            Penalized?.Invoke(evt);
        }

        private void Apply(int delta, string reason)
        {
            TotalScore += delta;
            if (delta >= 0) SuccessCount++;
            else
            {
                PenaltyCount++;
                if (reason == ScoreEvent.MissedGift.ToString()) MissedCount++;
            }
            ScoreChanged?.Invoke(delta, reason);
        }

        public void ResetScore()
        {
            TotalScore = 0;
            SuccessCount = 0;
            PenaltyCount = 0;
            MissedCount = 0;
            awarded.Clear();
        }
    }
}
