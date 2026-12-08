"""
The Keeper of Memories — fuente pixel gótica propia ("Keeper Gothic") como archivo TrueType real.

Cada glifo se dibuja a mano en una rejilla de píxeles (trazos de 2 px, remates en punta) y se convierte
en contornos TrueType: cada tramo horizontal de píxeles es un rectángulo, y los tramos iguales en filas
consecutivas se funden en uno. El .ttf se escribe con `struct` (tablas head, hhea, maxp, OS/2, hmtx,
cmap formato 4, loca, glyf, name y post), sin librerías externas.

Rejilla: 1 píxel = 100 unidades, unitsPerEm = 1000. Filas -1..0 = acentos de mayúsculas, 1..7 = altura
de mayúsculas (la línea base queda bajo la fila 7), 3..7 = altura x, 8..9 = descendentes.
Incluye A–Z, a–z, 0–9, acentos del español (á é í ó ú ü ñ y mayúsculas), ¿ ¡ « » … — · ▸ © y signos.

Unity la importa como Font y la editorial la convierte en TMP_FontAsset (KeeperGameBuilder).

Uso: python Tools/generate_pixel_font.py
"""

import os
import struct
import time

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
OUT = os.path.join(ROOT, "Assets", "_Project", "Art", "UI", "Fonts", "KeeperGothic.ttf")

PX = 100
UPM = 1000
ASCENT, DESCENT, LINE_GAP = 900, 200, 150
FAMILY = "Keeper Gothic"

# (fila superior, filas) — '#' = píxel lleno
G = {
    "A": (1, ["..##..", ".####.", "##..##", "##..##", "######", "##..##", "##..##"]),
    "B": (1, ["#####.", "##..##", "##..##", "#####.", "##..##", "##..##", "#####."]),
    "C": (1, [".####.", "##..##", "##....", "##....", "##....", "##..##", ".####."]),
    "D": (1, ["####..", "##.##.", "##..##", "##..##", "##..##", "##.##.", "####.."]),
    "E": (1, ["######", "##....", "##....", "#####.", "##....", "##....", "######"]),
    "F": (1, ["######", "##....", "##....", "#####.", "##....", "##....", "##...."]),
    "G": (1, [".####.", "##..##", "##....", "##.###", "##..##", "##..##", ".#####"]),
    "H": (1, ["##..##", "##..##", "##..##", "######", "##..##", "##..##", "##..##"]),
    "I": (1, ["####", ".##.", ".##.", ".##.", ".##.", ".##.", "####"]),
    "J": (1, ["..####", "...##.", "...##.", "...##.", "##.##.", "##.##.", ".###.."]),
    "K": (1, ["##..##", "##.##.", "####..", "###...", "####..", "##.##.", "##..##"]),
    "L": (1, ["##....", "##....", "##....", "##....", "##....", "##....", "######"]),
    "M": (1, ["##...##", "###.###", "#######", "##.#.##", "##...##", "##...##", "##...##"]),
    "N": (1, ["##..##", "###.##", "######", "##.###", "##..##", "##..##", "##..##"]),
    "O": (1, [".####.", "##..##", "##..##", "##..##", "##..##", "##..##", ".####."]),
    "P": (1, ["#####.", "##..##", "##..##", "#####.", "##....", "##....", "##...."]),
    "Q": (1, [".####.", "##..##", "##..##", "##..##", "##.###", "##..##", ".###.#"]),
    "R": (1, ["#####.", "##..##", "##..##", "#####.", "####..", "##.##.", "##..##"]),
    "S": (1, [".####.", "##..##", "##....", ".####.", "....##", "##..##", ".####."]),
    "T": (1, ["######", "..##..", "..##..", "..##..", "..##..", "..##..", "..##.."]),
    "U": (1, ["##..##", "##..##", "##..##", "##..##", "##..##", "##..##", ".####."]),
    "V": (1, ["##..##", "##..##", "##..##", "##..##", "##..##", ".####.", "..##.."]),
    "W": (1, ["##...##", "##...##", "##...##", "##.#.##", "#######", "###.###", "##...##"]),
    "X": (1, ["##..##", "##..##", ".####.", "..##..", ".####.", "##..##", "##..##"]),
    "Y": (1, ["##..##", "##..##", "##..##", ".####.", "..##..", "..##..", "..##.."]),
    "Z": (1, ["######", "....##", "...##.", "..##..", ".##...", "##....", "######"]),

    "a": (3, [".####.", "....##", ".#####", "##..##", ".#####"]),
    "b": (1, ["##....", "##....", "#####.", "##..##", "##..##", "##..##", "#####."]),
    "c": (3, [".####", "##...", "##...", "##...", ".####"]),
    "d": (1, ["....##", "....##", ".#####", "##..##", "##..##", "##..##", ".#####"]),
    "e": (3, [".####.", "##..##", "######", "##....", ".####."]),
    "f": (1, ["..###", ".##..", ".##..", "####.", ".##..", ".##..", ".##.."]),
    "g": (3, [".#####", "##..##", "##..##", "##..##", ".#####", "....##", ".####."]),
    "h": (1, ["##....", "##....", "#####.", "##..##", "##..##", "##..##", "##..##"]),
    "i": (1, ["##", "..", "##", "##", "##", "##", "##"]),
    "j": (1, ["..##", "....", "..##", "..##", "..##", "..##", "..##", "..##", "###."]),
    "k": (1, ["##....", "##....", "##..##", "##.##.", "####..", "##.##.", "##..##"]),
    "l": (1, ["##.", "##.", "##.", "##.", "##.", "##.", ".##"]),
    "m": (3, ["######.", "##.#.##", "##.#.##", "##.#.##", "##.#.##"]),
    "n": (3, ["#####.", "##..##", "##..##", "##..##", "##..##"]),
    "o": (3, [".####.", "##..##", "##..##", "##..##", ".####."]),
    "p": (3, ["#####.", "##..##", "##..##", "##..##", "#####.", "##....", "##...."]),
    "q": (3, [".#####", "##..##", "##..##", "##..##", ".#####", "....##", "....##"]),
    "r": (3, ["##.###", "###...", "##....", "##....", "##...."]),
    "s": (3, [".#####", "##....", ".####.", "....##", "#####."]),
    "t": (2, [".##..", "####.", ".##..", ".##..", ".##..", "..###"]),
    "u": (3, ["##..##", "##..##", "##..##", "##..##", ".#####"]),
    "v": (3, ["##..##", "##..##", "##..##", ".####.", "..##.."]),
    "w": (3, ["##.#.##", "##.#.##", "##.#.##", "##.#.##", ".##.##."]),
    "x": (3, ["##..##", ".####.", "..##..", ".####.", "##..##"]),
    "y": (3, ["##..##", "##..##", "##..##", "##..##", ".#####", "....##", ".####."]),
    "z": (3, ["######", "...##.", "..##..", ".##...", "######"]),

    "0": (1, [".####.", "##..##", "##.###", "######", "###.##", "##..##", ".####."]),
    "1": (1, ["..##..", ".###..", "..##..", "..##..", "..##..", "..##..", ".####."]),
    "2": (1, [".####.", "##..##", "....##", "...##.", "..##..", ".##...", "######"]),
    "3": (1, [".####.", "##..##", "....##", "..###.", "....##", "##..##", ".####."]),
    "4": (1, ["...###", "..####", ".##.##", "##..##", "######", "....##", "....##"]),
    "5": (1, ["######", "##....", "#####.", "....##", "....##", "##..##", ".####."]),
    "6": (1, [".####.", "##....", "##....", "#####.", "##..##", "##..##", ".####."]),
    "7": (1, ["######", "....##", "...##.", "..##..", "..##..", "..##..", "..##.."]),
    "8": (1, [".####.", "##..##", "##..##", ".####.", "##..##", "##..##", ".####."]),
    "9": (1, [".####.", "##..##", "##..##", ".#####", "....##", "....##", ".####."]),

    ".": (6, ["##", "##"]),
    ",": (6, ["##", "##", ".#", "#."]),
    ":": (3, ["##", "##", "..", "##", "##"]),
    ";": (3, ["##", "##", "..", "##", "##", ".#", "#."]),
    "!": (1, ["##", "##", "##", "##", "##", "..", "##"]),
    "?": (1, [".####.", "##..##", "....##", "...##.", "..##..", "......", "..##.."]),
    "¡": (3, ["##", "..", "##", "##", "##", "##", "##"]),
    "¿": (3, ["..##..", "......", "..##..", ".##...", "##....", "##..##", ".####."]),
    "'": (1, ["##", "##", "#."]),
    '"': (1, ["##.##", "##.##", "#..#."]),
    "«": (3, ["..#..#", ".#..#.", "#..#..", ".#..#.", "..#..#"]),
    "»": (3, ["#..#..", ".#..#.", "..#..#", ".#..#.", "#..#.."]),
    "-": (5, ["####"]),
    "–": (5, ["######"]),
    "—": (5, ["##########"]),
    "…": (6, ["##.##.##", "##.##.##"]),
    "(": (1, ["..##", ".##.", "##..", "##..", "##..", "##..", ".##.", "..##"]),
    ")": (1, ["##..", ".##.", "..##", "..##", "..##", "..##", ".##.", "##.."]),
    "[": (1, ["###", "##.", "##.", "##.", "##.", "##.", "##.", "###"]),
    "]": (1, ["###", ".##", ".##", ".##", ".##", ".##", ".##", "###"]),
    "/": (1, ["....##", "...##.", "...##.", "..##..", ".##...", ".##...", "##...."]),
    "+": (3, ["..##..", "..##..", "######", "..##..", "..##.."]),
    "=": (4, ["######", "......", "######"]),
    "<": (1, ["...##", "..##.", ".##..", "##...", ".##..", "..##.", "...##"]),
    ">": (1, ["##...", ".##..", "..##.", "...##", "..##.", ".##..", "##..."]),
    "%": (1, ["##...#", "##..#.", "...#..", "..#...", ".#....", "#...##", "#...##"]),
    "&": (1, [".###..", "##.##.", "##.##.", ".###..", "##.#.#", "##..#.", ".###.#"]),
    "#": (1, [".#..#.", "######", ".#..#.", ".#..#.", ".#..#.", "######", ".#..#."]),
    "*": (1, ["#.#.#", ".###.", "#####", ".###.", "#.#.#"]),
    "_": (8, ["######"]),
    "·": (4, ["##", "##"]),
    "▸": (2, ["#....", "###..", "#####", "###..", "#...."]),
    "►": (2, ["#....", "###..", "#####", "###..", "#...."]),
    "◂": (2, ["....#", "..###", "#####", "..###", "....#"]),
    "©": (1, [".#####.", "#.....#", "#.###.#", "#.#...#", "#.###.#", "#.....#", ".#####."]),
    "´": (1, ["..##", ".##."]),
}

ACCENTS = {
    "acute": ["..##", ".##."],
    "dieresis": ["##.##"],
    "tilde": [".##.#", "#.##."],
}

COMPOSED = {
    "á": ("a", "acute"), "é": ("e", "acute"), "í": ("dotless_i", "acute"), "ó": ("o", "acute"),
    "ú": ("u", "acute"), "ü": ("u", "dieresis"), "ñ": ("n", "tilde"),
    "Á": ("A", "acute"), "É": ("E", "acute"), "Í": ("I", "acute"), "Ó": ("O", "acute"),
    "Ú": ("U", "acute"), "Ü": ("U", "dieresis"), "Ñ": ("N", "tilde"),
}


def pixels_of(top, rows):
    return {(x, top + r) for r, row in enumerate(rows) for x, ch in enumerate(row) if ch == "#"}


def compose(base_char, accent):
    if base_char == "dotless_i":
        base = pixels_of(3, ["##"] * 5)
        width = 2
    else:
        top, rows = G[base_char]
        base = pixels_of(top, rows)
        width = len(rows[0])
    mark = ACCENTS[accent]
    upper = base_char.isupper()
    rows = mark if len(mark) == 2 else ["." * len(mark[0])] + mark
    first_row = -1 if upper else 1
    offset = (width - len(mark[0])) // 2 + (1 if accent == "acute" and width >= 4 else 0)
    acc = {(x + offset, first_row + r) for r, row in enumerate(rows) for x, ch in enumerate(row) if ch == "#"}
    return base | acc


def glyph_pixels():
    glyphs = {}
    for ch, (top, rows) in G.items():
        glyphs[ch] = pixels_of(top, rows)
    for ch, (base, accent) in COMPOSED.items():
        glyphs[ch] = compose(base, accent)
    return glyphs


def contours_from_pixels(pixels):
    """Píxeles → rectángulos (tramos horizontales fundidos en vertical) → contornos en sentido horario."""
    if not pixels:
        return [], 0, 0
    min_x = min(x for x, _ in pixels)
    pixels = {(x - min_x, r) for x, r in pixels}
    width = max(x for x, _ in pixels) + 1
    rows = sorted({r for _, r in pixels})
    open_rects = {}
    rects = []
    for r in range(rows[0], rows[-1] + 2):
        runs = []
        xs = sorted(x for x, rr in pixels if rr == r)
        start = None
        for i, x in enumerate(xs):
            if start is None:
                start = x
            if i + 1 == len(xs) or xs[i + 1] != x + 1:
                runs.append((start, x + 1))
                start = None
        next_open = {}
        for run in runs:
            if run in open_rects:
                next_open[run] = open_rects.pop(run)
            else:
                next_open[run] = r
        for run, r0 in open_rects.items():
            rects.append((run[0], run[1], r0, r - 1))
        open_rects = next_open
    contours = []
    for x0, x1, r0, r1 in rects:
        y_top = (8 - r0) * PX - PX  # fila r ocupa [ (7-r)*PX, (8-r)*PX ]
        y_top = (8 - r0) * PX
        y_bot = (7 - r1) * PX
        X0, X1 = x0 * PX, x1 * PX
        contours.append([(X0, y_bot), (X0, y_top), (X1, y_top), (X1, y_bot)])
    return contours, width, min_x


def encode_glyph(contours):
    if not contours:
        return b"", (0, 0, 0, 0), 0, 0
    pts = [p for c in contours for p in c]
    xmin, xmax = min(p[0] for p in pts), max(p[0] for p in pts)
    ymin, ymax = min(p[1] for p in pts), max(p[1] for p in pts)
    data = struct.pack(">hhhhh", len(contours), xmin, ymin, xmax, ymax)
    end = -1
    for c in contours:
        end += len(c)
        data += struct.pack(">H", end)
    data += struct.pack(">H", 0)  # sin instrucciones de hinting
    data += bytes([0x01] * len(pts))  # todos los puntos sobre la curva, coordenadas de 2 bytes
    px_, py_ = 0, 0
    xs, ys = b"", b""
    for x, y in pts:
        xs += struct.pack(">h", x - px_)
        ys += struct.pack(">h", y - py_)
        px_, py_ = x, y
    data += xs + ys
    while len(data) % 4:
        data += b"\0"
    return data, (xmin, ymin, xmax, ymax), len(pts), len(contours)


def checksum(data):
    data += b"\0" * ((4 - len(data) % 4) % 4)
    return sum(struct.unpack(f">{len(data) // 4}I", data)) & 0xFFFFFFFF


def build_cmap(code_to_gid):
    codes = sorted(code_to_gid)
    segments = []
    for c in codes:
        if segments and c == segments[-1][1] + 1 and code_to_gid[c] == code_to_gid[segments[-1][1]] + 1:
            segments[-1][1] = c
        else:
            segments.append([c, c])
    segments.append([0xFFFF, 0xFFFF])
    seg_x2 = len(segments) * 2
    search = 2 * 2 ** (len(segments).bit_length() - 1)
    entry = (len(segments).bit_length() - 1)
    ends = b"".join(struct.pack(">H", e) for _, e in segments)
    starts = b"".join(struct.pack(">H", s) for s, _ in segments)
    deltas = b""
    for s, _ in segments:
        delta = 1 if s == 0xFFFF else (code_to_gid[s] - s)
        deltas += struct.pack(">h", ((delta + 32768) % 65536) - 32768)
    ranges = b"\0\0" * len(segments)
    body = struct.pack(">HHHH", seg_x2, search, entry, seg_x2 - search) + ends + b"\0\0" + starts + deltas + ranges
    sub = struct.pack(">HHH", 4, 6 + len(body), 0) + body
    header = struct.pack(">HH", 0, 2) + struct.pack(">HHI", 0, 3, 20) + struct.pack(">HHI", 3, 1, 20)
    return header + sub


def build_name():
    strings = {1: FAMILY, 2: "Regular", 3: f"{FAMILY} Regular 1.0", 4: f"{FAMILY} Regular", 5: "Version 1.000",
               6: "KeeperGothic-Regular"}
    records, blob = b"", b""
    for nid, text in strings.items():
        enc = text.encode("utf-16-be")
        records += struct.pack(">HHHHHH", 3, 1, 0x409, nid, len(enc), len(blob))
        blob += enc
    return struct.pack(">HHH", 0, len(strings), 6 + 12 * len(strings)) + records + blob


def main():
    pix = glyph_pixels()
    chars = sorted(pix, key=ord)
    # glifo 0: .notdef (caja), 1: espacio, luego los caracteres en orden de código
    notdef = [[(100, 0), (100, 700), (500, 700), (500, 0)], [(200, 100), (400, 100), (400, 600), (200, 600)]]
    glyph_records = [(".notdef", notdef, 600, 100), ("space", [], 400, 0)]
    for ch in chars:
        contours, width, _ = contours_from_pixels(pix[ch])
        glyph_records.append((ch, contours, (width + 1) * PX, 0))

    code_to_gid = {32: 1, 0xA0: 1}
    for gid, (ch, _, _, _) in enumerate(glyph_records):
        if len(ch) == 1 and gid > 1:
            code_to_gid[ord(ch)] = gid
    code_to_gid.pop(0xA0)

    glyf, loca, hmtx = b"", [], b""
    max_pts = max_cont = 0
    gx0 = gy0 = 10 ** 6
    gx1 = gy1 = -10 ** 6
    adv_max = 0
    for _, contours, advance, _ in glyph_records:
        loca.append(len(glyf))
        data, (x0, y0, x1, y1), npts, ncont = encode_glyph(contours)
        glyf += data
        max_pts, max_cont = max(max_pts, npts), max(max_cont, ncont)
        if data:
            gx0, gy0, gx1, gy1 = min(gx0, x0), min(gy0, y0), max(gx1, x1), max(gy1, y1)
        hmtx += struct.pack(">Hh", advance, x0 if data else 0)
        adv_max = max(adv_max, advance)
    loca.append(len(glyf))
    num = len(glyph_records)

    now = int(time.time()) + 2082844800  # segundos desde 1904
    head = struct.pack(">IIIIHHqqhhhhHHhhh", 0x00010000, 0x00010000, 0, 0x5F0F3CF5, 0x000B, UPM, now, now,
                       gx0, gy0, gx1, gy1, 0, 8, 2, 1, 0)
    hhea = struct.pack(">IhhhHhhhhhhhhhhhH", 0x00010000, ASCENT, -DESCENT, LINE_GAP, adv_max, 0, 0, gx1, 1, 0, 0,
                       0, 0, 0, 0, 0, num)
    maxp = struct.pack(">IHHHHHHHHHHHHHH", 0x00010000, num, max_pts, max_cont, 0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0)
    os2 = struct.pack(">HhHHHhhhhhhhhhhh10sIIII4sHHHhhhHHIIhhHHH", 4, 600, 700, 5, 0, 650, 700, 0, 140, 650, 700, 0,
                      480, 100, 300, 0, bytes([2, 0, 8, 0, 0, 0, 0, 0, 0, 0]), 0x00000003, 0x02000000, 0, 0,
                      b"KOMF", 0x0040, 32, min(0xFFFF, max(code_to_gid)), ASCENT, -DESCENT, LINE_GAP,
                      ASCENT + 100, DESCENT + 100, 1, 0, 500, 700, 0, 32, 1)
    post = struct.pack(">IIhhIIIII", 0x00030000, 0, -100, 100, 0, 0, 0, 0, 0)
    tables = {
        b"OS/2": os2, b"cmap": build_cmap(code_to_gid), b"glyf": glyf, b"head": head, b"hhea": hhea,
        b"hmtx": hmtx, b"loca": b"".join(struct.pack(">I", o) for o in loca), b"maxp": maxp,
        b"name": build_name(), b"post": post,
    }
    tags = sorted(tables)
    n_tables = len(tags)
    search = 16 * 2 ** (n_tables.bit_length() - 1)
    header = struct.pack(">IHHHH", 0x00010000, n_tables, search, n_tables.bit_length() - 1, n_tables * 16 - search)
    offset = 12 + 16 * n_tables
    directory, body = b"", b""
    head_offset = 0
    for tag in tags:
        data = tables[tag]
        if tag == b"head":
            head_offset = offset
        directory += struct.pack(">4sIII", tag, checksum(data), offset, len(data))
        padded = data + b"\0" * ((4 - len(data) % 4) % 4)
        body += padded
        offset += len(padded)
    font = bytearray(header + directory + body)
    adjust = (0xB1B0AFBA - checksum(bytes(font))) & 0xFFFFFFFF
    font[head_offset + 8:head_offset + 12] = struct.pack(">I", adjust)
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    with open(OUT, "wb") as f:
        f.write(font)
    print(f"[KOM] {os.path.relpath(OUT, ROOT)}: {num} glifos, {len(font)} bytes")


if __name__ == "__main__":
    main()
