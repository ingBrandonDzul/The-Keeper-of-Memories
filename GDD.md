# The Keeper of Memories — Game Design Document

**Versión:** 0.9 · **Actualizado:** 2026-12-13 · [Features](#feature-index) · [Decisiones](#decisions) · [Change log](#change-log) · [Pipeline de arte](BLENDER_PIPELINE.md)

## Resumen

Un guerrero despierta sin memoria en una cabaña en ruinas de **Oakhaven**, la aldea a los pies del Castillo-Biblioteca donde **The Memory Devourer** encerró los recuerdos más valiosos de la humanidad en **Libros Malditos**. Lo único que conserva es el eco de una promesa. Explora un castillo interconectado, combate con precisión gótica y purifica los Libros para recuperar fragmentos de su pasado. Cada fragmento le devuelve también una habilidad que abre nuevas rutas. Al reunirlos todos descubre que ella murió hace muchos años: no lucha para revivirla, sino para reclamar el derecho a recordar y cumplir la promesa bajo **The Whispering Tree**.

| | |
|---|---|
| Género y cámara | Metroidvania 2D de acción y exploración gótica, vista lateral, cámara ortográfica |
| Público | Jugadores *core* de 16+ años, fans de *Symphony of the Night* y *Order of Ecclesia* |
| Plataformas y control | PC (Steam), teclado y gamepad `[ASSUMPTION]` |
| Duración | 6–8 h la historia, unas 10 h al 100 % con misiones, amuletos y backtracking `[ASSUMPTION]` |
| Motor | Unity 6.6 (6000.6.1f1) · URP 2D Renderer · C# |
| Alcance | Indie pequeño con estructura comercial para Steam: Hub (Oakhaven), bosque, castillo y epílogo, con RPG ligero (amuletos, armas, misiones) |
| Referencias | **SotN:** backdash, castillo continuo, mapa por salas. **OoE:** absorber poderes de objetos del mundo (aquí: purificar libros). **Dead Cells:** pixel art pre-renderizado desde 3D |

## Pilares

1. **Recordar es poder.** Toda habilidad de progresión nace de un recuerdo purificado. No hay tiendas ni árboles de talento que den movilidad.
2. **Combate preciso y deliberado.** El movimiento no tiene inercia resbaladiza, los ataques comprometen al jugador y el backdash es la defensa central. No hay *dash* infinito ni cancelación libre de animaciones.
3. **El mundo es un libro.** Aldea, bosque y castillo son "capítulos" enlazados por portales con punto de llegada, con atajos que vuelven al inicio. No hay selector de niveles: la Aldea de Oakhaven es el único *hub*, un lugar seguro al que se vuelve caminando (ver [D-009](#decisions)).
4. **La finitud da valor.** El tono es melancólico, no *grimdark*. El final es aceptación, no resurrección ni fantasía de poder.

## Core loop

```
Explorar el castillo → topar con un obstáculo (abismo, muro alto, sello)
   → combatir a los guardianes de la zona → purificar el Libro Maldito
   → revivir un fragmento de memoria + ganar una habilidad
   → volver a zonas antes cerradas (backtracking) → explorar más hondo …

Bucle del Hub:
Bosque / castillo → recoger Hierro Estelar, Flores de Luna, monedas y objetos de misión
   → volver a Oakhaven → entregar misiones, forjar el arma, mejorar las pociones
   → equipar amuletos → salir más fuerte hacia la siguiente zona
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

## Mundo ampliado (v0.9)

```
[MainMenu] → [IntroStory] → [Village_Oakhaven] ⇄ [Forest_WhisperingWoods] ⇄ [Castle_Demo] → [Level2_ClockworkScriptorium]
                               Nivel 0 (Hub)       Nivel I                    Nivel II        Nivel III
                                                                                   → [Level3_SanctumOfTheDevourer] → [Epilogue_WhisperingTree] → [Credits]
                                                                                       Nivel IV                        vuelta al Árbol
```

Los portales llevan un `targetSpawnId`: se llega al [SpawnPoint](Assets/_Project/Scripts/Gameplay/SpawnPoint.cs) del mismo nombre en la escena destino (de la Aldea al bosque, del bosque al castillo y de vuelta). `SceneNames.Next` salta las escenas que no estén en Build Settings.

| Zona | Fantasía | Contenido | Backtracking |
|---|---|---|---|
| **Nivel 0 · La Aldea de Oakhaven** (`Village_Oakhaven`, Hub) | Aldea melancólica al anochecer, casas de piedra y entramado, faroles, puente de piedra sobre un arroyo, la silueta del castillo al fondo | Cabaña en ruinas donde despierta el Guardián (vela de guardado), **Bram el Herrero**, **Ilse la Herbolaria**, **Marta la Aldeana** y **Tobías el Anciano** con misiones; cofres; portal al bosque | Pasarela alta sobre los tejados con la *Pluma del Escriba*: solo con Doble Salto (se trae del castillo) |
| **Nivel I · El Bosque de los Susurros** (`Forest_WhisperingWoods`) | Bosque gótico entre la aldea y el castillo, troncos colosales, setas luminosas, tumbas, niebla | **Root Stalkers** (raíces con cráneo de ciervo que emergen del suelo), un Espectro, Hierro Estelar ×6, Flores de Luna ×6, el Relicario, cofres (Guadaña de Ceniza, Eco de Espinas, Sello del Juramento), 3 velas, Libros Malditos errantes, portales a la Aldea y al castillo | **Árbol de los Susurros**: la copa (hojas doradas y rojizas, la cinta roja) está a 5,5 u sobre la rama baja: hace falta el Doble Salto. Arriba: ranura de amuleto y *Corazón de Hierro* |
| **Nivel II–IV** | Castillo existente: Archivos Hundidos, Scriptorium de Engranajes, Santuario del Devorador | Sin cambios de trazado; los Archivos tienen portal de vuelta al bosque | Volver al Árbol y a la Aldea con Doble Salto y Air Dash |
| **Epílogo** | Vuelta al Árbol de los Susurros al amanecer | Sin cambios | — |

## RPG ligero: amuletos, armas, misiones y habitantes

Ninguno de estos sistemas da habilidades de movilidad nuevas (pilar 1): mejoran números, no abren caminos.

### Amuletos (`CharmSO` + `CharmManager`)

Se equipan desde el Inventario (casilla de la espada → *Equipo y amuletos*). Empiezas con **3 ranuras** y llegas a **8** (cofres y misiones). Cada amuleto cuesta ranuras; los efectos se aplican directamente al `PlayerController`, `PlayerCombat`, `Health` y `PlayerProgress`.

| Amuleto | Ranuras | Efecto | Dónde |
|---|---|---|---|
| Cinta Roja Desgastada | 1 | +30 % alcance del backdash y del air dash | Cofre junto al pozo de Oakhaven |
| Pluma del Escriba | 2 | +20 % velocidad de ataque | Pasarela alta de Oakhaven (Doble Salto) |
| Lágrima de Ámbar | 2 | Regenera 0,5 PV/s tras 3 s sin recibir daño | Misión *El Relicario de la Aldeana* |
| Eco de Espinas | 2 | Al recibir daño, onda de espinas de 15 de daño (radio 2,5) | Cofre en una raíz del bosque |
| Sello del Juramento | 3 | +10 % daño y +40 % monedas | Cofre al final del bosque |
| Corazón de Hierro | 3 | +30 PV máx. y −15 % daño recibido | Cima del Árbol de los Susurros |

### Armas (`WeaponSO` + `WeaponSystem`)

Se cambia en tiempo real con **C / R3** (no durante un ataque) o desde el Inventario. Cada arma escala el combo de 3 golpes del Guardián (daño, velocidad, alcance del hitbox, hitstop y empuje respecto a la espada base). El Herrero la forja hasta +5 (+12 % de daño por nivel).

| Arma | Daño | Velocidad | Alcance | Hitstop | Empuje | Dónde |
|---|---|---|---|---|---|---|
| Espada del Juramento | 10 | ×1,0 | 1,8 u | 0,05 s | 3,5 | Desde el inicio |
| Guadaña de Ceniza | 14 | ×0,75 | 2,9 u | 0,08 s | 6 | Cofre bajo el arco de raíces del bosque |
| Dagas de Plata | 6 | ×1,6 | 1,1 u | 0,03 s | 2 | Misión *Hierro Estelar para el Herrero* |

### Misiones (`QuestSO` + `QuestManager`)

Desacopladas por eventos: `MaterialBag.ItemAdded` (recoger), `CombatEvents.EnemyKilled` + `QuestTarget` (derrotar) y la entrega en el NPC. Estados: sin empezar → activa → lista para entregar (`?` sobre el NPC) → completada. Diario en *Equipo y amuletos*.

| Misión | Da | Objetivo | Recompensa |
|---|---|---|---|
| El Relicario de la Aldeana | Marta | Entregar el Relicario (bosque, junto a las tumbas) | 120 monedas + Lágrima de Ámbar |
| Hierro Estelar para el Herrero | Bram | Reunir 3 Hierro Estelar | 80 monedas + Dagas de Plata |
| Flores de Luna para la Herbolaria | Ilse | Reunir 4 Flores de Luna | 100 monedas + 1 poción más en la bolsa |
| Raíces Inquietas | Tobías | Derrotar 5 Root Stalkers | 150 monedas + 1 ranura de amuleto |

### Habitantes (`NPCInteractable`)

- **Herrero:** forja el arma equipada (60 + 45 monedas por nivel y 1 Hierro Estelar desde el +2).
- **Herbolaria:** +1 poción de capacidad (80 + 60 monedas por nivel y 1 Flor de Luna; hasta +3), +15 PV de curación por poción (60 + 40 por nivel; hasta +3) y rellenar la bolsa.
- **Aldeanos:** conversación y misión. Sobre la cabeza: `!` misión nueva, `?` lista para entregar.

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
| Flujo de escenas | in progress | MVP | Menú → Intro → Aldea → Bosque → 3 niveles del castillo → Epílogo → Créditos, con fundidos automáticos | [SceneFlow](Assets/_Project/Scripts/Core/SceneFlow.cs), [LevelController](Assets/_Project/Scripts/Gameplay/LevelController.cs) |
| Velas de descanso | done | MVP | E en una vela: cura por completo, rellena las pociones, fija el punto de reaparición y guarda la partida en disco; destello cálido, luz 2D y sonido. Sustituye a la tienda de pociones de la 0.8 | [RestCandle](Assets/_Project/Scripts/Gameplay/RestCandle.cs), [PlayerProgress](Assets/_Project/Scripts/Gameplay/PlayerProgress.cs) |
| Objetos | in progress | MVP | Página Perdida (+20 vida máx.), Frasco de Éter (se guarda como poción), Fragmento de Reloj (+15 % vel. de ataque), Amuleto de Tinta (+25 % daño; uno en el Nivel 1 y otro en el 2) | [CollectibleItem](Assets/_Project/Scripts/Gameplay/CollectibleItem.cs) |
| Pociones | done | MVP | Se recogen y se guardan (empiezas con 1, máximo 5). R / LT en el suelo: animación `drink` de 0,76 s (destapa, bebe, cura 50 PV a los 0,30 s); saltar antes del trago cancela sin gastarla | [PlayerPotionUser](Assets/_Project/Scripts/Player/PlayerPotionUser.cs), [PlayerItemStates](Assets/_Project/Scripts/Player/States/PlayerItemStates.cs) |
| Dinero | done | MVP | Monedas que sueltan los enemigos (más las gárgolas, 60 el jefe), con rebote, imán y brillo; caducan a los 20 s. Se gastan en las velas | [LootDropper](Assets/_Project/Scripts/Gameplay/LootDropper.cs), [LootPickup](Assets/_Project/Scripts/Gameplay/LootPickup.cs) |
| Inventario | done | MVP | Tab / Select: cuadrícula de 8 casillas (pociones, monedas, objetos, recuerdos, espada, arco) con descripción; confirmar sobre la poción la bebe | [InventoryScreenUI](Assets/_Project/Scripts/UI/InventoryScreenUI.cs) |
| HUD de vida | done | MVP | Retrato del Guardián con marco dorado, barra con marcas cada 10 PV, color sano / herido / crítico, latido y viñeta roja con poca vida, destello al curar | [PlayerHealthBarUI](Assets/_Project/Scripts/UI/PlayerHealthBarUI.cs) |
| Dificultad | done | MVP | Fácil / Normal / Difícil en el Menú Principal, guardada en PlayerPrefs. Difícil: ×1,5 daño recibido, ×1,4 vida de enemigos y jefe, jefe ×1,35 más seguido. Fácil: ×0,7 / ×0,8 / ×0,85. Normal = valores originales | [Difficulty](Assets/_Project/Scripts/Core/Difficulty.cs) |
| Puntaje | done | MVP | Enemigo 100 (Espectro 150, Gárgola 200, jefe 2500), libro purificado 500, Página/Fragmento 150, Amuleto 200, Frasco 25, moneda 5, vela nueva 50; morir −200. Ganancias ×0,75 / ×1 / ×1,5 según dificultad. HUD arriba a la derecha, récord (PlayerPrefs) en el menú, puntaje final en los créditos | [ScoreManager](Assets/_Project/Scripts/Gameplay/ScoreManager.cs) |
| Inventario | done | MVP | HUD: iconos de Página, Fragmento y Amuleto con su cantidad. Pausa: inventario con el efecto acumulado, recuerdos, puntaje y dificultad | [ItemCounterUI](Assets/_Project/Scripts/UI/ItemCounterUI.cs), [PauseMenuUI](Assets/_Project/Scripts/UI/PauseMenuUI.cs) |
| UI y HUD | in progress | MVP | Vida, contadores, iconos de habilidad, minimapa y mapa completo, diálogos, avisos, pausa, barra del jefe | [UI/](Assets/_Project/Scripts/UI/) |
| Enemigos | in progress | MVP | Centinela (patrulla), Bibliotecario Espectral (dispara tinta), Caballero Gárgola (carga y salto) | [Enemies/](Assets/_Project/Scripts/Enemies/) |
| Jefe: Devorador de Memorias | in progress | MVP | Tajo, invocación en anillo y acercamiento; fase 2 al 50 % (escala ×2, tinte carmesí, temblor) | [MemoryDevourer](Assets/_Project/Scripts/Enemies/MemoryDevourer.cs) |
| Audio | in progress | MVP | Música con *crossfade* (el jefe cambia de tema en la fase 2), 36 SFX enganchados a eventos, gritos del Guardián y gruñidos del jefe por síntesis de formantes; todo sintetizado | [Audio/](Assets/_Project/Scripts/Audio/), [generate_audio_assets.py](Tools/generate_audio_assets.py) |
| Construcción automática | in progress | MVP | `Tools › Keeper of Memories › Build Full Game Setup` y `Build Expanded World` (solo Aldea, Bosque, datos RPG y enlaces) | [KeeperGameBuilder](Assets/_Project/Scripts/Editor/KeeperGameBuilder.cs) |
| Guardado en disco | done | MVP | JSON en `Application.persistentDataPath` (escritura atómica): escena, vela, vida, pociones, recuerdos, sellos, amuletos, armas, misiones, materiales, puntaje, salas visitadas y tiempo. Se guarda al descansar y al vencer un jefe. CONTINUAR en el menú solo si hay partida | [SaveSystem](Assets/_Project/Scripts/Core/SaveSystem.cs) |
| Mapa y exploración | done | MVP | Salas (`MapRoomZone`) registradas por el constructor en `KeeperWorldMap.asset`; minimapa arriba a la derecha con % de exploración; mapa completo con **M** / L3: velas, jefes pendientes, sellos, rejas y cortinas, % por zona | [MapSystem](Assets/_Project/Scripts/Gameplay/MapSystem.cs), [MinimapUI](Assets/_Project/Scripts/UI/MinimapUI.cs), [MapCatalogSO](Assets/_Project/Scripts/Gameplay/MapCatalogSO.cs) |
| Jefe de zona: Guardián de Raíces | done | MVP | Bosque. 300 PV. Golpe de raíces (línea de púas), embestida que lo aturde contra la reja; furia al 50 %: anillo de raíces y una púa bajo el jugador cada 3 s | [RootWarden](Assets/_Project/Scripts/Enemies/RootWarden.cs), [RootSpikeHazard](Assets/_Project/Scripts/Enemies/RootSpikeHazard.cs) |
| Jefe de zona: Autómata Perjuro | done | MVP | Scriptorium. 340 PV. Escudo frontal (20 % de daño); 5 golpes bloqueados rompen la guardia 2,6 s (×1,25). Tajo pesado (doble en fase 2) y salto aplastante | [OathbreakerAutomaton](Assets/_Project/Scripts/Enemies/OathbreakerAutomaton.cs) |
| Arenas de jefe | done | MVP | Rejas que bajan al entrar y suben al vencer; barra grande con subtítulo; recompensa de monedas, puntaje y una ranura de amuleto | [BossArena](Assets/_Project/Scripts/Gameplay/BossArena.cs), [ZoneBoss](Assets/_Project/Scripts/Enemies/ZoneBoss.cs), [BossHealthBarUI](Assets/_Project/Scripts/UI/BossHealthBarUI.cs) |
| Laberinto Metroidvania | done | MVP | Bosque, Nivel 1 y Nivel 2 con muros agrietados (3 golpes), rejas de un sentido con palanca, cortinas de tinta (Dash Aéreo), sellos de Resonancia y zonas de Doble Salto | [BreakableWall](Assets/_Project/Scripts/Gameplay/BreakableWall.cs), [OneWayGate](Assets/_Project/Scripts/Gameplay/OneWayGate.cs), [GateLever](Assets/_Project/Scripts/Gameplay/GateLever.cs), [InkCurtain](Assets/_Project/Scripts/Gameplay/InkCurtain.cs), [Metroidvania](Assets/_Project/Scripts/Editor/KeeperGameBuilder.Metroidvania.cs) |
| Finales | done | MVP | Normal: recupera su nombre y mira el castillo libre. Verdadero (4 recuerdos y 2 misiones): amanecer extendido con el Eco de Ella y Emblema del Alba en el menú. Altar en el Santuario que dice el progreso | [EndingConditions](Assets/_Project/Scripts/Gameplay/EndingConditions.cs), [EpilogueController](Assets/_Project/Scripts/Gameplay/EpilogueController.cs), [EndingShrine](Assets/_Project/Scripts/Gameplay/EndingShrine.cs) |
| Hub: Aldea de Oakhaven | done | MVP | Nivel 0: cabaña en ruinas, 4 habitantes, cofres, puente, portal al bosque | [ExpandedWorld](Assets/_Project/Scripts/Editor/KeeperGameBuilder.ExpandedWorld.cs) |
| Bosque de los Susurros | done | MVP | Nivel I: Root Stalkers, materiales de misión, Árbol de los Susurros con copa de Doble Salto | [ExpandedWorld](Assets/_Project/Scripts/Editor/KeeperGameBuilder.ExpandedWorld.cs), [RootStalker](Assets/_Project/Scripts/Enemies/RootStalker.cs) |
| Portales con punto de llegada | done | MVP | `LevelExit.targetSpawnId` + `SpawnPoint` para ir y volver entre escenas | [SpawnPoint](Assets/_Project/Scripts/Gameplay/SpawnPoint.cs), [LevelExit](Assets/_Project/Scripts/Gameplay/LevelExit.cs) |
| Amuletos | done | MVP | 6 amuletos, 3–8 ranuras, efectos aplicados al jugador | [CharmSO](Assets/_Project/Scripts/Equipment/CharmSO.cs), [CharmManager](Assets/_Project/Scripts/Equipment/CharmManager.cs) |
| Armas | done | MVP | Espada, Guadaña y Dagas; cambio con C / R3; forja hasta +5 | [WeaponSO](Assets/_Project/Scripts/Equipment/WeaponSO.cs), [WeaponSystem](Assets/_Project/Scripts/Equipment/WeaponSystem.cs) |
| Misiones | done | MVP | Recoger, derrotar y entregar; 4 misiones de Oakhaven | [Quests/](Assets/_Project/Scripts/Quests/) |
| Habitantes y servicios | done | MVP | Herrero (forja), Herbolaria (pociones), aldeanos con misiones; menú de elecciones | [NPCInteractable](Assets/_Project/Scripts/Gameplay/NPCInteractable.cs), [ChoiceMenuUI](Assets/_Project/Scripts/UI/ChoiceMenuUI.cs), [EquipmentMenuUI](Assets/_Project/Scripts/UI/EquipmentMenuUI.cs) |
| Cofres y materiales | done | MVP | Cofres que recuerdan si se abrieron; Hierro Estelar, Flor de Luna, Relicario | [EquipmentChest](Assets/_Project/Scripts/Gameplay/EquipmentChest.cs), [MaterialBag](Assets/_Project/Scripts/Gameplay/MaterialBag.cs), [QuestItemPickup](Assets/_Project/Scripts/Gameplay/QuestItemPickup.cs) |
| Cámara y parallax OpenWorld | in progress | MVP | Fase 1 de la expansión OpenWorld: cámara con más aire (desfase 2,5), adelanto horizontal de 2,5 u, mirada al caer y con Arriba/Abajo; `CameraZone` encuadra las arenas de los jefes de zona; parallax de 4 capas (lejana 0,9, media 0,6, cercana 0,3 con franja de base y primer plano −0,25 casi negro, translúcido y pegado al borde); el Santuario ya no tiene la cámara fija en vertical | [CameraFollow2D](Assets/_Project/Scripts/Core/CameraFollow2D.cs), [CameraZone](Assets/_Project/Scripts/Core/CameraZone.cs), [OpenWorld](Assets/_Project/Scripts/Editor/KeeperGameBuilder.OpenWorld.cs) |

## Build del proyecto final (Graficación, 2026)

Versión jugable de principio a fin, más corta que el castillo completo descrito arriba. Las cuatro zonas del castillo se condensan en tres niveles, precedidos por la Aldea y el Bosque:

| Escena | Contenido |
|---|---|
| `MainMenu` | Fondo gótico 640×360, título flotante, JUGAR / CRÉDITOS / SALIR. Panel de créditos: Materia Graficación; Alumno / Desarrollador Brandon Isai Dzul Cupul; Docente de la materia Genny Yesenia Cetina Marrufo; Proyecto The Keeper of Memories (2026) |
| `IntroStory` | 4 ilustraciones con paneo y zoom, texto a máquina, música melancólica, botón Saltar |
| `Village_Oakhaven` (Nivel 0, Hub) | Cabaña en ruinas, Herrero, Herbolaria, Aldeana y Anciano con misiones, 3 cofres, puente de piedra, portal al bosque |
| `Forest_WhisperingWoods` (Nivel I) | 7 Root Stalkers, materiales de misión, 6 cofres, Árbol de los Susurros (copa con Doble Salto), portales a la Aldea y al castillo |
| `Castle_Demo` (Nivel II) | Archivos. Libros I y II, Sello que pide *La promesa* (MEM_02), Archivista Ciego, 3 velas, plataforma móvil sobre el pozo, portal |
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
| D-009 | 2026-12-13 | La Aldea de Oakhaven es un *hub* (revisa el pilar 3) | Castillo continuo sin hub | Una estructura comercial de 6–10 h necesita un lugar seguro para gastar monedas, entregar misiones y mejorar equipo | Niveles, SceneFlow |
| D-010 | 2026-12-13 | RPG ligero (amuletos, armas, misiones) sin habilidades de movilidad | Árbol de talentos; tienda de habilidades | Da progresión y razones para volver sin romper el pilar 1 | Equipment, Quests |
| D-011 | 2026-12-13 | Amuletos, armas y misiones como ScriptableObjects en `Resources/` con estado estático y eventos | Canales SO cableados en el Inspector | Sigue D-005: cero cableado, se reinician con `RuntimeInitializeOnLoadMethod` | Arquitectura |
| D-012 | 2026-12-13 | El Epílogo sigue entre el Santuario y los Créditos | Volver al Árbol del bosque con una escena nueva | Ya funciona y es la vuelta al Árbol de los Susurros | Flujo de escenas |
| D-013 | 2026-12-13 | El mapa completo va en **M** (L3 en mando) | Tab | Tab ya abre el inventario | UI, Input |
| D-014 | 2026-12-13 | Descansar en una vela es gratis y rellena las pociones; desaparece la tienda de la vela | Mantener la venta por 30 monedas | Las velas son ahora el punto de guardado; las monedas se gastan en la Aldea | RestCandle, economía |
| D-015 | 2026-12-13 | Salas del mapa como triggers en la escena, catalogadas por el constructor en un ScriptableObject | Mapa dibujado a mano | El mapa no se desincroniza nunca de la geometría al regenerar escenas (D-008) | MapSystem, Editor |
| D-016 | 2026-12-13 | El final verdadero pide 4 recuerdos y 2 misiones completadas | Solo recuerdos; 100 % de mapa | Premia explorar y ayudar a la Aldea sin exigir completarlo todo | Epílogo |
| D-017 | 2026-12-17 | La expansión OpenWorld se añade con pasadas del constructor que reabren las escenas y crean su propio raíz (`--- OpenWorld ---`), sin tocar la geometría ni los IDs | Reescribir `BuildVillage`/`BuildForest`; editar escenas a mano | Cada fase se puede repetir y deshacer sin romper la generación automática (D-008) ni las partidas guardadas | Editor, niveles |

## Open questions

- **Supuestos por confirmar:** plataformas (PC/Steam); duración; nombres propios (ella no tiene nombre hasta la Revelación; ¿cómo se llama?); si las Páginas Sueltas desbloquean un epílogo extendido.
- **¿Cuál es el nombre del Guardián?** El final normal dice que lo recupera, pero el texto aún no lo pronuncia.
- **Voz de los finales:** las 3 frases nuevas del final verdadero y las 6 del final normal no tienen locución de Voicebox todavía.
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

**0.9 (2026-12-13):** estructura comercial: Aldea de Oakhaven (Hub, Nivel 0) y Bosque de los Susurros (Nivel I) antes del castillo, con portales de ida y vuelta y puntos de llegada. Amuletos (6, de 3 a 8 ranuras), armas intercambiables (Espada, Guadaña, Dagas; tecla C), misiones por eventos (4), Herrero y Herbolaria, cofres y materiales. Enemigo nuevo: Root Stalker. Tilesets de la Aldea Gótica y del Bosque, el Árbol de los Susurros y cuatro aldeanos renderizados en Blender. Menú `Build Expanded World`.

**0.8 (2026-12-12):** personajes renderizados a 3× de detalle con contorno más grueso; el Guardián usa arco y Flecha de Luz (antes Pluma de Luz) con aljaba y arco a la espalda; pociones que se guardan y animación de beber; monedas y tienda en las velas; pantalla de inventario; HUD de vida con retrato y marcas.

**1.0 (2026-12-13):** profundidad Metroidvania para Steam. Guardado en disco con CONTINUAR en el menú; velas de descanso que curan, rellenan pociones y guardan. Minimapa con % de exploración y mapa completo (M). Dos jefes de zona renderizados en Blender con normal maps: Guardián de Raíces (Bosque) y Autómata Perjuro (Scriptorium), con arenas de rejas y barra de jefe grande. Bosque, Nivel 1 y Nivel 2 rediseñados como laberintos: cavernas, galerías altas, criptas, muros secretos, rejas con palanca, cortinas de tinta y sellos de Resonancia. Final normal y final verdadero con Emblema del Alba.

**1.1 (2026-12-17):** expansión OpenWorld, Fase 1. Cámara con más espacio sobre el Guardián, adelanto horizontal mayor, mirada vertical (al caer y manteniendo Arriba/Abajo quieto) y zonas de cámara que encuadran las arenas del Guardián de Raíces y del Autómata Perjuro. Parallax de 4 capas en la Aldea, el Bosque y los tres niveles del castillo: siluetas medias y cercanas con franjas de base y un primer plano oscuro que asoma por el borde de la pantalla (y por arriba en el Bosque). La cámara del Santuario puede subir 1 u. Menú `OpenWorld: cámara y parallax (solo esta pasada)`.
