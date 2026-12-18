using System;
using KeeperOfMemories.Combat;
using KeeperOfMemories.Core;
using KeeperOfMemories.Enemies;
using KeeperOfMemories.Memories;
using UnityEngine;

namespace KeeperOfMemories.Gameplay
{
    /// <summary>
    /// Puntaje de la partida. Estático (sobrevive a los cambios de escena, como PlayerProgress) y escucha
    /// los eventos del juego: enemigos derrotados, libros purificados, objetos y velas. Morir resta puntos.
    /// Las ganancias se multiplican según la dificultad. El récord se guarda en PlayerPrefs.
    /// </summary>
    public static class ScoreManager
    {
        public const int EnemyPoints = 100;
        public const int SpecterPoints = 150;
        public const int GargoylePoints = 200;
        public const int BossPoints = 2500;
        public const int MemoryPoints = 500;
        public const int LostPagePoints = 150;
        public const int ClockShardPoints = 150;
        public const int InkAmuletPoints = 200;
        public const int EtherFlaskPoints = 25;
        public const int CheckpointPoints = 50;
        /// <summary>Puntos por cada Moneda de Memoria recogida.</summary>
        public const int CoinPoints = 5;
        public const int DeathPenalty = 200;

        private const string RecordKey = "kom_highscore";

        private static bool _subscribed;
        private static bool _recordLoaded;
        private static int _record;

        public static int Score { get; private set; }

        /// <summary>Puntos que restó la última muerte (para la pantalla de derrota).</summary>
        public static int LastDeathPenalty { get; private set; }

        /// <summary>Muertes de esta partida.</summary>
        public static int Deaths { get; private set; }

        /// <summary>Récord que había al empezar la partida (para saber si se batió).</summary>
        public static int RecordAtStart { get; private set; }

        /// <summary>True si el puntaje de esta partida superó el récord anterior.</summary>
        public static bool IsNewRecord => Score > 0 && Score > RecordAtStart;

        public static int Record
        {
            get
            {
                if (!_recordLoaded) LoadRecord();
                return _record;
            }
        }

        /// <summary>(puntaje actual, cambio). El cambio es negativo al morir.</summary>
        public static event Action<int, int> Changed;

        /// <summary>Multiplicador de las ganancias según la dificultad.</summary>
        public static float DifficultyMultiplier => Difficulty.Current switch
        {
            DifficultyLevel.Easy => 0.75f,
            DifficultyLevel.Hard => 1.5f,
            _ => 1f,
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Score = 0;
            LastDeathPenalty = 0;
            Deaths = 0;
            RecordAtStart = 0;
            Changed = null;
            _subscribed = false;
            _recordLoaded = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Subscribe()
        {
            if (_subscribed) return;
            _subscribed = true;
            CombatEvents.EnemyKilled += OnEnemyKilled;
            MemoryEvents.MemoryUnlocked += OnMemoryUnlocked;
            PlayerEvents.Died += OnPlayerDied;
        }

        /// <summary>Nueva partida: el puntaje vuelve a cero (el récord se queda).</summary>
        public static void NewGame()
        {
            Score = 0;
            Deaths = 0;
            LastDeathPenalty = 0;
            RecordAtStart = Record;
            Changed?.Invoke(Score, 0);
        }

        /// <summary>Partida cargada: puntaje y muertes de la partida guardada.</summary>
        public static void RestoreState(int score, int deaths)
        {
            Score = Mathf.Max(0, score);
            Deaths = Mathf.Max(0, deaths);
            LastDeathPenalty = 0;
            RecordAtStart = Record;
            Changed?.Invoke(Score, 0);
        }

        /// <summary>Suma puntos (ya multiplicados por la dificultad) y actualiza el récord.</summary>
        public static void Add(int basePoints)
        {
            if (basePoints <= 0) return;
            int gained = Mathf.Max(1, Mathf.RoundToInt(basePoints * DifficultyMultiplier));
            Score += gained;
            if (Score > Record) SaveRecord(Score);
            Changed?.Invoke(Score, gained);
        }

        public static void ItemCollected(ItemType type) => Add(type switch
        {
            ItemType.LostPage => LostPagePoints,
            ItemType.ClockShard => ClockShardPoints,
            ItemType.InkAmulet => InkAmuletPoints,
            _ => EtherFlaskPoints,
        });

        private static void OnEnemyKilled(GameObject enemy, Vector2 position)
        {
            if (enemy == null) return;
            if (enemy.GetComponent<MemoryDevourer>() != null) Add(BossPoints);
            else if (enemy.GetComponent<GargoyleKnight>() != null) Add(GargoylePoints);
            else if (enemy.GetComponent<SpecterLibrarian>() != null) Add(SpecterPoints);
            else Add(EnemyPoints);
        }

        private static void OnMemoryUnlocked(MemorySO memory) => Add(MemoryPoints);

        private static void OnPlayerDied()
        {
            Deaths++;
            int lost = Mathf.Min(Score, DeathPenalty);
            LastDeathPenalty = lost;
            if (lost <= 0) return;
            Score -= lost;
            Changed?.Invoke(Score, -lost);
        }

        private static void LoadRecord()
        {
            _recordLoaded = true;
            try { _record = Mathf.Max(0, PlayerPrefs.GetInt(RecordKey, 0)); }
            catch (Exception) { _record = 0; }
        }

        private static void SaveRecord(int value)
        {
            _record = value;
            _recordLoaded = true;
            try
            {
                PlayerPrefs.SetInt(RecordKey, value);
                PlayerPrefs.Save();
            }
            catch (Exception) { /* sin PlayerPrefs el récord vale solo esta sesión */ }
        }
    }
}
