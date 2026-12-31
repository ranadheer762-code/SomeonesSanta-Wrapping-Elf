using System;
using UnityEngine;
using SomeoneSanta.WrappingLine;

namespace SomeoneSanta.Gameplay
{
    /// <summary>One difficulty step, applied when its start time is reached.</summary>
    [Serializable]
    public class DifficultyLevel
    {
        public string name = "Level";
        public float startTime;
        public float conveyorSpeed = 1.5f;
        public float spawnInterval = 5f;
        public int maxGifts = 3;
        [Range(0f, 1f)] public float specialChance = 0.15f;
        [Range(0f, 1f)] public float catShare = 0.2f;
        [Range(0f, 1f)] public float cactusShare = 0.4f;
        [Range(0f, 1f)] public float trumpetShare = 0.4f;
    }

    /// <summary>
    /// Applies progressive difficulty to the conveyor and gift spawner
    /// based on elapsed round time. Fully configurable from the Inspector.
    /// </summary>
    public class DifficultyManager : MonoBehaviour
    {
        public ConveyorSystem conveyor;
        public WrappingLineManager line;

        [SerializeField] private DifficultyLevel[] levels = DefaultLevels();

        public int CurrentLevel { get; private set; } = -1;
        public DifficultyLevel Current => (levels != null && CurrentLevel >= 0 && CurrentLevel < levels.Length) ? levels[CurrentLevel] : null;
        public DifficultyLevel[] Levels => levels;

        public event Action<int, DifficultyLevel> LevelChanged;

        public static DifficultyLevel[] DefaultLevels()
        {
            return new[]
            {
                new DifficultyLevel { name = "Level 1 - Warm-up", startTime = 0f, conveyorSpeed = 1.2f, spawnInterval = 6f, maxGifts = 2, specialChance = 0.10f, catShare = 0f, cactusShare = 0.5f, trumpetShare = 0.5f },
                new DifficultyLevel { name = "Level 2 - Busy", startTime = 45f, conveyorSpeed = 1.5f, spawnInterval = 4.5f, maxGifts = 3, specialChance = 0.25f, catShare = 0f, cactusShare = 0.5f, trumpetShare = 0.5f },
                new DifficultyLevel { name = "Level 3 - Rush", startTime = 100f, conveyorSpeed = 1.8f, spawnInterval = 3.5f, maxGifts = 4, specialChance = 0.35f, catShare = 0.3f, cactusShare = 0.35f, trumpetShare = 0.35f },
                new DifficultyLevel { name = "Level 4 - Chaos", startTime = 150f, conveyorSpeed = 2.0f, spawnInterval = 3f, maxGifts = 4, specialChance = 0.45f, catShare = 0.35f, cactusShare = 0.35f, trumpetShare = 0.3f },
            };
        }

        public void Configure(DifficultyLevel[] newLevels) => levels = newLevels;

        /// <summary>Call every frame while playing with the elapsed round time.</summary>
        public void Evaluate(float elapsedSeconds)
        {
            if (levels == null || levels.Length == 0) return;

            int index = 0;
            for (int i = 0; i < levels.Length; i++)
                if (elapsedSeconds >= levels[i].startTime) index = i;

            if (index != CurrentLevel) Apply(index);
        }

        public void Apply(int index)
        {
            if (levels == null || index < 0 || index >= levels.Length) return;
            CurrentLevel = index;
            DifficultyLevel level = levels[index];

            if (conveyor != null) conveyor.Speed = level.conveyorSpeed;
            if (line != null)
            {
                line.SpawnInterval = level.spawnInterval;
                line.MaxGifts = level.maxGifts;
            }

            LevelChanged?.Invoke(index, level);
        }

        public void ResetDifficulty()
        {
            CurrentLevel = -1;
            if (conveyor != null) conveyor.Speed = 1.2f;
        }
    }
}
