using KeeperOfMemories.Combat;
using KeeperOfMemories.Core;
using KeeperOfMemories.Enemies;
using UnityEngine;

namespace KeeperOfMemories.Gameplay
{
    /// <summary>
    /// Reparte el botín al morir un enemigo (escucha CombatEvents.EnemyKilled, sin tocar a los enemigos):
    /// monedas en abanico y, a veces, una Poción de Éter. Cuanto más duro el enemigo, más monedas; si el
    /// jugador va sin pociones y con poca vida, la poción es más probable (ayuda sin regalarla).
    /// </summary>
    public static class LootDropper
    {
        private static bool _subscribed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _subscribed = false;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Subscribe()
        {
            if (_subscribed) return;
            _subscribed = true;
            CombatEvents.EnemyKilled += OnEnemyKilled;
        }

        private static void OnEnemyKilled(GameObject enemy, Vector2 position)
        {
            if (enemy == null) return;
            int coins;
            float potionChance;
            int potions = 0;
            if (enemy.GetComponent<MemoryDevourer>() != null)
            {
                coins = 60;
                potionChance = 0f;
                potions = 2;
            }
            else if (enemy.GetComponent<GargoyleKnight>() != null)
            {
                coins = Random.Range(8, 13);
                potionChance = 0.35f;
            }
            else if (enemy.GetComponent<SpecterLibrarian>() != null)
            {
                coins = Random.Range(5, 8);
                potionChance = 0.22f;
            }
            else
            {
                coins = Random.Range(3, 6);
                potionChance = 0.15f;
            }

            if (Difficulty.Current == DifficultyLevel.Easy) potionChance += 0.1f;
            bool desperate = PlayerProgress.Potions == 0 && PlayerEvents.LastMaxHealth > 0 &&
                             PlayerEvents.LastHealth < PlayerEvents.LastMaxHealth * 0.4f;
            if (desperate) potionChance += 0.25f;
            if (potions == 0 && Random.value < potionChance) potions = 1;

            Vector2 origin = position + Vector2.up * 0.8f;
            SpawnCoins(origin, coins);
            for (int i = 0; i < potions; i++)
                LootPickup.Spawn(LootKind.Potion, origin, new Vector2(Random.Range(-2.5f, 2.5f), Random.Range(7f, 9f)));
        }

        /// <summary>Monedas en abanico; los montones grandes se juntan en monedas de 5.</summary>
        private static void SpawnCoins(Vector2 origin, int total)
        {
            int big = total >= 15 ? total / 5 - 1 : 0;
            int small = total - big * 5;
            int count = big + small;
            for (int i = 0; i < count; i++)
            {
                float t = count > 1 ? i / (count - 1f) : 0.5f;
                var velocity = new Vector2(Mathf.Lerp(-3.5f, 3.5f, t) + Random.Range(-0.6f, 0.6f), Random.Range(6.5f, 10f));
                LootPickup.Spawn(LootKind.Coin, origin, velocity, i < big ? 5 : 1);
            }
        }
    }
}
