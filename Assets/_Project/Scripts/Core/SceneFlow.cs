using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace KeeperOfMemories.Core
{
    /// <summary>Nombres de las escenas y orden del juego (coincide con EditorBuildSettings).</summary>
    public static class SceneNames
    {
        public const string MainMenu = "MainMenu";
        public const string IntroStory = "IntroStory";
        /// <summary>Nivel 0 / Hub: la aldea donde despierta el Guardián (base segura con Herrero y Herbolaria).</summary>
        public const string Hub = "Village_Oakhaven";
        /// <summary>Nivel 1: el bosque gótico entre la aldea y el castillo (Árbol de los Susurros).</summary>
        public const string Forest = "Forest_WhisperingWoods";
        /// <summary>Nivel 2 en la estructura ampliada (Los Archivos Hundidos). Se conserva el nombre histórico.</summary>
        public const string Level1 = "Castle_Demo";
        public const string Level2 = "Level2_ClockworkScriptorium";
        public const string Level3 = "Level3_SanctumOfTheDevourer";
        public const string Epilogue = "Epilogue_WhisperingTree";
        public const string Credits = "Credits";

        public static readonly string[] Order =
            { MainMenu, IntroStory, Hub, Forest, Level1, Level2, Level3, Epilogue, Credits };

        /// <summary>
        /// La escena que sigue a <paramref name="current"/>; tras los créditos vuelve al menú. Salta las escenas
        /// que no están en Build Settings (p. ej., la Aldea y el Bosque antes de "Build Expanded World").
        /// </summary>
        public static string Next(string current)
        {
            int index = Array.IndexOf(Order, current);
            if (index < 0) return MainMenu;
            for (int i = index + 1; i < Order.Length; i++)
                if (IsInBuild(Order[i])) return Order[i];
            return MainMenu;
        }

        /// <summary>True si la escena se puede cargar (está registrada y activa en Build Settings).</summary>
        public static bool IsInBuild(string scene) => !string.IsNullOrEmpty(scene) && Application.CanStreamedLevelBeLoaded(scene);

        public static string LevelTitle(string scene)
        {
            switch (scene)
            {
                case Hub: return "0 · La Aldea de Oakhaven";
                case Forest: return "I · El Bosque de los Susurros";
                case Level1: return "II · Los Archivos Hundidos";
                case Level2: return "III · El Scriptorium de Engranajes";
                case Level3: return "IV · El Santuario del Devorador";
                case Epilogue: return "Epílogo · El Árbol de los Susurros";
                default: return string.Empty;
            }
        }
    }

    /// <summary>
    /// Transiciones entre escenas con fundido a negro. Se crea solo (persistente) la primera vez que se
    /// usa. Trabaja con tiempo no escalado: funciona aunque el juego esté en pausa o en hitstop.
    /// </summary>
    public class SceneFlow : MonoBehaviour
    {
        private static SceneFlow _instance;
        private CanvasGroup _group;
        private Image _image;

        public static bool IsTransitioning { get; private set; }
        /// <summary>Se emite con el nombre de la escena justo antes de empezar a cargarla.</summary>
        public static event Action<string> TransitionStarted;

        private static SceneFlow Instance
        {
            get
            {
                if (_instance != null) return _instance;
                var go = new GameObject("SceneFlow");
                DontDestroyOnLoad(go);
                _instance = go.AddComponent<SceneFlow>();
                _instance.BuildOverlay();
                return _instance;
            }
        }

        private void BuildOverlay()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;
            _group = gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            _group.interactable = false;

            var imageGo = new GameObject("Fade", typeof(RectTransform));
            imageGo.transform.SetParent(transform, false);
            var rect = (RectTransform)imageGo.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            _image = imageGo.AddComponent<Image>();
            _image.color = new Color(0.02f, 0.016f, 0.035f, 1f);
            _image.raycastTarget = true;
        }

        /// <summary>Carga una escena con fundido de salida y de entrada.</summary>
        public static void Load(string sceneName, float fadeOut = 0.7f, float fadeIn = 0.8f, Color? color = null)
        {
            if (IsTransitioning || string.IsNullOrEmpty(sceneName)) return;
            SceneFlow flow = Instance;
            flow._image.color = color ?? new Color(0.02f, 0.016f, 0.035f, 1f);
            flow.StartCoroutine(flow.LoadRoutine(sceneName, fadeOut, fadeIn));
        }

        /// <summary>Recarga la escena actual (tras morir).</summary>
        public static void ReloadCurrent(float fadeOut = 0.9f) => Load(SceneManager.GetActiveScene().name, fadeOut, 0.7f);

        public static void LoadNext() => Load(SceneNames.Next(SceneManager.GetActiveScene().name));

        /// <summary>Fundido de entrada al abrir una escena directamente (sin transición previa).</summary>
        public static void FadeInFromBlack(float duration = 0.8f)
        {
            if (IsTransitioning) return;
            SceneFlow flow = Instance;
            flow.StopAllCoroutines();
            flow.StartCoroutine(flow.Fade(1f, 0f, duration));
        }

        private IEnumerator LoadRoutine(string sceneName, float fadeOut, float fadeIn)
        {
            IsTransitioning = true;
            _group.blocksRaycasts = true;
            TransitionStarted?.Invoke(sceneName);
            yield return Fade(_group.alpha, 1f, fadeOut);

            AsyncOperation load = SceneManager.LoadSceneAsync(sceneName);
            if (load == null)
            {
                Debug.LogError($"[SceneFlow] La escena '{sceneName}' no está en Build Settings.");
                IsTransitioning = false;
                yield return Fade(1f, 0f, fadeIn);
                yield break;
            }
            while (!load.isDone) yield return null;
            // Un frame para que los Start() coloquen cámara y jugador antes de mostrar nada.
            yield return null;
            IsTransitioning = false;
            yield return Fade(1f, 0f, fadeIn);
        }

        private IEnumerator Fade(float from, float to, float duration)
        {
            _group.blocksRaycasts = to > 0.5f;
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                _group.alpha = Mathf.Lerp(from, to, t / duration);
                yield return null;
            }
            _group.alpha = to;
            _group.blocksRaycasts = to > 0.5f;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
            IsTransitioning = false;
            TransitionStarted = null;
        }
    }
}
