using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using KeeperOfMemories.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace KeeperOfMemories.EditorTools
{
    /// <summary>
    /// Capturas de comprobación de las escenas jugables (sin entrar en Play): coloca la cámara donde la pondría
    /// CameraFollow2D con el Guardián de pie en cada punto (desfase, límites de la escena y CameraZone) y mueve
    /// cada ParallaxLayer con la misma fórmula que usa en juego. No guarda las escenas.
    /// Batch: Unity.exe -batchmode -quit -projectPath . -executeMethod
    ///        KeeperOfMemories.EditorTools.KeeperOpenWorldPreview.BatchCapture -owOut &lt;carpeta&gt; -owTag &lt;prefijo&gt;
    /// </summary>
    public static class KeeperOpenWorldPreview
    {
        private const int Width = 1280;
        private const int Height = 720;
        private const float OrthoSize = 360f / 2f / 32f;

        /// <summary>(escena, x del Guardián, y del suelo bajo sus pies, nombre de la captura).</summary>
        private static readonly (string scene, float x, float ground, string label)[] Shots =
        {
            (SceneNames.Hub, -6f, 0f, "aldea_cabana"),
            (SceneNames.Hub, 22f, 0f, "aldea_herreria"),
            (SceneNames.Hub, 29.5f, 8.25f, "aldea_pasarela_alta"),
            (SceneNames.Hub, 60f, 0f, "aldea_puente"),
            (SceneNames.Forest, 6f, 0f, "bosque_entrada"),
            (SceneNames.Forest, 60f, 0f, "bosque_arbol"),
            (SceneNames.Forest, 25f, -14f, "bosque_cavernas"),
            (SceneNames.Forest, 100f, 0f, "bosque_tumbas"),
            (SceneNames.Forest, 146f, 0f, "bosque_arena"),
            (SceneNames.Level1, 5f, 0f, "castillo_vestibulo"),
            (SceneNames.Level1, 40f, 0f, "castillo_sello"),
            (SceneNames.Level1, 36f, 17f, "castillo_galeria"),
            (SceneNames.Level1, 80f, -14f, "castillo_cripta"),
            (SceneNames.Level2, 10f, 0f, "scriptorium_entrada"),
            (SceneNames.Level2, 45f, 0f, "scriptorium_salon"),
            (SceneNames.Level2, 90f, 8f, "scriptorium_galeria"),
            (SceneNames.Level2, 126f, 8f, "scriptorium_arena"),
            (SceneNames.Level3, 6f, 0f, "santuario_umbral"),
            (SceneNames.Level3, 25f, 0f, "santuario_nave"),
            (SceneNames.Level3, 14f, 6.5f, "santuario_plataforma"),
        };

        [MenuItem("Tools/Keeper of Memories/Capturas de comprobación (OpenWorld)", priority = 30)]
        public static void CaptureMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string dir = Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", "Temp", "OpenWorldCaptures");
            CaptureAll(dir, "captura");
            EditorUtility.RevealInFinder(dir);
        }

        public static void BatchCapture()
        {
            try
            {
                string[] args = Environment.GetCommandLineArgs();
                string dir = Arg(args, "-owOut") ?? Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", "Temp", "OpenWorldCaptures");
                CaptureAll(dir, Arg(args, "-owTag") ?? "captura");
                Debug.Log("[KeeperOpenWorldPreview] OK");
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        private static string Arg(string[] args, string name)
        {
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        private static void CaptureAll(string dir, string tag)
        {
            Directory.CreateDirectory(dir);
            foreach (IGrouping<string, (string scene, float x, float ground, string label)> group in Shots.GroupBy(s => s.scene))
            {
                Scene scene = EditorSceneManager.OpenScene($"Assets/_Project/Scenes/{group.Key}.unity", OpenSceneMode.Single);
                Camera camera = Camera.main;
                if (camera == null)
                {
                    Debug.LogWarning($"[KeeperOpenWorldPreview] {group.Key}: sin Main Camera.");
                    continue;
                }
                foreach ((string _, float x, float ground, string label) in group)
                    Capture(scene, camera, x, ground, Path.Combine(dir, $"{tag}_{label}.png"));
            }
        }

        private static void Capture(Scene scene, Camera camera, float x, float ground, string file)
        {
            Vector3 originalCamera = camera.transform.position;
            float originalSize = camera.orthographicSize;
            var pixelPerfect = camera.GetComponent<PixelPerfectCamera>();
            bool pixelPerfectWasEnabled = pixelPerfect != null && pixelPerfect.enabled;
            var layers = new List<(ParallaxLayer layer, Vector3 position)>();
            RenderTexture rt = null;
            try
            {
                // Cámara: como CameraFollow2D con el Guardián de pie y quieto (sin adelanto).
                var follow = camera.GetComponent<CameraFollow2D>();
                Vector2 offset = new Vector2(0f, 1.5f);
                Rect bounds = default;
                if (follow != null)
                {
                    var so = new SerializedObject(follow);
                    offset = so.FindProperty("offset").vector2Value;
                    bounds = so.FindProperty("bounds").rectValue;
                }
                var feet = new Vector2(x, ground + 1f);
                CameraZone zone = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<CameraZone>(true))
                    .Where(z => z.GetComponent<BoxCollider2D>().bounds.Contains(new Vector3(feet.x, feet.y, z.transform.position.z)))
                    .OrderByDescending(z => z.Priority).FirstOrDefault();
                if (zone != null) bounds = zone.CameraBounds;
                var position = new Vector3(x + offset.x, ground + offset.y, originalCamera.z);
                if (bounds.width > 0f)
                {
                    position.x = Mathf.Clamp(position.x, bounds.xMin, bounds.xMax);
                    position.y = Mathf.Clamp(position.y, bounds.yMin, bounds.yMax);
                }

                // Parallax: misma fórmula que ParallaxLayer.LateUpdate.
                foreach (ParallaxLayer layer in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<ParallaxLayer>(true)))
                {
                    var so = new SerializedObject(layer);
                    Vector2 factor = so.FindProperty("factor").vector2Value;
                    SerializedProperty useReference = so.FindProperty("useReferenceCamera");
                    Vector2 cameraStart = useReference != null && useReference.boolValue
                        ? so.FindProperty("referenceCameraPosition").vector2Value
                        : (Vector2)originalCamera;
                    Vector3 start = layer.transform.position;
                    layers.Add((layer, start));
                    layer.transform.position = new Vector3(start.x + (position.x - cameraStart.x) * factor.x,
                                                           start.y + (position.y - cameraStart.y) * factor.y, start.z);
                }

                if (pixelPerfect != null) pixelPerfect.enabled = false;
                camera.orthographicSize = OrthoSize;
                camera.transform.position = position;
                rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
                camera.targetTexture = rt;
                camera.Render();

                RenderTexture.active = rt;
                var texture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
                texture.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                texture.Apply();
                File.WriteAllBytes(file, texture.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(texture);
                Debug.Log($"[KeeperOpenWorldPreview] {file} (cámara {position.x:0.0}, {position.y:0.0}{(zone != null ? ", zona " + zone.name : string.Empty)})");
            }
            finally
            {
                RenderTexture.active = null;
                camera.targetTexture = null;
                if (rt != null) UnityEngine.Object.DestroyImmediate(rt);
                foreach ((ParallaxLayer layer, Vector3 start) in layers) layer.transform.position = start;
                camera.transform.position = originalCamera;
                camera.orthographicSize = originalSize;
                if (pixelPerfect != null) pixelPerfect.enabled = pixelPerfectWasEnabled;
            }
        }
    }
}
