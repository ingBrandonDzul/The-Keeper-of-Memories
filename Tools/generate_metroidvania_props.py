"""Props del rediseño Metroidvania (v1.0), en pixel art a 32 px por unidad, con Pillow.

    python Tools/generate_metroidvania_props.py

Salida: Assets/_Project/Art/Sprites/Props/Metroidvania/
  prp_cracked_wall.png   tile 32x32 (muro agrietado que se rompe a espadazos; se dibuja en mosaico)
  prp_gate_bars.png      tile 32x32 (reja de hierro de un solo sentido; mosaico vertical)
  prp_ink_curtain.png    tile 32x32 (cortina de tinta; se cruza con el Impulso Aéreo)
  prp_arena_gate.png     tile 32x32 (rastrillo de las arenas de jefe)
  prp_lever_off.png / prp_lever_on.png   32x48 (palanca de la reja)
  prp_solid.png          4x4 blanco (tapas que ocultan salas secretas; se tiñe en Unity)
Paleta: la del castillo (piedra lavanda, hierro frío, tinta violeta, acento ámbar de vela).
"""
import os
import random

from PIL import Image, ImageDraw

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "_Project", "Art", "Sprites", "Props", "Metroidvania")

STONE = (142, 132, 150, 255)
STONE_LIGHT = (176, 166, 184, 255)
STONE_DARK = (88, 80, 102, 255)
MORTAR = (58, 52, 70, 255)
CRACK = (30, 26, 38, 255)
IRON = (86, 90, 108, 255)
IRON_LIGHT = (140, 146, 168, 255)
IRON_DARK = (44, 46, 58, 255)
INK = (74, 36, 110, 230)
INK_LIGHT = (150, 96, 210, 200)
INK_DARK = (40, 18, 64, 245)
AMBER = (255, 176, 80, 255)
WOOD = (92, 70, 48, 255)


def cracked_wall():
    img = Image.new("RGBA", (32, 32), MORTAR)
    d = ImageDraw.Draw(img)
    # Sillares en hileras desplazadas.
    for row, y in enumerate((0, 8, 16, 24)):
        off = 0 if row % 2 == 0 else -8
        for x in range(off, 32, 16):
            d.rectangle([x + 1, y + 1, x + 14, y + 6], fill=STONE)
            d.line([x + 1, y + 1, x + 14, y + 1], fill=STONE_LIGHT)
            d.line([x + 1, y + 6, x + 14, y + 6], fill=STONE_DARK)
    # Grieta que cruza el tile de arriba abajo (continua en el mosaico vertical: entra y sale en x = 15).
    pts = [(15, 0), (13, 5), (17, 10), (14, 15), (18, 20), (15, 25), (16, 31)]
    d.line(pts, fill=CRACK, width=2)
    d.line([(17, 10), (22, 12), (25, 11)], fill=CRACK, width=1)
    d.line([(14, 15), (9, 18), (6, 17)], fill=CRACK, width=1)
    d.line([(18, 20), (23, 23)], fill=CRACK, width=1)
    # Polvo claro en el borde de la grieta: se lee como "frágil" a distancia.
    for x, y in ((12, 6), (18, 11), (13, 16), (19, 21), (14, 26)):
        img.putpixel((x, y), STONE_LIGHT)
    return img


def gate_bars():
    img = Image.new("RGBA", (32, 32), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    for x in (3, 11, 19, 27):
        d.rectangle([x, 0, x + 2, 31], fill=IRON)
        d.line([x, 0, x, 31], fill=IRON_LIGHT)
        d.line([x + 2, 0, x + 2, 31], fill=IRON_DARK)
    d.rectangle([0, 13, 31, 16], fill=IRON_DARK)
    d.line([0, 13, 31, 13], fill=IRON_LIGHT)
    for x in (4, 12, 20, 28):
        img.putpixel((x, 14), (200, 200, 220, 255))  # remaches
    return img


def arena_gate():
    img = Image.new("RGBA", (32, 32), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    for x in (2, 9, 16, 23):
        d.rectangle([x, 0, x + 4, 31], fill=IRON_DARK)
        d.line([x + 1, 0, x + 1, 31], fill=IRON)
    for y in (6, 22):
        d.rectangle([0, y, 31, y + 3], fill=IRON)
        d.line([0, y, 31, y], fill=IRON_LIGHT)
    # Aviso carmesí (tinta roja de las anticipaciones): la arena está sellada.
    for x in (4, 11, 18, 25):
        img.putpixel((x, 8), (176, 38, 58, 255))
        img.putpixel((x, 24), (176, 38, 58, 255))
    return img


def ink_curtain():
    rnd = random.Random(7)
    img = Image.new("RGBA", (32, 32), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.rectangle([4, 0, 27, 31], fill=INK)
    # Chorreones verticales que se repiten sin costura (mosaico vertical).
    for x in range(4, 28, 3):
        shade = INK_DARK if (x // 3) % 2 else INK_LIGHT
        y0 = rnd.randrange(0, 32)
        for k in range(12):
            img.putpixel((x, (y0 + k) % 32), shade)
    # Bordes deshilachados.
    for y in range(32):
        if rnd.random() < 0.5:
            img.putpixel((3, y), INK)
        if rnd.random() < 0.5:
            img.putpixel((28, y), INK)
    for y in (5, 17, 27):
        img.putpixel((15, y), (230, 210, 255, 255))  # destellos de la tinta
    return img


def lever(on):
    img = Image.new("RGBA", (32, 48), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    # Base de piedra con ranura.
    d.rectangle([8, 38, 23, 47], fill=STONE)
    d.line([8, 38, 23, 38], fill=STONE_LIGHT)
    d.rectangle([14, 36, 17, 39], fill=IRON_DARK)
    # Palanca inclinada: a la izquierda (cerrada) o a la derecha (abierta).
    top = (25, 12) if on else (7, 12)
    d.line([(16, 38), top], fill=IRON_DARK, width=4)
    d.line([(16, 37), top], fill=IRON, width=2)
    d.ellipse([top[0] - 4, top[1] - 4, top[0] + 3, top[1] + 3], fill=WOOD)
    d.ellipse([top[0] - 3, top[1] - 3, top[0] + 0, top[1] + 0], fill=(140, 106, 70, 255))
    # Runa de la base: apagada o encendida en ámbar.
    rune = AMBER if on else STONE_DARK
    for x, y in ((11, 42), (12, 43), (13, 42), (18, 42), (19, 43), (20, 42)):
        img.putpixel((x, y), rune)
    return img


def main():
    os.makedirs(OUT, exist_ok=True)
    sprites = {
        "prp_cracked_wall": cracked_wall(),
        "prp_gate_bars": gate_bars(),
        "prp_arena_gate": arena_gate(),
        "prp_ink_curtain": ink_curtain(),
        "prp_lever_off": lever(False),
        "prp_lever_on": lever(True),
        "prp_solid": Image.new("RGBA", (4, 4), (255, 255, 255, 255)),
    }
    for name, img in sprites.items():
        path = os.path.join(OUT, name + ".png")
        img.save(path)
        print("[KOM]", path)


if __name__ == "__main__":
    main()
