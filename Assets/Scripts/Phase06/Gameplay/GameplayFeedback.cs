using System;
using System.Collections.Generic;
using UnityEngine;

namespace SomeoneSanta.Gameplay
{
    /// <summary>
    /// Short-lived gameplay messages shown by the HUD
    /// (gift detected, wrapping started, bonuses, penalties...).
    /// </summary>
    public class GameplayFeedback : MonoBehaviour
    {
        private readonly List<(string text, float expiresAt)> messages = new List<(string, float)>();
        private readonly List<(string text, float expiresAt)> buffer = new List<(string, float)>();

        [SerializeField] private float messageLifetime = 4f;
        [SerializeField] private int maxMessages = 6;

        public IReadOnlyList<(string text, float expiresAt)> Messages => messages;

        /// <summary>Raised for every new feedback line (used by the Phase 07 audio director).</summary>
        public event Action<string> MessageShown;

        public void Show(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            messages.Add((text, Time.time + messageLifetime));
            if (messages.Count > maxMessages) messages.RemoveAt(0);
            MessageShown?.Invoke(text);
        }

        private void Update()
        {
            if (messages.Count == 0) return;
            buffer.Clear();
            foreach (var m in messages)
                if (m.expiresAt > Time.time) buffer.Add(m);
            messages.Clear();
            messages.AddRange(buffer);
        }
    }
}
