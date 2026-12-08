using System;
using KeeperOfMemories.Core;
using UnityEngine;

namespace KeeperOfMemories.Memories
{
    /// <summary>
    /// Eventos del sistema de memorias. Los emite solo el MemoryManager; la UI narrativa, el audio y el
    /// mapa escuchan aquí sin conocer al manager.
    /// </summary>
    public static class MemoryEvents
    {
        /// <summary>Un recuerdo recién recuperado (no se emite al cargar partida).</summary>
        public static event Action<MemorySO> MemoryUnlocked;

        /// <summary>Habilidad nueva y el recuerdo que la concedió.</summary>
        public static event Action<AbilityType, MemorySO> AbilityGranted;

        /// <summary>(recuperados que cuentan para la verdad, total que cuenta para la verdad)</summary>
        public static event Action<int, int> ProgressChanged;

        /// <summary>Se reunieron todos los recuerdos "requiredForTruth": ella murió hace muchos años.</summary>
        public static event Action TruthRevealed;

        internal static void RaiseMemoryUnlocked(MemorySO memory) => MemoryUnlocked?.Invoke(memory);
        internal static void RaiseAbilityGranted(AbilityType ability, MemorySO source) => AbilityGranted?.Invoke(ability, source);
        internal static void RaiseProgressChanged(int recovered, int total) => ProgressChanged?.Invoke(recovered, total);
        internal static void RaiseTruthRevealed() => TruthRevealed?.Invoke();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            MemoryUnlocked = null;
            AbilityGranted = null;
            ProgressChanged = null;
            TruthRevealed = null;
        }
    }
}
