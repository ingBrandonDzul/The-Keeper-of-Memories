"""
The Keeper of Memories — render de sprite sheets desde Blender (ver BLENDER_PIPELINE.md).

Aplica el contrato del pipeline a la escena abierta: cámara ortográfica a 32 px por unidad,
sin antialiasing, alfa binario, View Transform Standard; renderiza la animación en albedo y en
normales (espacio de cámara, Y+), empaqueta cada pasada en una hoja horizontal y escribe un .json.

Uso (Blender 5.x):
  blender escena.blend --background --python render_spritesheet.py -- \
      --asset chr_keeper --anim attack1 --cell 192x128 --step 1 --out <carpeta>

Opciones:
  --frames 1-24     rango de frames (por defecto, el de la escena)
  --step 2          exporta 1 de cada N frames (2 = 12 fps sobre 24)
  --no-normals      omite la pasada de normales
  --outline         contorno exterior de 1 px (#0B0A12)
  --rig gothic      añade la iluminación base del pipeline (luna + ambiente) si la escena no tiene
  --demo            crea una escena de prueba (sin .blend) para validar el pipeline
"""

import argparse
import json
import math
import os
import sys
import tempfile

import bpy
import numpy as np

PPU = 32  # píxeles lógicos por unidad: la escala del mundo (tiles, cámara, colisionadores)
FOOT_MARGIN_PX = 8
# Densidad de detalle: cada píxel lógico se renderiza como PIXEL_SCALE × PIXEL_SCALE píxeles reales.
# La celda, el Ortho Scale y el pivote siguen en píxeles lógicos (el sprite mide lo mismo en Unity);
# el .json guarda el tamaño real y "ppu" = PPU × PIXEL_SCALE para que Unity lo importe a su medida.
# Los generadores lo fijan (p. ej., R.PIXEL_SCALE = 3); --scale lo cambia en la línea de comandos.
PIXEL_SCALE = 1
OUTLINE_RGB = (0x0B / 255.0, 0x0A / 255.0, 0x12 / 255.0)
MAX_SHEET_WIDTH = 4096


# ---------------------------------------------------------------- argumentos

def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    p = argparse.ArgumentParser(description="Render de sprite sheets (The Keeper of Memories)")
    p.add_argument("--asset", required=True, help="p. ej. chr_keeper")
    p.add_argument("--anim", required=True, help="p. ej. idle, run, attack1")
    p.add_argument("--cell", default="192x128", help="ancho x alto de la celda en px")
    p.add_argument("--frames", default=None, help="inicio-fin, p. ej. 1-24")
    p.add_argument("--step", type=int, default=2)
    p.add_argument("--fps", type=int, default=None, help="fps de reproducción (por defecto: fps de la escena / step)")
    p.add_argument("--out", required=True)
    p.add_argument("--no-normals", action="store_true")
    p.add_argument("--outline", action="store_true")
    p.add_argument("--scale", type=int, default=None, help="píxeles reales por píxel lógico (detalle)")
    p.add_argument("--rig", choices=["none", "gothic"], default="none")
    p.add_argument("--demo", action="store_true")
    return p.parse_args(argv)


# ---------------------------------------------------------------- escena

def set_engine(scene):
    for engine in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT"):
        try:
            scene.render.engine = engine
            return
        except TypeError:
            continue


def configure_render(scene, cell_w, cell_h):
    set_engine(scene)
    r = scene.render
    r.resolution_x, r.resolution_y, r.resolution_percentage = cell_w, cell_h, 100
    r.film_transparent = True
    r.filter_size = 0.0  # sin antialiasing: píxel duro
    r.dither_intensity = 0.0  # sin ruido de dither: colores de paleta exactos
    r.image_settings.file_format = "PNG"
    r.image_settings.color_mode = "RGBA"
    r.image_settings.color_depth = "8"
    scene.view_settings.look = "None"


def configure_camera(scene, cell_w, cell_h):
    cam = scene.camera
    if cam is None:
        cam = bpy.data.objects.new("SpriteCamera", bpy.data.cameras.new("SpriteCamera"))
        scene.collection.objects.link(cam)
        scene.camera = cam
    cam.data.type = "ORTHO"
    cam.data.sensor_fit = "AUTO"
    cam.data.ortho_scale = max(cell_w, cell_h) / PPU
    cam.data.clip_start, cam.data.clip_end = 0.1, 100.0
    cell_h_units = cell_h / PPU
    # Pies del personaje (origen) a FOOT_MARGIN_PX del borde inferior.
    cam.location = (0.0, -20.0, cell_h_units / 2.0 - FOOT_MARGIN_PX / PPU)
    cam.rotation_euler = (math.radians(90.0), 0.0, 0.0)
    return cam


def add_gothic_rig(scene):
    """Luz base para sprites que luego iluminan las Light 2D de Unity: luna fría en contraluz + ambiente oscuro."""
    if any(o.type == "LIGHT" for o in scene.objects):
        return
    moon = bpy.data.objects.new("Moon", bpy.data.lights.new("Moon", "SUN"))
    moon.data.color = (0x8F / 255, 0xA8 / 255, 0xD8 / 255)
    moon.data.energy = 2.5
    moon.data.angle = math.radians(2.0)
    moon.rotation_euler = (math.radians(50.0), 0.0, math.radians(-135.0))
    scene.collection.objects.link(moon)

    fill = bpy.data.objects.new("SoftFill", bpy.data.lights.new("SoftFill", "SUN"))
    fill.data.energy = 1.2
    fill.rotation_euler = (math.radians(70.0), 0.0, math.radians(20.0))
    scene.collection.objects.link(fill)

    world = scene.world or bpy.data.worlds.new("World")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg is not None:
        bg.inputs[0].default_value = (0x14 / 255, 0x10 / 255, 0x1F / 255, 1.0)
        bg.inputs[1].default_value = 0.15


def normal_capture_material():
    name = "MAT_NormalCapture"
    mat = bpy.data.materials.get(name)
    if mat is not None:
        return mat
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    nodes.clear()
    geo = nodes.new("ShaderNodeNewGeometry")
    xform = nodes.new("ShaderNodeVectorTransform")
    xform.vector_type, xform.convert_from, xform.convert_to = "NORMAL", "WORLD", "CAMERA"
    remap = nodes.new("ShaderNodeVectorMath")
    remap.operation = "MULTIPLY_ADD"
    # En el espacio de cámara de Vector Transform, +Z apunta HACIA DELANTE (lejos de la cámara):
    # se invierte Z para que una cara que mira a la cámara salga azul (B = 1), formato OpenGL/Y+.
    remap.inputs[1].default_value = (0.5, 0.5, -0.5)
    remap.inputs[2].default_value = (0.5, 0.5, 0.5)
    emit = nodes.new("ShaderNodeEmission")
    out = nodes.new("ShaderNodeOutputMaterial")
    links.new(geo.outputs["Normal"], xform.inputs["Vector"])
    links.new(xform.outputs["Vector"], remap.inputs[0])
    links.new(remap.outputs["Vector"], emit.inputs["Color"])
    links.new(emit.outputs["Emission"], out.inputs["Surface"])
    return mat


def build_demo_scene(scene):
    """Personaje de prueba: un torso y una 'espada' que gira, para validar escala, pivote y normales."""
    for obj in list(scene.objects):
        bpy.data.objects.remove(obj, do_unlink=True)
    bpy.ops.mesh.primitive_cylinder_add(radius=0.4, depth=2.4, location=(0, 0, 1.2))
    bpy.ops.mesh.primitive_uv_sphere_add(radius=0.3, location=(0, 0, 2.6))
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0, 0, 1.5))
    sword = bpy.context.active_object
    sword.scale = (1.8, 0.08, 0.12)
    sword.location = (1.0, 0, 1.5)
    bpy.ops.object.shade_smooth()
    scene.frame_start, scene.frame_end = 1, 8
    sword.rotation_euler = (0, math.radians(-60), 0)
    sword.keyframe_insert("rotation_euler", frame=1)
    sword.rotation_euler = (0, math.radians(60), 0)
    sword.keyframe_insert("rotation_euler", frame=8)


# ---------------------------------------------------------------- render

def render_frame(scene, frame, path, view_transform):
    scene.frame_set(frame)
    scene.view_settings.view_transform = view_transform
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    img = bpy.data.images.load(path, check_existing=False)
    w, h = img.size
    px = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)  # filas de abajo arriba
    bpy.data.images.remove(img)
    return px


def binarize_alpha(px):
    mask = px[..., 3] >= 0.5
    px[..., 3] = mask.astype(np.float32)
    px[~mask, :3] = 0.0
    return mask


def add_outline(px, mask, width=1):
    grown = mask
    for _ in range(max(1, width)):
        padded = np.pad(grown, 1)
        grown = grown | padded[:-2, 1:-1] | padded[2:, 1:-1] | padded[1:-1, :-2] | padded[1:-1, 2:]
    ring = grown & ~mask
    px[ring, 0], px[ring, 1], px[ring, 2] = OUTLINE_RGB
    px[ring, 3] = 1.0


def pack_sheet(frames, cell_w, cell_h):
    cols = max(1, min(len(frames), MAX_SHEET_WIDTH // cell_w))
    rows = math.ceil(len(frames) / cols)
    sheet = np.zeros((rows * cell_h, cols * cell_w, 4), dtype=np.float32)
    for i, px in enumerate(frames):
        row, col = divmod(i, cols)
        top = rows - 1 - row  # numpy va de abajo arriba; la fila 0 de la hoja debe quedar arriba
        sheet[top * cell_h:(top + 1) * cell_h, col * cell_w:(col + 1) * cell_w] = px
    return sheet, cols, rows


def save_png(sheet, path, non_color):
    h, w = sheet.shape[:2]
    img = bpy.data.images.new(os.path.basename(path), width=w, height=h, alpha=True)
    if non_color:
        img.colorspace_settings.name = "Non-Color"
    img.pixels[:] = sheet.ravel()
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)


def outline_width(scale):
    """Grosor del contorno en píxeles reales: con más detalle, algo más grueso para que la silueta
    siga separándose del fondo (1 px a escala 1, 2 px a escala 2–3, 3 px a escala 4+)."""
    return 1 if scale <= 1 else (2 if scale <= 3 else 3)


def render_passes(scene, frame_list, normals=True, outline=False, outline_px=1):
    """Renderiza los frames en albedo (y normales) con el contrato del pipeline.

    Devuelve (albedo, normales); cada lista tiene un array numpy (alto, ancho, 4) por frame, filas
    de abajo arriba. La escena ya debe tener cámara y render configurados.
    """
    tmp = tempfile.mkdtemp(prefix="kom_render_")
    view_layer = bpy.context.view_layer
    albedo, masks = [], []
    try:
        view_layer.material_override = None
        for i, frame in enumerate(frame_list):
            px = render_frame(scene, frame, os.path.join(tmp, f"a_{i:04d}.png"), "Standard")
            mask = binarize_alpha(px)
            if outline:
                add_outline(px, mask, outline_px)
                mask = px[..., 3] >= 0.5  # el contorno también es silueta
            albedo.append(px)
            masks.append(mask)

        normal_frames = []
        if normals:
            view_layer.material_override = normal_capture_material()
            for i, frame in enumerate(frame_list):
                px = render_frame(scene, frame, os.path.join(tmp, f"n_{i:04d}.png"), "Raw")
                mask = masks[i]  # misma silueta que el albedo (contorno incluido)
                geometry = px[..., 3] >= 0.5
                px[..., 3] = mask.astype(np.float32)
                px[~geometry, :3] = (0.5, 0.5, 1.0)  # normal "plana" fuera de la geometría y en el contorno
                normal_frames.append(px)
    finally:
        view_layer.material_override = None
        for name in os.listdir(tmp):
            os.remove(os.path.join(tmp, name))
        os.rmdir(tmp)
    return albedo, normal_frames


def render_sheet(scene, asset, anim, cell_w, cell_h, frame_list, out_dir, fps,
                 normals=True, outline=False, extra_meta=None, configure=True, scale=None):
    """API para otros scripts (p. ej., Tools/generate_characters_blender.py).

    Configura render y cámara (si configure=True), renderiza frame_list, escribe
    <asset>_<anim>.png, <asset>_<anim>_n.png y <asset>_<anim>.json en out_dir y devuelve el meta.
    extra_meta se añade al .json (p. ej., "loop" o "durations" por frame).
    cell_w y cell_h van en píxeles lógicos; la imagen sale a cell × scale (PIXEL_SCALE por defecto).
    """
    scale = max(1, int(scale or PIXEL_SCALE))
    px_w, px_h = cell_w * scale, cell_h * scale
    if configure:
        configure_render(scene, px_w, px_h)
        configure_camera(scene, cell_w, cell_h)
    else:
        scene.render.resolution_x, scene.render.resolution_y = px_w, px_h

    os.makedirs(out_dir, exist_ok=True)
    base = os.path.join(out_dir, f"{asset}_{anim}")
    albedo, normal_frames = render_passes(scene, frame_list, normals, outline, outline_width(scale))

    sheet, cols, rows = pack_sheet(albedo, px_w, px_h)
    save_png(sheet, base + ".png", non_color=False)
    if normals:
        nsheet, _, _ = pack_sheet(normal_frames, px_w, px_h)
        save_png(nsheet, base + "_n.png", non_color=True)

    meta = {
        "asset": asset,
        "animation": anim,
        "cell_w": px_w,
        "cell_h": px_h,
        "frames": len(frame_list),
        "columns": cols,
        "rows": rows,
        "fps": fps,
        "ppu": PPU * scale,
        "pixel_scale": scale,
        "pivot": [0.5, round(FOOT_MARGIN_PX / cell_h, 6)],
        "normals": normals,
    }
    if extra_meta:
        meta.update(extra_meta)
    with open(base + ".json", "w", encoding="utf-8") as f:
        json.dump(meta, f, indent=2)
    print(f"[KOM] {len(frame_list)} frames -> {base}.png ({cols}x{rows} celdas de {px_w}x{px_h}, x{scale})")
    return meta


def main():
    args = parse_args()
    scene = bpy.context.scene
    cell_w, cell_h = (int(v) for v in args.cell.lower().split("x"))

    if args.demo:
        build_demo_scene(scene)
    if args.rig == "gothic" or args.demo:
        add_gothic_rig(scene)

    start, end = scene.frame_start, scene.frame_end
    if args.frames:
        start, end = (int(v) for v in args.frames.split("-"))
    frame_list = list(range(start, end + 1, max(1, args.step)))
    fps = args.fps or max(1, round(scene.render.fps / max(1, args.step)))

    render_sheet(scene, args.asset, args.anim, cell_w, cell_h, frame_list, args.out, fps,
                 normals=not args.no_normals, outline=args.outline, scale=args.scale)


if __name__ == "__main__":
    main()
