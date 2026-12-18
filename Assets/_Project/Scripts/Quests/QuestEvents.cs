using System;
using UnityEngine;

namespace KeeperOfMemories.Quests
{
    public enum QuestState
    {
        NotStarted = 0,
        Active = 1,
        /// <summary>Objetivo cumplido: falta volver con quien la encargó.</summary>
        ReadyToTurnIn = 2,
        Completed = 3,
    }

    /// <summary>Bus de eventos de las misiones (D-005): la UI, el audio y los NPC escuchan aquí.</summary>
    public static class QuestEvents
    {
        public static event Action<QuestSO> Started;
        /// <summary>(misión, progreso, requerido)</summary>
        public static event Action<QuestSO, int, int> Progressed;
        public static event Action<QuestSO> ReadyToTurnIn;
        public static event Action<QuestSO> Completed;

        public static void RaiseStarted(QuestSO quest) => Started?.Invoke(quest);
        public static void RaiseProgressed(QuestSO quest, int progress, int required) => Progressed?.Invoke(quest, progress, required);
        public static void RaiseReadyToTurnIn(QuestSO quest) => ReadyToTurnIn?.Invoke(quest);
        public static void RaiseCompleted(QuestSO quest) => Completed?.Invoke(quest);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Started = null;
            Progressed = null;
            ReadyToTurnIn = null;
            Completed = null;
        }
    }
}
