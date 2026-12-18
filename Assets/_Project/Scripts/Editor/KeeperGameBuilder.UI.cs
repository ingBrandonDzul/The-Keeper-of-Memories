using System.Linq;
using KeeperOfMemories.Audio;
using KeeperOfMemories.Core;
using KeeperOfMemories.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace KeeperOfMemories.EditorTools
{
    /// <summary>
    /// Construcción de UI: canvas de 640×360 (1 unidad = 1 píxel del arte), textos con la fuente pixel
    /// gótica a 10/20/30 pt y botones 9-slice con cambio de sprite.
    /// </summary>
    public static partial class KeeperGameBuilder
    {
        private static TMP_FontAsset Font => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);

        private static Canvas CreateCanvas(string name, int sortingOrder)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            canvas.pixelPerfect = true;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(640f, 360f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            scaler.referencePixelsPerUnit = UiPpu;
            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        private static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private static RectTransform Stretch(string name, Transform parent, float inset = 0f)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
            return rect;
        }

        private static Image Img(RectTransform rect, Sprite sprite, Color color, bool sliced = false, bool raycast = false)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            image.raycastTarget = raycast;
            return image;
        }

        private static TextMeshProUGUI Text(RectTransform rect, string text, float size, Color color,
                                            TextAlignmentOptions alignment = TextAlignmentOptions.Center, bool wrap = true)
        {
            var tmp = rect.gameObject.AddComponent<TextMeshProUGUI>();
            tmp.font = Font;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.raycastTarget = false;
            tmp.lineSpacing = 8f;
            return tmp;
        }

        private static TextMeshProUGUI Label(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size,
                                             string text, float fontSize, Color color, TextAlignmentOptions alignment = TextAlignmentOptions.Center)
        {
            return Text(Rect(name, parent, anchor, pivot, position, size), text, fontSize, color, alignment);
        }

        private static void FitText(TextMeshProUGUI tmp, float min, float max)
        {
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = min;
            tmp.fontSizeMax = max;
            tmp.overflowMode = TextOverflowModes.Truncate;
        }

        /// <summary>Texto con sombra de 1 px (dos capas): legible sobre fondos claros sin shaders de contorno.</summary>
        private static TextMeshProUGUI ShadowLabel(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size,
                                                   string text, float fontSize, Color color, int shadowOffset = 2)
        {
            Label(name + " Shadow", parent, anchor, pivot, position + new Vector2(shadowOffset, -shadowOffset), size, text, fontSize,
                  new Color(0.04f, 0.03f, 0.07f, 0.9f));
            return Label(name, parent, anchor, pivot, position, size, text, fontSize, color);
        }

        private static Button GothicButton(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, string label, float fontSize = 20f)
        {
            RectTransform rect = Rect(name, parent, anchor, new Vector2(0.5f, 0.5f), position, size);
            Image image = Img(rect, UiSprite("ui_button_normal"), Color.white, sliced: true, raycast: true);
            var button = rect.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.SpriteSwap;
            button.targetGraphic = image;
            button.spriteState = new SpriteState
            {
                highlightedSprite = UiSprite("ui_button_hover"),
                selectedSprite = UiSprite("ui_button_hover"),
                pressedSprite = UiSprite("ui_button_pressed"),
                disabledSprite = UiSprite("ui_button_normal"),
            };
            Text(Stretch("Label", rect), label, fontSize, Silver);
            rect.gameObject.AddComponent<UIButtonSounds>();
            return button;
        }

        private static CanvasGroup Group(GameObject go, float alpha)
        {
            var group = go.GetComponent<CanvasGroup>();
            if (group == null) group = go.AddComponent<CanvasGroup>();
            group.alpha = alpha;
            return group;
        }

        private static void Navigation(params Selectable[] items)
        {
            for (int i = 0; i < items.Length; i++)
            {
                var nav = new UnityEngine.UI.Navigation
                {
                    mode = UnityEngine.UI.Navigation.Mode.Explicit,
                    selectOnUp = items[(i - 1 + items.Length) % items.Length],
                    selectOnDown = items[(i + 1) % items.Length],
                };
                items[i].navigation = nav;
            }
        }

        private static readonly Color Teal = PixelArtVisuals.Hex("#8FE3D0");

        #region HUD

        /// <summary>
        /// HUD de juego: vida (barra con retraso), recuerdos, objetos, iconos de habilidades, nombre del nivel
        /// con minimapa Metroidvania y % de exploración, mapa completo (M), avisos, diálogo, panel de recuerdos, aviso de
        /// habilidad, barra del jefe (grande, abajo) y pausa.
        /// </summary>
        private static Canvas BuildHud(bool bossBar)
        {
            Canvas canvas = CreateCanvas("HUD Canvas", 10);
            Transform root = canvas.transform;
            var topLeft = new Vector2(0f, 1f);
            var topRight = new Vector2(1f, 1f);
            Sprite white = UiSprite("ui_white");
            Sprite frame = UiSprite("ui_hud_frame");

            // --- Viñeta de poca vida (detrás de todo el HUD; PlayerHealthBarUI la hace latir en rojo) ---
            Image vignette = Img(Stretch("Low Health Vignette", root), UiSprite("ui_vignette"), new Color(0.75f, 0.06f, 0.12f, 0f));
            vignette.type = Image.Type.Simple;

            // --- Vida personalizada: retrato del Guardián en marco dorado, nombre, barra con marcas y PV ---
            RectTransform portraitRoot = Rect("Portrait", root, topLeft, new Vector2(0.5f, 0.5f), new Vector2(28f, -28f), new Vector2(44f, 44f));
            Img(Stretch("Backdrop", portraitRoot, 4f), white, new Color(0.09f, 0.07f, 0.14f));
            Image portrait = Img(Stretch("Face", portraitRoot, 4f), SheetFrame("chr_keeper", "portrait"), Color.white);
            portrait.preserveAspect = true;
            // El marco tiene el centro opaco: solo se dibuja el borde para no tapar la cara.
            Img(Stretch("Frame", portraitRoot), UiSprite("ui_portrait_frame"), Color.white, sliced: true).fillCenter = false;
            Label("Keeper Name", root, topLeft, topLeft, new Vector2(56f, -6f), new Vector2(120f, 12f), "GUARDIÁN", 10f, Gold,
                  TextAlignmentOptions.Left);
            RectTransform barFrame = Rect("HP Frame", root, topLeft, topLeft, new Vector2(54f, -19f), new Vector2(140f, 14f));
            Img(barFrame, frame, Color.white, sliced: true);
            RectTransform trailRect = Stretch("HP Trailing", barFrame, 4f);
            Image trailing = Img(trailRect, white, new Color(0.55f, 0.12f, 0.18f));
            trailing.type = Image.Type.Filled;
            trailing.fillMethod = Image.FillMethod.Horizontal;
            RectTransform fillRect = Stretch("HP Fill", barFrame, 4f);
            Image fill = Img(fillRect, white, new Color(0.38f, 0.83f, 0.63f));
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            RectTransform ticks = Stretch("HP Ticks", barFrame, 4f);
            Img(Rect("HP Shine", fillRect, new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(132f, 1f)), white,
                new Color(1f, 1f, 1f, 0.25f));
            TextMeshProUGUI hpText = Label("HP Value", root, topLeft, topLeft, new Vector2(198f, -20f), new Vector2(90f, 12f), "PV 100/100", 10f, Silver,
                                           TextAlignmentOptions.Left);
            hpText.richText = true;
            var healthBar = barFrame.gameObject.AddComponent<PlayerHealthBarUI>();
            Set(healthBar, "fill", fill);
            Set(healthBar, "trailingFill", trailing);
            Set(healthBar, "valueText", hpText);
            Set(healthBar, "portrait", portrait);
            Set(healthBar, "portraitRoot", portraitRoot);
            Set(healthBar, "segmentParent", ticks);
            Set(healthBar, "lowHealthVignette", vignette);

            // --- Bolsa (pociones con su tecla) y Monedas, bajo la barra ---
            RectTransform items = Rect("Item Counter", root, topLeft, topLeft, new Vector2(0f, 0f), new Vector2(1f, 1f));
            var itemCounter = items.gameObject.AddComponent<ItemCounterUI>();
            Image potionIcon = Img(Rect("Icon_potion", root, topLeft, new Vector2(0.5f, 0.5f), new Vector2(64f, -43f), new Vector2(22f, 22f)),
                                   SheetFrame("itm_etherflask", "idle"), Color.white);
            TextMeshProUGUI potionCount = Label("Count_potion", root, topLeft, new Vector2(0f, 0.5f), new Vector2(74f, -43f), new Vector2(40f, 12f),
                                                "x1", 10f, Teal, TextAlignmentOptions.Left);
            potionCount.richText = true;
            Label("Key_potion", root, topLeft, new Vector2(0f, 0.5f), new Vector2(104f, -43f), new Vector2(24f, 12f), "[R]", 10f,
                  new Color(Silver.r, Silver.g, Silver.b, 0.6f), TextAlignmentOptions.Left);
            Img(Rect("Icon_coin", root, topLeft, new Vector2(0.5f, 0.5f), new Vector2(136f, -43f), new Vector2(18f, 18f)),
                SheetFrame("itm_coin", "idle"), Color.white);
            TextMeshProUGUI coinCount = Label("Count_coin", root, topLeft, new Vector2(0f, 0.5f), new Vector2(146f, -43f), new Vector2(50f, 12f),
                                              "0", 10f, Gold, TextAlignmentOptions.Left);
            Set(itemCounter, "potionCount", potionCount);
            Set(itemCounter, "potionIcon", potionIcon);
            Set(itemCounter, "coinCount", coinCount);

            // Objetos permanentes: icono + cantidad (el detalle está en el inventario, Tab).
            (string asset, string field)[] itemIcons =
            {
                ("itm_lostpage", "pageCount"), ("itm_clockshard", "shardCount"), ("itm_inkamulet", "amuletCount"),
            };
            for (int i = 0; i < itemIcons.Length; i++)
            {
                float x = 14f + i * 46f;
                // Las celdas de los ítems tienen el objeto en el centro: se recorta con un marco mayor.
                Img(Rect($"Icon_{itemIcons[i].asset}", root, topLeft, new Vector2(0.5f, 0.5f), new Vector2(x, -63f),
                         new Vector2(30f, 30f)), SheetFrame(itemIcons[i].asset, "idle"), Color.white);
                TextMeshProUGUI count = Label($"Count_{itemIcons[i].asset}", root, topLeft, new Vector2(0f, 0.5f),
                                              new Vector2(x + 11f, -63f), new Vector2(26f, 12f), "x0", 10f, Parchment, TextAlignmentOptions.Left);
                Set(itemCounter, itemIcons[i].field, count);
            }

            // --- Habilidades (la barra de Resonancia va justo encima, ver ResonanceMeterUI.RowY) ---
            RectTransform abilities = Rect("Ability Icons", root, topLeft, topLeft, new Vector2(8f, -92f), new Vector2(140f, 24f));
            var slots = new[]
            {
                (AbilityType.Backdash, "icon_backdash"), (AbilityType.DoubleJump, "icon_doublejump"), (AbilityType.PageGlide, "icon_glide"),
                (AbilityType.AirDash, "icon_airdash"), (AbilityType.MemoryResonance, "icon_resonance"),
            };
            var iconsUi = abilities.gameObject.AddComponent<AbilityIconsUI>();
            var iconsSo = new SerializedObject(iconsUi);
            SerializedProperty slotArray = iconsSo.FindProperty("slots");
            slotArray.arraySize = slots.Length;
            for (int i = 0; i < slots.Length; i++)
            {
                RectTransform iconRect = Rect(slots[i].Item2, abilities, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                                              new Vector2(12f + i * 26f, -12f), new Vector2(24f, 24f));
                Image icon = Img(iconRect, UiSprite(slots[i].Item2), Color.white);
                SerializedProperty element = slotArray.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("ability").intValue = (int)slots[i].Item1;
                element.FindPropertyRelative("icon").objectReferenceValue = icon;
            }
            iconsSo.ApplyModifiedPropertiesWithoutUndo();

            // --- Nivel, minimapa Metroidvania y exploración (esquina superior derecha) ---
            TextMeshProUGUI levelText = Label("Level Name", root, topRight, topRight, new Vector2(-8f, -6f), new Vector2(260f, 12f),
                                              "", 10f, Gold, TextAlignmentOptions.Right);
            RectTransform mapFrame = Rect("Minimap", root, topRight, topRight, new Vector2(-8f, -20f), new Vector2(124f, 68f));
            Img(mapFrame, frame, Color.white, sliced: true);
            RectTransform viewport = Stretch("Viewport", mapFrame, 4f);
            Img(viewport, white, new Color(0.05f, 0.04f, 0.09f, 0.85f));
            viewport.gameObject.AddComponent<RectMask2D>();
            RectTransform mapContent = Rect("Content", viewport, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            TextMeshProUGUI percentText = Label("Exploration", root, topRight, topRight, new Vector2(-8f, -90f), new Vector2(150f, 12f),
                                                "Exploración 0%", 10f, Teal, TextAlignmentOptions.Right);

            // Mapa completo (M / clic del stick izquierdo): pausa el juego.
            RectTransform fullMap = Stretch("Full Map", root);
            Img(fullMap, white, new Color(0.02f, 0.02f, 0.05f, 0.9f), raycast: true);
            CanvasGroup fullGroup = Group(fullMap.gameObject, 0f);
            RectTransform mapCard = Rect("Card", fullMap, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(600f, 330f));
            Img(mapCard, UiSprite("ui_panel_frame"), Color.white, sliced: true);
            TextMeshProUGUI mapTitle = Label("Title", mapCard, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(560f, 22f),
                                             "MAPA", 20f, Gold);
            FitText(mapTitle, 10f, 20f);
            RectTransform mapArea = Rect("Map Area", mapCard, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, -38f), new Vector2(430f, 236f));
            Img(mapArea, white, new Color(0.05f, 0.04f, 0.09f, 0.95f));
            mapArea.gameObject.AddComponent<RectMask2D>();
            RectTransform fullContent = Rect("Content", mapArea, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Label("Zones Header", mapCard, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-14f, -38f), new Vector2(136f, 12f), "ZONAS", 10f, Silver,
                  TextAlignmentOptions.Left);
            TextMeshProUGUI zones = Label("Zones", mapCard, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-14f, -54f), new Vector2(136f, 120f), "", 10f,
                                          Parchment, TextAlignmentOptions.TopLeft);
            zones.richText = true;
            zones.lineSpacing = 2f;
            zones.textWrappingMode = TextWrappingModes.NoWrap;
            // Leyenda: cuadrados de color como los marcadores del mapa.
            (string text, Color color)[] legend =
            {
                ("Vela", new Color(1f, 0.69f, 0.31f)), ("Jefe pendiente", new Color(0.86f, 0.16f, 0.24f)),
                ("Sello de Memoria", new Color(0.56f, 0.66f, 0.95f)), ("Reja cerrada", new Color(0.72f, 0.72f, 0.78f)),
                ("Cortina de Tinta", new Color(0.66f, 0.42f, 0.92f)), ("Portal", new Color(0.56f, 0.89f, 0.82f)),
                ("Guardián", Gold),
            };
            for (int i = 0; i < legend.Length; i++)
            {
                float y = -180f - i * 14f;
                Img(Rect($"Legend_{i}", mapCard, new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-144f, y - 6f), new Vector2(7f, 7f)), white,
                    legend[i].color);
                Label($"Legend_{i}_Text", mapCard, new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(-136f, y), new Vector2(124f, 12f), legend[i].text,
                      10f, Parchment, TextAlignmentOptions.Left);
            }
            TextMeshProUGUI mapStats = Label("Stats", mapCard, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(570f, 12f), "",
                                             10f, Teal);
            FitText(mapStats, 8f, 10f);
            Label("Close Hint", mapCard, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-14f, -12f), new Vector2(120f, 12f), "M / Esc cerrar", 10f,
                  new Color(Silver.r, Silver.g, Silver.b, 0.6f), TextAlignmentOptions.Right);

            var minimap = mapFrame.gameObject.AddComponent<MinimapUI>();
            Set(minimap, "viewport", viewport);
            Set(minimap, "content", mapContent);
            Set(minimap, "levelText", levelText);
            Set(minimap, "percentText", percentText);
            Set(minimap, "fullMapGroup", fullGroup);
            Set(minimap, "fullMapArea", mapArea);
            Set(minimap, "fullMapContent", fullContent);
            Set(minimap, "fullMapTitle", mapTitle);
            Set(minimap, "fullMapStats", mapStats);
            Set(minimap, "fullMapZones", zones);
            Set(minimap, "whiteSprite", white);

            // --- Puntaje (bajo el minimapa) ---
            TextMeshProUGUI scoreText = Label("Score", root, topRight, topRight, new Vector2(-8f, -103f), new Vector2(150f, 12f),
                                              "Puntaje 000000", 10f, Gold, TextAlignmentOptions.Right);
            TextMeshProUGUI scoreDelta = Label("Score Delta", root, topRight, topRight, new Vector2(-8f, -115f), new Vector2(80f, 12f),
                                               "", 10f, Gold, TextAlignmentOptions.Right);
            var scoreUi = scoreText.gameObject.AddComponent<ScoreUI>();
            Set(scoreUi, "label", scoreText);
            Set(scoreUi, "deltaText", scoreDelta);

            // --- Recuerdos (columna derecha, bajo el puntaje) ---
            Img(Rect("Memory Icon", root, topRight, topRight, new Vector2(-8f, -129f), new Vector2(20f, 20f)), UiSprite("icon_memory"), Color.white);
            TextMeshProUGUI memoryText = Label("Memory Counter", root, topRight, topRight, new Vector2(-30f, -134f), new Vector2(140f, 12f),
                                               "Recuerdos 0/4", 10f, Gold, TextAlignmentOptions.Right);
            var counter = memoryText.gameObject.AddComponent<MemoryCounterUI>();
            Set(counter, "label", memoryText);

            // --- Controles ---
            Label("Controls Hint", root, Vector2.zero, Vector2.zero, new Vector2(8f, 6f), new Vector2(560f, 12f),
                  "A/D mover · Espacio saltar · J atacar · I arco · R poción · Tab inventario · M mapa · E interactuar · Esc pausa", 10f,
                  new Color(Silver.r, Silver.g, Silver.b, 0.55f), TextAlignmentOptions.Left);

            // --- Avisos ---
            RectTransform toast = Rect("Notification Toast", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(260f, 40f));
            Img(toast, UiSprite("ui_panel_frame"), new Color(1f, 1f, 1f, 0.92f), sliced: true);
            Group(toast.gameObject, 0f);
            TextMeshProUGUI toastTitle = Label("Title", toast, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -7f), new Vector2(240f, 12f), "", 10f, Gold);
            TextMeshProUGUI toastDetail = Label("Detail", toast, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(240f, 12f), "", 10f, Parchment);
            var toastUi = toast.gameObject.AddComponent<NotificationToastUI>();
            Set(toastUi, "titleText", toastTitle);
            Set(toastUi, "detailText", toastDetail);

            // --- Aviso de habilidad ---
            RectTransform abilityToast = Rect("Ability Toast", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 70f), new Vector2(320f, 70f));
            Img(abilityToast, UiSprite("ui_panel_frame"), Color.white, sliced: true);
            Group(abilityToast.gameObject, 0f);
            TextMeshProUGUI header = Label("Header", abilityToast, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(300f, 12f), "Habilidad adquirida", 10f, Silver);
            TextMeshProUGUI abilityName = Label("Name", abilityToast, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(300f, 22f), "", 20f, Gold);
            TextMeshProUGUI abilityDesc = Label("Description", abilityToast, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -46f), new Vector2(300f, 20f), "", 10f, Parchment);
            var abilityUi = abilityToast.gameObject.AddComponent<AbilityToastUI>();
            Set(abilityUi, "headerText", header);
            Set(abilityUi, "nameText", abilityName);
            Set(abilityUi, "descriptionText", abilityDesc);

            // --- Diálogo ---
            RectTransform dialogue = Rect("Dialogue", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(500f, 92f));
            Img(dialogue, UiSprite("ui_panel_frame"), Color.white, sliced: true);
            Group(dialogue.gameObject, 0f);
            TextMeshProUGUI speaker = Label("Speaker", dialogue, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, -9f), new Vector2(300f, 12f), "", 10f, Gold, TextAlignmentOptions.Left);
            TextMeshProUGUI body = Label("Body", dialogue, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, -26f), new Vector2(472f, 58f), "", 16f, Parchment, TextAlignmentOptions.TopLeft);
            body.lineSpacing = 0f;
            body.enableAutoSizing = true; // DialogueUI fija los límites (16 → 10 pt) para que nunca se salga del marco
            body.fontSizeMax = 16f;
            body.fontSizeMin = 10f;
            TextMeshProUGUI hint = Label("Continue", dialogue, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-12f, 6f), new Vector2(20f, 12f), "▸", 10f, Gold);
            var dialogueUi = dialogue.gameObject.AddComponent<DialogueUI>();
            Set(dialogueUi, "speakerText", speaker);
            Set(dialogueUi, "bodyText", body);
            Set(dialogueUi, "continueHint", hint.gameObject);

            // --- Panel de recuerdo (texto narrativo al purificar un libro) ---
            RectTransform fragment = Stretch("Memory Fragment Panel", root);
            Img(fragment, white, new Color(0.03f, 0.02f, 0.06f, 0.88f), raycast: true);
            Group(fragment.gameObject, 0f);
            RectTransform card = Rect("Card", fragment, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520f, 220f));
            Img(card, UiSprite("ui_panel_frame"), Color.white, sliced: true);
            Img(Rect("Ornament", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(320f, 24f)), UiSprite("ui_title_ornament"), Color.white);
            TextMeshProUGUI fTitle = Label("Title", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(480f, 22f), "", 20f, Gold);
            TextMeshProUGUI fTome = Label("Tome", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -56f), new Vector2(480f, 12f), "", 10f, Silver);
            TextMeshProUGUI fBody = Label("Body", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -76f), new Vector2(480f, 120f), "", 20f, Parchment, TextAlignmentOptions.Top);
            fBody.lineSpacing = 4f;
            TextMeshProUGUI fHint = Label("Continue", card, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-12f, 8f), new Vector2(160f, 12f), "Confirmar ▸", 10f, Gold, TextAlignmentOptions.Right);
            Image fIllustration = Img(Rect("Illustration", card, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(1f, 1f)), null, Color.white);
            fIllustration.enabled = false;
            var fragmentUi = fragment.gameObject.AddComponent<MemoryFragmentPanel>();
            Set(fragmentUi, "titleText", fTitle);
            Set(fragmentUi, "tomeText", fTome);
            Set(fragmentUi, "bodyText", fBody);
            Set(fragmentUi, "illustration", fIllustration);
            Set(fragmentUi, "continueHint", fHint.gameObject);

            // --- Jefe (siempre: los jefes de zona también la usan; aparece al empezar el combate) ---
            {
                RectTransform boss = Rect("Boss Bar", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(480f, 44f));
                Group(boss.gameObject, 0f);
                TextMeshProUGUI bossSubtitle = Label("Subtitle", boss, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(480f, 12f),
                                                     "JEFE DE ZONA", 10f, new Color(Silver.r, Silver.g, Silver.b, 0.7f));
                TextMeshProUGUI bossName = Label("Name", boss, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(480f, 14f),
                                                 "", 14f, Gold);
                RectTransform bossFrame = Rect("Frame", boss, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(480f, 16f));
                Img(bossFrame, frame, Color.white, sliced: true);
                Image bossTrail = Img(Stretch("Trailing", bossFrame, 4f), white, new Color(0.9f, 0.85f, 0.7f));
                bossTrail.type = Image.Type.Filled;
                bossTrail.fillMethod = Image.FillMethod.Horizontal;
                Image bossFill = Img(Stretch("Fill", bossFrame, 4f), white, Curse);
                bossFill.type = Image.Type.Filled;
                bossFill.fillMethod = Image.FillMethod.Horizontal;
                var bossUi = boss.gameObject.AddComponent<BossHealthBarUI>();
                Set(bossUi, "fill", bossFill);
                Set(bossUi, "trailingFill", bossTrail);
                Set(bossUi, "nameText", bossName);
                Set(bossUi, "subtitleText", bossSubtitle);
            }

            // --- Pausa ---
            RectTransform pause = Stretch("Pause Menu", root);
            Img(pause, white, new Color(0.02f, 0.02f, 0.05f, 0.75f), raycast: true);
            Group(pause.gameObject, 0f);
            RectTransform pauseCard = Rect("Card", pause, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(360f, 290f));
            Img(pauseCard, UiSprite("ui_panel_frame"), Color.white, sliced: true);
            Label("Title", pauseCard, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(200f, 22f), "PAUSA", 20f, Gold);
            Label("Inventory Header", pauseCard, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -38f), new Vector2(320f, 12f),
                  "INVENTARIO", 10f, Silver);
            TextMeshProUGUI inventory = Label("Inventory", pauseCard, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -54f),
                                              new Vector2(320f, 150f), "", 10f, Parchment, TextAlignmentOptions.TopLeft);
            inventory.lineSpacing = 4f;
            inventory.textWrappingMode = TextWrappingModes.NoWrap;
            Button resume = GothicButton("Resume", pauseCard, new Vector2(0.5f, 0f), new Vector2(0f, 54f), new Vector2(170f, 28f), "CONTINUAR", 10f);
            Button menu = GothicButton("Main Menu", pauseCard, new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(170f, 28f), "MENÚ PRINCIPAL", 10f);
            Navigation(resume, menu);
            var pauseUi = pause.gameObject.AddComponent<PauseMenuUI>();
            Set(pauseUi, "resumeButton", resume);
            Set(pauseUi, "menuButton", menu);
            Set(pauseUi, "inventoryText", inventory);

            BuildInventoryScreen(root);
            return canvas;
        }

        /// <summary>
        /// Inventario (Tab / Select): cuadrícula de 4×2 casillas con icono y cantidad a la izquierda y el detalle
        /// de la casilla elegida a la derecha (icono grande, nombre, descripción, efecto y acción).
        /// </summary>
        private static void BuildInventoryScreen(Transform root)
        {
            Sprite white = UiSprite("ui_white");
            RectTransform screen = Stretch("Inventory Screen", root);
            Img(screen, white, new Color(0.02f, 0.02f, 0.05f, 0.82f), raycast: true);
            Group(screen.gameObject, 0f);
            RectTransform card = Rect("Card", screen, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520f, 270f));
            Img(card, UiSprite("ui_panel_frame"), Color.white, sliced: true);
            Label("Title", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(300f, 22f), "INVENTARIO", 20f, Gold);
            Img(Rect("Ornament", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(320f, 24f)),
                UiSprite("ui_title_ornament"), Color.white);

            (InventoryEntry entry, Sprite icon)[] entries =
            {
                (InventoryEntry.Potion, SheetFrame("itm_etherflask", "idle")),
                (InventoryEntry.Coins, SheetFrame("itm_coin", "idle")),
                (InventoryEntry.Sword, UiSprite("icon_sword")),
                (InventoryEntry.Bow, UiSprite("icon_bow")),
                (InventoryEntry.LostPage, SheetFrame("itm_lostpage", "idle")),
                (InventoryEntry.ClockShard, SheetFrame("itm_clockshard", "idle")),
                (InventoryEntry.InkAmulet, SheetFrame("itm_inkamulet", "idle")),
                (InventoryEntry.Memories, UiSprite("icon_memory")),
            };
            const int columns = 4;
            const float cell = 50f;
            var ui = screen.gameObject.AddComponent<InventoryScreenUI>();
            var so = new SerializedObject(ui);
            SerializedProperty slotArray = so.FindProperty("slots");
            slotArray.arraySize = entries.Length;
            for (int i = 0; i < entries.Length; i++)
            {
                int col = i % columns;
                int row = i / columns;
                RectTransform slot = Rect($"Slot_{entries[i].entry}", card, new Vector2(0f, 1f), new Vector2(0f, 1f),
                                          new Vector2(22f + col * (cell + 6f), -62f - row * (cell + 8f)), new Vector2(cell, cell));
                Image slotFrame = Img(slot, UiSprite("ui_slot"), Color.white, sliced: true);
                bool smallIcon = entries[i].entry == InventoryEntry.Sword || entries[i].entry == InventoryEntry.Bow ||
                                 entries[i].entry == InventoryEntry.Memories;
                Image icon = Img(Rect("Icon", slot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 3f),
                                      smallIcon ? new Vector2(30f, 30f) : new Vector2(46f, 46f)), entries[i].icon, Color.white);
                icon.preserveAspect = true;
                TextMeshProUGUI count = Label("Count", slot, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-5f, 3f), new Vector2(44f, 12f),
                                              "", 10f, Parchment, TextAlignmentOptions.Right);
                SerializedProperty element = slotArray.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("entry").intValue = (int)entries[i].entry;
                element.FindPropertyRelative("frame").objectReferenceValue = slotFrame;
                element.FindPropertyRelative("icon").objectReferenceValue = icon;
                element.FindPropertyRelative("count").objectReferenceValue = count;
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            // Detalle de la casilla elegida.
            RectTransform detail = Rect("Detail", card, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-18f, -58f), new Vector2(250f, 170f));
            Img(detail, UiSprite("ui_hud_frame"), new Color(1f, 1f, 1f, 0.9f), sliced: true);
            Image detailIcon = Img(Rect("Icon", detail, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(6f, -4f), new Vector2(44f, 44f)), null, Color.white);
            detailIcon.preserveAspect = true;
            TextMeshProUGUI name = Label("Name", detail, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(54f, -12f), new Vector2(190f, 22f), "", 20f, Gold,
                                         TextAlignmentOptions.Left);
            TextMeshProUGUI description = Label("Description", detail, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(10f, -52f), new Vector2(230f, 80f),
                                                "", 10f, Parchment, TextAlignmentOptions.TopLeft);
            description.lineSpacing = 2f;
            TextMeshProUGUI effect = Label("Effect", detail, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(10f, 22f), new Vector2(230f, 24f),
                                           "", 10f, Teal, TextAlignmentOptions.BottomLeft);
            effect.lineSpacing = 2f;
            // Los textos largos se encogen para no salirse del panel de detalle.
            FitText(name, 12f, 20f);
            FitText(description, 7f, 10f);
            FitText(effect, 7f, 10f);
            TextMeshProUGUI action = Label("Action", detail, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-8f, 6f), new Vector2(160f, 12f),
                                           "", 10f, Gold, TextAlignmentOptions.Right);
            TextMeshProUGUI footer = Label("Footer", card, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(480f, 12f),
                                           "", 10f, Silver);

            Set(ui, "columns", columns);
            Set(ui, "slotSprite", UiSprite("ui_slot"));
            Set(ui, "slotSelectedSprite", UiSprite("ui_slot_selected"));
            Set(ui, "nameText", name);
            Set(ui, "descriptionText", description);
            Set(ui, "effectText", effect);
            Set(ui, "actionText", action);
            Set(ui, "footerText", footer);
            Set(ui, "detailIcon", detailIcon);
        }

        #endregion
    }
}
