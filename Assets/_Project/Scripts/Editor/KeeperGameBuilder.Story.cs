using System;
using System.IO;
using System.Linq;
using KeeperOfMemories.Core;
using KeeperOfMemories.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace KeeperOfMemories.EditorTools
{
    /// <summary>
    /// Voz clonada de las cinemáticas, pantalla de inicio con el Guardián y Ella, pantalla de derrota y
    /// tarjeta de puntaje final. Se puede reconstruir solo esta parte (menú, historia, epílogo, créditos y el
    /// prefab de derrota) sin rehacer los niveles.
    /// </summary>
    public static partial class KeeperGameBuilder
    {
        private const string VoiceRoot = AudioRoot + "/Voice";
        private const string GameOverPrefabPath = ResourcesRoot + "/" + GameOverScreenUI.ResourcePath + ".prefab";

        #region Entradas

        [MenuItem("Tools/Keeper of Memories/Reconstruir menú, cinemáticas y pantallas", priority = 1)]
        public static void RebuildStoryScreensMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            RebuildStoryScreens();
            EditorSceneManager.OpenScene(ScenePath(SceneNames.MainMenu), OpenSceneMode.Single);
            EditorUtility.DisplayDialog("The Keeper of Memories",
                "Listo: pantalla de inicio, historia y epílogo con voz, pantalla de derrota y puntaje final.\n" +
                "Abre MainMenu y pulsa Play.", "OK");
        }

        /// <summary>Batch: -executeMethod KeeperOfMemories.EditorTools.KeeperGameBuilder.BatchRebuildStoryScreens</summary>
        public static void BatchRebuildStoryScreens()
        {
            try
            {
                RebuildStoryScreens();
                Debug.Log("[KeeperGameBuilder] OK");
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        public static void RebuildStoryScreens()
        {
            AssetDatabase.Refresh();
            Log("Voz de las cinemáticas");
            ImportVoice();
            Log("Pantalla de derrota");
            BuildGameOverScreenPrefab();
            BuildMainMenu();
            BuildIntroStory();
            BuildEpilogue();
            BuildCredits();
            AssetDatabase.SaveAssets();
            Log("Menú, cinemáticas y pantallas listos.");
        }

        #endregion

        #region Voz

        /// <summary>Narración: mono, se descomprime al cargar (clips cortos, sin latencia al empezar a hablar).</summary>
        private static void ImportVoice()
        {
            if (!AssetDatabase.IsValidFolder(VoiceRoot))
            {
                Debug.LogWarning($"[KeeperGameBuilder] No hay voces en {VoiceRoot}: las cinemáticas irán sin narración.");
                return;
            }
            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { VoiceRoot }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(path) is AudioImporter importer)) continue;
                importer.forceToMono = true;
                importer.loadInBackground = false;
                AudioImporterSampleSettings sample = importer.defaultSampleSettings;
                sample.loadType = AudioClipLoadType.DecompressOnLoad;
                sample.compressionFormat = AudioCompressionFormat.Vorbis;
                sample.quality = 0.8f;
                importer.defaultSampleSettings = sample;
                importer.SaveAndReimport();
            }
        }

        /// <summary>Clip de narración por id (vo_intro_01, vo_epi_03…); null si no existe.</summary>
        private static AudioClip VoiceClip(string id) => AssetDatabase.LoadAssetAtPath<AudioClip>($"{VoiceRoot}/{id}.wav");

        #endregion

        #region Utilidades

        /// <summary>Todos los frames de una hoja ({asset}_{anim}_0, _1…), en orden.</summary>
        private static Sprite[] SheetFrames(string asset, string anim)
        {
            string path = $"{SpritesRoot}/{SheetFolders[asset]}/{asset}_{anim}.png";
            string prefix = $"{asset}_{anim}_";
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>()
                .Where(s => s.name.StartsWith(prefix) && int.TryParse(s.name.Substring(prefix.Length), out _))
                .OrderBy(s => int.Parse(s.name.Substring(prefix.Length)))
                .ToArray();
        }

        /// <summary>Personaje animado en la UI (Image + UISpriteFlipbook) con el tamaño de su celda × escala.</summary>
        private static Image UiCharacter(string name, Transform parent, string asset, string anim, Vector2 position, float scale,
                                         Color color, float timeOffset = 0f)
        {
            Sprite[] frames = SheetFrames(asset, anim);
            Sprite first = frames.Length > 0 ? frames[0] : null;
            // El tamaño se mide en píxeles lógicos (32 por unidad): una hoja a 3× de detalle no sale 3× más grande.
            Vector2 size = first != null ? first.rect.size * scale * (WorldPpu / first.pixelsPerUnit) : new Vector2(64f, 64f);
            RectTransform rect = Rect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), position, size);
            Image image = Img(rect, first, color);
            var flipbook = rect.gameObject.AddComponent<UISpriteFlipbook>();
            Set(flipbook, "frames", frames.Cast<Object>().ToArray());
            Set(flipbook, "timeOffset", timeOffset);
            return image;
        }

        #endregion

        #region Pantalla de inicio: el Guardián y Ella

        /// <summary>
        /// Viñeta del menú: el Guardián (izquierda) y Ella (derecha, mirándolo) sobre la colina. Ella parpadea y
        /// se desvanece, suelta recuerdos dorados que el Devorador vuelve púrpura, y la cinta roja que los unía
        /// está rota. Una frase cambiante explica qué se perdió.
        /// </summary>
        private static void BuildTitleVignette(Transform root)
        {
            RectTransform vignette = Stretch("Memory Vignette", root);
            RectTransform motes = Stretch("Memory Motes", vignette);

            // Cinta roja rota: segmentos con una leve curva (catenaria aproximada con un seno) de Ella al Guardián.
            var herHand = new Vector2(166f, -66f);
            var keeperHand = new Vector2(-192f, -80f);
            const int segments = 28;
            var ribbon = new Graphic[segments];
            RectTransform ribbonRoot = Stretch("Broken Ribbon", vignette);
            for (int i = 0; i < segments; i++)
            {
                float u = i / (float)(segments - 1);
                Vector2 p = Vector2.Lerp(herHand, keeperHand, u) + new Vector2(0f, -16f * Mathf.Sin(u * Mathf.PI));
                // Tangente de la curva (derivada respecto a u) → rotación del segmento.
                float dx = keeperHand.x - herHand.x;
                float dy = keeperHand.y - herHand.y - 16f * Mathf.PI * Mathf.Cos(u * Mathf.PI);
                RectTransform seg = Rect($"Segment {i}", ribbonRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), p, new Vector2(11f, 2f));
                seg.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dy, dx) * Mathf.Rad2Deg);
                ribbon[i] = Img(seg, UiSprite("ui_white"), Crimson);
            }

            UiCharacter("Keeper", vignette, "chr_keeper", "idle", new Vector2(-212f, -152f), 1.5f, Color.white);
            Label("Keeper Name", vignette, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-200f, -164f), new Vector2(160f, 12f),
                  "EL GUARDIÁN", 10f, new Color(Silver.r, Silver.g, Silver.b, 0.8f));

            Image her = UiCharacter("Her", vignette, "npc_echoofher", "idle", new Vector2(214f, -152f), 1.5f, new Color(0.86f, 0.93f, 1f, 0.8f), 0.4f);
            her.rectTransform.localScale = new Vector3(-1f, 1f, 1f); // mira hacia el Guardián
            Label("Her Name", vignette, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(214f, -164f), new Vector2(160f, 12f),
                  "¿... ELLA?", 10f, new Color(Silver.r, Silver.g, Silver.b, 0.6f));

            TextMeshProUGUI caption = Label("Lost Memory Caption", vignette, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 42f),
                                            new Vector2(460f, 14f), "", 10f, Silver);

            var controller = vignette.gameObject.AddComponent<TitleMemoryVignette>();
            Set(controller, "her", her.rectTransform);
            Set(controller, "herGraphic", her);
            Set(controller, "ribbonSegments", ribbon.Cast<Object>().ToArray());
            Set(controller, "moteLayer", motes);
            Set(controller, "moteSprite", LoadSprite($"{SpritesRoot}/FX/fx_mote.png"));
            Set(controller, "caption", caption);
            Set(controller, "captionLines", new[]
            {
                "Ella prometió esperarte bajo el Árbol de los Susurros...",
                "...pero el Devorador de Memorias te arrebató hasta su nombre.",
                "Cada recuerdo que pierdes la borra un poco más.",
                "Recupera tus memorias antes de que desaparezca para siempre.",
            });
        }

        #endregion

        #region Pantalla de derrota

        /// <summary>Prefab en Resources: LevelController lo crea al morir (los niveles no hace falta rehacerlos).</summary>
        private static void BuildGameOverScreenPrefab()
        {
            EnsureFolder(ResourcesRoot);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Canvas canvas = CreateCanvas("Game Over Screen", 60);
            Transform root = canvas.transform;
            CanvasGroup group = Group(canvas.gameObject, 0f);

            Img(Stretch("Ink", root), UiSprite("ui_white"), new Color(0.03f, 0.01f, 0.06f, 0.9f), raycast: true);
            Img(Stretch("Vignette", root), UiSprite("ui_vignette"), new Color(0.78f, 0.16f, 0.23f, 0.9f));
            RectTransform motes = Stretch("Devoured Memories", root);

            RectTransform rune = Rect("Rune Circle", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 62f), new Vector2(128f, 128f));
            Img(rune, UiSprite("ui_rune_circle"), new Color(Curse.r, Curse.g, Curse.b, 0.25f));
            rune.localScale = new Vector3(1.3f, 1.3f, 1f);
            Image tome = UiCharacter("Cursed Tome", root, "prp_cursedtome", "idle_float", new Vector2(0f, 14f), 1f, Color.white);

            TextMeshProUGUI title = Label("Title", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 134f), new Vector2(620f, 34f),
                                          "TUS RECUERDOS SE DESVANECEN", 30f, Crimson);

            var details = new GameObject("Details", typeof(RectTransform));
            details.transform.SetParent(root, false);
            var detailsRect = (RectTransform)details.transform;
            detailsRect.anchorMin = Vector2.zero;
            detailsRect.anchorMax = Vector2.one;
            detailsRect.offsetMin = detailsRect.offsetMax = Vector2.zero;
            CanvasGroup detailsGroup = Group(details, 0f);
            TextMeshProUGUI flavor = Label("Flavor", detailsRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -6f), new Vector2(560f, 22f),
                                           "", 20f, Parchment);
            TextMeshProUGUI penalty = Label("Penalty", detailsRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -30f), new Vector2(400f, 12f),
                                            "", 10f, new Color(0.86f, 0.3f, 0.3f));
            TextMeshProUGUI score = Label("Score", detailsRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -46f), new Vector2(400f, 12f),
                                          "", 10f, Gold);
            TextMeshProUGUI memories = Label("Memories", detailsRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -62f), new Vector2(400f, 12f),
                                             "", 10f, Silver);
            Button retry = GothicButton("Btn_Reintentar", detailsRect, new Vector2(0.5f, 0.5f), new Vector2(0f, -98f), new Vector2(200f, 30f), "REINTENTAR", 10f);
            Button menu = GothicButton("Btn_Menu", detailsRect, new Vector2(0.5f, 0.5f), new Vector2(0f, -132f), new Vector2(200f, 30f), "MENÚ PRINCIPAL", 10f);
            Navigation(retry, menu);
            Label("Hint", detailsRect, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(500f, 12f),
                  "Reintentar te devuelve al último punto de control encendido", 10f, new Color(Silver.r, Silver.g, Silver.b, 0.55f));

            var screen = canvas.gameObject.AddComponent<GameOverScreenUI>();
            Set(screen, "group", group);
            Set(screen, "detailsGroup", detailsGroup);
            Set(screen, "titleText", title);
            Set(screen, "flavorText", flavor);
            Set(screen, "penaltyText", penalty);
            Set(screen, "scoreText", score);
            Set(screen, "memoriesText", memories);
            Set(screen, "retryButton", retry);
            Set(screen, "menuButton", menu);
            Set(screen, "tome", tome.rectTransform);
            Set(screen, "moteLayer", motes);
            Set(screen, "moteSprite", LoadSprite($"{SpritesRoot}/FX/fx_mote.png"));

            if (AssetDatabase.LoadAssetAtPath<GameObject>(GameOverPrefabPath) != null) AssetDatabase.DeleteAsset(GameOverPrefabPath);
            PrefabUtility.SaveAsPrefabAsset(canvas.gameObject, GameOverPrefabPath, out bool ok);
            Object.DestroyImmediate(canvas.gameObject);
            if (!ok) throw new InvalidOperationException($"No se pudo guardar {GameOverPrefabPath}.");
            Log($"Prefab {GameOverPrefabPath}");
        }

        #endregion

        #region Puntaje final

        /// <summary>Tarjeta de puntaje final de los créditos: imagen del Sello de Memoria, conteo, rango y botones.</summary>
        private static FinalScoreScreenUI BuildFinalScoreCard(Transform root)
        {
            RectTransform overlay = Stretch("Final Score", root);
            Img(overlay, UiSprite("ui_white"), new Color(0.02f, 0.02f, 0.05f, 0.6f), raycast: true);
            CanvasGroup group = Group(overlay.gameObject, 0f);

            RectTransform card = Rect("Card", overlay, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(470f, 270f));
            Img(card, UiSprite("ui_panel_frame"), Color.white, sliced: true);
            Label("Header", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(440f, 22f), "PUNTAJE FINAL", 20f, Gold);
            Img(Rect("Ornament", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -44f), new Vector2(320f, 24f)),
                UiSprite("ui_title_ornament"), Color.white);

            // Imagen: el Sello de Memoria sobre su círculo de runas.
            RectTransform imageSlot = Rect("Seal Slot", card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-140f, -6f), new Vector2(130f, 130f));
            RectTransform rune = Rect("Rune Circle", imageSlot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(128f, 128f));
            Img(rune, UiSprite("ui_rune_circle"), new Color(Gold.r, Gold.g, Gold.b, 0.35f));
            Sprite[] sealFrames = SheetFrames("prp_memoryseal", "idle");
            RectTransform seal = Rect("Memory Seal", imageSlot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(64f, 112f));
            Img(seal, sealFrames.Length > 0 ? sealFrames[0] : null, Color.white);
            var sealAnim = seal.gameObject.AddComponent<UISpriteFlipbook>();
            Set(sealAnim, "frames", sealFrames.Cast<Object>().ToArray());

            TextMeshProUGUI newRecord = Label("New Record", card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(60f, 68f), new Vector2(260f, 22f),
                                              "¡NUEVO RÉCORD!", 20f, Crimson);
            TextMeshProUGUI value = Label("Score Value", card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(60f, 38f), new Vector2(260f, 34f),
                                          "000000", 30f, Parchment);
            TextMeshProUGUI rank = Label("Rank", card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(60f, 8f), new Vector2(260f, 12f),
                                         "", 10f, Gold);
            TextMeshProUGUI record = Label("Record", card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(60f, -10f), new Vector2(260f, 12f),
                                           "", 10f, Silver);
            TextMeshProUGUI stats = Label("Stats", card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(60f, -28f), new Vector2(260f, 12f),
                                          "", 10f, new Color(Silver.r, Silver.g, Silver.b, 0.75f));
            Label("Quote", card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(60f, -50f), new Vector2(260f, 12f),
                  "«Recuérdame con luz, no con miedo.»", 10f, new Color(Parchment.r, Parchment.g, Parchment.b, 0.7f));

            var buttons = new GameObject("Buttons", typeof(RectTransform));
            buttons.transform.SetParent(card, false);
            var buttonsRect = (RectTransform)buttons.transform;
            buttonsRect.anchorMin = Vector2.zero;
            buttonsRect.anchorMax = Vector2.one;
            buttonsRect.offsetMin = buttonsRect.offsetMax = Vector2.zero;
            CanvasGroup buttonsGroup = Group(buttons, 0f);
            Button replay = GothicButton("Btn_Volver_A_Jugar", buttonsRect, new Vector2(0.5f, 0f), new Vector2(-90f, 26f), new Vector2(170f, 30f), "VOLVER A JUGAR", 10f);
            Button menu = GothicButton("Btn_Menu_Principal", buttonsRect, new Vector2(0.5f, 0f), new Vector2(90f, 26f), new Vector2(170f, 30f), "MENÚ PRINCIPAL", 10f);
            replay.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.Explicit, selectOnLeft = menu, selectOnRight = menu };
            menu.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.Explicit, selectOnLeft = replay, selectOnRight = replay };

            var screen = overlay.gameObject.AddComponent<FinalScoreScreenUI>();
            Set(screen, "group", group);
            Set(screen, "buttonsGroup", buttonsGroup);
            Set(screen, "scoreValue", value);
            Set(screen, "recordText", record);
            Set(screen, "newRecordText", newRecord);
            Set(screen, "rankText", rank);
            Set(screen, "statsText", stats);
            Set(screen, "sealImage", seal);
            Set(screen, "runeCircle", rune);
            Set(screen, "replayButton", replay);
            Set(screen, "menuButton", menu);
            return screen;
        }

        #endregion
    }

    /// <summary>
    /// Reconstrucción pendiente: si existe Library/KeeperStoryRebuild.pending (lo deja la herramienta que
    /// genera las voces), al terminar de compilar se reconstruyen el menú, las cinemáticas y las pantallas una
    /// sola vez. Antes pregunta si hay escenas sin guardar.
    /// </summary>
    [InitializeOnLoad]
    internal static class KeeperPendingStoryRebuild
    {
        private const string Marker = "Library/KeeperStoryRebuild.pending";

        static KeeperPendingStoryRebuild()
        {
            if (Application.isBatchMode || !File.Exists(Marker)) return;
            EditorApplication.delayCall += Run;
        }

        private static void Run()
        {
            if (!File.Exists(Marker) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
            File.Delete(Marker);
            KeeperGameBuilder.RebuildStoryScreensMenu();
        }
    }
}
