using System.Collections.Generic;
using KeeperOfMemories.Audio;
using KeeperOfMemories.Core;
using KeeperOfMemories.Gameplay;
using KeeperOfMemories.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace KeeperOfMemories.EditorTools
{
    /// <summary>Escenas sin jugabilidad: menú principal, historia de introducción, epílogo y créditos.</summary>
    public static partial class KeeperGameBuilder
    {
        /// <summary>Texto exacto del panel de créditos (requisito del proyecto).</summary>
        private static readonly string[] CreditLines =
        {
            "Materia: Graficación",
            "Alumno / Desarrollador: Brandon Isai Dzul Cupul",
            "Docente de la materia: Genny Yesenia Cetina Marrufo",
            "Proyecto: The Keeper of Memories (2026)",
        };

        /// <summary>Acción → teclas. El asterisco marca lo que se desbloquea con recuerdos.</summary>
        private static readonly (string action, string keys)[] ControlRows =
        {
            ("Moverse", "A / D  ·  Flechas"),
            ("Saltar", "Espacio / K"),
            ("Doble salto *", "Saltar en el aire"),
            ("Planear *", "Mantener Saltar al caer"),
            ("Atacar (combo x3)", "J / Clic izquierdo"),
            ("Combo aéreo + giro", "J en el aire"),
            ("Corte ascendente", "Arriba + J en el aire"),
            ("Picada (rebota)", "Abajo + J en el aire"),
            ("Backdash / Air Dash *", "Shift izquierdo / L"),
            ("Arco: Flecha de Luz", "I / Clic derecho  ·  Arriba/Abajo apunta"),
            ("Beber poción", "R"),
            ("Ascensión (Resonancia llena)", "Q / O"),
            ("Interactuar · descansar en velas", "E"),
            ("Inventario", "Tab"),
            ("Mapa", "M"),
            ("Pausa", "Esc"),
        };

        #region Menú principal

        private static void BuildMainMenu()
        {
            Scene scene = NewScene(SceneNames.MainMenu);
            CreateCamera(NightBg, new Vector3(0f, 0f, -10f), false);
            var systems = new GameObject("--- Systems ---").transform;
            EventSystemObject(systems);

            Canvas canvas = CreateCanvas("Menu Canvas", 0);
            Transform root = canvas.transform;
            Img(Stretch("Background", root), UiSprite("ui_menu_background"), Color.white);

            // Círculo de runas detrás del título: rotación constante y pulso de escala (UI también es un Transform).
            RectTransform rune = Rect("Rune Circle", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -78f), new Vector2(128f, 128f));
            Img(rune, UiSprite("ui_rune_circle"), new Color(Gold.r, Gold.g, Gold.b, 0.18f));
            var runeSpin = rune.gameObject.AddComponent<GeometricTransform2D>();
            runeSpin.Rotation.mode = RotationMode.Constant;
            runeSpin.Rotation.angularSpeed = -8f;
            runeSpin.Scaling.mode = ScalingMode.Pulse;
            runeSpin.Scaling.pulseMin = new Vector2(1.9f, 1.9f);
            runeSpin.Scaling.pulseMax = new Vector2(2.05f, 2.05f);
            runeSpin.Scaling.frequency = 0.25f;

            // El Guardián y Ella: la pareja y los recuerdos que se le escapan (detrás de los botones).
            BuildTitleVignette(root);

            var main = new GameObject("Main", typeof(RectTransform));
            main.transform.SetParent(root, false);
            var mainRect = (RectTransform)main.transform;
            mainRect.anchorMin = Vector2.zero;
            mainRect.anchorMax = Vector2.one;
            mainRect.offsetMin = mainRect.offsetMax = Vector2.zero;
            CanvasGroup mainGroup = Group(main, 1f);

            // Título flotante: traslación senoidal vertical.
            var titleRoot = Rect("Title", main.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -70f), new Vector2(600f, 60f));
            ShadowLabel("Title Text", titleRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 8f), new Vector2(600f, 34f),
                        "THE KEEPER OF MEMORIES", 30f, Gold, 3);
            Img(Rect("Ornament", titleRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), new Vector2(320f, 24f)),
                UiSprite("ui_title_ornament"), Color.white);
            var titleFloat = titleRoot.gameObject.AddComponent<GeometricTransform2D>();
            titleFloat.Translation.mode = TranslationMode.Sine;
            titleFloat.Translation.amplitude = new Vector2(0f, 3f);
            titleFloat.Translation.frequency = 0.25f;
            Label("Subtitle", main.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -112f), new Vector2(400f, 12f),
                  "Un metroidvania gótico sobre la memoria y una promesa", 10f, Parchment);

            // CONTINUAR (solo con partida guardada; MainMenuController lo apaga y lo saca de la navegación si no la hay).
            Button cont = GothicButton("Btn_Continuar", main.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(172f, 32f), "CONTINUAR");
            TextMeshProUGUI saveSummary = Label("Save Summary", main.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 42f),
                                                new Vector2(320f, 12f), "", 10f, Teal);
            Button play = GothicButton("Btn_Jugar", main.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -14f), new Vector2(172f, 32f), "NUEVA PARTIDA", 14f);
            Button difficulty = GothicButton("Btn_Dificultad", main.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -46f), new Vector2(172f, 28f), "DIFICULTAD: NORMAL", 10f);
            Button controls = GothicButton("Btn_Controles", main.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -78f), new Vector2(172f, 28f), "CONTROLES");
            Button credits = GothicButton("Btn_Creditos", main.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -110f), new Vector2(172f, 28f), "CRÉDITOS");
            Button quit = GothicButton("Btn_Salir", main.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -142f), new Vector2(172f, 28f), "SALIR");
            Navigation(cont, play, difficulty, controls, credits, quit);
            TextMeshProUGUI emblem = Label("Emblem", main.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(10f, -10f),
                                           new Vector2(260f, 12f), "", 10f, Gold, TextAlignmentOptions.Left);
            TextMeshProUGUI record = Label("Record", main.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-10f, -10f),
                                           new Vector2(160f, 12f), "Récord 000000", 10f, Gold, TextAlignmentOptions.Right);
            Set(record.gameObject.AddComponent<ScoreUI>(), "mode", ScoreUI.Mode.Record);
            Label("Footer", main.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(400f, 12f),
                  "Graficación · 2026 · v1.0", 10f, new Color(Silver.r, Silver.g, Silver.b, 0.6f));

            // Panel de créditos.
            RectTransform panel = Stretch("Credits Panel", root);
            Img(panel, UiSprite("ui_white"), new Color(0.02f, 0.02f, 0.05f, 0.7f), raycast: true);
            CanvasGroup panelGroup = Group(panel.gameObject, 0f);
            RectTransform card = Rect("Card", panel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(460f, 246f));
            Img(card, UiSprite("ui_panel_frame"), Color.white, sliced: true);
            Label("Header", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(400f, 22f), "CRÉDITOS", 20f, Gold);
            Img(Rect("Ornament", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -46f), new Vector2(320f, 24f)), UiSprite("ui_title_ornament"), Color.white);
            for (int i = 0; i < CreditLines.Length; i++)
                Label($"Line {i + 1}", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -66f - i * 22f), new Vector2(440f, 14f),
                      CreditLines[i], 10f, i == 1 ? Gold : Parchment);
            Button back = GothicButton("Btn_Volver", card, new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(120f, 30f), "VOLVER", 10f);

            // Panel de controles: tabla acción / teclas.
            RectTransform controlsPanel = Stretch("Controls Panel", root);
            Img(controlsPanel, UiSprite("ui_white"), new Color(0.02f, 0.02f, 0.05f, 0.7f), raycast: true);
            CanvasGroup controlsGroup = Group(controlsPanel.gameObject, 0f);
            RectTransform controlsCard = Rect("Card", controlsPanel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(480f, 350f));
            Img(controlsCard, UiSprite("ui_panel_frame"), Color.white, sliced: true);
            Label("Header", controlsCard, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(440f, 22f), "CONTROLES", 20f, Gold);
            Img(Rect("Ornament", controlsCard, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -46f), new Vector2(320f, 24f)), UiSprite("ui_title_ornament"), Color.white);
            for (int i = 0; i < ControlRows.Length; i++)
            {
                float y = -62f - i * 14f;
                Label($"Action {i + 1}", controlsCard, new Vector2(0.5f, 1f), new Vector2(1f, 1f), new Vector2(-10f, y), new Vector2(210f, 14f),
                      ControlRows[i].action, 10f, Gold, TextAlignmentOptions.Right);
                Label($"Keys {i + 1}", controlsCard, new Vector2(0.5f, 1f), new Vector2(0f, 1f), new Vector2(10f, y), new Vector2(210f, 14f),
                      ControlRows[i].keys, 10f, Parchment, TextAlignmentOptions.Left);
            }
            TextMeshProUGUI pad = Label("Gamepad", controlsCard, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -278f), new Vector2(460f, 14f),
                  "Mando: A salto · X ataque · B arco · LT poción · RB dash · LB Ascensión · Y interactuar · Select inventario", 10f, Silver);
            pad.textWrappingMode = TextWrappingModes.NoWrap;
            pad.enableAutoSizing = true; // la fuente pixel se reduce si la línea no cabe
            pad.fontSizeMin = 6f;
            pad.fontSizeMax = 10f;
            Label("Note", controlsCard, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -293f), new Vector2(460f, 14f),
                  "* Se desbloquea al recuperar recuerdos de los Libros Malditos", 10f, new Color(Silver.r, Silver.g, Silver.b, 0.7f));
            Button controlsBack = GothicButton("Btn_Volver", controlsCard, new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(120f, 30f), "VOLVER", 10f);

            var controller = new GameObject("MainMenuController").AddComponent<MainMenuController>();
            Set(controller, "continueButton", cont);
            Set(controller, "saveSummaryText", saveSummary);
            Set(controller, "emblemText", emblem);
            Set(controller, "playButton", play);
            Set(controller, "difficultyButton", difficulty);
            Set(controller, "difficultyLabel", difficulty.GetComponentInChildren<TextMeshProUGUI>());
            Set(controller, "creditsButton", credits);
            Set(controller, "controlsButton", controls);
            Set(controller, "controlsPanel", controlsGroup);
            Set(controller, "controlsBackButton", controlsBack);
            Set(controller, "quitButton", quit);
            Set(controller, "mainGroup", mainGroup);
            Set(controller, "creditsPanel", panelGroup);
            Set(controller, "creditsBackButton", back);
            SaveScene(scene, SceneNames.MainMenu);
        }

        #endregion

        #region Historia de introducción

        private static void BuildIntroStory()
        {
            Scene scene = NewScene(SceneNames.IntroStory);
            CreateCamera(Color.black, new Vector3(0f, 0f, -10f), false);
            var systems = new GameObject("--- Systems ---").transform;
            EventSystemObject(systems);

            Canvas canvas = CreateCanvas("Story Canvas", 0);
            Transform root = canvas.transform;
            Img(Stretch("Black", root), UiSprite("ui_white"), Color.black);

            RectTransform frame = Rect("Illustration Frame", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(640f, 360f));
            frame.gameObject.AddComponent<RectMask2D>();
            CanvasGroup illustrationGroup = Group(frame.gameObject, 0f);
            RectTransform illustrationRect = Rect("Illustration", frame, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(640f, 360f));
            Image illustration = Img(illustrationRect, UiSprite("intro_01_tree"), Color.white);
            Img(Stretch("Vignette", root), UiSprite("ui_vignette"), Color.white);

            // Texto de la historia en la parte superior (las ilustraciones tienen a los personajes abajo).
            RectTransform band = Rect("Text Band", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(640f, 100f));
            Img(band, UiSprite("ui_white"), new Color(0f, 0f, 0f, 0.72f));
            TextMeshProUGUI story = Label("Story Text", band, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), new Vector2(600f, 84f),
                                          "", 20f, Parchment);
            story.lineSpacing = 4f;
            // Hasta 3 líneas a 20 pt; si una frase no cabe, baja hasta 14 pt en vez de salirse de la banda.
            story.enableAutoSizing = true;
            story.fontSizeMax = 20f;
            story.fontSizeMin = 14f;
            TextMeshProUGUI hint = Label("Continue", band, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-12f, 6f), new Vector2(20f, 12f), "▸", 10f, Gold);
            Button skip = GothicButton("Btn_Saltar", root, new Vector2(1f, 0f), new Vector2(-62f, 22f), new Vector2(100f, 26f), "SALTAR ▸", 10f);

            var controller = new GameObject("IntroStoryController").AddComponent<IntroStoryController>();
            Set(controller, "illustration", illustration);
            Set(controller, "illustrationGroup", illustrationGroup);
            Set(controller, "storyText", story);
            Set(controller, "continueHint", hint.gameObject);
            Set(controller, "skipButton", skip);

            var panels = new (string sprite, string[] lines, Vector2 from, Vector2 to, float z0, float z1)[]
            {
                ("intro_01_tree", new[]
                {
                    "Hace siglos, bajo el Árbol de los Susurros, dos almas se hicieron una promesa.",
                    "«Pase lo que pase, volveremos a encontrarnos aquí, cuando todo termine.»",
                }, new Vector2(-24f, -10f), new Vector2(24f, 6f), 1.08f, 1.2f),
                ("intro_02_devourer", new[]
                {
                    "Pero del abismo llegó el Devorador de Memorias, un demonio que se alimenta de recuerdos.",
                    "Arrancó cada memoria del castillo y la encerró en Libros Malditos.",
                }, new Vector2(0f, 20f), new Vector2(0f, -12f), 1.25f, 1.05f),
                ("intro_03_awakening", new[]
                {
                    "En la biblioteca hundida, un guerrero despierta sin nombre y sin pasado.",
                    "Solo le queda una espada... y la certeza de que alguien lo espera.",
                }, new Vector2(30f, 0f), new Vector2(-30f, 0f), 1.15f, 1.15f),
                ("intro_04_promise", new[]
                {
                    "Un eco resuena entre las páginas rotas: una voz que conoce, una promesa que no recuerda.",
                    "Purifica los Libros. Recupera tus memorias. Cumple la promesa.",
                }, new Vector2(0f, -16f), new Vector2(0f, 8f), 1f, 1.18f),
            };
            int introLine = 0;
            var so = new SerializedObject(controller);
            SerializedProperty array = so.FindProperty("panels");
            array.arraySize = panels.Length;
            for (int i = 0; i < panels.Length; i++)
            {
                SerializedProperty p = array.GetArrayElementAtIndex(i);
                p.FindPropertyRelative("illustration").objectReferenceValue = UiSprite(panels[i].sprite);
                SerializedProperty lines = p.FindPropertyRelative("lines");
                lines.arraySize = panels[i].lines.Length;
                for (int j = 0; j < panels[i].lines.Length; j++) lines.GetArrayElementAtIndex(j).stringValue = panels[i].lines[j];
                // Narración con la voz clonada: vo_intro_01… en el orden de las líneas.
                SerializedProperty voices = p.FindPropertyRelative("voices");
                voices.arraySize = panels[i].lines.Length;
                for (int j = 0; j < panels[i].lines.Length; j++)
                    voices.GetArrayElementAtIndex(j).objectReferenceValue = VoiceClip($"vo_intro_{++introLine:00}");
                p.FindPropertyRelative("panFrom").vector2Value = panels[i].from;
                p.FindPropertyRelative("panTo").vector2Value = panels[i].to;
                p.FindPropertyRelative("zoomFrom").floatValue = panels[i].z0;
                p.FindPropertyRelative("zoomTo").floatValue = panels[i].z1;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            SaveScene(scene, SceneNames.IntroStory);
        }

        #endregion

        #region Epílogo

        private static void BuildEpilogue()
        {
            Scene scene = NewScene(SceneNames.Epilogue);
            Dictionary<string, Sprite> tiles = Tiles();
            CreateCamera(PixelArtVisuals.Hex("#2A2238"), new Vector3(0f, 4.6f, -10f), false);
            var systems = new GameObject("--- Systems ---").transform;
            EventSystemObject(systems);
            // Antes del alba: luz fría. El Final Verdadero la calienta (BeatAction.Dawn); el Normal se queda así.
            Light2D dawnLight = GlobalLight(systems, PixelArtVisuals.Hex("#A9B4DA"), 0.62f);

            var world = new GameObject("--- World ---").transform;
            Sprite dawn = LoadSprite($"{SpritesRoot}/Environment/WhisperingTree/env_dawn_bg_far.png");
            if (dawn != null)
            {
                GameObject bg = Prop("Dawn Sky", world, dawn, new Vector2(0f, 4.6f - dawn.rect.height / WorldPpu / 2f), "Background", 0, Unlit);
                SpriteRenderer r = bg.GetComponent<SpriteRenderer>();
                r.drawMode = SpriteDrawMode.Tiled;
                r.size = new Vector2(24f, dawn.rect.height / WorldPpu);
            }
            // El castillo liberado, lejos a la izquierda: el Guardián lo mira en el Final Normal.
            Sprite castleFar = LoadSprite($"{VillageArt}/env_village_castle_far.png");
            GameObject castle = castleFar != null
                ? Prop("Castle Far", world, castleFar, new Vector2(-9f, 0f), "Background", 2, Unlit, new Color(0.75f, 0.72f, 0.85f, 0f))
                : null;
            var grass = new Color(0.55f, 0.68f, 0.45f);
            Block("Ground", new Rect(-14f, -6f, 28f, 6f), world, tiles, grass);
            GameObject tree = Prop("Whispering Tree", world, LoadSprite($"{SpritesRoot}/Environment/WhisperingTree/env_whispering_tree.png"),
                                   new Vector2(3.5f, 0f), "Midground", -5, Lit);
            // Copa que se mece: rotación oscilante muy leve alrededor del pie del tronco.
            var sway = tree.AddComponent<GeometricTransform2D>();
            sway.Rotation.mode = RotationMode.Oscillate;
            sway.Rotation.amplitude = 0.8f;
            sway.Rotation.frequency = 0.15f;
            Light2D sun = PointLight("Dawn Sun", world, new Vector2(8f, 9f), PixelArtVisuals.Hex("#FFC890"), 1.1f, 16f);
            sun.pointLightInnerRadius = 4f;

            var keeperPrefab = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>($"{AnimRoot}/chr_keeper/Keeper.controller");
            GameObject keeper = AnimatedSprite("Keeper", world, SheetFrame("chr_keeper", "idle"), keeperPrefab, new Vector2(-7f, 0f), "Gameplay", 10, Lit);
            keeper.transform.position = new Vector3(-7f, 0f, 0f);
            PointLight("Aura", keeper.transform, new Vector2(-7f, 1.25f), PixelArtVisuals.Hex("#E6DCC0"), 0.5f, 3f).transform.localPosition = new Vector3(0f, 1.25f, 0f);

            GameObject echo = AnimatedSprite("Echo Of Her", world, SheetFrame("npc_echoofher", "idle"), Controller("npc_echoofher", "EchoOfHer"),
                                             new Vector2(1.6f, 0f), "Gameplay", 9, Unlit);
            echo.transform.position = new Vector3(1.6f, 0f, 0f);
            echo.transform.localScale = new Vector3(-1f, 1f, 1f);
            SpriteRenderer echoRenderer = echo.GetComponent<SpriteRenderer>();
            echoRenderer.color = new Color(0.9f, 0.95f, 1f, 0f);
            var echoFloat = echo.AddComponent<GeometricTransform2D>();
            echoFloat.Translation.mode = TranslationMode.Sine;
            echoFloat.Translation.amplitude = new Vector2(0f, 0.12f);
            echoFloat.Translation.frequency = 0.3f;

            var leaves = new GameObject("Leaves");
            leaves.transform.SetParent(world, false);
            leaves.transform.position = new Vector3(2f, 5f, 0f);
            var spawner = leaves.AddComponent<LeafSpawner>();
            Set(spawner, "leafSprites", new Object[] { LoadSprite($"{SpritesRoot}/FX/fx_leaf_a.png"), LoadSprite($"{SpritesRoot}/FX/fx_leaf_b.png") });
            Set(spawner, "material", Lit);

            Canvas canvas = CreateCanvas("Epilogue Canvas", 0);
            // Diálogo en la parte superior: abajo están el Guardián, el Eco y el árbol.
            RectTransform band = Rect("Text Panel", canvas.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(600f, 104f));
            Img(band, UiSprite("ui_panel_frame"), new Color(1f, 1f, 1f, 0.92f), sliced: true);
            CanvasGroup textGroup = Group(band.gameObject, 0f);
            TextMeshProUGUI speaker = Label("Speaker", band, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, -9f), new Vector2(300f, 12f), "", 10f, Gold, TextAlignmentOptions.Left);
            TextMeshProUGUI body = Label("Body", band, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, -24f), new Vector2(572f, 74f), "", 20f, Parchment, TextAlignmentOptions.TopLeft);
            body.lineSpacing = 4f;
            body.enableAutoSizing = true;
            body.fontSizeMax = 20f;
            body.fontSizeMin = 14f;
            Button skip = GothicButton("Btn_Saltar", canvas.transform, new Vector2(1f, 0f), new Vector2(-62f, 22f), new Vector2(100f, 26f), "SALTAR ▸", 10f);
            RectTransform banner = Rect("Ending Banner", canvas.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(520f, 70f));
            Img(banner, UiSprite("ui_panel_frame"), Color.white, sliced: true);
            CanvasGroup bannerGroup = Group(banner.gameObject, 0f);
            TextMeshProUGUI bannerText = Text(Stretch("Text", banner, 8f), "", 20f, Gold);
            bannerText.richText = true;

            var controller = new GameObject("EpilogueController").AddComponent<EpilogueController>();
            Set(controller, "castleSilhouette", castle != null ? castle.GetComponent<SpriteRenderer>() : null);
            Set(controller, "dawnLight", dawnLight);
            Set(controller, "endingBanner", bannerGroup);
            Set(controller, "endingBannerText", bannerText);
            Set(controller, "keeper", keeper.transform);
            Set(controller, "keeperAnimator", keeper.GetComponent<Animator>());
            Set(controller, "echoRenderers", new Object[] { echoRenderer });
            Set(controller, "echo", echo.transform);
            Set(controller, "tree", tree.transform);
            Set(controller, "textGroup", textGroup);
            Set(controller, "speakerText", speaker);
            Set(controller, "bodyText", body);
            Set(controller, "skipButton", skip);

            // Final Verdadero: el amanecer extendido y la promesa cumplida (las 9 líneas con voz de siempre + 3 nuevas).
            var beats = new (string speaker, string text, EpilogueController.BeatAction action, string voice)[]
            {
                ("", "Amanece sobre el Árbol de los Susurros. Por primera vez en siglos, la luz llega dorada.", EpilogueController.BeatAction.Dawn, null),
                ("Guardián", "El árbol... Lo recuerdo. Aquí le prometí que volvería.", EpilogueController.BeatAction.None, "vo_epi_01"),
                ("Eco de Ella", "Volviste. Siempre supe que lo harías.", EpilogueController.BeatAction.EchoAppears, "vo_epi_02"),
                ("Guardián", "Los libros me lo devolvieron todo. También lo que no quería recordar.", EpilogueController.BeatAction.None, "vo_epi_03"),
                ("Guardián", "Te fuiste hace muchos inviernos. Y yo seguí custodiando un castillo vacío, esperándote.", EpilogueController.BeatAction.None, "vo_epi_04"),
                ("Eco de Ella", "No custodiabas un castillo. Custodiabas lo nuestro. Ya puedes descansar.", EpilogueController.BeatAction.None, "vo_epi_05"),
                ("Eco de Ella", "Y no lo hiciste solo: la aldea vuelve a reír gracias a ti. Eso también lo recordaré.", EpilogueController.BeatAction.None, null),
                ("Guardián", "Prometimos vernos bajo este árbol cuando todo terminara. Aquí estoy.", EpilogueController.BeatAction.KneelAtTree, "vo_epi_06"),
                ("Eco de Ella", "Entonces la promesa está cumplida. Recuérdame con luz, no con miedo.", EpilogueController.BeatAction.None, "vo_epi_07"),
                ("Guardián", "Lo haré. Adiós... y gracias.", EpilogueController.BeatAction.EchoFades, "vo_epi_08"),
                ("Guardián", "Ahora recuerdo mi nombre entero. Ella fue la última en pronunciarlo... y la primera.", EpilogueController.BeatAction.None, null),
                ("", "Las hojas caen. Por primera vez en siglos, el Guardián sonríe.", EpilogueController.BeatAction.None, "vo_epi_09"),
            };
            // Final Normal: sin el Eco. El Guardián recupera su nombre y mira el castillo liberado.
            var normal = new (string speaker, string text, EpilogueController.BeatAction action, string voice)[]
            {
                ("Guardián", "El árbol... Aquí hice una promesa. La recuerdo a medias, como un sueño al despertar.", EpilogueController.BeatAction.None, null),
                ("Guardián", "El Devorador ha caído. Los recuerdos vuelven a sus libros... y a mí vuelve mi nombre.", EpilogueController.BeatAction.None, null),
                ("Guardián", "Lo digo en voz baja, para no perderlo otra vez.", EpilogueController.BeatAction.KneelAtTree, null),
                ("Guardián", "Allí está el castillo. Libre de tinta, por fin.", EpilogueController.BeatAction.LookAtCastle, null),
                ("", "Pero bajo el árbol nadie lo espera. Algunos recuerdos siguen perdidos y la promesa guarda silencio.", EpilogueController.BeatAction.None, null),
                ("", "Quizá, si recupera lo que falta y ayuda a los suyos, el alba le responda.", EpilogueController.BeatAction.None, null),
            };
            var so = new SerializedObject(controller);
            foreach ((string field, var list) in new[] { ("beats", beats), ("normalBeats", normal) })
            {
                SerializedProperty array = so.FindProperty(field);
                array.arraySize = list.Length;
                for (int i = 0; i < list.Length; i++)
                {
                    SerializedProperty b = array.GetArrayElementAtIndex(i);
                    b.FindPropertyRelative("speaker").stringValue = list[i].speaker;
                    b.FindPropertyRelative("text").stringValue = list[i].text;
                    b.FindPropertyRelative("action").intValue = (int)list[i].action;
                    b.FindPropertyRelative("voice").objectReferenceValue = list[i].voice != null ? VoiceClip(list[i].voice) : null;
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            RetargetLights();
            SaveScene(scene, SceneNames.Epilogue);
        }

        #endregion

        #region Créditos

        private static void BuildCredits()
        {
            Scene scene = NewScene(SceneNames.Credits);
            CreateCamera(NightBg, new Vector3(0f, 0f, -10f), false);
            var systems = new GameObject("--- Systems ---").transform;
            EventSystemObject(systems);

            Canvas canvas = CreateCanvas("Credits Canvas", 0);
            Transform root = canvas.transform;
            Img(Stretch("Background", root), UiSprite("ui_menu_background"), new Color(0.35f, 0.33f, 0.45f));
            RectTransform rune = Rect("Rune Circle", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(128f, 128f));
            Img(rune, UiSprite("ui_rune_circle"), new Color(Gold.r, Gold.g, Gold.b, 0.12f));
            var spin = rune.gameObject.AddComponent<GeometricTransform2D>();
            spin.Rotation.mode = RotationMode.Constant;
            spin.Rotation.angularSpeed = 6f;
            rune.localScale = new Vector3(2.6f, 2.6f, 1f);
            Img(Stretch("Vignette", root), UiSprite("ui_vignette"), Color.white);

            var lines = new List<(string text, float size, Color color)>
            {
                ("THE KEEPER OF MEMORIES", 30f, Gold),
                ("", 10f, Parchment),
                (CreditLines[0], 20f, Parchment),
                (CreditLines[1], 20f, Gold),
                (CreditLines[2], 20f, Parchment),
                (CreditLines[3], 20f, Parchment),
                ("", 10f, Parchment),
                ("— Graficación aplicada —", 20f, Silver),
                ("Transformaciones 2D con matrices homogéneas 3x3:", 10f, Parchment),
                ("traslación, rotación y escala (GeometricTransform2D)", 10f, Parchment),
                ("Iluminación 2D (URP Light2D + normal maps) · Parallax", 10f, Parchment),
                ("Animación por sprites renderizados en Blender (toon)", 10f, Parchment),
                ("Interfaz, fuente pixel gótica y audio generados por código", 10f, Parchment),
                ("Ascensión del Guardián: escalado, órbitas y estelas", 10f, Parchment),
                ("Personajes a 3x de detalle (96 px por unidad) · arco y pociones", 10f, Parchment),
                ("", 10f, Parchment),
                ("Gracias por jugar.", 20f, Gold),
                ("«Recuérdame con luz, no con miedo.»", 10f, Silver),
            };
            RectTransform content = Rect("Scroll Content", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(600f, 0f));
            float y = 0f;
            foreach ((string text, float size, Color color) in lines)
            {
                float h = size + 12f;
                Label("Line", content, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -y), new Vector2(600f, h), text, size, color);
                y += h;
            }
            content.sizeDelta = new Vector2(600f, y);
            CanvasGroup scrollGroup = Group(content.gameObject, 1f);
            Button back = GothicButton("Btn_Saltar", root, new Vector2(1f, 0f), new Vector2(-62f, 22f), new Vector2(100f, 26f), "SALTAR ▸", 10f);
            // Al final de los créditos: imagen del puntaje final + VOLVER A JUGAR / MENÚ PRINCIPAL.
            FinalScoreScreenUI finalScore = BuildFinalScoreCard(root);

            var controller = new GameObject("CreditsController").AddComponent<CreditsController>();
            Set(controller, "scrollContent", content);
            Set(controller, "endY", 180f + y / 2f);
            Set(controller, "backButton", back);
            Set(controller, "finalScore", finalScore);
            Set(controller, "scrollGroup", scrollGroup);
            SaveScene(scene, SceneNames.Credits);
        }

        #endregion
    }
}
