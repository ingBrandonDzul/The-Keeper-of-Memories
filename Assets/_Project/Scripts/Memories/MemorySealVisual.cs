using System.Collections;
using KeeperOfMemories.Audio;
using KeeperOfMemories.Core;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace KeeperOfMemories.Memories
{
    /// <summary>
    /// Presentación del Sello de Memoria: runas góticas que brillan y giran (GeometricTransform2D en el
    /// círculo de runas) y, al abrirse con la Resonancia, reproducen la disolución: la animación
    /// "dissolve", el círculo escala a 0 mientras acelera su giro, la luz se apaga y estalla en motas.
    /// </summary>
    [RequireComponent(typeof(MemorySeal))]
    public class MemorySealVisual : MonoBehaviour
    {
        [SerializeField] private Animator animator;
        [SerializeField] private string idleState = "idle";
        [SerializeField] private string dissolveState = "dissolve";
        [SerializeField] private Transform runeCircle;
        [SerializeField] private Light2D glow;
        [SerializeField, Min(0.1f)] private float dissolveSeconds = 1.2f;
        [SerializeField] private Color burstColor = new Color(0.91f, 0.77f, 0.41f);

        private MemorySeal _seal;
        private bool _dissolved;

        private void Awake() => _seal = GetComponent<MemorySeal>();

        private void OnEnable() => _seal.Opened += OnOpened;
        private void OnDisable() => _seal.Opened -= OnOpened;

        private void Start()
        {
            if (_seal.AlreadyOpenAtStart)
            {
                // Abierto en una visita anterior: queda el marco vacío, sin runas ni luz.
                _dissolved = true;
                if (animator != null && animator.runtimeAnimatorController != null) animator.Play(dissolveState, 0, 1f);
                if (runeCircle != null) runeCircle.gameObject.SetActive(false);
                if (glow != null) glow.enabled = false;
                return;
            }
            if (animator != null && animator.runtimeAnimatorController != null) animator.Play(idleState, 0, 0f);
        }

        private void OnOpened()
        {
            if (_dissolved) return;
            _dissolved = true;
            StartCoroutine(Dissolve());
        }

        private IEnumerator Dissolve()
        {
            AudioManager.PlaySfx(Sfx.SealOpen);
            CameraShake.AddTrauma(0.4f);
            if (animator != null && animator.runtimeAnimatorController != null) animator.Play(dissolveState, 0, 0f);

            Vector3 startScale = runeCircle != null ? runeCircle.localScale : Vector3.one;
            float startIntensity = glow != null ? glow.intensity : 0f;
            var spin = runeCircle != null ? runeCircle.GetComponent<GeometricTransform2D>() : null;
            if (spin != null) spin.enabled = false;

            Vector2 center = (Vector2)transform.position + Vector2.up * 3.5f;
            for (float t = 0f; t < dissolveSeconds; t += Time.deltaTime)
            {
                float k = t / dissolveSeconds;
                if (runeCircle != null)
                {
                    // Rotación acelerada (θ += ω(t)·dt) y escala uniforme hacia 0 con salida cuadrática.
                    runeCircle.Rotate(0f, 0f, Mathf.Lerp(90f, 900f, k) * Time.deltaTime);
                    runeCircle.localScale = startScale * (1f - k * k);
                }
                if (glow != null) glow.intensity = Mathf.Lerp(startIntensity * 1.8f, 0f, k);
                if (Random.value < 0.5f) SpriteFx.Burst(center + Random.insideUnitCircle * 1.5f, burstColor, 2, 1.5f, 0.8f, -0.8f);
                yield return null;
            }
            if (runeCircle != null) runeCircle.gameObject.SetActive(false);
            if (glow != null) glow.enabled = false;
            SpriteFx.Burst(center, burstColor, 30, 4f, 1.2f, -0.6f);
        }
    }
}
