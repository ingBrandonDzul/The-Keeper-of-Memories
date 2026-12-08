using System;
using UnityEngine;

namespace KeeperOfMemories.Enemies
{
    /// <summary>Eventos del jefe para el HUD (barra de vida) y la música.</summary>
    public static class BossEvents
    {
        public static event Action<string> FightStarted;
        /// <summary>Vida normalizada 0–1.</summary>
        public static event Action<float> HealthChanged;
        public static event Action PhaseTwoStarted;
        public static event Action Defeated;

        public static void RaiseFightStarted(string bossName) => FightStarted?.Invoke(bossName);
        public static void RaiseHealthChanged(float normalized) => HealthChanged?.Invoke(normalized);
        public static void RaisePhaseTwo() => PhaseTwoStarted?.Invoke();
        public static void RaiseDefeated() => Defeated?.Invoke();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            FightStarted = null;
            HealthChanged = null;
            PhaseTwoStarted = null;
            Defeated = null;
        }
    }
}
