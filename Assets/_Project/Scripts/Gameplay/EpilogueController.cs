using System;
using System.Collections;
using KeeperOfMemories.Audio;
using KeeperOfMemories.Core;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace KeeperOfMemories.Gameplay
{
    /// <summary>
    /// Epílogo en el Árbol de los Susurros, con dos finales (<see cref="EndingConditions"/>):
    /// · Final Normal: el Devorador cayó, el Guardián recupera su nombre y mira el castillo liberado a lo
    ///   lejos. Ella no aparece: la promesa queda pendiente.
    /// · Final Verdadero (4 recuerdos + 2 misiones de aldeanos): amanecer extendido bajo el árbol. El Eco de
    ///   Ella aparece, él comprende que ella murió hace años, lo acepta y cumple la promesa. El eco se disuelve
    ///   en motas doradas y se desbloquea el Emblema del Alba (se ve en el menú principal).
    /// </summary>
    public class EpilogueController : MonoBehaviour
    {
        [Serializable]
        public class Beat
        {
            public string speaker;
            [TextArea(2, 4)] public string text;
            [Tooltip("Acción al empezar esta línea.")]
            public BeatAction action;
            [Tooltip("Narración (voz clonada) de esta línea. Opcional.")]
            public AudioClip voice;
        }

        public enum BeatAction { None, EchoAppears, KneelAtTree, EchoFades, LookAtCastle, Dawn }

        [SerializeField] private Transform keeper;
        [SerializeField] private Animator keeperAnimator;
        [SerializeField] private float walkFromX = -7f;
        [SerializeField] private float walkToX = -1.2f;
        [SerializeField, Min(0.1f)] private float walkSpeed = 2.2f;
        [SerializeField] private SpriteRenderer[] echoRenderers;
        [SerializeField] private Transform echo;
        [SerializeField] private Transform tree;
        [SerializeField] private CanvasGroup textGroup;
        [SerializeField] private TMP_Text speakerText;
        [SerializeField] private TMP_Text bodyText;
        [SerializeField] private Button skipButton;
        [Tooltip("Final Verdadero.")]
        [SerializeField] private Beat[] beats = Array.Empty<Beat>();
        [Tooltip("Final Normal.")]
        [SerializeField] private Beat[] normalBeats = Array.Empty<Beat>();

        [Header("Finales")]
        [SerializeField] private SpriteRenderer castleSilhouette;
        [SerializeField] private Light2D dawnLight;
        [SerializeField] private Color dawnColor = new Color(1f, 0.82f, 0.62f, 1f);
        [SerializeField, Min(0f)] private float dawnIntensity = 1.25f;
        [SerializeField] private CanvasGroup endingBanner;
        [SerializeField] private TMP_Text endingBannerText;
        [Tooltip("Forzar un final desde el editor: 0 = según el progreso, 1 = normal, 2 = verdadero.")]
        [SerializeField, Range(0, 2)] private int debugForceEnding;
        [SerializeField, Min(1f)] private float charactersPerSecond = 28f;
        [SerializeField, Min(0.2f)] private float holdPerLine = 2.4f;

        private static readonly int StateHash = Animator.StringToHash("State");
        private static readonly int GroundedHash = Animator.StringToHash("Grounded");
        private bool _leaving;
        private bool _trueEnding;

        private void Awake()
        {
            if (skipButton != null) skipButton.onClick.AddListener(Leave);
            SetEchoAlpha(0f);
            if (textGroup != null) textGroup.alpha = 0f;
            if (endingBanner != null) endingBanner.alpha = 0f;
            _trueEnding = debugForceEnding == 0 ? EndingConditions.TrueEndingUnlocked : debugForceEnding == 2;
            if (castleSilhouette != null)
                castleSilhouette.color = new Color(castleSilhouette.color.r, castleSilhouette.color.g, castleSilhouette.color.b, 0f);
        }

        private void Start()
        {
            AudioManager.PlayMusic(MusicTrack.Epilogue, 2.5f);
            SceneFlow.FadeInFromBlack(1.5f);
            StartCoroutine(Play());
        }

        private IEnumerator Play()
        {
            if (keeper != null) keeper.position = new Vector3(walkFromX, keeper.position.y, keeper.position.z);
            SetKeeperState(0);
            yield return new WaitForSeconds(1.2f);

            // Camina hasta el árbol: traslación lineal x(t) = x0 + v·t.
            SetKeeperState(1);
            while (keeper != null && keeper.position.x < walkToX)
            {
                keeper.position += Vector3.right * (walkSpeed * Time.deltaTime);
                yield return null;
            }
            SetKeeperState(0);
            yield return new WaitForSeconds(0.8f);

            if (textGroup != null) yield return FadeGroup(textGroup, 0f, 1f, 0.6f);
            Beat[] script = _trueEnding || normalBeats == null || normalBeats.Length == 0 ? beats : normalBeats;
            foreach (Beat beat in script)
            {
                if (_leaving) yield break;
                yield return DoAction(beat.action);
                yield return ShowLine(beat.speaker, beat.text, beat.voice);
            }
            AudioManager.StopVoice();
            if (textGroup != null) yield return FadeGroup(textGroup, 1f, 0f, 1f);
            yield return ShowEndingBanner();
            yield return new WaitForSeconds(1.5f);
            Leave();
        }

        private IEnumerator DoAction(BeatAction action)
        {
            switch (action)
            {
                case BeatAction.EchoAppears:
                    for (float t = 0f; t < 2f; t += Time.deltaTime)
                    {
                        SetEchoAlpha(Mathf.Lerp(0f, 0.7f, t / 2f));
                        yield return null;
                    }
                    break;
                case BeatAction.KneelAtTree:
                    AudioManager.PlaySfx(Sfx.Purify, 0.8f, 0.9f);
                    if (tree != null) SpriteFx.Burst((Vector2)tree.position + Vector2.up * 4f, new Color(0.91f, 0.77f, 0.41f), 30, 2.5f, 2f, -0.4f);
                    break;
                case BeatAction.LookAtCastle:
                    // Se gira hacia el castillo liberado, que asoma en el horizonte sin la niebla de tinta.
                    if (keeper != null) keeper.localScale = new Vector3(-Mathf.Abs(keeper.localScale.x), keeper.localScale.y, keeper.localScale.z);
                    for (float t = 0f; t < 2.5f; t += Time.deltaTime)
                    {
                        if (castleSilhouette != null)
                            castleSilhouette.color = new Color(castleSilhouette.color.r, castleSilhouette.color.g, castleSilhouette.color.b, t / 2.5f);
                        yield return null;
                    }
                    break;
                case BeatAction.Dawn:
                    // Amanecer extendido: la luz global se calienta y sube.
                    AudioManager.PlaySfx(Sfx.Purify, 0.6f, 0.7f);
                    if (dawnLight != null)
                    {
                        Color c0 = dawnLight.color;
                        float i0 = dawnLight.intensity;
                        for (float t = 0f; t < 4f; t += Time.deltaTime)
                        {
                            float k = Mathf.SmoothStep(0f, 1f, t / 4f);
                            dawnLight.color = Color.Lerp(c0, dawnColor, k);
                            dawnLight.intensity = Mathf.Lerp(i0, dawnIntensity, k);
                            if (tree != null && UnityEngine.Random.value < 0.2f)
                                SpriteFx.Burst((Vector2)tree.position + new Vector2(UnityEngine.Random.Range(-3f, 3f), UnityEngine.Random.Range(3f, 6f)),
                                               new Color(1f, 0.85f, 0.55f), 1, 0.6f, 2.5f, -0.3f);
                            yield return null;
                        }
                    }
                    break;
                case BeatAction.EchoFades:
                    AudioManager.PlaySfx(Sfx.SealOpen, 0.7f, 1.2f);
                    for (float t = 0f; t < 3f; t += Time.deltaTime)
                    {
                        SetEchoAlpha(Mathf.Lerp(0.7f, 0f, t / 3f));
                        // El eco sube mientras se disuelve (traslación) y suelta motas doradas.
                        if (echo != null) echo.position += Vector3.up * (0.25f * Time.deltaTime);
                        if (echo != null && UnityEngine.Random.value < 0.4f)
                            SpriteFx.Burst((Vector2)echo.position + Vector2.up * 2f + UnityEngine.Random.insideUnitCircle,
                                           new Color(0.95f, 0.85f, 0.6f), 2, 1f, 1.5f, -0.6f);
                        yield return null;
                    }
                    break;
            }
        }

        private IEnumerator ShowLine(string speaker, string text, AudioClip voice)
        {
            if (speakerText != null) speakerText.text = speaker;
            float voiceLength = AudioManager.PlayVoice(voice);
            float voiceEnd = Time.time + voiceLength;
            if (bodyText == null) yield break;
            bodyText.text = text;
            bodyText.maxVisibleCharacters = 0;
            bodyText.ForceMeshUpdate();
            int total = bodyText.textInfo.characterCount;
            yield return null;
            // Con voz, el texto se escribe al ritmo de la narración y la línea espera a que termine de hablar.
            float speed = voiceLength > 0f ? Mathf.Max(8f, total / (voiceLength * 0.85f)) : charactersPerSecond;
            float shown = 0f;
            while (shown < total)
            {
                if (UIInput.ConfirmPressedThisFrame()) break;
                shown += speed * Time.deltaTime;
                bodyText.maxVisibleCharacters = Mathf.Min(total, Mathf.FloorToInt(shown));
                yield return null;
            }
            bodyText.maxVisibleCharacters = int.MaxValue;
            float until = voice != null ? Mathf.Max(Time.time + 0.6f, voiceEnd + 0.7f) : Time.time + holdPerLine;
            yield return null;
            bool skipped = false;
            while (Time.time < until && !(skipped = UIInput.ConfirmPressedThisFrame())) yield return null;
            if (skipped) AudioManager.StopVoice(false);
        }

        private IEnumerator ShowEndingBanner()
        {
            EndingConditions.RecordEnding(_trueEnding);
            if (endingBanner == null) yield break;
            if (endingBannerText != null)
            {
                endingBannerText.text = _trueEnding
                    ? "FINAL VERDADERO\n<size=60%>La promesa bajo el Árbol de los Susurros · Emblema del Alba desbloqueado</size>"
                    : $"FINAL\n<size=60%>El castillo es libre, pero la promesa sigue esperando · {EndingConditions.ProgressLine}</size>";
            }
            if (_trueEnding) AudioManager.PlaySfx(Sfx.SealOpen, 0.8f, 1.1f);
            yield return FadeGroup(endingBanner, 0f, 1f, 1.2f);
            float until = Time.time + 4.5f;
            while (Time.time < until && !UIInput.ConfirmPressedThisFrame() && !_leaving) yield return null;
            yield return FadeGroup(endingBanner, 1f, 0f, 1f);
        }

        private void SetKeeperState(int state)
        {
            if (keeperAnimator == null || keeperAnimator.runtimeAnimatorController == null) return;
            keeperAnimator.SetBool(GroundedHash, true);
            keeperAnimator.SetInteger(StateHash, state);
        }

        private void SetEchoAlpha(float alpha)
        {
            if (echoRenderers == null) return;
            foreach (SpriteRenderer r in echoRenderers)
                if (r != null) r.color = new Color(r.color.r, r.color.g, r.color.b, alpha);
        }

        private static IEnumerator FadeGroup(CanvasGroup group, float from, float to, float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                group.alpha = Mathf.Lerp(from, to, t / seconds);
                yield return null;
            }
            group.alpha = to;
        }

        public void Leave()
        {
            if (_leaving) return;
            _leaving = true;
            // Saltar el epílogo también cuenta: el emblema no se pierde por pulsar OMITIR.
            EndingConditions.RecordEnding(_trueEnding);
            AudioManager.StopVoice();
            SceneFlow.Load(SceneNames.Credits, 2f, 1.2f);
        }
    }
}
