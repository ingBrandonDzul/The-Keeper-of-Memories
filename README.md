# The Keeper of Memories

Metroidvania 2D gótico de acción y aventura. Proyecto final de **Graficación** (2026).

- **Alumno / Desarrollador:** Brandon Isai Dzul Cupul
- **Docente:** Ysenia

## Cómo abrirlo y jugar

> **No uses "New project" en Unity Hub:** crea un proyecto vacío (`SampleScene`) en vez de abrir el juego.

1. Instala **Unity 6.6 (6000.6.1f1)** desde Unity Hub (**Installs › Install Editor**).
2. Descarga el repositorio:
   ```
   git clone https://github.com/ingBrandonDzul/The-Keeper-of-Memories.git
   ```
3. Entra a la carpeta descargada y haz **doble clic en `ABRIR_JUEGO.bat`**. Abre esta carpeta como proyecto en Unity.
   - Alternativa desde Unity Hub: **Add › Add project from disk** y elige la carpeta raíz del repositorio (la que tiene `Assets/`, `Packages/` y `ProjectSettings/`).
4. La primera vez Unity tarda varios minutos en importar todo. Al terminar se abre sola la escena **MainMenu**.
5. Pulsa **▶ Play**. El juego siempre arranca desde el Menú Principal, tengas abierta la escena que tengas. Para probar un nivel suelto, desactívalo en **Tools › Keeper of Memories › Play desde el Menú**.

## Controles

| Acción | Teclado | Mando |
|---|---|---|
| Moverse | A / D · Flechas | Stick izquierdo / cruceta |
| Saltar (doble salto en el aire*) | Espacio / K | A |
| Planear* | Mantener Saltar al caer | Mantener A |
| Atacar (combo de 3 golpes) | J / Clic izquierdo | X |
| Backdash / Air Dash* | Shift izquierdo / L | RB / RT |
| Interactuar (velas, NPC) | E | Y |
| Pausa | Esc | Start |

\* Se desbloquea al recuperar recuerdos de los Libros Malditos.

## Flujo del juego

Menú Principal → Historia de introducción → Nivel 1: Los Archivos Hundidos → Nivel 2: El Scriptorium de Engranajes → Nivel 3: Santuario del Devorador (jefe final) → Epílogo bajo el Árbol de los Susurros → Créditos.

## Para desarrolladores

- Diseño del juego: [GDD.md](GDD.md)
- Pipeline de arte Blender → Unity: [BLENDER_PIPELINE.md](BLENDER_PIPELINE.md)
- Regenerar todas las escenas: **Tools › Keeper of Memories › Build Full Game Setup**
