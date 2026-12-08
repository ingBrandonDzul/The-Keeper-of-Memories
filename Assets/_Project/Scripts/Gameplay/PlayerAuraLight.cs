using KeeperOfMemories.Core;
using KeeperOfMemories.Memories;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace KeeperOfMemories.Gameplay
{
    /// <summary>
    /// Aura de luz 2D del Guardián: un contorno plateado-dorado tenue que lo separa del fondo oscuro.
    /// Respira lentamente (intensidad y radio senoidales) y destella al recuperar un recuerdo o al dashear.
    /// </summary>
    [RequireComponent(typeof(Light2D))]
    public class PlayerAuraLight : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float baseIntensity = 0.55f;
        [SerializeField, Min(0f)] private float breathAmplitude = 0.08f;
        [SerializeField, Min(0.01f)] private float breathFrequency = 0.35f;
        [SerializeField, Min(0f)] private float baseRadius = 3.2f;
        [SerializeField, Min(0f)] private float flashIntensity = 1.6f;
        [SerializeField, Min(0.05f)] private float flashDecay = 2.5f;

        private Light2D _light;
        private float _flash;

        private void Awake() => _light = GetComponent<Light2D>();

        private void OnEnable()
        {
            MemoryEvents.MemoryUnlocked += OnMemory;
            PlayerEvents.ActionPerformed += OnAction;
        }

        private void OnDisable()
        {
            MemoryEvents.MemoryUnlocked -= OnMemory;
            PlayerEvents.ActionPerformed -= OnAction;
        }

        private void OnMemory(MemorySO memory) => _flash = 1f;

        private void OnAction(PlayerAction action, Vector2 position)
        {
            if (action == PlayerAction.AirDash || action == PlayerAction.Backdash) _flash = Mathf.Max(_flash, 0.35f);
            else if (action == PlayerAction.Respawn) _flash = 1f;
        }

        private void Update()
        {
            float breath = Mathf.Sin(Time.time * Mathf.PI * 2f * breathFrequency);
            _flash = Mathf.MoveTowards(_flash, 0f, flashDecay * Time.unscaledDeltaTime);
            _light.intensity = baseIntensity + breath * breathAmplitude + _flash * flashIntensity;
            _light.pointLightOuterRadius = baseRadius * (1f + 0.04f * breath + 0.5f * _flash);
        }
    }
}
