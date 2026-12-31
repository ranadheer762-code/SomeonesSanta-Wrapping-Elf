using System;
using UnityEngine;

namespace SomeoneSanta.Gameplay
{
    /// <summary>Configurable countdown round timer.</summary>
    public class GameTimer : MonoBehaviour
    {
        [SerializeField] private float duration = 180f;

        public float Duration => duration;
        public float Remaining { get; private set; }
        public bool Running { get; private set; }

        public event Action Expired;
        public event Action<float> Ticked;

        private void Awake()
        {
            Remaining = duration;
        }

        public void Configure(float seconds)
        {
            duration = Mathf.Max(1f, seconds);
            Remaining = duration;
        }

        public void StartTimer()
        {
            Remaining = duration;
            Running = true;
        }

        public void Resume()
        {
            if (Remaining > 0f) Running = true;
        }

        public void Stop()
        {
            Running = false;
        }

        public void ResetTimer()
        {
            Running = false;
            Remaining = duration;
        }

        private void Update()
        {
            if (!Running) return;

            Remaining -= Time.deltaTime;
            Ticked?.Invoke(Remaining);

            if (Remaining <= 0f)
            {
                Remaining = 0f;
                Running = false;
                Expired?.Invoke();
            }
        }
    }
}
