"""
The Keeper of Memories — tileset modular gótico del Castillo-Biblioteca (Blender 5.2, bpy).

Modela y renderiza a 32 px por unidad (1 tile = 32×32 px, BLENDER_PIPELINE.md §1):
  - Suelo de piedra labrada: remate superior (2 variantes), relleno (2), muro de fondo (2),
    cornisa de media altura (izquierda, centro, derecha).
  - Columna de biblioteca antigua en tres piezas apilables: capitel, fuste estriado y basa.
  - Props: candelabro con velas (1×2 tiles, luz cálida), vitral gótico roto (2×4, luz de luna fría)
    y estantería con libros (3×5).
  - Fondo parallax: estanterías colosales, 640×384 px, repetible en horizontal (env_..._bg_far).

Salida en Assets/_Project/Art/Sprites/Environment/CastleLibrary/:
  env_castlelibrary_tileset.png / _n.png / .json   atlas con los rectángulos de cada sprite
  env_castlelibrary_bg_far.png / .json             capa de fondo (iluminación horneada, sin normales)

Sets del mundo ampliado (mismo contrato, mismas claves de tile para que el constructor de escenas los use igual):
  village  Aldea Gótica de Oakhaven  → Sprites/Environment/Village/
           suelo de tierra y adoquín, muros, pasarelas de tablones, cabañas de piedra y madera (pequeña,
           grande y en ruinas), farol, valla, puente de piedra, pozo, cofre (cerrado/abierto), poste,
           yunque, puesto de hierbas, fondo al anochecer y silueta lejana del castillo.
  forest   Bosque de los Susurros    → Sprites/Environment/Forest/
           suelo de musgo, corteza, plataformas de raíz, tronco antiguo, follaje, arbusto, setas
           luminosas, lápida, arco de raíces, objetos de misión (Flor de Luna, Hierro Estelar,
           Relicario), fondo de bosque nocturno y el Árbol de los Susurros (hojas doradas y rojizas).
  stalker  Root Stalker (enemigo)    → Sprites/Enemies/WhisperingWoods/  (buried, emerge, walk, windup,
           lunge, burrow; a escala 3 como el resto de personajes)

Uso:
  blender --background --factory-startup --python Tools/generate_tileset_blender.py -- [--only castle,village,forest,stalker] [--no-render]
"""

import argparse
import json
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import bmesh  # noqa: E402
import bpy  # noqa: E402
import numpy as np  # noqa: E402
from mathutils import Vector  # noqa: E402

import kom_blender_common as K  # noqa: E402

R = K.load_render_module()
PPU = 32
OUT_DIR = os.path.join(K.ART_DIR, "Sprites", "Environment", "CastleLibrary")
ASSET = "env_castlelibrary"
ATLAS_WIDTH = 256


def parse_args():
    p = argparse.ArgumentParser(description="Tileset gótico (The Keeper of Memories)")
    p.add_argument("--only", default="castle", help="sets separados por comas: castle, village, forest, stalker")
    p.add_argument("--anims", default=None, help="solo estas animaciones del Root Stalker")
    p.add_argument("--no-render", action="store_true")
    return p.parse_args(K.script_args())


# ---------------------------------------------------------------- materiales

def noisy_toon(name, hex_a, hex_b, scale=6.0, threshold=0.55, shade=1.0, rim=0.35):
    """Toon con dos tonos de piedra repartidos por ruido (textura de sillar a 32 px)."""
    mat = K.toon_material(name, hex_a, rim=rim, shade=shade)
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    if any(n.type == "TEX_NOISE" for n in nodes):
        return mat
    group = next(n for n in nodes if n.type == "GROUP")
    noise = nodes.new("ShaderNodeTexNoise")
    noise.inputs["Scale"].default_value = scale
    noise.inputs["Detail"].default_value = 2.0
    ramp = nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.interpolation = "CONSTANT"
    ramp.color_ramp.elements[0].color = K.hex_lin(hex_a, shade)
    ramp.color_ramp.elements[1].position = threshold
    ramp.color_ramp.elements[1].color = K.hex_lin(hex_b, shade)
    links.new(noise.outputs["Fac"], ramp.inputs["Fac"])
    links.new(ramp.outputs["Color"], group.inputs["Base"])
    return mat


def materials():
    m = {
        "stone": noisy_toon("ENV_stone", "#4E4A66", "#57536F", scale=7.0),
        "stone_top": noisy_toon("ENV_stone_top", "#6C6788", "#625D7E", scale=9.0, rim=0.6),
        "stone_dark": noisy_toon("ENV_stone_dark", "#2F2B42", "#34304A", scale=6.0, rim=0.2),
        "column": noisy_toon("ENV_column", "#5C5876", "#555170", scale=5.0, rim=0.5),
        "mortar": K.toon_material("ENV_mortar", "#17141F", rim=0.0),
        "crack": K.toon_material("ENV_crack", "#100E16", rim=0.0),
        "moss": K.toon_material("ENV_moss", "#3C4F4A", rim=0.3),
        "iron": K.toon_material("ENV_iron", "#3E3A4C", rim=0.7),
        "wax": K.toon_material("ENV_wax", "#E9DFC6", emission_hex="#FFB050", emission=0.15, rim=0.0),
        "flame": K.flat_emissive("ENV_flame", K.PALETTE["candle"]),
        "flame_core": K.flat_emissive("ENV_flame_core", "#FFE9B8"),
        "wood": K.toon_material("ENV_wood", "#3A2A26", rim=0.4),
        "wood_dark": K.toon_material("ENV_wood_dark", "#241915", rim=0.1),
        "sky": K.flat_emissive("ENV_sky", "#1B2340"),
        "lead": K.toon_material("ENV_lead", "#141019", rim=0.0),
        "moonlit": K.flat_emissive("ENV_moonlit", "#C8D6F0"),
    }
    glass = ["#3E5FA8", "#6F8FD0", "#8FA8D8", "#5B3F8F", "#2F4C86", "#A84A5A"]
    m["glass"] = [K.flat_emissive(f"ENV_glass_{i}", c, 1.0) for i, c in enumerate(glass)]
    books = ["#5A2430", "#2E3A5C", "#6B5A2E", "#2F4A3A", "#4B2E4F", "#7A6A55", "#3D2A3F"]
    m["books"] = [K.toon_material(f"ENV_book_{i}", c, rim=0.25) for i, c in enumerate(books)]
    m["books_far"] = [K.toon_material(f"ENV_bookfar_{i}", c, rim=0.0, shade=0.55) for i, c in enumerate(books)]
    m["wood_far"] = K.toon_material("ENV_wood_far", "#3A2A26", rim=0.0, shade=0.6)
    m["stone_far"] = noisy_toon("ENV_stone_far", "#3B3852", "#403C58", scale=3.0, shade=0.8, rim=0.0)
    return m


# ---------------------------------------------------------------- módulos (cada uno en su zona del mundo)

class Module:
    def __init__(self, name, w, h, origin_x, kind="tile", normals=True, pivot=(0.5, 0.5)):
        self.name, self.w, self.h, self.x0 = name, w, h, origin_x
        self.kind, self.normals, self.pivot = kind, normals, pivot


def stone_block(m, name, x0, z0, w, h, mat, inset=0.03, depth=0.4, bevel=0.04):
    """Sillar con junta de mortero alrededor: al repetir el tile se ve la retícula de bloques."""
    K.box(f"{name}_mortar", (w, 0.1, h), (x0 + w / 2, depth / 2 + 0.05, z0 + h / 2), m["mortar"])
    return K.box(f"{name}_block", (w - inset * 2, depth, h - inset * 2), (x0 + w / 2, 0, z0 + h / 2), mat,
                 bevel=bevel)


def build_floor_top(m, x0, variant):
    stone_block(m, f"floortop{variant}", x0, 0.0, 1.0, 0.80, m["stone"])
    # Remate: losa labrada más clara que sobresale y recibe la luz por el chaflán.
    K.box(f"floortop{variant}_cap", (1.0, 0.5, 0.22), (x0 + 0.5, -0.03, 0.89), m["stone_top"], bevel=0.06)
    K.box(f"floortop{variant}_groove", (1.0, 0.02, 0.03), (x0 + 0.5, -0.21, 0.70), m["mortar"])
    if variant == "b":
        K.prism_xz("floortopb_crack", [(x0 + 0.30, 0.55), (x0 + 0.36, 0.40), (x0 + 0.33, 0.30), (x0 + 0.42, 0.12),
                                       (x0 + 0.40, 0.30), (x0 + 0.43, 0.42), (x0 + 0.37, 0.56)],
                   -0.22, -0.19, m["crack"])
        K.box("floortopb_moss", (0.30, 0.04, 0.05), (x0 + 0.72, -0.27, 0.79), m["moss"])


def build_floor_fill(m, x0, variant):
    if variant == "a":
        stone_block(m, "fill_a", x0, 0.0, 1.0, 1.0, m["stone"])
    else:
        stone_block(m, "fill_b_low", x0, 0.0, 1.0, 0.5, m["stone"])
        stone_block(m, "fill_b_high", x0, 0.5, 1.0, 0.5, m["stone"])


def build_wall(m, x0, variant):
    stone_block(m, f"wall{variant}_low", x0, 0.0, 1.0, 0.5, m["stone_dark"], bevel=0.03)
    if variant == "a":
        stone_block(m, "walla_hl", x0, 0.5, 0.5, 0.5, m["stone_dark"], bevel=0.03)
        stone_block(m, "walla_hr", x0 + 0.5, 0.5, 0.5, 0.5, m["stone_dark"], bevel=0.03)
    else:
        stone_block(m, "wallb_high", x0, 0.5, 1.0, 0.5, m["stone_dark"], bevel=0.03)
        K.prism_xz("wallb_crack", [(x0 + 0.62, 0.95), (x0 + 0.66, 0.80), (x0 + 0.60, 0.66), (x0 + 0.64, 0.62),
                                   (x0 + 0.69, 0.80), (x0 + 0.66, 0.95)], -0.22, -0.19, m["crack"])


def build_ledge(m, x0, part):
    """Cornisa de 32×16 px (media altura): coincide con las plataformas de 0,5 u del greybox."""
    left = 0.08 if part == "l" else 0.0
    right = 0.08 if part == "r" else 0.0
    w = 1.0 - left - right
    K.box(f"ledge_{part}_slab", (w, 0.5, 0.30), (x0 + left + w / 2, 0, 0.35), m["stone_top"], bevel=0.05)
    K.box(f"ledge_{part}_mold", (w - 0.04, 0.4, 0.14), (x0 + left + w / 2, 0.05, 0.12), m["stone"], bevel=0.04)
    if part in ("l", "r"):
        cx = x0 + (0.22 if part == "l" else 0.78)
        K.prism_xz(f"ledge_{part}_corbel", [(cx - 0.12, 0.06), (cx + 0.12, 0.06), (cx + 0.06, 0.0), (cx - 0.06, 0.0)],
                   -0.15, 0.15, m["stone"])


def fluted_shaft(name, x_center, z0, z1, radius, mat, flutes=12):
    bm = bmesh.new()
    seg = flutes * 2
    ring_lo, ring_hi = [], []
    for i in range(seg):
        a = i / seg * 2 * math.pi
        r = radius * (0.88 if i % 2 else 1.0)
        ring_lo.append(bm.verts.new((x_center + math.cos(a) * r, math.sin(a) * r, z0)))
        ring_hi.append(bm.verts.new((x_center + math.cos(a) * r, math.sin(a) * r, z1)))
    for i in range(seg):
        j = (i + 1) % seg
        bm.faces.new((ring_lo[i], ring_lo[j], ring_hi[j], ring_hi[i]))
    bm.faces.new(ring_hi)
    bm.faces.new(list(reversed(ring_lo)))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return K._finish(name, bm, mat)


def build_column(m, x0, part):
    cx = x0 + 0.5
    if part == "shaft":
        fluted_shaft("col_shaft", cx, -0.01, 1.01, 0.30, m["column"])
    elif part == "capital":
        fluted_shaft("col_cap_shaft", cx, -0.01, 0.42, 0.30, m["column"])
        K.cylinder("col_cap_neck", 0.33, 0.31, 0.50, 0.42, m["stone_top"], segments=16, center_xy=(cx, 0))
        K.cylinder("col_cap_echinus", 0.46, 0.33, 0.78, 0.50, m["column"], segments=16, center_xy=(cx, 0))
        K.box("col_cap_abacus", (1.0, 0.9, 0.22), (cx, 0, 0.89), m["stone_top"], bevel=0.04)
    else:
        fluted_shaft("col_base_shaft", cx, 0.56, 1.01, 0.30, m["column"])
        K.cylinder("col_base_torus", 0.36, 0.42, 0.56, 0.36, m["column"], segments=16, center_xy=(cx, 0))
        K.box("col_base_plinth", (1.0, 0.9, 0.36), (cx, 0, 0.18), m["stone"], bevel=0.04)


def build_candelabra(m, x0, scene):
    cx = x0 + 0.5
    K.prism_xz("cand_foot", [(cx - 0.32, 0.0), (cx + 0.32, 0.0), (cx + 0.10, 0.10), (cx - 0.10, 0.10)],
               -0.1, 0.1, m["iron"])
    K.cylinder("cand_stem", 0.035, 0.045, 1.22, 0.08, m["iron"], segments=8, center_xy=(cx, 0))
    for z in (0.45, 0.9):
        K.sphere(f"cand_knot_{z}", 0.07, (cx, 0, z), m["iron"], segments=8, rings=6)
    K.box("cand_arm", (0.78, 0.06, 0.05), (cx, 0, 1.25), m["iron"])
    for i, dx in enumerate((-0.36, 0.0, 0.36)):
        x = cx + dx
        base_z = 1.25 if dx else 1.30
        K.cylinder(f"cand_cup_{i}", 0.08, 0.04, base_z + 0.09, base_z, m["iron"], segments=8, center_xy=(x, 0))
        h = (0.26, 0.34, 0.22)[i]
        K.cylinder(f"candle_{i}", 0.05, 0.055, base_z + 0.09 + h, base_z + 0.09, m["wax"], segments=8,
                   center_xy=(x, 0))
        top = base_z + 0.09 + h
        K.prism_xz(f"flame_{i}", [(x - 0.045, top + 0.02), (x + 0.045, top + 0.02), (x + 0.035, top + 0.12),
                                  (x, top + 0.22), (x - 0.035, top + 0.12)], -0.12, -0.08, m["flame"])
        K.prism_xz(f"flame_core_{i}", [(x - 0.02, top + 0.03), (x + 0.02, top + 0.03), (x, top + 0.11)],
                   -0.14, -0.12, m["flame_core"])
    K.add_point(scene, "cand_light", (cx, -0.4, 1.75), 4.0, K.PALETTE["candle"], 0.05)


def arch_z(x, half_w, spring_z):
    """Arco apuntado equilátero: z del intradós en la abscisa x (relativa al centro)."""
    r = half_w * 2.0
    cx = half_w if x < 0 else -half_w
    return spring_z + math.sqrt(max(0.0, r * r - (x - cx) ** 2))


def build_window(m, x0, rng):
    cx = x0 + 1.0
    sill, spring = 0.35, 2.3
    outer_half, inner_half = 0.92, 0.68
    outline = []
    steps = 14
    for i in range(steps + 1):
        x = -outer_half + 2 * outer_half * i / steps
        outline.append((cx + x, min(3.98, arch_z(x, outer_half, spring))))
    outline = [(cx + outer_half, 0.12)] + list(reversed(outline)) + [(cx - outer_half, 0.12)]
    K.prism_xz("win_frame", outline, 0.0, 0.3, m["stone"])
    inner = [(cx - inner_half, sill)]
    for i in range(steps + 1):
        x = -inner_half + 2 * inner_half * i / steps
        inner.append((cx + x, arch_z(x, inner_half, spring)))
    inner.append((cx + inner_half, sill))
    K.prism_xz("win_sky", inner, -0.04, -0.01, m["sky"])
    K.box("win_sill", (1.7, 0.4, 0.14), (cx, -0.1, 0.20), m["stone_top"], bevel=0.04)
    K.box("win_mullion", (0.09, 0.12, spring - sill + 0.3), (cx, -0.12, (sill + spring + 0.3) / 2), m["stone"])
    # Rosetón: anillo de piedra con un vidrio claro dentro (la luna lo atraviesa).
    for name, radius, mat, y in (("win_rose", 0.22, m["stone"], -0.10), ("win_rose_glass", 0.15, m["glass"][2], -0.13)):
        K.cylinder(name, radius, radius, 0.02, -0.02, mat, segments=16)
        rose = bpy.data.objects[name]
        rose.rotation_euler = (math.radians(90), 0, 0)
        rose.location = (cx, y, spring + 0.62)

    # Vidrieras en retícula con plomo; una zona superior derecha rota deja ver el cielo y la luna.
    cell = 0.17
    boxes = []
    shards = []
    nx = int(inner_half * 2 / cell) + 1
    nz = int((spring + 1.3 - sill) / cell) + 1
    for ix in range(nx):
        for iz in range(nz):
            x = -inner_half + (ix + 0.5) * cell
            z = sill + (iz + 0.5) * cell
            if abs(x) > inner_half - cell * 0.45 or z > arch_z(x, inner_half, spring) - cell * 0.45:
                continue
            if abs(x) < 0.06:
                continue  # parteluz
            broken = (x > 0.12 and 1.5 < z < 2.6 and rng.random() < 0.75) or rng.random() < 0.06
            if broken:
                if rng.random() < 0.4:
                    shards.append((cx + x, z))
                continue
            colour = rng.choice((0, 0, 1, 1, 2, 3, 4)) if rng.random() > 0.05 else 5
            boxes.append(((cell - 0.025, 0.02, cell - 0.025), (cx + x, -0.06, z), colour))
    K.multi_box("win_glass", boxes, m["glass"])
    for i, (x, z) in enumerate(shards):
        s = cell * 0.5
        K.prism_xz(f"win_shard_{i}", [(x - s, z - s), (x + s * rng.uniform(-0.2, 0.9), z - s),
                                      (x - s * rng.uniform(0.0, 0.6), z + s * rng.uniform(0.2, 0.9))],
                   -0.07, -0.05, m["glass"][rng.choice((1, 2))])
    # Profundidad (−Y = hacia la cámara): parteluz −0,12 · vidrio −0,06 · luna −0,05 · cielo −0,04…−0,01 ·
    # marco 0…0,3. Las juntas entre vidrios y los huecos rotos dejan ver el cielo nocturno.
    K.prism_xz("win_moon", [(cx + 0.36 + 0.09 * math.cos(a), 2.15 + 0.09 * math.sin(a))
                            for a in [i / 10 * 2 * math.pi for i in range(10)]], -0.055, -0.052, m["moonlit"])


def shelf_books(rng, x_start, x_end, z_bottom, gap, depth, materials_count, lean_prob=0.08):
    boxes = []
    x = x_start + 0.02
    while x < x_end - 0.05:
        w = rng.uniform(0.05, 0.11)
        if x + w > x_end - 0.01:
            break
        h = gap * rng.uniform(0.55, 0.9)
        idx = rng.randrange(materials_count)
        if rng.random() < lean_prob and x + w + 0.08 < x_end:
            # libro tumbado: más ancho que alto
            boxes.append(((h * 0.9, depth * 0.8, w), (x + h * 0.45, 0, z_bottom + w / 2), idx))
            x += h * 0.9 + 0.01
            continue
        boxes.append(((w, depth, h), (x + w / 2, 0, z_bottom + h / 2), idx))
        x += w + rng.uniform(0.0, 0.015)
    return boxes


def build_bookshelf(m, x0, w, h, rng, far=False, name="shelf"):
    wood = m["wood_far"] if far else m["wood"]
    books = m["books_far"] if far else m["books"]
    K.box(f"{name}_back", (w, 0.05, h), (x0 + w / 2, 0.28, h / 2), m["wood_dark"])
    K.box(f"{name}_side_l", (0.12, 0.6, h), (x0 + 0.06, 0, h / 2), wood, bevel=0.02)
    K.box(f"{name}_side_r", (0.12, 0.6, h), (x0 + w - 0.06, 0, h / 2), wood, bevel=0.02)
    K.box(f"{name}_cornice", (w, 0.7, 0.18), (x0 + w / 2, -0.03, h - 0.09), wood, bevel=0.03)
    K.box(f"{name}_plinth", (w, 0.66, 0.16), (x0 + w / 2, -0.02, 0.08), wood, bevel=0.02)
    shelves = max(2, int((h - 0.34) / 0.85))
    gap = (h - 0.34) / shelves
    boxes = []
    for i in range(shelves):
        z = 0.16 + i * gap
        K.box(f"{name}_board_{i}", (w - 0.2, 0.55, 0.05), (x0 + w / 2, 0, z + 0.025), wood)
        boxes += shelf_books(rng, x0 + 0.12, x0 + w - 0.12, z + 0.05, gap - 0.07, 0.42, len(books))
    K.multi_box(f"{name}_books", boxes, books)


def build_bg_far(m, x0, rng):
    """Estanterías colosales: 4 módulos de 5 u con pilastras en los bordes (repetible a 20 u)."""
    width, height = 20.0, 12.0
    K.box("bg_wall", (width, 0.1, height), (x0 + width / 2, 1.0, height / 2), m["stone_far"])
    for k in range(4):
        build_bookshelf(m, x0 + k * 5.0 + 0.45, 4.1, 10.2, rng, far=True, name=f"bgshelf_{k}")
    for k in range(5):
        px = x0 + k * 5.0
        K.box(f"bg_pilaster_{k}", (0.8, 0.8, height), (px, -0.1, height / 2), m["stone_far"], bevel=0.05)
        K.box(f"bg_pilaster_cap_{k}", (1.0, 0.9, 0.3), (px, -0.15, 10.4), m["stone_far"], bevel=0.05)
    for k in range(4):
        # arcos apuntados entre pilastras, arriba del todo
        cx = x0 + k * 5.0 + 2.5
        pts = []
        for i in range(17):
            x = -2.1 + 4.2 * i / 16
            pts.append((cx + x, min(height + 0.1, arch_z(x, 2.1, 10.5) * 0.92 + 0.9)))
        poly = [(cx + 2.1, height + 0.1)] + list(reversed(pts)) + [(cx - 2.1, height + 0.1)]
        K.prism_xz(f"bg_arch_{k}", poly, -0.05, 0.3, m["stone_far"])
    # Barandilla de la galería superior.
    K.box("bg_gallery", (width, 0.5, 0.18), (x0 + width / 2, -0.4, 6.0), m["wood_far"])
    for i in range(41):
        K.box(f"bg_baluster_{i}", (0.05, 0.05, 0.45), (x0 + i * 0.5, -0.45, 6.31), m["wood_far"])
    K.box("bg_gallery_rail", (width, 0.12, 0.06), (x0 + width / 2, -0.45, 6.55), m["wood_far"])


# ---------------------------------------------------------------- render y atlas (compartido por todos los sets)

def make_camera(scene):
    cam = bpy.data.objects.new("TileCamera", bpy.data.cameras.new("TileCamera"))
    scene.collection.objects.link(cam)
    scene.camera = cam
    cam.data.clip_start, cam.data.clip_end = 0.1, 100.0
    scene.frame_start = scene.frame_end = 1
    return cam


def render_module(scene, mod, cam):
    w_px, h_px = int(round(mod.w * PPU)), int(round(mod.h * PPU))
    R.configure_render(scene, w_px, h_px)
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = max(mod.w, mod.h)
    cam.location = (mod.x0 + mod.w / 2.0, -30.0, mod.h / 2.0)
    cam.rotation_euler = (math.radians(90.0), 0.0, 0.0)
    albedo, normals = R.render_passes(scene, [1], normals=mod.normals, outline=False)
    return albedo[0], (normals[0] if normals else None)


def pack(items, width):
    """Empaquetado por estantes de abajo arriba, en múltiplos de 16 px. Devuelve {nombre: (x, y)}."""
    placed = {}
    x = y = shelf_h = 0
    for name, w, h in sorted(items, key=lambda it: (-it[2], -it[1])):
        if x + w > width:
            x, y = 0, y + shelf_h
            shelf_h = 0
        placed[name] = (x, y)
        x += w
        shelf_h = max(shelf_h, h)
    return placed, y + shelf_h


def render_atlas(scene, cam, modules, asset, out_dir, width):
    """Renderiza cada módulo y los empaqueta en <asset>_tileset.png / _n.png / .json (rect + pivote por sprite)."""
    os.makedirs(out_dir, exist_ok=True)
    renders = {}
    for mod in modules:
        renders[mod.name] = render_module(scene, mod, cam)
        print(f"[KOM] {asset}: módulo {mod.name} ({mod.w}x{mod.h} tiles)")

    items = [(mod.name, int(mod.w * PPU), int(mod.h * PPU)) for mod in modules]
    placed, height = pack(items, width)
    atlas = np.zeros((height, width, 4), dtype=np.float32)
    natlas = np.zeros((height, width, 4), dtype=np.float32)
    natlas[..., :3] = (0.5, 0.5, 1.0)
    sprites = []
    for mod in modules:
        px, npx = renders[mod.name]
        ax, ay = placed[mod.name]
        h, w = px.shape[:2]
        atlas[ay:ay + h, ax:ax + w] = px  # numpy va de abajo arriba, igual que los rect de Unity
        if npx is not None:
            natlas[ay:ay + h, ax:ax + w] = npx
        sprites.append({"name": f"{asset}_{mod.name}", "kind": mod.kind, "x": ax, "y": ay, "w": w, "h": h,
                        "pivot": list(mod.pivot)})
    base = os.path.join(out_dir, f"{asset}_tileset")
    R.save_png(atlas, base + ".png", non_color=False)
    R.save_png(natlas, base + "_n.png", non_color=True)
    with open(base + ".json", "w", encoding="utf-8") as f:
        json.dump({"asset": f"{asset}_tileset", "type": "atlas", "ppu": PPU, "width": width,
                   "height": height, "normals": True, "sprites": sprites}, f, indent=2)
    print(f"[KOM] atlas {width}x{height} -> {base}.png ({len(sprites)} sprites)")


def render_single(scene, cam, mod, out_dir, file_name, opaque=False, parallax=None):
    """Sprite suelto (fondo parallax o prop grande): <file_name>.png + .json con su tipo."""
    os.makedirs(out_dir, exist_ok=True)
    px, _ = render_module(scene, mod, cam)
    if opaque:
        px[..., 3] = 1.0
    base = os.path.join(out_dir, file_name)
    R.save_png(px, base + ".png", non_color=False)
    meta = {"asset": file_name, "type": "background" if opaque else "prop", "ppu": PPU,
            "normals": False, "pivot": list(mod.pivot)}
    if parallax is not None:
        meta.update({"parallax": parallax, "tileable_x": True})
    with open(base + ".json", "w", encoding="utf-8") as f:
        json.dump(meta, f, indent=2)
    print(f"[KOM] {file_name} -> {base}.png")


class ModuleList:
    """Coloca cada módulo en su propia zona del mundo (separados 6 u) y recuerda el orden."""

    def __init__(self):
        self.modules = []
        self.x = 0.0

    def add(self, name, w, h, builder, kind="tile", normals=True, pivot=(0.5, 0.5)):
        mod = Module(name, w, h, self.x, kind, normals, pivot)
        builder(mod.x0)
        self.modules.append(mod)
        self.x += w + 6.0
        return mod


# ---------------------------------------------------------------- set 1: Castillo-Biblioteca (sin cambios)

def build_castle(args):
    scene = K.reset_scene()
    K.add_sun(scene, "KOM_Moon", (-0.45, -0.7, 0.75), energy=1.0, shadows=True)
    m = materials()
    rng = K.seeded(1907)

    ml = ModuleList()
    ml.add("floor_top_a", 1, 1, lambda x0: build_floor_top(m, x0, "a"))
    ml.add("floor_top_b", 1, 1, lambda x0: build_floor_top(m, x0, "b"))
    ml.add("floor_fill_a", 1, 1, lambda x0: build_floor_fill(m, x0, "a"))
    ml.add("floor_fill_b", 1, 1, lambda x0: build_floor_fill(m, x0, "b"))
    ml.add("wall_a", 1, 1, lambda x0: build_wall(m, x0, "a"))
    ml.add("wall_b", 1, 1, lambda x0: build_wall(m, x0, "b"))
    ml.add("ledge_l", 1, 0.5, lambda x0: build_ledge(m, x0, "l"))
    ml.add("ledge_m", 1, 0.5, lambda x0: build_ledge(m, x0, "m"))
    ml.add("ledge_r", 1, 0.5, lambda x0: build_ledge(m, x0, "r"))
    ml.add("column_capital", 1, 1, lambda x0: build_column(m, x0, "capital"))
    ml.add("column_shaft", 1, 1, lambda x0: build_column(m, x0, "shaft"))
    ml.add("column_base", 1, 1, lambda x0: build_column(m, x0, "base"))
    ml.add("candelabra", 1, 2, lambda x0: build_candelabra(m, x0, scene), kind="prop", pivot=(0.5, 0.0))
    ml.add("window_broken", 2, 4, lambda x0: build_window(m, x0, rng), kind="prop", pivot=(0.5, 0.0))
    ml.add("bookshelf", 3, 5, lambda x0: build_bookshelf(m, x0, 3.0, 5.0, rng), kind="prop", pivot=(0.5, 0.0))
    bg = Module("bg_far", 20, 12, -200.0, "background", normals=False, pivot=(0.5, 0.0))
    build_bg_far(m, bg.x0, rng)

    cam = make_camera(scene)
    K.save_blend(os.path.join(K.SOURCE_DIR, "env", "castlelibrary_tileset.blend"))
    if args.no_render:
        return
    render_atlas(scene, cam, ml.modules, ASSET, OUT_DIR, ATLAS_WIDTH)
    render_single(scene, cam, bg, OUT_DIR, f"{ASSET}_bg_far", opaque=True, parallax=0.9)


# ---------------------------------------------------------------- utilidades de modelado para los sets nuevos

def blade_row(name, x0, x1, z, height, mat, rng, y=-0.27, density=14):
    """Fila de briznas (hierba, helechos) en el borde superior de un tile."""
    for i in range(int((x1 - x0) * density)):
        x = x0 + (i + rng.uniform(0.1, 0.9)) / density
        h = height * rng.uniform(0.5, 1.0)
        lean = rng.uniform(-0.03, 0.03)
        K.prism_xz(f"{name}_{i}", [(x - 0.022, z), (x + 0.022, z), (x + lean, z + h)], y - 0.02, y + 0.02, mat)


def root_stroke(name, pts, width, mat, y=(-0.26, -0.2), parent=None):
    """Raíz retorcida: tramos rectos encadenados con un grosor que se afina hacia la punta."""
    for i in range(len(pts) - 1):
        (xa, za), (xb, zb) = pts[i], pts[i + 1]
        wa = width * (1.0 - i / len(pts) * 0.6)
        wb = width * (1.0 - (i + 1) / len(pts) * 0.6)
        dx, dz = xb - xa, zb - za
        length = math.hypot(dx, dz) or 1e-6
        nx, nz = -dz / length, dx / length
        K.prism_xz(f"{name}_{i}", [(xa + nx * wa / 2, za + nz * wa / 2), (xb + nx * wb / 2, zb + nz * wb / 2),
                                   (xb - nx * wb / 2, zb - nz * wb / 2), (xa - nx * wa / 2, za - nz * wa / 2)],
                   y[0], y[1], mat, parent)


def leaf_cluster(name, cx, cz, rx, rz, count, mats, rng, y=0.0, size=(0.18, 0.34), emissive=None, emissive_ratio=0.0):
    """Copa de hojas: muchas esferas aplastadas repartidas en una elipse (se leen como follaje a 32 px)."""
    for i in range(count):
        a = rng.uniform(0, 2 * math.pi)
        r = math.sqrt(rng.random())
        x = cx + math.cos(a) * rx * r
        z = cz + math.sin(a) * rz * r
        mat = emissive if emissive is not None and rng.random() < emissive_ratio else rng.choice(mats)
        s = rng.uniform(*size)
        K.sphere(f"{name}_{i}", s, (x, y + rng.uniform(-0.25, 0.25), z), mat, segments=8, rings=5,
                 scale=(1.0, 0.7, 0.8), smooth=False)


# ---------------------------------------------------------------- set 2: Aldea Gótica (Village_Oakhaven)

VILLAGE_ASSET = "env_village"
VILLAGE_DIR = os.path.join(K.ART_DIR, "Sprites", "Environment", "Village")


def village_materials():
    return {
        "dirt": noisy_toon("VIL_dirt", "#4A3A30", "#54423A", scale=8.0, rim=0.25),
        "grass": noisy_toon("VIL_grass", "#3F5236", "#4B613E", scale=10.0, rim=0.6),
        "grass_dark": K.toon_material("VIL_grass_dark", "#2F4029", rim=0.3),
        "cobble": noisy_toon("VIL_cobble", "#5E5866", "#6A6474", scale=9.0, rim=0.55),
        "stone": noisy_toon("VIL_stone", "#5A5462", "#625C6C", scale=7.0, rim=0.4),
        "stone_dark": noisy_toon("VIL_stone_dark", "#3A3644", "#403B4B", scale=6.0, rim=0.2),
        "mortar": K.toon_material("VIL_mortar", "#17141F", rim=0.0),
        "wood": K.toon_material("VIL_wood", "#5A4130", rim=0.45),
        "wood_dark": K.toon_material("VIL_wood_dark", "#3A2A20", rim=0.2),
        "beam": K.toon_material("VIL_beam", "#2E2119", rim=0.3),
        "plaster": noisy_toon("VIL_plaster", "#8C7F6E", "#837666", scale=5.0, rim=0.35),
        "plaster_dirty": noisy_toon("VIL_plaster_dirty", "#6B6156", "#5E554B", scale=6.0, rim=0.2),
        "roof": noisy_toon("VIL_roof", "#3E3A52", "#46415C", scale=12.0, rim=0.7),
        "roof_ridge": K.toon_material("VIL_roof_ridge", "#2A2738", rim=0.4),
        "iron": K.toon_material("VIL_iron", "#3E3A4C", rim=0.7),
        "gold": K.toon_material("VIL_gold", "#E8C468", emission_hex="#E8C468", emission=0.35, rim=0.8),
        "window": K.flat_emissive("VIL_window", "#E8A050", 1.0),
        "window_dark": K.toon_material("VIL_window_dark", "#15121C", rim=0.0),
        "glass": K.flat_emissive("VIL_lamp_glass", "#FFC56E", 1.2),
        "flame": K.flat_emissive("VIL_flame", "#FFE9B8", 1.0),
        "water": K.toon_material("VIL_water", "#2E4466", emission_hex="#3A5A8A", emission=0.15, rim=0.9),
        "cloth": K.toon_material("VIL_cloth", "#7A2E35", rim=0.4),
        "herb": K.toon_material("VIL_herb", "#4E7A48", rim=0.5),
        "jar": K.toon_material("VIL_jar", "#6FA8A0", emission_hex="#6FD8C8", emission=0.25, rim=0.8),
        "sky": K.flat_emissive("VIL_sky", "#2B2645"),
        "sky_low": K.flat_emissive("VIL_sky_low", "#4A3A58"),
        "horizon": K.flat_emissive("VIL_horizon", "#7A5058"),
        "moon": K.flat_emissive("VIL_moon", "#E8E4D0"),
        "hill_far": K.flat_emissive("VIL_hill_far", "#231F35"),
        "hill_near": K.flat_emissive("VIL_hill_near", "#1A1728"),
        "house_far": K.flat_emissive("VIL_house_far", "#14121E"),
        "window_far": K.flat_emissive("VIL_window_far", "#C8843C"),
        "castle_far": K.flat_emissive("VIL_castle_far", "#110F1A"),
    }


def v_floor_top(m, x0, variant, rng):
    K.box(f"vft{variant}_dirt", (1.0, 0.45, 0.78), (x0 + 0.5, 0.0, 0.39), m["dirt"], bevel=0.02)
    if variant == "a":
        K.box("vfta_grass", (1.0, 0.5, 0.2), (x0 + 0.5, -0.02, 0.84), m["grass"], bevel=0.05)
        blade_row("vfta_blade", x0, x0 + 1.0, 0.92, 0.08, m["grass"], rng)
        K.box("vfta_pebble", (0.12, 0.05, 0.07), (x0 + 0.3, -0.24, 0.42), m["stone"], bevel=0.02)
    else:
        boxes = []
        x = x0
        k = 0
        while x < x0 + 1.0 - 0.02:
            w = min(rng.uniform(0.18, 0.3), x0 + 1.0 - x)
            boxes.append(((w - 0.03, 0.5, 0.18), (x + w / 2, -0.02, 0.88), k % 2, 0.04))
            x += w
            k += 1
        K.box("vftb_bed", (1.0, 0.48, 0.12), (x0 + 0.5, -0.01, 0.74), m["mortar"])
        K.multi_box("vftb_cobbles", boxes, [m["cobble"], m["stone"]])
        blade_row("vftb_blade", x0 + 0.7, x0 + 0.95, 0.96, 0.08, m["grass_dark"], rng, density=10)


def v_floor_fill(m, x0, variant, rng):
    K.box(f"vff{variant}", (1.0, 0.45, 1.0), (x0 + 0.5, 0.0, 0.5), m["dirt"])
    stones = []
    for i in range(3 if variant == "a" else 5):
        w, h = rng.uniform(0.12, 0.26), rng.uniform(0.08, 0.16)
        stones.append(((w, 0.08, h), (x0 + rng.uniform(0.15, 0.85), -0.24, rng.uniform(0.1, 0.9)), i % 2, 0.03))
    K.multi_box(f"vff{variant}_stones", stones, [m["stone"], m["stone_dark"]])


def v_wall(m, x0, variant):
    stone_block(m, f"vw{variant}_low", x0, 0.0, 1.0, 0.5, m["stone_dark"], bevel=0.03)
    if variant == "a":
        stone_block(m, "vwa_hl", x0, 0.5, 0.6, 0.5, m["stone"], bevel=0.03)
        stone_block(m, "vwa_hr", x0 + 0.6, 0.5, 0.4, 0.5, m["stone_dark"], bevel=0.03)
    else:
        stone_block(m, "vwb_high", x0, 0.5, 1.0, 0.5, m["stone"], bevel=0.03)
        K.box("vwb_moss", (0.34, 0.04, 0.06), (x0 + 0.3, -0.23, 0.97), m["grass_dark"])


def v_ledge(m, x0, part):
    """Pasarela de tablones (32×16 px) con vigas; los extremos llevan una escuadra de madera."""
    K.box(f"vl_{part}_plank", (1.0, 0.5, 0.18), (x0 + 0.5, 0.0, 0.38), m["wood"], bevel=0.03)
    for dx in (0.25, 0.75):
        K.box(f"vl_{part}_gap_{dx}", (0.015, 0.02, 0.18), (x0 + dx, -0.26, 0.38), m["beam"])
    K.box(f"vl_{part}_beam", (1.0, 0.36, 0.1), (x0 + 0.5, 0.05, 0.24), m["beam"])
    if part in ("l", "r"):
        cx = x0 + (0.2 if part == "l" else 0.8)
        sign = 1 if part == "l" else -1
        K.prism_xz(f"vl_{part}_brace", [(cx, 0.22), (cx + 0.06 * sign, 0.22), (cx + 0.06 * sign, 0.0), (cx, 0.0)],
                   -0.12, 0.12, m["beam"])
    for dx in (0.1, 0.9):
        K.box(f"vl_{part}_nail_{dx}", (0.03, 0.02, 0.03), (x0 + dx, -0.27, 0.41), m["iron"])


def v_window(m, name, cx, cz, w, h, lit=True, boarded=False):
    K.box(f"{name}_frame", (w + 0.12, 0.08, h + 0.12), (cx, -0.28, cz), m["beam"])
    K.box(f"{name}_glass", (w, 0.06, h), (cx, -0.3, cz), m["window"] if lit else m["window_dark"])
    K.box(f"{name}_mull_v", (0.04, 0.04, h), (cx, -0.34, cz), m["beam"])
    K.box(f"{name}_mull_h", (w, 0.04, 0.04), (cx, -0.34, cz), m["beam"])
    K.box(f"{name}_sill", (w + 0.2, 0.14, 0.05), (cx, -0.32, cz - h / 2 - 0.06), m["wood"])
    if boarded:
        for k, (dz, ang) in enumerate(((0.1, 12), (-0.12, -9))):
            plank = K.box(f"{name}_board_{k}", (w + 0.25, 0.04, 0.09), (0, 0, 0), m["wood"])
            plank.location = (cx, -0.37, cz + dz)
            plank.rotation_euler = (0.0, math.radians(ang), 0.0)


def v_cabin(m, x0, w, h, kind, rng):
    """Cabaña de piedra y entramado: zócalo de piedra, muros de yeso con vigas, tejado de pizarra."""
    name = f"cab_{kind}"
    cx = x0 + w / 2
    base_h = 0.9
    wall_top = h * 0.55
    K.box(f"{name}_base", (w - 0.4, 0.6, base_h), (cx, 0.0, base_h / 2), m["stone"], bevel=0.04)
    K.box(f"{name}_wall", (w - 0.6, 0.5, wall_top - base_h), (cx, 0.0, (base_h + wall_top) / 2),
          m["plaster_dirty"] if kind == "ruined" else m["plaster"])
    for k in range(int((w - 0.6) / 0.42)):
        K.box(f"{name}_course_{k}", (0.36, 0.04, 0.03), (x0 + 0.5 + k * 0.42, -0.31, base_h * (0.35 + 0.3 * (k % 2))), m["mortar"])
    # Entramado: postes, carreras y tornapuntas en diagonal.
    posts = [x0 + 0.32, cx, x0 + w - 0.32]
    for i, px in enumerate(posts):
        K.box(f"{name}_post_{i}", (0.14, 0.1, wall_top - base_h + 0.1), (px, -0.27, (base_h + wall_top) / 2), m["beam"])
    K.box(f"{name}_plate", (w - 0.5, 0.12, 0.14), (cx, -0.27, wall_top), m["beam"])
    K.box(f"{name}_rail", (w - 0.5, 0.1, 0.1), (cx, -0.27, base_h + 0.05), m["beam"])
    for i in range(len(posts) - 1):
        a, b = posts[i] + 0.07, posts[i + 1] - 0.07
        mid = base_h + (wall_top - base_h) * 0.5
        K.prism_xz(f"{name}_brace_{i}", [(a, mid - 0.05), (a + 0.08, mid - 0.05), (b, wall_top - 0.08), (b - 0.08, wall_top - 0.08)],
                   -0.29, -0.25, m["beam"])
    # Puerta y ventanas.
    door_x = x0 + w * (0.3 if w > 4.5 else 0.38)
    K.box(f"{name}_door_frame", (0.9, 0.1, 1.55), (door_x, -0.3, 0.78), m["beam"])
    K.box(f"{name}_door", (0.72, 0.08, 1.42), (door_x, -0.33, 0.72), m["wood_dark"] if kind != "ruined" else m["window_dark"])
    if kind != "ruined":
        K.box(f"{name}_door_ring", (0.08, 0.04, 0.08), (door_x + 0.22, -0.38, 0.7), m["iron"])
    K.box(f"{name}_step", (1.1, 0.5, 0.12), (door_x, -0.2, 0.06), m["stone"])
    lit = kind != "ruined"
    v_window(m, f"{name}_win0", x0 + w * 0.68, (base_h + wall_top) / 2 + 0.1, 0.62, 0.62, lit, boarded=kind == "ruined")
    if w >= 5.5:
        v_window(m, f"{name}_win1", x0 + w * 0.86, (base_h + wall_top) / 2 + 0.1, 0.5, 0.62, lit)
    # Tejado de pizarra a dos aguas con alero.
    peak = h - 0.05
    over = -0.05  # el alero no se sale del módulo (el render recorta en sus bordes)
    if kind == "ruined":
        # Tejado hundido: dos faldones rotos, vigas al aire y un hueco al cielo.
        eave_l, eave_r = x0 - over, x0 + w + over

        def slope(x):  # altura del tejado intacto en la abscisa x
            edge = eave_l if x < cx else eave_r
            return wall_top + (peak - wall_top) * (1.0 - abs(x - cx) / abs(cx - edge))

        K.prism_xz(f"{name}_roof_l", [(eave_l, wall_top - 0.05), (cx - 0.75, wall_top - 0.05), (cx - 0.85, wall_top + 0.4),
                                      (cx - 0.55, slope(cx - 0.55) - 0.3), (cx - 0.35, slope(cx - 0.35))],
                   -0.36, 0.3, m["roof"])
        K.prism_xz(f"{name}_roof_r", [(cx + 0.55, wall_top - 0.05), (eave_r, wall_top - 0.05), (cx + 0.75, slope(cx + 0.75)),
                                      (cx + 0.65, slope(cx + 0.65) - 0.35)],
                   -0.36, 0.3, m["roof"])
        for k in range(4):
            x = cx - 0.6 + k * 0.42
            rafter = K.box(f"{name}_rafter_{k}", (0.07, 0.08, (peak - wall_top) * 0.9), (0, 0, 0), m["beam"])
            rafter.location = (x, -0.2, wall_top + (peak - wall_top) * 0.45)
            rafter.rotation_euler = (0.0, math.radians(rng.uniform(-35, 35)), 0.0)
        for k in range(5):
            K.box(f"{name}_rubble_{k}", (rng.uniform(0.15, 0.3), 0.3, rng.uniform(0.08, 0.16)),
                  (x0 + rng.uniform(0.3, w - 0.3), -0.35, 0.06), m["stone_dark"], bevel=0.03)
        K.box(f"{name}_crack", (0.06, 0.03, 0.5), (x0 + w * 0.55, -0.3, base_h + 0.4), m["mortar"])
    else:
        K.prism_xz(f"{name}_roof", [(x0 - over, wall_top - 0.05), (x0 + w + over, wall_top - 0.05), (cx, peak)],
                   -0.36, 0.3, m["roof"])
        K.prism_xz(f"{name}_roof_trim", [(x0 - over, wall_top - 0.05), (x0 + w + over, wall_top - 0.05),
                                         (x0 + w + over - 0.08, wall_top + 0.06), (x0 - over + 0.08, wall_top + 0.06)],
                   -0.4, -0.36, m["roof_ridge"])
        for k in range(1, 5):
            z = wall_top + (peak - wall_top) * k / 5
            half = (w / 2 + over) * (1 - k / 5)
            K.box(f"{name}_slate_{k}", (half * 2, 0.02, 0.025), (cx, -0.37, z), m["roof_ridge"])
        if kind == "large":
            K.box(f"{name}_chimney", (0.45, 0.4, 1.3), (x0 + w * 0.74, 0.05, peak - 0.6), m["stone"], bevel=0.03)
            K.box(f"{name}_chimney_cap", (0.58, 0.48, 0.12), (x0 + w * 0.74, 0.05, peak + 0.08), m["stone_dark"])


def v_lantern(m, x0, scene):
    cx = x0 + 0.5
    K.box("vlan_base", (0.36, 0.3, 0.16), (cx, 0, 0.08), m["stone"], bevel=0.03)
    K.cylinder("vlan_post", 0.05, 0.065, 2.3, 0.14, m["iron"], segments=8, center_xy=(cx, 0))
    K.box("vlan_arm", (0.42, 0.05, 0.05), (cx + 0.12, 0, 2.28), m["iron"])
    lamp_x = cx + 0.28
    K.prism_xz("vlan_cap", [(lamp_x - 0.18, 2.12), (lamp_x + 0.18, 2.12), (lamp_x, 2.3)], -0.12, 0.12, m["iron"])
    K.box("vlan_glass", (0.24, 0.2, 0.34), (lamp_x, 0, 1.94), m["glass"])
    for dx in (-0.12, 0.12):
        K.box(f"vlan_bar_{dx}", (0.03, 0.03, 0.36), (lamp_x + dx, -0.11, 1.94), m["iron"])
    K.box("vlan_bottom", (0.3, 0.24, 0.05), (lamp_x, 0, 1.75), m["iron"])
    K.add_point(scene, "vlan_light", (lamp_x, -0.5, 1.95), 6.0, K.PALETTE["candle"], 0.05)


def v_fence(m, x0, rng):
    for k in range(7):
        x = x0 + 0.15 + k * 0.28
        h = 0.78 + rng.uniform(-0.06, 0.04)
        lean = rng.uniform(-0.02, 0.02)
        K.prism_xz(f"vfence_picket_{k}", [(x - 0.06, 0.0), (x + 0.06, 0.0), (x + 0.06 + lean, h - 0.1),
                                          (x + lean, h), (x - 0.06 + lean, h - 0.1)], -0.04, 0.04, m["wood"])
    for z in (0.28, 0.6):
        K.box(f"vfence_rail_{z}", (2.0, 0.05, 0.07), (x0 + 1.0, 0.06, z), m["wood_dark"])


def v_bridge(m, x0):
    """Puente de piedra de un arco (6×2): tablero, pretil con almenas y dovelas alrededor del arco."""
    deck = 1.55
    pts = [(x0, 0.0), (x0, deck), (x0 + 6.0, deck), (x0 + 6.0, 0.0), (x0 + 5.1, 0.0)]
    for i in range(1, 16):
        a = math.pi * i / 16
        pts.append((x0 + 3.0 + math.cos(a) * 2.1, 0.0 + math.sin(a) * 1.15))
    pts.append((x0 + 0.9, 0.0))
    K.prism_xz("vbridge_body", pts, -0.3, 0.3, m["stone"])
    for i in range(13):
        a = math.pi * (i + 0.5) / 13
        r0, r1 = 2.1, 2.38
        ca, sa = math.cos(a), math.sin(a)
        K.prism_xz(f"vbridge_voussoir_{i}",
                   [(x0 + 3 + math.cos(a - 0.1) * r0, math.sin(a - 0.1) * 1.15), (x0 + 3 + math.cos(a + 0.1) * r0, math.sin(a + 0.1) * 1.15),
                    (x0 + 3 + math.cos(a + 0.1) * r1, math.sin(a + 0.1) * 1.3), (x0 + 3 + math.cos(a - 0.1) * r1, math.sin(a - 0.1) * 1.3)],
                   -0.34, -0.3, m["stone_dark"] if i % 2 else m["stone"])
        _ = (ca, sa)
    K.box("vbridge_deck", (6.0, 0.62, 0.14), (x0 + 3.0, 0.0, deck + 0.07), m["cobble"], bevel=0.03)
    for k in range(9):
        K.box(f"vbridge_merlon_{k}", (0.42, 0.3, 0.3), (x0 + 0.35 + k * 0.66, 0.12, deck + 0.3), m["stone"], bevel=0.03)


def v_well(m, x0):
    cx = x0 + 1.0
    K.cylinder("vwell_ring", 0.62, 0.68, 0.72, 0.0, m["stone"], segments=14, center_xy=(cx, 0.1))
    K.cylinder("vwell_water", 0.5, 0.5, 0.66, 0.6, m["water"], segments=14, center_xy=(cx, 0.1))
    K.cylinder("vwell_lip", 0.7, 0.7, 0.8, 0.7, m["stone_dark"], segments=14, center_xy=(cx, 0.1))
    for dx in (-0.62, 0.62):
        K.box(f"vwell_post_{dx}", (0.1, 0.1, 1.2), (cx + dx, -0.1, 1.3), m["beam"])
    K.prism_xz("vwell_roof", [(cx - 0.95, 1.8), (cx + 0.95, 1.8), (cx, 2.0 - 0.02 + 0.0)], -0.3, 0.3, m["roof"])
    K.box("vwell_axle", (1.3, 0.06, 0.06), (cx, -0.1, 1.55), m["wood_dark"])
    K.box("vwell_rope", (0.02, 0.02, 0.45), (cx, -0.1, 1.3), m["wood"])
    K.cylinder("vwell_bucket", 0.1, 0.08, 1.08, 0.9, m["wood"], segments=8, center_xy=(cx, -0.1))


def v_chest(m, x0, opened):
    cx = x0 + 0.5
    K.box("vchest_body", (0.78, 0.5, 0.42), (cx, 0, 0.23), m["wood"], bevel=0.03)
    for dx in (-0.28, 0.28):
        K.box(f"vchest_band_{dx}", (0.07, 0.54, 0.44), (cx + dx, 0, 0.23), m["iron"])
    K.box("vchest_foot", (0.84, 0.54, 0.05), (cx, 0, 0.025), m["wood_dark"])
    if opened:
        K.box("vchest_glow", (0.66, 0.4, 0.06), (cx, 0, 0.44), m["gold"])
        K.prism_xz("vchest_lid_open", [(cx - 0.4, 0.44), (cx + 0.4, 0.44), (cx + 0.36, 0.86), (cx - 0.36, 0.86)],
                   0.12, 0.28, m["wood"])
        K.box("vchest_lid_band", (0.07, 0.18, 0.42), (cx + 0.28, 0.2, 0.65), m["iron"])
        K.box("vchest_lid_band2", (0.07, 0.18, 0.42), (cx - 0.28, 0.2, 0.65), m["iron"])
        for k, (dx, dz) in enumerate(((-0.15, 0.52), (0.1, 0.56), (0.22, 0.5))):
            K.sphere(f"vchest_coin_{k}", 0.05, (cx + dx, -0.12, dz), m["gold"], segments=8, rings=5)
    else:
        lid = K.cylinder("vchest_lid", 0.27, 0.27, 0.39, -0.39, m["wood"], segments=12)
        lid.rotation_euler = (0.0, math.radians(90.0), 0.0)
        lid.location = (cx, 0.0, 0.46)
        lid.scale = (1.0, 0.95, 1.0)
        K.box("vchest_lock", (0.12, 0.05, 0.14), (cx, -0.27, 0.42), m["gold"])


def v_signpost(m, x0):
    cx = x0 + 0.5
    K.box("vsign_post", (0.12, 0.12, 1.7), (cx, 0, 0.85), m["wood_dark"])
    K.prism_xz("vsign_board_r", [(cx - 0.05, 1.45), (cx + 0.38, 1.45), (cx + 0.48, 1.33), (cx + 0.38, 1.21), (cx - 0.05, 1.21)],
               -0.1, -0.04, m["wood"])
    K.prism_xz("vsign_board_l", [(cx + 0.05, 1.08), (cx - 0.38, 1.08), (cx - 0.48, 0.96), (cx - 0.38, 0.84), (cx + 0.05, 0.84)],
               -0.1, -0.04, m["wood"])
    for k, z in enumerate((1.33, 0.96)):
        K.box(f"vsign_text_{k}", (0.26, 0.02, 0.03), (cx + (0.18 if k == 0 else -0.18), -0.12, z), m["beam"])


def v_anvil(m, x0):
    cx = x0 + 0.5
    K.cylinder("vanvil_stump", 0.26, 0.3, 0.42, 0.0, m["wood"], segments=10, center_xy=(cx, 0))
    K.prism_xz("vanvil_body", [(cx - 0.18, 0.42), (cx + 0.16, 0.42), (cx + 0.1, 0.52), (cx + 0.3, 0.62), (cx + 0.46, 0.66),
                               (cx + 0.3, 0.72), (cx - 0.3, 0.72), (cx - 0.3, 0.62), (cx - 0.12, 0.52)], -0.12, 0.12, m["iron"])


def v_herb_stall(m, x0, rng):
    cx = x0 + 1.0
    K.box("vherb_table", (1.7, 0.5, 0.1), (cx, 0, 0.78), m["wood"])
    for dx in (-0.75, 0.75):
        K.box(f"vherb_leg_{dx}", (0.08, 0.08, 0.76), (cx + dx, -0.15, 0.38), m["wood_dark"])
    for k in range(5):
        h = rng.uniform(0.16, 0.3)
        K.cylinder(f"vherb_jar_{k}", 0.07, 0.08, 0.84 + h, 0.84, m["jar"], segments=8, center_xy=(cx - 0.6 + k * 0.3, -0.1))
    for dx in (-0.85, 0.85):
        K.box(f"vherb_pole_{dx}", (0.06, 0.06, 1.0), (cx + dx, 0.1, 1.3), m["wood_dark"])
    K.box("vherb_bar", (1.8, 0.05, 0.05), (cx, 0.1, 1.78), m["wood_dark"])
    for k in range(6):
        x = cx - 0.7 + k * 0.28
        K.prism_xz(f"vherb_bunch_{k}", [(x - 0.07, 1.76), (x + 0.07, 1.76), (x, 1.45 - rng.uniform(0, 0.1))],
                   -0.05, 0.05, m["herb"])
    K.prism_xz("vherb_awning", [(cx - 1.0, 1.85), (cx + 1.0, 1.85), (cx + 0.9, 1.98), (cx - 0.9, 1.98)], -0.3, 0.3, m["cloth"])


def v_bg_far(m, x0, rng):
    """Fondo de la aldea al anochecer: cielo en bandas, luna, colinas y tejados con ventanas encendidas (20×12)."""
    width, height = 20.0, 12.0
    K.box("vbg_sky", (width, 0.1, height), (x0 + width / 2, 2.0, height / 2), m["sky"])
    K.box("vbg_sky_low", (width, 0.1, 3.6), (x0 + width / 2, 1.9, 3.8), m["sky_low"])
    K.box("vbg_horizon", (width, 0.1, 1.2), (x0 + width / 2, 1.8, 2.4), m["horizon"])
    K.cylinder("vbg_moon", 0.9, 0.9, 0.05, -0.05, m["moon"], segments=20)
    moon = bpy.data.objects["vbg_moon"]
    moon.rotation_euler = (math.radians(90), 0, 0)
    moon.location = (x0 + 4.0, 1.7, 9.6)

    def ridge(name, base, amp, mat, y, seed):
        r = K.seeded(seed)
        pts = [(x0, 0.0)]
        n = 20
        for i in range(n + 1):
            x = x0 + width * i / n
            # Extremos a la misma altura: el fondo se repite sin costura.
            z = base + amp * math.sin(i / n * 2 * math.pi * 2 + seed) * (0.6 + 0.4 * r.random())
            if i in (0, n):
                z = base
            pts.append((x, z))
        pts.append((x0 + width, 0.0))
        K.prism_xz(name, pts, y, y + 0.05, mat)

    ridge("vbg_hills_far", 3.4, 0.6, m["hill_far"], 1.5, 3)
    ridge("vbg_hills_near", 2.2, 0.35, m["hill_near"], 1.2, 7)
    # Tejados lejanos de la aldea con ventanas encendidas.
    x = x0 + 0.4
    k = 0
    while x < x0 + width - 1.2:
        w = rng.uniform(1.0, 1.8)
        h = rng.uniform(1.2, 2.0)
        K.box(f"vbg_house_{k}", (w, 0.05, h), (x + w / 2, 1.0, h / 2), m["house_far"])
        K.prism_xz(f"vbg_roof_{k}", [(x - 0.1, h), (x + w + 0.1, h), (x + w / 2, h + w * 0.45)], 0.95, 1.0, m["house_far"])
        if rng.random() < 0.7:
            K.box(f"vbg_win_{k}", (0.14, 0.04, 0.16), (x + w * rng.uniform(0.25, 0.75), 0.9, h * 0.55), m["window_far"])
        x += w + rng.uniform(0.3, 1.2)
        k += 1


def v_castle_far(m, x0):
    """Silueta del Castillo-Biblioteca en su colina, para el fondo de la Aldea (8×8, sin repetir)."""
    K.prism_xz("vcastle_hill", [(x0, 0.0), (x0, 1.2), (x0 + 2.0, 2.4), (x0 + 6.0, 2.6), (x0 + 8.0, 1.0), (x0 + 8.0, 0.0)],
               0.0, 0.05, m["hill_near"])
    towers = [(1.9, 0.8, 2.6), (3.2, 1.2, 3.6), (4.5, 0.9, 4.2), (5.7, 0.7, 3.0), (6.6, 0.6, 2.4)]
    for i, (cx, w, h) in enumerate(towers):
        K.box(f"vcastle_tower_{i}", (w, 0.05, h), (x0 + cx, -0.05, 2.3 + h / 2), m["castle_far"])
        K.prism_xz(f"vcastle_spire_{i}", [(x0 + cx - w / 2 - 0.08, 2.3 + h), (x0 + cx + w / 2 + 0.08, 2.3 + h),
                                         (x0 + cx, 2.3 + h + w * 1.3)], -0.1, -0.05, m["castle_far"])
        K.box(f"vcastle_win_{i}", (0.1, 0.04, 0.16), (x0 + cx, -0.12, 2.3 + h * 0.62), m["window_far"])
    K.box("vcastle_wall", (5.2, 0.05, 1.6), (x0 + 4.2, -0.02, 3.1), m["castle_far"])


def build_village(args):
    scene = K.reset_scene()
    K.add_sun(scene, "KOM_Moon", (-0.45, -0.7, 0.75), energy=1.0, shadows=True)
    K.add_sun(scene, "KOM_Dusk", (0.7, -0.5, 0.25), energy=0.35, color="#FFB070", shadows=False)
    m = village_materials()
    rng = K.seeded(2026)

    ml = ModuleList()
    ml.add("floor_top_a", 1, 1, lambda x0: v_floor_top(m, x0, "a", rng))
    ml.add("floor_top_b", 1, 1, lambda x0: v_floor_top(m, x0, "b", rng))
    ml.add("floor_fill_a", 1, 1, lambda x0: v_floor_fill(m, x0, "a", rng))
    ml.add("floor_fill_b", 1, 1, lambda x0: v_floor_fill(m, x0, "b", rng))
    ml.add("wall_a", 1, 1, lambda x0: v_wall(m, x0, "a"))
    ml.add("wall_b", 1, 1, lambda x0: v_wall(m, x0, "b"))
    ml.add("ledge_l", 1, 0.5, lambda x0: v_ledge(m, x0, "l"))
    ml.add("ledge_m", 1, 0.5, lambda x0: v_ledge(m, x0, "m"))
    ml.add("ledge_r", 1, 0.5, lambda x0: v_ledge(m, x0, "r"))
    prop = {"kind": "prop", "pivot": (0.5, 0.0)}
    ml.add("cabin_small", 4, 4, lambda x0: v_cabin(m, x0, 4.0, 4.0, "small", rng), **prop)
    ml.add("cabin_large", 6, 5, lambda x0: v_cabin(m, x0, 6.0, 5.0, "large", rng), **prop)
    ml.add("cabin_ruined", 5, 4, lambda x0: v_cabin(m, x0, 5.0, 4.0, "ruined", rng), **prop)
    ml.add("lantern", 1, 3, lambda x0: v_lantern(m, x0, scene), **prop)
    ml.add("fence", 2, 1, lambda x0: v_fence(m, x0, rng), **prop)
    ml.add("bridge", 6, 2, lambda x0: v_bridge(m, x0), **prop)
    ml.add("well", 2, 2, lambda x0: v_well(m, x0), **prop)
    ml.add("chest_closed", 1, 1, lambda x0: v_chest(m, x0, False), **prop)
    ml.add("chest_open", 1, 1, lambda x0: v_chest(m, x0, True), **prop)
    ml.add("signpost", 1, 2, lambda x0: v_signpost(m, x0), **prop)
    ml.add("anvil", 1, 1, lambda x0: v_anvil(m, x0), **prop)
    ml.add("herb_stall", 2, 2, lambda x0: v_herb_stall(m, x0, rng), **prop)
    bg = Module("bg_far", 20, 12, -200.0, "background", normals=False, pivot=(0.5, 0.0))
    v_bg_far(m, bg.x0, rng)
    castle = Module("castle_far", 8, 8, -300.0, "prop", normals=False, pivot=(0.5, 0.0))
    v_castle_far(m, castle.x0)

    cam = make_camera(scene)
    K.save_blend(os.path.join(K.SOURCE_DIR, "env", "village_tileset.blend"))
    if args.no_render:
        return
    render_atlas(scene, cam, ml.modules, VILLAGE_ASSET, VILLAGE_DIR, 512)
    render_single(scene, cam, bg, VILLAGE_DIR, f"{VILLAGE_ASSET}_bg_far", opaque=True, parallax=0.9)
    render_single(scene, cam, castle, VILLAGE_DIR, f"{VILLAGE_ASSET}_castle_far")


# ---------------------------------------------------------------- set 3: Bosque de los Susurros (Forest_WhisperingWoods)

FOREST_ASSET = "env_forest"
FOREST_DIR = os.path.join(K.ART_DIR, "Sprites", "Environment", "Forest")


def forest_materials():
    return {
        "soil": noisy_toon("FOR_soil", "#2A2230", "#30283A", scale=8.0, rim=0.2),
        "soil_top": noisy_toon("FOR_soil_top", "#3A3040", "#332A3A", scale=9.0, rim=0.35),
        "moss": noisy_toon("FOR_moss", "#2E4436", "#36503F", scale=11.0, rim=0.65),
        "moss_dark": K.toon_material("FOR_moss_dark", "#22332A", rim=0.3),
        "root": K.toon_material("FOR_root", "#4A362A", rim=0.5),
        "root_dark": K.toon_material("FOR_root_dark", "#34261F", rim=0.25),
        "bark": noisy_toon("FOR_bark", "#3A2E2A", "#43352F", scale=14.0, rim=0.45),
        "bark_dark": K.toon_material("FOR_bark_dark", "#231B19", rim=0.15),
        "stone": noisy_toon("FOR_stone", "#4A4858", "#525062", scale=7.0, rim=0.45),
        "stone_dark": K.toon_material("FOR_stone_dark", "#33313F", rim=0.2),
        "mortar": K.toon_material("FOR_mortar", "#121019", rim=0.0),
        "leaf": [K.toon_material(f"FOR_leaf_{i}", c, rim=0.6) for i, c in enumerate(("#1E3328", "#24402F", "#2B4A36", "#1B2C26"))],
        "shroom_stem": K.toon_material("FOR_shroom_stem", "#C8C0B0", rim=0.3),
        "shroom_cap": K.toon_material("FOR_shroom_cap", "#4A6FA8", emission_hex="#6FA8D8", emission=0.55, rim=0.6),
        "moonflower": K.flat_emissive("FOR_moonflower", "#CFE0FF", 1.2),
        "moonflower_core": K.flat_emissive("FOR_moonflower_core", "#FFF4C8", 1.2),
        "stem": K.toon_material("FOR_stem", "#3E6A48", rim=0.4),
        "crystal": K.toon_material("FOR_crystal", "#7F98D8", emission_hex="#9FB8FF", emission=0.8, rim=1.0),
        "ore": noisy_toon("FOR_ore", "#3A3846", "#45424F", scale=10.0, rim=0.5),
        "gold": K.toon_material("FOR_gold", "#E8C468", emission_hex="#E8C468", emission=0.3, rim=0.9),
        "gem": K.flat_emissive("FOR_gem", "#C8283A", 1.0),
        "chain": K.toon_material("FOR_chain", "#B8A070", rim=0.7),
        "sky": K.flat_emissive("FOR_sky", "#141A2A"),
        "moon": K.flat_emissive("FOR_moon", "#DDE6F4"),
        "fog": [K.flat_emissive(f"FOR_fog_{i}", c) for i, c in enumerate(("#2A3448", "#222B3D", "#1A2232"))],
        "trunk_far": [K.flat_emissive(f"FOR_trunk_far_{i}", c) for i, c in enumerate(("#1E2638", "#161D2C", "#10151F"))],
        # Árbol de los Susurros: hojas doradas y rojizas que brillan un poco (cálido = memoria, GDD §4).
        "tree_leaf": [K.toon_material(f"FOR_tree_leaf_{i}", c, emission_hex=c, emission=e, rim=0.9)
                      for i, (c, e) in enumerate((("#E8C468", 0.35), ("#D9963A", 0.25), ("#C8603A", 0.2),
                                                  ("#B8452E", 0.15), ("#F2D68A", 0.45)))],
        "tree_bark": noisy_toon("FOR_tree_bark", "#4A3A34", "#54423A", scale=12.0, rim=0.6),
        "ribbon": K.toon_material("FOR_ribbon", "#C8283A", emission_hex="#E03048", emission=0.35, rim=0.9),
    }


def f_floor_top(m, x0, variant, rng):
    K.box(f"fft{variant}_soil", (1.0, 0.45, 0.8), (x0 + 0.5, 0.0, 0.4), m["soil"])
    K.box(f"fft{variant}_moss", (1.0, 0.5, 0.2), (x0 + 0.5, -0.02, 0.84), m["moss"], bevel=0.05)
    K.prism_xz(f"fft{variant}_drip", [(x0 + 0.15, 0.8), (x0 + 0.35, 0.8), (x0 + 0.27, 0.66)], -0.27, -0.24, m["moss_dark"])
    root_stroke(f"fft{variant}_root", [(x0, 0.62), (x0 + 0.3, 0.55), (x0 + 0.6, 0.6), (x0 + 1.0, 0.5)], 0.07, m["root"])
    if variant == "a":
        blade_row("ffta_fern", x0, x0 + 1.0, 0.92, 0.08, m["moss_dark"], rng, density=10)
    else:
        for k, dx in enumerate((0.25, 0.4, 0.78)):
            h = 0.02 + 0.015 * k
            K.cylinder(f"fftb_stem_{k}", 0.015, 0.02, 0.92 + h, 0.9, m["shroom_stem"], segments=6, center_xy=(x0 + dx, -0.2))
            K.sphere(f"fftb_cap_{k}", 0.045, (x0 + dx, -0.2, 0.92 + h), m["shroom_cap"], segments=8, rings=4,
                     scale=(1.0, 1.0, 0.55), cut_below=0.0)


def f_floor_fill(m, x0, variant, rng):
    K.box(f"fff{variant}", (1.0, 0.45, 1.0), (x0 + 0.5, 0.0, 0.5), m["soil"])
    stones = [((rng.uniform(0.12, 0.24), 0.08, rng.uniform(0.08, 0.14)), (x0 + rng.uniform(0.15, 0.85), -0.24, rng.uniform(0.1, 0.9)), i % 2, 0.03)
              for i in range(2 if variant == "a" else 4)]
    K.multi_box(f"fff{variant}_stones", stones, [m["stone"], m["stone_dark"]])
    if variant == "b":
        root_stroke("fffb_root", [(x0 + 0.1, 1.0), (x0 + 0.25, 0.7), (x0 + 0.2, 0.4), (x0 + 0.35, 0.15)], 0.06, m["root_dark"])


def f_wall(m, x0, variant, rng):
    """Corteza: tiras verticales irregulares con nudos (muros de raíz y troncos huecos)."""
    K.box(f"fw{variant}_core", (1.0, 0.4, 1.0), (x0 + 0.5, 0.05, 0.5), m["bark_dark"])
    x = x0
    k = 0
    while x < x0 + 1.0 - 0.01:
        w = min(rng.uniform(0.12, 0.24), x0 + 1.0 - x)
        K.box(f"fw{variant}_strip_{k}", (w - 0.02, 0.1, 1.0), (x + w / 2, -0.2, 0.5), m["bark"] if k % 2 == 0 else m["root_dark"])
        x += w
        k += 1
    if variant == "b":
        K.sphere("fwb_knot", 0.12, (x0 + 0.55, -0.27, 0.6), m["bark_dark"], segments=8, rings=6, scale=(1.0, 0.4, 1.3))


def f_ledge(m, x0, part):
    """Plataforma de raíz retorcida (32×16 px) con musgo encima y raicillas colgando en los extremos."""
    left = 0.1 if part == "l" else 0.0
    right = 0.1 if part == "r" else 0.0
    w = 1.0 - left - right
    pts = [(x0 + left, 0.18), (x0 + left + w * 0.3, 0.12), (x0 + left + w * 0.7, 0.15), (x0 + left + w, 0.1),
           (x0 + left + w, 0.4), (x0 + left + w * 0.6, 0.44), (x0 + left + w * 0.25, 0.42), (x0 + left, 0.38)]
    K.prism_xz(f"fl_{part}_log", pts, -0.24, 0.24, m["root"])
    K.box(f"fl_{part}_moss", (w, 0.46, 0.08), (x0 + left + w / 2, -0.01, 0.45), m["moss"], bevel=0.03)
    K.box(f"fl_{part}_grain", (w * 0.8, 0.02, 0.025), (x0 + left + w / 2, -0.26, 0.28), m["root_dark"])
    if part in ("l", "r"):
        cx = x0 + (0.2 if part == "l" else 0.8)
        root_stroke(f"fl_{part}_hang", [(cx, 0.14), (cx + 0.04, 0.08), (cx - 0.02, 0.02)], 0.05, m["root_dark"])


def f_trunk(m, x0, rng):
    """Tronco antiguo (2×6): base con aletas de raíz, corteza en tiras y un hueco oscuro."""
    cx = x0 + 1.0
    pts = [(cx - 0.95, 0.0), (cx - 0.55, 0.35), (cx - 0.45, 1.5), (cx - 0.5, 3.4), (cx - 0.42, 6.0), (cx + 0.42, 6.0),
           (cx + 0.5, 3.6), (cx + 0.44, 1.4), (cx + 0.6, 0.3), (cx + 0.98, 0.0)]
    K.prism_xz("ftrunk_body", K.soft_outline(pts, 2, sharp=(0, 9)), -0.3, 0.3, m["bark"])
    for k in range(7):
        x = cx - 0.36 + k * 0.12
        z0, z1 = rng.uniform(0.3, 1.2), rng.uniform(3.5, 6.0)
        K.box(f"ftrunk_strip_{k}", (0.03, 0.02, z1 - z0), (x, -0.31, (z0 + z1) / 2), m["bark_dark"])
    K.sphere("ftrunk_hollow", 0.2, (cx + 0.05, -0.32, 2.6), m["mortar"], segments=10, rings=6, scale=(0.8, 0.3, 1.3))
    root_stroke("ftrunk_root_l", [(cx - 0.5, 0.4), (cx - 0.8, 0.2), (cx - 1.0, 0.04)], 0.14, m["root"], y=(-0.34, -0.3))
    root_stroke("ftrunk_root_r", [(cx + 0.5, 0.35), (cx + 0.82, 0.16), (cx + 1.0, 0.03)], 0.13, m["root"], y=(-0.34, -0.3))
    leaf_cluster("ftrunk_moss", cx - 0.2, 1.2, 0.3, 0.4, 6, [m["moss"], m["moss_dark"]], rng, y=-0.34, size=(0.06, 0.1))


def f_foliage(m, x0, rng):
    leaf_cluster("ffoliage", x0 + 2.0, 1.0, 1.85, 0.8, 70, m["leaf"], rng, size=(0.18, 0.32))


def f_bush(m, x0, rng):
    leaf_cluster("fbush", x0 + 1.0, 0.42, 0.85, 0.36, 26, m["leaf"], rng, size=(0.14, 0.24))


def f_mushrooms(m, x0, rng):
    for k, (dx, h, r) in enumerate(((0.3, 0.32, 0.13), (0.55, 0.48, 0.17), (0.75, 0.22, 0.1))):
        K.cylinder(f"fshroom_stem_{k}", 0.035, 0.05, h, 0.0, m["shroom_stem"], segments=8, center_xy=(x0 + dx, 0.0))
        K.sphere(f"fshroom_cap_{k}", r, (x0 + dx, 0.0, h), m["shroom_cap"], segments=10, rings=6, scale=(1.0, 1.0, 0.6), cut_below=0.0)


def f_gravestone(m, x0):
    cx = x0 + 0.5
    pts = [(cx - 0.3, 0.0), (cx + 0.3, 0.0), (cx + 0.3, 0.62), (cx + 0.15, 0.8), (cx - 0.15, 0.8), (cx - 0.3, 0.62)]
    stone = K.prism_xz("fgrave_slab", K.soft_outline(pts, 1), -0.08, 0.08, m["stone"])
    stone.rotation_euler = (0.0, math.radians(6.0), 0.0)
    K.box("fgrave_cross_v", (0.05, 0.03, 0.3), (cx + 0.04, -0.1, 0.5), m["stone_dark"])
    K.box("fgrave_cross_h", (0.2, 0.03, 0.05), (cx + 0.05, -0.1, 0.56), m["stone_dark"])
    K.box("fgrave_moss", (0.4, 0.2, 0.06), (cx, -0.02, 0.03), m["moss"])


def f_root_arch(m, x0):
    """Arco de raíces (4×3) bajo el que se pasa: dos pilares retorcidos que se unen arriba."""
    root_stroke("farch_l", [(x0 + 0.4, 0.0), (x0 + 0.55, 1.2), (x0 + 0.9, 2.2), (x0 + 1.6, 2.75), (x0 + 2.2, 2.85)], 0.36, m["root"], y=(-0.2, 0.2))
    root_stroke("farch_r", [(x0 + 3.6, 0.0), (x0 + 3.4, 1.1), (x0 + 3.1, 2.1), (x0 + 2.5, 2.7), (x0 + 1.9, 2.85)], 0.34, m["root"], y=(-0.18, 0.18))
    root_stroke("farch_twist", [(x0 + 0.6, 0.3), (x0 + 0.8, 1.4), (x0 + 1.3, 2.4), (x0 + 2.0, 2.7)], 0.12, m["root_dark"], y=(-0.26, -0.2))
    for k, x in enumerate((1.4, 2.0, 2.6)):
        root_stroke(f"farch_hang_{k}", [(x0 + x, 2.7), (x0 + x + 0.06, 2.3), (x0 + x - 0.04, 1.9 + k * 0.1)], 0.05, m["root_dark"], y=(-0.1, -0.05))
    K.box("farch_moss", (1.2, 0.3, 0.1), (x0 + 2.0, 0.0, 2.95), m["moss"], bevel=0.03)


def f_item_moonflower(m, x0):
    cx = x0 + 0.5
    K.box("fmf_stem", (0.04, 0.04, 0.5), (cx, 0, 0.25), m["stem"])
    K.prism_xz("fmf_leaf", [(cx, 0.15), (cx + 0.2, 0.25), (cx + 0.02, 0.22)], -0.03, 0.03, m["stem"])
    for k in range(6):
        a = k / 6 * 2 * math.pi
        petal = K.sphere(f"fmf_petal_{k}", 0.09, (0, 0, 0), m["moonflower"], segments=8, rings=4, scale=(1.6, 0.4, 0.8))
        petal.location = (cx + math.cos(a) * 0.12, -0.05, 0.58 + math.sin(a) * 0.12)
        petal.rotation_euler = (0.0, -a, 0.0)
    K.sphere("fmf_core", 0.06, (cx, -0.1, 0.58), m["moonflower_core"], segments=8, rings=6)


def f_item_stariron(m, x0):
    cx = x0 + 0.5
    K.prism_xz("fsi_rock", K.soft_outline([(cx - 0.32, 0.0), (cx + 0.34, 0.0), (cx + 0.28, 0.22), (cx + 0.05, 0.3),
                                            (cx - 0.25, 0.24)], 1), -0.15, 0.15, m["ore"])
    for k, (dx, h, ang) in enumerate(((-0.12, 0.42, 12), (0.06, 0.55, -6), (0.2, 0.36, -22))):
        shard = K.prism_xz(f"fsi_shard_{k}", [(-0.06, 0.0), (0.06, 0.0), (0.04, h * 0.8), (0.0, h), (-0.04, h * 0.8)],
                           -0.18, -0.1, m["crystal"])
        shard.location = (cx + dx, 0.0, 0.18)
        shard.rotation_euler = (0.0, math.radians(ang), 0.0)


def f_item_locket(m, x0):
    cx = x0 + 0.5
    for k in range(6):
        a = math.radians(200 - k * 22)
        K.sphere(f"floc_chain_{k}", 0.025, (cx + math.cos(a) * 0.22, -0.05, 0.72 + math.sin(a) * 0.18), m["chain"], segments=6, rings=4)
    K.cylinder("floc_case", 0.17, 0.17, 0.03, -0.03, m["gold"], segments=16)
    case = bpy.data.objects["floc_case"]
    case.rotation_euler = (math.radians(90), 0, 0)
    case.location = (cx, -0.06, 0.45)
    case.scale = (0.85, 1.0, 1.1)
    K.sphere("floc_gem", 0.05, (cx, -0.11, 0.45), m["gem"], segments=8, rings=6)


def f_bg_far(m, x0, rng):
    """Bosque nocturno en capas: cielo, luna, tres filas de troncos y bancos de niebla (20×12, repetible)."""
    width, height = 20.0, 12.0
    K.box("fbg_sky", (width, 0.1, height), (x0 + width / 2, 3.0, height / 2), m["sky"])
    K.cylinder("fbg_moon", 0.75, 0.75, 0.05, -0.05, m["moon"], segments=20)
    moon = bpy.data.objects["fbg_moon"]
    moon.rotation_euler = (math.radians(90), 0, 0)
    moon.location = (x0 + 13.0, 2.9, 9.8)
    for layer, (y, count, w_range, mat_i) in enumerate(((2.5, 14, (0.25, 0.45), 0), (2.0, 10, (0.4, 0.7), 1), (1.5, 7, (0.6, 1.0), 2))):
        r = K.seeded(100 + layer)
        step = width / count
        for k in range(count):
            w = r.uniform(*w_range)
            x = x0 + step * (k + 0.5) + r.uniform(-0.3, 0.3)
            x = min(max(x, x0 + w / 2 + 0.05), x0 + width - w / 2 - 0.05)  # sin cortar en el borde: repetible
            K.box(f"fbg_trunk_{layer}_{k}", (w, 0.05, height), (x, y, height / 2), m["trunk_far"][mat_i])
            for b in range(2):
                bz = r.uniform(4.0, 9.0)
                side = 1 if (k + b) % 2 else -1
                K.prism_xz(f"fbg_branch_{layer}_{k}_{b}", [(x, bz), (x, bz + 0.15), (x + side * r.uniform(0.6, 1.2), bz + r.uniform(0.6, 1.0))],
                           y - 0.02, y, m["trunk_far"][mat_i])
        if layer < 2:
            K.box(f"fbg_fog_{layer}", (width, 0.05, 1.6 + layer), (x0 + width / 2, y - 0.25, 0.8 + layer * 0.5), m["fog"][layer])
    K.box("fbg_fog_ground", (width, 0.05, 1.0), (x0 + width / 2, 1.2, 0.5), m["fog"][2])


def f_whispering_tree(m, x0, rng):
    """El Árbol de los Susurros (10×14): tronco retorcido, ramas abiertas, copa dorada y rojiza y la cinta roja
    de la promesa atada en la rama más alta (la copa solo se alcanza con Doble Salto o Air Dash)."""
    cx = x0 + 5.0
    trunk = [(cx - 2.2, 0.0), (cx - 1.1, 0.5), (cx - 0.75, 2.0), (cx - 0.9, 4.0), (cx - 0.6, 5.6), (cx - 1.4, 7.4),
             (cx - 0.3, 6.6), (cx + 0.1, 8.2), (cx + 0.5, 6.4), (cx + 1.5, 7.6), (cx + 0.75, 5.4), (cx + 0.95, 3.6),
             (cx + 0.8, 1.8), (cx + 1.2, 0.45), (cx + 2.4, 0.0)]
    K.prism_xz("wt_trunk", K.soft_outline(trunk, 2, sharp=(0, 14)), -0.4, 0.4, m["tree_bark"])
    for k in range(9):
        x = cx - 0.55 + k * 0.14
        K.box(f"wt_strip_{k}", (0.035, 0.02, rng.uniform(2.5, 4.2)), (x + rng.uniform(-0.03, 0.03), -0.41, rng.uniform(2.0, 3.2)), m["bark_dark"])
    K.sphere("wt_hollow", 0.32, (cx + 0.1, -0.42, 2.9), m["mortar"], segments=12, rings=8, scale=(0.75, 0.3, 1.25))
    branches = [[(cx - 0.9, 6.8), (cx - 2.4, 8.2), (cx - 3.6, 9.0)], [(cx + 1.2, 7.2), (cx + 2.6, 8.4), (cx + 3.8, 8.9)],
                [(cx + 0.1, 8.0), (cx - 0.3, 9.8), (cx - 0.6, 11.2)], [(cx + 0.3, 7.8), (cx + 1.0, 9.6), (cx + 1.6, 11.0)],
                [(cx - 1.6, 7.6), (cx - 2.2, 9.6), (cx - 2.0, 10.6)]]
    for k, pts in enumerate(branches):
        root_stroke(f"wt_branch_{k}", pts, 0.42, m["tree_bark"], y=(-0.3, 0.3))
    for k, pts in enumerate(([(cx - 1.6, 0.4), (cx - 2.6, 0.2), (cx - 3.4, 0.05)], [(cx + 1.6, 0.35), (cx + 2.8, 0.15), (cx + 3.6, 0.03)],
                             [(cx - 0.6, 0.3), (cx - 1.2, 0.12), (cx - 1.9, 0.02)])):
        root_stroke(f"wt_root_{k}", pts, 0.3, m["tree_bark"], y=(-0.46, -0.4))
    leaves = m["tree_leaf"]
    for k, (lx, lz, rx, rz, n) in enumerate(((cx, 11.2, 3.6, 1.9, 150), (cx - 3.1, 9.4, 1.7, 1.2, 70), (cx + 3.2, 9.3, 1.7, 1.2, 70),
                                             (cx - 1.0, 12.6, 1.6, 0.9, 50), (cx + 1.4, 12.4, 1.5, 0.9, 50))):
        leaf_cluster(f"wt_leaves_{k}", lx, lz, rx, rz, n, leaves[:4], rng, y=rng.uniform(-0.2, 0.2), size=(0.16, 0.3),
                     emissive=leaves[4], emissive_ratio=0.12)
    # Hojas que caen bajo la copa.
    for k in range(10):
        x = cx + rng.uniform(-4.0, 4.0)
        z = rng.uniform(4.0, 8.5)
        K.sphere(f"wt_falling_{k}", 0.08, (x, -0.6, z), rng.choice(leaves), segments=6, rings=4, scale=(1.3, 0.4, 0.7), smooth=False)
    # La cinta roja de la promesa, atada en la rama más alta.
    knot_x, knot_z = cx - 0.55, 11.1
    K.box("wt_ribbon_knot", (0.18, 0.06, 0.16), (knot_x, -0.5, knot_z), m["ribbon"], bevel=0.02)
    root_stroke("wt_ribbon_tail_a", [(knot_x, knot_z), (knot_x + 0.25, knot_z - 0.5), (knot_x + 0.1, knot_z - 1.0), (knot_x + 0.35, knot_z - 1.4)],
                0.1, m["ribbon"], y=(-0.56, -0.5))
    root_stroke("wt_ribbon_tail_b", [(knot_x, knot_z), (knot_x - 0.2, knot_z - 0.4), (knot_x - 0.05, knot_z - 0.85)],
                0.09, m["ribbon"], y=(-0.56, -0.5))


def build_forest(args):
    scene = K.reset_scene()
    K.add_sun(scene, "KOM_Moon", (-0.45, -0.7, 0.75), energy=1.0, shadows=True)
    K.add_sun(scene, "KOM_Fill", (0.6, -0.6, 0.3), energy=0.25, color="#8FA8D8", shadows=False)
    m = forest_materials()
    rng = K.seeded(1313)

    ml = ModuleList()
    ml.add("floor_top_a", 1, 1, lambda x0: f_floor_top(m, x0, "a", rng))
    ml.add("floor_top_b", 1, 1, lambda x0: f_floor_top(m, x0, "b", rng))
    ml.add("floor_fill_a", 1, 1, lambda x0: f_floor_fill(m, x0, "a", rng))
    ml.add("floor_fill_b", 1, 1, lambda x0: f_floor_fill(m, x0, "b", rng))
    ml.add("wall_a", 1, 1, lambda x0: f_wall(m, x0, "a", rng))
    ml.add("wall_b", 1, 1, lambda x0: f_wall(m, x0, "b", rng))
    ml.add("ledge_l", 1, 0.5, lambda x0: f_ledge(m, x0, "l"))
    ml.add("ledge_m", 1, 0.5, lambda x0: f_ledge(m, x0, "m"))
    ml.add("ledge_r", 1, 0.5, lambda x0: f_ledge(m, x0, "r"))
    prop = {"kind": "prop", "pivot": (0.5, 0.0)}
    ml.add("trunk_ancient", 2, 6, lambda x0: f_trunk(m, x0, rng), **prop)
    ml.add("foliage_dark", 4, 2, lambda x0: f_foliage(m, x0, rng), kind="prop", pivot=(0.5, 0.5))
    ml.add("bush", 2, 1, lambda x0: f_bush(m, x0, rng), **prop)
    ml.add("mushrooms", 1, 1, lambda x0: f_mushrooms(m, x0, rng), **prop)
    ml.add("gravestone", 1, 1, lambda x0: f_gravestone(m, x0), **prop)
    ml.add("root_arch", 4, 3, lambda x0: f_root_arch(m, x0), **prop)
    ml.add("item_moonflower", 1, 1, lambda x0: f_item_moonflower(m, x0), kind="prop", pivot=(0.5, 0.5))
    ml.add("item_stariron", 1, 1, lambda x0: f_item_stariron(m, x0), kind="prop", pivot=(0.5, 0.5))
    ml.add("item_locket", 1, 1, lambda x0: f_item_locket(m, x0), kind="prop", pivot=(0.5, 0.5))
    bg = Module("bg_far", 20, 12, -200.0, "background", normals=False, pivot=(0.5, 0.0))
    f_bg_far(m, bg.x0, rng)
    tree = Module("whispering_tree", 10, 14, -300.0, "prop", normals=False, pivot=(0.5, 0.0))
    f_whispering_tree(m, tree.x0, rng)

    cam = make_camera(scene)
    K.save_blend(os.path.join(K.SOURCE_DIR, "env", "forest_tileset.blend"))
    if args.no_render:
        return
    render_atlas(scene, cam, ml.modules, FOREST_ASSET, FOREST_DIR, 512)
    render_single(scene, cam, bg, FOREST_DIR, f"{FOREST_ASSET}_bg_far", opaque=True, parallax=0.9)
    render_single(scene, cam, tree, FOREST_DIR, f"{FOREST_ASSET}_whispering_tree")


# ---------------------------------------------------------------- Root Stalker (enemigo del bosque, animado)

STALKER_ASSET = "enm_rootstalker"
STALKER_DIR = os.path.join(K.ART_DIR, "Sprites", "Enemies", "WhisperingWoods")
STALKER_CELL = (128, 128)
S_PELVIS, S_THIGH, S_SHIN, S_SOLE = 1.05, 0.5, 0.48, 0.07


def holdout_material():
    """Recorta todo lo que quede detrás (alfa 0): oculta la parte enterrada del Root Stalker."""
    mat = bpy.data.materials.get("KOM_Holdout")
    if mat is not None:
        return mat
    mat = bpy.data.materials.new("KOM_Holdout")
    mat.use_nodes = True
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    nodes.clear()
    hold = nodes.new("ShaderNodeHoldout")
    out = nodes.new("ShaderNodeOutputMaterial")
    links.new(hold.outputs[0], out.inputs["Surface"])
    return mat


def build_rootstalker(scene):
    import generate_characters_blender as GC  # noqa: E402  (rig y poses compartidos con los demás enemigos)

    def mats(far):
        shade = 0.72 if far else 1.0
        sfx = "_far" if far else ""
        return {
            "root": K.toon_material("RS_root" + sfx, "#5A4232", shade=shade, rim=0.7),
            "dark": K.toon_material("RS_dark" + sfx, "#3A2A22", shade=shade, rim=0.4),
            "moss": K.toon_material("RS_moss" + sfx, "#3A5040", shade=shade, rim=0.6),
            "bone": K.toon_material("RS_bone" + sfx, "#D8CDB8", shade=shade, rim=0.8),
        }

    near, far = mats(False), mats(True)
    eyes = K.flat_emissive("RS_eyes", "#C59BFF")
    root = K.empty("STALKER_ROOT")
    rig = K.CutoutRig(root)
    pelvis = rig.joint("pelvis", root, (0, 0, S_PELVIS))
    chest = rig.joint("chest", pelvis, (0.05, 0, 0.1))
    head = rig.joint("head", chest, (0.42, 0, 0.62))

    # Torso: maraña de raíces trenzadas, encorvada hacia delante, con musgo en la joroba.
    K.prism_xz("torso", K.soft_outline([(-0.30, -0.10), (0.22, -0.12), (0.46, 0.30), (0.40, 0.66), (0.08, 0.86), (-0.34, 0.70),
                                         (-0.44, 0.30)], 2), -0.24, 0.24, near["root"], chest)
    for k in range(5):
        a = k * 0.2
        GC.stroke(f"torso_twist_{k}", (-0.32 + a * 0.4, 0.1 + a), (0.30 - a * 0.2, 0.25 + a * 1.6), 0.06, near["dark"], chest, y=(-0.26, -0.24))
    K.sphere("hump_moss", 0.26, (-0.12, 0, 0.78), near["moss"], chest, scale=(1.2, 0.95, 0.55), cut_below=0.0)
    for k in range(3):
        K.prism_xz(f"spine_root_{k}", [(-0.30 + k * 0.14, 0.72 + k * 0.04), (-0.22 + k * 0.14, 0.78 + k * 0.04),
                                       (-0.46 + k * 0.1, 1.06 + k * 0.06)], -0.05, 0.05, near["dark"], chest)
    K.box("hips", (0.5, 0.44, 0.22), (0, 0, -0.05), near["root"], pelvis, taper=(0.85, 0.9), bevel=0.03)

    # Cráneo de ciervo con astas de rama y ojos violetas (rojo en el frame de aviso).
    K.prism_xz("skull", K.soft_outline([(-0.12, 0.10), (0.10, 0.16), (0.36, 0.06), (0.42, -0.04), (0.18, -0.12), (-0.10, -0.08)], 1),
               -0.13, 0.13, near["bone"], head)
    K.box("eye_socket", (0.08, 0.04, 0.06), (0.10, -0.13, 0.04), near["dark"], head)
    K.box("eye", (0.05, 0.03, 0.035), (0.11, -0.15, 0.04), eyes, head)
    for side, y, m in (("n", -0.08, near), ("f", 0.08, far)):
        GC.stroke(f"antler_{side}_a", (-0.04, 0.12), (-0.20, 0.52), 0.05, m["root"], head, y=(y - 0.025, y + 0.025))
        GC.stroke(f"antler_{side}_b", (-0.15, 0.40), (0.06, 0.62), 0.04, m["root"], head, y=(y - 0.02, y + 0.02))
        GC.stroke(f"antler_{side}_c", (-0.19, 0.50), (-0.40, 0.70), 0.035, m["root"], head, y=(y - 0.02, y + 0.02))

    def arm(side, y, m):
        sh = rig.joint(f"sh_{side}", chest, (0.26, y, 0.56))
        el = rig.joint(f"el_{side}", sh, (0, 0, -0.42))
        hand = rig.joint(f"hand_{side}", el, (0, 0, -0.40))
        K.lathe(f"upper_{side}", [(0.02, 0.07), (-0.14, 0.08), (-0.30, 0.065), (-0.42, 0.055)], m["root"], sh, segments=8)
        K.lathe(f"fore_{side}", [(0.0, 0.055), (-0.16, 0.06), (-0.30, 0.05), (-0.40, 0.045)], m["root"], el, segments=8)
        for k, (dx, dz) in enumerate(((0.10, -0.22), (0.02, -0.26), (-0.08, -0.20))):
            GC.stroke(f"claw_{side}_{k}", (0.0, 0.0), (dx, dz), 0.035, m["dark"], hand, y=(-0.03, 0.03))
        return hand

    arm("n", -0.2, near)
    arm("f", 0.2, far)

    def leg(side, y, m):
        hip = rig.joint(f"hip_{side}", pelvis, (0, y, 0))
        knee = rig.joint(f"knee_{side}", hip, (0, 0, -S_THIGH))
        ank = rig.joint(f"ank_{side}", knee, (0, 0, -S_SHIN))
        K.lathe(f"thigh_{side}", [(0.04, 0.10), (-0.14, 0.11), (-0.34, 0.08), (-0.50, 0.065)], m["root"], hip, segments=8)
        K.lathe(f"shin_{side}", [(0.0, 0.065), (-0.18, 0.07), (-0.36, 0.05), (-0.48, 0.045)], m["root"], knee, segments=8)
        for k, dx in enumerate((-0.12, 0.04, 0.18)):
            GC.stroke(f"toe_{side}_{k}", (0.0, -S_SOLE / 2), (dx, -S_SOLE), 0.05, m["dark"], ank, y=(-0.03, 0.03))

    leg("n", -0.12, near)
    leg("f", 0.12, far)

    # Montículo de tierra y raíces (solo enterrado) y un suelo invisible que recorta lo que queda bajo tierra.
    soil = K.toon_material("RS_soil", "#3A3040", rim=0.3)
    mound = K.empty("MOUND")
    K.prism_xz("mound_body", K.soft_outline([(-0.75, 0.0), (0.75, 0.0), (0.5, 0.2), (0.0, 0.3), (-0.5, 0.2)], 2), -0.3, 0.3, soil, mound)
    for k, (x, h) in enumerate(((-0.4, 0.5), (-0.1, 0.75), (0.25, 0.6), (0.5, 0.4))):
        GC.stroke(f"mound_root_{k}", (x, 0.15), (x + 0.1 * (1 if k % 2 else -1), h), 0.06, near["root"], mound, y=(-0.32, -0.28))
    ground_cut = K.box("ground_cut", (4.0, 0.2, 2.0), (0.0, -1.2, -1.0), holdout_material())

    def fn(frame, index, pose):
        a = dict(pose.get("a", {}))
        K.key_emission(eyes, frame, K.PALETTE["danger"] if pose.get("danger") else "#C59BFF",
                       1.8 if pose.get("danger") else 1.0)
        GC.key_obj(mound, frame, visible=pose.get("mound", False))
        GC.key_obj(ground_cut, frame, visible=pose.get("cut", False))
        p = dict(pose)
        p["a"] = a
        base(frame, index, p)

    base = GC.legged_pose_fn(rig, "pelvis", S_THIGH, S_SHIN, S_SOLE)
    return {"rig": rig, "pose_fn": fn}


def rootstalker_anims(_ctx):
    px = 1.0 / 32.0
    stand = {"chest": -28, "head": 18, "sh_n": 30, "el_n": 40, "sh_f": 10, "el_f": 40,
             "hip_n": 26, "knee_n": -44, "hip_f": -4, "knee_f": -36}
    anims = []
    # Enterrado: solo asoman el montículo y la punta de las astas (dos frames de temblor).
    buried = [{"ground": False, "dz": -1.75 - k * px, "mound": True, "cut": True, "a": dict(stand, head=30 + k * 4)} for k in range(2)]
    anims.append(("buried", dict(poses=buried, fps=3, loop=True)))
    rise = [-1.6, -1.15, -0.7, -0.3, 0.0]
    emerge = [{"ground": i == 4, "dz": z, "mound": i < 3, "cut": i < 4, "a": dict(stand, chest=-40 + i * 3, sh_n=80 - i * 12, sh_f=70 - i * 12)}
              for i, z in enumerate(rise)]
    anims.append(("emerge", dict(poses=emerge, fps=10, loop=False)))
    anims.append(("burrow", dict(poses=list(reversed(emerge)), fps=10, loop=False)))

    cycle = [(30, -26), (12, -40), (-14, -22), (-30, -28), (-8, -64), (20, -52)]
    walk = []
    for i in range(6):
        hn, kn = cycle[i]
        hf, kf = cycle[(i + 3) % 6]
        s = math.sin(i / 6 * 2 * math.pi)
        walk.append({"a": dict(stand, chest=-32 + 2 * s, head=20 - 2 * s, sh_n=20 - hn * 0.6, sh_f=-hf * 0.6 + 10,
                               hip_n=hn, knee_n=kn, hip_f=hf, knee_f=kf)})
    anims.append(("walk", dict(poses=walk, fps=10, loop=True)))
    windup = [{"danger": True, "a": dict(stand, chest=-12, head=8, sh_n=-60, el_n=50, sh_f=-50, el_f=50, hip_n=40, knee_n=-80, hip_f=10, knee_f=-70)},
              {"danger": True, "a": dict(stand, chest=-4, head=4, sh_n=-80, el_n=40, sh_f=-70, el_f=40, hip_n=48, knee_n=-96, hip_f=16, knee_f=-84)}]
    anims.append(("windup", dict(poses=windup, fps=6, loop=False, durations=[0.16, 0.2])))
    lunge = []
    for i, (hn, kn, hf, kf) in enumerate(((50, -24, -40, -18), (20, -50, -20, -40), (-10, -30, 40, -30))):
        lunge.append({"lean": -8, "a": dict(stand, chest=-58, head=40, sh_n=95 - i * 10, el_n=10, sh_f=85 - i * 10, el_f=10,
                                            hip_n=hn, knee_n=kn, hip_f=hf, knee_f=kf)})
    anims.append(("lunge", dict(poses=lunge, fps=12, loop=False)))
    return anims


def build_rootstalker_sheets(args):
    import generate_characters_blender as GC  # noqa: E402
    R.PIXEL_SCALE = 3  # mismo detalle 3× que el resto de enemigos (96 px por unidad)
    GC.run_asset(args, STALKER_ASSET, "enm/rootstalker.blend", STALKER_CELL, STALKER_DIR, build_rootstalker, rootstalker_anims)


# ---------------------------------------------------------------- main

SETS = {"castle": build_castle, "village": build_village, "forest": build_forest, "stalker": build_rootstalker_sheets}


def main():
    args = parse_args()
    for name in [s.strip() for s in args.only.split(",") if s.strip()]:
        print(f"[KOM] === set {name} ===")
        SETS[name](args)
    print("[KOM] Listo.")


if __name__ == "__main__":
    main()
