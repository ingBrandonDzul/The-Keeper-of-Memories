using KeeperOfMemories.Gameplay;
using TMPro;
using UnityEngine;

namespace KeeperOfMemories.UI
{
    /// <summary>Contadores de Páginas Perdidas y Fragmentos de Reloj.</summary>
    public class ItemCounterUI : MonoBehaviour
    {
        [SerializeField] private TMP_Text label;

        private void OnEnable()
        {
            PlayerProgress.Changed += Refresh;
            Refresh();
        }

        private void OnDisable() => PlayerProgress.Changed -= Refresh;

        private void Refresh()
        {
            if (label != null)
                label.text = $"Páginas {PlayerProgress.LostPages}  ·  Reloj ×{PlayerProgress.AttackSpeedMultiplier:0.00}";
        }
    }
}
