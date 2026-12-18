using KeeperOfMemories.Memories;
using KeeperOfMemories.Quests;
using UnityEngine;

namespace KeeperOfMemories.Gameplay
{
    /// <summary>
    /// Final Normal vs Final Verdadero. El verdadero exige los 4 recuerdos esenciales y al menos 2 misiones de
    /// aldeanos completadas. El emblema del final verdadero se guarda en PlayerPrefs (sobrevive a partidas
    /// nuevas) y se muestra en el menú principal.
    /// </summary>
    public static class EndingConditions
    {
        public const int RequiredMemories = 4;
        public const int RequiredQuests = 2;
        private const string EmblemKey = "kom_true_ending";
        private const string NormalKey = "kom_normal_ending";

        public static int MemoriesRecovered
        {
            get
            {
                MemoryManager manager = MemoryManager.Instance;
                return manager != null ? manager.RecoveredRequiredCount : 0;
            }
        }

        public static int QuestsCompleted => QuestManager.CompletedCount;

        public static bool TrueEndingUnlocked => MemoriesRecovered >= RequiredMemories && QuestsCompleted >= RequiredQuests;

        /// <summary>Texto de progreso para el altar del Santuario: "Recuerdos 3/4 · Misiones 1/2".</summary>
        public static string ProgressLine =>
            $"Recuerdos {Mathf.Min(MemoriesRecovered, RequiredMemories)}/{RequiredMemories} · Misiones {Mathf.Min(QuestsCompleted, RequiredQuests)}/{RequiredQuests}";

        public static bool HasTrueEndingEmblem => PlayerPrefs.GetInt(EmblemKey, 0) == 1;
        public static bool HasSeenAnyEnding => HasTrueEndingEmblem || PlayerPrefs.GetInt(NormalKey, 0) == 1;

        public static void RecordEnding(bool trueEnding)
        {
            PlayerPrefs.SetInt(trueEnding ? EmblemKey : NormalKey, 1);
            PlayerPrefs.Save();
        }
    }
}
