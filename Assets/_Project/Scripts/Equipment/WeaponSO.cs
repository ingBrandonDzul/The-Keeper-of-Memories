using KeeperOfMemories.Combat;
using UnityEngine;

namespace KeeperOfMemories.Equipment
{
    /// <summary>
    /// Arma cuerpo a cuerpo intercambiable. Los valores son absolutos y se leen contra el primer golpe del combo
    /// base (la Espada del Juramento: 10 de daño, 1,8 u de alcance, 0,05 s de hitstop y 3,5 de retroceso): el
    /// <see cref="WeaponSystem"/> los convierte en factores (<see cref="WeaponProfile"/>) que escalan los tres
    /// golpes en tierra, el combo aéreo, el corte ascendente y la picada. Las fases (arranque, activo,
    /// recuperación) se dividen por <see cref="comboSpeedMultiplier"/>.
    /// Los assets viven en Resources/Equipment/Weapons.
    /// </summary>
    [CreateAssetMenu(fileName = "WPN_New", menuName = "Keeper of Memories/Equipo/Arma", order = 11)]
    public class WeaponSO : ScriptableObject
    {
        /// <summary>Valores del primer golpe de la Espada del Juramento (combo base de PlayerCombat).</summary>
        public const int ReferenceDamage = 10;
        public const float ReferenceReach = 1.8f;
        public const float ReferenceHitStop = 0.05f;
        public const float ReferenceKnockback = 3.5f;

        [Tooltip("Id estable (guardado, recompensas, mejoras del Herrero). Vacío = nombre del asset.")]
        [SerializeField] private string weaponId;
        [SerializeField] private string displayName = "Arma";
        [SerializeField, TextArea(2, 4)] private string description;
        [SerializeField] private Sprite icon;
        [Tooltip("Color de la estela al cambiar de arma y en los menús.")]
        [SerializeField] private Color tint = new Color(0.79f, 0.82f, 0.89f);

        [Header("Combate")]
        [Tooltip("Daño del primer golpe del combo (la espada base hace 10; el resto del combo escala igual).")]
        [SerializeField, Range(1, 60)] private int baseDamage = ReferenceDamage;
        [Tooltip(">1 golpes más rápidos (las fases del golpe se dividen por este valor).")]
        [SerializeField, Range(0.4f, 2.5f)] private float comboSpeedMultiplier = 1f;
        [Tooltip("Ancho del hitbox hacia delante, en unidades (la espada base: 1,8).")]
        [SerializeField, Range(0.6f, 5f)] private float hitboxReach = ReferenceReach;
        [Tooltip("Hitstop del primer golpe en segundos (la espada base: 0,05; el tercer golpe escala igual).")]
        [SerializeField, Range(0f, 0.15f)] private float hitStopDuration = ReferenceHitStop;
        [Tooltip("Retroceso horizontal del primer golpe (la espada base: 3,5).")]
        [SerializeField, Range(0f, 12f)] private float knockbackForce = ReferenceKnockback;

        [Header("Herrero")]
        [Tooltip("Daño extra por cada nivel de forja (0,12 = +12 % por nivel).")]
        [SerializeField, Range(0f, 0.5f)] private float damagePerUpgrade = 0.12f;
        [SerializeField, Range(0, 10)] private int maxUpgradeLevel = 5;

        public string Id => string.IsNullOrEmpty(weaponId) ? name : weaponId;
        public string DisplayName => displayName;
        public string Description => description;
        public Sprite Icon => icon;
        public Color Tint => tint;
        public int BaseDamage => baseDamage;
        public float ComboSpeedMultiplier => comboSpeedMultiplier;
        public float HitboxReach => hitboxReach;
        public float HitStopDuration => hitStopDuration;
        public float KnockbackForce => knockbackForce;
        public float DamagePerUpgrade => damagePerUpgrade;
        public int MaxUpgradeLevel => maxUpgradeLevel;

        /// <summary>Daño del primer golpe con <paramref name="upgradeLevel"/> niveles de forja.</summary>
        public int DamageAtLevel(int upgradeLevel) =>
            Mathf.RoundToInt(baseDamage * (1f + damagePerUpgrade * Mathf.Clamp(upgradeLevel, 0, maxUpgradeLevel)));

        /// <summary>Factores para PlayerCombat (1 = Espada del Juramento sin forjar).</summary>
        public WeaponProfile ToProfile(int upgradeLevel)
        {
            float damage = baseDamage / (float)ReferenceDamage * (1f + damagePerUpgrade * Mathf.Clamp(upgradeLevel, 0, maxUpgradeLevel));
            return new WeaponProfile(damage, comboSpeedMultiplier, hitboxReach / ReferenceReach,
                                     hitStopDuration / ReferenceHitStop, knockbackForce / ReferenceKnockback);
        }

        /// <summary>Resumen para menús ("Daño 10 · Vel. x1,00 · Alcance 1,8 u").</summary>
        public string StatSummary(int upgradeLevel) =>
            $"Daño {DamageAtLevel(upgradeLevel)} · Vel. x{comboSpeedMultiplier:0.00} · Alcance {hitboxReach:0.0} u · " +
            $"Hitstop {hitStopDuration * 1000f:0} ms · Retroceso {knockbackForce:0.#}";

        /// <summary>Arma por defecto si faltan los assets (Espada del Juramento con los valores del GDD).</summary>
        public static WeaponSO CreateFallbackSword()
        {
            var sword = CreateInstance<WeaponSO>();
            sword.name = "WPN_OathSword";
            sword.weaponId = "oath_sword";
            sword.displayName = "Espada del Juramento";
            sword.description = "La hoja con la que juraste volver. Equilibrada: ni lenta ni frágil.";
            return sword;
        }

#if UNITY_EDITOR
        /// <summary>Solo para el generador de contenido del editor (KeeperGameBuilder.RpgData).</summary>
        public void EditorConfigure(string id, string title, string text, Color color, int damage, float speed,
                                    float reach, float hitStop, float knockback, float perUpgrade = 0.12f, int maxLevel = 5)
        {
            weaponId = id;
            displayName = title;
            description = text;
            tint = color;
            baseDamage = damage;
            comboSpeedMultiplier = speed;
            hitboxReach = reach;
            hitStopDuration = hitStop;
            knockbackForce = knockback;
            damagePerUpgrade = perUpgrade;
            maxUpgradeLevel = maxLevel;
        }

        public void EditorSetIcon(Sprite sprite) => icon = sprite;
#endif
    }
}
