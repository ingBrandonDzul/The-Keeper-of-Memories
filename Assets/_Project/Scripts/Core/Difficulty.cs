using System;
using UnityEngine;

namespace KeeperOfMemories.Core
{
    public enum DifficultyLevel
    {
        Easy = 0,
        Normal = 1,
        Hard = 2,
    }

    /// <summary>
    /// Dificultad elegida en el Menú Principal. Se guarda en PlayerPrefs (es una preferencia del jugador)
    /// y la leen Health (vida de los enemigos y daño que recibe el jugador) y el jefe (ritmo de ataques).
    /// Normal = los valores originales del juego.
    /// </summary>
    public static class Difficulty
    {
        private const string PrefKey = "kom_difficulty";

        private static bool _loaded;
        private static DifficultyLevel _current = DifficultyLevel.Normal;

        public static event Action Changed;

        public static DifficultyLevel Current
        {
            get
            {
                if (!_loaded) Load();
                return _current;
            }
            set
            {
                _loaded = true;
                if (_current == value) return;
                _current = value;
                try
                {
                    PlayerPrefs.SetInt(PrefKey, (int)value);
                    PlayerPrefs.Save();
                }
                catch (Exception) { /* sin PlayerPrefs la partida sigue con la dificultad en memoria */ }
                Changed?.Invoke();
            }
        }

        /// <summary>Multiplica el daño que recibe el jugador de los enemigos.</summary>
        public static float EnemyDamageMultiplier => Current switch
        {
            DifficultyLevel.Easy => 0.7f,
            DifficultyLevel.Hard => 1.5f,
            _ => 1f,
        };

        /// <summary>Multiplica la vida máxima de los enemigos y del jefe.</summary>
        public static float EnemyHealthMultiplier => Current switch
        {
            DifficultyLevel.Easy => 0.8f,
            DifficultyLevel.Hard => 1.4f,
            _ => 1f,
        };

        /// <summary>Divide la pausa del jefe entre ataques: más alto = ataca más seguido.</summary>
        public static float BossAggression => Current switch
        {
            DifficultyLevel.Easy => 0.85f,
            DifficultyLevel.Hard => 1.35f,
            _ => 1f,
        };

        public static string DisplayName(DifficultyLevel level) => level switch
        {
            DifficultyLevel.Easy => "FÁCIL",
            DifficultyLevel.Hard => "DIFÍCIL",
            _ => "NORMAL",
        };

        public static DifficultyLevel Next(DifficultyLevel level) => (DifficultyLevel)(((int)level + 1) % 3);

        public static int ScaleDamage(int amount) =>
            amount <= 0 ? amount : Mathf.Max(1, Mathf.RoundToInt(amount * EnemyDamageMultiplier));

        public static int ScaleEnemyHealth(int maxHealth) =>
            Mathf.Max(1, Mathf.RoundToInt(maxHealth * EnemyHealthMultiplier));

        private static void Load()
        {
            _loaded = true;
            try
            {
                _current = (DifficultyLevel)Mathf.Clamp(PlayerPrefs.GetInt(PrefKey, (int)DifficultyLevel.Normal), 0, 2);
            }
            catch (Exception)
            {
                _current = DifficultyLevel.Normal;
            }
        }
    }
}
