# The Keeper of Memories — Game Design Document

**Versión:** 0.1 · **Actualizado:** 2026-12-07 · [Features](#feature-index) · [Decisiones](#decisions) · [Change log](#change-log) · [Pipeline de arte](BLENDER_PIPELINE.md)

## Resumen

Un guerrero despierta sin memoria en el Castillo-Biblioteca donde **The Memory Devourer** encerró los recuerdos más valiosos de la humanidad en **Libros Malditos**. Lo único que conserva es el eco de una promesa. Explora un castillo interconectado, combate con precisión gótica y purifica los Libros para recuperar fragmentos de su pasado. Cada fragmento le devuelve también una habilidad que abre nuevas rutas. Al reunirlos todos descubre que ella murió hace muchos años: no lucha para revivirla, sino para reclamar el derecho a recordar y cumplir la promesa bajo **The Whispering Tree**.

| | |
|---|---|
| Género y cámara | Metroidvania 2D de acción y exploración gótica, vista lateral, cámara ortográfica |
| Público | Jugadores *core* de 16+ años, fans de *Symphony of the Night* y *Order of Ecclesia* |
| Plataformas y control | PC (Steam), teclado y gamepad `[ASSUMPTION]` |
| Duración | 6–8 h la historia, unas 10 h al 100 % `[ASSUMPTION]` |
| Motor | Unity 6.6 (6000.6.1f1) · URP 2D Renderer · C# |
| Alcance | Indie pequeño. Primero un *vertical slice* de The Sunken Archives |
| Referencias | **SotN:** backdash, castillo continuo, mapa por salas. **OoE:** absorber poderes de objetos del mundo (aquí: purificar libros). **Dead Cells:** pixel art pre-renderizado desde 3D |

## Pilares

1. **Recordar es poder.** Toda habilidad de progresión nace de un recuerdo purificado. No hay tiendas ni árboles de talento que den movilidad.
2. **Combate preciso y deliberado.** El movimiento no tiene inercia resbaladiza, los ataques comprometen al jugador y el backdash es la defensa central. No hay *dash* infinito ni cancelación libre de animaciones.
3. **El castillo es un libro.** Las cuatro zonas son "capítulos" de un único mapa continuo, con atajos que vuelven al inicio. No hay selector de niveles ni un *hub* con pantallas de carga.
4. **La finitud da valor.** El tono es melancólico, no *grimdark*. El final es aceptación, no resurrección ni fantasía de poder.

## Core loop

```
Explorar el castillo → topar con un obstáculo (abismo, muro alto, sello)
   → combatir a los guardianes de la zona → purificar el Libro Maldito
   → revivir un fragmento de memoria + ganar una habilidad
   → volver a zonas antes cerradas (backtracking) → explorar más hondo …
```

- **Segundos:** [movimiento](#movimiento-y-combate) sin inercia, salto de altura variable, backdash, combo de 3 golpes con *hitstop*.
- **Minutos:** recorrer salas, superar encuentros, encontrar *Páginas Sueltas* (lore y +PV máx.) y salas de guardado (*Atriles de Vela*).
- **Sesión:** un Libro Maldito mayor cada 45–90 min, cada uno con un jefe guardián, un recuerdo y una habilidad. El mapa se completa al volver con habilidades nuevas.

## Sistema de Libros Malditos (Cursed Tomes)

Un Libro Maldito es un tomo poseído por la tinta del Devorador. Pasa por tres estados:

1. **Sellado.** Dormido, rodeado de tinta. No recibe daño mientras viva su guardián: el jefe o una oleada de la sala.
2. **Corrompido.** Muerto el guardián, el libro flota y tiene *corrupción* (PV de purificación). Solo el ataque del jugador la reduce (`Team.Player`).
3. **Purificado.** Al llegar a 0 se dispara la secuencia de memoria:
   - *hitstop* grande (0,15 s), destello blanco-dorado y una explosión de páginas;
   - el juego se pausa y el **panel de memoria** narra el fragmento línea a línea, con ilustración y un acorde musical;
   - se conceden las habilidades del recuerdo y aparece un aviso ("Habilidad adquirida: …");
   - el contador de memorias avanza. Cuando todos los recuerdos marcados *requiredForTruth* están recuperados, se dispara la **Revelación**.

Hay dos tipos de recuerdo (`MemoryKind`):

- **Cursed Tome (mayor):** un recuerdo central de la historia, con habilidad de progresión y jefe. Son obligatorios.
- **Loose Page (menor):** lore opcional que da +PV máximos. Cuenta para el epílogo extendido `[ASSUMPTION]`.

### Libros mayores

| # | Libro | Dónde | Recuerdo | Habilidad | Qué abre |
|---|---|---|---|---|---|
| I | *Tome of Rain-Soaked Pages* | The Sunken Archives (jefe: *The Drowned Archivist*) | **Bajo el árbol.** Una conversación bajo el árbol: "No todo se gana avanzando". | **Backdash** | Esquiva defensiva. Pasar bajo *rastrillos que caen*, que solo se cruzan con la velocidad del backdash |
| II | *Tome of Unsent Letters* | Hall of Forgotten Vows (jefe: *The Oathbreaker Knight*) | **La promesa.** Ella ata una cinta roja en lo alto del árbol: "Prométeme que volveremos a vernos aquí". | **Double Jump** + **Page Glide** | Pozos verticales del Hall; abismos con corrientes de aire donde se planea |
| III | *Tome of Turning Gears* | The Clockwork Scriptorium (jefe: *The Scrivener Engine*) | **Caminos compartidos.** Aventuras juntos, mapas a carbón, estrellas con nombre: "Solo hay que saber cuándo lanzarse". | **Air Dash** | Huecos horizontales largos, engranajes con ritmo y *cortinas de tinta* que se atraviesan en dash. Da acceso al campanario del Hall |
| IV | *Tome of the Last Page* | Campanario del Hall of Forgotten Vows (solo con Air Dash) | **La verdad.** Volvió tarde: ella lo esperó bajo el árbol hasta su muerte, hace muchos años. | **Memory Resonance** | **Sellos de Memoria**: la puerta del Sanctum (en el fondo de los Archives) y salas secretas opcionales en todas las zonas |

**Movimiento de las habilidades** (los valores viven en `PlayerController`; ver [valores iniciales](#valores-iniciales)):

- **Backdash:** botón *Dash* en el suelo. Retroceso rápido sin girarse, con invulnerabilidad al inicio. Cancela la recuperación de un ataque.
- **Double Jump:** un salto extra en el aire, más bajo que el salto normal.
- **Page Glide:** pulsar *Salto* en el aire sin saltos restantes y mantenerlo. La caída se limita y la velocidad horizontal baja un poco.
- **Air Dash:** botón *Dash* en el aire, uno por salto. Trayectoria horizontal sin gravedad; se recarga al tocar suelo.
- **Memory Resonance:** *Interactuar* junto a un Sello de Memoria lo abre. Sin la habilidad, el sello rechaza al jugador.

## Zonas del castillo

```
                 [Campanario]──(Air Dash)
                      │
   [Clockwork     ]═══[Hall of Forgotten Vows]
   [Scriptorium   ]        │    (Double Jump)
        ║ ascensor          │
        ║ (Air Dash)        │
   [The Sunken Archives]────┘   ← inicio
        │
   (Sello · Memory Resonance)
        │
   [Sanctum of the Devourer] ──→ [The Whispering Tree] (epílogo)
```

| Zona | Fantasía | Mecánicas | Enemigos | Paleta |
|---|---|---|---|---|
| **The Sunken Archives** | Biblioteca inferior inundada, estanterías hundidas, luz de luna que entra por grietas | Salas con nivel de agua (más lento al nadar), estanterías que se derrumban, primer rastrillo de backdash | *Ink Drowned* (patrulla), *Paper Moths* (vuelo en enjambre), *Shelf Mimic* (emboscada) | Azul-verde frío, luna, velas escasas |
| **Hall of Forgotten Vows** | Catedral de juramentos rotos, vitrales, campanas, filas de velas | Grandes espacios verticales, plataformas de candelabro, campanas que aturden | *Hollow Vow Knight* (armadura con escudo), *Weeping Bell* (onda de sonido), *Candle Wraith* | Violeta profundo, oro viejo, velas cálidas |
| **The Clockwork Scriptorium** | Taller donde máquinas copian los recuerdos robados | Plataformas en movimiento con ritmo, péndulos, cortinas de tinta | *Quill Automaton* (lanza plumas), *Clock Hound* (carga), *Ink Golem* | Latón, sepia, chispas cálidas sobre negro |
| **Sanctum of the Devourer** | Biblioteca invertida sobre un mar de tinta, recuerdos flotando | Salas de recuerdos distorsionados que se rejuegan, plataformas que el Devorador "come" | *Memory Eaters*, ecos corrompidos de los jefes anteriores | Negro-tinta, blanco hueso, dorado de memoria |

**Jefe final, The Memory Devourer, en tres fases:**

1. **Hambre:** devora plataformas de la arena.
2. **Mimesis:** imita la silueta y la voz de ella usando el recuerdo IV.
3. **Olvido:** oscuridad total. El jugador usa Resonance para encender recuerdos-faro e iluminar la arena.

**Epílogo, The Whispering Tree:** no hay combate. Al amanecer el guerrero sale del castillo, camina hasta el árbol, sube la cinta roja a la rama más alta (Double Jump + Page Glide) y cumple la promesa: "Volví". Es la última vez que se usan las habilidades. Sigue la escena final y los créditos.

## Movimiento y combate

- **Movimiento:** velocidad horizontal instantánea (sin aceleración ni derrape), en el suelo y en el aire, como en SotN. La física corre a un *tick* fijo de 50 Hz.
- **Salto:** altura variable (soltar el botón corta la subida), caída más pesada que la subida, *coyote time* y *jump buffer* contados en ticks.
- **Combo:** tres golpes (barrido, corte, estocada). Cada golpe tiene fases de arranque, activa y recuperación, y un leve avance en el suelo. Pulsar durante el golpe encadena el siguiente. Un ataque en el suelo fija la posición; en el aire se conserva el control horizontal.
- **Hitstop:** cada impacto congela el juego unas centésimas: más en el tercer golpe y en la purificación de un libro.
- **Daño recibido:** retroceso diagonal, aturdimiento corto y 1 s de invulnerabilidad con parpadeo.

### Valores iniciales

La fuente de verdad es el código ([PlayerController.cs](Assets/_Project/Scripts/Player/PlayerController.cs), [PlayerCombat.cs](Assets/_Project/Scripts/Player/PlayerCombat.cs)). Las constantes de partida salen de `platformer/scripts/jump_tuner.py` (50 Hz, 1 tile = 1 unidad = 32 px). La columna **Medido** viene de una prueba en Play mode en Unity 6.6 sobre `Greybox_Test` (2026-12-08).

| Parámetro | Valor en código | Medido | Nota |
|---|---|---|---|
| Velocidad de carrera | 7 u/s | — | Instantánea |
| Salto completo | `jumpHeight` 3,8, `timeToApex` 0,38 s | **4,02 tiles** | El integrador recorta ~5 % y el *apex hang* (×0,75 bajo 3 u/s) suma ~12 %. Los niveles se diseñan con 4,0 |
| Toque corto | `jumpCut` 0,5 | 1,05 tiles | |
| Gravedad de caída | ×1,6; tope 20 u/s | — | 0,4 u por tick: no atraviesa suelos de 1 tile |
| Coyote / buffer | 0,1 s / 0,1 s → 5 ticks | — | |
| Double Jump | 3 u | 6,6 tiles en total (salto + doble) | |
| Page Glide | caída máx. 2,5 u/s | — | ×0,85 de velocidad horizontal |
| Backdash | 11 u/s con curva 1−t², 0,3 s; invulnerable 0,15 s | 2,09 u | |
| Air Dash | 15 u/s durante 0,18 s | ≈ 2,7 u (calculado) | |
| Combo (daño) | 10 / 12 / 18 | 3 golpes encadenados | *Hitstop* 0,05 / 0,06 / 0,10 s; purificación 0,15 s |

Para diseñar niveles: un hueco que se cruza con salto a máxima velocidad mide como mucho unos 4,8 tiles menos el ancho del colisionador. La ruta crítica no supera **4 tiles de hueco ni 3,5 tiles de altura**.

## Feature index

| Feature | Estado | Alcance | Resumen | Código |
|---|---|---|---|---|
| Movimiento del jugador | in progress | MVP | Máquina de estados con física estilo Castlevania; respawn en checkpoint | [Player/](Assets/_Project/Scripts/Player/) |
| Arco y Flecha de Luz | done | MVP | Arma a distancia (I / clic derecho / B): el Guardián saca el arco de la espalda, tensa y suelta (animaciones `shoot` y `shoot_air`, disparo a los 0,14 s); flecha dorada recta, 9 de daño, 0,22 s de espera, apunta ±30° con Arriba/Abajo (R(θ)) | [PlayerRangedAttack](Assets/_Project/Scripts/Player/PlayerRangedAttack.cs), [LightQuillProjectile](Assets/_Project/Scripts/Player/LightQuillProjectile.cs) |
| Ascensión del Guardián | done | MVP | Transformación (Q) con la Resonancia llena: 15 s, escala ×1,15 con rebote, aura escalada T(c)·S·T(−c), runas en órbita elíptica, estelas, onda de luz; daño ×1,5, velocidad +25 %/+20 %, daño recibido ×0,5, tres flechas perforantes en abanico | [PlayerTransformation](Assets/_Project/Scripts/Player/PlayerTransformation.cs), [ResonanceMeterUI](Assets/_Project/Scripts/UI/ResonanceMeterUI.cs) |
| Combo y hitstop | in progress | MVP | Tres golpes con fases e *hitstop* por evento; velocidad de ataque escalable | [PlayerCombat](Assets/_Project/Scripts/Player/PlayerCombat.cs), [HitStopController](Assets/_Project/Scripts/Combat/HitStopController.cs) |
| Libros Malditos y memorias | in progress | MVP | `MemorySO` + `MemoryManager` + `CursedTome` + `MemorySeal` con disolución animada | [Memories/](Assets/_Project/Scripts/Memories/) |
| Transformaciones geométricas 2D | in progress | MVP | Matrices homogéneas 3×3 (T·R·S): plataformas, libros, proyectiles, engranajes, runas, páginas orbitales, hojas y escalado del jefe | [GeometricTransform2D](Assets/_Project/Scripts/Core/GeometricTransform2D.cs) |
| Flujo de escenas | in progress | MVP | Menú → Intro → 3 niveles → Epílogo → Créditos, con fundidos automáticos | [SceneFlow](Assets/_Project/Scripts/Core/SceneFlow.cs), [LevelController](Assets/_Project/Scripts/Gameplay/LevelController.cs) |
| Checkpoints de vela | in progress | MVP | Encender la vela cura, guarda la posición y sube la luz 2D; una vela encendida vende una poción por 30 monedas (E) | [Checkpoint](Assets/_Project/Scripts/Gameplay/Checkpoint.cs), [PlayerProgress](Assets/_Project/Scripts/Gameplay/PlayerProgress.cs) |
| Objetos | in progress | MVP | Página Perdida (+20 vida máx.), Frasco de Éter (se guarda como poción), Fragmento de Reloj (+15 % vel. de ataque), Amuleto de Tinta (+25 % daño; uno en el Nivel 1 y otro en el 2) | [CollectibleItem](Assets/_Project/Scripts/Gameplay/CollectibleItem.cs) |
| Pociones | done | MVP | Se recogen y se guardan (empiezas con 1, máximo 5). R / LT en el suelo: animación `drink` de 0,76 s (destapa, bebe, cura 50 PV a los 0,30 s); saltar antes del trago cancela sin gastarla | [PlayerPotionUser](Assets/_Project/Scripts/Player/PlayerPotionUser.cs), [PlayerItemStates](Assets/_Project/Scripts/Player/States/PlayerItemStates.cs) |
| Dinero | done | MVP | Monedas que sueltan los enemigos (más las gárgolas, 60 el jefe), con rebote, imán y brillo; caducan a los 20 s. Se gastan en las velas | [LootDropper](Assets/_Project/Scripts/Gameplay/LootDropper.cs), [LootPickup](Assets/_Project/Scripts/Gameplay/LootPickup.cs) |
| Inventario | done | MVP | Tab / Select: cuadrícula de 8 casillas (pociones, monedas, objetos, recuerdos, espada, arco) con descripción; confirmar sobre la poción la bebe | [InventoryScreenUI](Assets/_Project/Scripts/UI/InventoryScreenUI.cs) |
| HUD de vida | done | MVP | Retrato del Guardián con marco dorado, barra con marcas cada 10 PV, color sano / herido / crítico, latido y viñeta roja con poca vida, destello al curar | [PlayerHealthBarUI](Assets/_Project/Scripts/UI/PlayerHealthBarUI.cs) |
| Dificultad | done | MVP | Fácil / Normal / Difícil en el Menú Principal, guardada en PlayerPrefs. Difícil: ×1,5 daño recibido, ×1,4 vida de enemigos y jefe, jefe ×1,35 más seguido. Fácil: ×0,7 / ×0,8 / ×0,85. Normal = valores originales | [Difficulty](Assets/_Project/Scripts/Core/Difficulty.cs) |
| Puntaje | done | MVP | Enemigo 100 (Espectro 150, Gárgola 200, jefe 2500), libro purificado 500, Página/Fragmento 150, Amuleto 200, Frasco 25, moneda 5, vela nueva 50; morir −200. Ganancias ×0,75 / ×1 / ×1,5 según dificultad. HUD arriba a la derecha, récord (PlayerPrefs) en el menú, puntaje final en los créditos | [ScoreManager](Assets/_Project/Scripts/Gameplay/ScoreManager.cs) |
| Inventario | done | MVP | HUD: iconos de Página, Fragmento y Amuleto con su cantidad. Pausa: inventario con el efecto acumulado, recuerdos, puntaje y dificultad | [ItemCounterUI](Assets/_Project/Scripts/UI/ItemCounterUI.cs), [PauseMenuUI](Assets/_Project/Scripts/UI/PauseMenuUI.cs) |
| UI y HUD | in progress | MVP | Vida, contadores, iconos de habilidad, minimapa por nivel, diálogos, avisos, pausa, barra del jefe | [UI/](Assets/_Project/Scripts/UI/) |
| Enemigos | in progress | MVP | Centinela (patrulla), Bibliotecario Espectral (dispara tinta), Caballero Gárgola (carga y salto) | [Enemies/](Assets/_Project/Scripts/Enemies/) |
| Jefe: Devorador de Memorias | in progress | MVP | Tajo, invocación en anillo y acercamiento; fase 2 al 50 % (escala ×2, tinte carmesí, temblor) | [MemoryDevourer](Assets/_Project/Scripts/Enemies/MemoryDevourer.cs) |
| Audio | in progress | MVP | Música con *crossfade* (el jefe cambia de tema en la fase 2), 36 SFX enganchados a eventos, gritos del Guardián y gruñidos del jefe por síntesis de formantes; todo sintetizado | [Audio/](Assets/_Project/Scripts/Audio/), [generate_audio_assets.py](Tools/generate_audio_assets.py) |
| Construcción automática | in progress | MVP | `Tools › Keeper of Memories › Build Full Game Setup` | [KeeperGameBuilder](Assets/_Project/Scripts/Editor/KeeperGameBuilder.cs) |
| Guardado en disco | idea | later | `MemoryManager.CaptureState` ya serializa; `PlayerProgress` vive en memoria | — |
| Mapa del castillo | idea | later | Mapa por salas que se revela al explorar | — |
| Sub-armas / equipo | idea | later | Ranuras al estilo SotN | — |

## Build del proyecto final (Graficación, 2026)

Versión jugable de principio a fin, más corta que el castillo completo descrito arriba. Las cuatro zonas se condensan en tres niveles:

| Escena | Contenido |
|---|---|
| `MainMenu` | Fondo gótico 640×360, título flotante, JUGAR / CRÉDITOS / SALIR. Panel de créditos: Materia Graficación; Alumno / Desarrollador Brandon Isai Dzul Cupul; Docente de la materia Genny Yesenia Cetina Marrufo; Proyecto The Keeper of Memories (2026) |
| `IntroStory` | 4 ilustraciones con paneo y zoom, texto a máquina, música melancólica, botón Saltar |
| `Castle_Demo` (Nivel 1) | Archivos. Libros I y II, Sello que pide *La promesa* (MEM_02), Archivista Ciego, 3 velas, plataforma móvil sobre el pozo, portal |
| `Level2_ClockworkScriptorium` | Engranajes, 3 plataformas móviles, 3 Espectros, 2 Gárgolas que guardan los Libros III y IV, Eco de Ella, Sello de Resonancia, portal |
| `Level3_SanctumOfTheDevourer` | Arena del jefe con vitrales rotos, pilares colosales y brasas |
| `Epilogue_WhisperingTree` | Amanecer: él acepta la muerte de ella y cumple la promesa bajo el árbol |
| `Credits` | Créditos con desplazamiento; vuelve al menú |

Transformaciones visibles: **traslación** (plataformas oscuras, libros flotantes, proyectiles de tinta con trayectoria senoidal), **rotación** (engranajes, círculo de runas del Sello, páginas orbitando al Espectro, hojas que caen), **escalado** (fase 2 del jefe ×2 con temblor de cámara, tinte carmesí, aura mayor y ataques de más alcance; pulso de los objetos).

## Milestones

1. **M1, greybox del core loop:** movimiento, combo, un Libro, un Sello y un enemigo en `Greybox_Test`. *Hecho cuando* se purifica el Libro I, aparece el recuerdo y el backdash funciona sin que nadie lo explique.
2. **M2, vertical slice:** The Sunken Archives completa con arte final, jefe y guardado. *Hecho cuando* un jugador nuevo termina la zona en 40–60 min.
3. **M3, castillo completo:** las cuatro zonas en greybox y conectadas.
4. **M4, contenido y pulido:** arte final, audio, jefes y epílogo.

## Decisions

| ID | Fecha | Decisión | Alternativas | Por qué | Afecta |
|---|---|---|---|---|---|
| D-001 | 2026-12-07 | Unity 6.6 con URP 2D Renderer | Godot 4 | Ya instalado; luces 2D con normal maps para el look gótico | Todo |
| D-002 | 2026-12-07 (rev. 2026-12-12) | Pixel art pre-renderizado desde Blender, 32 PPU lógicos; personajes y objetos a 3× (96 px por unidad) y Pixel Perfect Camera sin *grid snapping* para conservar el detalle | HD pintado a mano; pixel art manual | Animación 3D reutilizable con look retro coherente | [Pipeline](BLENDER_PIPELINE.md) |
| D-003 | 2026-12-07 | `Rigidbody2D` dinámico, gravedad 0 y gravedad propia escribiendo `linearVelocity` | `Rigidbody2D` cinemático + `Slide`; `CharacterController` propio | Control total de la sensación de juego sin perder las colisiones del motor | Player |
| D-004 | 2026-12-07 | Las habilidades solo vienen de recuerdos (`MemorySO.grantedAbilities`) | Objetos sueltos; tienda | Pilar 1 | Memories, Player |
| D-005 | 2026-12-07 | Eventos estáticos por dominio (`MemoryEvents`, `CombatEvents`, `PlayerEvents`) y `MemoryManager` persistente | Canales de eventos con ScriptableObject | Cero cableado en el Inspector y orden de `Awake` irrelevante. Se puede migrar a canales SO si el equipo crece | Arquitectura |
| D-006 | 2026-12-08 | Transformaciones con matrices 3×3 propias que se descomponen al `Transform` | Animaciones de Unity; DOTween | La materia exige mostrar traslación, rotación y escalado de forma explícita y componible | Core, Enemies |
| D-007 | 2026-12-08 | Libros III y IV en el Nivel 2; el Sello del Nivel 1 pide MEM_02 | Los 4 libros en el Nivel 1 | Reparte la progresión entre los tres niveles de la build final | Niveles |
| D-008 | 2026-12-08 | Escenas generadas por código (`KeeperGameBuilder`) | Escenas montadas a mano | Reproducibles y reconstruibles tras cualquier cambio de arte | Editor |

## Open questions

- **Supuestos por confirmar:** plataformas (PC/Steam); duración; nombres propios (ella no tiene nombre hasta la Revelación; ¿cómo se llama?); si las Páginas Sueltas desbloquean un epílogo extendido.
- **Riesgos:**
  - ¿El backdash como habilidad desbloqueable resulta raro para fans de SotN, donde viene de serie? → probarlo en M1; la alternativa es darlo de inicio y que el Libro I conceda otra cosa.
  - ¿El combo de 3 golpes + backdash basta para 8 h de combate? → medirlo en M2 y considerar sub-armas.
  - El pipeline pre-renderizado escala mal si hay muchos enemigos únicos → limitar a 4–5 por zona y reutilizar *rigs*.

## Change log

**0.1 (2026-12-07):** primer borrador; arquitectura C# inicial en `Assets/_Project/`.

**0.2 (2026-12-08):** build completa del proyecto final de Graficación: transformaciones geométricas 2D, menú, intro, Niveles 2 y 3, jefe, epílogo, créditos, audio sintetizado, HUD, checkpoints y objetos.

**0.3 (2026-12-08):** selector de dificultad en el menú, Amuleto de Tinta (nuevo ítem modelado en Blender) y el texto del diálogo se ajusta solo a la caja.

**0.4 (2026-12-08):** corregido: en el Nivel 1 las paredes del abismo no tenían colisión bajo y = −1 (el jugador caía al vacío); ahora el colisionador llega hasta donde se dibuja el ladrillo y hay red de seguridad si se sale del mapa. Nuevo: puntaje, inventario con iconos y en la pausa, Libros Malditos que giran en reposo y rediseño del Eco de Ella (más legible y casi opaca).

**0.5 (2026-12-08):** sonido de movimiento: pasos al correr, tajo pesado en el tercer golpe, corte ascendente, picada y onda de choque, planeo. Gritos del Guardián (ataque, salto, dash, daño, muerte) sintetizados por formantes, sin grabaciones. Nueva música del jefe: Re menor épico a 160 BPM con coro, guitarra saturada y galope; en la fase 2 cambia a una versión más rápida y un semitono más alta con doble bombo.

**0.6 (2026-12-08):** Ascensión del Guardián (transformación con barra de Resonancia) y Pluma de Luz (arma a distancia), con sonidos y grito propios. Créditos: Docente de la materia Genny Yesenia Cetina Marrufo.

**0.7 (2026-12-09):** las frases del Guardián en el epílogo ahora usan la voz del canal Compilando Vida (perfil Voicebox «compilando-vida»); el narrador y el Eco de Ella conservan la voz femenina clonada («Keeper Narrador»). Más sonido: pasos de bota en cuatro variantes y más audibles, tres cortes de espada que se alternan en el combo, choque metálico cada vez que la espada acierta, y pisadas de armadura del Caballero Gárgola (al patrullar, embestir y caer) y del Devorador (más graves en la fase 2), que se apagan con la distancia. Créditos: se quitó la línea de la voz del Guardián.

**0.8 (2026-12-12):** personajes renderizados a 3× de detalle con contorno más grueso; el Guardián usa arco y Flecha de Luz (antes Pluma de Luz) con aljaba y arco a la espalda; pociones que se guardan y animación de beber; monedas y tienda en las velas; pantalla de inventario; HUD de vida con retrato y marcas.
