"""
The Keeper of Memories — utilidades compartidas por los generadores de Blender (Tools/generate_*.py).

- Carga Assets/_Project/Art/BlenderPipeline/render_spritesheet.py como módulo (render, normales, hojas).
- Paleta gótica (BLENDER_PIPELINE.md §4) y material toon: Shader to RGB → rampa Constant de 4 bandas,
  sombras desplazadas a violeta frío y un rim de luna en los bordes superiores-izquierdos.
- Primitivas con bmesh (sin bpy.ops: funciona igual en --background) y un rig de "recorte 3D":
  empties en las articulaciones con las mallas como hijas, animadas por keyframes.

Convención de ángulos: el personaje mira a +X y la cámara está en −Y. Un ángulo positivo gira en
sentido antihorario visto desde la cámara: un miembro que cuelga hacia abajo avanza hacia +X.
"""

import math
import os
import random
import sys

import bmesh
import bpy
from mathutils import Vector

PROJECT_ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
PIPELINE_DIR = os.path.join(PROJECT_ROOT, "Assets", "_Project", "Art", "BlenderPipeline")
ART_DIR = os.path.join(PROJECT_ROOT, "Assets", "_Project", "Art")
SOURCE_DIR = os.path.join(PROJECT_ROOT, "ArtSource", "Blender")

# ---------------------------------------------------------------- paleta (sRGB)

PALETTE = {
    "outline": "#0B0A12",
    "moon": "#8FA8D8",
    "ambient": "#14101F",
    "candle": "#FFB050",
    "gold": "#E8C468",
    "ink": "#2B0F3A",
    "danger": "#B0263A",
}


def load_render_module():
    """render_spritesheet.py como módulo: su main() solo corre cuando se ejecuta como script."""
    if PIPELINE_DIR not in sys.path:
        sys.path.insert(0, PIPELINE_DIR)
    import render_spritesheet  # noqa: E402  (ruta añadida arriba)
    return render_spritesheet


def script_args():
    """Argumentos después de '--' en la línea de comandos de Blender."""
    return sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []


def srgb_to_linear(c):
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def hex_lin(hex_color, scale=1.0):
    """'#RRGGBB' → (r, g, b, 1) lineal, para entradas de color de los nodos."""
    h = hex_color.lstrip("#")
    rgb = [int(h[i:i + 2], 16) / 255.0 * scale for i in (0, 2, 4)]
    return tuple(srgb_to_linear(min(1.0, v)) for v in rgb) + (1.0,)


# ---------------------------------------------------------------- escena

def reset_scene(fps=24):
    """Escena vacía, 24 fps, EEVEE con 1 muestra (sin suavizado: píxel duro)."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.fps = fps
    for engine in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT"):
        try:
            scene.render.engine = engine
            break
        except TypeError:
            continue
    eevee = getattr(scene, "eevee", None)
    if eevee is not None:
        for attr, value in (("taa_render_samples", 1), ("taa_samples", 1), ("use_shadows", True)):
            if hasattr(eevee, attr):
                try:
                    setattr(eevee, attr, value)
                except (AttributeError, TypeError):
                    pass
    scene.view_settings.view_transform = "Standard"
    scene.view_settings.look = "None"
    scene.render.dither_intensity = 0.0

    world = bpy.data.worlds.new("KOM_World")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg is not None:
        bg.inputs[0].default_value = hex_lin(PALETTE["ambient"])
        bg.inputs[1].default_value = 0.15
    return scene


def add_sun(scene, name, direction, energy=1.0, color="#FFFFFF", shadows=True, angle_deg=2.0):
    """Sol que ilumina DESDE `direction` (vector de la superficie hacia la luz)."""
    light = bpy.data.lights.new(name, "SUN")
    light.energy = energy
    light.color = hex_lin(color)[:3]
    light.angle = math.radians(angle_deg)
    if hasattr(light, "use_shadow"):
        light.use_shadow = shadows
    obj = bpy.data.objects.new(name, light)
    obj.rotation_euler = Vector(direction).normalized().to_track_quat("Z", "Y").to_euler()
    scene.collection.objects.link(obj)
    return obj


def add_point(scene, name, location, energy, color, radius=0.05):
    light = bpy.data.lights.new(name, "POINT")
    light.energy = energy
    light.color = hex_lin(color)[:3]
    light.shadow_soft_size = radius
    obj = bpy.data.objects.new(name, light)
    obj.location = location
    scene.collection.objects.link(obj)
    return obj


def character_lighting(scene):
    """Luz base suave para sprites que luego iluminan las Light 2D de Unity (pipeline §4)."""
    add_sun(scene, "KOM_Key", (0.35, -0.75, 0.65), energy=1.0, shadows=True)


# ---------------------------------------------------------------- materiales

# Un sol de fuerza 1 deja un difuso blanco en ~1/π: la ganancia lleva las caras iluminadas a 0,7–1.
LIGHT_GAIN = 3.0

# ShaderNodeMix repite nombres de socket por tipo de dato: en modo RGBA se usan estos índices.
MIX_A, MIX_B, MIX_OUT = 6, 7, 2


def _toon_group():
    name = "KOM_ToonRamp"
    group = bpy.data.node_groups.get(name)
    if group is not None:
        return group
    group = bpy.data.node_groups.new(name, "ShaderNodeTree")
    iface = group.interface
    iface.new_socket("Base", in_out="INPUT", socket_type="NodeSocketColor")
    iface.new_socket("Emission", in_out="INPUT", socket_type="NodeSocketColor")
    iface.new_socket("Emission Strength", in_out="INPUT", socket_type="NodeSocketFloat")
    iface.new_socket("Rim", in_out="INPUT", socket_type="NodeSocketFloat")
    iface.new_socket("Light Gain", in_out="INPUT", socket_type="NodeSocketFloat")
    iface.new_socket("Shader", in_out="OUTPUT", socket_type="NodeSocketShader")

    n, l = group.nodes, group.links
    gin = n.new("NodeGroupInput")
    gout = n.new("NodeGroupOutput")

    diffuse = n.new("ShaderNodeBsdfDiffuse")
    diffuse.inputs["Color"].default_value = (1, 1, 1, 1)
    to_rgb = n.new("ShaderNodeShaderToRGB")
    bw = n.new("ShaderNodeRGBToBW")
    gain = n.new("ShaderNodeMath")
    gain.operation = "MULTIPLY"
    ramp = n.new("ShaderNodeValToRGB")
    ramp.color_ramp.interpolation = "CONSTANT"
    # 4 bandas planas; las sombras se enfrían hacia el violeta (lineal: ~38 %, 60 %, 83 %, 100 % perceptual).
    stops = [(0.0, (0.105, 0.095, 0.165)), (0.12, (0.30, 0.29, 0.40)),
             (0.42, (0.66, 0.66, 0.72)), (0.78, (1.0, 1.0, 1.0))]
    elems = ramp.color_ramp.elements
    while len(elems) < len(stops):
        elems.new(0.5)
    for elem, (pos, col) in zip(elems, stops):
        elem.position = pos
        elem.color = col + (1.0,)

    shade = n.new("ShaderNodeMix")
    shade.data_type = "RGBA"
    shade.blend_type = "MULTIPLY"
    shade.inputs[0].default_value = 1.0

    # Rim de luna: borde (Layer Weight → Facing) cuya normal mira arriba-izquierda.
    weight = n.new("ShaderNodeLayerWeight")
    weight.inputs["Blend"].default_value = 0.5
    edge = n.new("ShaderNodeMath")
    edge.operation = "GREATER_THAN"
    edge.inputs[1].default_value = 0.62
    geo = n.new("ShaderNodeNewGeometry")
    dot = n.new("ShaderNodeVectorMath")
    dot.operation = "DOT_PRODUCT"
    dot.inputs[1].default_value = Vector((-0.55, 0.0, 0.83)).normalized()
    side = n.new("ShaderNodeMath")
    side.operation = "GREATER_THAN"
    side.inputs[1].default_value = 0.25
    rim_mask = n.new("ShaderNodeMath")
    rim_mask.operation = "MULTIPLY"
    rim_amount = n.new("ShaderNodeMath")
    rim_amount.operation = "MULTIPLY"
    rim_mix = n.new("ShaderNodeMix")
    rim_mix.data_type = "RGBA"
    rim_mix.blend_type = "MIX"
    rim_mix.inputs[MIX_B].default_value = hex_lin(PALETTE["moon"], 1.1)

    emit_scale = n.new("ShaderNodeVectorMath")
    emit_scale.operation = "SCALE"
    add = n.new("ShaderNodeVectorMath")
    add.operation = "ADD"
    emission = n.new("ShaderNodeEmission")
    emission.inputs["Strength"].default_value = 1.0

    l.new(diffuse.outputs[0], to_rgb.inputs[0])
    l.new(to_rgb.outputs["Color"], bw.inputs[0])
    l.new(bw.outputs[0], gain.inputs[0])
    l.new(gin.outputs["Light Gain"], gain.inputs[1])
    l.new(gain.outputs[0], ramp.inputs["Fac"])
    l.new(ramp.outputs["Color"], shade.inputs[MIX_A])
    l.new(gin.outputs["Base"], shade.inputs[MIX_B])

    l.new(weight.outputs["Facing"], edge.inputs[0])
    l.new(geo.outputs["Normal"], dot.inputs[0])
    l.new(dot.outputs["Value"], side.inputs[0])
    l.new(edge.outputs[0], rim_mask.inputs[0])
    l.new(side.outputs[0], rim_mask.inputs[1])
    l.new(rim_mask.outputs[0], rim_amount.inputs[0])
    l.new(gin.outputs["Rim"], rim_amount.inputs[1])
    l.new(rim_amount.outputs[0], rim_mix.inputs[0])
    l.new(shade.outputs[MIX_OUT], rim_mix.inputs[MIX_A])

    l.new(gin.outputs["Emission"], emit_scale.inputs[0])
    l.new(gin.outputs["Emission Strength"], emit_scale.inputs["Scale"])
    l.new(rim_mix.outputs[MIX_OUT], add.inputs[0])
    l.new(emit_scale.outputs["Vector"], add.inputs[1])
    l.new(add.outputs["Vector"], emission.inputs["Color"])
    l.new(emission.outputs[0], gout.inputs["Shader"])
    return group


def toon_material(name, base_hex, emission_hex=None, emission=0.0, rim=0.55, gain=LIGHT_GAIN, shade=1.0):
    """Material cel-shading de la paleta. emission > 0 suma un brillo propio (no le afecta la luz).
    shade < 1 oscurece el color base (miembros del lado lejano, para leer la profundidad)."""
    mat = bpy.data.materials.get(name)
    if mat is not None:
        return mat
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    nodes.clear()
    node = nodes.new("ShaderNodeGroup")
    node.node_tree = _toon_group()
    node.inputs["Base"].default_value = hex_lin(base_hex, shade)
    node.inputs["Emission"].default_value = hex_lin(emission_hex or base_hex)
    node.inputs["Emission Strength"].default_value = emission
    node.inputs["Rim"].default_value = rim
    node.inputs["Light Gain"].default_value = gain
    out = nodes.new("ShaderNodeOutputMaterial")
    links.new(node.outputs["Shader"], out.inputs["Surface"])
    mat.diffuse_color = hex_lin(base_hex, shade)
    return mat


def flat_emissive(name, hex_color, strength=1.0):
    """Color plano sin luz (llamas, vidrios, brillos)."""
    mat = bpy.data.materials.get(name)
    if mat is not None:
        return mat
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    nodes.clear()
    emit = nodes.new("ShaderNodeEmission")
    emit.inputs["Color"].default_value = hex_lin(hex_color)
    emit.inputs["Strength"].default_value = strength
    out = nodes.new("ShaderNodeOutputMaterial")
    links.new(emit.outputs[0], out.inputs["Surface"])
    return mat


def set_emission(mat, hex_color, strength):
    """Cambia la emisión de un material toon (para keyframes de brillo por frame)."""
    for node in mat.node_tree.nodes:
        if node.type == "GROUP":
            node.inputs["Emission"].default_value = hex_lin(hex_color)
            node.inputs["Emission Strength"].default_value = strength
        elif node.type == "EMISSION":
            node.inputs["Color"].default_value = hex_lin(hex_color)
            node.inputs["Strength"].default_value = strength


def key_emission(mat, frame, hex_color, strength):
    set_emission(mat, hex_color, strength)
    for node in mat.node_tree.nodes:
        if node.type == "GROUP":
            node.inputs["Emission"].keyframe_insert("default_value", frame=frame)
            node.inputs["Emission Strength"].keyframe_insert("default_value", frame=frame)
        elif node.type == "EMISSION":
            node.inputs["Color"].keyframe_insert("default_value", frame=frame)
            node.inputs["Strength"].keyframe_insert("default_value", frame=frame)


# ---------------------------------------------------------------- mallas

def _finish(name, bm, mat, parent=None, location=(0, 0, 0), smooth=False, collection=None):
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    if smooth:
        mesh.shade_smooth()
    else:
        mesh.shade_flat()
    if mat is not None:
        mesh.materials.append(mat)
    obj = bpy.data.objects.new(name, mesh)
    (collection or bpy.context.scene.collection).objects.link(obj)
    obj.parent = parent
    obj.location = location
    return obj


def _add_box(bm, size, center, taper=None, bevel=0.0, material_index=0):
    created = bmesh.ops.create_cube(bm, size=1.0)
    verts = created["verts"]
    for v in verts:
        if taper is not None and v.co.z > 0:
            v.co.x *= taper[0]
            v.co.y *= taper[1]
        v.co = Vector((v.co.x * size[0] + center[0], v.co.y * size[1] + center[1], v.co.z * size[2] + center[2]))
    faces = {f for v in verts for f in v.link_faces}
    for f in faces:
        f.material_index = material_index
    if bevel > 0.0:
        edges = list({e for v in verts for e in v.link_edges})
        bmesh.ops.bevel(bm, geom=edges, offset=bevel, segments=1, profile=0.5, affect="EDGES",
                        clamp_overlap=True)


def box(name, size, center=(0, 0, 0), mat=None, parent=None, taper=None, smooth=False, bevel=0.0):
    """Caja de tamaño (x, y, z) centrada en `center` (local al padre).
    taper=(sx, sy): escala de la cara superior respecto a la inferior. bevel: chaflán de las aristas."""
    bm = bmesh.new()
    _add_box(bm, size, center, taper, bevel)
    return _finish(name, bm, mat, parent, smooth=smooth)


def multi_box(name, boxes, materials, parent=None):
    """Muchas cajas en una sola malla (p. ej., cientos de libros).
    boxes: [(size, center, material_index[, bevel])]."""
    bm = bmesh.new()
    for spec in boxes:
        size, center, index = spec[0], spec[1], spec[2]
        _add_box(bm, size, center, bevel=spec[3] if len(spec) > 3 else 0.0, material_index=index)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    mesh.shade_flat()
    for mat in materials:
        mesh.materials.append(mat)
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    obj.parent = parent
    return obj


def cylinder(name, r_top, r_bottom, z_top, z_bottom, mat=None, parent=None, segments=10,
             center_xy=(0.0, 0.0), smooth=True, scale_xy=(1.0, 1.0)):
    """Tronco de cono vertical entre z_bottom y z_top (local)."""
    bm = bmesh.new()
    depth = z_top - z_bottom
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=segments,
                          radius1=r_bottom, radius2=r_top, depth=depth)
    for v in bm.verts:
        v.co.x = v.co.x * scale_xy[0] + center_xy[0]
        v.co.y = v.co.y * scale_xy[1] + center_xy[1]
        v.co.z += z_bottom + depth / 2.0
    return _finish(name, bm, mat, parent, smooth=smooth)


def sphere(name, radius, center=(0, 0, 0), mat=None, parent=None, scale=(1, 1, 1), segments=12, rings=8,
           smooth=True, cut_below=None):
    """Esfera (o elipsoide con `scale`). cut_below=z local: borra lo que quede por debajo (media esfera)."""
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=segments, v_segments=rings, radius=radius)
    if cut_below is not None:
        doomed = [v for v in bm.verts if v.co.z < cut_below - 1e-6]
        bmesh.ops.delete(bm, geom=doomed, context="VERTS")
    for v in bm.verts:
        v.co = Vector((v.co.x * scale[0] + center[0], v.co.y * scale[1] + center[1], v.co.z * scale[2] + center[2]))
    return _finish(name, bm, mat, parent, smooth=smooth)


def prism_xz(name, outline_xz, y_min, y_max, mat=None, parent=None, smooth=False):
    """Prisma: un polígono en el plano XZ (lo que ve la cámara) extruido en Y."""
    bm = bmesh.new()
    front = [bm.verts.new((x, y_min, z)) for x, z in outline_xz]
    back = [bm.verts.new((x, y_max, z)) for x, z in outline_xz]
    bm.faces.new(front)
    bm.faces.new(list(reversed(back)))
    count = len(outline_xz)
    for i in range(count):
        j = (i + 1) % count
        bm.faces.new((front[i], front[j], back[j], back[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return _finish(name, bm, mat, parent, smooth=smooth)


def lathe(name, profile, mat=None, parent=None, segments=14, center_xy=(0.0, 0.0), scale_xy=(1.0, 1.0),
          offset_x=None, smooth=True):
    """Volumen anatómico: anillos a lo largo de Z. profile = [(z, radio)]; offset_x = desplazamiento en X de
    cada anillo (saca la pantorrilla hacia atrás, el pecho hacia delante). Con scale_xy el corte es elíptico.
    Sustituye a los cilindros rectos: muslos, brazos y torsos que se afinan como un cuerpo real."""
    bm = bmesh.new()
    rings = []
    for k, (z, r) in enumerate(profile):
        dx = offset_x[k] if offset_x else 0.0
        r = max(r, 0.002)
        rings.append([bm.verts.new((center_xy[0] + dx + math.cos(i / segments * 2 * math.pi) * r * scale_xy[0],
                                    center_xy[1] + math.sin(i / segments * 2 * math.pi) * r * scale_xy[1], z))
                      for i in range(segments)])
    for k in range(len(rings) - 1):
        for i in range(segments):
            j = (i + 1) % segments
            bm.faces.new((rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]))
    bm.faces.new(rings[0])
    bm.faces.new(list(reversed(rings[-1])))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return _finish(name, bm, mat, parent, smooth=smooth)


def soft_outline(points, iterations=2, sharp=()):
    """Contorno cerrado redondeado (Chaikin): las telas, el pelo y los penachos dejan de verse como polígonos
    de pocos lados. `sharp` = índices que conservan la punta (jirones de una capa, puntas del pelo)."""
    pts = [(p[0], p[1], i in sharp) for i, p in enumerate(points)]
    for _ in range(iterations):
        out = []
        n = len(pts)
        for i in range(n):
            x0, z0, s0 = pts[i]
            x1, z1, s1 = pts[(i + 1) % n]
            if s0:
                out.append((x0, z0, True))
            else:
                out.append((0.75 * x0 + 0.25 * x1, 0.75 * z0 + 0.25 * z1, False))
            if not s1:
                out.append((0.25 * x0 + 0.75 * x1, 0.25 * z0 + 0.75 * z1, False))
        pts = out
    return [(x, z) for x, z, _ in pts]


def empty(name, parent=None, location=(0, 0, 0), collection=None):
    obj = bpy.data.objects.new(name, None)
    obj.empty_display_size = 0.1
    (collection or bpy.context.scene.collection).objects.link(obj)
    obj.parent = parent
    obj.location = location
    return obj


# ---------------------------------------------------------------- rig y animación

class CutoutRig:
    """Rig de empties. pose() pone keyframes a TODAS las articulaciones en un frame: lo que no se
    especifica vuelve a su pose de reposo, así cada frame es independiente y exacto."""

    def __init__(self, root):
        self.root = root
        self.joints = {}
        self.rest_location = {}

    def joint(self, name, parent, location):
        obj = empty("J_" + name, parent=parent, location=location)
        self.joints[name] = obj
        self.rest_location[name] = Vector(location)
        return obj

    def pose(self, frame, angles=None, offsets=None, root=(0.0, 0.0), lean=0.0):
        """angles: {articulación: grados antihorario}; offsets: {articulación: (dx, dz)};
        root: desplazamiento (x, z) del personaje; lean: giro de todo el cuerpo en los pies."""
        angles = angles or {}
        offsets = offsets or {}
        self.root.location = (root[0], 0.0, root[1])
        self.root.rotation_euler = (0.0, -math.radians(lean), 0.0)
        self.root.keyframe_insert("location", frame=frame)
        self.root.keyframe_insert("rotation_euler", frame=frame)
        for name, obj in self.joints.items():
            obj.rotation_euler = (0.0, -math.radians(angles.get(name, 0.0)), 0.0)
            rest = self.rest_location[name]
            dx, dz = offsets.get(name, (0.0, 0.0))
            obj.location = (rest.x + dx, rest.y, rest.z + dz)
            obj.keyframe_insert("rotation_euler", frame=frame)
            obj.keyframe_insert("location", frame=frame)


class Timeline:
    """Coloca cada animación en su tramo de la línea de tiempo (con marcador) y recuerda sus frames."""

    def __init__(self, scene, spacing=100):
        self.scene = scene
        self.spacing = spacing
        self.next_start = 1
        self.anims = []

    def add(self, name, poses, pose_fn, fps=12, loop=True, durations=None):
        start = self.next_start
        self.next_start += self.spacing
        frames = []
        for i, pose in enumerate(poses):
            frame = start + i
            pose_fn(frame, i, pose)
            frames.append(frame)
        self.scene.timeline_markers.new(name, frame=start)
        anim = {"name": name, "frames": frames, "fps": fps, "loop": loop, "durations": durations}
        self.anims.append(anim)
        self.scene.frame_start = 1
        self.scene.frame_end = max(self.scene.frame_end, frames[-1])
        return anim


def render_timeline(render_module, scene, timeline, asset, cell, out_dir, only=None, outline=True):
    """Renderiza cada animación de la línea de tiempo con render_spritesheet.render_sheet()."""
    cell_w, cell_h = cell
    results = []
    for anim in timeline.anims:
        if only and anim["name"] not in only:
            continue
        extra = {"loop": anim["loop"]}
        if anim["durations"]:
            extra["durations"] = [round(d, 4) for d in anim["durations"]]
        meta = render_module.render_sheet(scene, asset, anim["name"], cell_w, cell_h, anim["frames"], out_dir,
                                          anim["fps"], normals=True, outline=outline, extra_meta=extra)
        results.append(meta)
    return results


def save_blend(path):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.context.preferences.filepaths.save_version = 0  # sin copias .blend1: se regeneran con el script
    bpy.ops.wm.save_as_mainfile(filepath=path, check_existing=False)
    print(f"[KOM] .blend guardado en {path}")


def seeded(seed):
    return random.Random(seed)
