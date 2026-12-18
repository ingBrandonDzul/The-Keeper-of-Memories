using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using KeeperOfMemories.Core;
using KeeperOfMemories.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace KeeperOfMemories.EditorTools
{
    /// <summary>
    /// Prueba en Play de la Fase 1 de OpenWorld (cámara, zonas y parallax), pensada para batch mode:
    /// Unity.exe -batchmode -projectPath . -executeMethod KeeperOfMemories.EditorTools.KeeperOpenWorldPlayTest.BatchRun
    ///          -owOut &lt;carpeta&gt;   (SIN -quit: la prueba cierra el editor con 0 si todo pasa y 1 si algo falla)
    /// Recorre el Bosque y el Santuario moviendo al Guardián y comprueba la cámara real (CameraFollow2D), las
    /// CameraZone de la arena y la fórmula de ParallaxLayer; guarda capturas y un informe en la carpeta.
    /// Requiere que el proyecto use Enter Play Mode sin recarga de dominio (ProjectSettings › Editor).
    /// </summary>
    public static class KeeperOpenWorldPlayTest
    {
        private const float Timeout = 240f;

        private static readonly List<string> Report = new List<string>();
        private static readonly List<(string name, Func<IEnumerable<float>> run)> Steps = new List<(string, Func<IEnumerable<float>>)>();
        private static IEnumerator<float> _current;
        private static int _stepIndex;
        private static float _waitUntil;
        private static float _startedAt;
        private static int _failures;
        private static int _exceptions;
        private static string _outDir;
        private static SceneAsset _previousStartScene;

        public static void BatchRun()
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-owOut");
            _outDir = i >= 0 && i + 1 < args.Length ? args[i + 1] : Path.Combine("Temp", "OpenWorldPlayTest");
            Directory.CreateDirectory(_outDir);

            Report.Clear();
            Steps.Clear();
            Steps.Add(("Bosque: cámara en el suelo", ForestGround));
            Steps.Add(("Bosque: caída con adelanto", ForestFall));
            Steps.Add(("Bosque: zona de la arena", ForestArena));
            Steps.Add(("Bosque: salir de la zona", ForestLeaveArena));
            Steps.Add(("Bosque: fórmula del parallax", ForestParallax));
            Steps.Add(("Santuario: límites nuevos", SanctumBounds));
            _stepIndex = -1;
            _current = null;
            _failures = 0;
            _exceptions = 0;

            // Sin esto, una recompilación a mitad de Play recarga el dominio: el jugador pierde sus referencias
            // (NullReferenceException en FixedUpdate) y la propia prueba pierde su estado.
            EditorApplication.LockReloadAssemblies();
            Application.logMessageReceived += OnLog;
            _previousStartScene = EditorSceneManager.playModeStartScene;
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>($"Assets/_Project/Scenes/{SceneNames.Forest}.unity");
            _startedAt = (float)EditorApplication.timeSinceStartup;
            _waitUntil = _startedAt + 3f; // deja arrancar la escena
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        private static void OnLog(string message, string stack, LogType type)
        {
            if (type != LogType.Exception) return;
            _exceptions++;
            Report.Add($"  EXCEPCIÓN: {message.Split('\n')[0]}");
        }

        private static void Tick()
        {
            float now = (float)EditorApplication.timeSinceStartup;
            if (now - _startedAt > Timeout)
            {
                Report.Add("TIEMPO AGOTADO");
                _failures++;
                Finish();
                return;
            }
            if (!EditorApplication.isPlaying || now < _waitUntil) return;

            try
            {
                while (_current == null || !_current.MoveNext())
                {
                    _stepIndex++;
                    if (_stepIndex >= Steps.Count)
                    {
                        Finish();
                        return;
                    }
                    Report.Add($"== {Steps[_stepIndex].name}");
                    _current = Steps[_stepIndex].run().GetEnumerator();
                }
                _waitUntil = now + _current.Current;
            }
            catch (Exception e)
            {
                Report.Add($"  FALLO (excepción en la prueba): {e.Message}");
                _failures++;
                _current = null;
            }
        }

        private static void Finish()
        {
            EditorApplication.update -= Tick;
            Application.logMessageReceived -= OnLog;
            EditorApplication.UnlockReloadAssemblies();
            EditorSceneManager.playModeStartScene = _previousStartScene;
            Report.Add(string.Empty);
            Report.Add($"Resultado: {(_failures == 0 && _exceptions == 0 ? "OK" : "CON FALLOS")} · fallos {_failures} · excepciones {_exceptions}");
            File.WriteAllLines(Path.Combine(_outDir, "informe_play.txt"), Report);
            foreach (string line in Report) Debug.Log("[OpenWorldPlayTest] " + line);
            int code = _failures == 0 && _exceptions == 0 ? 0 : 1;
            if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
            EditorApplication.delayCall += () => EditorApplication.Exit(code);
        }

        #region Pasos (cada yield = segundos de espera en tiempo real)

        private static IEnumerable<float> ForestGround()
        {
            Teleport(new Vector2(6f, 0.1f));
            yield return 2f;
            Camera camera = Camera.main;
            Transform player = Player.transform;
            float dy = camera.transform.position.y - player.position.y;
            Check("desfase vertical ≈ 2,5 (el suelo baja en pantalla)", Mathf.Abs(dy - 2.5f) < 0.35f, $"cámara − jugador = {dy:0.00}");
            Shot("play_bosque_suelo");
        }

        private static IEnumerable<float> ForestFall()
        {
            // Desde la copa del Árbol de los Susurros cae al suelo: ~11 u de caída.
            Teleport(new Vector2(70f, 12f));
            yield return 0.05f;
            float minGap = float.MaxValue;
            bool sawFastFall = false;
            for (int i = 0; i < 40; i++)
            {
                PlayerController player = Player;
                if (player.Body.linearVelocity.y < -7f)
                {
                    sawFastFall = true;
                    minGap = Mathf.Min(minGap, Camera.main.transform.position.y - player.transform.position.y);
                }
                yield return 0.025f;
            }
            Check("cae a más de 7 u/s", sawFastFall, null);
            Check("la cámara baja por delante al caer (cámara − jugador < 1,5)", sawFastFall && minGap < 1.5f, $"mínimo {minGap:0.00} (2,5 sin adelanto)");
        }

        private static IEnumerable<float> ForestArena()
        {
            Teleport(new Vector2(146f, 0.1f));
            yield return 2.5f;
            Vector3 c = Camera.main.transform.position;
            Check("la cámara queda dentro de la zona de la arena (x 143–149, y 4–6,5)",
                  c.x >= 142.8f && c.x <= 149.2f && c.y >= 3.8f && c.y <= 6.7f, $"cámara ({c.x:0.00}, {c.y:0.00})");
            Check("la zona está activa en CameraFollow2D", CameraFollow2D.Active != null, null);
            Shot("play_bosque_arena");
        }

        private static IEnumerable<float> ForestLeaveArena()
        {
            Teleport(new Vector2(60f, 0.1f));
            yield return 2.5f;
            Vector3 c = Camera.main.transform.position;
            Vector3 p = Player.transform.position;
            // La cámara se adelanta 2,5 u hacia la última dirección de movimiento (puede ser izquierda tras un empujón).
            Check("al salir vuelve a los límites de la escena (sigue al jugador)",
                  Mathf.Abs(c.x - p.x) <= 2.5f + 0.75f && Mathf.Abs(c.y - (p.y + 2.5f)) < 0.75f,
                  $"cámara ({c.x:0.00}, {c.y:0.00}) · jugador ({p.x:0.00}, {p.y:0.00})");
            Shot("play_bosque_arbol");
        }

        private static IEnumerable<float> ForestParallax()
        {
            Transform root = SceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(g => g.name == "--- OpenWorld ---")?.transform;
            Check("existe --- OpenWorld --- en la escena", root != null, null);
            if (root == null) yield break;
            ParallaxLayer[] layers = root.GetComponentsInChildren<ParallaxLayer>();
            Check("hay capas de parallax nuevas", layers.Length > 20, $"{layers.Length} piezas");
            yield return 0.1f;

            Vector3 cam = Camera.main.transform.position;
            int bad = 0;
            float worst = 0f;
            foreach (ParallaxLayer layer in layers)
            {
                var so = new SerializedObject(layer);
                Vector2 factor = so.FindProperty("factor").vector2Value;
                Vector2 reference = so.FindProperty("referenceCameraPosition").vector2Value;
                Vector3 start = (Vector3)typeof(ParallaxLayer)
                    .GetField("_startPosition", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                    .GetValue(layer);
                var expected = new Vector2(start.x + (cam.x - reference.x) * factor.x, start.y + (cam.y - reference.y) * factor.y);
                float error = Vector2.Distance(expected, layer.transform.position);
                worst = Mathf.Max(worst, error);
                if (error > 0.05f) bad++;
            }
            Check("cada capa está donde dice su fórmula (error < 0,05 u)", bad == 0, $"peor error {worst:0.000} u, {bad} fuera");
        }

        private static IEnumerable<float> SanctumBounds()
        {
            SceneManager.LoadScene(SceneNames.Level3);
            yield return 3f;
            Teleport(new Vector2(14f, 7.2f)); // sobre la plataforma móvil
            yield return 0.6f;
            Vector3 c = Camera.main.transform.position;
            Check("en el Santuario la cámara sube un poco con el salto (5,2 ≤ y ≤ 6,2)", c.y >= 5.15f && c.y <= 6.25f, $"cámara y = {c.y:0.00}");
            Shot("play_santuario");
        }

        #endregion

        #region Utilidades

        private static PlayerController Player
        {
            get
            {
                PlayerController player = Object.FindAnyObjectByType<PlayerController>();
                if (player == null) throw new InvalidOperationException("No hay jugador en la escena.");
                return player;
            }
        }

        private static void Teleport(Vector2 position)
        {
            PlayerController player = Player;
            player.Body.linearVelocity = Vector2.zero;
            player.Body.position = position;
            player.transform.position = position;
        }

        private static void Check(string what, bool ok, string detail)
        {
            if (!ok) _failures++;
            Report.Add($"  {(ok ? "OK   " : "FALLA")} {what}{(string.IsNullOrEmpty(detail) ? string.Empty : $" — {detail}")}");
        }

        private static void Shot(string name)
        {
            Camera camera = Camera.main;
            var rt = new RenderTexture(1280, 720, 24);
            RenderTexture previous = camera.targetTexture;
            camera.targetTexture = rt;
            camera.Render();
            camera.targetTexture = previous;
            RenderTexture.active = rt;
            var texture = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            texture.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(_outDir, name + ".png"), texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            Object.DestroyImmediate(rt);
        }

        #endregion
    }
}
