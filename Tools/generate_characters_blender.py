"""
The Keeper of Memories — generador procedural de personajes y enemigos (Blender 5.2, bpy).

Modela, sombrea (toon de 4 bandas, paleta gótica) y anima con keyframes:
  - El Guardián (chr_keeper): Idle 4, Run 6, Jump 3, Fall 2, Backdash 3, Attack1/2/3 4 c/u, Hurt 2,
    Shoot / Shoot_Air 4 (arco), Drink 6 (poción) y el retrato del HUD. Lleva arco y carcaj a la espalda.
  - Moneda de Memoria (itm_coin) y Flecha de Luz (fx_lightarrow).
  - Centinela del Archivo (enm_archivesentinel): Idle, Walk, Attack.
  - Libro Maldito (prp_cursedtome): Idle_Float, Purified.
  - Air Dash del Guardián (chr_keeper_airdash).
  - Sello de Memoria (prp_memoryseal): Idle, Dissolve.
  - Bibliotecario Espectral (enm_spectrallibrarian): Idle, Attack.
  - Caballero Gárgola (enm_gargoyleknight): Idle, Walk, Windup, Charge, Jump.
  - Archivista Ciego y Eco de Ella (npc_blindarchivist, npc_echoofher).
  - Aldeanos de Oakhaven (npc_blacksmith, npc_herbalist, npc_villager, npc_elder): Idle, Talk (--only villagers).
  - Objetos: Página Perdida, Frasco de Éter, Fragmento de Reloj (itm_*).
  - Props: vela de checkpoint, engranajes, proyectil de tinta, libro orbital.
  - Jefe final, el Devorador de Memorias (bos_memorydevourer): Idle, Attack_Slash, Summon, Enrage_Transform.
y llama a render_spritesheet.render_sheet() para exportar albedo + normal map + .json por animación,
con el contrato de BLENDER_PIPELINE.md (32 px lógicos por unidad, sin antialiasing, alfa binario) a
--scale 3: cada píxel lógico sale como 3×3 píxeles reales (96 PPU en Unity) y el contorno mide 2 px.

Cada animación vive en su tramo de la línea de tiempo con un marcador (Idle, Run, …) y el .blend se
guarda en ArtSource/Blender/<categoría>/ para retocarlo a mano.

Los tiempos de los golpes los manda el código (AttackStep en PlayerCombat.cs): cada .json lleva
"durations" por frame para que Unity cree clips con la misma duración que las fases del ataque.

Uso:
  blender --background --factory-startup --python Tools/generate_characters_blender.py -- [opciones]

Opciones:
  --only keeper,sentinel,tome,seal,specter,gargoyle,archivist,echo,items,amulet,loot,props,boss
                                qué generar (por defecto, todo)
  --no-render                   solo construye y guarda los .blend
  --anims idle,attack1          limita las animaciones que se renderizan
"""

import argparse
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402

import kom_blender_common as K  # noqa: E402

R = K.load_render_module()

OUT_KEEPER = os.path.join(K.ART_DIR, "Sprites", "Characters", "Keeper")
OUT_SENTINEL = os.path.join(K.ART_DIR, "Sprites", "Enemies", "SunkenArchives")
OUT_TOME = os.path.join(K.ART_DIR, "Sprites", "Props", "CursedTome")


def parse_args():
    p = argparse.ArgumentParser(description="Generador de personajes (The Keeper of Memories)")
    p.add_argument("--only", default="keeper,sentinel,tome,seal,specter,gargoyle,archivist,echo,items,amulet,loot,props,boss")
    p.add_argument("--no-render", action="store_true")
    p.add_argument("--anims", default=None)
    p.add_argument("--scale", type=int, default=3,
                   help="píxeles reales por píxel lógico: 3 = el triple de detalle a la misma medida en el juego")
    return p.parse_args(K.script_args())


def mix_angle(a, b, t):
    return a + (b - a) * t


# ==================================================================================================
#  EL GUARDIÁN
# ==================================================================================================

THIGH, SHIN, SOLE = 0.50, 0.47, 0.13
PELVIS_Z = THIGH + SHIN + SOLE  # 1,10: pies en el origen
UPPER_ARM, FOREARM = 0.40, 0.36

KEEPER_COLORS = {
    "armor": "#A9B8CF",    # placas plateado-azuladas
    "suit": "#2C3350",     # jubón azul noche
    "leather": "#3A2F3F",  # botas, guantes, cinturón
    "cape": "#6B2030",     # capa carmesí de caballero (se separa del fondo negro-azul)
    "tabard": "#2B3C7C",   # tabardo azul real sobre la coraza
    "steel": "#6F7D99",    # acero oscuro: guanteletes, escarpes y juntas
    "mail": "#59627A",     # cota de malla bajo las placas
    "plume": "#A3283C",    # penacho del yelmo
    "skin": "#E3CDBD",
    "hair": "#7D8296",     # gris ceniza
    "eye": "#141019",
    "gold": "#E8C468",
    "blade": "#C9D8EA",    # espada espectral
    "wood": "#6B4A35",     # arco y carcaj de madera oscura
    "string": "#EDE6D2",   # cuerda del arco
    "fletch": "#F2EBD8",   # plumas de las flechas
    "ether": "#4FE0D6",    # poción de éter
}


def keeper_materials(far):
    shade = 0.72 if far else 1.0
    suffix = "_far" if far else ""
    m = {}
    for key in ("armor", "suit", "leather", "cape", "skin", "hair", "tabard", "steel", "mail", "plume"):
        m[key] = K.toon_material(f"KP_{key}{suffix}", KEEPER_COLORS[key], shade=shade,
                                 rim=0.9 if key in ("cape", "plume") else 0.55)
    m["gold"] = K.toon_material("KP_gold", KEEPER_COLORS["gold"], rim=0.2)
    m["eye"] = K.toon_material("KP_eye", KEEPER_COLORS["eye"], rim=0.0)
    m["blade"] = K.toon_material("KP_blade", KEEPER_COLORS["blade"], emission_hex=KEEPER_COLORS["gold"],
                                 emission=0.28, rim=0.8)
    m["wood"] = K.toon_material(f"KP_wood{suffix}", KEEPER_COLORS["wood"], shade=shade, rim=0.6)
    m["string"] = K.flat_emissive("KP_string", KEEPER_COLORS["string"], 0.9)
    m["fletch"] = K.toon_material("KP_fletch", KEEPER_COLORS["fletch"], rim=0.3)
    m["ether"] = K.toon_material("KP_ether", KEEPER_COLORS["ether"], emission_hex="#7FFFF0", emission=0.6, rim=0.6)
    m["glass"] = K.toon_material("KP_glass", "#BFE9F0", emission_hex="#BFE9F0", emission=0.15, rim=0.9)
    return m


BOW_HALF = 0.62   # media longitud del arco (u): 1,24 u de punta a punta (~40 px lógicos)
BOW_BEND = 0.17   # cuánto se curvan las palas hacia el arquero


def bow_profile(steps=10, half=BOW_HALF, bend=BOW_BEND, thick_mid=0.055, thick_tip=0.022):
    """Silueta del arco en XZ (eje largo = Z, vientre hacia -X): palas curvas con las puntas recurvadas
    hacia delante. Devuelve (polígono, punta superior, punta inferior)."""
    def center(z):
        t = abs(z) / half
        x = -bend * t * t
        if t > 0.82:  # recurva: la punta se abre hacia delante
            x += (t - 0.82) * 0.45
        return x
    front, back = [], []
    for i in range(steps * 2 + 1):
        z = -half + i * (2 * half / (steps * 2))
        t = abs(z) / half
        w = thick_mid + (thick_tip - thick_mid) * t
        c = center(z)
        front.append((c + w / 2, z))
        back.append((c - w / 2, z))
    poly = front + list(reversed(back))
    return poly, (center(half) - 0.01, half - 0.01), (center(-half) - 0.01, -half + 0.01)


def build_bow(name, parent, mats, y=(-0.025, 0.025), with_string=True):
    """Arco recurvo con empuñadura de cuero y adornos dorados, centrado en el origen de `parent`."""
    poly, top, bottom = bow_profile()
    K.prism_xz(f"{name}_limbs", poly, y[0], y[1], mats["wood"], parent)
    K.box(f"{name}_grip", (0.075, y[1] - y[0] + 0.02, 0.16), (0.0, (y[0] + y[1]) / 2, 0.0), mats["leather"], parent)
    for sign in (1, -1):
        K.box(f"{name}_nock{sign:+d}", (0.05, y[1] - y[0] + 0.01, 0.05),
              ((top if sign > 0 else bottom)[0] + 0.01, (y[0] + y[1]) / 2, sign * (BOW_HALF - 0.05)), mats["gold"], parent)
    if with_string:
        x = top[0]
        K.prism_xz(f"{name}_string", [(x - 0.008, bottom[1]), (x + 0.008, bottom[1]), (x + 0.008, top[1]),
                                      (x - 0.008, top[1])], y[0] - 0.01, y[0] - 0.005, mats["string"], parent)
    return top, bottom


def build_keeper():
    near, far = keeper_materials(False), keeper_materials(True)
    root = K.empty("KEEPER_ROOT")
    rig = K.CutoutRig(root)

    pelvis = rig.joint("pelvis", root, (0, 0, PELVIS_Z))
    chest = rig.joint("chest", pelvis, (0, 0, 0.04))
    neck = rig.joint("neck", chest, (0.02, 0, 0.74))

    # --- cadera y torso: coraza bajo un tabardo azul real con ribete dorado (caballero, rediseño v3)
    # Volúmenes anatómicos (v4): torso en anillos elípticos con pecho ancho y cintura, faldones de tela con
    # contorno curvo. Nada de cajas: así deja de leerse como un muñeco de palitos.
    torso_xy = (0.78, 1.12)
    K.lathe("faulds", [(-0.22, 0.205), (-0.10, 0.20), (0.02, 0.18), (0.10, 0.17)], near["armor"], pelvis,
            scale_xy=(0.92, 1.15))
    K.lathe("belt", [(0.015, 0.19), (0.085, 0.185)], near["leather"], pelvis, scale_xy=(0.93, 1.16))
    K.box("buckle", (0.04, 0.10, 0.07), (0.175, -0.05, 0.05), near["gold"], pelvis)
    K.prism_xz("tabard_front", K.soft_outline([(0.13, -0.02), (0.22, -0.02), (0.245, -0.30), (0.21, -0.50),
                                                (0.15, -0.46), (0.12, -0.28)]), -0.20, 0.20, near["tabard"], pelvis)
    K.prism_xz("tabard_back", K.soft_outline([(-0.13, -0.02), (-0.22, -0.02), (-0.27, -0.32), (-0.23, -0.55),
                                               (-0.16, -0.50), (-0.12, -0.30)]), -0.20, 0.20, far["tabard"], pelvis)
    K.lathe("abdomen", [(0.0, 0.17), (0.10, 0.155), (0.22, 0.158), (0.28, 0.165)], near["mail"], chest,
            scale_xy=torso_xy)
    chest_off = [0.0, 0.005, 0.015, 0.028, 0.03, 0.022, 0.012]
    K.lathe("breastplate", [(0.24, 0.16), (0.32, 0.175), (0.42, 0.205), (0.52, 0.222), (0.62, 0.224),
                            (0.69, 0.20), (0.74, 0.15)], near["armor"], chest, scale_xy=torso_xy, offset_x=chest_off,
            center_xy=(0.015, 0))
    K.lathe("tabard_chest", [(0.22, 0.168), (0.32, 0.184), (0.42, 0.214), (0.52, 0.231), (0.555, 0.232)],
            near["tabard"], chest, scale_xy=torso_xy, offset_x=chest_off[:5], center_xy=(0.015, 0))
    K.lathe("tabard_trim", [(0.545, 0.237), (0.575, 0.236)], near["gold"], chest, scale_xy=torso_xy,
            offset_x=[0.03, 0.03], center_xy=(0.015, 0))
    K.box("tabard_emblem", (0.03, 0.06, 0.12), (0.205, -0.17, 0.38), near["gold"], chest)
    K.cylinder("gorget", 0.10, 0.125, 0.80, 0.66, near["armor"], chest, segments=10, center_xy=(0.01, 0))
    K.cylinder("gorget_rim", 0.128, 0.13, 0.69, 0.66, near["gold"], chest, segments=10, center_xy=(0.01, 0))

    # --- yelmo cerrado: cráneo, visera saliente con rendija, cresta dorada y penacho carmesí
    K.sphere("helm", 0.17, (0.02, 0, 0.17), near["armor"], neck, scale=(1.08, 0.95, 1.12))
    K.prism_xz("visor", K.soft_outline([(0.04, 0.31), (0.17, 0.27), (0.215, 0.19), (0.22, 0.10), (0.18, 0.01),
                                         (0.06, -0.02)]), -0.13, 0.13, near["armor"], neck, smooth=False)
    K.box("visor_slit", (0.12, 0.012, 0.026), (0.16, -0.137, 0.185), near["eye"], neck)
    K.box("visor_slit_far", (0.12, 0.012, 0.026), (0.16, 0.137, 0.185), near["eye"], neck)
    for k, z in enumerate((0.11, 0.075)):
        for dx in (0.15, 0.18):
            K.box(f"breath_{k}_{dx:.2f}", (0.016, 0.012, 0.016), (dx, -0.137, z), near["eye"], neck)
    K.cylinder("helm_band", 0.182, 0.182, 0.06, 0.025, near["gold"], neck, segments=12, center_xy=(0.02, 0),
               scale_xy=(1.08, 0.95))
    K.box("helm_crest", (0.30, 0.035, 0.05), (-0.01, 0, 0.35), near["gold"], neck)
    K.prism_xz("plume", K.soft_outline([(0.06, 0.37), (-0.02, 0.45), (-0.16, 0.47), (-0.30, 0.42), (-0.42, 0.28),
                                         (-0.48, 0.10), (-0.36, 0.20), (-0.40, 0.04), (-0.26, 0.22), (-0.12, 0.33),
                                         (0.0, 0.36)], sharp=(5, 7)),
               -0.045, 0.045, near["plume"], neck)
    head_ref = K.empty("head_ref", neck, (0.04, 0, 0.10))

    # --- brazos con armadura completa (n = cercano a la cámara, lleva la espada; f = lejano)
    def arm(side, y, mats):
        sh = rig.joint(f"sh_{side}", chest, (0.0, y, 0.64))
        el = rig.joint(f"el_{side}", sh, (0, 0, -UPPER_ARM))
        hand = rig.joint(f"hand_{side}", el, (0, 0, -FOREARM))
        K.sphere(f"pauldron_{side}", 0.17, (0.0, 0.0, 0.01), mats["armor"], sh, scale=(1.15, 0.92, 0.85),
                 cut_below=-0.05)
        K.sphere(f"pauldron_lame_{side}", 0.15, (0.0, 0.0, -0.07), mats["armor"], sh, scale=(1.12, 0.9, 0.7),
                 cut_below=-0.06)
        K.cylinder(f"pauldron_rim_{side}", 0.165, 0.17, -0.10, -0.125, near["gold"], sh, segments=10,
                   scale_xy=(1.12, 0.9))
        K.lathe(f"upperarm_{side}", [(0.0, 0.085), (-0.06, 0.092), (-0.18, 0.088), (-0.30, 0.074), (-0.40, 0.066)],
                mats["armor"], sh, offset_x=[0.0, 0.008, 0.012, 0.006, 0.0])
        K.sphere(f"couter_{side}", 0.075, (-0.02, 0, 0.0), mats["steel"], el, segments=8, rings=6)
        K.lathe(f"forearm_{side}", [(0.02, 0.07), (-0.06, 0.086), (-0.16, 0.082), (-0.26, 0.066), (-0.295, 0.062),
                                    (-0.305, 0.088), (-0.35, 0.094)], mats["armor"], el,
                offset_x=[0.0, -0.008, -0.006, 0.0, 0.0, 0.0, 0.0])
        K.cylinder(f"cuff_{side}", 0.098, 0.098, -FOREARM + 0.06, -FOREARM + 0.02, near["gold"], el, segments=8)
        # guantelete con dedos cerrados (sobre la empuñadura) y pulgar
        K.box(f"palm_{side}", (0.09, 0.09, 0.10), (0.0, 0, -0.035), mats["steel"], hand, bevel=0.012)
        K.box(f"fingers_{side}", (0.06, 0.085, 0.075), (0.045, 0, -0.085), mats["steel"], hand, bevel=0.012)
        K.box(f"thumb_{side}", (0.04, 0.03, 0.065), (0.04, -0.05, -0.03), mats["steel"], hand, bevel=0.008)
        return hand

    hand_n = arm("n", -0.25, near)
    hand_f = arm("f", 0.25, far)

    # --- arco en mano (brazo lejano): solo en la animación de disparo. La articulación "bow" se pone
    # con un ángulo absoluto (como la hoja), así el arco queda vertical aunque el brazo apunte arriba.
    bow = rig.joint("bow", hand_f, (0, 0, -0.05))
    bow_top_xz, bow_bot_xz = build_bow("hand_bow", bow, near, y=(-0.03, 0.03), with_string=False)
    bow_top = K.empty("bow_top", bow, (bow_top_xz[0], 0, bow_top_xz[1]))
    bow_bot = K.empty("bow_bottom", bow, (bow_bot_xz[0], 0, bow_bot_xz[1]))
    hand_bow_parts = [o for o in bow.children if o.type == "MESH"]

    # --- frasco de éter en la mano cercana (animación de beber). El corcho apunta a -Z local, así el
    # ángulo absoluto "flask" dice hacia dónde mira la boca del frasco (0 = abajo, 180 = arriba).
    flask = rig.joint("flask", hand_n, (0, 0, -0.04))
    K.sphere("flask_bulb", 0.13, (0, 0, 0.16), near["ether"], flask, scale=(1.0, 0.9, 1.0))
    K.cylinder("flask_neck", 0.045, 0.055, 0.04, -0.08, near["glass"], flask, segments=8)
    K.box("flask_cork", (0.07, 0.07, 0.05), (0, 0, -0.10), near["leather"], flask)
    K.box("flask_shine", (0.03, 0.02, 0.07), (-0.06, -0.12, 0.18), near["string"], flask)
    flask_parts = [o for o in flask.children]

    # --- espada espectral (la hoja sigue al antebrazo con ángulo 0)
    sword = rig.joint("sword", hand_n, (0, 0, -0.05))
    K.cylinder("grip", 0.026, 0.026, 0.11, -0.02, near["leather"], sword, segments=6)
    K.sphere("pommel", 0.038, (0, 0, 0.13), near["gold"], sword, segments=8, rings=6)
    K.box("guard", (0.28, 0.06, 0.045), (0, 0, -0.04), near["gold"], sword)
    K.prism_xz("blade", [(-0.045, -0.06), (0.045, -0.06), (0.04, -1.14), (0.0, -1.30), (-0.04, -1.14)],
               -0.014, 0.014, near["blade"], sword)
    tip = K.empty("sword_tip", sword, (0, 0, -1.30))
    sword_parts = [o for o in sword.children]

    # --- vaina en la cadera: la espada se guarda al disparar el arco o beber una poción
    scab = K.empty("scabbard", pelvis, (0.02, -0.27, 0.02))
    scab.rotation_euler = (0, math.radians(-50), 0)
    K.box("scabbard_body", (0.075, 0.04, 0.62), (0, 0, -0.30), near["leather"], scab, taper=(0.75, 1.0))
    K.box("scabbard_throat", (0.10, 0.05, 0.06), (0, 0, 0.0), near["gold"], scab)
    K.box("scabbard_chape", (0.06, 0.05, 0.07), (0, 0, -0.60), near["gold"], scab)
    sheathed = K.empty("sheathed_hilt", scab, (0, 0, 0.0))
    K.cylinder("sheathed_grip", 0.026, 0.026, 0.16, 0.0, near["leather"], sheathed, segments=6)
    K.box("sheathed_guard", (0.20, 0.05, 0.04), (0, 0, 0.02), near["gold"], sheathed)
    K.sphere("sheathed_pommel", 0.036, (0, 0, 0.19), near["gold"], sheathed, segments=8, rings=6)

    # --- carcaj a la espalda con tres flechas de pluma blanca
    quiver = K.empty("quiver", chest, (-0.21, -0.17, 0.42))
    quiver.rotation_euler = (0, math.radians(28), 0)
    K.box("quiver_body", (0.15, 0.07, 0.60), (0, 0, 0), far["leather"], quiver, taper=(0.85, 1.0))
    K.box("quiver_band_top", (0.17, 0.08, 0.04), (0, 0, 0.27), near["gold"], quiver)
    K.box("quiver_band_low", (0.17, 0.08, 0.04), (0, 0, -0.18), near["gold"], quiver)
    for k, dx in enumerate((-0.04, 0.0, 0.045)):
        K.box(f"quiver_shaft_{k}", (0.016, 0.02, 0.16), (dx, -0.01, 0.37), near["wood"], quiver)
        K.prism_xz(f"quiver_fletch_{k}", [(dx - 0.035, 0.36), (dx + 0.035, 0.36), (dx + 0.02, 0.50), (dx - 0.02, 0.50)],
                   -0.04, -0.02, near["fletch"], quiver)
    # Arco guardado: cruzado en diagonal sobre la capa.
    back_bow = K.empty("back_bow", chest, (-0.26, -0.12, 0.40))
    back_bow.rotation_euler = (0, math.radians(-24), 0)
    build_bow("back_bow", back_bow, far, y=(-0.02, 0.02))
    back_bow_parts = [o for o in back_bow.children]

    # --- piernas
    def leg(side, y, mats):
        hip = rig.joint(f"hip_{side}", pelvis, (0, y, 0))
        knee = rig.joint(f"knee_{side}", hip, (0, 0, -THIGH))
        ankle = rig.joint(f"ank_{side}", knee, (0, 0, -SHIN))
        K.lathe(f"thigh_{side}", [(0.05, 0.112), (0.0, 0.118), (-0.12, 0.12), (-0.28, 0.105), (-0.42, 0.086),
                                  (-0.50, 0.078)], mats["armor"], hip, offset_x=[0.0, 0.004, 0.012, 0.012, 0.004, 0.0])
        K.sphere(f"kneecop_{side}", 0.085, (0.05, 0, 0), mats["steel"], knee, segments=8, rings=6)
        K.box(f"kneewing_{side}", (0.05, 0.13, 0.10), (0.10, 0, 0.0), near["gold"], knee)
        K.lathe(f"greave_{side}", [(0.0, 0.074), (-0.07, 0.086), (-0.17, 0.094), (-0.28, 0.084), (-0.38, 0.068),
                                   (-0.47, 0.064)], mats["armor"], knee,
                offset_x=[0.012, -0.006, -0.016, -0.012, -0.002, 0.004])
        K.cylinder(f"bootshaft_{side}", 0.085, 0.082, 0.06, -0.07, mats["steel"], ankle, segments=8)
        K.prism_xz(f"boot_{side}", K.soft_outline([(-0.09, 0.04), (0.05, 0.04), (0.16, -0.03), (0.30, -0.10),
                                                   (0.31, -SOLE), (-0.09, -SOLE)], sharp=(4, 5)),
                   -0.065, 0.065, mats["steel"], ankle)

    leg("n", -0.12, near)
    leg("f", 0.12, far)

    # --- capa desgastada en tres tramos (perfil visible en XZ, extruida en Y por detrás del cuerpo)
    cape1 = rig.joint("cape1", chest, (-0.15, 0.07, 0.70))
    cape2 = rig.joint("cape2", cape1, (0, 0, -0.52))
    cape3 = rig.joint("cape3", cape2, (0, 0, -0.50))
    y0, y1 = -0.16, 0.30
    K.prism_xz("cape_1", K.soft_outline([(0.06, 0.06), (-0.07, 0.08), (-0.17, -0.22), (-0.21, -0.60), (0.0, -0.60),
                                          (0.04, -0.2)], sharp=(3, 4)), y0, y1, near["cape"], cape1)
    K.prism_xz("cape_2", [(0.0, 0.05), (-0.21, 0.05), (-0.27, -0.56), (0.02, -0.56)], y0, y1, near["cape"], cape2)
    K.prism_xz("cape_3", K.soft_outline([(0.02, 0.05), (-0.27, 0.05), (-0.32, -0.30), (-0.28, -0.46), (-0.21, -0.34),
                                          (-0.15, -0.54), (-0.09, -0.38), (-0.03, -0.48), (0.03, -0.30)],
                                         sharp=(0, 1, 3, 5, 7)), y0, y1, near["cape"], cape3)
    K.box("collar_clasp", (0.06, 0.08, 0.06), (0.10, -0.24, 0.70), near["gold"], chest)

    return rig, {"tip": tip, "shoulder": rig.joints["sh_n"], "hand": hand_n, "hand_f": hand_f,
                 "sword_parts": sword_parts, "back_bow_parts": back_bow_parts, "hand_bow_parts": hand_bow_parts,
                 "bow_top": bow_top, "bow_bottom": bow_bot, "flask_parts": flask_parts, "head": head_ref}


def keeper_pose_fn(rig):
    def leg_drop(h, k):
        return THIGH * math.cos(math.radians(h)) + SHIN * math.cos(math.radians(h + k)) + SOLE

    def fn(frame, _index, pose):
        a = dict(pose.get("a", {}))
        for side in ("n", "f"):
            a.setdefault(f"hip_{side}", 0.0)
            a.setdefault(f"knee_{side}", 0.0)
            if f"ank_{side}" not in a:  # pie plano por defecto
                a[f"ank_{side}"] = -(a[f"hip_{side}"] + a[f"knee_{side}"])
        if "blade" in a:  # ángulo absoluto de la hoja (respecto al cuerpo) → relativo a la mano
            a["sword"] = a.pop("blade") - (a.get("chest", 0.0) + a.get("sh_n", 0.0) + a.get("el_n", 0.0))
        if "bow_abs" in a:  # arco: 0 = vertical
            a["bow"] = a.pop("bow_abs") - (a.get("chest", 0.0) + a.get("sh_f", 0.0) + a.get("el_f", 0.0))
        if "flask_abs" in a:  # frasco: hacia dónde mira el corcho
            a["flask"] = a.pop("flask_abs") - (a.get("chest", 0.0) + a.get("sh_n", 0.0) + a.get("el_n", 0.0))
        dz = pose.get("dz", 0.0)
        if pose.get("ground", True):
            drop = max(leg_drop(a["hip_n"], a["knee_n"]), leg_drop(a["hip_f"], a["knee_f"]))
            dz += drop - PELVIS_Z
        offsets = {"pelvis": (pose.get("dx", 0.0), dz)}
        rig.pose(frame, a, offsets, root=pose.get("root", (0.0, 0.0)), lean=pose.get("lean", 0.0))
    return fn


def keeper_animations():
    anims = {}

    # Idle: guardia relajada, respiración de 1–2 px, capa que oscila.
    idle = []
    for i, bend in enumerate((0, 6, 12, 6)):
        sway = (0, -2, -4, -2)[i]
        idle.append({"a": {
            "chest": -4 + bend * 0.15, "neck": 4,
            "sh_n": 16 + bend * 0.3, "el_n": 32, "blade": 62 - bend * 0.4,
            "sh_f": -12, "el_f": 22,
            "hip_n": 10 + bend, "knee_n": -8 - 2 * bend,
            "hip_f": -10 + bend, "knee_f": -6 - 2 * bend,
            "cape1": -7 + sway, "cape2": -3 + sway, "cape3": -2 + sway * 1.5,
        }})
    anims["idle"] = dict(poses=idle, fps=6, loop=True)

    # Run: ciclo de 6 frames; la pierna lejana va desfasada medio ciclo.
    leg_cycle = [(32, -14), (10, -38), (-18, -22), (-40, -32), (-8, -96), (30, -72)]
    bob = [0.0, -0.035, 0.06, 0.0, -0.035, 0.06]
    run = []
    for i in range(6):
        hn, kn = leg_cycle[i]
        hf, kf = leg_cycle[(i + 3) % 6]
        swing = math.sin(i / 6 * 2 * math.pi)
        chest = -14
        sh_n, el_n = -hn * 0.6, 55
        flutter = math.sin(i / 6 * 2 * math.pi * 2)
        run.append({"dz": bob[i], "a": {
            "chest": chest, "neck": 12,
            "sh_n": sh_n, "el_n": el_n, "blade": -58 + swing * 6,
            "sh_f": -hf * 0.8, "el_f": 65,
            "hip_n": hn, "knee_n": kn, "hip_f": hf, "knee_f": kf,
            "cape1": -38 + flutter * 4, "cape2": -16 + flutter * 8, "cape3": -10 - flutter * 12,
        }})
    anims["run"] = dict(poses=run, fps=12, loop=True)

    # Jump: impulso agachado, subida con una rodilla arriba, ápice recogido.
    jump = [
        {"a": {"chest": -18, "neck": 10, "sh_n": -24, "el_n": 40, "blade": -50, "sh_f": -32, "el_f": 30,
               "hip_n": 42, "knee_n": -78, "hip_f": 30, "knee_f": -70,
               "cape1": -12, "cape2": -4, "cape3": -2}},
        {"ground": False, "a": {"chest": -6, "neck": 2, "sh_n": 58, "el_n": 38, "blade": -30,
                                "sh_f": 105, "el_f": 22,
                                "hip_n": 58, "knee_n": -92, "hip_f": -16, "knee_f": -28, "ank_f": 25,
                                "cape1": -4, "cape2": 6, "cape3": 10}},
        {"ground": False, "a": {"chest": -10, "neck": 4, "sh_n": 40, "el_n": 46, "blade": 20,
                                "sh_f": 70, "el_f": 40,
                                "hip_n": 72, "knee_n": -112, "hip_f": 42, "knee_f": -104,
                                # Capa en diagonal hacia atrás y abajo: con más ángulo queda horizontal a
                                # la altura de la cabeza y parece despegada del cuerpo.
                                "cape1": -28, "cape2": -10, "cape3": -4}},
    ]
    anims["jump"] = dict(poses=jump, fps=12, loop=False, durations=[0.05, 0.12, 0.12])

    # Fall: piernas sueltas, brazo de equilibrio y la capa levantada por el aire.
    fall = []
    for i in range(2):
        f = (0, 1)[i]
        fall.append({"ground": False, "a": {
            "chest": -4, "neck": 4, "sh_n": 66 + 6 * f, "el_n": 32, "blade": 40,
            "sh_f": 118 - 6 * f, "el_f": 22,
            "hip_n": 26 - 4 * f, "knee_n": -42 + 6 * f, "ank_n": 18,
            "hip_f": -10 + 4 * f, "knee_f": -30, "ank_f": 22,
            "cape1": -118 + 6 * f, "cape2": -22 + 10 * f, "cape3": -24 - 10 * f,
        }})
    anims["fall"] = dict(poses=fall, fps=8, loop=True)

    # Backdash: se desliza hacia atrás de cara al enemigo; la capa vuela hacia delante.
    backdash = [
        {"a": {"chest": -10, "neck": 6, "sh_n": 42, "el_n": 40, "blade": 100, "sh_f": -40, "el_f": 30,
               "hip_n": 34, "knee_n": -42, "hip_f": -30, "knee_f": -50,
               "cape1": 8, "cape2": 6, "cape3": 4}},
        {"a": {"chest": -18, "neck": 12, "sh_n": 50, "el_n": 30, "blade": 96, "sh_f": -55, "el_f": 25,
               "hip_n": 46, "knee_n": -22, "hip_f": -28, "knee_f": -32,
               "cape1": 38, "cape2": 18, "cape3": 16}},
        {"a": {"chest": -8, "neck": 6, "sh_n": 30, "el_n": 36, "blade": 80, "sh_f": -25, "el_f": 25,
               "hip_n": 22, "knee_n": -26, "hip_f": -16, "knee_f": -30,
               "cape1": 16, "cape2": 8, "cape3": 6}},
    ]
    anims["backdash"] = dict(poses=backdash, fps=10, loop=False, durations=[0.06, 0.14, 0.10])

    stance = {"hip_n": 30, "knee_n": -36, "hip_f": -26, "knee_f": -26}

    def atk(chest, sh_n, el_n, blade, cape, legs=None, neck=6, sh_f=20, el_f=40, **extra):
        a = {"chest": chest, "neck": neck, "sh_n": sh_n, "el_n": el_n, "blade": blade,
             "sh_f": sh_f, "el_f": el_f, "cape1": cape, "cape2": cape * 0.4, "cape3": cape * 0.3}
        a.update(legs or stance)
        pose = {"a": a}
        pose.update(extra)
        return pose

    # Attack1 «Barrido» (0,06 / 0,08 / 0,18 s): de atrás-abajo a la horizontal delante.
    anims["attack1"] = dict(fps=12, loop=False, durations=[0.06, 0.08, 0.08, 0.10], active=1, poses=[
        atk(8, -45, 25, -55, -14, sh_f=30, el_f=50),
        atk(-12, 85, 5, 92, -30, sh_f=-20),
        atk(-16, 122, 10, 150, -34, sh_f=-30),
        atk(-8, 58, 30, 100, -20, sh_f=-10),
    ])
    # Attack2 «Corte» (0,06 / 0,08 / 0,20 s): tajo descendente desde arriba.
    anims["attack2"] = dict(fps=12, loop=False, durations=[0.06, 0.08, 0.10, 0.10], active=1, poses=[
        atk(8, 160, 22, 205, -10, sh_f=40, el_f=60),
        atk(-20, 95, 10, 60, -34, sh_f=-30),
        atk(-24, 70, 6, 30, -38, sh_f=-35),
        atk(-10, 48, 30, 76, -20, sh_f=-15),
    ])
    # Attack3 «Estocada» (0,10 / 0,10 / 0,28 s): recoge el brazo y embiste en línea recta.
    lunge = {"hip_n": 55, "knee_n": -56, "hip_f": -50, "knee_f": -10}
    crouch = {"hip_n": 40, "knee_n": -62, "hip_f": -40, "knee_f": -34}
    anims["attack3"] = dict(fps=12, loop=False, durations=[0.10, 0.10, 0.12, 0.16], active=1, poses=[
        atk(6, -10, 100, 90, -8, legs=crouch, sh_f=40, el_f=60),
        atk(-22, 106, 0, 88, -42, legs=lunge, sh_f=-50, el_f=20, root=(0.22, 0.0)),
        atk(-20, 104, 2, 88, -36, legs=lunge, sh_f=-45, el_f=25, root=(0.22, 0.0)),
        atk(-8, 50, 40, 95, -18, sh_f=-10),
    ])

    # AirDash (0,18 s): tres frames en horizontal, cuerpo inclinado hacia delante, espada atrás y la
    # capa estirada como una bandera. La estela de velocidad se añade aparte (airdash_trails).
    anims["airdash"] = dict(fps=16, loop=False, durations=[0.04, 0.08, 0.06], poses=[
        {"ground": False, "a": {"chest": -24, "neck": 16, "sh_n": -40, "el_n": 30, "blade": -95,
                                "sh_f": -60, "el_f": 30, "hip_n": 50, "knee_n": -90, "hip_f": 10, "knee_f": -70,
                                "cape1": -62, "cape2": -14, "cape3": -10}},
        {"ground": False, "root": (0.12, 0.0), "a": {
            "chest": -34, "neck": 24, "sh_n": -75, "el_n": 15, "blade": -105, "sh_f": -85, "el_f": 20,
            "hip_n": 40, "knee_n": -60, "hip_f": -35, "knee_f": -40,
            "cape1": -88, "cape2": -4, "cape3": 4}},
        {"ground": False, "root": (0.06, 0.0), "a": {
            "chest": -26, "neck": 18, "sh_n": -55, "el_n": 25, "blade": -100, "sh_f": -70, "el_f": 25,
            "hip_n": 45, "knee_n": -75, "hip_f": -20, "knee_f": -50,
            "cape1": -80, "cape2": -10, "cape3": -6}},
    ])

    # Hurt (0,35 s de aturdimiento): latigazo hacia atrás y tambaleo.
    anims["hurt"] = dict(fps=8, loop=False, durations=[0.12, 0.23], poses=[
        {"lean": 12, "a": {"chest": 16, "neck": 22, "sh_n": -40, "el_n": 30, "blade": -100,
                           "sh_f": 60, "el_f": 30, "hip_n": 22, "knee_n": -30, "hip_f": -10, "knee_f": -20,
                           "cape1": 30, "cape2": 12, "cape3": 10}},
        {"lean": 5, "a": {"chest": 6, "neck": 6, "sh_n": -10, "el_n": 50, "blade": -30,
                          "sh_f": 20, "el_f": 40, "hip_n": 30, "knee_n": -52, "hip_f": 18, "knee_f": -48,
                          "cape1": 10, "cape2": 4, "cape3": 4}},
    ])

    # Shoot (0,32 s): tensa el arco, suelta en el 3.er frame (0,14 s, cuando PlayerShootState lanza la
    # flecha) y lo baja. El brazo lejano sostiene el arco; el cercano tira de la cuerda hasta la mejilla.
    archer = {"hip_n": 24, "knee_n": -22, "hip_f": -26, "knee_f": -14}
    air_legs = {"hip_n": 44, "knee_n": -78, "hip_f": 8, "knee_f": -52, "ank_f": 20}

    def shot(legs, ground=True, cape=(-6, -2, -2)):
        def p(chest, neck, sh_n, el_n, sh_f, el_f, **extra):
            a = {"chest": chest, "neck": neck, "sh_n": sh_n, "el_n": el_n, "sh_f": sh_f, "el_f": el_f,
                 "bow_abs": 0.0, "cape1": cape[0], "cape2": cape[1], "cape3": cape[2]}
            a.update(legs)
            pose = {"a": a, "ground": ground}
            pose.update(extra)
            return pose
        return [
            p(2, 2, -40, 170, 92, 0),        # coloca la flecha y empieza a tensar
            p(4, 4, -100, 195, 98, 0),       # tensión completa: la mano en la mejilla
            p(4, 4, -118, 160, 98, -2),      # suelta: la mano sale hacia atrás, la cuerda vibra
            p(-2, 2, -10, 40, 62, 12),       # baja el arco
        ]

    anims["shoot"] = dict(fps=12, loop=False, durations=[0.06, 0.08, 0.08, 0.10], poses=shot(archer))
    anims["shoot_air"] = dict(fps=12, loop=False, durations=[0.06, 0.08, 0.08, 0.10],
                              poses=shot(air_legs, ground=False, cape=(-40, -14, -10)))

    # Drink (0,76 s): saca el frasco del cinturón, echa la cabeza atrás y bebe (cura a los 0,30 s,
    # al empezar el 3.er frame), lo baja y lo guarda.
    calm = {"hip_n": 12, "knee_n": -10, "hip_f": -12, "knee_f": -8}

    def sip(chest, neck, sh_n, el_n, flask, sh_f=-14, el_f=24, cape=(-6, -2, -2)):
        a = {"chest": chest, "neck": neck, "sh_n": sh_n, "el_n": el_n, "sh_f": sh_f, "el_f": el_f,
             "flask_abs": flask, "cape1": cape[0], "cape2": cape[1], "cape3": cape[2]}
        a.update(calm)
        return {"a": a}

    anims["drink"] = dict(fps=10, loop=False, durations=[0.10, 0.12, 0.16, 0.16, 0.12, 0.10], poses=[
        sip(-8, 0, -12, 24, 0),            # mano al cinturón
        sip(-2, 2, 40, 100, 180),          # sube el frasco, de pie
        sip(6, 24, 85, 145, -40),          # bebe: cabeza atrás, frasco inclinado
        sip(8, 28, 86, 148, -25, cape=(-9, -3, -3)),
        sip(0, 6, 40, 92, 180),            # lo baja, ya vacío
        sip(-4, 2, -8, 30, 0),             # lo guarda
    ])
    return anims


KEEPER_ORDER = ["idle", "run", "jump", "fall", "backdash", "airdash", "attack1", "attack2", "attack3", "hurt",
                "shoot", "shoot_air", "drink"]


def show_parts(parts, frames_visible, all_frames):
    for obj in parts:
        show_only_on(obj, frames_visible, all_frames)


def bow_extras(scene, refs, specs, all_frames):
    """Cuerda (dos tramos de las puntas a la mano o recta), flecha tensada y estela del disparo, por frame."""
    string = K.flat_emissive("KP_string", KEEPER_COLORS["string"], 0.9)
    shaft = K.toon_material("KP_arrow_shaft", "#B8925E", rim=0.4)
    head = K.flat_emissive("KP_arrow_head", "#FFE7A0", 1.4)
    fletch = K.toon_material("KP_fletch", KEEPER_COLORS["fletch"], rim=0.3)
    trail = K.flat_emissive("KP_arrow_trail", "#FFDB8A", 1.2)
    y = (-0.30, -0.29)  # delante del brazo lejano, detrás del cercano

    def strip(name, p0, p1, half, mat, yy=y):
        d = (p1 - p0)
        n = Vector((-d.y, d.x)).normalized() * half
        poly = [p0 + n, p1 + n, p1 - n, p0 - n]
        return K.prism_xz(name, [(p.x, p.y) for p in poly], yy[0], yy[1], mat)

    for anim in ("shoot", "shoot_air"):
        frames = specs[anim]["frames"]
        for i, f in enumerate(frames):
            scene.frame_set(f)
            top, bottom = world_xz(refs["bow_top"]), world_xz(refs["bow_bottom"])
            hand = world_xz(refs["hand"])
            objs = []
            if i in (0, 1):  # cuerda tensada hasta la mano y flecha montada
                nock = hand + Vector((0.02, 0.0))
                objs.append(strip(f"str_{anim}_{i}_a", top, nock, 0.010, string))
                objs.append(strip(f"str_{anim}_{i}_b", bottom, nock, 0.010, string))
                grip = (top + bottom) * 0.5
                d = (grip - nock).normalized()
                tip = grip + d * 0.34
                objs.append(strip(f"arr_{anim}_{i}", nock, tip, 0.016, shaft, (-0.31, -0.30)))
                n = Vector((-d.y, d.x))
                objs.append(K.prism_xz(f"arrh_{anim}_{i}", [(p.x, p.y) for p in (tip - n * 0.05, tip + d * 0.13, tip + n * 0.05)],
                                       -0.32, -0.30, head))
                tail = nock + d * 0.03
                for side in (1, -1):
                    pts = [tail, tail + d * 0.16, tail + d * 0.10 + n * side * 0.07, tail - d * 0.02 + n * side * 0.06]
                    objs.append(K.prism_xz(f"arrf_{anim}_{i}_{side:+d}", [(p.x, p.y) for p in pts], -0.32, -0.30, fletch))
            else:  # cuerda recta (vibra un poco al soltar)
                wobble = Vector((0.03, 0.0)) if i == 2 else Vector((0.0, 0.0))
                mid = (top + bottom) * 0.5 + wobble
                objs.append(strip(f"str_{anim}_{i}_a", top, mid, 0.009, string))
                objs.append(strip(f"str_{anim}_{i}_b", bottom, mid, 0.009, string))
            if i == 2:  # la flecha ya salió: estela de luz por delante del arco
                grip = (top + bottom) * 0.5
                start, end = grip + Vector((0.25, 0.0)), grip + Vector((1.55, 0.0))
                objs.append(K.prism_xz(f"trail_{anim}", [(start.x, start.y - 0.01), (end.x - 0.15, end.y - 0.05),
                                                         (end.x, end.y), (end.x - 0.15, end.y + 0.05),
                                                         (start.x, start.y + 0.01)], -0.33, -0.32, trail))
            for obj in objs:
                show_only_on(obj, [f], all_frames)


def airdash_trails(frames, all_frames):
    """Estela horizontal del Air Dash: vetas de luz plateada detrás del cuerpo, distintas en cada frame
    (corta al arrancar, larga en pleno dash, rota al frenar). Van por detrás del personaje (y > 0)."""
    silver = K.flat_emissive("KP_trail", "#C9D8EA")
    moon = K.flat_emissive("KP_trail_dim", "#8FA8D8")
    # (altura z, x inicial, x final, grosor, material) por frame
    layout = [
        [(1.55, -1.3, -0.35, 0.05, silver), (1.0, -1.0, -0.4, 0.04, moon)],
        [(1.75, -2.9, -0.3, 0.06, silver), (1.25, -2.6, -0.4, 0.05, moon), (0.75, -2.2, -0.45, 0.045, silver),
         (2.15, -1.8, -0.5, 0.035, moon)],
        [(1.6, -2.4, -0.9, 0.045, moon), (1.05, -1.9, -1.0, 0.035, silver), (0.6, -1.2, -0.8, 0.03, moon)],
    ]
    for fi, streaks in enumerate(layout):
        for si, (z, x0, x1, half, mat) in enumerate(streaks):
            poly = [(x0, z - 0.008), (x1 - 0.12, z - half), (x1, z), (x1 - 0.12, z + half), (x0, z + 0.008)]
            obj = K.prism_xz(f"trail_{fi}_{si}", poly, 0.42, 0.46, mat)
            show_only_on(obj, [frames[fi]], all_frames)


def world_xz(obj):
    p = obj.matrix_world.translation
    return Vector((p.x, p.z))


def dir_angle(vec):
    """Ángulo antihorario desde 'abajo' (convención del rig)."""
    return math.degrees(math.atan2(vec.x, -vec.y))


def smear_arc(name, scene, refs, frame_from, frame_to, sweep=85.0, mat=None, y=(-0.36, -0.31), width=0.30):
    """Estela del golpe: media luna desde la posición del arma en frame_from hasta frame_to."""
    scene.frame_set(frame_to)
    center = world_xz(refs["shoulder"])
    tip = world_xz(refs["tip"]) - center
    hand = world_xz(refs["hand"]) - center
    a1 = dir_angle(tip)
    scene.frame_set(frame_from)
    a0_full = dir_angle(world_xz(refs["tip"]) - world_xz(refs["shoulder"]))
    delta = (a1 - a0_full + 180.0) % 360.0 - 180.0
    if abs(delta) < 1.0:
        delta = sweep
    sweep = math.copysign(min(abs(delta), sweep), delta)
    a0 = a1 - sweep
    r_out = tip.length + 0.06
    r_in = max(hand.length + 0.25, r_out - width)
    r_in = min(r_in, r_out - 0.10)
    outer, inner = [], []
    steps = 12
    for i in range(steps + 1):
        t = i / steps
        ang = math.radians(a0 + sweep * t)
        d = Vector((math.sin(ang), -math.cos(ang)))
        ri = r_out - 0.03 - (r_out - r_in - 0.03) * (t ** 0.7)
        outer.append(center + d * r_out)
        inner.append(center + d * ri)
    poly = [(p.x, p.y) for p in outer] + [(p.x, p.y) for p in reversed(inner)]
    obj = K.prism_xz(name, poly, y[0], y[1], mat)
    return obj


def smear_thrust(name, scene, refs, frame, mat, y=(-0.36, -0.31)):
    scene.frame_set(frame)
    hand = world_xz(refs["hand"])
    tip = world_xz(refs["tip"])
    d = (tip - hand).normalized()
    n = Vector((-d.y, d.x))
    start = hand - d * 0.5
    poly = [start + n * 0.015, tip - d * 0.15 + n * 0.07, tip + d * 0.18, tip - d * 0.15 - n * 0.07, start - n * 0.015]
    return K.prism_xz(name, [(p.x, p.y) for p in poly], y[0], y[1], mat)


def show_only_on(obj, frames_visible, all_frames):
    for f in sorted(set(all_frames) | set(frames_visible)):
        obj.hide_render = f not in frames_visible
        obj.keyframe_insert("hide_render", frame=f)
        obj.hide_viewport = obj.hide_render
        obj.keyframe_insert("hide_viewport", frame=f)


def generate_keeper(args):
    scene = K.reset_scene()
    K.character_lighting(scene)
    rig, refs = build_keeper()
    timeline = K.Timeline(scene)
    pose_fn = keeper_pose_fn(rig)
    specs = keeper_animations()
    for name in KEEPER_ORDER:
        spec = specs[name]
        anim = timeline.add(name, spec["poses"], pose_fn, fps=spec["fps"], loop=spec["loop"],
                            durations=spec.get("durations"))
        spec["frames"] = anim["frames"]

    # Estelas de los golpes en el primer frame activo (y nada en los demás).
    smear_mat = K.flat_emissive("KP_smear", "#EFE3BF")
    all_frames = [f for spec in specs.values() for f in spec["frames"]] + [1]
    for name in ("attack1", "attack2"):
        frames = specs[name]["frames"]
        act = specs[name]["active"]
        obj = smear_arc(f"smear_{name}", scene, refs, frames[act - 1], frames[act], mat=smear_mat)
        show_only_on(obj, [frames[act]], all_frames)
    frames = specs["attack3"]["frames"]
    obj = smear_thrust("smear_attack3", scene, refs, frames[1], smear_mat)
    show_only_on(obj, [frames[1]], all_frames)
    airdash_trails(specs["airdash"]["frames"], all_frames)

    # Qué se ve en cada animación: al disparar, el arco pasa de la espalda a la mano y la espada a la
    # vaina; al beber, la espada también se guarda y aparece el frasco.
    shoot_frames = specs["shoot"]["frames"] + specs["shoot_air"]["frames"]
    drink_frames = specs["drink"]["frames"]
    hands_busy = set(shoot_frames) | set(drink_frames)
    show_parts(refs["sword_parts"], [f for f in all_frames if f not in hands_busy], all_frames)
    show_parts(refs["back_bow_parts"], [f for f in all_frames if f not in shoot_frames], all_frames)
    show_parts(refs["hand_bow_parts"], shoot_frames, all_frames)
    show_parts(refs["flask_parts"], drink_frames[1:5], all_frames)
    hilt = bpy.data.objects["sheathed_hilt"]
    show_parts([hilt] + list(hilt.children), sorted(hands_busy), all_frames)
    bow_extras(scene, refs, specs, all_frames)

    K.save_blend(os.path.join(K.SOURCE_DIR, "chr", "keeper.blend"))
    if not args.no_render:
        only = set(args.anims.split(",")) if args.anims else None
        K.render_timeline(R, scene, timeline, "chr_keeper", (192, 128), OUT_KEEPER, only=only)
        if only is None or "portrait" in only:
            render_keeper_portrait(scene, refs, specs["idle"]["frames"][0])


PORTRAIT_CELL = 28  # px lógicos: cabeza y hombros para el retrato del HUD


def render_keeper_portrait(scene, refs, frame):
    """Retrato del HUD (chr_keeper_portrait): primer plano de la cabeza en la pose de reposo."""
    scene.frame_set(frame)
    head = world_xz(refs["head"])
    if scene.camera is None:  # solo se pidió el retrato: la cámara aún no existe
        R.configure_render(scene, PORTRAIT_CELL, PORTRAIT_CELL)
        R.configure_camera(scene, PORTRAIT_CELL, PORTRAIT_CELL)
    cam = scene.camera
    cam.data.ortho_scale = PORTRAIT_CELL / 32.0
    cam.location = (head.x + 0.15, -20.0, head.y + 0.02)
    R.render_sheet(scene, "chr_keeper", "portrait", PORTRAIT_CELL, PORTRAIT_CELL, [frame], OUT_KEEPER, 1,
                   normals=False, outline=True, extra_meta={"pivot": [0.5, 0.5], "loop": True}, configure=False)


# ==================================================================================================
#  CENTINELA DEL ARCHIVO (armadura hueca flotante, túnica púrpura y farol espectral)
# ==================================================================================================

SENTINEL_COLORS = {
    "iron": "#5B5E73",
    "tunic": "#3B1F4F",
    "void": "#0D0A14",
    "eyes": "#B48CFF",
    "flame": "#8FE3D0",
}
DANGER = K.PALETTE["danger"]


def build_sentinel():
    def mats(far):
        shade = 0.7 if far else 1.0
        suffix = "_far" if far else ""
        return {
            "iron": K.toon_material("SN_iron" + suffix, SENTINEL_COLORS["iron"], shade=shade, rim=0.7),
            "tunic": K.toon_material("SN_tunic" + suffix, SENTINEL_COLORS["tunic"], shade=shade),
        }

    near, far = mats(False), mats(True)
    void = K.toon_material("SN_void", SENTINEL_COLORS["void"], rim=0.0)
    eyes = K.flat_emissive("SN_eyes", SENTINEL_COLORS["eyes"])
    flame = K.flat_emissive("SN_flame", SENTINEL_COLORS["flame"])

    root = K.empty("SENTINEL_ROOT")
    rig = K.CutoutRig(root)
    core = rig.joint("core", root, (0, 0, 1.20))
    chest = rig.joint("chest", core, (0, 0, 0.05))
    helm = rig.joint("helm", chest, (0.03, 0, 0.74))

    # Túnica: dos tramos con dobladillo roto; debajo no hay piernas, solo vacío.
    tunic1 = rig.joint("tunic1", core, (0, 0, 0.05))
    tunic2 = rig.joint("tunic2", tunic1, (0, 0, -0.48))
    K.prism_xz("tunic_top", K.soft_outline([(0.24, 0.02), (-0.24, 0.02), (-0.29, -0.26), (-0.30, -0.52), (0.30, -0.52),
                                             (0.28, -0.26)], sharp=(3, 4)), -0.26, 0.26, near["tunic"], tunic1)
    K.prism_xz("tunic_hem", K.soft_outline([(0.30, 0.04), (-0.30, 0.04), (-0.36, -0.30), (-0.30, -0.44), (-0.22, -0.31),
                                             (-0.14, -0.48), (-0.04, -0.33), (0.05, -0.46), (0.14, -0.30), (0.22, -0.42),
                                             (0.32, -0.26)], sharp=(0, 1, 3, 5, 7, 9)), -0.27, 0.27, near["tunic"], tunic2)
    K.box("tunic_void", (0.46, 0.40, 0.10), (0, 0, -0.42), void, tunic2)

    # Coraza hueca: placas con el interior negro visible por el cuello.
    K.lathe("cuirass", [(0.02, 0.20), (0.14, 0.215), (0.30, 0.25), (0.46, 0.275), (0.56, 0.27), (0.60, 0.22)],
            near["iron"], chest, scale_xy=(0.86, 1.05), center_xy=(0.02, 0),
            offset_x=[0.0, 0.01, 0.025, 0.035, 0.03, 0.015])
    K.box("plackart", (0.40, 0.50, 0.16), (0.02, 0, 0.0), near["iron"], chest, taper=(1.1, 1.05))
    K.box("belt", (0.42, 0.52, 0.06), (0.02, 0, -0.08), void, chest)
    K.cylinder("neck_void", 0.12, 0.14, 0.66, 0.56, void, chest, segments=8)

    # Yelmo cerrado con rendija de ojos espectrales y cresta.
    K.box("helm", (0.34, 0.32, 0.38), (0.0, 0, 0.18), near["iron"], helm, taper=(0.85, 0.9))
    K.box("visor_slit", (0.05, 0.22, 0.045), (0.155, 0, 0.20), void, helm)
    K.box("eye_glow", (0.09, 0.03, 0.05), (0.10, -0.165, 0.20), eyes, helm)
    K.prism_xz("crest", [(0.08, 0.37), (-0.14, 0.41), (-0.19, 0.34), (-0.06, 0.36)], -0.03, 0.03,
               near["iron"], helm)

    # Rediseño (v2): cuernos de hueso, corona de púas, ribetes de bronce, sello en la coraza,
    # capa hecha jirones y estelas espectrales bajo la túnica (comparten el color del farol).
    brass = K.toon_material("SN_brass", "#9A7A44", rim=0.4)
    bone = K.toon_material("SN_bone", "#CFC3A6", rim=0.5)
    bone_far = K.toon_material("SN_bone_far", "#CFC3A6", shade=0.7, rim=0.3)
    horn = [(-0.04, 0.26), (0.06, 0.28), (0.02, 0.40), (-0.12, 0.54), (-0.30, 0.60), (-0.16, 0.48), (-0.08, 0.38)]
    K.prism_xz("horn_n", horn, -0.20, -0.13, bone, helm)
    K.prism_xz("horn_f", [(x - 0.03, z + 0.02) for x, z in horn], 0.13, 0.20, bone_far, helm)
    for k, x in enumerate((-0.10, -0.02, 0.06)):
        K.prism_xz(f"helm_spike_{k}", [(x - 0.03, 0.36), (x + 0.03, 0.36), (x, 0.47 - abs(k - 1) * 0.04)],
                   -0.10, 0.10, near["iron"], helm)
    K.box("helm_band", (0.36, 0.34, 0.04), (0.0, 0, 0.06), brass, helm, taper=(0.95, 0.95))
    K.box("eye_glow_wide", (0.12, 0.03, 0.03), (0.09, -0.168, 0.20), eyes, helm)
    K.box("cuirass_rim", (0.50, 0.60, 0.05), (0.02, 0, 0.56), brass, chest)
    K.box("plackart_rim", (0.42, 0.52, 0.04), (0.02, 0, 0.08), brass, chest)
    K.box("sigil_ring", (0.14, 0.02, 0.14), (0.06, -0.31, 0.32), brass, chest)
    K.box("sigil_core", (0.07, 0.025, 0.07), (0.06, -0.312, 0.32), eyes, chest)
    K.prism_xz("tatter_cape", [(-0.16, 0.56), (-0.30, 0.50), (-0.42, 0.00), (-0.50, -0.50), (-0.40, -0.40),
                               (-0.36, -0.70), (-0.28, -0.46), (-0.20, -0.62), (-0.18, -0.10)],
               0.05, 0.24, far["tunic"], chest)
    K.box("tunic_trim", (0.62, 0.56, 0.04), (0, 0, -0.50), brass, tunic1)
    K.prism_xz("wisps", [(-0.30, -0.36), (-0.22, -0.58), (-0.16, -0.44), (-0.06, -0.66), (0.02, -0.46),
                         (0.12, -0.62), (0.18, -0.42), (0.28, -0.54), (0.30, -0.34)], -0.20, 0.20, flame, tunic2)

    # Brazos huecos: hombrera, brazal y guantelete flotan separados (no hay brazo dentro).
    def arm(side, y, m):
        sh = rig.joint(f"sh_{side}", chest, (0.0, y, 0.52))
        el = rig.joint(f"el_{side}", sh, (0, 0, -0.42))
        hand = rig.joint(f"hand_{side}", el, (0, 0, -0.40))
        K.sphere(f"pauldron_{side}", 0.19, (0, 0, 0.02), m["iron"], sh, scale=(1.15, 0.85, 0.8), cut_below=-0.05)
        for k, dx in enumerate((-0.10, 0.04)):
            K.prism_xz(f"pauldron_spike_{side}_{k}", [(dx - 0.04, 0.12), (dx + 0.04, 0.12), (dx - 0.02, 0.30 - k * 0.05)],
                       -0.03, 0.03, m["iron"], sh)
        K.lathe(f"rerebrace_{side}", [(-0.10, 0.085), (-0.18, 0.09), (-0.28, 0.08), (-0.36, 0.072)], m["iron"], sh,
                offset_x=[0.0, 0.01, 0.006, 0.0])
        K.lathe(f"vambrace_{side}", [(-0.05, 0.075), (-0.14, 0.085), (-0.26, 0.082), (-0.30, 0.09), (-0.34, 0.10)],
                m["iron"], el, offset_x=[0.0, -0.008, -0.004, 0.0, 0.0])
        K.box(f"gauntlet_{side}", (0.13, 0.10, 0.14), (0.02, 0, -0.05), m["iron"], hand)
        K.box(f"claw_{side}", (0.05, 0.08, 0.10), (0.07, 0, -0.14), m["iron"], hand, taper=(0.4, 1.0))
        return hand

    hand_n = arm("n", -0.33, near)
    arm("f", 0.33, far)

    # Farol: cadena corta, jaula de hierro y llama espectral (la luz también la tiñe en Blender).
    lantern = rig.joint("lantern", hand_n, (0.02, 0, -0.10))
    for i in range(3):
        K.box(f"chain_{i}", (0.03, 0.03, 0.06), (0, 0, -0.04 - i * 0.07), near["iron"], lantern)
    K.prism_xz("lantern_cap", [(-0.13, -0.24), (0.13, -0.24), (0.0, -0.13)], -0.12, 0.12, near["iron"], lantern)
    K.box("lantern_base", (0.24, 0.24, 0.05), (0, 0, -0.56), near["iron"], lantern)
    for x in (-0.10, 0.10):
        K.box(f"lantern_bar_{x:+.1f}", (0.03, 0.03, 0.30), (x, -0.10, -0.40), near["iron"], lantern)
    flame_obj = K.prism_xz("lantern_flame", [(-0.07, -0.53), (0.07, -0.53), (0.05, -0.38), (0.0, -0.28),
                                             (-0.05, -0.38)], -0.06, 0.06, flame, lantern)
    glow = K.add_point(bpy.context.scene, "lantern_light", (0, 0, 0), 6.0, SENTINEL_COLORS["flame"], 0.05)
    glow.parent = lantern
    glow.location = (0, -0.25, -0.42)
    lantern_tip = K.empty("lantern_tip", lantern, (0, 0, -0.50))
    return rig, {"flame_mat": flame, "eye_mat": eyes, "light": glow, "flame": flame_obj,
                 "shoulder": rig.joints["sh_n"], "hand": hand_n, "tip": lantern_tip}


def sentinel_pose_fn(rig, refs):
    def fn(frame, _index, pose):
        a = dict(pose.get("a", {}))
        # El farol cuelga a plomo: compensa la cadena del brazo y añade su péndulo.
        chain = a.get("chest", 0.0) + a.get("sh_n", 0.0) + a.get("el_n", 0.0) + a.get("hand_n", 0.0)
        a["lantern"] = -chain + pose.get("swing", 0.0)
        rig.pose(frame, a, {"core": (0.0, pose.get("bob", 0.0))}, root=(pose.get("dx", 0.0), 0.0),
                 lean=pose.get("lean", 0.0))
        danger = pose.get("danger", False)
        color = DANGER if danger else SENTINEL_COLORS["flame"]
        K.key_emission(refs["flame_mat"], frame, color, pose.get("flame", 1.0))
        K.key_emission(refs["eye_mat"], frame, DANGER if danger else SENTINEL_COLORS["eyes"], 1.0)
        light = refs["light"].data
        light.color = K.hex_lin(color)[:3]
        light.energy = 6.0 * pose.get("flame", 1.0)
        light.keyframe_insert("color", frame=frame)
        light.keyframe_insert("energy", frame=frame)
    return fn


def sentinel_animations():
    anims = {}
    px = 1.0 / 32.0
    idle = []
    for i in range(4):
        s = math.sin(i / 4 * 2 * math.pi)
        idle.append({"bob": s * 2 * px, "swing": -s * 6, "flame": 1.0 + 0.15 * s, "a": {
            "chest": -3, "helm": 2, "sh_n": 28, "el_n": 40, "sh_f": -8, "el_f": 30,
            "tunic1": 2 * s, "tunic2": -4 * s}})
    anims["idle"] = dict(poses=idle, fps=6, loop=True)

    walk = []
    for i in range(6):
        s = math.sin(i / 6 * 2 * math.pi)
        c = math.cos(i / 6 * 2 * math.pi)
        walk.append({"bob": c * 2 * px, "swing": -10 - 8 * s, "lean": -6, "flame": 1.0 + 0.1 * c, "a": {
            "chest": -6, "helm": 4, "sh_n": 30 + 6 * s, "el_n": 38, "sh_f": -14 - 8 * s, "el_f": 30,
            "tunic1": -10 + 3 * s, "tunic2": -16 - 8 * c}})
    anims["walk"] = dict(poses=walk, fps=10, loop=True)

    # Attack: anticipación con acento rojo-tinta (§4), barrido con el farol y recuperación.
    anims["attack"] = dict(fps=10, loop=False, durations=[0.12, 0.14, 0.06, 0.10, 0.12, 0.14], poses=[
        {"danger": True, "flame": 1.4, "swing": 10, "lean": 6, "a": {
            "chest": 10, "helm": -4, "sh_n": -60, "el_n": 30, "sh_f": 30, "el_f": 40, "tunic1": 6, "tunic2": 6}},
        {"danger": True, "flame": 1.8, "swing": 20, "lean": 8, "a": {
            "chest": 14, "helm": -6, "sh_n": -95, "el_n": 20, "sh_f": 40, "el_f": 50, "tunic1": 8, "tunic2": 8}},
        {"flame": 2.0, "swing": -40, "lean": -8, "dx": 0.08, "a": {
            "chest": -16, "helm": 6, "sh_n": 70, "el_n": 10, "sh_f": -30, "el_f": 30, "tunic1": -10, "tunic2": -14}},
        {"flame": 1.6, "swing": -60, "lean": -10, "dx": 0.10, "a": {
            "chest": -18, "helm": 8, "sh_n": 100, "el_n": 6, "sh_f": -40, "el_f": 30, "tunic1": -12, "tunic2": -18}},
        {"flame": 1.2, "swing": -20, "lean": -4, "a": {
            "chest": -8, "helm": 4, "sh_n": 60, "el_n": 30, "sh_f": -20, "el_f": 30, "tunic1": -4, "tunic2": -6}},
        {"flame": 1.0, "swing": 4, "a": {
            "chest": -3, "helm": 2, "sh_n": 32, "el_n": 40, "sh_f": -8, "el_f": 30, "tunic1": 2, "tunic2": 2}},
    ])
    return anims


def generate_sentinel(args):
    scene = K.reset_scene()
    K.character_lighting(scene)
    rig, refs = build_sentinel()
    timeline = K.Timeline(scene)
    pose_fn = sentinel_pose_fn(rig, refs)
    specs = sentinel_animations()
    for name in ("idle", "walk", "attack"):
        spec = specs[name]
        anim = timeline.add(name, spec["poses"], pose_fn, fps=spec["fps"], loop=spec["loop"],
                            durations=spec.get("durations"))
        spec["frames"] = anim["frames"]

    # Estela espectral del farol en el frame del barrido (sin dorado: los enemigos no lo usan).
    smear_mat = K.flat_emissive("SN_smear", "#9C86C9")
    frames = specs["attack"]["frames"]
    all_frames = [f for spec in specs.values() for f in spec["frames"]] + [1]
    obj = smear_arc("smear_attack", scene, refs, frames[1], frames[2], sweep=100.0, mat=smear_mat)
    show_only_on(obj, [frames[2]], all_frames)

    K.save_blend(os.path.join(K.SOURCE_DIR, "enm", "archivesentinel.blend"))
    if not args.no_render:
        only = set(args.anims.split(",")) if args.anims else None
        K.render_timeline(R, scene, timeline, "enm_archivesentinel", (128, 128), OUT_SENTINEL, only=only)


# ==================================================================================================
#  LIBRO MALDITO (tomo flotante encadenado; al purificarse se abre en un estallido dorado)
# ==================================================================================================

TOME_CELL = (96, 96)
TOME_CENTER_Z = TOME_CELL[1] / 32.0 / 2.0 - 0.25  # centro vertical de la celda (1,25 u)
TOME_W, TOME_H, TOME_T = 0.72, 0.92, 0.22


def build_tome():
    leather = K.toon_material("TM_leather", "#4B1E3A")
    leather_in = K.toon_material("TM_leather_in", "#2E1424", rim=0.0)
    iron = K.toon_material("TM_iron", "#5A5868", rim=0.7)
    pages_mat = K.toon_material("TM_pages", "#E9DFC6", emission_hex="#C79BFF", emission=0.35, rim=0.0)
    sigil = K.flat_emissive("TM_sigil", "#C79BFF")
    mote_mat = K.flat_emissive("TM_mote", "#A86BEB")
    gold_glow = K.flat_emissive("TM_gold", "#E8C468", 1.0)
    ray_mat = K.flat_emissive("TM_ray", "#F5E6B0", 1.0)

    root = K.empty("TOME_ROOT", location=(0, 0, TOME_CENTER_Z))
    book = K.empty("book", root)  # gira en Z para el 3/4 y se abre por el lomo
    hinge_x = -TOME_W / 2.0

    # Bloque de páginas + tapa trasera + lomo (fijos); tapa delantera con bisagra en el lomo.
    K.box("pages", (TOME_W - 0.05, TOME_T - 0.06, TOME_H - 0.06), (0.0, 0.0, 0.0), pages_mat, book)
    K.box("cover_back", (TOME_W, 0.035, TOME_H), (0.0, TOME_T / 2.0, 0.0), leather, book)
    K.box("spine", (0.07, TOME_T + 0.03, TOME_H + 0.02), (hinge_x, 0.0, 0.0), leather, book)
    hinge = K.empty("front_hinge", book, (hinge_x, -TOME_T / 2.0, 0.0))
    K.box("cover_front", (TOME_W, 0.035, TOME_H), (TOME_W / 2.0, 0.0, 0.0), leather, hinge)
    K.box("cover_front_in", (TOME_W - 0.06, 0.01, TOME_H - 0.06), (TOME_W / 2.0, 0.022, 0.0), leather_in, hinge)
    for cx in (0.05, TOME_W - 0.05):
        for cz in (-TOME_H / 2.0 + 0.05, TOME_H / 2.0 - 0.05):
            K.box(f"corner_{cx:.2f}_{cz:.2f}", (0.11, 0.05, 0.11), (cx, -0.01, cz), iron, hinge)
    K.cylinder("sigil_ring", 0.15, 0.15, 0.02, -0.02, iron, None, segments=12)
    ring = bpy.data.objects["sigil_ring"]
    ring.parent = hinge
    ring.rotation_euler = (math.radians(90), 0, 0)
    ring.location = (TOME_W / 2.0, -0.03, 0.02)
    sig = K.sphere("sigil", 0.09, (0, 0, 0), sigil, hinge, scale=(1.0, 0.4, 1.0), segments=10, rings=6)
    sig.location = (TOME_W / 2.0, -0.05, 0.02)

    # Páginas sueltas que se despliegan en abanico al abrirse.
    fan = []
    for i in range(4):
        piv = K.empty(f"page_pivot_{i}", book, (hinge_x + 0.02, -TOME_T / 2.0 + 0.04 + i * 0.03, 0.0))
        K.box(f"page_{i}", (TOME_W - 0.08, 0.008, TOME_H - 0.1), ((TOME_W - 0.08) / 2.0, 0, 0), pages_mat, piv)
        fan.append(piv)

    # Cadenas cruzadas sobre la tapa (eslabones alternos) y un extremo colgante.
    chains = []
    for sign in (1, -1):
        group = K.empty(f"chain_diag_{sign:+d}", book, (0, -TOME_T / 2.0 - 0.06, 0))
        group.rotation_euler = (0, math.radians(-sign * 52), 0)
        for i in range(-7, 8):
            size = (0.09, 0.03, 0.045) if i % 2 == 0 else (0.07, 0.05, 0.03)
            K.box(f"link_{sign:+d}_{i}", size, (i * 0.08, 0, 0), iron, group)
        chains.append(group)
    hang = K.empty("chain_hang", book, (TOME_W / 2.0 - 0.1, -TOME_T / 2.0 - 0.05, -TOME_H / 2.0 + 0.05))
    for i in range(5):
        size = (0.045, 0.03, 0.08) if i % 2 == 0 else (0.03, 0.05, 0.07)
        K.box(f"hang_link_{i}", size, (0, 0, -0.06 - i * 0.075), iron, hang)
    chains.append(hang)

    # Motas de tinta que orbitan el libro corrompido.
    motes = []
    for i in range(3):
        m = K.sphere(f"mote_{i}", 0.045, (0, 0, 0), mote_mat, root, segments=6, rings=4)
        motes.append(m)

    # Rayos del estallido de purificación.
    rays = K.empty("rays", root, (0, -0.4, 0))
    ray_objs = []
    for i in range(10):
        ang = i / 10 * 2 * math.pi + 0.2
        long = 1.25 if i % 2 == 0 else 0.95
        d = Vector((math.sin(ang), math.cos(ang)))
        n = Vector((-d.y, d.x))
        poly = [d * 0.45 + n * 0.05, d * long, d * 0.45 - n * 0.05]
        ray_objs.append(K.prism_xz(f"ray_{i}", [(p.x, p.y) for p in poly], -0.01, 0.01, ray_mat, rays))
    halo = K.sphere("halo", 0.38, (0, 0.15, 0), gold_glow, root, scale=(1.0, 0.1, 1.0), segments=16, rings=8)

    light = K.add_point(bpy.context.scene, "tome_light", (0, -0.8, 0), 0.0, "#C79BFF", 0.1)
    light.parent = root
    return {"root": root, "book": book, "hinge": hinge, "fan": fan, "chains": chains, "motes": motes,
            "rays": ray_objs, "halo": halo, "light": light, "sigil": sigil, "pages": pages_mat,
            "mote_mat": mote_mat}


def key_obj(obj, frame, loc=None, rot=None, scale=None, visible=None):
    if loc is not None:
        obj.location = loc
        obj.keyframe_insert("location", frame=frame)
    if rot is not None:
        obj.rotation_euler = tuple(math.radians(v) for v in rot)
        obj.keyframe_insert("rotation_euler", frame=frame)
    if scale is not None:
        obj.scale = scale
        obj.keyframe_insert("scale", frame=frame)
    if visible is not None:
        # Ocultar un empty no oculta a sus hijos: se aplica a toda la jerarquía.
        for target in [obj] + list(obj.children_recursive):
            target.hide_render = not visible
            target.hide_viewport = not visible
            target.keyframe_insert("hide_render", frame=frame)
            target.keyframe_insert("hide_viewport", frame=frame)


def tome_frame(t, frame, state):
    """state: dict con open (0–1), bob, tilt, glow_color, glow, chain_break (0–1), rays (0–1), motes."""
    px = 1.0 / 32.0
    opened = state.get("open", 0.0)
    key_obj(t["root"], frame, loc=(0.0 + 0.36 * opened, 0, TOME_CENTER_Z + state.get("bob", 0.0) * px))
    key_obj(t["book"], frame, rot=(state.get("tilt_x", 0.0), state.get("tilt_y", 0.0), 22.0 * (1.0 - opened)))
    key_obj(t["hinge"], frame, rot=(0, 0, -158.0 * opened))
    for i, piv in enumerate(t["fan"]):
        key_obj(piv, frame, rot=(0, 0, -(150.0 - i * 26.0) * opened * state.get("fan", 1.0)))
    brk = state.get("chain_break", 0.0)
    for i, chain in enumerate(t["chains"]):
        base = chain.get("rest_loc")
        if base is None:
            chain["rest_loc"] = tuple(chain.location)
            chain["rest_rot"] = tuple(chain.rotation_euler)
            base = chain["rest_loc"]
        direction = Vector(((-1, 1, 0.3)[i], -0.3, (0.8, 0.8, -1.2)[i]))
        loc = Vector(base) + direction * brk * 0.9
        rest_rot = [math.degrees(v) for v in chain["rest_rot"]]
        key_obj(chain, frame, loc=tuple(loc), rot=(rest_rot[0], rest_rot[1] + brk * (-40, 40, 25)[i], rest_rot[2]),
                visible=brk < 0.99)
    for i, mote in enumerate(t["motes"]):
        ang = state.get("mote_phase", 0.0) + i * 2 * math.pi / 3
        visible = state.get("motes", True)
        key_obj(mote, frame, loc=(math.cos(ang) * 0.55, -0.3 * math.sin(ang), math.sin(ang * 1.0 + i) * 0.35),
                visible=visible)
    rays = state.get("rays", 0.0)
    for i, ray in enumerate(t["rays"]):
        key_obj(ray, frame, scale=(0.6 + rays, 1, 0.6 + rays), visible=rays > 0.0 and (i % 2 == 0 or rays > 0.5))
    halo = state.get("halo", 0.0)
    key_obj(t["halo"], frame, scale=(max(0.01, halo), 1, max(0.01, halo)), visible=halo > 0.0)
    K.key_emission(t["sigil"], frame, state.get("glow_color", "#C79BFF"), state.get("glow", 1.0))
    K.key_emission(t["pages"], frame, state.get("glow_color", "#C79BFF"), state.get("pages", 0.35))
    light = t["light"].data
    light.color = K.hex_lin(state.get("glow_color", "#C79BFF"))[:3]
    light.energy = state.get("light", 3.0)
    light.keyframe_insert("color", frame=frame)
    light.keyframe_insert("energy", frame=frame)


def generate_tome(args):
    scene = K.reset_scene()
    K.character_lighting(scene)
    t = build_tome()
    timeline = K.Timeline(scene)
    purple, gold = "#C79BFF", K.PALETTE["gold"]

    idle = []
    for i in range(6):
        s = math.sin(i / 6 * 2 * math.pi)
        idle.append({"bob": 3 * s, "tilt_y": 4 * math.cos(i / 6 * 2 * math.pi), "glow": 0.9 + 0.3 * s,
                     "pages": 0.3 + 0.15 * s, "mote_phase": i / 6 * 2 * math.pi, "light": 3.0 + s})
    purified = [
        {"bob": 0, "tilt_y": -6, "glow_color": "#FFF2C8", "glow": 2.5, "pages": 1.0, "chain_break": 0.0,
         "motes": False, "light": 8.0, "halo": 0.7},
        {"bob": 2, "tilt_y": 5, "open": 0.35, "glow_color": gold, "glow": 2.0, "pages": 1.0, "chain_break": 0.35,
         "motes": False, "rays": 0.2, "light": 10.0, "halo": 1.0},
        {"bob": 4, "open": 0.8, "glow_color": gold, "glow": 1.8, "pages": 0.9, "chain_break": 0.75, "motes": False,
         "rays": 0.8, "light": 9.0, "halo": 1.3, "fan": 0.8},
        {"bob": 4, "open": 1.0, "glow_color": gold, "glow": 1.4, "pages": 0.75, "chain_break": 1.0, "motes": False,
         "rays": 0.45, "light": 6.0, "halo": 0.9},
        {"bob": 3, "open": 1.0, "glow_color": gold, "glow": 1.2, "pages": 0.6, "chain_break": 1.0, "motes": False,
         "light": 4.0, "halo": 0.6},
        {"bob": 2, "open": 1.0, "glow_color": gold, "glow": 1.0, "pages": 0.55, "chain_break": 1.0, "motes": False,
         "light": 3.5},
    ]
    timeline.add("idle_float", idle, lambda f, i, s: tome_frame(t, f, s), fps=8, loop=True)
    timeline.add("purified", purified, lambda f, i, s: tome_frame(t, f, s), fps=10, loop=False,
                 durations=[0.08, 0.08, 0.10, 0.10, 0.12, 0.20])

    K.save_blend(os.path.join(K.SOURCE_DIR, "prp", "cursedtome.blend"))
    if not args.no_render:
        only = set(args.anims.split(",")) if args.anims else None
        K.render_timeline(R, scene, timeline, "prp_cursedtome", TOME_CELL, OUT_TOME, only=only)


# ==================================================================================================
#  UTILIDADES COMPARTIDAS POR LOS ASSETS NUEVOS (sello, monstruos, NPCs, ítems, jefe, props)
# ==================================================================================================

OUT_SEAL = os.path.join(K.ART_DIR, "Sprites", "Props", "MemorySeal")
OUT_CLOCK_ENEMIES = os.path.join(K.ART_DIR, "Sprites", "Enemies", "ClockworkScriptorium")
OUT_NPC = os.path.join(K.ART_DIR, "Sprites", "Characters", "NPC")
OUT_ITEMS = os.path.join(K.ART_DIR, "Sprites", "Props", "Items")
OUT_BOSS = os.path.join(K.ART_DIR, "Sprites", "Bosses", "MemoryDevourer")
OUT_CLOCK_ENV = os.path.join(K.ART_DIR, "Sprites", "Environment", "ClockworkScriptorium")
OUT_FX = os.path.join(K.ART_DIR, "Sprites", "FX")
OUT_CHECKPOINT = os.path.join(K.ART_DIR, "Sprites", "Props", "Checkpoint")

DEG = math.pi / 180.0
CENTER_PIVOT = {"pivot": [0.5, 0.5]}


def center_z(cell_h):
    """Altura (u) del centro de la celda sobre el origen: la cámara deja 8 px bajo los pies."""
    return cell_h / 32.0 / 2.0 - 0.25


def stroke(name, p0, p1, width, mat, parent=None, y=(-0.03, 0.03)):
    """Trazo recto de `width` u entre dos puntos del plano XZ (runas, nervios de alas, manecillas)."""
    p0, p1 = Vector(p0), Vector(p1)
    d = (p1 - p0).normalized()
    n = Vector((-d.y, d.x)) * (width / 2.0)
    pts = [p0 + n, p1 + n, p1 - n, p0 - n]
    return K.prism_xz(name, [(p.x, p.y) for p in pts], y[0], y[1], mat, parent)


def radial_box(name, size, radius, angle, mat, parent, y=0.0, tangent=False):
    """Caja colocada en un círculo del plano XZ, orientada en radial (o en tangente)."""
    obj = K.box(name, size, (0, 0, 0), mat, parent)
    obj.location = (math.cos(angle) * radius, y, math.sin(angle) * radius)
    rot = angle + (math.pi / 2.0 if tangent else 0.0)
    obj.rotation_euler = (0.0, -rot, 0.0)
    return obj


def legged_pose_fn(rig, pelvis, thigh, shin, sole, extra=None):
    """Como keeper_pose_fn pero genérico: apoya el pie más bajo en el suelo y deja el resto al rig."""
    rest = thigh + shin + sole

    def drop(h, k):
        return thigh * math.cos(math.radians(h)) + shin * math.cos(math.radians(h + k)) + sole

    def fn(frame, index, pose):
        a = dict(pose.get("a", {}))
        for side in ("n", "f"):
            a.setdefault(f"hip_{side}", 0.0)
            a.setdefault(f"knee_{side}", 0.0)
            if f"ank_{side}" not in a:
                a[f"ank_{side}"] = -(a[f"hip_{side}"] + a[f"knee_{side}"])
        offsets = dict(pose.get("off", {}))
        dz = pose.get("dz", 0.0)
        if pose.get("ground", True):
            dz += max(drop(a["hip_n"], a["knee_n"]), drop(a["hip_f"], a["knee_f"])) - rest
        offsets[pelvis] = (pose.get("dx", 0.0), dz)
        rig.pose(frame, a, offsets, root=pose.get("root", (0.0, 0.0)), lean=pose.get("lean", 0.0))
        if extra is not None:
            extra(frame, index, pose, a)
    return fn


def float_pose_fn(rig, core, extra=None):
    """Personajes que flotan: `bob` sube y baja el núcleo, `dx` lo desplaza."""
    def fn(frame, index, pose):
        a = dict(pose.get("a", {}))
        offsets = dict(pose.get("off", {}))
        offsets[core] = (pose.get("dx", 0.0), pose.get("bob", 0.0))
        if extra is not None:
            extra(frame, index, pose, a)
        rig.pose(frame, a, offsets, root=pose.get("root", (0.0, 0.0)), lean=pose.get("lean", 0.0))
    return fn


def prop_pose_fn(fn_state):
    """Props sin rig: cada pose es un diccionario de estado que interpreta fn_state(frame, estado)."""
    return lambda frame, index, state: fn_state(frame, state)


def run_asset(args, asset, blend_name, cell, out_dir, build, anims, extra_meta=None, after=None):
    """Patrón común: escena vacía → modelo → animaciones en la línea de tiempo → .blend → render."""
    scene = K.reset_scene()
    K.character_lighting(scene)
    ctx = build(scene)
    timeline = K.Timeline(scene)
    specs = anims(ctx)
    for name, spec in specs:
        anim = timeline.add(name, spec["poses"], ctx["pose_fn"], fps=spec["fps"], loop=spec["loop"],
                            durations=spec.get("durations"))
        spec["frames"] = anim["frames"]
    if after is not None:
        all_frames = [f for _, spec in specs for f in spec["frames"]] + [1]
        after(scene, ctx, dict(specs), all_frames)
    K.save_blend(os.path.join(K.SOURCE_DIR, blend_name))
    if args.no_render:
        return
    only = set(args.anims.split(",")) if args.anims else None
    for anim in timeline.anims:
        if only and anim["name"] not in only:
            continue
        extra = {"loop": anim["loop"]}
        if anim["durations"]:
            extra["durations"] = [round(d, 4) for d in anim["durations"]]
        if extra_meta:
            extra.update(extra_meta)
        R.render_sheet(scene, asset, anim["name"], cell[0], cell[1], anim["frames"], out_dir, anim["fps"],
                       normals=True, outline=True, extra_meta=extra)


# ==================================================================================================
#  BARRERA DEL SELLO DE MEMORIA (runas góticas que se disuelven con Memory Resonance)
# ==================================================================================================

SEAL_CELL = (128, 224)
RUNE_SHAPES = [
    [((-0.15, 0.28), (-0.15, -0.28)), ((-0.15, 0.10), (0.17, 0.28)), ((-0.15, -0.05), (0.17, 0.12))],
    [((0.0, 0.30), (0.0, -0.30)), ((-0.18, 0.14), (0.18, -0.06)), ((-0.18, -0.06), (0.18, 0.14))],
    [((-0.16, 0.28), (0.16, -0.28)), ((0.16, 0.28), (-0.16, -0.28)), ((-0.22, 0.0), (0.22, 0.0))],
    [((-0.14, -0.28), (-0.14, 0.28)), ((-0.14, 0.28), (0.16, 0.06)), ((0.16, 0.06), (-0.14, -0.10)),
     ((-0.14, -0.10), (0.18, -0.28))],
]


def build_seal(scene):
    iron = K.toon_material("MS_iron", "#4E4C5E", rim=0.7)
    stone = K.toon_material("MS_stone", "#5F5A6E", rim=0.5)
    pane = K.toon_material("MS_pane", "#231E46", emission_hex="#4656C0", emission=0.45, rim=0.5)
    rune_mat = K.flat_emissive("MS_rune", "#A8D0FF")
    root = K.empty("SEAL_ROOT")

    shards = []
    for row in range(6):
        for col, x in enumerate((-0.22, 0.22)):
            z = 0.55 + row * 1.0
            shard = K.box(f"shard_{row}_{col}", (0.42, 0.05, 0.96), (0, 0, 0), pane, root, bevel=0.02)
            shard.location = (x, 0.0, z)
            shards.append((shard, Vector((x, 0.0, z))))

    for side in (-1, 1):
        x = side * 0.56
        K.box(f"post_{side:+d}", (0.14, 0.22, 6.1), (x, 0.05, 3.05), iron, root)
        K.box(f"post_base_{side:+d}", (0.28, 0.32, 0.30), (x, 0.05, 0.15), stone, root)
        K.prism_xz(f"finial_{side:+d}", [(x - 0.11, 6.1), (x + 0.11, 6.1), (x, 6.62)], -0.06, 0.16, iron, root)
    K.box("lintel", (1.3, 0.2, 0.14), (0, 0.05, 6.12), iron, root)
    K.prism_xz("lintel_arch", [(-0.5, 6.05), (0.5, 6.05), (0.0, 6.45)], -0.04, 0.12, iron, root)

    runes = []
    for i, z in enumerate((0.9, 2.0, 4.2, 5.3)):
        rune = K.empty(f"rune_{i}", root, (0, -0.06, z))
        for j, (p0, p1) in enumerate(RUNE_SHAPES[i % len(RUNE_SHAPES)]):
            stroke(f"rune_{i}_{j}", p0, p1, 0.075, rune_mat, rune, y=(-0.02, 0.02))
        runes.append((rune, z))

    ring = K.empty("sigil_ring", root, (0, -0.07, 3.1))
    for k in range(16):
        radial_box(f"ring_seg_{k}", (0.15, 0.03, 0.05), 0.40, k / 16 * 2 * math.pi, rune_mat, ring, tangent=True)
    for k in range(6):  # hexagrama interior
        a0 = (k / 6.0) * 2 * math.pi + math.pi / 2
        a1 = a0 + 2 * (2 * math.pi / 6.0)
        stroke(f"hex_{k}", (math.cos(a0) * 0.3, math.sin(a0) * 0.3), (math.cos(a1) * 0.3, math.sin(a1) * 0.3),
               0.04, rune_mat, ring, y=(-0.015, 0.015))

    light = K.add_point(scene, "seal_light", (0, -0.9, 3.1), 18.0, "#A8D0FF", 0.3)
    light.parent = root

    ctx = {"shards": shards, "runes": runes, "ring": ring, "rune_mat": rune_mat, "pane": pane, "light": light}

    def state(frame, s):
        t = s.get("t", 0.0)
        ph = s.get("phase", 0.0)
        color = "#A8D0FF" if t <= 0.0 else "#E8C468"
        K.key_emission(rune_mat, frame, color, s.get("glow", 1.0) * (1.0 + t))
        K.key_emission(pane, frame, "#4656C0" if t <= 0.0 else "#E8C468", 0.45 + t * 0.9)
        for i, (rune, z) in enumerate(runes):
            bob = math.sin(ph + i * 1.7) / 32.0
            sc = 1.0 + t * 0.6
            key_obj(rune, frame, loc=(0, -0.06, z + bob + t * 0.8 * (1 + i * 0.25)), scale=(sc, sc, sc),
                    visible=t < 0.85)
        rs = 1.0 + t * 0.9
        key_obj(ring, frame, rot=(0, s.get("ring", 0.0), 0), scale=(rs, rs, rs), visible=t < 0.85)
        for k, (shard, base) in enumerate(shards):
            out = math.copysign(0.6 + (k % 3) * 0.35, base.x)
            up = 0.4 + (k % 4) * 0.35
            sc = max(0.05, 1.0 - t)
            key_obj(shard, frame, loc=(base.x + out * t * 1.4, 0.0, base.z + up * t * 1.6),
                    rot=(0, (1 if k % 2 else -1) * t * 70.0, 0), scale=(sc, 1.0, sc), visible=t < 0.95)
        light.data.energy = 18.0 * s.get("glow", 1.0) * (1.0 + t * 2.0) * (0.2 if t >= 1.0 else 1.0)
        light.data.color = K.hex_lin(color)[:3]
        light.data.keyframe_insert("energy", frame=frame)
        light.data.keyframe_insert("color", frame=frame)

    ctx["pose_fn"] = prop_pose_fn(state)
    return ctx


def seal_anims(_ctx):
    idle = []
    for i in range(6):
        s = math.sin(i / 6 * 2 * math.pi)
        idle.append({"phase": i / 6 * 2 * math.pi, "glow": 1.0 + 0.35 * s, "ring": i * 15.0})
    dissolve = [{"t": t, "ring": 90.0 + t * 120.0, "glow": 1.4} for t in (0.12, 0.3, 0.5, 0.7, 0.9, 1.0)]
    return [("idle", dict(poses=idle, fps=8, loop=True)),
            ("dissolve", dict(poses=dissolve, fps=10, loop=False, durations=[0.08, 0.08, 0.10, 0.10, 0.12, 0.20]))]


def generate_seal(args):
    run_asset(args, "prp_memoryseal", "prp/memoryseal.blend", SEAL_CELL, OUT_SEAL, build_seal, seal_anims)


# ==================================================================================================
#  SPECTER LIBRARIAN (espectro flotante con un libro abierto; dispara tinta)
# ==================================================================================================

def build_specter(scene):
    robe = K.toon_material("SL_robe", "#3A3560", rim=0.85)
    robe_far = K.toon_material("SL_robe_far", "#3A3560", shade=0.7, rim=0.5)
    inner = K.toon_material("SL_inner", "#0D0A14", rim=0.0)
    skin = K.toon_material("SL_hand", "#AFC0D8", emission_hex="#8FE3D0", emission=0.15, rim=0.6)
    eyes = K.flat_emissive("SL_eyes", "#8FF0DC")
    pages = K.toon_material("SL_pages", "#D9E8DA", emission_hex="#9CF0C8", emission=0.35, rim=0.0)
    cover = K.toon_material("SL_cover", "#2B4A48", rim=0.5)
    orb_mat = K.flat_emissive("SL_orb", "#6A2E9A")

    root = K.empty("SPECTER_ROOT")
    rig = K.CutoutRig(root)
    core = rig.joint("core", root, (0, 0, 1.45))
    chest = rig.joint("chest", core, (0, 0, 0))
    head = rig.joint("head", chest, (0.04, 0, 0.64))
    hem1 = rig.joint("hem1", core, (0, 0, -0.10))
    hem2 = rig.joint("hem2", hem1, (0, 0, -0.55))

    K.prism_xz("robe_torso", K.soft_outline([(0.22, 0.64), (-0.24, 0.64), (-0.32, 0.30), (-0.36, -0.12), (0.34, -0.12),
                                              (0.30, 0.30)], sharp=(3, 4)), -0.26, 0.26, robe, chest)
    K.prism_xz("robe_mid", K.soft_outline([(0.34, 0.02), (-0.36, 0.02), (-0.42, -0.30), (-0.44, -0.58), (0.40, -0.58),
                                            (0.38, -0.30)], sharp=(0, 1, 3, 4)), -0.28, 0.28, robe, hem1)
    K.prism_xz("robe_hem", K.soft_outline([(0.40, 0.03), (-0.44, 0.03), (-0.52, -0.30), (-0.40, -0.62), (-0.30, -0.36),
                                            (-0.18, -0.74), (-0.06, -0.40), (0.06, -0.68), (0.18, -0.34), (0.30, -0.58),
                                            (0.46, -0.22)], sharp=(0, 1, 3, 5, 7, 9)), -0.29, 0.29, robe, hem2)
    K.box("hem_void", (0.6, 0.5, 0.08), (0, 0, -0.42), inner, hem2)

    K.sphere("hood", 0.27, (-0.02, 0, 0.14), robe, head, scale=(1.0, 0.95, 1.15))
    K.prism_xz("hood_tip", K.soft_outline([(-0.10, 0.38), (-0.38, 0.30), (-0.52, 0.0), (-0.20, 0.12)], sharp=(2,)),
               -0.12, 0.12, robe, head)
    K.sphere("face_void", 0.17, (0.16, 0, 0.10), inner, head, scale=(0.6, 1.0, 1.1))
    K.box("eye_n", (0.05, 0.04, 0.045), (0.27, -0.08, 0.15), eyes, head)
    K.box("eye_f", (0.05, 0.04, 0.045), (0.27, 0.06, 0.15), eyes, head)

    # Rediseño (v2): cuello alto de erudito, runas que brillan en el borde de la túnica, cinturón de
    # cuerda con llave y librito colgando, y una bruma espectral que sale de la capucha.
    rune = K.flat_emissive("SL_rune", "#8FF0DC")
    brass = K.toon_material("SL_brass", "#A88A4C", rim=0.4)
    mist = K.toon_material("SL_mist", "#B8F4E4", emission_hex="#8FF0DC", emission=0.6, rim=0.2)
    K.prism_xz("collar", [(0.10, 0.50), (0.22, 0.60), (0.16, 0.78), (0.0, 0.70), (-0.18, 0.80), (-0.28, 0.62),
                          (-0.20, 0.50)], -0.27, 0.27, robe, chest)
    K.box("rope_belt", (0.62, 0.56, 0.05), (0.0, 0, 0.02), brass, chest, taper=(0.95, 1.0))
    K.box("belt_cord", (0.025, 0.025, 0.34), (0.20, -0.29, -0.16), brass, chest)
    K.box("belt_key", (0.05, 0.03, 0.12), (0.20, -0.30, -0.36), brass, chest)
    K.box("belt_tome", (0.14, 0.05, 0.18), (0.06, -0.31, -0.20), cover, chest)
    K.box("belt_tome_pages", (0.11, 0.055, 0.15), (0.075, -0.31, -0.20), pages, chest)
    for k in range(4):
        K.box(f"rune_front_{k}", (0.04, 0.02, 0.07), (0.30 - k * 0.015, -0.29, 0.40 - k * 0.16), rune, chest)
    K.prism_xz("hem_runes", [(0.40, -0.06), (-0.44, -0.06), (-0.44, -0.10), (0.40, -0.10)], -0.295, 0.295, rune, hem2)
    K.prism_xz("hood_mist", [(0.20, 0.02), (0.30, -0.04), (0.26, -0.20), (0.20, -0.10), (0.14, -0.26), (0.10, -0.06)],
               -0.10, 0.10, mist, head)

    def arm(side, y, mat):
        sh = rig.joint(f"sh_{side}", chest, (0.04, y, 0.50))
        el = rig.joint(f"el_{side}", sh, (0, 0, -0.34))
        hand = rig.joint(f"hand_{side}", el, (0, 0, -0.32))
        K.lathe(f"sleeve_u_{side}", [(0.02, 0.08), (-0.12, 0.085), (-0.26, 0.09), (-0.34, 0.10)], mat, sh)
        K.lathe(f"sleeve_l_{side}", [(0.0, 0.09), (-0.10, 0.10), (-0.20, 0.13), (-0.28, 0.17), (-0.31, 0.18)], mat, el,
                offset_x=[0.0, -0.01, -0.03, -0.05, -0.06])
        K.sphere(f"hand_{side}", 0.065, (0, 0, -0.04), skin, hand, segments=8, rings=6)
        return hand

    hand_n = arm("n", -0.29, robe)
    hand_f = arm("f", 0.29, robe_far)

    book = rig.joint("book", hand_n, (0.06, -0.06, -0.06))
    K.box("book_cover", (0.62, 0.03, 0.40), (0.0, 0.03, 0.0), cover, book)
    K.box("page_l", (0.28, 0.03, 0.36), (-0.15, 0.0, 0.02), pages, book)
    K.box("page_r", (0.28, 0.03, 0.36), (0.15, 0.0, 0.02), pages, book)
    for i in range(3):
        K.box(f"ink_line_l{i}", (0.20, 0.01, 0.02), (-0.15, -0.02, 0.10 - i * 0.08), inner, book)
        K.box(f"ink_line_r{i}", (0.20, 0.01, 0.02), (0.15, -0.02, 0.10 - i * 0.08), inner, book)

    orb = K.sphere("ink_orb", 0.16, (0, 0, 0), orb_mat, None, segments=10, rings=8)
    orb.parent = hand_f
    orb.location = (0.05, 0, -0.12)
    light = K.add_point(scene, "specter_light", (0.2, -0.6, 2.1), 5.0, "#8FF0DC", 0.1)
    light.parent = root

    def extra(frame, _i, pose, a):
        a["book"] = -(a.get("chest", 0.0) + a.get("sh_n", 0.0) + a.get("el_n", 0.0)) + pose.get("book_tilt", 0.0)
        danger = pose.get("danger", False)
        K.key_emission(orb_mat, frame, K.PALETTE["danger"] if danger else "#6A2E9A", 1.6 if danger else 1.0)
        K.key_emission(eyes, frame, K.PALETTE["danger"] if danger else "#8FF0DC", 1.0)
        sc = pose.get("orb", 0.0)
        key_obj(orb, frame, scale=(max(sc, 0.01),) * 3, visible=sc > 0.0)

    ctx = {"rig": rig, "pose_fn": float_pose_fn(rig, "core", extra)}
    return ctx


def specter_anims(_ctx):
    px = 1.0 / 32.0
    idle = []
    for i in range(6):
        s = math.sin(i / 6 * 2 * math.pi)
        c = math.cos(i / 6 * 2 * math.pi)
        idle.append({"bob": 3 * px * s, "book_tilt": 4 * c, "a": {
            "chest": -6 + 2 * s, "head": 6 + 3 * c, "sh_n": 38 + 3 * s, "el_n": 52, "sh_f": -12 + 4 * c, "el_f": 28,
            "hem1": 4 * s, "hem2": -7 * s}})
    attack = [
        {"danger": True, "orb": 0.6, "lean": 4, "a": {"chest": 4, "head": 2, "sh_n": 30, "el_n": 52,
                                                      "sh_f": -115, "el_f": 22, "hem1": 6, "hem2": 4}},
        {"danger": True, "orb": 1.0, "lean": 8, "bob": 2 * px, "a": {"chest": 8, "head": -2, "sh_n": 26, "el_n": 50,
                                                                    "sh_f": -150, "el_f": 18, "hem1": 8, "hem2": 6}},
        {"orb": 1.15, "lean": -8, "dx": 0.08, "a": {"chest": -16, "head": 10, "sh_n": 34, "el_n": 46,
                                                    "sh_f": 88, "el_f": 0, "hem1": -10, "hem2": -12}},
        {"orb": 0.0, "lean": -6, "dx": 0.06, "a": {"chest": -12, "head": 8, "sh_n": 36, "el_n": 50,
                                                   "sh_f": 70, "el_f": 10, "hem1": -8, "hem2": -10}},
        {"orb": 0.0, "a": {"chest": -6, "head": 6, "sh_n": 38, "el_n": 52, "sh_f": -10, "el_f": 26,
                           "hem1": -2, "hem2": -3}},
    ]
    return [("idle", dict(poses=idle, fps=8, loop=True)),
            ("attack", dict(poses=attack, fps=10, loop=False, durations=[0.14, 0.14, 0.08, 0.10, 0.14]))]


def generate_specter(args):
    run_asset(args, "enm_spectrallibrarian", "enm/spectrallibrarian.blend", (128, 128), OUT_CLOCK_ENEMIES,
              build_specter, specter_anims)


# ==================================================================================================
#  GARGOYLE KNIGHT (gárgola de piedra con armadura: embiste y salta)
# ==================================================================================================

G_THIGH, G_SHIN, G_SOLE = 0.48, 0.46, 0.12
G_PELVIS = G_THIGH + G_SHIN + G_SOLE


def build_gargoyle(scene):
    def mats(far):
        shade = 0.7 if far else 1.0
        sfx = "_far" if far else ""
        return {
            "stone": K.toon_material("GK_stone" + sfx, "#8E8C98", shade=shade, rim=0.7),
            "dark": K.toon_material("GK_dark" + sfx, "#625F70", shade=shade, rim=0.5),
            "armor": K.toon_material("GK_armor" + sfx, "#6E6A86", shade=shade, rim=0.8),
        }

    near, far = mats(False), mats(True)
    eyes = K.flat_emissive("GK_eyes", "#C59BFF")
    root = K.empty("GARGOYLE_ROOT")
    rig = K.CutoutRig(root)
    pelvis = rig.joint("pelvis", root, (0, 0, G_PELVIS))
    chest = rig.joint("chest", pelvis, (0, 0, 0.05))
    head = rig.joint("head", chest, (0.20, 0, 0.82))

    K.box("faulds", (0.46, 0.58, 0.28), (0, 0, -0.08), near["armor"], pelvis, taper=(0.85, 0.9))
    K.lathe("belly", [(-0.02, 0.21), (0.10, 0.22), (0.22, 0.23), (0.34, 0.25)], near["stone"], chest,
            scale_xy=(0.92, 1.1), offset_x=[0.0, 0.015, 0.02, 0.01])
    K.box("cuirass", (0.54, 0.64, 0.52), (0.05, 0, 0.54), near["armor"], chest, taper=(1.15, 1.1), bevel=0.03)
    K.box("spine_ridge", (0.12, 0.20, 0.52), (-0.27, 0, 0.62), near["dark"], chest)
    for i in range(3):
        K.prism_xz(f"spike_{i}", [(-0.30, 0.42 + i * 0.16), (-0.30, 0.54 + i * 0.16), (-0.48, 0.50 + i * 0.16)],
                   -0.04, 0.04, near["dark"], chest)

    K.box("skull", (0.36, 0.30, 0.30), (0.08, 0, 0.12), near["stone"], head, taper=(0.8, 0.9), bevel=0.03)
    K.box("snout", (0.22, 0.22, 0.16), (0.30, 0, 0.05), near["stone"], head, taper=(0.7, 0.8))
    K.prism_xz("fangs", [(0.24, -0.03), (0.40, -0.03), (0.36, -0.12), (0.32, -0.05), (0.28, -0.12)],
               -0.08, 0.08, near["dark"], head)
    horn = [(-0.02, 0.24), (0.08, 0.27), (-0.16, 0.56), (-0.32, 0.62), (-0.12, 0.46)]
    K.prism_xz("horn_n", horn, -0.17, -0.10, near["dark"], head)
    K.prism_xz("horn_f", [(x - 0.04, z + 0.02) for x, z in horn], 0.10, 0.17, far["dark"], head)
    K.box("eye", (0.06, 0.04, 0.045), (0.24, -0.13, 0.17), eyes, head)

    # Rediseño (v2): melena de púas, ribetes de bronce, grietas que brillan en la piedra del pecho,
    # alas con membrana violeta oscuro (se distinguen de los huesos) y grilletes en las muñecas.
    bronze = K.toon_material("GK_bronze", "#8C6E3E", rim=0.4)
    membrane = K.toon_material("GK_membrane", "#4A3A62", rim=0.8)
    membrane_far = K.toon_material("GK_membrane_far", "#4A3A62", shade=0.7, rim=0.5)
    crack = K.flat_emissive("GK_crack", "#C59BFF")
    for k in range(4):
        K.prism_xz(f"mane_{k}", [(-0.06 - k * 0.07, 0.24 - k * 0.04), (0.0 - k * 0.07, 0.26 - k * 0.04),
                                 (-0.20 - k * 0.08, 0.36 - k * 0.06)], -0.12, 0.12, near["dark"], head)
    K.box("eye_glow", (0.10, 0.03, 0.03), (0.22, -0.135, 0.17), eyes, head)
    K.box("cuirass_rim", (0.60, 0.70, 0.05), (0.05, 0, 0.78), bronze, chest, taper=(1.0, 1.0))
    K.box("faulds_rim", (0.48, 0.60, 0.04), (0, 0, -0.21), bronze, pelvis)
    for k, (x, z, w) in enumerate(((0.08, 0.20, 0.22), (0.02, 0.10, 0.14), (0.12, 0.28, 0.10))):
        K.box(f"crack_{k}", (w, 0.02, 0.025), (x, -0.27, z), crack, chest)

    wing_outline = [(0.0, 0.0), (-0.10, 0.30), (-0.30, 0.86), (-0.62, 1.06), (-0.80, 0.72), (-0.70, 0.62),
                    (-0.84, 0.38), (-0.66, 0.30), (-0.72, 0.06), (-0.42, 0.02)]
    wings = {}
    for side, y, mset in (("n", 0.06, near), ("f", 0.30, far)):
        wing = rig.joint(f"wing_{side}", chest, (-0.22, y, 0.72))
        K.prism_xz(f"wing_{side}", wing_outline, -0.02, 0.02, membrane if side == "n" else membrane_far, wing)
        for j, tip in enumerate(((-0.62, 1.06), (-0.84, 0.38), (-0.72, 0.06))):
            stroke(f"wing_bone_{side}_{j}", (0.0, 0.05), tip, 0.05, mset["stone"], wing, y=(-0.035, 0.035))
        wings[side] = wing

    tail = rig.joint("tail", pelvis, (-0.24, 0, -0.05))
    K.prism_xz("tail", K.soft_outline([(0.0, 0.06), (0.0, -0.06), (-0.40, -0.30), (-0.70, -0.58), (-0.86, -0.50),
                                        (-0.78, -0.70), (-0.64, -0.62), (-0.36, -0.22)], sharp=(4, 5)),
               -0.05, 0.05, near["dark"], tail)

    def arm(side, y, m):
        sh = rig.joint(f"sh_{side}", chest, (0.05, y, 0.66))
        el = rig.joint(f"el_{side}", sh, (0, 0, -0.42))
        hand = rig.joint(f"hand_{side}", el, (0, 0, -0.40))
        K.sphere(f"pauldron_{side}", 0.18, (0, 0, 0.02), m["armor"], sh, scale=(1.15, 0.9, 0.85), cut_below=-0.05)
        K.lathe(f"upper_{side}", [(-0.05, 0.10), (-0.14, 0.115), (-0.26, 0.11), (-0.36, 0.085), (-0.42, 0.08)],
                m["stone"], sh, offset_x=[0.0, 0.02, 0.025, 0.01, 0.0])
        K.lathe(f"fore_{side}", [(0.0, 0.085), (-0.08, 0.105), (-0.20, 0.10), (-0.30, 0.09), (-0.36, 0.105)],
                m["armor"], el, offset_x=[0.0, -0.012, -0.008, 0.0, 0.0])
        K.box(f"fist_{side}", (0.15, 0.12, 0.14), (0.02, 0, -0.05), m["stone"], hand)
        K.cylinder(f"shackle_{side}", 0.115, 0.115, -0.26, -0.33, bronze, el, segments=8)
        K.prism_xz(f"claws_{side}", [(0.06, -0.10), (0.16, -0.10), (0.14, -0.24), (0.10, -0.14), (0.06, -0.22)],
                   -0.04, 0.04, m["dark"], hand)
        return hand

    hand_n = arm("n", -0.36, near)
    arm("f", 0.36, far)
    sword = rig.joint("sword", hand_n, (0, 0, -0.06))
    K.box("hilt", (0.05, 0.05, 0.14), (0, 0, 0.04), near["dark"], sword)
    K.box("crossguard", (0.26, 0.06, 0.05), (0, 0, -0.04), near["armor"], sword)
    K.prism_xz("stone_blade", [(-0.06, -0.06), (0.06, -0.06), (0.05, -0.90), (0.0, -1.04), (-0.05, -0.84),
                               (-0.02, -0.60)], -0.02, 0.02, near["stone"], sword)

    def leg(side, y, m):
        hip = rig.joint(f"hip_{side}", pelvis, (0, y, 0))
        knee = rig.joint(f"knee_{side}", hip, (0, 0, -G_THIGH))
        ank = rig.joint(f"ank_{side}", knee, (0, 0, -G_SHIN))
        K.lathe(f"thigh_{side}", [(0.04, 0.13), (-0.08, 0.14), (-0.22, 0.13), (-0.38, 0.10), (-0.48, 0.09)],
                m["stone"], hip, offset_x=[0.0, 0.012, 0.02, 0.01, 0.0])
        K.lathe(f"shin_{side}", [(0.0, 0.09), (-0.10, 0.105), (-0.22, 0.10), (-0.36, 0.075), (-0.46, 0.07)],
                m["armor"], knee, offset_x=[0.01, -0.015, -0.02, -0.006, 0.0])
        K.box(f"foot_{side}", (0.30, 0.14, 0.12), (0.06, 0, -G_SOLE / 2), m["stone"], ank)
        K.prism_xz(f"talon_{side}", [(0.20, -0.12), (0.30, -0.12), (0.34, -0.04)], -0.03, 0.03, m["dark"], ank)

    leg("n", -0.16, near)
    leg("f", 0.16, far)

    def extra(frame, _i, pose, a):
        a["sword"] = a.pop("blade", 70.0) - (a.get("chest", 0.0) + a.get("sh_n", 0.0) + a.get("el_n", 0.0))
        K.key_emission(eyes, frame, K.PALETTE["danger"] if pose.get("danger") else "#C59BFF",
                       1.8 if pose.get("danger") else 1.0)

    def fn(frame, index, pose):
        a = dict(pose.get("a", {}))
        extra(frame, index, pose, a)
        p = dict(pose)
        p["a"] = a
        base(frame, index, p)

    base = legged_pose_fn(rig, "pelvis", G_THIGH, G_SHIN, G_SOLE)
    return {"rig": rig, "pose_fn": fn}


def gargoyle_anims(_ctx):
    anims = []
    px = 1.0 / 32.0
    idle = []
    for i in range(4):
        b = (0, 4, 8, 4)[i]
        idle.append({"dz": -b * px * 0.25, "a": {
            "chest": -18 + b * 0.2, "head": 12, "sh_n": 22, "el_n": 40, "blade": 72, "sh_f": -6, "el_f": 36,
            "hip_n": 22 + b, "knee_n": -40 - b, "hip_f": -6 + b, "knee_f": -34 - b,
            "wing_n": -2 + b * 0.5, "wing_f": 4 + b * 0.5, "tail": -4 + b}})
    anims.append(("idle", dict(poses=idle, fps=6, loop=True)))

    cycle = [(26, -22), (10, -32), (-12, -18), (-28, -24), (-8, -62), (18, -50)]
    walk = []
    for i in range(6):
        hn, kn = cycle[i]
        hf, kf = cycle[(i + 3) % 6]
        s = math.sin(i / 6 * 2 * math.pi)
        walk.append({"a": {"chest": -20, "head": 14, "sh_n": 18 - hn * 0.4, "el_n": 40, "blade": 70,
                           "sh_f": -hf * 0.5, "el_f": 40, "hip_n": hn, "knee_n": kn, "hip_f": hf, "knee_f": kf,
                           "wing_n": 3 * s, "wing_f": 5 + 3 * s, "tail": -8 + 6 * s}})
    anims.append(("walk", dict(poses=walk, fps=9, loop=True)))

    windup = [
        {"danger": True, "a": {"chest": -36, "head": 20, "sh_n": -50, "el_n": 40, "blade": 120, "sh_f": -40,
                               "el_f": 40, "hip_n": 48, "knee_n": -92, "hip_f": 20, "knee_f": -86,
                               "wing_n": -28, "wing_f": -22, "tail": 10}},
        {"danger": True, "a": {"chest": -44, "head": 26, "sh_n": -70, "el_n": 30, "blade": 130, "sh_f": -55,
                               "el_f": 30, "hip_n": 56, "knee_n": -104, "hip_f": 26, "knee_f": -96,
                               "wing_n": -40, "wing_f": -34, "tail": 16}},
    ]
    anims.append(("windup", dict(poses=windup, fps=6, loop=False, durations=[0.18, 0.24])))

    charge = []
    for i, (hn, kn, hf, kf) in enumerate(((50, -30, -40, -20), (10, -70, -10, -60), (-40, -20, 50, -30))):
        charge.append({"lean": -6, "a": {"chest": -55, "head": 38, "sh_n": -80, "el_n": 20, "blade": 150,
                                         "sh_f": -70, "el_f": 20, "hip_n": hn, "knee_n": kn, "hip_f": hf,
                                         "knee_f": kf, "wing_n": 30 + i * 4, "wing_f": 36 + i * 4, "tail": 24}})
    anims.append(("charge", dict(poses=charge, fps=14, loop=True)))

    jump = [
        {"a": {"chest": -30, "head": 18, "sh_n": -30, "el_n": 40, "blade": 100, "sh_f": -30, "el_f": 40,
               "hip_n": 52, "knee_n": -100, "hip_f": 40, "knee_f": -96, "wing_n": -10, "wing_f": -6, "tail": 6}},
        {"ground": False, "a": {"chest": -10, "head": 8, "sh_n": 60, "el_n": 30, "blade": 40, "sh_f": 40,
                                "el_f": 30, "hip_n": 30, "knee_n": -70, "hip_f": -10, "knee_f": -30,
                                "wing_n": -60, "wing_f": -54, "tail": -20}},
        {"ground": False, "a": {"chest": -14, "head": 10, "sh_n": 40, "el_n": 40, "blade": 60, "sh_f": 30,
                                "el_f": 40, "hip_n": 46, "knee_n": -90, "hip_f": 26, "knee_f": -80,
                                "wing_n": 40, "wing_f": 46, "tail": -10}},
    ]
    anims.append(("jump", dict(poses=jump, fps=8, loop=False, durations=[0.10, 0.16, 0.24])))
    return anims


def generate_gargoyle(args):
    run_asset(args, "enm_gargoyleknight", "enm/gargoyleknight.blend", (160, 160), OUT_CLOCK_ENEMIES,
              build_gargoyle, gargoyle_anims)


# ==================================================================================================
#  NPC: EL ARCHIVISTA CIEGO (anciano encapuchado con bastón y farol)
# ==================================================================================================

def build_archivist(scene):
    robe = K.toon_material("AR_robe", "#5B4C46", rim=0.7)
    robe_far = K.toon_material("AR_robe_far", "#5B4C46", shade=0.72, rim=0.4)
    hood = K.toon_material("AR_hood", "#4A3D3A", rim=0.8)
    skin = K.toon_material("AR_skin", "#CDB7A6", rim=0.4)
    beard = K.toon_material("AR_beard", "#E4E0D8", rim=0.6)
    cloth = K.toon_material("AR_cloth", "#B9AF9C", rim=0.3)
    wood = K.toon_material("AR_wood", "#5A4128", rim=0.4)
    iron = K.toon_material("AR_iron", "#4E4C5E", rim=0.7)
    glass = K.toon_material("AR_glass", "#FFC56E", emission_hex="#FFB050", emission=0.9, rim=0.0)
    flame = K.flat_emissive("AR_flame", "#FFF0C0")

    root = K.empty("ARCHIVIST_ROOT")
    rig = K.CutoutRig(root)
    body = rig.joint("body", root, (0, 0, 0))
    K.prism_xz("robe", [(0.32, 1.50), (-0.18, 1.58), (-0.44, 0.0), (0.42, 0.0)], -0.30, 0.30, robe, body)
    K.prism_xz("robe_fold", [(0.10, 1.2), (0.02, 1.2), (-0.06, 0.0), (0.16, 0.0)], -0.31, -0.30, robe_far, body)
    chest = rig.joint("chest", body, (0.06, 0, 1.42))
    K.sphere("hunch", 0.32, (-0.10, 0, 0.04), robe, chest, scale=(1.0, 1.0, 0.8))
    head = rig.joint("head", chest, (0.22, 0, 0.14))
    K.sphere("hood", 0.23, (-0.03, 0, 0.10), hood, head, scale=(1.05, 1.0, 1.15))
    K.prism_xz("hood_peak", [(0.0, 0.32), (-0.24, 0.28), (-0.10, 0.12)], -0.10, 0.10, hood, head)
    K.sphere("face", 0.14, (0.10, 0, 0.05), skin, head, scale=(0.95, 1.0, 1.0))
    K.box("blindfold", (0.22, 0.31, 0.065), (0.12, 0, 0.10), cloth, head)
    K.prism_xz("blindfold_tail", [(-0.10, 0.12), (-0.10, 0.06), (-0.30, -0.10), (-0.26, 0.0)], -0.17, -0.15,
               cloth, head)
    K.prism_xz("beard", [(0.22, 0.02), (0.02, 0.0), (0.04, -0.34), (0.14, -0.46), (0.24, -0.22)], -0.11, 0.11,
               beard, head)

    def arm(side, y, mat):
        sh = rig.joint(f"sh_{side}", chest, (0.06, y, 0.0))
        el = rig.joint(f"el_{side}", sh, (0, 0, -0.30))
        hand = rig.joint(f"hand_{side}", el, (0, 0, -0.28))
        K.cylinder(f"sleeve_u_{side}", 0.08, 0.09, 0.02, -0.30, mat, sh, segments=8)
        K.cylinder(f"sleeve_l_{side}", 0.08, 0.13, 0.0, -0.26, mat, el, segments=8)
        K.sphere(f"hand_{side}", 0.06, (0, 0, -0.03), skin, hand, segments=8, rings=6)
        return hand

    hand_n = arm("n", -0.27, robe)
    hand_f = arm("f", 0.27, robe_far)

    lantern = rig.joint("lantern", hand_n, (0.02, 0, -0.05))
    K.box("lantern_ring", (0.03, 0.03, 0.10), (0, 0, -0.04), iron, lantern)
    K.prism_xz("lantern_cap", [(-0.12, -0.16), (0.12, -0.16), (0.0, -0.06)], -0.10, 0.10, iron, lantern)
    K.box("lantern_glass", (0.18, 0.16, 0.24), (0, 0, -0.30), glass, lantern)
    K.box("lantern_base", (0.22, 0.20, 0.04), (0, 0, -0.44), iron, lantern)
    for x in (-0.09, 0.09):
        K.box(f"lantern_bar_{x:+.2f}", (0.025, 0.025, 0.26), (x, -0.09, -0.30), iron, lantern)
    flame_obj = K.prism_xz("lantern_flame", [(-0.04, -0.38), (0.04, -0.38), (0.0, -0.22)], -0.10, -0.085,
                           flame, lantern)
    light = K.add_point(scene, "lantern_light", (0, 0, 0), 10.0, K.PALETTE["candle"], 0.05)
    light.parent = lantern
    light.location = (0, -0.3, -0.30)

    staff = rig.joint("staff", hand_f, (0, 0, -0.02))
    K.cylinder("staff_pole", 0.035, 0.03, 0.55, -1.25, wood, staff, segments=6)
    K.prism_xz("staff_crook", [(0.0, 0.52), (0.05, 0.52), (0.16, 0.66), (0.10, 0.80), (-0.02, 0.76), (0.06, 0.70),
                               (0.08, 0.64)], -0.03, 0.03, wood, staff)

    def extra(frame, _i, pose, a):
        a["lantern"] = -(a.get("chest", 0.0) + a.get("sh_n", 0.0) + a.get("el_n", 0.0)) + pose.get("swing", 0.0)
        a["staff"] = -(a.get("chest", 0.0) + a.get("sh_f", 0.0) + a.get("el_f", 0.0)) + 4.0
        f = pose.get("flame", 1.0)
        key_obj(flame_obj, frame, scale=(1.0, 1.0, f))
        light.data.energy = 10.0 * f
        light.data.keyframe_insert("energy", frame=frame)

    return {"rig": rig, "pose_fn": float_pose_fn(rig, "body", extra)}


def archivist_anims(_ctx):
    px = 1.0 / 32.0
    idle, talk = [], []
    for i in range(4):
        s = math.sin(i / 4 * 2 * math.pi)
        idle.append({"bob": 0.0, "swing": 5 * s, "flame": 1.0 + 0.15 * s, "a": {
            "chest": -22 + 2 * s, "head": 12, "sh_n": 42 + 2 * s, "el_n": 30, "sh_f": 18, "el_f": 34}})
        talk.append({"bob": px * (1 if i % 2 else 0), "swing": 8 * s, "flame": 1.1 + 0.2 * s, "a": {
            "chest": -18 + 3 * s, "head": 4 + 10 * s, "sh_n": 56 + 8 * s, "el_n": 20, "sh_f": 20, "el_f": 30}})
    return [("idle", dict(poses=idle, fps=5, loop=True)), ("talk", dict(poses=talk, fps=6, loop=True))]


def generate_archivist(args):
    run_asset(args, "npc_blindarchivist", "npc/blindarchivist.blend", (128, 128), OUT_NPC,
              build_archivist, archivist_anims)


# ==================================================================================================
#  NPC: ECO DE ELLA (silueta espectral con la cinta roja de la promesa)
# ==================================================================================================

def build_echo(scene):
    # Rediseño (v3, damisela): vestido largo de princesa con cola y ribete dorado, corpiño con escote
    # cuadrado, mangas acampanadas, diadema con gema, velo y melena hasta la cintura. Se conservan el
    # lazo rojo de la promesa (pelo y mano) y el brillo espectral moderado (rim + emisión suave).
    dress = K.toon_material("EH_dress", "#E4ECFF", emission_hex="#DCE8FF", emission=0.22, rim=1.0)
    dress_shade = K.toon_material("EH_dress_shade", "#A8B8E8", emission_hex="#B8C8F4", emission=0.18, rim=0.8)
    dress_far = K.toon_material("EH_dress_far", "#B4C2EC", emission_hex="#B4C4F0", emission=0.12, shade=0.8, rim=0.5)
    kirtle = K.toon_material("EH_kirtle", "#4F67B0", emission_hex="#6F88D8", emission=0.15, rim=0.7)
    gold = K.toon_material("EH_gold", "#E8C468", emission_hex="#F4D888", emission=0.25, rim=0.3)
    gem = K.toon_material("EH_gem", "#8FE3D0", emission_hex="#B8FFF0", emission=0.8, rim=0.2)
    veil = K.toon_material("EH_veil", "#C8D4F4", emission_hex="#DCE6FF", emission=0.3, rim=1.0)
    skin = K.toon_material("EH_skin", "#F2E2DA", emission_hex="#FFF2EC", emission=0.15, rim=0.6)
    hair = K.toon_material("EH_hair", "#2C2858", emission_hex="#5A4FA8", emission=0.12, rim=0.9)
    eye = K.toon_material("EH_eye", "#1A1430", rim=0.0)
    ribbon = K.toon_material("EH_ribbon", "#D8344C", emission_hex="#F05068", emission=0.4, rim=0.3)

    root = K.empty("ECHO_ROOT")
    rig = K.CutoutRig(root)
    core = rig.joint("core", root, (0, 0, 1.12))
    skirt1 = rig.joint("skirt1", core, (0, 0, 0.0))
    skirt2 = rig.joint("skirt2", skirt1, (0, 0, -0.55))
    # falda en campana: sobrefalda azul abierta por delante sobre la enagua clara
    K.prism_xz("skirt_top", K.soft_outline([(0.15, 0.02), (-0.15, 0.02), (-0.30, -0.30), (-0.38, -0.56), (0.34, -0.56),
                                             (0.26, -0.28)], sharp=(3, 4)), -0.23, 0.23, dress, skirt1)
    K.prism_xz("overskirt", K.soft_outline([(0.06, 0.02), (-0.16, 0.02), (-0.32, -0.30), (-0.40, -0.56), (0.10, -0.56),
                                             (0.07, -0.28)], sharp=(3, 4)), -0.25, 0.25, kirtle, skirt1)
    K.prism_xz("overskirt_trim", [(0.06, 0.02), (0.09, 0.02), (0.14, -0.56), (0.10, -0.56)], -0.255, 0.255, gold, skirt1)
    K.prism_xz("skirt_hem", K.soft_outline([(0.34, 0.02), (-0.38, 0.02), (-0.62, -0.46), (-0.46, -0.54), (-0.30, -0.50),
                                             (-0.12, -0.58), (0.06, -0.54), (0.24, -0.58), (0.40, -0.40)], sharp=(0, 1)),
               -0.25, 0.25, dress_shade, skirt2)
    K.prism_xz("overskirt_hem", K.soft_outline([(0.10, 0.02), (-0.40, 0.02), (-0.66, -0.40), (-0.52, -0.46),
                                                 (-0.34, -0.40), (-0.16, -0.48), (0.04, -0.40)], sharp=(0, 1)),
               -0.27, 0.27, kirtle, skirt2)
    K.prism_xz("hem_trim", [(0.04, -0.36), (-0.16, -0.44), (-0.34, -0.36), (-0.52, -0.42), (-0.66, -0.36),
                            (-0.66, -0.40), (-0.52, -0.46), (-0.34, -0.40), (-0.16, -0.48), (0.04, -0.40)],
               -0.275, 0.275, gold, skirt2)
    chest = rig.joint("chest", core, (0, 0, 0.02))
    body_xy = (0.78, 1.10)
    bust_off = [0.0, 0.0, 0.01, 0.025, 0.02, 0.008]
    K.lathe("bodice", [(0.0, 0.15), (0.12, 0.125), (0.24, 0.13), (0.34, 0.15), (0.43, 0.155), (0.44, 0.15)], kirtle,
            chest, scale_xy=body_xy, offset_x=bust_off)
    K.lathe("chemise", [(0.42, 0.152), (0.48, 0.15), (0.52, 0.13), (0.54, 0.08)], dress, chest, scale_xy=body_xy,
            offset_x=[0.02, 0.012, 0.006, 0.0])
    K.lathe("neckline", [(0.425, 0.162), (0.445, 0.162)], gold, chest, scale_xy=body_xy, offset_x=[0.021, 0.02])
    K.lathe("girdle", [(0.03, 0.158), (0.075, 0.15)], gold, chest, scale_xy=(0.80, 1.12))
    K.box("girdle_tail", (0.03, 0.03, 0.42), (0.15, -0.12, -0.17), gold, chest)
    K.box("girdle_jewel", (0.04, 0.04, 0.04), (0.15, -0.12, -0.39), gem, chest)
    head = rig.joint("head", chest, (0.02, 0, 0.62))
    K.lathe("neck", [(-0.08, 0.055), (0.0, 0.048), (0.08, 0.05)], skin, head)
    K.prism_xz("profile", K.soft_outline([(0.10, 0.20), (0.155, 0.16), (0.175, 0.12), (0.15, 0.105), (0.155, 0.06),
                                           (0.12, 0.02), (0.06, 0.02)], iterations=1), -0.10, 0.10, skin, head)
    K.sphere("head", 0.14, (0.02, 0, 0.16), skin, head, scale=(0.95, 0.9, 1.08))
    K.sphere("hair_cap", 0.155, (-0.03, 0, 0.21), hair, head, scale=(1.0, 0.95, 0.95))
    K.prism_xz("fringe", K.soft_outline([(-0.02, 0.36), (0.14, 0.30), (0.17, 0.18), (0.10, 0.22), (0.04, 0.17),
                                          (-0.04, 0.24)], sharp=(2, 4)), -0.14, 0.14, hair, head)
    K.box("eye", (0.035, 0.02, 0.045), (0.11, -0.125, 0.15), eye, head)
    K.box("lash", (0.05, 0.02, 0.012), (0.115, -0.127, 0.178), eye, head)
    K.box("blush", (0.04, 0.02, 0.02), (0.09, -0.12, 0.09), ribbon, head)
    K.box("lips", (0.025, 0.02, 0.015), (0.135, -0.11, 0.065), ribbon, head)
    # diadema dorada con gema y velo que cae por la espalda
    K.cylinder("circlet", 0.162, 0.162, 0.30, 0.27, gold, head, segments=12, center_xy=(-0.02, 0), scale_xy=(1.0, 0.95))
    K.prism_xz("circlet_peak", [(0.08, 0.29), (0.13, 0.29), (0.105, 0.36)], -0.16, 0.16, gold, head)
    K.box("circlet_gem", (0.035, 0.33, 0.035), (0.105, 0, 0.305), gem, head)
    K.prism_xz("veil", [(-0.06, 0.34), (-0.16, 0.30), (-0.26, 0.10), (-0.30, -0.22), (-0.24, -0.40), (-0.18, -0.20),
                        (-0.12, 0.10), (-0.04, 0.26)], 0.05, 0.17, veil, head)
    bow = K.empty("bow", head, (-0.14, -0.10, 0.28))
    K.prism_xz("bow_l", [(0.0, 0.0), (-0.09, 0.07), (-0.09, -0.06)], -0.02, 0.02, ribbon, bow)
    K.prism_xz("bow_r", [(0.0, 0.0), (0.07, 0.08), (0.08, -0.04)], -0.02, 0.02, ribbon, bow)
    K.prism_xz("bow_tail", [(-0.01, 0.0), (0.02, 0.0), (-0.02, -0.16), (-0.06, -0.14)], -0.02, 0.02, ribbon, bow)
    hair1 = rig.joint("hair1", head, (-0.10, 0, 0.18))
    hair2 = rig.joint("hair2", hair1, (0, 0, -0.48))
    K.prism_xz("hair_long", K.soft_outline([(0.05, 0.08), (-0.12, 0.05), (-0.20, -0.24), (-0.16, -0.50), (0.04, -0.50),
                                             (0.0, -0.20)], sharp=(3, 4)), -0.13, 0.13, hair, hair1)
    K.prism_xz("hair_tip", K.soft_outline([(0.04, 0.02), (-0.16, 0.02), (-0.24, -0.20), (-0.20, -0.42), (-0.12, -0.30),
                                            (-0.06, -0.46), (0.0, -0.30), (0.06, -0.20)], sharp=(3, 5)),
               -0.12, 0.12, hair, hair2)

    def arm(side, y, sleeve, hand_mat, cuff):
        sh = rig.joint(f"sh_{side}", chest, (0.0, y, 0.48))
        el = rig.joint(f"el_{side}", sh, (0, 0, -0.28))
        hand = rig.joint(f"hand_{side}", el, (0, 0, -0.26))
        K.sphere(f"puff_{side}", 0.08, (0.0, 0, -0.02), sleeve, sh, segments=8, rings=6, scale=(1.0, 0.9, 1.1))
        K.lathe(f"upper_{side}", [(0.0, 0.056), (-0.10, 0.054), (-0.22, 0.045), (-0.28, 0.042)], sleeve, sh,
                offset_x=[0.0, 0.006, 0.003, 0.0])
        K.lathe(f"fore_{side}", [(0.0, 0.043), (-0.08, 0.042), (-0.18, 0.033), (-0.22, 0.03)], sleeve, el)
        # manga acampanada: se abre en el antebrazo y cuelga por detrás
        K.prism_xz(f"bell_{side}", K.soft_outline([(0.05, -0.08), (-0.05, -0.08), (-0.16, -0.36), (-0.04, -0.30),
                                                    (0.06, -0.22)], sharp=(2,)), -0.05, 0.05, cuff, el)
        # mano fina con dedos juntos y pulgar
        K.sphere(f"hand_{side}", 0.04, (0, 0, -0.025), hand_mat, hand, segments=8, rings=6, scale=(0.9, 0.7, 1.0))
        K.box(f"fingers_{side}", (0.045, 0.04, 0.07), (0.01, 0, -0.075), hand_mat, hand, bevel=0.012)
        K.box(f"thumb_{side}", (0.025, 0.02, 0.04), (0.035, -0.02, -0.035), hand_mat, hand, bevel=0.006)
        return hand

    hand_n = arm("n", -0.17, dress, skin, kirtle)
    arm("f", 0.17, dress_far, dress_far, dress_far)
    rib1 = rig.joint("rib1", hand_n, (0.0, -0.04, -0.05))
    rib2 = rig.joint("rib2", rib1, (0, 0, -0.30))
    K.prism_xz("ribbon_1", [(-0.035, 0.02), (0.035, 0.02), (0.045, -0.30), (-0.025, -0.30)], -0.01, 0.01, ribbon, rib1)
    K.prism_xz("ribbon_2", [(-0.025, 0.01), (0.045, 0.01), (0.025, -0.28), (-0.045, -0.20)], -0.01, 0.01, ribbon, rib2)

    return {"rig": rig, "pose_fn": float_pose_fn(rig, "core")}


def echo_anims(_ctx):
    px = 1.0 / 32.0
    idle = []
    for i in range(6):
        s = math.sin(i / 6 * 2 * math.pi)
        c = math.cos(i / 6 * 2 * math.pi)
        idle.append({"bob": 2 * px * s, "a": {
            "chest": -2 + s, "head": 6 + 2 * c, "sh_n": 64 + 4 * s, "el_n": 20, "sh_f": -8, "el_f": 22,
            "skirt1": 3 * s, "skirt2": -6 * c, "hair1": -10 + 6 * s, "hair2": -14 + 10 * c,
            "rib1": -60 + 14 * s, "rib2": -20 + 18 * c}})
    return [("idle", dict(poses=idle, fps=6, loop=True))]


def generate_echo(args):
    run_asset(args, "npc_echoofher", "npc/echoofher.blend", (96, 128), OUT_NPC, build_echo, echo_anims)


# ==================================================================================================
#  ÍTEMS RECOLECTABLES (Página Perdida, Frasco de Éter, Fragmento de Reloj) — celdas 64×64
# ==================================================================================================

ITEM_CELL = (64, 64)
ITEM_Z = center_z(ITEM_CELL[1])


def build_lostpage(scene):
    paper = K.toon_material("IT_paper", "#E9DFC6", emission_hex="#E8C468", emission=0.25, rim=0.2)
    ink = K.toon_material("IT_ink", "#5B4A3A", rim=0.0)
    halo_mat = K.flat_emissive("IT_halo", "#E8C468")
    root = K.empty("PAGE_ROOT", location=(0, 0, ITEM_Z))
    page = K.empty("page", root)
    K.prism_xz("sheet", [(-0.28, -0.36), (0.22, -0.36), (0.28, -0.28), (0.28, 0.36), (-0.24, 0.36), (-0.28, 0.30)],
               -0.012, 0.012, paper, page)
    for i in range(5):
        width = 0.40 if i % 2 == 0 else 0.30
        K.box(f"line_{i}", (width, 0.006, 0.03), (-0.02, -0.016, 0.22 - i * 0.11), ink, page)
    halo = K.empty("halo", root, (0, 0.2, 0))
    for k in range(12):
        radial_box(f"halo_{k}", (0.10, 0.02, 0.03), 0.48, k / 12 * 2 * math.pi, halo_mat, halo)

    def state(frame, s):
        key_obj(root, frame, loc=(0, 0, ITEM_Z + s.get("bob", 0.0)))
        key_obj(page, frame, rot=(0, s.get("tilt", 0.0), s.get("turn", 0.0)))
        h = s.get("halo", 1.0)
        key_obj(halo, frame, rot=(0, s.get("halo_rot", 0.0), 0), scale=(h, h, h))
    return {"pose_fn": prop_pose_fn(state)}


def build_etherflask(scene):
    liquid = K.toon_material("IT_ether", "#4FE0D6", emission_hex="#7FFFF0", emission=0.55, rim=0.6)
    glass = K.toon_material("IT_glass", "#BFE9F0", emission_hex="#BFE9F0", emission=0.15, rim=0.9)
    cork = K.toon_material("IT_cork", "#8A6240", rim=0.2)
    bubble_mat = K.flat_emissive("IT_bubble", "#F2FFFF")
    root = K.empty("FLASK_ROOT", location=(0, 0, ITEM_Z))
    body = K.empty("flask", root)
    K.sphere("bulb", 0.30, (0, 0, -0.14), liquid, body, scale=(1.0, 0.9, 0.95))
    K.cylinder("neck", 0.09, 0.11, 0.34, 0.08, glass, body, segments=10)
    K.box("cork", (0.14, 0.14, 0.10), (0, 0, 0.38), cork, body, taper=(1.15, 1.15))
    K.box("shine", (0.05, 0.02, 0.14), (-0.14, -0.27, -0.04), bubble_mat, body)
    bubbles = [K.sphere(f"bubble_{i}", 0.035, (0, 0, 0), bubble_mat, body, segments=6, rings=4) for i in range(3)]

    def state(frame, s):
        key_obj(root, frame, loc=(0, 0, ITEM_Z + s.get("bob", 0.0)))
        key_obj(body, frame, rot=(0, s.get("tilt", 0.0), 0))
        K.key_emission(liquid, frame, "#7FFFF0", s.get("glow", 0.55))
        for i, b in enumerate(bubbles):
            t = (s.get("t", 0.0) + i / 3.0) % 1.0
            key_obj(b, frame, loc=(-0.10 + i * 0.10, -0.26, -0.30 + t * 0.40), visible=t < 0.85)
    return {"pose_fn": prop_pose_fn(state)}


def build_clockshard(scene):
    brass = K.toon_material("IT_brass", "#C89B4A", rim=0.7)
    face = K.toon_material("IT_face", "#2A2236", emission_hex="#6A5A9A", emission=0.2, rim=0.3)
    marks = K.flat_emissive("IT_marks", "#F0E2B0")
    root = K.empty("SHARD_ROOT", location=(0, 0, ITEM_Z))
    shard = K.empty("shard", root)
    pts = [(0.0, 0.0)]
    for k in range(9):
        a = math.radians(-20 + k * 30)
        pts.append((math.cos(a) * 0.38, math.sin(a) * 0.38))
    pts += [(0.05, -0.30), (-0.06, -0.12)]
    K.prism_xz("face", pts, -0.02, 0.02, face, shard)
    for k in range(9):
        a = math.radians(-20 + k * 30)
        radial_box(f"rim_{k}", (0.15, 0.08, 0.07), 0.40, a, brass, shard, tangent=True)
        radial_box(f"tick_{k}", (0.07, 0.02, 0.025), 0.30, a, marks, shard, y=-0.03)
    stroke("hand_long", (0.0, 0.0), (0.24, 0.16), 0.045, marks, shard, y=(-0.04, -0.03))
    stroke("hand_short", (0.0, 0.0), (-0.05, 0.18), 0.05, marks, shard, y=(-0.04, -0.03))
    K.sphere("pin", 0.05, (0, -0.04, 0), brass, shard, segments=6, rings=4)

    def state(frame, s):
        key_obj(root, frame, loc=(0, 0, ITEM_Z + s.get("bob", 0.0)))
        key_obj(shard, frame, rot=(0, s.get("spin", 0.0), s.get("turn", 0.0)))
        K.key_emission(marks, frame, "#F0E2B0", s.get("glow", 1.0))
    return {"pose_fn": prop_pose_fn(state)}


def build_inkamulet(scene):
    """Amuleto de Tinta: gota de tinta violeta engastada en plata gótica, con argolla y una plumilla."""
    silver = K.toon_material("IT_silver", "#B8B4C8", rim=0.8)
    iron = K.toon_material("IT_iron", "#4A4458", rim=0.5)
    gem = K.toon_material("IT_inkgem", "#5A2E9A", emission_hex="#A070FF", emission=0.5, rim=0.6)
    shine = K.flat_emissive("IT_inkshine", "#E6D8FF")
    root = K.empty("AMULET_ROOT", location=(0, 0, ITEM_Z))
    amulet = K.empty("amulet", root)
    # Gota: punta arriba, panza redonda abajo.
    drop = [(0.0, 0.30)]
    for k in range(11):
        a = math.radians(-30 - k * 12)          # de -30° a -150° pasando por abajo
        drop.append((math.cos(a) * 0.22, -0.06 + math.sin(a) * 0.22))
    K.prism_xz("gem", drop, -0.03, 0.03, gem, amulet)
    # Engaste: anillo de plata alrededor de la gota y puntas góticas a los lados.
    for k in range(10):
        a = math.radians(-20 - k * 15.5)
        radial_box(f"bezel_{k}", (0.09, 0.07, 0.05), 0.26, a, silver, amulet, tangent=True)
    stroke("bezel_l", (-0.21, 0.02), (0.0, 0.33), 0.05, silver, amulet, y=(-0.035, 0.035))
    stroke("bezel_r", (0.21, 0.02), (0.0, 0.33), 0.05, silver, amulet, y=(-0.035, 0.035))
    stroke("spike_l", (-0.24, -0.06), (-0.38, -0.02), 0.05, iron, amulet)
    stroke("spike_r", (0.24, -0.06), (0.38, -0.02), 0.05, iron, amulet)
    stroke("spike_b", (0.0, -0.32), (0.0, -0.44), 0.05, iron, amulet)
    # Argolla de la cadena.
    loop = K.empty("loop", amulet, (0, 0, 0.40))
    for k in range(8):
        radial_box(f"loop_{k}", (0.05, 0.04, 0.04), 0.07, k / 8 * 2 * math.pi, silver, loop, tangent=True)
    # Plumilla de tinta grabada y brillo.
    stroke("nib", (0.0, 0.10), (0.0, -0.16), 0.035, shine, amulet, y=(-0.045, -0.035))
    stroke("nib_l", (0.0, -0.16), (-0.05, -0.08), 0.03, shine, amulet, y=(-0.045, -0.035))
    stroke("nib_r", (0.0, -0.16), (0.05, -0.08), 0.03, shine, amulet, y=(-0.045, -0.035))
    K.box("glint", (0.04, 0.02, 0.10), (-0.10, -0.045, -0.02), shine, amulet)

    def state(frame, s):
        key_obj(root, frame, loc=(0, 0, ITEM_Z + s.get("bob", 0.0)))
        key_obj(amulet, frame, rot=(0, s.get("swing", 0.0), s.get("turn", 0.0)))
        K.key_emission(gem, frame, "#A070FF", s.get("glow", 0.5))
    return {"pose_fn": prop_pose_fn(state)}


def item_anims(kind):
    px = 1.0 / 32.0

    def fn(_ctx):
        poses = []
        for i in range(6):
            s = math.sin(i / 6 * 2 * math.pi)
            c = math.cos(i / 6 * 2 * math.pi)
            if kind == "page":
                poses.append({"bob": 2 * px * s, "turn": 40 * s, "tilt": 6 * c, "halo": 1.0 + 0.12 * c,
                              "halo_rot": i * 10.0})
            elif kind == "amulet":
                poses.append({"bob": 2 * px * s, "swing": 8 * s, "turn": 30 * c, "glow": 0.5 + 0.35 * s})
            elif kind == "flask":
                poses.append({"bob": 2 * px * s, "tilt": 8 * s, "glow": 0.55 + 0.25 * c, "t": i / 6.0})
            else:
                poses.append({"bob": 2 * px * s, "spin": i * 15.0, "turn": 18 * c, "glow": 1.0 + 0.4 * s})
        return [("idle", dict(poses=poses, fps=8, loop=True))]
    return fn


def generate_items(args):
    run_asset(args, "itm_lostpage", "prp/itm_lostpage.blend", ITEM_CELL, OUT_ITEMS, build_lostpage,
              item_anims("page"), extra_meta=CENTER_PIVOT)
    run_asset(args, "itm_etherflask", "prp/itm_etherflask.blend", ITEM_CELL, OUT_ITEMS, build_etherflask,
              item_anims("flask"), extra_meta=CENTER_PIVOT)
    run_asset(args, "itm_clockshard", "prp/itm_clockshard.blend", ITEM_CELL, OUT_ITEMS, build_clockshard,
              item_anims("shard"), extra_meta=CENTER_PIVOT)


COIN_CELL = (32, 32)


def build_coin(scene):
    """Moneda de Memoria: disco de oro con un ojo grabado; gira sobre su eje vertical."""
    gold = K.toon_material("CN_gold", "#E8C468", emission_hex="#FFE7A0", emission=0.35, rim=0.8)
    dark = K.toon_material("CN_engrave", "#9A7430", rim=0.2)
    shine = K.flat_emissive("CN_shine", "#FFF6D8")
    cz = center_z(COIN_CELL[1])
    root = K.empty("COIN_ROOT", location=(0, 0, cz))
    spin = K.empty("spin", root)
    face = K.empty("face", spin)
    face.rotation_euler = (math.radians(90), 0, 0)  # el cilindro (eje Z) pasa a mirar a la cámara (eje Y)
    K.cylinder("disc", 0.25, 0.25, 0.035, -0.035, gold, face, segments=20)
    K.cylinder("rim_in", 0.19, 0.19, 0.045, 0.025, dark, face, segments=20)
    K.cylinder("rim_core", 0.16, 0.16, 0.05, 0.03, gold, face, segments=20)
    K.box("eye_slit", (0.16, 0.02, 0.04), (0, -0.06, 0), dark, spin)
    K.sphere("eye_pupil", 0.035, (0, -0.06, 0), dark, spin, segments=8, rings=6)
    glint = K.box("glint", (0.04, 0.01, 0.10), (-0.10, -0.07, 0.08), shine, spin)

    def state(frame, s):
        key_obj(root, frame, loc=(0, 0, cz + s.get("bob", 0.0)))
        key_obj(spin, frame, rot=(0, 0, s.get("turn", 0.0)))
        key_obj(glint, frame, visible=s.get("glint", False))
    return {"pose_fn": prop_pose_fn(state)}


def coin_anims(_ctx):
    px = 1.0 / 32.0
    poses = []
    for i in range(6):
        poses.append({"turn": i * 30.0, "bob": px * math.sin(i / 6 * 2 * math.pi), "glint": i in (0, 5)})
    return [("idle", dict(poses=poses, fps=10, loop=True))]


ARROW_CELL = (48, 16)


def build_lightarrow(scene):
    """Flecha de Luz (proyectil del arco): astil claro, punta dorada que brilla y plumas blancas."""
    shaft = K.toon_material("LA_shaft", "#D8B77E", emission_hex="#FFE7A0", emission=0.35, rim=0.5)
    head = K.flat_emissive("LA_head", "#FFE7A0", 1.5)
    core = K.flat_emissive("LA_core", "#FFFFFF", 1.0)
    fletch = K.toon_material("LA_fletch", KEEPER_COLORS["fletch"], emission_hex="#FFFFFF", emission=0.25, rim=0.3)
    root = K.empty("ARROW_ROOT", location=(0, 0, center_z(ARROW_CELL[1])))
    K.box("shaft", (1.0, 0.03, 0.035), (-0.08, 0, 0), shaft, root)
    K.prism_xz("head", [(0.42, -0.09), (0.66, 0.0), (0.42, 0.09), (0.46, 0.0)], -0.03, 0.03, head, root)
    K.prism_xz("head_core", [(0.47, -0.03), (0.60, 0.0), (0.47, 0.03)], -0.04, -0.035, core, root)
    for side in (1, -1):
        K.prism_xz(f"fletch_{side:+d}", [(-0.58, 0.0), (-0.36, 0.0), (-0.46, side * 0.11), (-0.64, side * 0.11)],
                   -0.02, 0.02, fletch, root)
    glow = K.prism_xz("glow", [(-0.60, -0.025), (0.40, -0.05), (0.40, 0.05), (-0.60, 0.025)], 0.05, 0.06,
                      K.flat_emissive("LA_glow", "#FFDB8A", 0.8), root)

    def state(frame, s):
        key_obj(glow, frame, scale=(1.0, 1.0, s.get("glow", 1.0)))
    return {"pose_fn": prop_pose_fn(state)}


def generate_loot(args):
    run_asset(args, "itm_coin", "prp/itm_coin.blend", COIN_CELL, OUT_ITEMS, build_coin, coin_anims,
              extra_meta=CENTER_PIVOT)
    run_asset(args, "fx_lightarrow", "fx/lightarrow.blend", ARROW_CELL, OUT_FX, build_lightarrow,
              lambda _c: [("idle", dict(poses=[{"glow": 1.0}, {"glow": 1.6}], fps=16, loop=True))],
              extra_meta=CENTER_PIVOT)


def generate_amulet(args):
    run_asset(args, "itm_inkamulet", "prp/itm_inkamulet.blend", ITEM_CELL, OUT_ITEMS, build_inkamulet,
              item_anims("amulet"), extra_meta=CENTER_PIVOT)


# ==================================================================================================
#  PROPS DE NIVEL: engranajes, vela de checkpoint, proyectil de tinta y libro orbital
# ==================================================================================================

def build_gear(radius, teeth, prefix, cell_h):
    def builder(scene):
        brass = K.toon_material(f"{prefix}_brass", "#A8823F", rim=0.6)
        dark = K.toon_material(f"{prefix}_dark", "#6E5226", rim=0.4)
        root = K.empty(f"{prefix}_ROOT", location=(0, 0, center_z(cell_h)))
        rim_segments = max(16, teeth * 2)
        for k in range(rim_segments):
            radial_box(f"{prefix}_rim_{k}", (2 * math.pi * radius / rim_segments * 1.15, 0.30, radius * 0.16),
                       radius * 0.92, k / rim_segments * 2 * math.pi, brass, root, tangent=True)
        for k in range(teeth):
            radial_box(f"{prefix}_tooth_{k}", (radius * 0.22, 0.28, 2 * math.pi * radius / teeth * 0.42),
                       radius * 1.06, k / teeth * 2 * math.pi, brass, root)
        for k in range(6):
            radial_box(f"{prefix}_spoke_{k}", (radius * 0.82, 0.18, radius * 0.11), radius * 0.45,
                       k / 6 * 2 * math.pi, dark, root, y=0.04)
        hub = K.cylinder(f"{prefix}_hub", radius * 0.2, radius * 0.2, 0.18, -0.18, brass, None, segments=16)
        hub.parent = root
        hub.rotation_euler = (math.radians(90), 0, 0)
        hole = K.cylinder(f"{prefix}_axle", radius * 0.07, radius * 0.07, 0.2, -0.2, dark, None, segments=10)
        hole.parent = root
        hole.rotation_euler = (math.radians(90), 0, 0)
        hole.location = (0, -0.03, 0)
        return {"pose_fn": prop_pose_fn(lambda frame, s: key_obj(root, frame, rot=(0, s.get("rot", 0.0), 0)))}
    return builder


def build_checkpoint(scene):
    iron = K.toon_material("CP_iron", "#4E4C5E", rim=0.7)
    wax = K.toon_material("CP_wax", "#E8E0CC", rim=0.3)
    wick = K.toon_material("CP_wick", "#1A1410", rim=0.0)
    flame_mat = K.flat_emissive("CP_flame", "#FFB050")
    core_mat = K.flat_emissive("CP_core", "#FFF0C0")
    root = K.empty("CHECKPOINT_ROOT")
    K.prism_xz("feet", [(-0.42, 0.0), (0.42, 0.0), (0.10, 0.16), (-0.10, 0.16)], -0.12, 0.12, iron, root)
    K.cylinder("stem", 0.05, 0.06, 1.65, 0.12, iron, root, segments=8)
    K.box("knot", (0.14, 0.14, 0.10), (0, 0, 0.9), iron, root)
    K.prism_xz("arms", [(-0.48, 1.70), (0.48, 1.70), (0.44, 1.62), (0.0, 1.50), (-0.44, 1.62)], -0.06, 0.06, iron, root)
    flames = []
    for x, h in ((-0.40, 0.34), (0.0, 0.46), (0.40, 0.30)):
        K.box(f"cup_{x:+.1f}", (0.16, 0.16, 0.06), (x, 0, 1.72), iron, root)
        K.cylinder(f"candle_{x:+.1f}", 0.06, 0.065, 1.75 + h, 1.75, wax, root, segments=8)
        K.box(f"wick_{x:+.1f}", (0.015, 0.015, 0.06), (x, 0, 1.78 + h), wick, root)
        pivot = K.empty(f"flame_{x:+.1f}", root, (x, -0.02, 1.80 + h))
        K.prism_xz(f"flame_o_{x:+.1f}", [(-0.06, 0.0), (0.06, 0.0), (0.04, 0.12), (0.0, 0.26), (-0.04, 0.12)],
                   -0.02, 0.02, flame_mat, pivot)
        K.prism_xz(f"flame_c_{x:+.1f}", [(-0.03, 0.01), (0.03, 0.01), (0.0, 0.13)], -0.03, -0.021, core_mat, pivot)
        flames.append(pivot)
    light = K.add_point(scene, "candle_light", (0, -0.6, 2.3), 0.0, K.PALETTE["candle"], 0.1)
    light.parent = root

    def state(frame, s):
        lit = s.get("lit", False)
        for i, pivot in enumerate(flames):
            f = s.get("flicker", 1.0) * (1.0 + 0.12 * math.sin(s.get("phase", 0.0) + i * 2.1))
            key_obj(pivot, frame, scale=(1.0, 1.0, f), rot=(0, 4.0 * math.sin(s.get("phase", 0.0) + i), 0),
                    visible=lit)
        light.data.energy = 14.0 * s.get("flicker", 1.0) if lit else 0.0
        light.data.keyframe_insert("energy", frame=frame)
    return {"pose_fn": prop_pose_fn(state)}


def build_inkbolt(scene):
    ink = K.toon_material("IB_ink", "#3B1458", emission_hex="#7A3AB0", emission=0.5, rim=0.8)
    rim_mat = K.flat_emissive("IB_rim", K.PALETTE["danger"])
    wisp_mat = K.flat_emissive("IB_wisp", "#5B2A86")
    cz = center_z(48)
    root = K.empty("BOLT_ROOT", location=(0, 0, cz))
    K.sphere("core", 0.24, (0.12, 0, 0), ink, root, segments=12, rings=8)
    K.sphere("glint", 0.07, (0.22, -0.2, 0.08), rim_mat, root, segments=6, rings=4)
    spin = K.empty("wisps", root, (0.10, 0.05, 0))
    for k in range(3):
        a = k / 3 * 2 * math.pi
        K.prism_xz(f"wisp_{k}", [(0.0, 0.05), (0.0, -0.05), (-0.42, math.sin(a) * 0.1 - 0.02),
                                 (-0.62, math.sin(a) * 0.2)], -0.02, 0.02, wisp_mat if k else rim_mat, spin)
        bpy.data.objects[f"wisp_{k}"].rotation_euler = (0, a * 0.25, 0)

    def state(frame, s):
        key_obj(spin, frame, rot=(0, s.get("rot", 0.0), 0), scale=(s.get("stretch", 1.0), 1.0, 1.0))
    return {"pose_fn": prop_pose_fn(state)}


def build_orbitbook(scene):
    cover = K.toon_material("OB_cover", "#4B3A6E", rim=0.7)
    paper = K.toon_material("OB_paper", "#E9DFC6", emission_hex="#C79BFF", emission=0.2, rim=0.0)
    cz = center_z(48)
    root = K.empty("OBOOK_ROOT", location=(0, 0, cz))
    K.box("spine", (0.06, 0.12, 0.46), (0, 0, 0), cover, root)
    hinges = []
    for side in (-1, 1):
        hinge = K.empty(f"hinge_{side:+d}", root, (0, 0, 0))
        K.box(f"cover_{side:+d}", (0.34, 0.03, 0.46), (0.17 * side, 0, 0), cover, hinge)
        K.box(f"pages_{side:+d}", (0.30, 0.05, 0.40), (0.16 * side, 0.03, 0), paper, hinge)
        hinges.append((hinge, side))

    def state(frame, s):
        for hinge, side in hinges:
            key_obj(hinge, frame, rot=(0, -side * s.get("flap", 0.0), 0))
    return {"pose_fn": prop_pose_fn(state)}


def generate_props(args):
    run_asset(args, "env_clockwork_gear_large", "env/gear_large.blend", (256, 256), OUT_CLOCK_ENV,
              build_gear(3.4, 18, "GL", 256), lambda _c: [("idle", dict(poses=[{"rot": 0.0}], fps=1, loop=True))],
              extra_meta=CENTER_PIVOT)
    run_asset(args, "env_clockwork_gear_small", "env/gear_small.blend", (128, 128), OUT_CLOCK_ENV,
              build_gear(1.65, 10, "GS", 128), lambda _c: [("idle", dict(poses=[{"rot": 0.0}], fps=1, loop=True))],
              extra_meta=CENTER_PIVOT)
    run_asset(args, "prp_checkpoint", "prp/checkpoint.blend", (64, 96), OUT_CHECKPOINT, build_checkpoint,
              lambda _c: [("unlit", dict(poses=[{"lit": False}], fps=1, loop=True)),
                          ("lit", dict(poses=[{"lit": True, "flicker": f, "phase": i * 1.6} for i, f in
                                              enumerate((1.0, 1.15, 0.92, 1.08))], fps=8, loop=True))])
    run_asset(args, "fx_inkbolt", "fx/inkbolt.blend", (48, 48), OUT_FX, build_inkbolt,
              lambda _c: [("idle", dict(poses=[{"rot": i * 30.0, "stretch": 1.0 + 0.1 * (i % 2)} for i in range(4)],
                                         fps=12, loop=True))], extra_meta=CENTER_PIVOT)
    run_asset(args, "fx_orbitbook", "fx/orbitbook.blend", (48, 48), OUT_FX, build_orbitbook,
              lambda _c: [("idle", dict(poses=[{"flap": f} for f in (10.0, 35.0, 60.0, 35.0)], fps=10, loop=True))],
              extra_meta=CENTER_PIVOT)


# ==================================================================================================
#  JEFE FINAL: THE MEMORY DEVOURER (sombras, cadenas y páginas ardientes)
# ==================================================================================================

BOSS_CELL = (352, 224)


def build_boss(scene):
    shadow = K.toon_material("MD_shadow", "#2C2040", emission_hex="#4A2470", emission=0.2, rim=1.0)
    shadow_far = K.toon_material("MD_shadow_far", "#241A33", shade=0.7, rim=0.5)
    ink = K.toon_material("MD_ink", "#150F20", emission_hex="#2B0F3A", emission=0.25, rim=0.6)
    bone = K.toon_material("MD_bone", "#B9AE98", rim=0.5)
    bone_far = K.toon_material("MD_bone_far", "#B9AE98", shade=0.7, rim=0.3)
    ember = K.flat_emissive("MD_ember", "#FF5A2A")
    eyes = K.flat_emissive("MD_eyes", "#FF3348")
    iron = K.toon_material("MD_iron", "#55536A", rim=0.8)
    page_mat = K.toon_material("MD_page", "#E9DFC6", emission_hex="#FF8A3A", emission=0.45, rim=0.0)
    flame = K.flat_emissive("MD_flame", "#FF7A2A")
    sigil = K.flat_emissive("MD_sigil", "#A86BEB")

    root = K.empty("DEVOURER_ROOT")
    rig = K.CutoutRig(root)
    core = rig.joint("core", root, (0, 0, 1.7))
    chest = rig.joint("chest", core, (0, 0, 0.1))
    neck = rig.joint("neck", chest, (0.28, 0, 1.75))
    jaw = rig.joint("jaw", neck, (0.30, 0, 0.10))

    for k, (x, y) in enumerate(((-0.5, 0.2), (0.0, -0.3), (0.45, 0.15), (-0.2, 0.4), (0.3, -0.1))):
        t1 = rig.joint(f"tail{k}a", core, (x * 0.7, y, -0.15))
        t2 = rig.joint(f"tail{k}b", t1, (0, 0, -0.85))
        K.prism_xz(f"tendril_{k}a", K.soft_outline([(-0.24, 0.05), (0.24, 0.05), (0.21, -0.45), (0.17, -0.90),
                                                     (-0.17, -0.90), (-0.21, -0.45)], sharp=(3, 4)), -0.2, 0.2, ink, t1)
        K.prism_xz(f"tendril_{k}b", K.soft_outline([(-0.17, 0.03), (0.17, 0.03), (0.06, -0.80), (0.0, -1.05),
                                                     (-0.08, -0.70)], sharp=(0, 1, 3)), -0.16, 0.16, ink, t2)

    K.lathe("abdomen", [(-0.15, 0.42), (0.10, 0.40), (0.40, 0.45), (0.66, 0.54)], shadow, chest, scale_xy=(0.95, 1.1))
    K.lathe("ribcage", [(0.60, 0.55), (0.85, 0.63), (1.15, 0.69), (1.45, 0.71), (1.65, 0.63), (1.76, 0.48)], shadow,
            chest, scale_xy=(0.92, 0.92), center_xy=(0.05, 0), offset_x=[0.0, 0.03, 0.06, 0.06, 0.04, 0.02])
    for i in range(4):
        z = 0.78 + i * 0.24
        rib = K.box(f"rib_{i}", (0.95 - i * 0.08, 0.05, 0.07), (0.05, -0.66, z), bone, chest)
        rib.rotation_euler = (0, math.radians(-8 + i * 4), 0)
        K.box(f"crack_{i}", (0.70 - i * 0.08, 0.02, 0.03), (0.08, -0.665, z + 0.12), ember, chest)
    K.sphere("heart", 0.18, (0.35, -0.55, 0.95), ember, chest, segments=10, rings=8)
    for side, y, mat in (("n", -0.72, shadow), ("f", 0.72, shadow_far)):
        K.sphere(f"pauldron_{side}", 0.36, (0.1, y, 1.55), mat, chest, scale=(1.2, 0.9, 0.8), cut_below=-0.1)
        for j in range(3):
            K.prism_xz(f"spike_{side}_{j}", [(-0.20 + j * 0.18, 1.70), (-0.08 + j * 0.18, 1.70),
                                              (-0.22 + j * 0.16, 2.15 - abs(j - 1) * 0.15)],
                       y - 0.05, y + 0.05, bone if side == "n" else bone_far, chest)

    K.sphere("shroud", 0.42, (-0.26, 0.24, 0.26), ink, neck, scale=(1.1, 0.8, 1.2))
    K.box("skull", (0.72, 0.60, 0.60), (0.14, 0, 0.30), bone, neck, taper=(0.8, 0.85), bevel=0.05)
    K.box("brow", (0.30, 0.60, 0.10), (0.30, 0, 0.46), shadow, neck)
    K.box("eye_n", (0.13, 0.05, 0.07), (0.40, -0.30, 0.34), eyes, neck)
    K.box("eye_f", (0.13, 0.05, 0.07), (0.40, 0.26, 0.34), eyes, neck)
    horn = [(0.0, 0.50), (0.16, 0.55), (0.06, 0.92), (-0.26, 1.28), (-0.58, 1.38), (-0.32, 1.12), (-0.16, 0.82)]
    K.prism_xz("horn_n", horn, -0.28, -0.18, bone, neck)
    K.prism_xz("horn_f", [(x - 0.08, z - 0.04) for x, z in horn], 0.18, 0.28, bone_far, neck)
    K.prism_xz("teeth_top", [(0.24, 0.08), (0.52, 0.08), (0.50, -0.02), (0.46, 0.04), (0.42, -0.04),
                             (0.38, 0.04), (0.34, -0.04), (0.30, 0.04), (0.26, -0.03)], -0.20, 0.20, bone, neck)
    K.box("jawbone", (0.48, 0.46, 0.14), (0.06, 0, -0.06), bone, jaw, taper=(0.8, 0.9))
    K.prism_xz("teeth_low", [(-0.12, 0.00), (0.30, 0.00), (0.28, 0.10), (0.24, 0.02), (0.20, 0.10), (0.16, 0.02),
                             (0.12, 0.10), (0.08, 0.02)], -0.18, 0.18, bone, jaw)

    # Rediseño (v2): corona de hueso sobre el cráneo, manto hecho jirones a la espalda, púas a lo largo
    # de la columna, ojos más grandes y runas violetas que laten en los brazos.
    for k in range(5):
        x = -0.18 + k * 0.10
        K.prism_xz(f"crown_{k}", [(x - 0.05, 0.56), (x + 0.05, 0.56), (x, 0.80 - abs(k - 2) * 0.07)],
                   -0.22, 0.22, bone, neck)
    K.box("crown_band", (0.62, 0.50, 0.08), (0.10, 0, 0.56), iron, neck, taper=(0.95, 0.95))
    K.box("eye_n_glow", (0.20, 0.04, 0.05), (0.38, -0.31, 0.34), eyes, neck)
    K.prism_xz("mantle", [(-0.30, 1.70), (-0.70, 1.60), (-1.00, 0.80), (-1.10, -0.40), (-0.90, -0.20),
                          (-0.86, -0.70), (-0.66, -0.30), (-0.56, -0.80), (-0.40, -0.20), (-0.30, 0.60)],
               0.30, 0.70, shadow_far, chest)
    K.prism_xz("mantle_trim", [(-0.30, 1.70), (-0.70, 1.60), (-0.72, 1.52), (-0.32, 1.62)], 0.29, 0.71, sigil, chest)
    for k in range(4):
        z = 0.70 + k * 0.30
        K.prism_xz(f"spine_{k}", [(-0.62, z), (-0.62, z + 0.14), (-0.92 + k * 0.03, z + 0.20)], -0.06, 0.06, bone, chest)

    def arm(side, y, mat, claw_mat):
        sh = rig.joint(f"sh_{side}", chest, (0.1, y, 1.50))
        el = rig.joint(f"el_{side}", sh, (0, 0, -1.25))
        hand = rig.joint(f"hand_{side}", el, (0, 0, -1.15))
        K.lathe(f"upper_{side}", [(0.05, 0.25), (-0.25, 0.28), (-0.60, 0.27), (-0.95, 0.22), (-1.25, 0.20)], mat, sh,
                offset_x=[0.0, 0.04, 0.05, 0.02, 0.0])
        K.lathe(f"fore_{side}", [(0.0, 0.21), (-0.25, 0.25), (-0.60, 0.24), (-0.95, 0.24), (-1.15, 0.28)], ink, el,
                offset_x=[0.0, -0.03, -0.02, 0.0, 0.0])
        K.cylinder(f"cuff_{side}", 0.29, 0.29, -0.55, -0.80, iron, el, segments=10)
        for k in range(3):
            K.box(f"arm_rune_{side}_{k}", (0.10, 0.03, 0.05), (0.06, -0.25 if side == "n" else 0.25, -0.20 - k * 0.12),
                  sigil, el)
        K.box(f"palm_{side}", (0.38, 0.30, 0.30), (0.04, 0, -0.10), mat, hand)
        for j, dx in enumerate((-0.10, 0.04, 0.17)):
            K.prism_xz(f"claw_{side}_{j}", [(dx - 0.05, -0.20), (dx + 0.05, -0.20), (dx + 0.16, -0.62)],
                       -0.05, 0.05, claw_mat, hand)
        return sh, el, hand

    sh_n, el_n, hand_n = arm("n", -0.80, shadow, bone)
    arm("f", 0.80, shadow_far, bone_far)
    claw_tip = K.empty("claw_tip", hand_n, (0.33, 0, -0.62))

    def chain(name, parent_joint_name, parent, location, links):
        joint = rig.joint(name, parent, location)
        for i in range(links):
            size = (0.10, 0.05, 0.16) if i % 2 == 0 else (0.06, 0.10, 0.14)
            K.box(f"{name}_link_{i}", size, (0, -0.02, -0.08 - i * 0.14), iron, joint)
        return joint

    chain("chain_n", "el_n", el_n, (0.0, -0.32, -0.70), 8)
    chain("chain_f", "el_f", rig.joints["el_f"], (0.0, 0.32, -0.70), 7)
    chain("chain_c", "chest", chest, (0.45, -0.70, 0.45), 6)

    pages = []
    for k in range(8):
        pg = K.empty(f"page_{k}", root)
        K.box(f"page_sheet_{k}", (0.30, 0.02, 0.40), (0, 0, 0), page_mat, pg)
        K.prism_xz(f"page_fire_{k}", [(-0.15, 0.18), (0.15, 0.18), (0.08, 0.32), (0.0, 0.42), (-0.08, 0.30)],
                   -0.02, 0.02, flame, pg)
        pages.append((pg, 2.2 + (k % 4) * 0.55))

    halo = K.empty("summon_halo", root, (0.0, 1.4, 2.6))
    for k in range(24):
        radial_box(f"halo_seg_{k}", (0.30, 0.04, 0.08), 2.3, k / 24 * 2 * math.pi, sigil, halo, tangent=True)
    for k in range(8):
        a0 = k / 8 * 2 * math.pi
        a1 = a0 + 3 * (2 * math.pi / 8)
        stroke(f"halo_star_{k}", (math.cos(a0) * 2.1, math.sin(a0) * 2.1), (math.cos(a1) * 2.1, math.sin(a1) * 2.1),
               0.07, sigil, halo, y=(-0.02, 0.02))

    light = K.add_point(scene, "heart_light", (0.6, -1.2, 2.6), 30.0, "#FF5A2A", 0.3)
    light.parent = root

    def fn(frame, index, pose):
        a = dict(pose.get("a", {}))
        sway = pose.get("sway", 0.0)
        a["chain_n"] = -(a.get("chest", 0.0) + a.get("sh_n", 0.0) + a.get("el_n", 0.0)) + sway
        a["chain_f"] = -(a.get("chest", 0.0) + a.get("sh_f", 0.0) + a.get("el_f", 0.0)) - sway
        a["chain_c"] = -a.get("chest", 0.0) + sway * 0.6
        ph = pose.get("tail_phase", 0.0)
        for k in range(5):
            a.setdefault(f"tail{k}a", 7.0 * math.sin(ph + k * 1.3))
            a.setdefault(f"tail{k}b", 12.0 * math.sin(ph + k * 1.3 + 1.0))
        rig.pose(frame, a, {"core": (pose.get("dx", 0.0), pose.get("bob", 0.0))},
                 root=pose.get("root", (0.0, 0.0)), lean=pose.get("lean", 0.0))
        bulk = pose.get("bulk", 1.0)
        key_obj(chest, frame, scale=(bulk, bulk, bulk))
        K.key_emission(eyes, frame, pose.get("eye_color", "#FF3348"), pose.get("eyes", 1.0))
        K.key_emission(ember, frame, "#FF5A2A", pose.get("ember", 1.0))
        light.data.energy = 30.0 * pose.get("ember", 1.0)
        light.data.keyframe_insert("energy", frame=frame)
        orbit, radius, rise = pose.get("orbit", 0.0), pose.get("page_r", 2.0), pose.get("rise", 0.0)
        for k, (pg, h) in enumerate(pages):
            ang = orbit + k / len(pages) * 2 * math.pi
            key_obj(pg, frame, loc=(0.1 + math.cos(ang) * radius, math.sin(ang) * 0.9,
                                    h + math.sin(ang * 2 + k) * 0.25 + rise * (k / len(pages))),
                    rot=(0, math.degrees(ang) * 0.3 + k * 20.0, 0))
        hs = pose.get("halo", 0.0)
        key_obj(halo, frame, rot=(0, pose.get("halo_rot", 0.0), 0), scale=(max(hs, 0.01),) * 3, visible=hs > 0.0)

    return {"rig": rig, "pose_fn": fn, "refs": {"shoulder": sh_n, "hand": hand_n, "tip": claw_tip}}


def boss_anims(_ctx):
    anims = []
    danger = "#FF2030"
    idle = []
    for i in range(6):
        s = math.sin(i / 6 * 2 * math.pi)
        idle.append({"bob": 0.09 * s, "sway": 6 * s, "tail_phase": i / 6 * 2 * math.pi, "eyes": 1.0 + 0.3 * s,
                     "ember": 0.85 + 0.2 * s, "orbit": i / 6 * (2 * math.pi / 8), "a": {
                         "chest": -6 + 2 * s, "neck": 8 + 3 * s, "jaw": -4 - 3 * max(0.0, s), "sh_n": 18 + 6 * s,
                         "el_n": 25, "sh_f": -12 - 6 * s, "el_f": 30}})
    anims.append(("idle", dict(poses=idle, fps=8, loop=True)))

    def slash(chest, neck, jaw, sh_n, el_n, **kw):
        pose = {"tail_phase": kw.pop("ph", 0.0), "a": {"chest": chest, "neck": neck, "jaw": jaw, "sh_n": sh_n,
                                                       "el_n": el_n, "sh_f": kw.pop("sh_f", 20),
                                                       "el_f": kw.pop("el_f", 40)}}
        pose.update(kw)
        return pose

    anims.append(("attack_slash", dict(fps=10, loop=False, durations=[0.16, 0.18, 0.06, 0.08, 0.12, 0.16], poses=[
        slash(10, 0, -10, -110, 40, eye_color=danger, eyes=1.8, ember=1.2, sway=-8, ph=0.5),
        slash(16, -4, -16, -150, 20, eye_color=danger, eyes=2.2, ember=1.4, lean=-4, sway=-12, ph=1.0),
        slash(-18, 12, -22, 40, 10, lean=6, dx=0.2, sway=10, eyes=1.6, ph=1.5),
        slash(-24, 14, -18, 85, 15, lean=6, dx=0.3, sway=14, ph=2.0, sh_f=-20),
        slash(-12, 10, -8, 50, 30, dx=0.15, sway=6, ph=2.5),
        slash(-6, 8, -4, 22, 25, sway=2, ph=3.0),
    ])))

    summon = []
    for i, (arm_up, halo, rise, eye) in enumerate(((90, 0.3, 0.2, 1.4), (150, 0.7, 0.7, 1.8), (168, 1.0, 1.2, 2.2),
                                                   (170, 1.1, 1.6, 2.4), (130, 0.9, 1.2, 1.8),
                                                   (60, 0.4, 0.4, 1.2))):
        summon.append({"tail_phase": i * 0.6, "eye_color": "#C080FF", "eyes": eye, "ember": 1.0 + halo * 0.6,
                       "halo": halo, "halo_rot": i * 20.0, "orbit": i * 0.35, "page_r": 2.0 + halo * 0.8,
                       "rise": rise, "sway": 4 * math.sin(i), "a": {
                           "chest": 8 if arm_up > 120 else 0, "neck": -10 if arm_up > 120 else 4,
                           "jaw": -20 if arm_up > 120 else -6, "sh_n": arm_up, "el_n": -10,
                           "sh_f": arm_up - 10, "el_f": -10}})
    anims.append(("summon", dict(poses=summon, fps=8, loop=False, durations=[0.14] * 6)))

    enrage = []
    for i, (dx, chest, jaw, bulk, ember, sh) in enumerate(((0.0, -20, -6, 1.0, 1.5, 10), (0.06, 10, -30, 1.05, 2.5, 70),
                                                           (-0.06, 16, -36, 1.1, 3.0, 80), (0.05, 12, -34, 1.14, 3.2, 85),
                                                           (0.0, 6, -20, 1.16, 2.6, 60), (0.0, 0, -10, 1.15, 2.0, 40))):
        enrage.append({"dx": dx, "bulk": bulk, "ember": ember, "eye_color": danger, "eyes": 1.5 + ember * 0.4,
                       "tail_phase": i * 0.9, "sway": 10 * math.sin(i * 1.7), "orbit": i * 0.5,
                       "page_r": 2.0 + (1.2 if 1 <= i <= 3 else 0.4), "a": {
                           "chest": chest, "neck": -chest * 0.5, "jaw": jaw, "sh_n": sh, "el_n": 90 if i == 0 else 20,
                           "sh_f": -sh, "el_f": 90 if i == 0 else 20}})
    anims.append(("enrage_transform", dict(poses=enrage, fps=8, loop=False,
                                           durations=[0.12, 0.12, 0.12, 0.14, 0.16, 0.22])))
    return anims


def boss_smear(scene, ctx, specs, all_frames):
    frames = specs["attack_slash"]["frames"]
    mat = K.flat_emissive("MD_smear", "#C23A55")
    obj = smear_arc("smear_boss", scene, ctx["refs"], frames[1], frames[2], sweep=150.0, mat=mat,
                    y=(-1.35, -1.30), width=0.7)
    show_only_on(obj, [frames[2]], all_frames)


def generate_boss(args):
    run_asset(args, "bos_memorydevourer", "bos/memorydevourer.blend", BOSS_CELL, OUT_BOSS, build_boss, boss_anims,
              after=boss_smear)


# ==================================================================================================
#  ALDEANOS DE OAKHAVEN (Herrero, Herbolaria, Aldeana y Anciano): mismo rig de túnica que el Archivero
# ==================================================================================================

VILLAGERS = {
    "npc_blacksmith": {"robe": "#4A3A34", "apron": "#2E2420", "skin": "#C89A7C", "hair": "#2A2020", "accent": "#8A8FA0",
                       "build": 1.18, "prop": "hammer", "beard": True, "headwear": None},
    "npc_herbalist": {"robe": "#4E6A4A", "apron": "#B9AF9C", "skin": "#E0C2AA", "hair": "#6A3A2A", "accent": "#8A5AA8",
                      "build": 0.95, "prop": "basket", "beard": False, "headwear": "shawl"},
    "npc_villager": {"robe": "#6A4A5A", "apron": "#D8CDB8", "skin": "#E8CDB8", "hair": "#3A2A28", "accent": "#C8283A",
                     "build": 0.92, "prop": None, "beard": False, "headwear": "kerchief"},
    "npc_elder": {"robe": "#4A4A5E", "apron": "#5A4C46", "skin": "#D2B8A4", "hair": "#E4E0D8", "accent": "#5A4128",
                  "build": 1.0, "prop": "cane", "beard": True, "headwear": "cap"},
}


def build_villager_factory(asset):
    cfg = VILLAGERS[asset]

    def build(scene):
        b = cfg["build"]
        tag = asset.split("_")[1][:3].upper()
        robe = K.toon_material(f"{tag}_robe", cfg["robe"], rim=0.7)
        robe_far = K.toon_material(f"{tag}_robe_far", cfg["robe"], shade=0.72, rim=0.4)
        apron = K.toon_material(f"{tag}_apron", cfg["apron"], rim=0.5)
        skin = K.toon_material(f"{tag}_skin", cfg["skin"], rim=0.4)
        hair = K.toon_material(f"{tag}_hair", cfg["hair"], rim=0.6)
        accent = K.toon_material(f"{tag}_accent", cfg["accent"], rim=0.6)
        eye = K.toon_material(f"{tag}_eye", "#1A1430", rim=0.0)
        wood = K.toon_material(f"{tag}_wood", "#5A4128", rim=0.4)
        iron = K.toon_material(f"{tag}_iron", "#5E5C70", rim=0.8)
        herb = K.toon_material(f"{tag}_herb", "#5E9A58", rim=0.5)

        root = K.empty(f"{asset.upper()}_ROOT")
        rig = K.CutoutRig(root)
        body = rig.joint("body", root, (0, 0, 0))
        top = 1.46
        K.prism_xz("robe", K.soft_outline([(0.24 * b, top), (-0.24 * b, top), (-0.40 * b, 0.0), (0.38 * b, 0.0)], 1, sharp=(2, 3)),
                   -0.28, 0.28, robe, body)
        K.prism_xz("apron", [(0.20 * b, 1.10), (0.0, 1.10), (0.06, 0.10), (0.34 * b, 0.10)], -0.30, -0.28, apron, body)
        K.box("belt", (0.52 * b, 0.6, 0.07), (0.0, 0.0, 1.02), accent if asset != "npc_blacksmith" else apron, body)
        chest = rig.joint("chest", body, (0.02, 0, top - 0.08))
        K.sphere("torso", 0.27 * b, (-0.02, 0, 0.02), robe, chest, scale=(1.0, 1.0, 0.75))
        head = rig.joint("head", chest, (0.08, 0, 0.30))
        K.sphere("face", 0.16, (0.04, 0, 0.06), skin, head, scale=(0.95, 1.0, 1.08))
        K.box("eye", (0.035, 0.03, 0.045), (0.14, -0.15, 0.09), eye, head)
        K.sphere("hair", 0.17, (-0.04, 0, 0.11), hair, head, scale=(1.0, 1.02, 0.95))
        K.sphere("nose", 0.035, (0.19, -0.02, 0.05), skin, head, segments=8, rings=6)
        if cfg["beard"]:
            K.prism_xz("beard", [(0.18, 0.02), (-0.02, 0.02), (0.02, -0.22), (0.12, -0.28), (0.20, -0.12)], -0.12, 0.12,
                       hair if asset == "npc_elder" else K.toon_material(f"{tag}_beard", "#3A2A24", rim=0.5), head)
        if cfg["headwear"] == "kerchief":
            K.sphere("kerchief", 0.18, (-0.03, 0, 0.13), accent, head, scale=(1.05, 1.06, 0.85), cut_below=0.0)
            K.prism_xz("kerchief_knot", [(-0.16, 0.10), (-0.30, 0.02), (-0.26, -0.06), (-0.14, 0.04)], -0.04, 0.04, accent, head)
        elif cfg["headwear"] == "shawl":
            K.sphere("shawl", 0.2, (-0.05, 0, 0.08), accent, head, scale=(1.05, 1.06, 1.1))
            K.prism_xz("shawl_drape", [(-0.18, 0.0), (0.02, -0.12), (0.10, -0.34), (-0.30, -0.36)], -0.2, 0.2, accent, head)
        elif cfg["headwear"] == "cap":
            K.sphere("cap", 0.17, (-0.04, 0, 0.16), accent, head, scale=(1.05, 1.05, 0.6), cut_below=0.0)

        def arm(side, y, mat):
            sh = rig.joint(f"sh_{side}", chest, (0.04, y, 0.0))
            el = rig.joint(f"el_{side}", sh, (0, 0, -0.30))
            hand = rig.joint(f"hand_{side}", el, (0, 0, -0.28))
            K.cylinder(f"sleeve_u_{side}", 0.08 * b, 0.09 * b, 0.02, -0.30, mat, sh, segments=8)
            K.cylinder(f"sleeve_l_{side}", 0.075 * b, 0.10 * b, 0.0, -0.26, mat, el, segments=8)
            K.sphere(f"hand_{side}", 0.06 * b, (0, 0, -0.03), skin, hand, segments=8, rings=6)
            return hand

        hand_n = arm("n", -0.26 * b, robe)
        arm("f", 0.26 * b, robe_far)
        prop = rig.joint("prop", hand_n, (0.0, 0, -0.04))
        if cfg["prop"] == "hammer":
            K.cylinder("hammer_handle", 0.03, 0.03, 0.05, -0.50, wood, prop, segments=6)
            K.box("hammer_head", (0.30, 0.14, 0.14), (0.05, 0, -0.52), iron, prop, bevel=0.02)
        elif cfg["prop"] == "basket":
            K.cylinder("basket", 0.17, 0.13, -0.12, -0.36, wood, prop, segments=10)
            K.box("basket_handle", (0.03, 0.03, 0.2), (0, 0, -0.06), wood, prop)
            for k, dx in enumerate((-0.08, 0.0, 0.09)):
                K.sphere(f"basket_herb_{k}", 0.07, (dx, 0, -0.12), herb, prop, segments=8, rings=5, scale=(1.0, 1.0, 0.7))
        elif cfg["prop"] == "cane":
            K.cylinder("cane", 0.03, 0.028, 0.05, -1.05, wood, prop, segments=6)

        def extra(_frame, _i, pose, a):
            # El objeto de la mano se mantiene vertical como el farol del Archivero.
            a["prop"] = -(a.get("chest", 0.0) + a.get("sh_n", 0.0) + a.get("el_n", 0.0)) + pose.get("swing", 0.0)

        return {"rig": rig, "pose_fn": float_pose_fn(rig, "body", extra)}

    return build


def villager_anims(_ctx):
    px = 1.0 / 32.0
    idle, talk = [], []
    for i in range(4):
        s = math.sin(i / 4 * 2 * math.pi)
        idle.append({"bob": px * (1 if i == 1 else 0), "swing": 3 * s, "a": {
            "chest": -4 + 2 * s, "head": 4 * s, "sh_n": 18, "el_n": 24 + 4 * s, "sh_f": -8, "el_f": 16}})
        talk.append({"bob": px * (i % 2), "swing": 6 * s, "a": {
            "chest": -2 + 3 * s, "head": 6 + 8 * s, "sh_n": 30 + 10 * s, "el_n": 40, "sh_f": -14 - 6 * s, "el_f": 50 + 10 * s}})
    return [("idle", dict(poses=idle, fps=5, loop=True)), ("talk", dict(poses=talk, fps=6, loop=True))]


def generate_villagers(args):
    for asset in VILLAGERS:
        run_asset(args, asset, f"npc/{asset.split('_')[1]}.blend", (128, 128), OUT_NPC,
                  build_villager_factory(asset), villager_anims)


# ==================================================================================================
#  JEFES DE ZONA (v1.0): EL GUARDIÁN DE LAS RAÍCES (Bosque) y EL AUTÓMATA DEL JURAMENTO (Scriptorium)
# ==================================================================================================

OUT_ROOTWARDEN = os.path.join(K.ART_DIR, "Sprites", "Bosses", "RootWarden")
OUT_OATHBREAKER = os.path.join(K.ART_DIR, "Sprites", "Bosses", "Oathbreaker")
ZONE_BOSS_CELL = (320, 224)

RW_THIGH, RW_SHIN, RW_SOLE = 0.60, 0.56, 0.16
RW_PELVIS = RW_THIGH + RW_SHIN + RW_SOLE


def build_rootwarden(scene):
    """Coloso de madera antigua y musgo: encorvado como un gorila, brazos de tronco que llegan al suelo,
    cornamenta de ramas, grietas y ojos ámbar. Sin oro: el acento es ámbar de savia y musgo."""
    def mats(far):
        shade = 0.7 if far else 1.0
        sfx = "_far" if far else ""
        return {
            "bark": K.toon_material("RW_bark" + sfx, "#5C4630", shade=shade, rim=0.7),
            "dark": K.toon_material("RW_dark" + sfx, "#382A1E", shade=shade, rim=0.5),
            "moss": K.toon_material("RW_moss" + sfx, "#56743A", shade=shade, rim=0.8),
            "lichen": K.toon_material("RW_lichen" + sfx, "#8AA455", shade=shade, rim=0.6),
        }

    near, far = mats(False), mats(True)
    eyes = K.flat_emissive("RW_eyes", "#FFB04F")
    sap = K.flat_emissive("RW_sap", "#E8902E", strength=0.9)
    root = K.empty("ROOTWARDEN_ROOT")
    root.scale = (1.5, 1.5, 1.5)  # coloso: el triple que el Guardián (pose() no toca la escala)
    rig = K.CutoutRig(root)
    pelvis = rig.joint("pelvis", root, (0, 0, RW_PELVIS))
    chest = rig.joint("chest", pelvis, (0, 0, 0.08))
    head = rig.joint("head", chest, (0.62, 0, 1.55))

    # Tronco: barril de corteza inclinado hacia delante, con placas y vetas.
    K.lathe("hips", [(-0.30, 0.40), (-0.05, 0.46), (0.20, 0.50)], near["bark"], pelvis, scale_xy=(0.9, 1.0))
    K.lathe("trunk", [(0.10, 0.50), (0.45, 0.62), (0.85, 0.74), (1.20, 0.78), (1.50, 0.66), (1.70, 0.44)],
            near["bark"], chest, scale_xy=(0.95, 0.9), offset_x=[0.0, 0.08, 0.18, 0.28, 0.36, 0.42])
    for k, (x, z, w, h) in enumerate(((0.10, 0.55, 0.36, 0.22), (0.30, 0.95, 0.40, 0.24), (0.05, 1.25, 0.30, 0.20))):
        K.box(f"bark_plate_{k}", (w, 0.08, h), (x, -0.62, z), near["dark"], chest, taper=(0.8, 1.0), bevel=0.02)
    for k, (p0, p1) in enumerate((((-0.05, 0.40), (0.15, 0.85)), ((0.35, 0.70), (0.25, 1.10)), ((0.15, 1.05), (0.45, 1.35)))):
        stroke(f"sap_vein_{k}", p0, p1, 0.05, sap, chest, y=(-0.70, -0.66))
    # Joroba de musgo y líquenes sobre los hombros.
    K.sphere("moss_hump", 0.62, (0.05, 0, 1.55), near["moss"], chest, scale=(1.25, 1.0, 0.55), cut_below=-0.1)
    for k, (x, z) in enumerate(((-0.35, 1.62), (0.10, 1.80), (0.45, 1.70), (-0.10, 1.40))):
        K.sphere(f"lichen_{k}", 0.16, (x, -0.42, z), near["lichen"], chest, scale=(1.2, 0.6, 0.7), segments=8, rings=5)
    for k in range(5):
        x = -0.45 + k * 0.22
        stroke(f"moss_drip_{k}", (x, 1.42), (x - 0.04, 1.10 - 0.08 * (k % 2)), 0.07, near["moss"], chest, y=(-0.55, -0.50))

    # Cabeza: tocón con hocico, ojos ámbar en hendiduras y cornamenta de ramas secas.
    K.box("skull", (0.62, 0.56, 0.50), (0.10, 0, 0.05), near["bark"], head, taper=(0.8, 0.9), bevel=0.05)
    K.box("brow", (0.58, 0.60, 0.14), (0.16, 0, 0.24), near["dark"], head, taper=(1.0, 0.9))
    K.prism_xz("jaw", [(-0.12, -0.12), (0.46, -0.10), (0.40, -0.34), (0.00, -0.30)], -0.24, 0.24, near["dark"], head)
    K.box("eye", (0.12, 0.04, 0.07), (0.30, -0.29, 0.10), eyes, head)
    K.box("eye_glow", (0.20, 0.03, 0.04), (0.28, -0.30, 0.10), eyes, head)
    for side, y, m in (("n", -0.20, near), ("f", 0.20, far)):
        base = (-0.05, 0.26)
        stroke(f"antler_{side}_0", base, (-0.30, 0.90), 0.09, m["dark"], head, y=(y - 0.03, y + 0.03))
        stroke(f"antler_{side}_1", (-0.18, 0.58), (-0.55, 0.78), 0.06, m["dark"], head, y=(y - 0.03, y + 0.03))
        stroke(f"antler_{side}_2", (-0.26, 0.78), (-0.10, 1.10), 0.05, m["dark"], head, y=(y - 0.03, y + 0.03))
        stroke(f"antler_{side}_3", (-0.30, 0.90), (-0.48, 1.18), 0.045, m["dark"], head, y=(y - 0.03, y + 0.03))
    K.sphere("head_moss", 0.26, (-0.05, 0, 0.28), near["moss"], head, scale=(1.3, 1.0, 0.5), cut_below=-0.05)
    for obj in head.children:
        if obj.type == "MESH":
            obj.scale = (1.25, 1.25, 1.25)
            obj.location = obj.location * 1.25

    def arm(side, y, m):
        sh = rig.joint(f"sh_{side}", chest, (0.30, y, 1.38))
        el = rig.joint(f"el_{side}", sh, (0, 0, -0.95))
        hand = rig.joint(f"hand_{side}", el, (0, 0, -0.88))
        K.sphere(f"shoulder_{side}", 0.36, (0, 0, 0.02), m["moss"], sh, scale=(1.1, 0.9, 0.9), cut_below=-0.12)
        K.lathe(f"upper_{side}", [(0.0, 0.26), (-0.30, 0.30), (-0.62, 0.27), (-0.95, 0.22)], m["bark"], sh,
                offset_x=[0.0, 0.03, 0.04, 0.0])
        K.lathe(f"fore_{side}", [(0.0, 0.22), (-0.25, 0.28), (-0.60, 0.32), (-0.88, 0.30)], m["bark"], el,
                offset_x=[0.0, 0.02, 0.03, 0.02])
        K.box(f"fist_{side}", (0.52, 0.44, 0.36), (0.04, 0, -0.12), m["dark"], hand, taper=(0.9, 1.0), bevel=0.04)
        for j, (dx, dz) in enumerate(((0.26, -0.36), (0.08, -0.42), (-0.12, -0.38))):
            stroke(f"root_finger_{side}_{j}", (dx * 0.5, -0.20), (dx, dz), 0.08, m["dark"], hand, y=(y * 0.02 - 0.05, y * 0.02 + 0.05))
        for j in range(3):
            stroke(f"hanging_root_{side}_{j}", (-0.18 + j * 0.12, -0.40 - j * 0.12), (-0.30 + j * 0.08, -0.80 - j * 0.14),
                   0.04, m["moss"], el, y=(-0.02, 0.02))
        return hand

    arm("n", -0.62, near)
    arm("f", 0.62, far)

    def leg(side, y, m):
        hip = rig.joint(f"hip_{side}", pelvis, (0, y, 0))
        knee = rig.joint(f"knee_{side}", hip, (0, 0, -RW_THIGH))
        ank = rig.joint(f"ank_{side}", knee, (0, 0, -RW_SHIN))
        K.lathe(f"thigh_{side}", [(0.05, 0.30), (-0.20, 0.32), (-0.45, 0.27), (-0.60, 0.24)], m["bark"], hip,
                offset_x=[0.0, 0.03, 0.02, 0.0])
        K.lathe(f"shin_{side}", [(0.0, 0.24), (-0.25, 0.26), (-0.45, 0.30), (-0.56, 0.32)], m["bark"], knee)
        K.prism_xz(f"foot_{side}", K.soft_outline([(-0.34, 0.0), (0.50, 0.0), (0.56, -0.16), (-0.40, -0.16)], sharp=(1, 2)),
                   -0.30 if side == "n" else -0.26, 0.30, m["dark"], ank)
        for j, dx in enumerate((0.48, 0.30, -0.36)):
            stroke(f"root_toe_{side}_{j}", (dx * 0.8, -0.10), (dx + (0.18 if dx > 0 else -0.16), -0.16), 0.06,
                   m["dark"], ank, y=(-0.04, 0.04))

    leg("n", -0.28, near)
    leg("f", 0.28, far)

    def fn(frame, index, pose):
        hot = pose.get("danger", False)
        K.key_emission(eyes, frame, K.PALETTE["danger"] if hot else "#FFB04F", 2.0 if hot else 1.2)
        K.key_emission(sap, frame, "#FF6A2A" if hot else "#E8902E", pose.get("sap", 0.9))
        base(frame, index, pose)

    base = legged_pose_fn(rig, "pelvis", RW_THIGH, RW_SHIN, RW_SOLE)
    return {"rig": rig, "pose_fn": fn}


def rootwarden_anims(_ctx):
    anims = []
    idle = []
    for i in range(4):
        b = (0, 1, 2, 1)[i]
        idle.append({"dz": -0.025 * b, "sap": 0.8 + 0.15 * b, "a": {
            "chest": -24 + b, "head": 16 - b, "sh_n": 34 - b * 2, "el_n": 18 + b * 3, "sh_f": 14 - b * 2, "el_f": 20 + b * 3,
            "hip_n": 24 + b, "knee_n": -38 - b * 2, "hip_f": -4 + b, "knee_f": -30 - b * 2}})
    anims.append(("idle", dict(poses=idle, fps=5, loop=True)))

    def slam(chest, head, sh, el, hip_n, knee_n, hip_f, knee_f, **kw):
        pose = {"a": {"chest": chest, "head": head, "sh_n": sh, "el_n": el, "sh_f": sh - 12, "el_f": el,
                      "hip_n": hip_n, "knee_n": knee_n, "hip_f": hip_f, "knee_f": knee_f}}
        pose.update(kw)
        return pose

    anims.append(("slam_roots", dict(fps=10, loop=False, durations=[0.16, 0.22, 0.24, 0.06, 0.18, 0.2], poses=[
        slam(-10, 10, 120, 40, 20, -40, 0, -30, danger=True, sap=1.4),
        slam(6, 4, 175, 30, 16, -34, -6, -26, danger=True, sap=1.8, dz=0.05),
        slam(14, 0, 195, 20, 14, -30, -8, -24, danger=True, sap=2.0, dz=0.08),
        slam(-46, 30, 70, 10, 44, -86, 18, -70, sap=2.2, lean=-4),
        slam(-52, 34, 40, 6, 48, -92, 22, -76, sap=1.6, lean=-5),
        slam(-34, 22, 24, 12, 32, -58, 6, -44, sap=1.0),
    ])))

    charge = []
    for i, (hn, kn, hf, kf) in enumerate(((46, -40, -30, -20), (10, -80, 0, -60), (-30, -20, 46, -40), (0, -60, 10, -80))):
        charge.append({"lean": -8, "danger": i % 2 == 0, "sap": 1.4, "dz": 0.04 * (i % 2), "a": {
            "chest": -58, "head": 44, "sh_n": -40 + hf * 0.5, "el_n": 30, "sh_f": -30 + hn * 0.5, "el_f": 30,
            "hip_n": hn, "knee_n": kn, "hip_f": hf, "knee_f": kf}})
    anims.append(("charge", dict(poses=charge, fps=12, loop=True)))

    anims.append(("hurt", dict(fps=8, loop=False, durations=[0.08, 0.16, 0.3], poses=[
        {"lean": 6, "sap": 0.4, "a": {"chest": 4, "head": 30, "sh_n": 60, "el_n": 50, "sh_f": 50, "el_f": 50,
                                       "hip_n": 10, "knee_n": -30, "hip_f": -16, "knee_f": -20}},
        {"lean": 8, "sap": 0.3, "dx": -0.1, "a": {"chest": 10, "head": 36, "sh_n": 80, "el_n": 60, "sh_f": 70, "el_f": 60,
                                                   "hip_n": 4, "knee_n": -26, "hip_f": -20, "knee_f": -18}},
        {"lean": 2, "sap": 0.3, "dz": -0.12, "a": {"chest": -40, "head": -10, "sh_n": 6, "el_n": 4, "sh_f": 0, "el_f": 4,
                                                    "hip_n": 40, "knee_n": -80, "hip_f": 20, "knee_f": -72}},
    ])))
    return anims


def generate_rootwarden(args):
    run_asset(args, "bos_rootwarden", "bos/rootwarden.blend", ZONE_BOSS_CELL, OUT_ROOTWARDEN, build_rootwarden,
              rootwarden_anims)


SPIKE_CELL = (64, 96)


def build_rootspike(scene):
    """Raíz que brota del suelo (fx del Guardián de las Raíces): púa de corteza con ramitas y tierra."""
    bark = K.toon_material("RS_bark", "#5C4630", rim=0.7)
    dark = K.toon_material("RS_dark", "#382A1E", rim=0.5)
    sap = K.flat_emissive("RS_sap", "#E8902E", strength=0.8)
    root = K.empty("SPIKE_ROOT")
    grow = K.empty("grow", root, (0, 0, 0))
    K.prism_xz("spike", K.soft_outline([(-0.30, 0.0), (0.30, 0.0), (0.20, 0.9), (0.06, 2.3), (0.0, 2.6), (-0.10, 2.0),
                                        (-0.22, 0.9)], sharp=(4,)), -0.12, 0.12, bark, grow)
    stroke("vein", (0.0, 0.2), (0.03, 1.9), 0.05, sap, grow, y=(-0.15, -0.13))
    for k, (p0, p1) in enumerate((((0.12, 0.8), (0.45, 1.25)), ((-0.12, 1.3), (-0.42, 1.7)), ((0.05, 1.7), (0.28, 2.0)))):
        stroke(f"twig_{k}", p0, p1, 0.06, dark, grow)
    dirt = K.empty("dirt", root, (0, 0, 0))
    for k, x in enumerate((-0.6, -0.35, 0.35, 0.6)):
        K.box(f"clod_{k}", (0.18, 0.2, 0.12), (x, 0, 0.06), dark, dirt, taper=(0.7, 0.8))

    def state(frame, s):
        h = s.get("h", 1.0)
        key_obj(grow, frame, scale=(1.0 - 0.15 * (1.0 - h), 1.0, max(0.02, h)), loc=(0, 0, 0))
        key_obj(dirt, frame, loc=(0, 0, 0.12 * s.get("burst", 0.0)), scale=(1.0 + 0.4 * s.get("burst", 0.0), 1, 1))
    return {"pose_fn": prop_pose_fn(state)}


def generate_rootspike(args):
    run_asset(args, "fx_rootspike", "fx/rootspike.blend", SPIKE_CELL, OUT_FX, build_rootspike,
              lambda _c: [("emerge", dict(poses=[{"h": 0.2, "burst": 1.0}, {"h": 0.65, "burst": 0.7},
                                                 {"h": 1.08, "burst": 0.3}, {"h": 1.0, "burst": 0.0}],
                                          fps=20, loop=False))])


OB_THIGH, OB_SHIN, OB_SOLE = 0.62, 0.60, 0.16
OB_PELVIS = OB_THIGH + OB_SHIN + OB_SOLE


def build_oathbreaker(scene):
    """Armadura gigante vacía: mandoble en el brazo cercano, escudo torre de bronce en el lejano, visor con
    un resplandor azul frío. Tabardo granate roto y cadenas de juramento rotas colgando del cinto."""
    def mats(far):
        shade = 0.7 if far else 1.0
        sfx = "_far" if far else ""
        return {
            "steel": K.toon_material("OB_steel" + sfx, "#737A90", shade=shade, rim=0.9),
            "dark": K.toon_material("OB_dark" + sfx, "#3E4254", shade=shade, rim=0.6),
            "bronze": K.toon_material("OB_bronze" + sfx, "#9A7442", shade=shade, rim=0.7),
            "cloth": K.toon_material("OB_cloth" + sfx, "#5A2532", shade=shade, rim=0.4),
        }

    near, far = mats(False), mats(True)
    visor = K.flat_emissive("OB_visor", "#8FB4FF")
    rune = K.flat_emissive("OB_rune", "#6E8FE0", strength=0.8)
    root = K.empty("OATHBREAKER_ROOT")
    root.scale = (1.3, 1.3, 1.3)
    rig = K.CutoutRig(root)
    pelvis = rig.joint("pelvis", root, (0, 0, OB_PELVIS))
    chest = rig.joint("chest", pelvis, (0, 0, 0.10))
    head = rig.joint("head", chest, (0.10, 0, 1.42))

    K.box("faulds", (0.70, 0.80, 0.40), (0, 0, -0.12), near["steel"], pelvis, taper=(0.85, 0.9), bevel=0.03)
    K.box("belt", (0.76, 0.84, 0.10), (0, 0, 0.06), near["bronze"], pelvis)
    K.prism_xz("tabard", [(-0.10, 0.0), (0.34, 0.0), (0.30, -0.75), (0.18, -0.62), (0.08, -0.80), (-0.06, -0.66)],
               -0.44, -0.40, near["cloth"], pelvis)
    for k in range(3):
        stroke(f"chain_{k}", (-0.30 + k * 0.08, 0.02), (-0.36 + k * 0.10, -0.40 - k * 0.1), 0.05, near["dark"], pelvis,
               y=(-0.45, -0.41))
    K.box("cuirass", (0.86, 0.90, 1.02), (0.04, 0, 0.56), near["steel"], chest, taper=(1.18, 1.05), bevel=0.05)
    K.box("plackart", (0.60, 0.04, 0.42), (0.10, -0.47, 0.40), near["dark"], chest, taper=(0.8, 1.0))
    K.box("gorget", (0.60, 0.70, 0.16), (0.06, 0, 1.18), near["bronze"], chest, taper=(0.9, 0.9))
    stroke("oath_rune_v", (0.10, 0.50), (0.10, 0.92), 0.05, rune, chest, y=(-0.50, -0.48))
    stroke("oath_rune_h", (-0.04, 0.80), (0.24, 0.80), 0.05, rune, chest, y=(-0.50, -0.48))
    stroke("oath_crack", (0.24, 0.92), (0.02, 0.56), 0.035, near["dark"], chest, y=(-0.52, -0.50))

    K.box("helm", (0.44, 0.44, 0.52), (0.04, 0, 0.18), near["steel"], head, taper=(0.85, 0.9), bevel=0.04)
    K.box("helm_brow", (0.48, 0.48, 0.08), (0.06, 0, 0.30), near["bronze"], head)
    K.box("visor_slit", (0.18, 0.04, 0.045), (0.18, -0.23, 0.22), visor, head)
    K.box("visor_glow", (0.26, 0.03, 0.03), (0.16, -0.24, 0.22), visor, head)
    K.prism_xz("crest", K.soft_outline([(-0.05, 0.44), (0.10, 0.44), (-0.10, 0.80), (-0.40, 0.86), (-0.30, 0.66)],
                                       sharp=(0, 1)), -0.04, 0.04, near["cloth"], head)

    def arm(side, y, m):
        sh = rig.joint(f"sh_{side}", chest, (0.04, y, 1.00))
        el = rig.joint(f"el_{side}", sh, (0, 0, -0.56))
        hand = rig.joint(f"hand_{side}", el, (0, 0, -0.52))
        K.sphere(f"pauldron_{side}", 0.30, (0, 0, 0.04), m["steel"], sh, scale=(1.25, 0.95, 0.9), cut_below=-0.08)
        K.box(f"pauldron_rim_{side}", (0.66, 0.50, 0.05), (0, 0, -0.06), m["bronze"], sh)
        K.lathe(f"upper_{side}", [(-0.08, 0.15), (-0.30, 0.16), (-0.56, 0.14)], m["dark"], sh)
        K.lathe(f"vambrace_{side}", [(0.0, 0.15), (-0.20, 0.17), (-0.44, 0.16), (-0.52, 0.18)], m["steel"], el)
        K.box(f"gauntlet_{side}", (0.24, 0.22, 0.22), (0.02, 0, -0.06), m["steel"], hand, bevel=0.03)
        return hand

    hand_n = arm("n", -0.50, near)
    hand_f = arm("f", 0.50, far)

    sword = rig.joint("sword", hand_n, (0, 0, -0.06))
    K.box("grip", (0.07, 0.07, 0.34), (0, 0, 0.12), near["dark"], sword)
    K.box("pommel", (0.12, 0.10, 0.10), (0, 0, 0.32), near["bronze"], sword)
    K.box("quillon", (0.46, 0.10, 0.08), (0, 0, -0.06), near["bronze"], sword, taper=(1.0, 0.7))
    K.prism_xz("greatblade", [(-0.11, -0.10), (0.11, -0.10), (0.10, -1.40), (0.0, -1.62), (-0.10, -1.40)],
               -0.03, 0.03, near["steel"], sword)
    stroke("fuller", (0.0, -0.20), (0.0, -1.28), 0.04, near["dark"], sword, y=(-0.04, -0.035))
    blade_tip = K.empty("blade_tip", sword, (0, 0, -1.62))

    shield = rig.joint("shield", hand_f, (0.10, 0, 0))
    outline = K.soft_outline([(-0.30, 0.80), (0.30, 0.80), (0.34, -0.50), (0.0, -0.95), (-0.34, -0.50)], sharp=(0, 1, 3))
    K.prism_xz("tower_shield", outline, -0.62, -0.52, far["bronze"], shield)
    K.prism_xz("shield_face", [(x * 0.8, z * 0.8 - 0.02) for x, z in outline], -0.635, -0.62, near["bronze"], shield)
    stroke("shield_boss_v", (0.0, 0.62), (0.0, -0.70), 0.08, near["dark"], shield, y=(-0.65, -0.635))
    stroke("shield_boss_h", (-0.24, 0.20), (0.24, 0.20), 0.08, near["dark"], shield, y=(-0.65, -0.635))
    K.sphere("shield_umbo", 0.11, (0.0, -0.66, 0.20), near["steel"], shield, scale=(1, 0.5, 1), segments=8, rings=5)

    def leg(side, y, m):
        hip = rig.joint(f"hip_{side}", pelvis, (0, y, 0))
        knee = rig.joint(f"knee_{side}", hip, (0, 0, -OB_THIGH))
        ank = rig.joint(f"ank_{side}", knee, (0, 0, -OB_SHIN))
        K.lathe(f"cuisse_{side}", [(0.0, 0.19), (-0.30, 0.20), (-0.62, 0.16)], m["steel"], hip)
        K.sphere(f"poleyn_{side}", 0.14, (0.08, 0, -0.62), m["bronze"], hip, scale=(1.0, 1.0, 0.8), segments=8, rings=5)
        K.lathe(f"greave_{side}", [(0.0, 0.15), (-0.30, 0.17), (-0.60, 0.14)], m["steel"], knee)
        K.box(f"sabaton_{side}", (0.48, 0.26, 0.16), (0.10, 0, -OB_SOLE / 2), m["dark"], ank, taper=(0.8, 1.0))

    leg("n", -0.22, near)
    leg("f", 0.22, far)

    def fn(frame, index, pose):
        a = dict(pose.get("a", {}))
        a["sword"] = a.pop("blade", 70.0) - (a.get("chest", 0.0) + a.get("sh_n", 0.0) + a.get("el_n", 0.0))
        a["shield"] = a.pop("guard", 0.0) - (a.get("chest", 0.0) + a.get("sh_f", 0.0) + a.get("el_f", 0.0))
        hot = pose.get("danger", False)
        dim = pose.get("dim", 1.0)
        K.key_emission(visor, frame, K.PALETTE["danger"] if hot else "#8FB4FF", (2.0 if hot else 1.2) * dim)
        K.key_emission(rune, frame, "#6E8FE0", 0.8 * dim)
        p = dict(pose)
        p["a"] = a
        base(frame, index, p)

    base = legged_pose_fn(rig, "pelvis", OB_THIGH, OB_SHIN, OB_SOLE)
    return {"rig": rig, "pose_fn": fn, "refs": {"shoulder": rig.joints["sh_n"], "hand": hand_n, "tip": blade_tip}}


def oathbreaker_anims(_ctx):
    anims = []

    def pose(chest, head, sh_n, el_n, blade, sh_f, el_f, guard, hip_n, knee_n, hip_f, knee_f, **kw):
        p = {"a": {"chest": chest, "head": head, "sh_n": sh_n, "el_n": el_n, "blade": blade, "sh_f": sh_f,
                   "el_f": el_f, "guard": guard, "hip_n": hip_n, "knee_n": knee_n, "hip_f": hip_f, "knee_f": knee_f}}
        p.update(kw)
        return p

    idle = []
    for i in range(4):
        b = (0, 1, 2, 1)[i]
        idle.append(pose(-6, 4, 20 - b, 50 + b * 2, 62 + b, 50, 40, 0, 20 + b, -30 - b * 2, -10 + b, -22 - b * 2,
                         dz=-0.02 * b))
    anims.append(("idle", dict(poses=idle, fps=5, loop=True)))

    anims.append(("shield_block", dict(fps=10, loop=False, durations=[0.06, 0.12, 0.2], poses=[
        pose(-14, 8, 10, 40, 40, 70, 30, 0, 30, -50, -6, -40),
        pose(-4, 12, 6, 40, 36, 60, 40, -8, 24, -46, -14, -34, dx=-0.10),
        pose(-12, 8, 12, 44, 44, 68, 32, 0, 28, -48, -8, -40, dx=-0.04),
    ])))

    anims.append(("heavy_slash", dict(fps=10, loop=False, durations=[0.2, 0.26, 0.24, 0.06, 0.14, 0.2], poses=[
        pose(4, 6, 130, 50, 170, 40, 40, 6, 18, -30, -14, -20, danger=True),
        pose(12, 10, 160, 60, 220, 30, 40, 10, 14, -26, -20, -16, danger=True, lean=3),
        pose(16, 10, 168, 56, 232, 24, 40, 12, 12, -22, -22, -14, danger=True, lean=4),
        pose(-30, -6, 70, 10, 90, 40, 40, -10, 50, -70, -8, -40, lean=-6, dx=0.25),
        pose(-38, -8, 40, 6, 58, 44, 40, -14, 56, -82, -4, -50, lean=-6, dx=0.3),
        pose(-16, 0, 24, 40, 60, 50, 40, 0, 30, -50, -10, -30, dx=0.1),
    ])))

    anims.append(("leap_smash", dict(fps=10, loop=False, durations=[0.18, 0.2, 0.22, 0.2, 0.08, 0.3], poses=[
        pose(-26, 14, 0, 40, 40, 60, 30, 0, 60, -110, 40, -100, danger=True),
        pose(10, 10, 160, 40, 200, 80, 30, 0, 20, -50, -20, -40, ground=False, dz=0.5, danger=True),
        pose(16, 6, 190, 30, 225, 90, 20, 0, 40, -80, 10, -60, ground=False, dz=0.8),
        pose(-20, 0, 110, 10, 120, 70, 30, 0, 50, -90, 20, -80, ground=False, dz=0.4),
        pose(-44, -10, 50, 0, 40, 60, 30, 0, 74, -128, 50, -120, lean=-4),
        pose(-30, -4, 30, 20, 50, 60, 30, 0, 54, -100, 30, -90),
    ])))

    anims.append(("guard_break", dict(fps=8, loop=False, durations=[0.08, 0.14, 0.2, 0.4], poses=[
        pose(8, 20, 40, 60, 80, 140, 40, 60, 10, -24, -20, -16, lean=6, dim=0.5),
        pose(14, 26, 60, 70, 100, 170, 30, 90, 0, -20, -30, -14, lean=8, dx=-0.15, dim=0.3),
        pose(-34, -20, 10, 20, 30, 20, 10, -40, 40, -80, 20, -70, dz=-0.1, dim=0.2),
        pose(-40, -24, 4, 10, 20, 10, 6, -50, 46, -90, 26, -80, dz=-0.14, dim=0.15),
    ])))
    return anims


def oathbreaker_smear(scene, ctx, specs, all_frames):
    frames = specs["heavy_slash"]["frames"]
    mat = K.flat_emissive("OB_smear", "#B8C8FF")
    obj = smear_arc("smear_oathbreaker", scene, ctx["refs"], frames[2], frames[3], sweep=140.0, mat=mat,
                    y=(-1.10, -1.05), width=0.45)
    show_only_on(obj, [frames[3]], all_frames)


def generate_oathbreaker(args):
    run_asset(args, "bos_oathbreaker", "bos/oathbreaker.blend", ZONE_BOSS_CELL, OUT_OATHBREAKER, build_oathbreaker,
              oathbreaker_anims, after=oathbreaker_smear)


# ==================================================================================================

GENERATORS = {
    "keeper": generate_keeper, "sentinel": generate_sentinel, "tome": generate_tome,
    "seal": generate_seal, "specter": generate_specter, "gargoyle": generate_gargoyle,
    "archivist": generate_archivist, "echo": generate_echo, "items": generate_items,
    "props": generate_props, "boss": generate_boss, "amulet": generate_amulet, "loot": generate_loot,
    "villagers": generate_villagers, "rootwarden": generate_rootwarden, "rootspike": generate_rootspike,
    "oathbreaker": generate_oathbreaker,
}


def main():
    args = parse_args()
    R.PIXEL_SCALE = max(1, args.scale)
    targets = [t.strip() for t in args.only.split(",") if t.strip()]
    for target in targets:
        print(f"[KOM] === {target} ===")
        GENERATORS[target](args)
    print("[KOM] Listo.")


if __name__ == "__main__":
    main()
