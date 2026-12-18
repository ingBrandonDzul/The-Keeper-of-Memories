using System;
using System.Collections.Generic;
using KeeperOfMemories.Audio;
using KeeperOfMemories.Core;
using UnityEngine;

namespace KeeperOfMemories.Gameplay
{
    /// <summary>
    /// Materiales y objetos de misión (Hierro Estelar, Flores de Luna, el Relicario…), por id. Estático como
    /// PlayerProgress: sobrevive a los cambios de escena y se vacía en una partida nueva. Las misiones escuchan
    /// <see cref="ItemAdded"/> y el Herrero gasta Hierro Estelar con <see cref="TrySpend"/>: nadie se conoce.
    /// </summary>
    public static class MaterialBag
    {
        public const string StarIron = "star_iron";
        public const string MoonFlower = "moon_flower";
        public const string VillagerLocket = "villager_locket";

        private static readonly Dictionary<string, int> Counts = new Dictionary<string, int>();
        private static readonly Dictionary<string, string> Names = new Dictionary<string, string>
        {
            { StarIron, "Hierro Estelar" },
            { MoonFlower, "Flor de Luna" },
            { VillagerLocket, "Relicario de la Aldeana" },
        };
        private static bool _subscribed;

        /// <summary>(id, cantidad añadida, total).</summary>
        public static event Action<string, int, int> ItemAdded;
        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Counts.Clear();
            ItemAdded = null;
            Changed = null;
            _subscribed = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Subscribe()
        {
            if (_subscribed) return;
            _subscribed = true;
            PlayerProgress.GameReset += () =>
            {
                Counts.Clear();
                Changed?.Invoke();
            };
        }

        public static string DisplayName(string id) =>
            !string.IsNullOrEmpty(id) && Names.TryGetValue(id, out string name) ? name : id;

        /// <summary>Registra el nombre visible de un material nuevo (lo usa QuestItemPickup).</summary>
        public static void RegisterName(string id, string displayName)
        {
            if (!string.IsNullOrEmpty(id) && !string.IsNullOrEmpty(displayName)) Names[id] = displayName;
        }

        public static int Count(string id) => !string.IsNullOrEmpty(id) && Counts.TryGetValue(id, out int n) ? n : 0;

        public static IEnumerable<KeyValuePair<string, int>> All => Counts;

        public static void Add(string id, int amount = 1, bool notify = true)
        {
            if (string.IsNullOrEmpty(id) || amount <= 0) return;
            int total = Count(id) + amount;
            Counts[id] = total;
            if (notify)
            {
                AudioManager.PlaySfx(Sfx.ItemPickup, 1f, 1.2f);
                GameNotifications.Post(DisplayName(id), amount > 1 ? $"+{amount} · tienes {total}" : $"Tienes {total}");
            }
            ItemAdded?.Invoke(id, amount, total);
            Changed?.Invoke();
        }

        public static List<SaveIdValue> CaptureState()
        {
            var list = new List<SaveIdValue>();
            foreach (KeyValuePair<string, int> pair in Counts) list.Add(new SaveIdValue(pair.Key, pair.Value));
            return list;
        }

        public static void RestoreState(List<SaveIdValue> items)
        {
            Counts.Clear();
            if (items != null)
                foreach (SaveIdValue item in items)
                    if (!string.IsNullOrEmpty(item.id) && item.value > 0) Counts[item.id] = item.value;
            Changed?.Invoke();
        }

        /// <summary>Gasta si alcanza. False (sin gastar) si no hay suficientes.</summary>
        public static bool TrySpend(string id, int amount)
        {
            if (amount <= 0) return true;
            if (Count(id) < amount) return false;
            Counts[id] = Count(id) - amount;
            Changed?.Invoke();
            return true;
        }
    }
}
