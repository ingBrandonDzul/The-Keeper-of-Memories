using System;
using System.Collections.Generic;
using System.Linq;
using KeeperOfMemories.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace KeeperOfMemories.EditorTools
{
    /// <summary>
    /// Expansión OpenWorld · Fase 1: cámara, zonas de cámara y parallax de 4 capas.
    ///
    /// Sigue el patrón de ExpandCastleLabyrinth: reabre las escenas jugables ya construidas y les AÑADE cosas bajo
    /// un raíz propio (<see cref="OpenWorldRootName"/>) que se borra y se vuelve a crear en cada pasada. No toca la
    /// geometría ni los IDs de guardado. La llaman Build Full Game Setup y Build Expanded World al final de las
    /// escenas jugables, y tiene su propio menú para repetir solo esta pasada.
    ///
    ///  · Cámara: más aire sobre el Guardián (desfase 2,5), adelanto horizontal de 2,5 u y mirada vertical.
    ///  · Zonas de cámara (<see cref="CameraZone"/>) que encuadran las arenas de los jefes de zona.
    ///  · Parallax: la capa lejana (0,9) ya existe; se añaden la media (0,6), la cercana (0,3) y un primer plano
    ///    (−0,25). Regla: ninguna capa de fondo enseña un borde horizontal que pueda leerse como suelo.
    ///      - Exteriores (Aldea, Bosque): siluetas casi pegadas a la pantalla en vertical (factor Y 0,65–0,9), con la
    ///        base hundida bajo el borde inferior lo justo para no asomar ni con la cámara en su punto más bajo.
    ///      - Interiores (castillo): torres de estanterías y pilares que cruzan toda la vista (nunca se les ve la
    ///        base), así que pueden tener parallax vertical; los engranajes del Scriptorium flotan.
    ///      - Primer plano: casi negro, translúcido, sin luz y pegado al borde de la pantalla; asoma 1–1,9 u y la
    ///        línea del suelo está a 3,1 u del borde, así que nunca tapa por dónde se camina.
    /// </summary>
    public static partial class KeeperGameBuilder
    {
        private const string OpenWorldRootName = "--- OpenWorld ---";
        /// <summary>Media vista de la cámara pixel perfect (640×360 a 32 PPU): 10 × 5,625 u.</summary>
        private const float OwViewHalfWidth = 640f / 2f / WorldPpu;
        private const float OwViewHalfHeight = 360f / 2f / WorldPpu;
        /// <summary>Altura de la cámara sobre el Guardián (CameraFollow2D.offset.y).</summary>
        private const float OwCameraOffsetY = 2.5f;

        // Factor de parallax por eje (1 = pegado a la cámara, 0 = fijo en el mundo, negativo = delante del juego).
        // Exteriores: en vertical casi pegadas a la cámara (la base se hunde lo justo para no asomar nunca, ver
        // OwRow). Interiores: las torres cruzan toda la vista, así que pueden quedarse más atrás en vertical.
        private static readonly Vector2 OwMidInterior = new Vector2(0.6f, 0.8f);
        private static readonly Vector2 OwNearInterior = new Vector2(0.3f, 0.6f);
        private static readonly Vector2 OwForegroundFactor = new Vector2(-0.25f, 1f);

        // Separación media EN PANTALLA entre siluetas de cada capa (u).
        private const float OwMidSpacing = 5f;
        private const float OwNearSpacing = 8f;
        private const float OwForegroundSpacing = 8.5f;
        private const float OwForegroundTopSpacing = 7f;

        // Cuánto asoman las siluetas de primer plano desde el borde de la pantalla (u).
        private static readonly Vector2 OwForegroundPeek = new Vector2(1f, 1.9f);
        private static readonly Vector2 OwForegroundTopPeek = new Vector2(0.9f, 1.7f);
        /// <summary>
        /// Las siluetas de exterior empiezan al menos esta distancia por debajo del borde inferior de la pantalla; con
        /// factor Y &lt; 1 se hunden además lo que sube la capa cuando la cámara baja a su punto más bajo.
        /// </summary>
        private const float OwGroundSink = 0.5f;

        /// <summary>Cómo se apoya una silueta de las capas media y cercana.</summary>
        private enum OwPieceKind
        {
            /// <summary>Exterior: base bajo el borde inferior de la pantalla (capa con factor Y = 1).</summary>
            Ground,
            /// <summary>Interior: el sprite se repite en vertical y cruza toda la vista (estanterías, pilares).</summary>
            Tower,
            /// <summary>Suspendida a una altura de la vista (engranajes).</summary>
            Floating,
        }

        private enum OwRowKind
        {
            Background,
            /// <summary>Primer plano que asoma desde el borde inferior de la pantalla.</summary>
            ForegroundBottom,
            /// <summary>Primer plano que cuelga desde el borde superior (follaje volteado).</summary>
            ForegroundTop,
        }

        /// <summary>Una silueta posible de una capa.</summary>
        private readonly struct OwPiece
        {
            public readonly Sprite Sprite;
            public readonly OwPieceKind Kind;
            public readonly float MinScale;
            public readonly float MaxScale;
            /// <summary>Floating: altura sobre el centro de la vista de referencia (u).</summary>
            public readonly float MinLift;
            public readonly float MaxLift;
            public readonly bool Rotate;

            public OwPiece(Sprite sprite, OwPieceKind kind, float minScale, float maxScale, float minLift, float maxLift, bool rotate)
            {
                Sprite = sprite;
                Kind = kind;
                MinScale = minScale;
                MaxScale = maxScale;
                MinLift = minLift;
                MaxLift = maxLift;
                Rotate = rotate;
            }
        }

        /// <summary>Colores de una escena. Las siluetas usan el material sin luz: el tinte es el color final.</summary>
        private struct OwPalette
        {
            public Color MidTint;
            public Color NearTint;
            public Color Foreground;
        }

        #region Entradas

        [MenuItem("Tools/Keeper of Memories/OpenWorld: cámara y parallax (solo esta pasada)", priority = 3)]
        public static void BuildOpenWorldMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildOpenWorld();
            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene(ScenePath(SceneNames.Hub), OpenSceneMode.Single);
            EditorUtility.DisplayDialog("The Keeper of Memories",
                "OpenWorld aplicado: cámara, zonas de cámara y parallax de 4 capas en la Aldea, el Bosque y los tres niveles del castillo.",
                "OK");
        }

        /// <summary>Batch mode: solo la pasada OpenWorld (las escenas tienen que existir).</summary>
        public static void BatchBuildOpenWorld()
        {
            try
            {
                BuildOpenWorld();
                AssetDatabase.SaveAssets();
                Debug.Log("[KeeperGameBuilder] OK");
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        /// <summary>Aplica la Fase 1 a las cinco escenas jugables. Idempotente: se puede repetir.</summary>
        private static void BuildOpenWorld()
        {
            OpenWorldVillage();
            OpenWorldForest();
            OpenWorldCastle();
            OpenWorldScriptorium();
            OpenWorldSanctum();
        }

        #endregion

        #region Escenas

        // Escala de las siluetas de exterior: la base queda 6,1 u bajo el centro de la cámara de referencia y el
        // suelo a 2,5 u, así que asoman (alto × escala − 3,6) u sobre la línea del suelo.

        private static void OpenWorldVillage()
        {
            if (!OwOpen(SceneNames.Hub, out Scene scene, out Transform root, out CameraFollow2D follow)) return;
            Dictionary<string, Sprite> village = SetTiles(VillageArt, "env_village");
            Dictionary<string, Sprite> forest = SetTiles(ForestArt, "env_forest");
            Rect range = OwCameraRange(follow, new Rect(-12.5f, -2.5f, 84.5f, 15f));
            var palette = new OwPalette
            {
                MidTint = PixelArtVisuals.Hex("#7A6E98"),
                NearTint = PixelArtVisuals.Hex("#5A4E76"),
                Foreground = OwAlpha(PixelArtVisuals.Hex("#0C0A12"), 0.92f),
            };
            // Media: caserones lejanos. Cercana: tejados de una calle más baja que asoman sobre la línea del suelo.
            ParallaxStack(root, OwReference(0f), range, 101, palette, new Vector2(0.6f, 0.8f), new Vector2(0.3f, 0.65f),
                mid: new[]
                {
                    OwGround(village, "cabin_large", 1.7f, 1.9f), OwGround(village, "cabin_small", 2f, 2.2f),
                    OwGround(village, "cabin_ruined", 2f, 2.2f),
                },
                near: new[] { OwGround(village, "cabin_small", 1.5f, 1.7f), OwGround(village, "cabin_ruined", 1.5f, 1.7f) },
                foreground: new[]
                {
                    OwGround(forest, "bush", 1.6f, 2.2f), OwGround(village, "fence", 1.5f, 1.8f), OwGround(forest, "foliage_dark", 1f, 1.3f),
                });
            OwSave(scene, SceneNames.Hub);
        }

        private static void OpenWorldForest()
        {
            if (!OwOpen(SceneNames.Forest, out Scene scene, out Transform root, out CameraFollow2D follow)) return;
            Dictionary<string, Sprite> forest = SetTiles(ForestArt, "env_forest");
            Rect range = OwCameraRange(follow, new Rect(-12.5f, -12.5f, 170.5f, 30f));
            var palette = new OwPalette
            {
                MidTint = PixelArtVisuals.Hex("#6F86B0"),
                NearTint = PixelArtVisuals.Hex("#3D4E70"),
                Foreground = OwAlpha(PixelArtVisuals.Hex("#04080B"), 0.92f),
            };
            ParallaxStack(root, OwReference(0f), range, 202, palette, new Vector2(0.6f, 0.9f), new Vector2(0.3f, 0.85f),
                mid: new[]
                {
                    OwGround(forest, "trunk_ancient", 1.6f, 1.8f), OwGround(forest, "trunk_ancient", 1.6f, 1.8f),
                    OwGround(forest, "root_arch", 2.3f, 2.5f),
                },
                near: new[] { OwGround(forest, "trunk_ancient", 1.7f, 2f), OwGround(forest, "root_arch", 2.4f, 2.6f) },
                foreground: new[]
                {
                    OwGround(forest, "bush", 1.8f, 2.4f), OwGround(forest, "foliage_dark", 1.1f, 1.4f),
                    OwGround(forest, "mushrooms", 1.8f, 2.2f), OwGround(forest, "gravestone", 1.6f, 2f),
                },
                foregroundTop: new[] { OwGround(forest, "foliage_dark", 1.2f, 1.7f) });

            // Arena del Guardián de las Raíces (x 133–159, suelo 0, techo 14): encuadre fijo con más aire arriba.
            OwZone(root, "Arena_RootWarden", new Rect(133f, 0f, 26f, 14f), new Rect(143f, 4f, 6f, 2.5f));
            OwSave(scene, SceneNames.Forest);
        }

        private static void OpenWorldCastle()
        {
            if (!OwOpen(SceneNames.Level1, out Scene scene, out Transform root, out CameraFollow2D follow)) return;
            Dictionary<string, Sprite> castle = Tiles();
            Rect range = OwCameraRange(follow, new Rect(-0.5f, -12.5f, 93f, 35f));
            var palette = new OwPalette
            {
                MidTint = PixelArtVisuals.Hex("#4E4870"),
                NearTint = PixelArtVisuals.Hex("#2A2440"),
                Foreground = OwAlpha(PixelArtVisuals.Hex("#07050C"), 0.92f),
            };
            ParallaxStack(root, OwReference(0f), range, 303, palette, OwMidInterior, OwNearInterior,
                mid: new[] { OwTower(castle, "bookshelf", 1f), OwTower(castle, "column_shaft", 2f) },
                near: new[] { OwTower(castle, "bookshelf", 1.3f), OwTower(castle, "column_shaft", 2.6f) },
                foreground: new[]
                {
                    OwGround(castle, "bookshelf", 0.9f, 1.1f), OwGround(castle, "candelabra", 1.6f, 2f),
                    OwGround(castle, "column_capital", 2f, 2.4f),
                });
            OwSave(scene, SceneNames.Level1);
        }

        private static void OpenWorldScriptorium()
        {
            if (!OwOpen(SceneNames.Level2, out Scene scene, out Transform root, out CameraFollow2D follow)) return;
            Dictionary<string, Sprite> castle = Tiles();
            Sprite gearLarge = SheetFrame("env_clockwork_gear_large", "idle");
            Sprite gearSmall = SheetFrame("env_clockwork_gear_small", "idle");
            Rect range = OwCameraRange(follow, new Rect(-0.5f, -3f, 138f, 22f));
            var palette = new OwPalette
            {
                MidTint = PixelArtVisuals.Hex("#9A8466"),
                NearTint = PixelArtVisuals.Hex("#5E4C3A"),
                Foreground = OwAlpha(PixelArtVisuals.Hex("#0B0705"), 0.92f),
            };
            ParallaxStack(root, OwReference(0f), range, 404, palette, OwMidInterior, OwNearInterior,
                mid: new[]
                {
                    new OwPiece(gearLarge, OwPieceKind.Floating, 0.6f, 0.9f, -1f, 4f, true),
                    OwTower(castle, "bookshelf", 1f), OwTower(castle, "column_shaft", 2f),
                },
                near: new[]
                {
                    new OwPiece(gearSmall, OwPieceKind.Floating, 1.2f, 1.6f, -1f, 3f, true), OwTower(castle, "column_shaft", 2.6f),
                },
                foreground: new[]
                {
                    new OwPiece(gearLarge, OwPieceKind.Ground, 0.5f, 0.7f, 0f, 0f, true),
                    new OwPiece(gearSmall, OwPieceKind.Ground, 1.4f, 1.8f, 0f, 0f, true),
                    OwGround(castle, "candelabra", 1.8f, 2f),
                });

            // Sala del Juramento (x 113–139, suelo 8, techo 22): encuadre fijo del Autómata Perjuro.
            OwZone(root, "Arena_Oathbreaker", new Rect(113f, 8f, 26f, 14f), new Rect(123f, 12f, 5f, 2.5f));
            OwSave(scene, SceneNames.Level2);
        }

        private static void OpenWorldSanctum()
        {
            if (!OwOpen(SceneNames.Level3, out Scene scene, out Transform root, out CameraFollow2D follow)) return;
            Dictionary<string, Sprite> castle = Tiles();
            // Antes la cámara tenía 0 de alto (fija en y 5,2): al saltar desde la plataforma móvil (y 6,5) el
            // Guardián se salía por arriba. Ahora puede subir 1 u: el suelo (y 0) sigue a la vista casi entero.
            var bounds = new Rect(1f, 5.2f, 31f, 1f);
            Set(follow, "bounds", bounds);
            var palette = new OwPalette
            {
                MidTint = PixelArtVisuals.Hex("#5A3E66"),
                NearTint = PixelArtVisuals.Hex("#2E1C36"),
            };
            // Sin primer plano: en la arena el suelo queda pegado al borde inferior de la pantalla y una silueta
            // taparía los pies del Guardián y del Devorador.
            ParallaxStack(root, new Vector2(0f, bounds.yMin), bounds, 505, palette, OwMidInterior, OwNearInterior,
                mid: new[] { OwTower(castle, "bookshelf", 1.1f), OwTower(castle, "column_shaft", 2.2f) },
                near: new[] { OwTower(castle, "column_shaft", 2.8f) },
                foreground: null);
            OwSave(scene, SceneNames.Level3);
        }

        #endregion

        #region Escena: abrir, cámara y guardar

        /// <summary>Abre la escena, borra la pasada anterior y ajusta la cámara. False si la escena no existe.</summary>
        private static bool OwOpen(string sceneName, out Scene scene, out Transform root, out CameraFollow2D follow)
        {
            scene = default;
            root = null;
            follow = null;
            string path = ScenePath(sceneName);
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null)
            {
                Debug.LogWarning($"[KeeperGameBuilder] {sceneName} no existe: ejecuta Build Full Game Setup primero.");
                return false;
            }
            scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            Log($"{sceneName}: OpenWorld (cámara, zonas y parallax)");

            foreach (GameObject old in scene.GetRootGameObjects().Where(g => g.name == OpenWorldRootName).ToArray())
                Object.DestroyImmediate(old);
            root = new GameObject(OpenWorldRootName).transform;

            Camera camera = Camera.main;
            follow = camera != null ? camera.GetComponent<CameraFollow2D>() : null;
            if (follow == null)
            {
                Debug.LogWarning($"[KeeperGameBuilder] {sceneName}: no hay Main Camera con CameraFollow2D; solo se añade el parallax.");
                return true;
            }
            OwTuneCamera(follow);
            return true;
        }

        private static void OwSave(Scene scene, string sceneName) => SaveScene(scene, sceneName);

        /// <summary>Los valores de la cámara se escriben siempre: no dependen de cuándo se creó el componente.</summary>
        private static void OwTuneCamera(CameraFollow2D follow)
        {
            Set(follow, "offset", new Vector2(0f, OwCameraOffsetY));
            Set(follow, "lookAhead", 2.5f);
            Set(follow, "lookAheadSmoothTime", 0.35f);
            Set(follow, "verticalDeadZone", 1.25f);
            Set(follow, "fallLookAhead", 2.5f);
            Set(follow, "fallLookSpeed", 7f);
            Set(follow, "lookUpDistance", 2.5f);
            Set(follow, "lookDownDistance", 3.5f);
            Set(follow, "lookHoldDelay", 0.35f);
            Set(follow, "verticalLookSmoothTime", 0.3f);
            Set(follow, "boundsBlendSpeed", 5f);
        }

        /// <summary>Límites del centro de la cámara de la escena (para repartir las siluetas por donde se mira).</summary>
        private static Rect OwCameraRange(CameraFollow2D follow, Rect fallback)
        {
            if (follow == null) return fallback;
            Rect bounds = new SerializedObject(follow).FindProperty("bounds").rectValue;
            return bounds.width > 0f ? bounds : fallback;
        }

        /// <summary>Posición de cámara de referencia: con el Guardián de pie en el suelo <paramref name="groundY"/>.</summary>
        private static Vector2 OwReference(float groundY) => new Vector2(0f, groundY + OwCameraOffsetY);

        private static Color OwAlpha(Color color, float alpha) => new Color(color.r, color.g, color.b, alpha);

        private static OwPiece OwGround(Dictionary<string, Sprite> set, string key, float minScale, float maxScale) =>
            new OwPiece(OwSprite(set, key), OwPieceKind.Ground, minScale, maxScale, 0f, 0f, false);

        private static OwPiece OwTower(Dictionary<string, Sprite> set, string key, float scale) =>
            new OwPiece(OwSprite(set, key), OwPieceKind.Tower, scale, scale, 0f, 0f, false);

        private static Sprite OwSprite(Dictionary<string, Sprite> set, string key)
        {
            Sprite sprite = set.GetValueOrDefault(key);
            if (sprite == null) Debug.LogWarning($"[KeeperGameBuilder] OpenWorld: falta el sprite '{key}'.");
            return sprite;
        }

        #endregion

        #region Zonas de cámara

        /// <summary>Zona de cámara: trigger en Ignore Raycast (como las salas del mapa) con sus límites propios.</summary>
        private static CameraZone OwZone(Transform root, string name, Rect trigger, Rect cameraBounds, int priority = 0)
        {
            Transform parent = root.Find("Camera Zones");
            if (parent == null)
            {
                parent = new GameObject("Camera Zones").transform;
                parent.SetParent(root, false);
            }
            var go = new GameObject($"CameraZone_{name}") { layer = 2 };
            go.transform.SetParent(parent, false);
            go.transform.position = trigger.center;
            var box = go.AddComponent<BoxCollider2D>();
            box.isTrigger = true;
            box.size = trigger.size;
            var zone = go.AddComponent<CameraZone>();
            Set(zone, "cameraBounds", cameraBounds);
            Set(zone, "priority", priority);
            return zone;
        }

        #endregion

        #region Parallax de 4 capas

        /// <summary>
        /// Capas media y cercana y primer plano, por encima de la capa lejana que ya tiene la escena. Orden en la capa
        /// Background: lejana 0–2 · media 4 · cercana 7. El primer plano va en la capa Foreground (por delante del
        /// jugador y de los efectos).
        /// </summary>
        private static void ParallaxStack(Transform root, Vector2 reference, Rect range, int seed, OwPalette palette,
                                          Vector2 midFactor, Vector2 nearFactor,
                                          OwPiece[] mid, OwPiece[] near, OwPiece[] foreground, OwPiece[] foregroundTop = null)
        {
            var rng = new Random(seed); // semilla fija: cada build reparte las siluetas igual
            var parallax = new GameObject("Parallax (4 capas)").transform;
            parallax.SetParent(root, false);

            OwRow(parallax, $"Mid ({midFactor.x:0.0#})", OwRowKind.Background, mid, midFactor, reference, range, OwMidSpacing,
                  palette.MidTint, "Background", 4, rng);
            OwRow(parallax, $"Near ({nearFactor.x:0.0#})", OwRowKind.Background, near, nearFactor, reference, range, OwNearSpacing,
                  palette.NearTint, "Background", 7, rng);
            if (foreground != null)
                OwRow(parallax, "Foreground_Bottom (-0,25)", OwRowKind.ForegroundBottom, foreground, OwForegroundFactor, reference, range,
                      OwForegroundSpacing, palette.Foreground, "Foreground", 0, rng);
            if (foregroundTop != null)
                OwRow(parallax, "Foreground_Top (-0,25)", OwRowKind.ForegroundTop, foregroundTop, OwForegroundFactor, reference, range,
                      OwForegroundTopSpacing, palette.Foreground, "Foreground", 1, rng);
        }

        /// <summary>
        /// Una fila de siluetas repartidas por todo el recorrido de la cámara. Cada pieza se coloca para verse en
        /// (x, y) cuando la cámara está centrada en x a la altura de referencia: con ParallaxLayer en modo
        /// referencia, su posición de diseño es x − (x − ref.x)·f. Como cada pieza recorre la pantalla a (1 − f)
        /// de la velocidad de la cámara, la separación de diseño es la de pantalla dividida entre (1 − f).
        /// </summary>
        private static void OwRow(Transform parent, string name, OwRowKind kind, OwPiece[] pieces, Vector2 factor, Vector2 reference,
                                  Rect range, float spacing, Color tint, string sortingLayer, int order, Random rng)
        {
            OwPiece[] valid = (pieces ?? Array.Empty<OwPiece>()).Where(p => p.Sprite != null).ToArray();
            if (valid.Length == 0) return;
            var row = new GameObject(name).transform;
            row.SetParent(parent, false);

            float compression = 1f - factor.x;
            float step = spacing / compression;
            float reach = OwViewHalfWidth / compression + 4f;
            float screenBottom = reference.y - OwViewHalfHeight;
            float screenTop = reference.y + OwViewHalfHeight;
            // Cuando la cámara baja a su punto más bajo, una capa con factor Y < 1 sube respecto a la pantalla.
            float groundSink = OwGroundSink + (1f - factor.y) * Mathf.Max(0f, reference.y - range.yMin);
            int index = 0;
            for (float x = range.xMin - reach + step * Next(rng); x <= range.xMax + reach; x += step * Mathf.Lerp(0.7f, 1.3f, Next(rng)))
            {
                OwPiece piece = valid[rng.Next(valid.Length)];
                float scale = Mathf.Lerp(piece.MinScale, piece.MaxScale, Next(rng));
                var go = new GameObject($"{piece.Sprite.name}_{index++:00}");
                go.transform.SetParent(row, false);
                // El hijo lleva el sprite (y el giro de los engranajes); el padre, el parallax.
                var visual = new GameObject("Visual");
                visual.transform.SetParent(go.transform, false);
                visual.transform.localScale = new Vector3(scale, scale, 1f);
                SpriteRenderer r = Renderer(visual, piece.Sprite, sortingLayer, order, Unlit, tint);
                r.flipX = rng.Next(2) == 0;
                r.flipY = kind == OwRowKind.ForegroundTop;

                if (piece.Kind == OwPieceKind.Tower) PlaceTower(visual, r, piece.Sprite, scale, factor, reference, range);
                else
                {
                    // Límites del sprite ya volteado y escalado, relativos a su pivote.
                    Bounds sb = piece.Sprite.bounds;
                    float minY = (r.flipY ? -sb.max.y : sb.min.y) * scale;
                    float maxY = (r.flipY ? -sb.min.y : sb.max.y) * scale;
                    float centerX = (r.flipX ? -sb.center.x : sb.center.x) * scale;
                    float height = maxY - minY;
                    float bottom;
                    if (kind == OwRowKind.ForegroundBottom)
                        bottom = screenBottom + Mathf.Lerp(OwForegroundPeek.x, OwForegroundPeek.y, Next(rng)) - height;
                    else if (kind == OwRowKind.ForegroundTop)
                        bottom = screenTop - Mathf.Lerp(OwForegroundTopPeek.x, OwForegroundTopPeek.y, Next(rng));
                    else if (piece.Kind == OwPieceKind.Floating)
                        bottom = reference.y + Mathf.Lerp(piece.MinLift, piece.MaxLift, Next(rng)) - height / 2f;
                    else
                        bottom = screenBottom - groundSink;
                    visual.transform.localPosition = new Vector3(-centerX, bottom - minY, 0f);
                }

                if (piece.Rotate)
                {
                    var spin = visual.AddComponent<GeometricTransform2D>();
                    spin.Rotation.mode = RotationMode.Constant;
                    spin.Rotation.angularSpeed = (rng.Next(2) == 0 ? -1f : 1f) * Mathf.Lerp(5f, 11f, Next(rng));
                }

                go.transform.position = new Vector3(x - (x - reference.x) * factor.x, 0f, 0f);
                OwParallax(go, factor, reference);
            }
        }

        /// <summary>
        /// Torre: el sprite se repite en vertical (Draw Mode = Tiled) desde por debajo de la vista más baja hasta
        /// por encima de la más alta que alcanza la cámara, teniendo en cuenta cuánto se queda atrás la capa.
        /// </summary>
        private static void PlaceTower(GameObject visual, SpriteRenderer r, Sprite sprite, float scale, Vector2 factor, Vector2 reference, Rect range)
        {
            // Con la cámara en cy la capa se desplaza (cy − ref.y)·f.y: lo visible en diseño es cy·(1 − f.y) + ref.y·f.y ± media vista.
            float lowest = range.yMin - (range.yMin - reference.y) * factor.y - OwViewHalfHeight - 2f;
            float highest = range.yMax - (range.yMax - reference.y) * factor.y + OwViewHalfHeight + 2f;
            r.drawMode = SpriteDrawMode.Tiled;
            r.tileMode = SpriteTileMode.Continuous;
            Vector2 size = sprite.bounds.size;
            r.size = new Vector2(size.x, (highest - lowest) / scale);
            // En modo Tiled el rectángulo se dibuja alrededor del pivote según su posición normalizada.
            Vector2 pivot = new Vector2(sprite.pivot.x / sprite.rect.width, sprite.pivot.y / sprite.rect.height);
            float centerX = (0.5f - pivot.x) * r.size.x * scale * (r.flipX ? -1f : 1f);
            float centerY = (0.5f - pivot.y) * r.size.y * scale;
            visual.transform.localPosition = new Vector3(-centerX, (lowest + highest) / 2f - centerY, 0f);
        }

        private static void OwParallax(GameObject go, Vector2 factor, Vector2 reference)
        {
            var layer = go.AddComponent<ParallaxLayer>();
            Set(layer, "factor", factor);
            Set(layer, "useReferenceCamera", true);
            Set(layer, "referenceCameraPosition", reference);
        }

        private static float Next(Random rng) => (float)rng.NextDouble();

        #endregion
    }
}
