using UnityEngine;

namespace KeeperOfMemories.Quests
{
    /// <summary>
    /// Marca a un enemigo para las misiones de derrota ("root_stalker"). El QuestManager lo lee cuando
    /// CombatEvents.EnemyKilled avisa de una muerte; el enemigo no sabe nada de misiones.
    /// </summary>
    public class QuestTarget : MonoBehaviour
    {
        [SerializeField] private string targetId = "enemy";

        public string TargetId => targetId;

#if UNITY_EDITOR
        public void EditorSetId(string id) => targetId = id;
#endif
    }
}
