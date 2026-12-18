using System;
using System.Collections.Generic;
using System.Linq;
using KeeperOfMemories.Audio;
using KeeperOfMemories.Core;
using KeeperOfMemories.Gameplay;
using KeeperOfMemories.Player;
using UnityEngine;

namespace KeeperOfMemories.Equipment
{
    /// <summary>Sección de armas en la partida guardada.</summary>
    [Serializable]
    public class WeaponSaveData
    {
        public List<string> owned = new List<string>();
        public List<SaveIdValue> upgradeLevels = new List<SaveIdValue>();
        public string equipped;
    }

    /// <summary>
    /// Armas cuerpo a cuerpo intercambiables. Guarda (estático, entre escenas) qué armas tiene el Guardián, cuál
    /// lleva y el nivel de forja de cada una; el componente se añade solo al jugador cuando aparece y le pasa a
    /// PlayerCombat el <see cref="Combat.WeaponProfile"/> del arma equipada. Con C (clic del stick derecho en el
    /// mando) cambia a la siguiente arma en tiempo real; también se elige desde el inventario (Tab › Equipo).
    /// Empieza con la Espada del Juramento; la Guadaña de Ceniza y las Dagas de Plata están en cofres.
    /// </summary>
    [DisallowMultipleComponent]
    public class WeaponSystem : MonoBehaviour
    {
        /// <summary>Carpeta de Resources con los WeaponSO (la rellena Build Expanded World).</summary>
        public const string ResourcesFolder = "Equipment/Weapons";
        public const string DefaultWeaponId = "oath_sword";

        private static readonly List<string> OwnedIds = new List<string>();
        private static readonly Dictionary<string, int> UpgradeLevels = new Dictionary<string, int>();
        private static readonly Dictionary<string, WeaponSO> Known = new Dictionary<string, WeaponSO>();
        private static WeaponSO[] _catalog;
        private static WeaponSO _fallback;
        private static string _equippedId;
        private static bool _subscribed;

        private PlayerController _player;

        public static event Action Changed;

        #region Arranque

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            OwnedIds.Clear();
            UpgradeLevels.Clear();
            Known.Clear();
            _catalog = null;
            _fallback = null;
            _equippedId = null;
            _subscribed = false;
            Changed = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Subscribe()
        {
            if (_subscribed) return;
            _subscribed = true;
            PlayerEvents.Spawned += OnPlayerSpawned;
            PlayerProgress.GameReset += ResetForNewGame;
        }

        private static void OnPlayerSpawned(IProgressionReceiver receiver)
        {
            if (!(receiver is Component component) || component == null) return;
            if (!component.TryGetComponent(out WeaponSystem system)) system = component.gameObject.AddComponent<WeaponSystem>();
            system.Apply();
        }

        private static void ResetForNewGame()
        {
            OwnedIds.Clear();
            UpgradeLevels.Clear();
            _equippedId = null;
            EnsureDefault();
            ApplyToCurrentPlayer();
            Changed?.Invoke();
        }

        private static void EnsureDefault()
        {
            if (OwnedIds.Count > 0 && !string.IsNullOrEmpty(_equippedId)) return;
            WeaponSO sword = Find(DefaultWeaponId) ?? Catalog.FirstOrDefault() ?? Fallback;
            Known[sword.Id] = sword;
            if (!OwnedIds.Contains(sword.Id)) OwnedIds.Insert(0, sword.Id);
            if (string.IsNullOrEmpty(_equippedId)) _equippedId = sword.Id;
        }

        private static WeaponSO Fallback => _fallback != null ? _fallback : (_fallback = WeaponSO.CreateFallbackSword());

        #endregion

        #region Consulta

        /// <summary>Todas las armas del juego (Resources/Equipment/Weapons) en orden de rapidez: lentas primero.</summary>
        public static IReadOnlyList<WeaponSO> Catalog
        {
            get
            {
                if (_catalog == null)
                    _catalog = Resources.LoadAll<WeaponSO>(ResourcesFolder).OrderBy(w => w.ComboSpeedMultiplier).ToArray();
                return _catalog;
            }
        }

        public static WeaponSO Find(string id) => Catalog.FirstOrDefault(w => w != null && w.Id == id);

        private static WeaponSO Resolve(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (Known.TryGetValue(id, out WeaponSO known) && known != null) return known;
            WeaponSO found = Find(id);
            if (found != null) Known[id] = found;
            else if (id == Fallback.Id) found = Fallback;
            return found;
        }

        public static WeaponSO Equipped
        {
            get
            {
                EnsureDefault();
                return Resolve(_equippedId) ?? Fallback;
            }
        }

        /// <summary>Armas que tiene, en el orden del catálogo (el mismo orden que recorre C).</summary>
        public static IReadOnlyList<WeaponSO> Owned
        {
            get
            {
                EnsureDefault();
                return OwnedIds.Select(Resolve).Where(w => w != null)
                    .OrderBy(w => w.ComboSpeedMultiplier).ToList();
            }
        }

        public static bool IsOwned(WeaponSO weapon) => weapon != null && OwnedIds.Contains(weapon.Id);
        public static bool IsEquipped(WeaponSO weapon) => weapon != null && Equipped.Id == weapon.Id;

        public static int GetUpgradeLevel(WeaponSO weapon) =>
            weapon != null && UpgradeLevels.TryGetValue(weapon.Id, out int level) ? level : 0;

        public static bool CanUpgrade(WeaponSO weapon) => weapon != null && GetUpgradeLevel(weapon) < weapon.MaxUpgradeLevel;

        #endregion

        #region Acciones

        /// <summary>Recoge un arma (cofres, misiones). <paramref name="equip"/> la empuña al momento.</summary>
        public static bool Acquire(WeaponSO weapon, bool notify = true, bool equip = true)
        {
            if (weapon == null) return false;
            EnsureDefault();
            if (IsOwned(weapon)) return false;
            Known[weapon.Id] = weapon;
            OwnedIds.Add(weapon.Id);
            if (equip) _equippedId = weapon.Id;
            ApplyToCurrentPlayer();
            Changed?.Invoke();
            if (notify)
            {
                AudioManager.PlaySfx(Sfx.SwordClang2, 1f, 0.9f);
                GameNotifications.Post($"Arma: {weapon.DisplayName}", "C (stick derecho) para cambiar · " + weapon.StatSummary(0));
            }
            return true;
        }

        public static bool Equip(WeaponSO weapon)
        {
            if (weapon == null || !IsOwned(weapon)) return false;
            if (IsEquipped(weapon)) return true;
            _equippedId = weapon.Id;
            ApplyToCurrentPlayer();
            Changed?.Invoke();
            return true;
        }

        /// <summary>Siguiente (o anterior) arma de las que tiene.</summary>
        public static WeaponSO Cycle(int direction = 1)
        {
            IReadOnlyList<WeaponSO> owned = Owned;
            if (owned.Count <= 1) return Equipped;
            int index = 0;
            for (int i = 0; i < owned.Count; i++)
                if (owned[i].Id == Equipped.Id) index = i;
            WeaponSO next = owned[(index + (direction >= 0 ? 1 : -1) + owned.Count) % owned.Count];
            Equip(next);
            return next;
        }

        /// <summary>Herrero: sube un nivel de forja (el pago lo cobra el NPC antes). False si ya está al máximo.</summary>
        public static bool Upgrade(WeaponSO weapon)
        {
            if (!CanUpgrade(weapon)) return false;
            UpgradeLevels[weapon.Id] = GetUpgradeLevel(weapon) + 1;
            ApplyToCurrentPlayer();
            Changed?.Invoke();
            return true;
        }

        public static WeaponSaveData CaptureState()
        {
            EnsureDefault();
            var data = new WeaponSaveData { owned = new List<string>(OwnedIds), equipped = _equippedId };
            foreach (KeyValuePair<string, int> pair in UpgradeLevels) data.upgradeLevels.Add(new SaveIdValue(pair.Key, pair.Value));
            return data;
        }

        public static void RestoreState(WeaponSaveData data)
        {
            OwnedIds.Clear();
            UpgradeLevels.Clear();
            _equippedId = null;
            if (data != null)
            {
                foreach (string id in data.owned ?? new List<string>())
                    if (Resolve(id) != null && !OwnedIds.Contains(id)) OwnedIds.Add(id);
                foreach (SaveIdValue level in data.upgradeLevels ?? new List<SaveIdValue>())
                {
                    WeaponSO weapon = Resolve(level.id);
                    if (weapon != null) UpgradeLevels[level.id] = Mathf.Clamp(level.value, 0, weapon.MaxUpgradeLevel);
                }
                if (!string.IsNullOrEmpty(data.equipped) && OwnedIds.Contains(data.equipped)) _equippedId = data.equipped;
            }
            EnsureDefault();
            ApplyToCurrentPlayer();
            Changed?.Invoke();
        }

        private static void ApplyToCurrentPlayer()
        {
            Transform player = PlayerEvents.PlayerTransform;
            if (player != null && player.TryGetComponent(out WeaponSystem system)) system.Apply();
        }

        #endregion

        #region Componente del jugador

        private void Awake() => _player = GetComponent<PlayerController>();

        /// <summary>Pasa el perfil del arma equipada (con su forja) a PlayerCombat.</summary>
        public void Apply()
        {
            if (!TryGetComponent(out PlayerCombat combat)) return;
            WeaponSO weapon = Equipped;
            combat.SetWeaponProfile(weapon.ToProfile(GetUpgradeLevel(weapon)));
        }

        private void Update()
        {
            if (_player == null || _player.InputReader == null) return;
            if (!_player.InputReader.ConsumeSwitchWeaponPressed()) return;
            if (TimeScaleController.IsPaused || !_player.Health.IsAlive) return;
            // No a mitad de un golpe: el arma cambia entre ataques, como en SotN.
            if (_player.CurrentStateId == PlayerStateId.Attack) return; // también el combo aéreo


            WeaponSO before = Equipped;
            WeaponSO now = Cycle(1);
            if (now == before)
            {
                GameNotifications.Post(before.DisplayName, "Aún no tienes otra arma: búscalas en los cofres");
                return;
            }
            AudioManager.PlaySfx(Sfx.SwordClang1, 0.8f, 1.05f);
            SpriteFx.Burst((Vector2)transform.position + new Vector2(_player.Facing * 0.8f, 1.2f), now.Tint, 14, 3f, 0.4f, 0f);
            int level = GetUpgradeLevel(now);
            GameNotifications.Post(level > 0 ? $"{now.DisplayName} +{level}" : now.DisplayName, now.StatSummary(level));
        }

        #endregion
    }
}
