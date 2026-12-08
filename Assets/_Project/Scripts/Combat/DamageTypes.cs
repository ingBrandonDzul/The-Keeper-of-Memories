using UnityEngine;

namespace KeeperOfMemories.Combat
{
    public enum Team
    {
        Neutral = 0,
        Player = 1,
        Enemy = 2,
    }

    /// <summary>Un golpe concreto. Inmutable: se pasa por referencia de solo lectura (<c>in</c>).</summary>
    public readonly struct DamageInfo
    {
        public readonly int Amount;
        public readonly Vector2 Knockback;
        public readonly Vector2 HitPoint;
        public readonly Team SourceTeam;
        public readonly GameObject Source;
        public readonly float HitStop;

        public DamageInfo(int amount, Vector2 knockback, Vector2 hitPoint, Team sourceTeam, GameObject source, float hitStop = 0f)
        {
            Amount = amount;
            Knockback = knockback;
            HitPoint = hitPoint;
            SourceTeam = sourceTeam;
            Source = source;
            HitStop = hitStop;
        }
    }

    public interface IDamageable
    {
        Team Team { get; }
        bool IsAlive { get; }

        /// <summary>Devuelve true si el golpe se aplicó (no estaba invulnerable, no era del mismo bando…).</summary>
        bool TryTakeDamage(in DamageInfo info);
    }

    public static class DamageableUtility
    {
        /// <summary>
        /// Una referencia de interfaz a un componente destruido no es null en C#; esto aplica la comparación de Unity.
        /// </summary>
        public static bool IsMissing(IDamageable damageable) =>
            damageable == null || (damageable is Object unityObject && unityObject == null);
    }
}
