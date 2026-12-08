using System;
using KeeperOfMemories.Core;
using KeeperOfMemories.Memories;
using UnityEngine;
using UnityEngine.UI;

namespace KeeperOfMemories.UI
{
    /// <summary>
    /// Iconos de habilidades del HUD: apagados hasta obtenerlas; al conseguir una, su icono late
    /// (escala interpolada 1 → 1,6 → 1) y se enciende en dorado.
    /// </summary>
    public class AbilityIconsUI : MonoBehaviour
    {
        [Serializable]
        public class Slot
        {
            public AbilityType ability;
            public Image icon;
        }

        [SerializeField] private Slot[] slots = Array.Empty<Slot>();
        [SerializeField] private Color lockedColor = new Color(0.25f, 0.24f, 0.32f, 0.55f);
        [SerializeField] private Color ownedColor = Color.white;
        [SerializeField, Min(0.05f)] private float popSeconds = 0.5f;

        private float[] _popStart;

        private void Awake() => _popStart = new float[slots.Length];

        private void OnEnable()
        {
            MemoryEvents.AbilityGranted += OnGranted;
            PlayerEvents.Spawned += OnSpawned;
            Refresh();
        }

        private void OnDisable()
        {
            MemoryEvents.AbilityGranted -= OnGranted;
            PlayerEvents.Spawned -= OnSpawned;
        }

        private void Start() => Refresh();

        private void OnSpawned(IProgressionReceiver player) => Refresh();

        private void OnGranted(AbilityType ability, MemorySO source)
        {
            for (int i = 0; i < slots.Length; i++)
                if (slots[i].ability == ability) _popStart[i] = Time.unscaledTime;
            Refresh();
        }

        private bool Has(AbilityType ability)
        {
            if (MemoryManager.HasInstance && MemoryManager.Instance.HasAbility(ability)) return true;
            Transform player = PlayerEvents.PlayerTransform;
            var receiver = player != null ? player.GetComponent<IProgressionReceiver>() : null;
            return receiver != null && receiver.HasAbility(ability);
        }

        private void Refresh()
        {
            foreach (Slot slot in slots)
                if (slot.icon != null) slot.icon.color = Has(slot.ability) ? ownedColor : lockedColor;
        }

        private void Update()
        {
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i].icon == null || _popStart == null) continue;
                float k = (Time.unscaledTime - _popStart[i]) / popSeconds;
                float s = k >= 0f && k < 1f ? 1f + 0.6f * Mathf.Sin(k * Mathf.PI) : 1f;
                slots[i].icon.rectTransform.localScale = new Vector3(s, s, 1f);
            }
        }
    }
}
