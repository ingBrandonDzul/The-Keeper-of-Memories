using System;
using UnityEngine;

namespace KeeperOfMemories.Combat
{
    /// <summary>Un golpe confirmado: lo escuchan el hitstop, el sacudido de cámara, los FX y el audio.</summary>
    public readonly struct HitEvent
    {
        public readonly GameObject Attacker;
        public readonly Team AttackerTeam;
        public readonly Vector2 Point;
        public readonly int Damage;
        public readonly float HitStop;

        public HitEvent(GameObject attacker, Team attackerTeam, Vector2 point, int damage, float hitStop)
        {
            Attacker = attacker;
            AttackerTeam = attackerTeam;
            Point = point;
            Damage = damage;
            HitStop = hitStop;
        }
    }

    public static class CombatEvents
    {
        public static event Action<HitEvent> HitConfirmed;
        /// <summary>Un enemigo murió (posición). Para recompensas, contadores y FX.</summary>
        public static event Action<GameObject, Vector2> EnemyKilled;

        public static void RaiseHitConfirmed(in HitEvent hit) => HitConfirmed?.Invoke(hit);
        public static void RaiseEnemyKilled(GameObject enemy, Vector2 position) => EnemyKilled?.Invoke(enemy, position);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            HitConfirmed = null;
            EnemyKilled = null;
        }
    }
}
