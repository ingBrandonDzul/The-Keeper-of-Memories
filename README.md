# The Keeper of Memories

Metroidvania 2D gótico de acción y aventura. Proyecto final de **Graficación** (2026).

- **Alumno / Desarrollador:** Brandon Isai Dzul Cupul
- **Docente de la materia:** Genny Yesenia Cetina Marrufo

## Cómo abrirlo y jugar

> **No uses "Nuevo proyecto" en Unity Hub:** crea un proyecto vacío (`SampleScene`) dentro de la carpeta en vez de abrir el juego.

1. Instala **Unity 6.6 (6000.6.1f1)** desde Unity Hub (**Instalaciones › Instalar Editor**).
2. Descarga el repositorio:
   ```
   git clone https://github.com/ingBrandonDzul/The-Keeper-of-Memories.git
   ```
3. En Unity Hub: **Añadir › Añadir proyecto desde el disco** y elige la carpeta descargada `The-Keeper-of-Memories` (la que tiene `Assets/`, `Packages/` y `ProjectSettings/`). Solo se hace una vez; después aparece en la lista de **Proyectos**.
   - Alternativa sin Hub: doble clic en `ABRIR_JUEGO.bat`.
4. Abre el proyecto desde la lista. La primera vez Unity tarda unos minutos en importar todo y al terminar abre sola la escena **MainMenu**.
5. Pulsa **▶ Play**. El juego siempre arranca desde el Menú Principal, tengas abierta la escena que tengas. Para probar un nivel suelto, desactívalo en **Tools › Keeper of Memories › Play desde el Menú**.

## Controles

| Acción | Teclado | Mando |
|---|---|---|
| Moverse | A / D · Flechas | Stick izquierdo / cruceta |
| Saltar (doble salto en el aire*) | Espacio / K | A |
| Planear* | Mantener Saltar al caer | Mantener A |
| Atacar (combo de 3 golpes) | J / Clic izquierdo | X |
| Backdash / Air Dash* | Shift izquierdo / L | RB / RT |
| Arco: Flecha de Luz (disparo a distancia; Arriba/Abajo apunta) | I / Clic derecho | B |
| Beber poción (en el suelo, +50 PV) | R | LT |
| Ascensión del Guardián (con la Resonancia llena) | Q / O | LB |
| Interactuar (velas, NPC) · comprar poción en una vela encendida | E | Y |
| Inventario | Tab | Select |
| Pausa | Esc | Start |

\* Se desbloquea al recuperar recuerdos de los Libros Malditos.

**Ascensión del Guardián:** la barra de Resonancia (bajo los objetos del HUD) se llena golpeando y derrotando enemigos, y de golpe al purificar un recuerdo. Llena, Q transforma al Guardián durante 15 s: forma dorada más grande, daño ×1,5, ataques y movimiento más rápidos, mitad de daño recibido, onda de luz al despertar y el arco dispara tres Flechas de Luz en abanico que atraviesan enemigos.

**Pociones, dinero e inventario:** los Frascos de Éter del mapa y algunos enemigos sueltan pociones que se guardan (máximo 5) y se beben con R; el Guardián se detiene, destapa el frasco y bebe (se puede cancelar saltando antes del trago y no se gasta). Los enemigos sueltan monedas que vuelan hacia ti; en cualquier vela encendida puedes comprar una poción por 30 monedas con E. Tab abre el inventario: pociones, monedas, objetos especiales, recuerdos y armas (espada y arco), con su descripción.

## Flujo del juego

En el Menú Principal, el botón **DIFICULTAD** cambia entre Fácil, Normal y Difícil (se recuerda la próxima vez).

Menú Principal → Historia de introducción → Nivel 1: Los Archivos Hundidos → Nivel 2: El Scriptorium de Engranajes → Nivel 3: Santuario del Devorador (jefe final) → Epílogo bajo el Árbol de los Susurros → Créditos.

## Para desarrolladores

- Diseño del juego: [GDD.md](GDD.md)
- Pipeline de arte Blender → Unity: [BLENDER_PIPELINE.md](BLENDER_PIPELINE.md)
- Regenerar todas las escenas: **Tools › Keeper of Memories › Build Full Game Setup**
