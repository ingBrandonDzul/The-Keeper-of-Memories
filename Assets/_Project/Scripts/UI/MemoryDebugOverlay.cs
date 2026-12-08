using KeeperOfMemories.Core;
using KeeperOfMemories.Memories;
using UnityEngine;

namespace KeeperOfMemories.UI
{
    /// <summary>
    /// Overlay IMGUI sin dependencias para el greybox: vida, recuerdos, último recuerdo y habilidad.
    /// No es la UI final: sustitúyelo por MemoryFragmentPanel + AbilityToastUI cuando haya Canvas.
    /// </summary>
    public class MemoryDebugOverlay : MonoBehaviour
    {
        [SerializeField, Min(1f)] private float messageSeconds = 6f;

        private string _lastMemory = "—";
        private string _lastAbility = "—";
        private float _messageUntil;
        private bool _truth;
        private GUIStyle _style;

        private void OnEnable()
        {
            MemoryEvents.MemoryUnlocked += OnMemoryUnlocked;
            MemoryEvents.AbilityGranted += OnAbilityGranted;
            MemoryEvents.TruthRevealed += OnTruthRevealed;
        }

        private void OnDisable()
        {
            MemoryEvents.MemoryUnlocked -= OnMemoryUnlocked;
            MemoryEvents.AbilityGranted -= OnAbilityGranted;
            MemoryEvents.TruthRevealed -= OnTruthRevealed;
        }

        private void OnMemoryUnlocked(MemorySO memory)
        {
            _lastMemory = $"{memory.Title}\n{string.Join("\n", memory.Lines)}";
            _messageUntil = Time.unscaledTime + messageSeconds;
        }

        private void OnAbilityGranted(AbilityType ability, MemorySO source) =>
            _lastAbility = $"{ability.DisplayName()}: {ability.Description()}";

        private void OnTruthRevealed() => _truth = true;

        private void OnGUI()
        {
            if (_style == null) _style = new GUIStyle(GUI.skin.label) { fontSize = 16, wordWrap = true };

            int recovered = MemoryManager.HasInstance ? MemoryManager.Instance.RecoveredRequiredCount : 0;
            int total = MemoryManager.HasInstance ? MemoryManager.Instance.RequiredCount : 0;

            GUILayout.BeginArea(new Rect(12, 12, 560, Screen.height - 24));
            GUILayout.Label($"PV {PlayerEvents.LastHealth}/{PlayerEvents.LastMaxHealth}   ·   Recuerdos {recovered}/{total}", _style);
            GUILayout.Label($"Habilidad: {_lastAbility}", _style);
            if (Time.unscaledTime < _messageUntil) GUILayout.Label(_lastMemory, _style);
            if (_truth) GUILayout.Label("— La verdad ha sido revelada —", _style);
            GUILayout.Label("Mover: WASD/flechas · Saltar: Espacio/K · Atacar: J · Dash: Shift/L · Interactuar: E", _style);
            GUILayout.EndArea();
        }
    }
}
