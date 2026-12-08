using KeeperOfMemories.Memories;
using TMPro;
using UnityEngine;

namespace KeeperOfMemories.UI
{
    /// <summary>Contador "Recuerdos 2/4" de los recuerdos que cuentan para la Revelación.</summary>
    public class MemoryCounterUI : MonoBehaviour
    {
        [SerializeField] private TMP_Text label;
        [SerializeField] private string format = "Recuerdos {0}/{1}";

        private void OnEnable()
        {
            MemoryEvents.ProgressChanged += OnProgressChanged;
            if (MemoryManager.HasInstance)
                OnProgressChanged(MemoryManager.Instance.RecoveredRequiredCount, MemoryManager.Instance.RequiredCount);
        }

        private void OnDisable() => MemoryEvents.ProgressChanged -= OnProgressChanged;

        private void OnProgressChanged(int recovered, int total)
        {
            if (label != null) label.text = string.Format(format, recovered, total);
        }
    }
}
