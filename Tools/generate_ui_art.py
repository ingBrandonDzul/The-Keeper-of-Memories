"""
The Keeper of Memories — arte 2D en pixel art generado por código (Python 3 + Pillow).

Salida en Assets/_Project/Art/UI/ (y fondos de nivel en Art/Sprites/Environment/):
  Menú y UI       ui_menu_background (640×360: el Castillo-Biblioteca bajo la luna llena),
                  ui_button_normal / _hover / _pressed (botón gótico 9-slice), ui_panel_frame (9-slice),
                  ui_title_ornament, ui_rune_circle, ui_vignette, ui_hud_frame, ui_white
  Íconos HUD      icon_backdash, icon_doublejump, icon_glide, icon_airdash, icon_resonance,
                  icon_memory, icon_level, icon_heart
  Cinemática      intro_01_tree, intro_02_devourer, intro_03_awakening, intro_04_promise (320×180)
  Niveles         env_clockwork_bg_far, env_sanctum_bg_far, env_dawn_bg_far (640×384, repetibles en X),
                  env_whispering_tree (árbol del epílogo), fx_leaf_a / fx_leaf_b, fx_mote

Reglas del pipeline: sin antialiasing (las primitivas de Pillow ya dibujan píxel duro), alfa binario,
paleta gótica de BLENDER_PIPELINE.md §4 y degradados con tramado ordenado (Bayer 4×4) en vez de mezcla.

Uso: python Tools/generate_ui_art.py
"""

import math
import os
import random

from PIL import Image, ImageDraw

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
UI = os.path.join(ROOT, "Assets", "_Project", "Art", "UI")
ICONS = os.path.join(UI, "Icons")
STORY = os.path.join(UI, "Story")
ENV = os.path.join(ROOT, "Assets", "_Project", "Art", "Sprites", "Environment")

BAYER = [[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]

P = {
    "outline": (11, 10, 18), "night0": (8, 7, 18), "night1": (20, 16, 40), "night2": (38, 32, 72),
    "night3": (62, 58, 108), "moon": (222, 228, 240), "moon_shade": (170, 182, 210), "moonglow": (143, 168, 216),
    "stone0": (14, 12, 24), "stone1": (26, 22, 40), "stone2": (40, 34, 58), "stone3": (60, 54, 84),
    "candle": (255, 176, 80), "candle2": (255, 220, 150), "gold": (232, 196, 104), "gold_dark": (150, 116, 52),
    "ink": (43, 15, 58), "danger": (176, 38, 58), "silver": (169, 184, 207), "violet": (168, 107, 235),
    "teal": (143, 227, 208), "ribbon": (208, 72, 88), "leaf0": (20, 34, 40), "leaf1": (34, 56, 60),
    "leaf2": (58, 86, 80), "parch": (233, 223, 198),
}


def save(img, folder, name):
    os.makedirs(folder, exist_ok=True)
    path = os.path.join(folder, name + ".png")
    img.save(path)
    print(f"[KOM] {os.path.relpath(path, ROOT)} {img.size[0]}x{img.size[1]}")


def lerp(a, b, t):
    return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(3))


def dither_gradient(img, box, stops, vertical=True):
    """Degradado por bandas con tramado Bayer: stops = [(t, color)] ordenados."""
    x0, y0, x1, y1 = box
    px = img.load()
    span = (y1 - y0) if vertical else (x1 - x0)
    for y in range(y0, y1):
        for x in range(x0, x1):
            t = ((y - y0) if vertical else (x - x0)) / max(1, span - 1)
            for k in range(len(stops) - 1):
                if stops[k][0] <= t <= stops[k + 1][0]:
                    a, ca = stops[k]
                    b, cb = stops[k + 1]
                    local = (t - a) / max(1e-6, b - a)
                    threshold = (BAYER[y % 4][x % 4] + 0.5) / 16.0
                    px[x, y] = (cb if local > threshold else ca) + (255,)
                    break


def dither_disc(img, cx, cy, r_in, r_out, color, strength=0.5):
    """Halo tramado: la densidad de píxeles de `color` cae del radio interior al exterior."""
    px = img.load()
    w, h = img.size
    for y in range(max(0, int(cy - r_out)), min(h, int(cy + r_out) + 1)):
        for x in range(max(0, int(cx - r_out)), min(w, int(cx + r_out) + 1)):
            d = math.hypot(x - cx, y - cy)
            if d < r_in or d > r_out:
                continue
            t = 1.0 - (d - r_in) / (r_out - r_in)
            if t * strength > (BAYER[y % 4][x % 4] + 0.5) / 16.0:
                base = px[x, y]
                px[x, y] = lerp(base[:3], color, 0.35) + (255,)


def stars(draw, w, h, count, rng, ymax=None):
    for _ in range(count):
        x, y = rng.randrange(w), rng.randrange(ymax or h)
        c = rng.choice([P["night3"], P["moon_shade"], P["moon"]])
        draw.point((x, y), fill=c)
        if rng.random() < 0.08:
            draw.point((x + 1, y), fill=P["night3"])
            draw.point((x - 1, y), fill=P["night3"])
            draw.point((x, y + 1), fill=P["night3"])
            draw.point((x, y - 1), fill=P["night3"])


def moon(img, cx, cy, r):
    draw = ImageDraw.Draw(img)
    dither_disc(img, cx, cy, r + 2, r * 3.2, P["moonglow"], 0.9)
    draw.ellipse((cx - r, cy - r, cx + r, cy + r), fill=P["moon"])
    rng = random.Random(4)
    for _ in range(7):
        a = rng.random() * 2 * math.pi
        d = rng.random() * r * 0.6
        cr = rng.randint(2, max(3, r // 5))
        x, y = cx + math.cos(a) * d, cy + math.sin(a) * d
        draw.ellipse((x - cr, y - cr, x + cr, y + cr), fill=P["moon_shade"])
    draw.arc((cx - r, cy - r, cx + r, cy + r), 200, 340, fill=P["moon_shade"])


def spire_tower(draw, x, base, w, h, spire, color, windows=None, rng=None):
    draw.rectangle((x, base - h, x + w, base), fill=color)
    draw.polygon([(x - 2, base - h), (x + w + 2, base - h), (x + w // 2, base - h - spire)], fill=color)
    for bx in range(x, x + w, 4):
        draw.rectangle((bx, base - h - 2, bx + 1, base - h), fill=color)
    if windows and rng:
        for wy in range(base - h + 8, base - 6, 12):
            if rng.random() < 0.55:
                cx = x + w // 2
                draw.rectangle((cx - 1, wy, cx + 1, wy + 4), fill=windows)
                draw.point((cx, wy - 1), fill=windows)


def castle(draw, base, rng, color=P["stone1"], lit=True, wrap_w=None):
    """Silueta del Castillo-Biblioteca: torres con agujas, nave con rosetón y almenas."""
    win = P["candle"] if lit else None
    towers = [(70, 26, 120, 40), (130, 16, 80, 26), (210, 22, 150, 46), (300, 30, 110, 34), (390, 18, 90, 28),
              (450, 28, 170, 52), (540, 20, 100, 30), (600, 16, 70, 22)]
    for x, w, h, sp in towers:
        spire_tower(draw, x, base, w, h, sp, color, win, rng)
    draw.rectangle((150, base - 70, 300, base), fill=color)
    draw.polygon([(150, base - 70), (300, base - 70), (225, base - 112)], fill=color)
    draw.rectangle((330, base - 60, 450, base), fill=color)
    for bx in range(330, 450, 6):
        draw.rectangle((bx, base - 64, bx + 2, base - 60), fill=color)
    if lit:
        draw.ellipse((210, base - 90, 240, base - 60), fill=P["candle"])
        draw.ellipse((214, base - 86, 236, base - 64), fill=P["stone1"])
        for k in range(8):
            a = k / 8 * 2 * math.pi
            draw.line((225, base - 75, 225 + math.cos(a) * 11, base - 75 + math.sin(a) * 11), fill=P["candle2"])
        for wx in range(160, 296, 16):
            draw.rectangle((wx, base - 40, wx + 5, base - 24), fill=P["candle"])
            draw.ellipse((wx, base - 43, wx + 5, base - 37), fill=P["candle"])
        for wx in range(340, 446, 14):
            if rng.random() < 0.7:
                draw.rectangle((wx, base - 36, wx + 4, base - 26), fill=P["candle"])


def dead_tree(draw, x, y, length, angle, depth, color, rng, width=3):
    if depth == 0 or length < 2:
        return
    x2 = x + math.cos(angle) * length
    y2 = y - math.sin(angle) * length
    draw.line((x, y, x2, y2), fill=color, width=max(1, width))
    for _ in range(2):
        dead_tree(draw, x2, y2, length * rng.uniform(0.6, 0.78), angle + rng.uniform(-0.7, 0.7), depth - 1, color,
                  rng, width - 1)


def leafy_tree(img, x, y, scale, rng, leaf_colors, trunk=P["stone0"], ribbon=True, glow=None):
    """Árbol antiguo: tronco retorcido, ramas recursivas y copas de hojas en tres tonos."""
    draw = ImageDraw.Draw(img)
    tips = []

    def branch(bx, by, length, angle, depth, width):
        ex = bx + math.cos(angle) * length
        ey = by - math.sin(angle) * length
        draw.line((bx, by, ex, ey), fill=trunk, width=max(1, int(width)))
        if depth == 0:
            tips.append((ex, ey))
            return
        for da in (-0.55, 0.45) if depth > 2 else (-0.6, 0.0, 0.6):
            branch(ex, ey, length * rng.uniform(0.62, 0.76), angle + da + rng.uniform(-0.18, 0.18), depth - 1,
                   width * 0.66)

    draw.polygon([(x - 10 * scale, y), (x + 10 * scale, y), (x + 4 * scale, y - 40 * scale),
                  (x - 5 * scale, y - 40 * scale)], fill=trunk)
    for root_dx in (-18, -10, 12, 20):
        draw.line((x, y - 4 * scale, x + root_dx * scale, y + 2), fill=trunk, width=max(1, int(3 * scale)))
    branch(x, y - 38 * scale, 26 * scale, math.pi / 2, 5, 7 * scale)
    if glow:
        for tx, ty in tips:
            dither_disc(img, tx, ty, 2, 16 * scale, glow, 0.5)
    for k, color in enumerate(leaf_colors):
        for tx, ty in tips:
            for _ in range(3):
                r = rng.uniform(4, 9) * scale * (1.0 - k * 0.22)
                ox = rng.uniform(-6, 6) * scale
                oy = rng.uniform(-6, 4) * scale - k * 2 * scale
                draw.ellipse((tx + ox - r, ty + oy - r, tx + ox + r, ty + oy + r), fill=color)
    if ribbon and tips:
        top = min(tips, key=lambda p: p[1])
        rx, ry = int(top[0]), int(top[1]) + 2
        draw.line((rx, ry, rx + 2, ry + 9), fill=P["ribbon"], width=2)
        draw.line((rx + 1, ry, rx - 2, ry + 7), fill=P["ribbon"], width=1)
        draw.rectangle((rx - 1, ry - 1, rx + 1, ry + 1), fill=P["ribbon"])
    return tips


def figure(draw, x, y, color, h=30, sword=True, kneel=False, cape=True, facing=1):
    """Silueta pixel del guerrero (pies en x, y)."""
    f = facing
    s = h / 30.0
    if kneel:
        draw.polygon([(x - 6 * f * s, y), (x + 8 * f * s, y), (x + 6 * f * s, y - 8 * s), (x - 2 * f * s, y - 10 * s)],
                     fill=color)
        y -= 8 * s
    else:
        draw.polygon([(x - 4 * s, y), (x - 1 * s, y - 12 * s), (x + 1 * s, y - 12 * s), (x + 4 * s, y)], fill=color)
    draw.rectangle((x - 3 * s, y - (22 if not kneel else 14) * s, x + 3 * s, y - (10 if not kneel else 2) * s),
                   fill=color)
    head_y = y - (25 if not kneel else 17) * s
    draw.ellipse((x - 3 * s, head_y - 3 * s, x + 3 * s, head_y + 3 * s), fill=color)
    if cape:
        top = head_y + 4 * s
        draw.polygon([(x - 2 * f * s, top), (x - 9 * f * s, y - 2 * s), (x - 1 * f * s, y - 4 * s)], fill=color)
    if sword:
        draw.line((x + 3 * f * s, head_y + 10 * s, x + 13 * f * s, head_y - 4 * s), fill=P["silver"], width=1)


def woman(draw, x, y, color, h=28, facing=-1):
    s = h / 28.0
    f = facing
    draw.polygon([(x - 7 * s, y), (x + 7 * s, y), (x + 2 * s, y - 15 * s), (x - 2 * s, y - 15 * s)], fill=color)
    draw.rectangle((x - 2 * s, y - 21 * s, x + 2 * s, y - 14 * s), fill=color)
    draw.ellipse((x - 3 * s, y - 27 * s, x + 3 * s, y - 21 * s), fill=color)
    draw.polygon([(x - 1 * f * s, y - 26 * s), (x - 7 * f * s, y - 14 * s), (x - 2 * f * s, y - 16 * s)], fill=color)
    draw.line((x + 1 * f * s, y - 19 * s, x + 8 * f * s, y - 25 * s), fill=color, width=max(1, int(s)))


# ======================================================================================== UI

def menu_background():
    w, h = 640, 360
    img = Image.new("RGBA", (w, h))
    dither_gradient(img, (0, 0, w, h), [(0.0, P["night0"]), (0.35, P["night1"]), (0.65, P["night2"]),
                                         (1.0, P["night3"])])
    draw = ImageDraw.Draw(img)
    rng = random.Random(7)
    stars(draw, w, h, 260, rng, ymax=220)
    moon(img, 470, 92, 38)
    draw = ImageDraw.Draw(img)
    for cy, cx0, cx1 in ((120, 380, 560), (138, 300, 470), (70, 520, 640)):
        for k in range(6):
            r = 8 + k % 3 * 4
            x = cx0 + (cx1 - cx0) * k / 5
            draw.ellipse((x - r * 2, cy - r, x + r * 2, cy + r), fill=P["night2"])
    castle(draw, 300, rng, color=P["stone1"])
    dither_gradient(img, (0, 286, w, 300), [(0.0, P["stone1"]), (1.0, P["night2"])])
    draw = ImageDraw.Draw(img)
    draw.polygon([(0, 300), (120, 284), (260, 296), (420, 288), (560, 298), (640, 290), (640, 360), (0, 360)],
                 fill=P["stone0"])
    for x in (30, 600):
        dead_tree(draw, x, 300, 40, math.pi / 2 + (0.15 if x < 300 else -0.15), 6, P["outline"], rng, 5)
    for x in range(0, w, 3):
        y = 330 + int(math.sin(x * 0.05) * 3)
        if (x // 3) % 2:
            draw.point((x, y), fill=P["night2"])
    for i in range(0, w, 2):
        if rng.random() < 0.5:
            draw.point((i, 312 + rng.randrange(30)), fill=P["stone1"])
    save(img, UI, "ui_menu_background")


def frame_9slice(size, fill, border_light, border_dark, gem=None, corner=None):
    w, h = size
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.rectangle((1, 1, w - 2, h - 2), fill=P["outline"])
    d.rectangle((2, 2, w - 3, h - 3), fill=border_dark)
    d.rectangle((3, 3, w - 4, h - 4), fill=border_light)
    d.rectangle((4, 4, w - 5, h - 5), fill=P["outline"])
    d.rectangle((5, 5, w - 6, h - 6), fill=fill)
    d.line((5, 5, w - 6, 5), fill=lerp(fill, (255, 255, 255), 0.08))
    for cx, cy in ((0, 0), (w - 1, 0), (0, h - 1), (w - 1, h - 1)):
        sx = 1 if cx == 0 else -1
        sy = 1 if cy == 0 else -1
        d.polygon([(cx + sx * 0, cy + sy * 0), (cx + sx * 8, cy), (cx, cy + sy * 8)], fill=corner or border_light)
        d.point((cx + sx * 2, cy + sy * 2), fill=P["outline"])
    if gem:
        mx = w // 2
        d.polygon([(mx - 4, 3), (mx, -1 + 1), (mx + 4, 3), (mx, 7)], fill=gem)
        d.polygon([(mx - 4, h - 4), (mx, h - 8), (mx + 4, h - 4), (mx, h)], fill=gem)
    return img


def buttons():
    states = {
        "normal": ((27, 22, 38), P["silver"], (90, 84, 112), (120, 110, 150)),
        "hover": ((45, 33, 64), P["gold"], P["gold_dark"], P["gold"]),
        "pressed": ((16, 13, 24), P["gold_dark"], (70, 54, 30), P["gold_dark"]),
    }
    for name, (fill, light, dark, gem) in states.items():
        img = frame_9slice((96, 32), fill, light, dark, gem=gem)
        d = ImageDraw.Draw(img)
        for x in (12, 84):  # remates góticos a los lados
            d.polygon([(x - 3, 16), (x, 11), (x + 3, 16), (x, 21)], fill=light)
            d.point((x, 16), fill=P["outline"])
        save(img, UI, f"ui_button_{name}")
    panel = frame_9slice((64, 64), (16, 13, 26), P["silver"], (70, 64, 96), corner=P["gold"])
    d = ImageDraw.Draw(panel)
    for i in range(6, 58, 4):
        d.point((i, 7), fill=(40, 34, 58))
        d.point((i, 56), fill=(40, 34, 58))
    save(panel, UI, "ui_panel_frame")
    hud = frame_9slice((48, 16), (12, 10, 18), P["silver"], (70, 64, 96))
    save(hud, UI, "ui_hud_frame")
    # Marco del retrato del Guardián (HUD de vida): oro con gemas, 9-slice de 10 px.
    portrait = frame_9slice((40, 40), (20, 16, 32), P["gold"], P["gold_dark"], gem=P["teal"], corner=P["gold"])
    save(portrait, UI, "ui_portrait_frame")
    # Casilla del inventario (normal y seleccionada), 9-slice de 8 px.
    save(frame_9slice((32, 32), (18, 15, 28), (120, 110, 150), (60, 54, 82)), UI, "ui_slot")
    save(frame_9slice((32, 32), (40, 31, 58), P["gold"], P["gold_dark"], corner=P["gold"]), UI, "ui_slot_selected")
    white = Image.new("RGBA", (4, 4), (255, 255, 255, 255))
    save(white, UI, "ui_white")


def title_ornament():
    w, h = 320, 24
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    cy = h // 2
    d.line((20, cy, 140, cy), fill=P["gold"])
    d.line((180, cy, 300, cy), fill=P["gold"])
    d.line((40, cy + 2, 140, cy + 2), fill=P["gold_dark"])
    d.line((180, cy + 2, 280, cy + 2), fill=P["gold_dark"])
    for sx, x in ((1, 20), (-1, 300)):
        d.polygon([(x, cy), (x - sx * 8, cy - 4), (x - sx * 16, cy), (x - sx * 8, cy + 4)], fill=P["gold"])
    for k in range(3):
        for sx in (-1, 1):
            cx = 160 + sx * (30 + k * 30)
            d.arc((cx - 6, cy - 8, cx + 6, cy + 4), 180 if sx > 0 else 0, 360 if sx > 0 else 180, fill=P["gold"])
    d.polygon([(160, cy - 10), (170, cy), (160, cy + 10), (150, cy)], fill=P["gold"])
    d.polygon([(160, cy - 6), (165, cy), (160, cy + 6), (155, cy)], fill=P["danger"])
    save(img, UI, "ui_title_ornament")


RUNES = [
    [(0, -4, 0, 4), (0, -1, 3, -4), (0, 1, 3, -2)], [(0, -4, 0, 4), (-3, -2, 3, 1), (-3, 1, 3, -2)],
    [(-3, -4, 3, 4), (3, -4, -3, 4)], [(-2, -4, -2, 4), (-2, -4, 2, -1), (2, -1, -2, 1), (-2, 1, 3, 4)],
    [(0, -4, 0, 4), (-3, -4, 0, -1), (3, -4, 0, -1)], [(-3, 4, 0, -4), (0, -4, 3, 4), (-2, 1, 2, 1)],
]


def rune_circle():
    s = 128
    img = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    c = s // 2
    col = (255, 255, 255, 255)
    dim = (190, 200, 230, 255)
    d.ellipse((4, 4, s - 5, s - 5), outline=col, width=2)
    d.ellipse((16, 16, s - 17, s - 17), outline=dim, width=1)
    d.ellipse((36, 36, s - 37, s - 37), outline=col, width=1)
    for k in range(12):
        a = k / 12 * 2 * math.pi
        rx, ry = c + math.cos(a) * 50, c + math.sin(a) * 50
        for x0, y0, x1, y1 in RUNES[k % len(RUNES)]:
            d.line((rx + x0, ry + y0, rx + x1, ry + y1), fill=col, width=1)
    for k in range(5):
        a0 = k / 5 * 2 * math.pi - math.pi / 2
        a1 = a0 + 2 * (2 * math.pi / 5)
        d.line((c + math.cos(a0) * 27, c + math.sin(a0) * 27, c + math.cos(a1) * 27, c + math.sin(a1) * 27),
               fill=col, width=1)
    for k in range(24):
        a = k / 24 * 2 * math.pi
        d.point((c + math.cos(a) * 58, c + math.sin(a) * 58), fill=dim)
    save(img, UI, "ui_rune_circle")


def vignette():
    w, h = 320, 180
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    px = img.load()
    for y in range(h):
        for x in range(w):
            dx = (x - w / 2) / (w / 2)
            dy = (y - h / 2) / (h / 2)
            t = max(0.0, (math.hypot(dx, dy) - 0.55) / 0.6)
            if t > (BAYER[y % 4][x % 4] + 0.5) / 16.0:
                px[x, y] = (5, 4, 10, 255)
    save(img, UI, "ui_vignette")


def icons():
    def icon(name, draw_fn, color):
        img = Image.new("RGBA", (24, 24), (0, 0, 0, 0))
        d = ImageDraw.Draw(img)
        d.ellipse((1, 1, 22, 22), fill=(22, 18, 34, 255), outline=P["silver"])
        draw_fn(d, color)
        save(img, ICONS, name)

    icon("icon_backdash", lambda d, c: (d.polygon([(6, 12), (11, 7), (11, 17)], fill=c),
                                        d.line((11, 12, 18, 12), fill=c, width=2),
                                        d.line((14, 9, 18, 9), fill=P["moonglow"]),
                                        d.line((14, 15, 18, 15), fill=P["moonglow"])), P["silver"])
    icon("icon_doublejump", lambda d, c: (d.polygon([(12, 4), (17, 10), (7, 10)], fill=c),
                                          d.polygon([(12, 10), (17, 16), (7, 16)], fill=c),
                                          d.line((12, 16, 12, 20), fill=c)), P["silver"])
    icon("icon_glide", lambda d, c: (d.polygon([(4, 10), (12, 7), (20, 10), (12, 13)], fill=c),
                                     d.line((12, 13, 12, 19), fill=P["parch"]),
                                     d.line((9, 16, 15, 16), fill=P["parch"])), P["parch"])
    icon("icon_airdash", lambda d, c: (d.polygon([(18, 12), (12, 7), (12, 17)], fill=c),
                                       d.line((5, 12, 12, 12), fill=c, width=2),
                                       d.line((5, 9, 9, 9), fill=P["moonglow"]),
                                       d.line((5, 15, 9, 15), fill=P["moonglow"])), P["teal"])
    icon("icon_resonance", lambda d, c: (d.ellipse((6, 6, 17, 17), outline=c), d.ellipse((9, 9, 14, 14), fill=c),
                                         d.point((12, 4), fill=c), d.point((12, 19), fill=c),
                                         d.point((4, 12), fill=c), d.point((19, 12), fill=c)), P["gold"])
    icon("icon_memory", lambda d, c: (d.rectangle((6, 6, 17, 18), fill=(75, 30, 58)),
                                      d.rectangle((8, 7, 17, 17), fill=c), d.line((10, 10, 15, 10), fill=(90, 70, 50)),
                                      d.line((10, 13, 15, 13), fill=(90, 70, 50))), P["parch"])
    icon("icon_level", lambda d, c: (d.rectangle((9, 8, 15, 19), fill=c), d.polygon([(8, 8), (16, 8), (12, 3)], fill=c),
                                     d.rectangle((11, 11, 13, 14), fill=P["candle"])), P["stone3"])
    # Armas del inventario: espada espectral y arco con su Flecha de Luz.
    icon("icon_sword", lambda d, c: (d.line((6, 18, 17, 7), fill=c, width=2), d.line((7, 18, 18, 7), fill=(230, 236, 245)),
                                     d.line((5, 13, 11, 19), fill=P["gold"], width=2),
                                     d.line((4, 20, 6, 18), fill=(90, 70, 50), width=2)), (201, 216, 234))
    icon("icon_bow", lambda d, c: (d.arc((3, 3, 21, 21), 225, 45, fill=(150, 104, 66), width=2),
                                   d.line((6, 6, 18, 18), fill=(237, 230, 210)),
                                   d.line((6, 18, 17, 7), fill=c), d.polygon([(19, 5), (14, 6), (18, 10)], fill=c),
                                   d.line((6, 18, 8, 15), fill=(242, 235, 216)), d.line((6, 18, 9, 17), fill=(242, 235, 216))),
         P["gold"])
    heart = Image.new("RGBA", (16, 16), (0, 0, 0, 0))
    d = ImageDraw.Draw(heart)
    d.polygon([(8, 14), (1, 7), (1, 4), (4, 1), (8, 4), (12, 1), (15, 4), (15, 7)], fill=P["danger"],
              outline=P["outline"])
    d.point((4, 4), fill=(240, 140, 150))
    save(heart, ICONS, "icon_heart")


# ======================================================================================== cinemática

def intro_tree():
    w, h = 320, 180
    img = Image.new("RGBA", (w, h))
    dither_gradient(img, (0, 0, w, h), [(0.0, P["night0"]), (0.5, P["night1"]), (1.0, P["night2"])])
    d = ImageDraw.Draw(img)
    rng = random.Random(11)
    stars(d, w, h, 120, rng, ymax=110)
    moon(img, 250, 40, 16)
    d = ImageDraw.Draw(img)
    d.polygon([(0, 150), (80, 136), (160, 132), (240, 140), (320, 146), (320, 180), (0, 180)], fill=P["stone1"])
    leafy_tree(img, 150, 136, 1.0, rng, [P["leaf0"], P["leaf1"], P["leaf2"]], glow=P["moonglow"])
    d = ImageDraw.Draw(img)
    figure(d, 128, 137, P["outline"], h=16, sword=False, cape=False)
    woman(d, 140, 137, P["outline"], h=15, facing=-1)
    for _ in range(40):
        x, y = rng.randrange(w), rng.randrange(140, 180)
        d.point((x, y), fill=P["stone2"])
    save(img, STORY, "intro_01_tree")


def intro_devourer():
    w, h = 320, 180
    img = Image.new("RGBA", (w, h))
    dither_gradient(img, (0, 0, w, h), [(0.0, P["ink"]), (0.6, P["night1"]), (1.0, P["stone0"])])
    d = ImageDraw.Draw(img)
    rng = random.Random(12)
    for x in range(0, w, 34):
        d.rectangle((x, 60, x + 26, 180), fill=P["stone1"])
        for sy in range(66, 176, 12):
            for bx in range(x + 2, x + 24, 3):
                c = rng.choice([P["stone2"], P["ink"], P["stone3"]])
                d.rectangle((bx, sy, bx + 1, sy + 9), fill=c)
            d.line((x, sy + 10, x + 26, sy + 10), fill=P["stone0"])
    dither_disc(img, 210, 70, 10, 90, P["danger"], 0.55)
    d = ImageDraw.Draw(img)
    d.polygon([(150, 180), (170, 90), (190, 60), (230, 52), (262, 64), (280, 100), (300, 180)], fill=P["outline"])
    d.polygon([(190, 62), (172, 20), (196, 50)], fill=P["outline"])
    d.polygon([(250, 60), (276, 18), (262, 56)], fill=P["outline"])
    d.polygon([(170, 110), (110, 70), (100, 60), (116, 66), (180, 100)], fill=P["outline"])
    d.polygon([(280, 110), (316, 76), (320, 84), (288, 120)], fill=P["outline"])
    d.rectangle((206, 72, 214, 75), fill=P["danger"])
    d.rectangle((232, 72, 240, 75), fill=P["danger"])
    d.polygon([(208, 92), (240, 92), (232, 104), (216, 104)], fill=P["ink"])
    for k in range(9):
        y = 100 + k * 9
        d.line((160, y, 290, y + 6), fill=(70, 66, 96), width=1)
    for k in range(26):
        t = k / 25
        sx, sy = 20 + rng.random() * 120, 70 + rng.random() * 90
        x = sx + (224 - sx) * t ** 0.6
        y = sy + (98 - sy) * t + math.sin(t * 6 + k) * 6
        r = 2 if k % 3 else 3
        d.ellipse((x - r, y - r, x + r, y + r), fill=P["gold"])
        d.point((x, y), fill=(255, 245, 210))
    save(img, STORY, "intro_02_devourer")


def intro_awakening():
    w, h = 320, 180
    img = Image.new("RGBA", (w, h))
    dither_gradient(img, (0, 0, w, h), [(0.0, P["night0"]), (1.0, P["stone1"])])
    d = ImageDraw.Draw(img)
    rng = random.Random(13)
    for x in (20, 90, 230, 290):
        d.rectangle((x, 20, x + 14, 150), fill=P["stone2"])
        d.rectangle((x - 3, 20, x + 17, 26), fill=P["stone3"])
    d.polygon([(140, 0), (168, 0), (200, 150), (120, 150)], fill=P["night2"])
    beam = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    bp = beam.load()
    for y in range(0, 150):
        x0 = 140 + (120 - 140) * y / 150
        x1 = 168 + (200 - 168) * y / 150
        for x in range(int(x0), int(x1)):
            if (BAYER[y % 4][x % 4] + 0.5) / 16.0 < 0.35:
                bp[x, y] = P["moonglow"] + (255,)
    img.alpha_composite(beam)
    d = ImageDraw.Draw(img)
    d.rectangle((0, 150, w, h), fill=P["stone0"])
    for x in range(0, w, 16):
        d.line((x, 150, x - 8, 180), fill=P["stone1"])
    figure(d, 160, 150, P["outline"], h=34, sword=True, kneel=True)
    d.line((176, 150, 186, 118), fill=P["silver"])
    for _ in range(30):
        x, y = rng.randrange(125, 195), rng.randrange(10, 148)
        d.point((x, y), fill=P["moon"])
    save(img, STORY, "intro_03_awakening")


def intro_promise():
    w, h = 320, 180
    img = Image.new("RGBA", (w, h))
    dither_gradient(img, (0, 0, w, h), [(0.0, P["night1"]), (0.55, (70, 52, 92)), (1.0, (150, 96, 110))])
    d = ImageDraw.Draw(img)
    rng = random.Random(14)
    stars(d, w, h, 50, rng, ymax=60)
    d.polygon([(0, 152), (100, 140), (220, 138), (320, 150), (320, 180), (0, 180)], fill=P["stone1"])
    leafy_tree(img, 200, 140, 1.15, rng, [P["leaf0"], P["leaf1"], (80, 74, 96)], glow=(220, 170, 160))
    d = ImageDraw.Draw(img)
    ghost = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    woman(ImageDraw.Draw(ghost), 176, 141, (200, 224, 255), h=26, facing=1)
    gp = ghost.load()
    for y in range(h):
        for x in range(w):
            if gp[x, y][3] and (x + y) % 2 == 0:
                gp[x, y] = (150, 180, 230, 255)
    dither_disc(img, 176, 128, 4, 26, (200, 224, 255), 0.6)
    img.alpha_composite(ghost)
    d = ImageDraw.Draw(img)
    figure(d, 122, 142, P["outline"], h=28, sword=True, facing=1)
    d.line((186, 116, 188, 128), fill=P["ribbon"], width=2)
    for _ in range(18):
        x, y = rng.randrange(w), rng.randrange(40, 170)
        d.rectangle((x, y, x + 1, y), fill=rng.choice([P["leaf2"], (190, 120, 110)]))
    save(img, STORY, "intro_04_promise")


# ======================================================================================== niveles

def wrap_draw(fn, w):
    for off in (-w, 0, w):
        fn(off)


def clockwork_bg():
    w, h = 640, 384
    img = Image.new("RGBA", (w, h))
    dither_gradient(img, (0, 0, w, h), [(0.0, (14, 10, 8)), (0.5, (36, 24, 16)), (1.0, (58, 40, 24))])
    d = ImageDraw.Draw(img)
    brass_far = (74, 54, 30)
    brass_mid = (98, 72, 38)

    def gear(cx, cy, r, teeth, color, hole):
        pts = []
        for k in range(teeth * 2):
            a = k / (teeth * 2) * 2 * math.pi
            rr = r if k % 2 == 0 else r * 0.86
            pts.append((cx + math.cos(a) * rr, cy + math.sin(a) * rr))
        d.polygon(pts, fill=color)
        d.ellipse((cx - r * 0.66, cy - r * 0.66, cx + r * 0.66, cy + r * 0.66), fill=hole)
        for k in range(6):
            a = k / 6 * 2 * math.pi
            d.line((cx, cy, cx + math.cos(a) * r * 0.7, cy + math.sin(a) * r * 0.7), fill=color, width=max(2, r // 9))
        d.ellipse((cx - r * 0.18, cy - r * 0.18, cx + r * 0.18, cy + r * 0.18), fill=color)

    hole = (30, 20, 13)
    for off in (-w, 0, w):
        for cx, cy, r, t in ((80, 120, 70, 16), (230, 260, 54, 12), (400, 90, 90, 20), (560, 250, 64, 14),
                             (330, 330, 40, 10)):
            gear(cx + off, cy, r, t, brass_far, hole)
    for off in (-w, 0, w):
        cx, cy = 300 + off, 170
        d.ellipse((cx - 64, cy - 64, cx + 64, cy + 64), fill=brass_mid)
        d.ellipse((cx - 56, cy - 56, cx + 56, cy + 56), fill=(46, 32, 22))
        for k in range(12):
            a = k / 12 * 2 * math.pi
            d.line((cx + math.cos(a) * 44, cy + math.sin(a) * 44, cx + math.cos(a) * 52, cy + math.sin(a) * 52),
                   fill=P["gold"], width=2)
        d.line((cx, cy, cx + 30, cy - 18), fill=P["gold"], width=3)
        d.line((cx, cy, cx - 6, cy + 40), fill=P["gold"], width=2)
    for x in range(0, w, 64):
        d.rectangle((x + 20, 0, x + 26, h), fill=(40, 28, 18))
        for y in range(0, h, 24):
            d.rectangle((x + 19, y, x + 27, y + 3), fill=brass_far)
    rng = random.Random(21)
    for _ in range(80):
        x, y = rng.randrange(w), rng.randrange(h)
        d.point((x, y), fill=P["candle"])
    save(img, os.path.join(ENV, "ClockworkScriptorium"), "env_clockwork_bg_far")


def sanctum_bg():
    w, h = 640, 384
    img = Image.new("RGBA", (w, h))
    dither_gradient(img, (0, 0, w, h), [(0.0, (6, 4, 10)), (0.55, (24, 10, 32)), (1.0, P["ink"])])
    d = ImageDraw.Draw(img)
    rng = random.Random(31)
    glass = [(120, 40, 70), (60, 50, 130), (150, 110, 50), (40, 90, 110), (110, 30, 120)]
    for off in (-w, 0, w):
        for wx in (40, 200, 360, 520):
            x0 = wx + off
            d.rectangle((x0, 60, x0 + 80, 280), fill=P["stone1"])
            d.ellipse((x0, 20, x0 + 80, 100), fill=P["stone1"])
            for gy in range(70, 270, 14):
                for gx in range(x0 + 6, x0 + 74, 12):
                    if rng.random() < 0.72:
                        d.rectangle((gx, gy, gx + 9, gy + 11), fill=rng.choice(glass))
            d.ellipse((x0 + 14, 30, x0 + 66, 82), fill=rng.choice(glass))
            d.line((x0 + 40, 30, x0 + 40, 82), fill=P["stone0"], width=2)
            d.line((x0 + 14, 56, x0 + 66, 56), fill=P["stone0"], width=2)
            for _ in range(5):
                bx, by = x0 + rng.randrange(10, 70), rng.randrange(80, 260)
                d.polygon([(bx, by), (bx + rng.randrange(6, 18), by + rng.randrange(-8, 8)),
                           (bx + rng.randrange(-4, 6), by + rng.randrange(8, 20))], fill=(6, 4, 10))
            d.rectangle((x0 - 18, 0, x0 - 4, h), fill=P["stone0"])
            d.rectangle((x0 - 22, 0, x0, 10), fill=P["stone2"])
    dither_gradient(img, (0, 300, w, h), [(0.0, (24, 10, 32)), (1.0, (10, 4, 14))])
    d = ImageDraw.Draw(img)
    for _ in range(40):
        x, y = rng.randrange(w), rng.randrange(40, 320)
        d.rectangle((x, y, x + 3, y + 4), fill=P["parch"])
        d.point((x + 1, y - 1), fill=P["candle"])
    save(img, os.path.join(ENV, "Sanctum"), "env_sanctum_bg_far")


def dawn_bg():
    w, h = 640, 384
    img = Image.new("RGBA", (w, h))
    dither_gradient(img, (0, 0, w, h), [(0.0, (40, 36, 80)), (0.4, (110, 80, 120)), (0.7, (220, 140, 120)),
                                         (1.0, (250, 200, 150))])
    d = ImageDraw.Draw(img)
    rng = random.Random(41)
    dither_disc(img, 320, 330, 10, 140, (255, 230, 170), 0.8)
    d = ImageDraw.Draw(img)
    for off in (-w, 0, w):
        d.polygon([(off, 300), (off + 120, 270), (off + 260, 290), (off + 380, 262), (off + 520, 286),
                   (off + 640, 300), (off + 640, h), (off, h)], fill=(90, 70, 100))
        d.polygon([(off, 330), (off + 160, 310), (off + 320, 324), (off + 480, 306), (off + 640, 330),
                   (off + 640, h), (off, h)], fill=(60, 48, 76))
    sil = (70, 54, 84)
    for x, ww, hh, sp in ((460, 12, 60, 20), (476, 18, 80, 26), (500, 10, 50, 16), (514, 14, 66, 22)):
        d.rectangle((x, 290 - hh, x + ww, 290), fill=sil)
        d.polygon([(x - 1, 290 - hh), (x + ww + 1, 290 - hh), (x + ww // 2, 290 - hh - sp)], fill=sil)
    for _ in range(12):
        cx, cy = rng.randrange(w), rng.randrange(40, 160)
        for k in range(4):
            d.ellipse((cx + k * 14 - 16, cy - 5, cx + k * 14 + 16, cy + 5), fill=(200, 150, 160))
    save(img, os.path.join(ENV, "WhisperingTree"), "env_dawn_bg_far")


def whispering_tree():
    w, h = 384, 352
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    rng = random.Random(51)
    leafy_tree(img, w // 2, h - 2, 2.3, rng, [(40, 54, 60), (70, 92, 80), (104, 128, 96)], trunk=(44, 34, 40))
    save(img, os.path.join(ENV, "WhisperingTree"), "env_whispering_tree")
    for name, color in (("fx_leaf_a", (190, 120, 100)), ("fx_leaf_b", (120, 140, 100))):
        leaf = Image.new("RGBA", (8, 8), (0, 0, 0, 0))
        d = ImageDraw.Draw(leaf)
        d.polygon([(1, 6), (3, 2), (7, 1), (5, 5)], fill=color)
        d.line((1, 6, 6, 1), fill=lerp(color, (0, 0, 0), 0.4))
        save(leaf, os.path.join(ROOT, "Assets", "_Project", "Art", "Sprites", "FX"), name)
    mote = Image.new("RGBA", (4, 4), (0, 0, 0, 0))
    d = ImageDraw.Draw(mote)
    d.rectangle((1, 0, 2, 3), fill=(255, 255, 255, 255))
    d.rectangle((0, 1, 3, 2), fill=(255, 255, 255, 255))
    save(mote, os.path.join(ROOT, "Assets", "_Project", "Art", "Sprites", "FX"), "fx_mote")


def main():
    menu_background()
    buttons()
    title_ornament()
    rune_circle()
    vignette()
    icons()
    intro_tree()
    intro_devourer()
    intro_awakening()
    intro_promise()
    clockwork_bg()
    sanctum_bg()
    dawn_bg()
    whispering_tree()
    print("[KOM] Arte 2D listo.")


if __name__ == "__main__":
    main()
