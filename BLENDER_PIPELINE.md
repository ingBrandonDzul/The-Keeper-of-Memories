# The Keeper of Memories — Pipeline de arte Blender → Unity

**Versión:** 0.1 · **Actualizado:** 2026-12-07 · Blender 5.2 · Unity 6.6 (URP 2D Renderer) · Diseño: [GDD](GDD.md)

Los personajes, enemigos y fondos se modelan y animan en 3D en Blender y se renderizan como **pixel art pre-renderizado**: sin antialiasing, a escala de píxel fija, con un *normal map* para que las luces 2D de URP los iluminen en tiempo real. Es la técnica de *Dead Cells* aplicada a una estética gótica de SotN.

---

## 1. Escala y resolución (el contrato)

Estas cifras no se cambian sin registrar una decisión en el GDD: todo el código y el diseño de niveles dependen de ellas.

| Concepto | Valor |
|---|---|
| Resolución de referencia (lógica) | **640 × 360** (16:9) |
| **Pixels Per Unit (PPU)** | **32** |
| 1 tile | 32 × 32 px = **1 unidad de Unity = 1 m de Blender** |
| Cámara de Unity, `orthographicSize` | 360 / 2 / 32 = **5,625** |
| Vista en pantalla | 20 × 11,25 tiles |
| Escalado entero a pantalla | ×3 → 1920×1080 · ×4 → 2560×1440 · ×6 → 3840×2160 |
| Altura del protagonista | **2,4 u ≈ 77 px** (colisionador 0,8 × 2,4 u) |

**Regla de oro:** 1 unidad de Blender = 1 unidad de Unity = 32 px. Modela a esa escala: el protagonista mide 2,4 m en Blender, una proporción heroica estilizada que encaja con su colisionador.

**Detalle 3× (2026-12-12):** personajes, enemigos, objetos y FX se renderizan a `--scale 3` (por defecto): la cámara y el encuadre siguen en unidades lógicas de 32 px, pero la imagen sale al triple (celda de 192×128 → 576×384, 96 px por unidad) con contorno de 1–3 px según la escala. El `.json` guarda el tamaño real de la celda, `"ppu": 96` y `"pixel_scale": 3`, y Unity importa cada hoja con su PPU, así que en el mundo miden lo mismo. Los tiles y fondos siguen a 32 PPU. `--scale 1` reproduce el look anterior.

## 2. Cámara de render en Blender

| Ajuste | Valor |
|---|---|
| Tipo | **Orthographic** |
| Orientación | Vista frontal: cámara en −Y mirando a +Y, rotación (90°, 0°, 0°) |
| Dirección del personaje | Mira a **+X (derecha)**. Unity voltea el sprite para la izquierda |
| `Orthographic Scale` | **ancho de la celda en px / 32** (p. ej., celda de 192 px → 6,0) |
| Resolución de salida | Exactamente el tamaño de la celda, al 100 % |
| Origen (pivote) | Los pies del personaje en el origen del mundo (0, 0, 0) |
| Altura de la cámara (Z) | `alto_celda_u / 2 − 0,25`: deja un margen de 8 px bajo los pies |
| Pivote en Unity | Custom (0,5, 8 / alto_celda_px). Celda de 128 px de alto → (0,5, 0,0625) |

### Tamaños de celda estándar

Todas las animaciones de un mismo personaje usan la misma celda, para que el pivote no salte entre animaciones.

| Categoría | Celda (px) | `Ortho Scale` | Uso |
|---|---|---|---|
| Protagonista | **192 × 128** | 6,0 | Deja sitio al arco de la espada (alcance de unos 2,2 u por delante) |
| Enemigo pequeño | 64 × 64 | 2,0 | *Paper Moth*, *Clock Hound* |
| Enemigo mediano | 128 × 128 | 4,0 | *Ink Drowned*, *Vow Knight* |
| Jefe | 384 × 384 | 12,0 | Guardianes de los Libros |
| Prop / tile | 32 × 32 o múltiplos | 1,0 por tile | Velas, libros, estanterías |
| Efectos (FX) | 128 × 128 | 4,0 | Explosión de páginas al purificar, cortes |

## 3. Render "pixel art" sin antialiasing

Motor de render: **EEVEE** para iterar rápido y **Cycles** para fondos con mucha luz indirecta.

1. **Render › Film › Filter Size = 0,00 px.** Quita el antialiasing: cada píxel es duro.
2. **Film › Transparent = ON.** Fondo con alfa.
3. **Color Management › View Transform = Standard** y Look = None. Así los colores coinciden con el sRGB de Unity; AgX y Filmic desaturan los acentos.
4. **Output:** PNG, **RGBA, 8 bits**, compresión 15 %.
5. **Alfa binario:** en el compositor, el alfa pasa por `Math › Greater Than 0,5`. Sin bordes semitransparentes no hay halos ni *transparencia falsa*.
6. **Contorno (opcional):** 1 px de `#0B0A12` añadido después del render (lo hace el script de §8 con `--outline`). No uses Freestyle a esta escala.
7. **Shading:** materiales con *toon ramp* de 3–4 pasos (`Shader to RGB` → `Color Ramp` en modo Constant). Dan bandas de luz planas, como un pixel art pintado.

## 4. Iluminación gótica

La luz llega por dos vías:

- **Personajes y objetos que se mueven:** se iluminan en Unity con luces 2D en tiempo real. En Blender solo se *hornea* una luz base suave, con oclusión ambiental, y se exporta un **normal map**.
- **Fondos estáticos:** la iluminación final se hornea en Blender.

### Paleta de luz (compartida entre Blender y Unity)

| Rol | Color | Blender | Unity (Light 2D) |
|---|---|---|---|
| **Luna (clave fría)** | `#8FA8D8` (~7500 K) | Sun, fuerza 2,5, ángulo 2°, desde atrás-izquierda-arriba (rim) | Spot/Freeform, intensidad 0,9, normal maps ON |
| **Ambiente (sombra profunda)** | `#14101F` | World, fuerza 0,15 | Global Light 2D `#3A4466`, intensidad 0,35 |
| **Velas (acento cálido)** | `#FFB050` (~1900 K) | Point, 20–80 W, radio 0,05 m | Spot, intensidad 1,2, radio 3 u, parpadeo ±10 % |
| **Oro (memorias y purificación)** | `#E8C468` | Emisión 3–5 | Spot y *bloom* puntual |
| **Tinta (corrupción)** | `#2B0F3A` | Volumen y emisión negativa | Tinte del sprite, sin luz propia |

### Reglas de valor

- **El 60 % del encuadre en sombra** (valor < 25 %). La oscuridad es el lienzo; la luz cuenta la historia.
- **Silueta legible:** entre el personaje y su fondo debe haber al menos un 40 % de diferencia de luminancia. La luna en contraluz (rim) separa al héroe de los fondos oscuros.
- **Cálido = seguro o memoria; frío = exploración; violeta-negro = peligro.** No uses el dorado en enemigos.
- Peligro legible: los ataques enemigos llevan un acento rojo-tinta `#B0263A` en el *frame* de anticipación.

## 5. Normal maps para luces 2D

Cada animación se renderiza **dos veces**: albedo y normales.

1. Crea una View Layer `NORMAL` con **Material Override** = material `MAT_NormalCapture`:
   `Geometry › Normal` → `Vector Transform (World → Camera, Normal)` → `Vector Math › Multiply Add (×(0,5, 0,5, −0,5) + 0,5)` → `Emission (fuerza 1)`.
   En el espacio de cámara de Vector Transform, X apunta a la derecha, Y arriba y **+Z hacia delante** (lejos de la cámara). Por eso Z se invierte: una cara que mira a la cámara sale `(128, 128, 255)`, el formato *OpenGL / Y+* que espera Unity. Comprobado con el script de §8.
2. En esa capa, **View Transform = Raw** (son datos, no color). Filter Size 0 y alfa binario, como el albedo.
3. **Animaciones volteadas:** `PlayerController` voltea el `visualRoot` con `localScale.x = −1` en el Transform, **no** con `SpriteRenderer.flipX`. El volteo por escala también transforma la tangente, así que el normal map se ilumina bien hacia los dos lados sin renderizar una versión izquierda. Compruébalo en M1 con una luz a cada lado.
4. En Unity: Sprite Editor › **Secondary Textures** › `_NormalMap` = la hoja `_n`. Opcional: `_MaskTex` = la hoja `_m` (emisivos y oro).

## 6. Animación y frames

- La escena de Blender va a **24 fps**.
- **Locomoción e idle:** se exporta 1 de cada 2 frames (**12 fps**), para el *staccato* clásico.
- **Ataques, dashes y golpes:** se exportan todos los frames (**24 fps**), para que la acción se lea rápido.
- La duración de los ataques **la manda el código** (`AttackStep` en [PlayerCombat.cs](Assets/_Project/Scripts/Player/PlayerCombat.cs)). Calcula los frames a partir de ella:

| Golpe | Arranque | Activo | Recuperación | Total | Frames a 24 fps |
|---|---|---|---|---|---|
| Ataque 1 (barrido) | 0,06 s | 0,08 s | 0,18 s | 0,32 s | 8 (2 + 2 + 4) |
| Ataque 2 (corte) | 0,06 s | 0,08 s | 0,20 s | 0,34 s | 8 (2 + 2 + 4) |
| Ataque 3 (estocada) | 0,10 s | 0,10 s | 0,28 s | 0,48 s | 12 (3 + 2 + 7) |
| Backdash | — | — | — | 0,30 s | 7 |
| Air Dash | — | — | — | 0,18 s | 5 |

- El **primer frame activo** debe mostrar el arma ya en la zona del *hitbox*. Unity dibuja los *hitboxes* como gizmos amarillos: compáralos.
- Las animaciones en bucle (idle, run, glide) repiten el primer frame en la posición *n+1* de Blender, pero **no se exporta**.

**Lista mínima del protagonista:** `idle`, `run`, `jump_rise`, `jump_fall`, `land`, `double_jump`, `glide`, `backdash`, `airdash`, `attack1`, `attack2`, `attack3`, `air_attack`, `hurt`, `death`, `resonance`.

## 7. Hojas de sprites: convenciones de exportación

### Nombres

```
<categoría>_<asset>_<animación>[_<variante>]_<mapa>.png
```

| Parte | Valores |
|---|---|
| categoría | `chr` personaje · `enm` enemigo · `bos` jefe · `prp` prop · `env` entorno · `fx` efecto · `ui` interfaz |
| asset | minúsculas sin espacios: `keeper`, `inkdrowned`, `drownedarchivist` |
| animación | de la lista de §6 |
| mapa | *(nada)* albedo · `n` normal map · `m` máscara/emisivo |

Ejemplos: `chr_keeper_attack1.png`, `chr_keeper_attack1_n.png`, `enm_inkdrowned_walk.png`, `env_archives_bg_far.png`.

Los frames sueltos, antes de empaquetarlos, van en `ArtSource/Renders/<asset>/<animación>/<animación>_0001.png`.

### Disposición de la hoja

- **Una animación por hoja**, en una fila de izquierda a derecha.
- Si la hoja supera **4096 px** de ancho, se parte en filas (orden de lectura).
- **Sin padding** entre celdas: el tamaño de celda es exacto. El padding lo añade el Sprite Atlas de Unity.
- La hoja de normales tiene exactamente la misma disposición que la de albedo.
- Un `.json` al lado (`chr_keeper_attack1.json`) con `{cell_w, cell_h, frames, fps, pivot}` lo genera el script de §8.

### Carpetas

```
ArtSource/                       ← fuera de Assets/: Unity no importa los .blend
  Blender/<categoría>/<asset>.blend
  Renders/<asset>/<animación>/*.png
Assets/_Project/Art/
  BlenderPipeline/               ← scripts del pipeline (render_spritesheet.py)
  Sprites/Characters/Keeper/     ← hojas finales (albedo + _n + _m + .json)
  Sprites/Enemies/<Zona>/
  Sprites/Environment/<Zona>/
  Sprites/Props/<Asset>/         ← props animados (Libro Maldito)
  Sprites/FX/
  Animations/<asset>/            ← clips y Animator Controllers generados en Unity
```

## 8. Script de render

[Assets/_Project/Art/BlenderPipeline/render_spritesheet.py](Assets/_Project/Art/BlenderPipeline/render_spritesheet.py) aplica §2–§7 a la escena abierta: crea la cámara ortográfica, desactiva el antialiasing, renderiza la acción activa en albedo y normales, binariza el alfa y empaqueta las hojas.

```bash
blender ArtSource/Blender/chr/keeper.blend --background \
  --python Assets/_Project/Art/BlenderPipeline/render_spritesheet.py -- \
  --asset chr_keeper --anim attack1 --cell 192x128 --step 1 \
  --out Assets/_Project/Art/Sprites/Characters/Keeper
```

`--step 2` exporta a 12 fps; `--no-normals` omite la pasada de normales; `--outline` añade el contorno de 1 px.

Otros scripts lo usan como módulo con `render_sheet()` (una hoja) y `render_passes()` (frames sueltos).

### Generadores procedurales (`Tools/`)

Modelan, sombrean y animan los assets desde cero, guardan el `.blend` en `ArtSource/Blender/` para retocarlo y renderizan con `render_sheet()`:

```bash
blender --background --factory-startup --python Tools/generate_characters_blender.py -- [--only keeper,sentinel,tome,seal,specter,gargoyle,archivist,echo,items,props,boss,loot,rootwarden,rootspike,oathbreaker] [--anims idle,run,portrait] [--scale 3]
blender --background --factory-startup --python Tools/generate_tileset_blender.py
```

| Script | Assets | Celda | Salida |
|---|---|---|---|
| `generate_characters_blender.py` | `chr_keeper`: idle 4, run 6, jump 3, fall 2, backdash 3, attack1/2/3 4 c/u, hurt 2, shoot 4, shoot_air 4 (arco, suelta en el 3.º), drink 6 (frasco, cura en el 3.º) · `chr_keeper_portrait` 28×28 para el HUD | 192×128 | `Sprites/Characters/Keeper/` |
| | `enm_archivesentinel`: idle 4, walk 6, attack 6 | 128×128 | `Sprites/Enemies/SunkenArchives/` |
| | `prp_cursedtome`: idle_float 6, purified 6 | 96×96 | `Sprites/Props/CursedTome/` |
| | `chr_keeper_airdash` 3 (`--only keeper --anims airdash`) | 192×128 | `Sprites/Characters/Keeper/` |
| | `prp_memoryseal`: idle 6, dissolve 6 | 128×224 | `Sprites/Props/MemorySeal/` |
| | `enm_spectrallibrarian`: idle 6, attack 5 | 128×128 | `Sprites/Enemies/ClockworkScriptorium/` |
| | `enm_gargoyleknight`: idle 4, walk 6, windup 2, charge 3, jump 3 | 160×160 | `Sprites/Enemies/ClockworkScriptorium/` |
| | `npc_blindarchivist`: idle 4, talk 4 · `npc_echoofher`: idle 6 | 128×128 · 96×128 | `Sprites/Characters/NPC/` |
| | `itm_lostpage`, `itm_etherflask`, `itm_clockshard`: idle 6 c/u · `itm_inkamulet` idle 6 (`--only amulet`) | 64×64 | `Sprites/Props/Items/` |
| | `prp_checkpoint`: unlit 1, lit 4 | 64×96 | `Sprites/Props/Checkpoint/` |
| | `env_clockwork_gear_large` / `_small` (1 frame; la rotación es por código) | 256² · 128² | `Sprites/Environment/ClockworkScriptorium/` |
| | `fx_inkbolt`, `fx_orbitbook`: idle 4 c/u | 48×48 | `Sprites/FX/` |
| | `itm_coin` idle 6 (giro) · `fx_lightarrow` 2 (`--only loot`) | 32×32 · 48×16 | `Sprites/Props/Items/` · `Sprites/FX/` |
| | `bos_memorydevourer`: idle 6, attack_slash 6, summon 6, enrage_transform 6 | 352×224 | `Sprites/Bosses/MemoryDevourer/` |
| `generate_tileset_blender.py` | atlas de 15 sprites (suelo, cornisas, columna, candelabro, vitral, estantería) + `bg_far` 640×384 | 32 px/tile | `Sprites/Environment/CastleLibrary/` |
| `generate_tileset_blender.py --only village` | Aldea Gótica: atlas de 21 sprites (suelo de tierra y adoquín, muros, pasarelas, 3 cabañas, farol, valla, puente, pozo, cofres, poste, yunque, puesto de hierbas) + `bg_far` + silueta del castillo | 32 px/tile | `Sprites/Environment/Village/` |
| `generate_tileset_blender.py --only forest` | Bosque de los Susurros: atlas de 18 sprites (musgo, corteza, plataformas de raíz, tronco antiguo, follaje, setas, lápida, arco de raíces, objetos de misión) + `bg_far` + Árbol de los Susurros 10×14 | 32 px/tile | `Sprites/Environment/Forest/` |
| `generate_tileset_blender.py --only stalker` | Root Stalker: buried, emerge, walk, windup, lunge, burrow (suelo *holdout* para ocultar lo enterrado) | ×3 (96 PPU) | `Sprites/Enemies/WhisperingWoods/` |
| `generate_characters_blender.py --only villagers` | Herrero, Herbolaria, Aldeana y Anciano: idle, talk | ×3 (96 PPU) | `Sprites/Characters/NPC/` |
| `generate_characters_blender.py --only rootwarden` | `bos_rootwarden` (Guardián de Raíces, jefe del Bosque): idle 4, slam_roots 6, charge 4, hurt 3. Corteza, musgo, astas y ojos ámbar emisivos | 320×224 | `Sprites/Bosses/RootWarden/` |
| `generate_characters_blender.py --only rootspike` | `fx_rootspike`: emerge 4 (raíz que brota del suelo; Unity la sube y la retrae por código) | 64×96 | `Sprites/FX/` |
| `generate_characters_blender.py --only oathbreaker` | `bos_oathbreaker` (Autómata Perjuro, jefe del Scriptorium): idle 4, shield_block 3, heavy_slash 6, leap_smash 6, guard_break 4. Coraza, escudo torre, visor azul emisivo; estela del mandoble en los frames activos | 320×224 | `Sprites/Bosses/Oathbreaker/` |

- Material toon compartido (`Tools/kom_blender_common.py`): `Shader to RGB` → rampa Constant de 4 bandas con sombras hacia el violeta, rim de luna en los bordes superiores-izquierdos y emisión aparte. Los miembros del lado lejano usan el color base al 72 %.
- Cada animación ocupa su tramo de la línea de tiempo con un marcador (`idle`, `run`, …).
- **Excepción a §6:** el protagonista usa menos frames que la tabla (4 por golpe en vez de 8–12). El `.json` lleva `"durations"` por frame y Unity crea los clips con esos tiempos, así que cada golpe sigue durando lo que marca `AttackStep` (p. ej., attack1 = 0,06 + 0,08 + 0,08 + 0,10 s). El primer frame activo (el 2.º) ya muestra la hoja en la zona del *hitbox* y una estela.
- El atlas guarda en su `.json` el rectángulo y el pivote de cada sprite (tiles al centro, props abajo-centro).

Generadores sin Blender (solo biblioteca estándar de Python):

| Script | Salida |
|---|---|
| `generate_ui_art.py` | Fondos 640×360 (menú, intro ×4, Scriptorium, Sanctum, amanecer, Árbol Susurrante), botones y marcos 9-slice, iconos de habilidad, círculo de runas, viñeta → `Art/UI/` y `Art/Backgrounds/` |
| `generate_pixel_font.py` | Fuente gótica pixel `KeeperGothic.ttf` (con acentos y ñ) → `Art/UI/Fonts/`; Unity crea el TMP Font Asset rasterizado |
| `generate_metroidvania_props.py` (PIL) | Tiles de 32×32 para el muro agrietado, los barrotes de la reja, la reja de arena y la cortina de tinta; palanca apagada y encendida (32×48); `prp_solid` 4×4 para rellenos → `Sprites/Props/Metroidvania/` |
| `generate_audio_assets.py` | Música en bucle (menú, intro, exploración, jefe, epílogo) y 18 efectos `.wav` sintetizados → `Audio/` |

**Tools › Keeper of Memories › Build Full Game Setup** ejecuta todo lo anterior en Unity: importa, crea controladores, librerías de audio y FX, construye las 7 escenas y las registra en *Build Settings*.

En Unity, **Tools › Keeper of Memories › Apply PixelArt Visuals** importa todo con los ajustes de §9, crea clips y Animator Controllers en `Art/Animations/` y construye la escena `Castle_Demo` a partir de `Greybox_Test`.

## 9. Ajustes de importación en Unity

| Ajuste | Albedo | Normal map (`_n`) |
|---|---|---|
| Texture Type | Sprite (2D and UI) | Default (se asigna como textura secundaria) |
| Sprite Mode | Multiple, cortado con *Grid By Cell Size* | — |
| Pixels Per Unit | **32** (tiles y fondos) · el `"ppu"` del `.json` (96 en hojas a 3×) | — |
| Mesh Type | Full Rect | — |
| Pivot | Custom (0,5, 8 / alto de la celda) | — |
| sRGB | ON | **OFF** |
| Filter Mode | **Point (no filter)** | Point |
| Compression | None (sprites) · High Quality (fondos > 1024 px) | None |
| Generate Mip Maps | OFF | OFF |
| Wrap Mode | Clamp | Clamp |

**Escena:**

- Componente **Pixel Perfect Camera** con *Assets PPU* 32, *Reference Resolution* 640×360 y *Grid Snapping* = None (con Upscale Render Texture el detalle 3× se reduciría a 640×360).
- **Sorting Layers**, de atrás adelante: `Background`, `Midground`, `Gameplay`, `FX`, `Foreground`, `UI`.
- **Material:** `Sprite-Lit-Default`. Sombras con `ShadowCaster2D` en pilares y estanterías.

## 10. Fondos y parallax 2.5D

- Cada capa de fondo se renderiza con la **misma escala de píxel** (32 px/u) y es *tileable* en horizontal: su ancho es múltiplo de 32 y se cierra con *camera shift*.
- **Capas y factor de parallax:** `bg_far` 0,9 · `bg_mid` 0,6 · `bg_near` 0,3 · gameplay 0 · `fg` −0,2.
- La niebla y la profundidad se hornean en Blender (Mist pass → tinte hacia `#14101F`). Cuanto más lejos, menos contraste y más frío.
- Los fondos horneados usan `Sprite-Unlit-Default`, o `Lit` con poca intensidad si deben reaccionar a las velas.

## 11. Checklist de QA antes de importar

- [ ] La celda y el `Ortho Scale` cumplen §2. Los pies caen en la fila de 8 px en todos los frames.
- [ ] El alfa es binario (0 o 255): ningún píxel semitransparente.
- [ ] View Transform Standard en el albedo y Raw en las normales.
- [ ] El número de frames coincide con la tabla de §6 y con los tiempos del código.
- [ ] La hoja `_n` tiene la misma disposición que el albedo.
- [ ] El nombre sigue §7 y el `.json` está al lado.
- [ ] Contraste de silueta ≥ 40 % sobre el fondo de su zona.
- [ ] Sin dorado en enemigos y con el acento rojo-tinta en el frame de anticipación de cada ataque.
