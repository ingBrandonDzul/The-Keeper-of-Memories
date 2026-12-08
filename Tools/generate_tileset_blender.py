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

Uso:
  blender --background --factory-startup --python Tools/generate_tileset_blender.py -- [--no-render]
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


# ---------------------------------------------------------------- render y atlas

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


def main():
    args = parse_args()
    scene = K.reset_scene()
    K.add_sun(scene, "KOM_Moon", (-0.45, -0.7, 0.75), energy=1.0, shadows=True)
    m = materials()
    rng = K.seeded(1907)

    modules = []
    x = 0.0

    def add(name, w, h, builder, kind="tile", normals=True, pivot=(0.5, 0.5)):
        nonlocal x
        mod = Module(name, w, h, x, kind, normals, pivot)
        builder(mod.x0)
        modules.append(mod)
        x += w + 6.0
        return mod

    add("floor_top_a", 1, 1, lambda x0: build_floor_top(m, x0, "a"))
    add("floor_top_b", 1, 1, lambda x0: build_floor_top(m, x0, "b"))
    add("floor_fill_a", 1, 1, lambda x0: build_floor_fill(m, x0, "a"))
    add("floor_fill_b", 1, 1, lambda x0: build_floor_fill(m, x0, "b"))
    add("wall_a", 1, 1, lambda x0: build_wall(m, x0, "a"))
    add("wall_b", 1, 1, lambda x0: build_wall(m, x0, "b"))
    add("ledge_l", 1, 0.5, lambda x0: build_ledge(m, x0, "l"))
    add("ledge_m", 1, 0.5, lambda x0: build_ledge(m, x0, "m"))
    add("ledge_r", 1, 0.5, lambda x0: build_ledge(m, x0, "r"))
    add("column_capital", 1, 1, lambda x0: build_column(m, x0, "capital"))
    add("column_shaft", 1, 1, lambda x0: build_column(m, x0, "shaft"))
    add("column_base", 1, 1, lambda x0: build_column(m, x0, "base"))
    add("candelabra", 1, 2, lambda x0: build_candelabra(m, x0, scene), kind="prop", pivot=(0.5, 0.0))
    add("window_broken", 2, 4, lambda x0: build_window(m, x0, rng), kind="prop", pivot=(0.5, 0.0))
    add("bookshelf", 3, 5, lambda x0: build_bookshelf(m, x0, 3.0, 5.0, rng), kind="prop", pivot=(0.5, 0.0))
    bg = Module("bg_far", 20, 12, -200.0, "background", normals=False, pivot=(0.5, 0.0))
    build_bg_far(m, bg.x0, rng)

    cam = bpy.data.objects.new("TileCamera", bpy.data.cameras.new("TileCamera"))
    scene.collection.objects.link(cam)
    scene.camera = cam
    cam.data.clip_start, cam.data.clip_end = 0.1, 100.0
    scene.frame_start = scene.frame_end = 1

    K.save_blend(os.path.join(K.SOURCE_DIR, "env", "castlelibrary_tileset.blend"))
    if args.no_render:
        return

    os.makedirs(OUT_DIR, exist_ok=True)
    renders = {}
    for mod in modules:
        renders[mod.name] = render_module(scene, mod, cam)
        print(f"[KOM] módulo {mod.name} ({mod.w}x{mod.h} tiles)")

    items = [(mod.name, int(mod.w * PPU), int(mod.h * PPU)) for mod in modules]
    placed, height = pack(items, ATLAS_WIDTH)
    atlas = np.zeros((height, ATLAS_WIDTH, 4), dtype=np.float32)
    natlas = np.zeros((height, ATLAS_WIDTH, 4), dtype=np.float32)
    natlas[..., :3] = (0.5, 0.5, 1.0)
    sprites = []
    for mod in modules:
        px, npx = renders[mod.name]
        ax, ay = placed[mod.name]
        h, w = px.shape[:2]
        atlas[ay:ay + h, ax:ax + w] = px  # numpy va de abajo arriba, igual que los rect de Unity
        if npx is not None:
            natlas[ay:ay + h, ax:ax + w] = npx
        sprites.append({"name": f"{ASSET}_{mod.name}", "kind": mod.kind, "x": ax, "y": ay, "w": w, "h": h,
                        "pivot": list(mod.pivot)})
    base = os.path.join(OUT_DIR, f"{ASSET}_tileset")
    R.save_png(atlas, base + ".png", non_color=False)
    R.save_png(natlas, base + "_n.png", non_color=True)
    with open(base + ".json", "w", encoding="utf-8") as f:
        json.dump({"asset": f"{ASSET}_tileset", "type": "atlas", "ppu": PPU, "width": ATLAS_WIDTH,
                   "height": height, "normals": True, "sprites": sprites}, f, indent=2)
    print(f"[KOM] atlas {ATLAS_WIDTH}x{height} -> {base}.png ({len(sprites)} sprites)")

    px, _ = render_module(scene, bg, cam)
    px[..., 3] = 1.0  # capa de fondo opaca
    bg_base = os.path.join(OUT_DIR, f"{ASSET}_bg_far")
    R.save_png(px, bg_base + ".png", non_color=False)
    with open(bg_base + ".json", "w", encoding="utf-8") as f:
        json.dump({"asset": f"{ASSET}_bg_far", "type": "background", "ppu": PPU, "parallax": 0.9,
                   "tileable_x": True, "normals": False, "pivot": [0.5, 0.0]}, f, indent=2)
    print(f"[KOM] fondo -> {bg_base}.png")


if __name__ == "__main__":
    main()
