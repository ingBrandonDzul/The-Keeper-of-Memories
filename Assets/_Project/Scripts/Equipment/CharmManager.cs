using System;
using System.Collections.Generic;
using System.Linq;
using KeeperOfMemories.Audio;
using KeeperOfMemories.Combat;
using KeeperOfMemories.Core;
using KeeperOfMemories.Gameplay;
using KeeperOfMemories.Player;
using UnityEngine;

namespace KeeperOfMemories.Equipment
{
    /// <summary>Sección de amuletos en la partida guardada.</summary>
    [Serializable]
    public class CharmSaveData
    {
        public List<string> owned = new List<string>();
        public List<string> equipped = new List<string>();
        public int slots = CharmManager.StartingSlots;
    }

    /// <summary>
    /// Amuletos del Guardián: cuáles tiene, cuáles lleva equipados y cuántas ranuras le quedan (empieza con 3 y
    /// llega a 8 con misiones y cofres). Suma los modificadores de los equipados y los aplica directamente a
    /// PlayerController (alcance del dash), PlayerCombat (daño y velocidad), Health (armadura), PlayerAbilities
    /// (PV máximos) y PlayerProgress (ganancia de monedas). También ejecuta los efectos con tiempo:
    /// regeneración y reacciones al recibir daño (espinas, invulnerabilidad extra, robo de vida).
    ///
    /// Como PlayerProgress, el estado es estático (sobrevive a los cambios de escena) y se reinicia en una
    /// partida nueva. El componente se crea solo y persiste; nadie lo cablea en el Inspector (D-005).
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public class CharmManager : MonoBehaviour
    {
        public const int StartingSlots = 3;
        public const int MaxSlots = 8;
        /// <summary>Carpeta de Resources con los CharmSO (la rellena Tools › Keeper of Memories › Build Expanded World).</summary>
        public const string ResourcesFolder = "Equipment/Charms";
        /// <summary>Segundos sin recibir daño antes de que empiece la regeneración.</summary>
        public const float RegenDelay = 3f;

        private static readonly List<string> OwnedIds = new List<string>();
        private static readonly List<string> EquippedIds = new List<string>();
        private static CharmSO[] _catalog;
        private static CharmManager _instance;
        private static bool _subscribed;

        private Health _playerHealth;
        private PlayerController _playerController;
        private float _regenBuffer;
        private float _lastHurtTime = -999f;

        /// <summary>Ranuras de amuleto disponibles (3–8).</summary>
        public static int Slots { get; private set; } = StartingSlots;
        public static event Action Changed;

        #region Arranque

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            OwnedIds.Clear();
            EquippedIds.Clear();
            Known.Clear();
            Slots = StartingSlots;
            _catalog = null;
            _instance = null;
            _subscribed = false;
            Changed = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            if (!_subscribed)
            {
                _subscribed = true;
                PlayerEvents.Spawned += OnPlayerSpawned;
                PlayerEvents.Despawned += OnPlayerDespawned;
                PlayerProgress.GameReset += ResetForNewGame;
            }
            EnsureInstance();
        }

        private static void EnsureInstance()
        {
            if (_instance != null) return;
            var go = new GameObject("[CharmManager]");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<CharmManager>();
        }

        private static void ResetForNewGame()
        {
            OwnedIds.Clear();
            EquippedIds.Clear();
            Slots = StartingSlots;
            ApplyToPlayer();
            Changed?.Invoke();
        }

        #endregion

        #region Catálogo y consulta

        /// <summary>Todos los amuletos del juego (Resources/Equipment/Charms), ordenados por costo y nombre.</summary>
        public static IReadOnlyList<CharmSO> Catalog
        {
            get
            {
                if (_catalog == null)
                    _catalog = Resources.LoadAll<CharmSO>(ResourcesFolder)
                        .OrderBy(c => c.SlotCost).ThenBy(c => c.DisplayName).ToArray();
                return _catalog;
            }
        }

        public static CharmSO Find(string id) => Catalog.FirstOrDefault(c => c != null && c.Id == id);

        public static bool IsOwned(CharmSO charm) => charm != null && OwnedIds.Contains(charm.Id);
        public static bool IsEquipped(CharmSO charm) => charm != null && EquippedIds.Contains(charm.Id);

        public static IEnumerable<CharmSO> Owned => OwnedIds.Select(Resolve).Where(c => c != null);
        public static IEnumerable<CharmSO> Equipped => EquippedIds.Select(Resolve).Where(c => c != null);
        public static int OwnedCount => OwnedIds.Count;

        public static int UsedSlots => Equipped.Sum(c => c.SlotCost);
        public static int FreeSlots => Slots - UsedSlots;

        // Los amuletos recibidos por referencia (cofres de una escena) se recuerdan aunque no estén en Resources.
        private static readonly Dictionary<string, CharmSO> Known = new Dictionary<string, CharmSO>();

        private static CharmSO Resolve(string id)
        {
            if (Known.TryGetValue(id, out CharmSO known) && known != null) return known;
            CharmSO found = Find(id);
            if (found != null) Known[id] = found;
            return found;
        }

        #endregion

        #region Acciones

        /// <summary>
        /// Añade el amuleto a la colección (cofres, misiones). Si hay ranuras libres se equipa solo.
        /// Devuelve false si ya lo tenía.
        /// </summary>
        public static bool Acquire(CharmSO charm, bool notify = true)
        {
            if (charm == null || IsOwned(charm)) return false;
            Known[charm.Id] = charm;
            OwnedIds.Add(charm.Id);
            bool equipped = charm.SlotCost <= FreeSlots;
            if (equipped) EquippedIds.Add(charm.Id);
            ApplyToPlayer();
            Changed?.Invoke();
            if (notify)
            {
                AudioManager.PlaySfx(Sfx.ItemPickup, 1f, 0.9f);
                GameNotifications.Post($"Amuleto: {charm.DisplayName}",
                    equipped ? $"Equipado · {charm.EffectSummary}" : $"Sin ranuras libres ({UsedSlots}/{Slots}) · equípalo desde el inventario");
            }
            return true;
        }

        /// <summary>Equipa si lo tiene y caben sus ranuras. <paramref name="reason"/> explica el rechazo.</summary>
        public static bool TryEquip(CharmSO charm, out string reason)
        {
            reason = string.Empty;
            if (charm == null) { reason = "Amuleto desconocido."; return false; }
            if (!IsOwned(charm)) { reason = "Aún no lo has encontrado."; return false; }
            if (IsEquipped(charm)) return true;
            if (charm.SlotCost > FreeSlots)
            {
                reason = $"Necesita {charm.SlotCost} ranuras y quedan {FreeSlots}.";
                return false;
            }
            EquippedIds.Add(charm.Id);
            ApplyToPlayer();
            Changed?.Invoke();
            return true;
        }

        public static void Unequip(CharmSO charm)
        {
            if (charm == null || !EquippedIds.Remove(charm.Id)) return;
            ApplyToPlayer();
            Changed?.Invoke();
        }

        /// <summary>Equipa o quita (lo usa el menú de equipo).</summary>
        public static bool ToggleEquip(CharmSO charm, out string reason)
        {
            reason = string.Empty;
            if (IsEquipped(charm))
            {
                Unequip(charm);
                return true;
            }
            return TryEquip(charm, out reason);
        }

        /// <summary>Más ranuras (misiones, cofres). Devuelve cuántas se añadieron de verdad (tope 8).</summary>
        public static int AddSlots(int amount, bool notify = true)
        {
            int before = Slots;
            Slots = Mathf.Clamp(Slots + Mathf.Max(0, amount), StartingSlots, MaxSlots);
            int added = Slots - before;
            if (added <= 0) return 0;
            Changed?.Invoke();
            if (notify) GameNotifications.Post("Ranura de amuleto", $"Ahora tienes {Slots} de {MaxSlots}");
            return added;
        }

        public static CharmSaveData CaptureState() => new CharmSaveData
        {
            owned = new List<string>(OwnedIds),
            equipped = new List<string>(EquippedIds),
            slots = Slots,
        };

        /// <summary>Restaura la colección y lo equipado (sin avisos). Ignora ids que ya no existan.</summary>
        public static void RestoreState(CharmSaveData data)
        {
            OwnedIds.Clear();
            EquippedIds.Clear();
            Slots = StartingSlots;
            if (data != null)
            {
                Slots = Mathf.Clamp(data.slots, StartingSlots, MaxSlots);
                foreach (string id in data.owned ?? new List<string>())
                    if (Resolve(id) != null && !OwnedIds.Contains(id)) OwnedIds.Add(id);
                int used = 0;
                foreach (string id in data.equipped ?? new List<string>())
                {
                    CharmSO charm = Resolve(id);
                    if (charm == null || !OwnedIds.Contains(id) || EquippedIds.Contains(id) || used + charm.SlotCost > Slots) continue;
                    EquippedIds.Add(id);
                    used += charm.SlotCost;
                }
            }
            ApplyToPlayer();
            Changed?.Invoke();
        }

        #endregion

        #region Totales

        public static float TotalAttackSpeedBonus => Equipped.Sum(c => c.AttackSpeedBonus);
        public static float TotalDamageBonus => Equipped.Sum(c => c.DamageBonus);
        public static float TotalDashRangeBonus => Equipped.Sum(c => c.DashRangeBonus);
        public static float TotalCoinGainBonus => Equipped.Sum(c => c.CoinGainBonus);
        public static float TotalRegenPerSecond => Equipped.Sum(c => c.RegenPerSecond);
        public static int TotalMaxHealthBonus => Equipped.Sum(c => c.MaxHealthBonus);
        /// <summary>La armadura de amuletos nunca baja el daño recibido más de un 60 %.</summary>
        public static float TotalDamageReduction => Mathf.Min(0.6f, Equipped.Sum(c => c.DamageReduction));

        #endregion

        #region Aplicación al jugador

        private static void OnPlayerSpawned(IProgressionReceiver receiver)
        {
            EnsureInstance();
            if (receiver is Component component && component != null) _instance.Bind(component.gameObject);
            ApplyToPlayer();
        }

        private static void OnPlayerDespawned(IProgressionReceiver receiver)
        {
            if (_instance != null) _instance.Unbind();
        }

        /// <summary>Escribe los bonos actuales en los componentes del jugador presente.</summary>
        public static void ApplyToPlayer()
        {
            PlayerProgress.CoinGainMultiplier = 1f + TotalCoinGainBonus;
            Transform player = PlayerEvents.PlayerTransform;
            if (player == null) return;

            if (player.TryGetComponent(out PlayerCombat combat))
            {
                combat.CharmDamageMultiplier = 1f + TotalDamageBonus;
                combat.CharmSpeedMultiplier = 1f + TotalAttackSpeedBonus;
            }
            if (player.TryGetComponent(out PlayerController controller))
                controller.DashDistanceMultiplier = 1f + TotalDashRangeBonus;
            if (player.TryGetComponent(out Health health))
                health.EquipmentDamageTakenMultiplier = 1f - TotalDamageReduction;
            if (player.TryGetComponent(out PlayerAbilities abilities))
                abilities.SetCharmBonusMaxHealth(TotalMaxHealthBonus);
        }

        private void Bind(GameObject player)
        {
            Unbind();
            _playerController = player.GetComponent<PlayerController>();
            _playerHealth = player.GetComponent<Health>();
            if (_playerHealth != null) _playerHealth.Damaged += OnPlayerDamaged;
            _regenBuffer = 0f;
        }

        private void Unbind()
        {
            if (_playerHealth != null) _playerHealth.Damaged -= OnPlayerDamaged;
            _playerHealth = null;
            _playerController = null;
        }

        private void OnDestroy()
        {
            Unbind();
            if (_instance == this) _instance = null;
        }

        private void Update()
        {
            if (_playerHealth == null || !_playerHealth.IsAlive || TimeScaleController.IsPaused) return;
            float regen = TotalRegenPerSecond;
            if (regen <= 0f || _playerHealth.Current >= _playerHealth.Max || Time.time - _lastHurtTime < RegenDelay)
            {
                _regenBuffer = 0f;
                return;
            }
            _regenBuffer += regen * Time.deltaTime;
            if (_regenBuffer < 1f) return;
            int amount = Mathf.FloorToInt(_regenBuffer);
            _regenBuffer -= amount;
            _playerHealth.Heal(amount);
        }

        private void OnPlayerDamaged(DamageInfo info)
        {
            _lastHurtTime = Time.time;
            if (_playerHealth == null) return;
            foreach (CharmSO charm in Equipped)
            {
                switch (charm.HurtEffect)
                {
                    case CharmHurtEffect.ThornBurst:
                        ThornBurst(charm);
                        break;
                    case CharmHurtEffect.LongerInvulnerability:
                        float baseInvulnerability = _playerController != null ? _playerController.Hurt.invulnerability : 1f;
                        _playerHealth.GrantInvulnerability(baseInvulnerability + charm.HurtEffectPower);
                        break;
                    case CharmHurtEffect.Lifesteal:
                        if (_playerHealth.IsAlive)
                            _playerHealth.Heal(Mathf.Max(1, Mathf.RoundToInt(info.Amount * charm.HurtEffectPower)));
                        break;
                }
            }
        }

        private readonly Collider2D[] _thornHits = new Collider2D[24];

        /// <summary>Eco de Espinas: una corona de espinas daña y aparta a los enemigos alrededor del Guardián.</summary>
        private void ThornBurst(CharmSO charm)
        {
            Transform player = _playerHealth.transform;
            Vector2 center = (Vector2)player.position + Vector2.up * 1.2f;
            ContactFilter2D filter = ContactFilter2D.noFilter; // incluye triggers: los espectros solo tienen colisionador trigger
            int count = Physics2D.OverlapCircle(center, charm.HurtEffectRadius, filter, _thornHits);
            var damaged = new HashSet<IDamageable>();
            int damage = Mathf.Max(1, Mathf.RoundToInt(charm.HurtEffectPower));
            for (int i = 0; i < count; i++)
            {
                Collider2D col = _thornHits[i];
                if (col == null || col.transform.IsChildOf(player)) continue;
                IDamageable target = col.GetComponentInParent<IDamageable>();
                if (DamageableUtility.IsMissing(target) || !target.IsAlive || target.Team != Team.Enemy || !damaged.Add(target)) continue;
                Vector2 point = col.ClosestPoint(center);
                float side = point.x >= center.x ? 1f : -1f;
                target.TryTakeDamage(new DamageInfo(damage, new Vector2(5f * side, 4f), point, Team.Player, player.gameObject, 0.03f));
            }
            SpriteFx.Burst(center, charm.Tint, 22, 4.5f, 0.45f, 0f);
            CameraShake.AddTrauma(0.15f);
        }

        #endregion
    }
}
