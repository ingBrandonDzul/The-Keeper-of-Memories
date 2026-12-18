using UnityEngine;

namespace KeeperOfMemories.Equipment
{
    /// <summary>Reacción de un amuleto cuando el Guardián recibe daño.</summary>
    public enum CharmHurtEffect
    {
        None = 0,
        /// <summary>Estalla una corona de espinas que daña a los enemigos cercanos (<c>hurtEffectPower</c> de daño).</summary>
        ThornBurst = 1,
        /// <summary>Alarga la invulnerabilidad tras el golpe (<c>hurtEffectPower</c> segundos extra).</summary>
        LongerInvulnerability = 2,
        /// <summary>Cura una parte del golpe al instante (<c>hurtEffectPower</c> = fracción, 0,25 = 25 %).</summary>
        Lifesteal = 3,
    }

    /// <summary>
    /// Amuleto equipable. Cuesta ranuras (<see cref="slotCost"/>) y aplica modificadores de estadísticas mientras
    /// está equipado. Los porcentajes son bonos sumados (0,2 = +20 %); el CharmManager suma los de todos los
    /// amuletos equipados y los aplica a PlayerController, PlayerCombat, Health y PlayerProgress.
    /// Los assets viven en Resources/Equipment/Charms para que el inventario los liste en cualquier escena.
    /// </summary>
    [CreateAssetMenu(fileName = "CHARM_New", menuName = "Keeper of Memories/Equipo/Amuleto", order = 10)]
    public class CharmSO : ScriptableObject
    {
        [Tooltip("Id estable (para guardar la partida y las recompensas). Vacío = nombre del asset.")]
        [SerializeField] private string charmId;
        [SerializeField] private string displayName = "Amuleto";
        [SerializeField, TextArea(2, 4)] private string description;
        [Tooltip("Ranuras de amuleto que ocupa (el Guardián empieza con 3 y puede llegar a 8).")]
        [SerializeField, Range(1, 4)] private int slotCost = 1;
        [SerializeField] private Sprite icon;
        [Tooltip("Color del brillo del amuleto en el mundo y en los menús.")]
        [SerializeField] private Color tint = new Color(0.91f, 0.77f, 0.41f);

        [Header("Modificadores (bonos sumados: 0,2 = +20 %)")]
        [SerializeField, Range(0f, 1f)] private float attackSpeedBonus;
        [SerializeField, Range(0f, 1f)] private float damageBonus;
        [Tooltip("Alcance del backdash y del air dash.")]
        [SerializeField, Range(0f, 1f)] private float dashRangeBonus;
        [Tooltip("Monedas extra al recogerlas.")]
        [SerializeField, Range(0f, 2f)] private float coinGainBonus;
        [Tooltip("PV que se regeneran por segundo fuera de peligro.")]
        [SerializeField, Range(0f, 5f)] private float regenPerSecond;
        [Tooltip("PV máximos extra mientras está equipado.")]
        [SerializeField, Range(0, 100)] private int maxHealthBonus;
        [Tooltip("Reduce el daño recibido (0,15 = −15 %).")]
        [SerializeField, Range(0f, 0.6f)] private float damageReduction;

        [Header("Al recibir daño")]
        [SerializeField] private CharmHurtEffect hurtEffect = CharmHurtEffect.None;
        [Tooltip("ThornBurst: daño · LongerInvulnerability: segundos · Lifesteal: fracción del golpe.")]
        [SerializeField, Min(0f)] private float hurtEffectPower;
        [Tooltip("ThornBurst: radio de las espinas.")]
        [SerializeField, Min(0f)] private float hurtEffectRadius = 2.5f;

        public string Id => string.IsNullOrEmpty(charmId) ? name : charmId;
        public string DisplayName => displayName;
        public string Description => description;
        public int SlotCost => Mathf.Max(1, slotCost);
        public Sprite Icon => icon;
        public Color Tint => tint;
        public float AttackSpeedBonus => attackSpeedBonus;
        public float DamageBonus => damageBonus;
        public float DashRangeBonus => dashRangeBonus;
        public float CoinGainBonus => coinGainBonus;
        public float RegenPerSecond => regenPerSecond;
        public int MaxHealthBonus => maxHealthBonus;
        public float DamageReduction => damageReduction;
        public CharmHurtEffect HurtEffect => hurtEffect;
        public float HurtEffectPower => hurtEffectPower;
        public float HurtEffectRadius => hurtEffectRadius;

        /// <summary>Resumen de efectos para menús y avisos ("+20 % daño · −15 % daño recibido").</summary>
        public string EffectSummary
        {
            get
            {
                var parts = new System.Collections.Generic.List<string>();
                if (attackSpeedBonus > 0f) parts.Add($"+{attackSpeedBonus * 100f:0}% vel. de ataque");
                if (damageBonus > 0f) parts.Add($"+{damageBonus * 100f:0}% daño");
                if (dashRangeBonus > 0f) parts.Add($"+{dashRangeBonus * 100f:0}% alcance de dash");
                if (coinGainBonus > 0f) parts.Add($"+{coinGainBonus * 100f:0}% monedas");
                if (regenPerSecond > 0f) parts.Add($"regenera {regenPerSecond:0.#} PV/s");
                if (maxHealthBonus > 0) parts.Add($"+{maxHealthBonus} PV máx.");
                if (damageReduction > 0f) parts.Add($"-{damageReduction * 100f:0}% daño recibido");
                switch (hurtEffect)
                {
                    case CharmHurtEffect.ThornBurst: parts.Add($"espinas de {hurtEffectPower:0} al recibir daño"); break;
                    case CharmHurtEffect.LongerInvulnerability: parts.Add($"+{hurtEffectPower:0.##} s de invulnerabilidad"); break;
                    case CharmHurtEffect.Lifesteal: parts.Add($"recupera {hurtEffectPower * 100f:0}% del golpe"); break;
                }
                return parts.Count > 0 ? string.Join(" · ", parts) : "Sin efecto";
            }
        }

#if UNITY_EDITOR
        /// <summary>Solo para el generador de contenido del editor (KeeperGameBuilder.RpgData).</summary>
        public void EditorConfigure(string id, string title, string text, int cost, Color color,
                                    float attackSpeed = 0f, float damage = 0f, float dash = 0f, float coins = 0f,
                                    float regen = 0f, int maxHealth = 0, float reduction = 0f,
                                    CharmHurtEffect onHurt = CharmHurtEffect.None, float power = 0f, float radius = 2.5f)
        {
            charmId = id;
            displayName = title;
            description = text;
            slotCost = cost;
            tint = color;
            attackSpeedBonus = attackSpeed;
            damageBonus = damage;
            dashRangeBonus = dash;
            coinGainBonus = coins;
            regenPerSecond = regen;
            maxHealthBonus = maxHealth;
            damageReduction = reduction;
            hurtEffect = onHurt;
            hurtEffectPower = power;
            hurtEffectRadius = radius;
        }

        public void EditorSetIcon(Sprite sprite) => icon = sprite;
#endif
    }
}
