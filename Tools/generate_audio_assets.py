"""
The Keeper of Memories — síntesis procedural de música y efectos (Python 3, solo biblioteca estándar).

Genera archivos .wav reales (PCM 16 bits, mono, 22 050 Hz) en Assets/_Project/Audio/ sin librerías
externas: solo `wave`, `struct`, `math`, `random` y `array`.

Técnicas (temario de síntesis digital):
  - Osciladores por tabla de onda (wavetable) con acumulador de fase: mucho más rápido que llamar a
    math.sin por muestra. Cada timbre (piano, órgano, coro, clave, cuerdas) es una suma de armónicos.
  - Envolventes ADSR / decaimiento exponencial multiplicativo.
  - Filtros de un polo (paso bajo / alto) y filtro de estado variable (Chamberlin) para barridos.
  - Reverberación de Schroeder (4 filtros peine + 2 pasa-todo) para la acústica de catedral.
  - Bucle sin costura: se renderiza la cola (reverb y release) más allá del final y se suma al inicio.

Música:
  mus_menu_theme      Re menor, órgano + arpegios de piano + campanas (menú)
  mus_exploration     La menor, clave + cuerdas (niveles)
  mus_intro_story     Mi menor, piano solo con colchón (cinemática)
  mus_boss_battle     Do menor, 150 BPM, ostinato de órgano, coro y timbales (jefe)
  mus_epilogue        Re mayor, caja de música y cuerdas (El Árbol que Susurra / créditos)
SFX:
  corte de espada, impacto, salto, dash, aterrizaje, purificación (acorde dorado), ítem, curación,
  rugido/transformación del jefe, daño recibido, muerte de enemigo, disparo de tinta, checkpoint,
  apertura de sello, portal, clic y hover de UI, tecla de máquina de escribir.

Uso:
  python Tools/generate_audio_assets.py [--only music|sfx] [--fast]
"""

import argparse
import math
import os
import random
import struct
import wave
from array import array

SR = 22050
TABLE_SIZE = 2048
TABLE_MASK = TABLE_SIZE - 1

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
OUT_MUSIC = os.path.join(ROOT, "Assets", "_Project", "Audio", "Music")
OUT_SFX = os.path.join(ROOT, "Assets", "_Project", "Audio", "SFX")

rng = random.Random(1987)


# ================================================================================ utilidades

def midi(note):
    """Número MIDI → frecuencia (La4 = 69 = 440 Hz)."""
    return 440.0 * 2.0 ** ((note - 69) / 12.0)


NOTE_INDEX = {"C": 0, "D": 2, "E": 4, "F": 5, "G": 7, "A": 9, "B": 11}


def n(name):
    """'D4', 'Bb3', 'F#5' → número MIDI."""
    letter = name[0]
    rest = name[1:]
    acc = 0
    while rest and rest[0] in "#b":
        acc += 1 if rest[0] == "#" else -1
        rest = rest[1:]
    return 12 * (int(rest) + 1) + NOTE_INDEX[letter] + acc


def buffer(seconds):
    return array("f", bytes(4 * int(seconds * SR)))


def make_table(harmonics):
    """Tabla de onda: harmonics = [(número de armónico, amplitud)] (suma de senos)."""
    table = array("f", [0.0]) * TABLE_SIZE
    for i in range(TABLE_SIZE):
        x = 2.0 * math.pi * i / TABLE_SIZE
        table[i] = sum(a * math.sin(h * x) for h, a in harmonics)
    peak = max(abs(v) for v in table) or 1.0
    for i in range(TABLE_SIZE):
        table[i] /= peak
    return table


TABLES = {
    "sine": make_table([(1, 1.0)]),
    "piano_bright": make_table([(1, 1.0), (2, 0.55), (3, 0.32), (4, 0.22), (5, 0.12), (6, 0.08), (7, 0.05)]),
    "piano_soft": make_table([(1, 1.0), (2, 0.25), (3, 0.08)]),
    "organ": make_table([(1, 1.0), (2, 0.7), (3, 0.35), (4, 0.45), (6, 0.2), (8, 0.25)]),
    "organ_reed": make_table([(h, 1.0 / h) for h in range(1, 12)]),
    "choir": make_table([(1, 1.0), (2, 0.45), (3, 0.6), (4, 0.2), (5, 0.35), (7, 0.1)]),
    "harpsi": make_table([(h, (1.0 / h) * (0.6 if h % 2 == 0 else 1.0)) for h in range(1, 16)]),
    "strings": make_table([(h, 1.0 / h) for h in range(1, 10)]),
    "bell": make_table([(1, 1.0), (2.0, 0.6), (3.0, 0.25), (4.2, 0.35), (5.4, 0.2)]),
    "musicbox": make_table([(1, 1.0), (3, 0.3), (5, 0.12)]),
    "square": make_table([(h, 1.0 / h) for h in range(1, 14, 2)]),
    "saw": make_table([(h, 1.0 / h) for h in range(1, 20)]),
}


def osc_note(buf, start, dur, freq, table, amp=0.3, attack=0.01, decay=None, release=0.2,
             sustain=1.0, vibrato=0.0, vib_rate=5.0, detune=0.0, table2=None, morph=0.0):
    """Suma una nota al búfer.

    decay: si no es None, constante de tiempo (s) del decaimiento exponencial (piano, campana).
    sustain: nivel tras el ataque cuando no hay decay (órgano, cuerdas).
    table2 + morph: cruza de una tabla brillante a otra suave a medida que la nota decae.
    """
    s0 = int(start * SR)
    total = int((dur + release) * SR)
    if s0 >= len(buf):
        return
    total = min(total, len(buf) - s0)
    hold = int(dur * SR)
    att = max(1, int(attack * SR))
    rel = max(1, int(release * SR))
    inc = freq * (1.0 + detune) * TABLE_SIZE / SR
    phase = rng.random() * TABLE_SIZE
    dec_mul = math.exp(-1.0 / (decay * SR)) if decay else 1.0
    level = 1.0
    rel_level = None
    vib_inc = 2.0 * math.pi * vib_rate / SR
    vib_phase = 0.0
    t2 = table2
    for i in range(total):
        if i < att:
            env = i / att
        else:
            env = 1.0
        if decay:
            level *= dec_mul
            env *= level
        else:
            env *= sustain if i >= att else 1.0
        if i >= hold:
            if rel_level is None:
                rel_level = env
            env = rel_level * (1.0 - (i - hold) / rel)
            if env <= 0.0:
                break
        if vibrato:
            vib_phase += vib_inc
            p_inc = inc * (1.0 + vibrato * math.sin(vib_phase))
        else:
            p_inc = inc
        idx = int(phase) & TABLE_MASK
        v = table[idx]
        if t2 is not None:
            m = morph + (1.0 - morph) * (1.0 - level)
            v = v * (1.0 - m) + t2[idx] * m
        buf[s0 + i] += v * env * amp
        phase += p_inc


def noise_burst(buf, start, dur, amp=0.3, attack=0.002, decay=0.08, lowpass=1.0, highpass=0.0):
    """Ruido blanco filtrado con decaimiento exponencial (percusión, golpes, chispas)."""
    s0 = int(start * SR)
    total = min(int(dur * SR), len(buf) - s0)
    att = max(1, int(attack * SR))
    dec_mul = math.exp(-1.0 / (decay * SR))
    level = 1.0
    lp = 0.0
    hp_prev_in = 0.0
    hp = 0.0
    for i in range(total):
        x = rng.random() * 2.0 - 1.0
        lp += lowpass * (x - lp)
        y = lp
        if highpass > 0.0:
            hp = highpass * (hp + y - hp_prev_in)
            hp_prev_in = y
            y = hp
        env = (i / att) if i < att else 1.0
        level *= dec_mul
        buf[s0 + i] += y * env * level * amp


def sweep_tone(buf, start, dur, f0, f1, table, amp=0.3, attack=0.005, curve=1.0, decay=None):
    """Tono con barrido de frecuencia exponencial f0 → f1 (chirridos, caídas, timbales)."""
    s0 = int(start * SR)
    total = min(int(dur * SR), len(buf) - s0)
    att = max(1, int(attack * SR))
    phase = 0.0
    dec_mul = math.exp(-1.0 / (decay * SR)) if decay else 1.0
    level = 1.0
    for i in range(total):
        t = (i / total) ** curve
        f = f0 * (f1 / f0) ** t
        env = (i / att) if i < att else 1.0
        if decay:
            level *= dec_mul
            env *= level
        else:
            env *= 1.0 - i / total
        buf[s0 + i] += table[int(phase) & TABLE_MASK] * env * amp
        phase += f * TABLE_SIZE / SR


def svf_noise_sweep(buf, start, dur, f0, f1, q=0.5, amp=0.4, attack=0.01, shape=1.0):
    """Ruido por un filtro pasa-banda de estado variable cuya frecuencia barre f0 → f1 (whoosh)."""
    s0 = int(start * SR)
    total = min(int(dur * SR), len(buf) - s0)
    low = band = 0.0
    att = max(1, int(attack * SR))
    for i in range(total):
        t = i / total
        f = f0 * (f1 / f0) ** t
        fc = 2.0 * math.sin(math.pi * min(f, SR * 0.24) / SR)
        x = rng.random() * 2.0 - 1.0
        low += fc * band
        high = x - low - q * band
        band += fc * high
        env = (i / att) if i < att else (1.0 - t) ** shape
        buf[s0 + i] += band * env * amp


def lowpass(buf, cutoff):
    a = 1.0 - math.exp(-2.0 * math.pi * cutoff / SR)
    y = 0.0
    for i in range(len(buf)):
        y += a * (buf[i] - y)
        buf[i] = y


def reverb(buf, mix=0.3, room=0.82, damp=0.25):
    """Reverb de Schroeder (Freeverb mono simplificado): 4 peines con amortiguación + 2 pasa-todo."""
    scale = SR / 44100.0
    combs = [int(d * scale) for d in (1116, 1188, 1277, 1356)]
    allpasses = [int(d * scale) for d in (556, 441)]
    comb_bufs = [array("f", bytes(4 * d)) for d in combs]
    comb_idx = [0] * 4
    comb_store = [0.0] * 4
    ap_bufs = [array("f", bytes(4 * d)) for d in allpasses]
    ap_idx = [0] * 2
    out = array("f", bytes(4 * len(buf)))
    d1 = 1.0 - damp
    for i in range(len(buf)):
        x = buf[i] * 0.2
        acc = 0.0
        for c in range(4):
            cb = comb_bufs[c]
            j = comb_idx[c]
            y = cb[j]
            comb_store[c] = y * d1 + comb_store[c] * damp
            cb[j] = x + comb_store[c] * room
            comb_idx[c] = j + 1 if j + 1 < combs[c] else 0
            acc += y
        for a in range(2):
            ab = ap_bufs[a]
            j = ap_idx[a]
            bo = ab[j]
            ab[j] = acc + bo * 0.5
            acc = bo - acc
            ap_idx[a] = j + 1 if j + 1 < allpasses[a] else 0
        out[i] = buf[i] * (1.0 - mix) + acc * mix
    return out


def fold_loop(buf, loop_seconds):
    """Suma la cola posterior al final del bucle sobre el principio: el bucle no tiene costura."""
    length = int(loop_seconds * SR)
    tail = len(buf) - length
    for i in range(min(tail, length)):
        buf[i] += buf[length + i]
    return buf[:length]


def finalize(buf, peak=0.89, fade_in=0.0, fade_out=0.0):
    """Saturación suave (tanh), normalización y fundidos."""
    for i in range(len(buf)):
        buf[i] = math.tanh(buf[i] * 1.2)
    m = max(abs(v) for v in buf) or 1.0
    g = peak / m
    fi = int(fade_in * SR)
    fo = int(fade_out * SR)
    total = len(buf)
    for i in range(total):
        v = buf[i] * g
        if fi and i < fi:
            v *= i / fi
        if fo and i > total - fo:
            v *= (total - i) / fo
        buf[i] = v
    return buf


def write_wav(path, buf):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    data = bytearray()
    pack = struct.Struct("<h").pack
    for v in buf:
        data += pack(int(max(-1.0, min(1.0, v)) * 32767))
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(bytes(data))
    print(f"[KOM] {os.path.relpath(path, ROOT)}  ({len(buf) / SR:.1f} s)")


# ================================================================================ armonía

def triad(root, quality):
    """Acorde como notas MIDI desde la fundamental."""
    shapes = {"m": (0, 3, 7), "M": (0, 4, 7), "7": (0, 4, 7, 10), "m7": (0, 3, 7, 10), "sus4": (0, 5, 7),
              "dim": (0, 3, 6)}
    return [root + i for i in shapes[quality]]


# ================================================================================ música

def song_menu(fast):
    """Re menor, 66 BPM. Órgano sostenido, arpegio de piano en corcheas y melodía de campanas."""
    bpm = 66
    beat = 60.0 / bpm
    bar = beat * 4
    prog = [("D3", "m"), ("Bb2", "M"), ("G2", "m"), ("A2", "M"), ("D3", "m"), ("F2", "M"),
            ("G2", "m"), ("A2", "7"), ("Bb2", "M"), ("G2", "m"), ("A2", "sus4"), ("A2", "M")]
    if fast:
        prog = prog[:4]
    loop = bar * len(prog)
    buf = buffer(loop + 4.0)
    for b, (root, q) in enumerate(prog):
        t0 = b * bar
        chord = triad(n(root), q)
        for note in chord:
            osc_note(buf, t0, bar, midi(note + 12), TABLES["organ"], amp=0.07, attack=0.5, release=1.0,
                     vibrato=0.003, vib_rate=4.5)
        osc_note(buf, t0, bar, midi(chord[0] - 12), TABLES["organ_reed"], amp=0.06, attack=0.3, release=0.8)
        arp = [chord[0] + 12, chord[2] + 12, chord[0] + 24, chord[1] + 24, chord[0] + 24, chord[2] + 12,
               chord[1] + 12, chord[2] + 12]
        for k, note in enumerate(arp):
            osc_note(buf, t0 + k * beat / 2, beat * 0.9, midi(note), TABLES["piano_bright"], amp=0.10,
                     attack=0.004, decay=0.7, release=0.4, table2=TABLES["piano_soft"], morph=0.2)
    melody = [(0, 0, "A5", 2), (0, 2, "F5", 1), (0, 3, "E5", 1), (1, 0, "D5", 3), (2, 0, "Bb4", 2),
              (2, 2, "D5", 2), (3, 0, "C#5", 4), (4, 0, "A5", 2), (4, 2, "C6", 1), (4, 3, "A5", 1),
              (5, 0, "F5", 3), (6, 0, "G5", 1.5), (6, 1.5, "F5", 0.5), (6, 2, "E5", 2), (7, 0, "E5", 2),
              (7, 2, "C#5", 2), (8, 0, "D5", 2), (8, 2, "F5", 2), (9, 0, "Bb5", 3), (10, 0, "A5", 2),
              (10, 2, "G5", 2), (11, 0, "A5", 4)]
    for bar_i, b_off, note, beats in melody:
        if bar_i >= len(prog):
            continue
        osc_note(buf, bar_i * bar + b_off * beat, beats * beat, midi(n(note)), TABLES["bell"], amp=0.09,
                 attack=0.003, decay=1.2, release=0.8)
    buf = reverb(buf, mix=0.38, room=0.86)
    return finalize(fold_loop(buf, loop))


def song_exploration(fast):
    """La menor, 70 BPM. Clave en semicorcheas suaves y cuerdas graves: exploración tensa y triste."""
    bpm = 70
    beat = 60.0 / bpm
    bar = beat * 4
    prog = [("A2", "m"), ("F2", "M"), ("C3", "M"), ("E2", "M"), ("A2", "m"), ("D3", "m"),
            ("E2", "sus4"), ("E2", "M"), ("F2", "M"), ("G2", "M"), ("E2", "M"), ("E2", "7")]
    if fast:
        prog = prog[:4]
    loop = bar * len(prog)
    buf = buffer(loop + 4.0)
    for b, (root, q) in enumerate(prog):
        t0 = b * bar
        chord = triad(n(root), q)
        for note in chord:
            osc_note(buf, t0, bar, midi(note + 12), TABLES["strings"], amp=0.05, attack=0.8, release=1.2,
                     vibrato=0.004, detune=0.002)
            osc_note(buf, t0, bar, midi(note + 12), TABLES["strings"], amp=0.04, attack=0.9, release=1.2,
                     vibrato=0.004, detune=-0.003)
        osc_note(buf, t0, bar * 0.95, midi(chord[0] - 12), TABLES["piano_soft"], amp=0.12, attack=0.01,
                 decay=2.5, release=0.6)
        pattern = [0, 2, 1, 2, 0 + 12, 2, 1, 2]
        for k in range(8):
            idx = pattern[k]
            note = chord[idx % len(chord)] + 12 + (12 if idx >= 12 else 0)
            osc_note(buf, t0 + k * beat / 2, beat * 0.4, midi(note + 12), TABLES["harpsi"], amp=0.06,
                     attack=0.002, decay=0.25, release=0.1)
    buf = reverb(buf, mix=0.32, room=0.84)
    return finalize(fold_loop(buf, loop))


def song_intro(fast):
    """Mi menor, 60 BPM. Piano solo con colchón de cuerdas: la cinemática de la historia."""
    bpm = 60
    beat = 60.0 / bpm
    bar = beat * 4
    prog = [("E3", "m"), ("C3", "M"), ("G2", "M"), ("D3", "M"), ("E3", "m"), ("A2", "m"),
            ("B2", "7"), ("B2", "M"), ("C3", "M"), ("D3", "M"), ("B2", "m"), ("E3", "m"),
            ("A2", "m"), ("B2", "sus4"), ("B2", "7"), ("E3", "m")]
    if fast:
        prog = prog[:4]
    loop = bar * len(prog)
    buf = buffer(loop + 5.0)
    melody_by_bar = {
        0: [("B4", 0, 2), ("G4", 2, 1), ("F#4", 3, 1)], 1: [("E4", 0, 3), ("G4", 3, 1)],
        2: [("D5", 0, 2), ("B4", 2, 2)], 3: [("A4", 0, 4)], 4: [("B4", 0, 1), ("E5", 1, 2), ("D5", 3, 1)],
        5: [("C5", 0, 3), ("B4", 3, 1)], 6: [("A4", 0, 2), ("D#5", 2, 2)], 7: [("F#5", 0, 4)],
        8: [("G5", 0, 2), ("E5", 2, 2)], 9: [("F#5", 0, 2), ("D5", 2, 2)], 10: [("D5", 0, 3), ("C#5", 3, 1)],
        11: [("B4", 0, 4)], 12: [("C5", 0, 2), ("E5", 2, 2)], 13: [("D5", 0, 2), ("B4", 2, 2)],
        14: [("A4", 0, 2), ("F#4", 2, 2)], 15: [("E4", 0, 4)],
    }
    for b, (root, q) in enumerate(prog):
        t0 = b * bar
        chord = triad(n(root), q)
        for note in chord:
            osc_note(buf, t0, bar, midi(note + 12), TABLES["strings"], amp=0.035, attack=1.2, release=1.5,
                     vibrato=0.003)
        for k, note in enumerate([chord[0], chord[2], chord[0] + 12, chord[2]]):
            osc_note(buf, t0 + k * beat, beat * 1.5, midi(note), TABLES["piano_bright"], amp=0.09, attack=0.004,
                     decay=1.4, release=0.5, table2=TABLES["piano_soft"], morph=0.3)
        for note, off, beats in melody_by_bar.get(b, []):
            osc_note(buf, t0 + off * beat, beats * beat, midi(n(note)), TABLES["piano_bright"], amp=0.14,
                     attack=0.003, decay=1.8, release=0.8, table2=TABLES["piano_soft"], morph=0.1)
    buf = reverb(buf, mix=0.42, room=0.88)
    return finalize(fold_loop(buf, loop))


def drum_kick(buf, t, amp=0.55):
    sweep_tone(buf, t, 0.35, 150.0, 42.0, TABLES["sine"], amp=amp, attack=0.001, curve=0.35, decay=0.12)


def drum_snare(buf, t, amp=0.25):
    noise_burst(buf, t, 0.22, amp=amp, decay=0.07, lowpass=0.6, highpass=0.7)
    sweep_tone(buf, t, 0.12, 260.0, 180.0, TABLES["sine"], amp=amp * 0.6, decay=0.05)


def timpani(buf, t, note, amp=0.4):
    sweep_tone(buf, t, 1.2, midi(note) * 1.04, midi(note), TABLES["sine"], amp=amp, attack=0.002, curve=0.2,
               decay=0.5)
    noise_burst(buf, t, 0.08, amp=amp * 0.25, decay=0.03, lowpass=0.2)


def song_boss(fast):
    """Do menor, 150 BPM. Ostinato de órgano en semicorcheas, bajo, coro, timbales y caja."""
    bpm = 150
    beat = 60.0 / bpm
    bar = beat * 4
    prog = [("C3", "m"), ("C3", "m"), ("Ab2", "M"), ("Ab2", "M"), ("F2", "m"), ("F2", "m"), ("G2", "M"),
            ("G2", "7"), ("C3", "m"), ("C3", "m"), ("Ab2", "M"), ("Ab2", "M"), ("F2", "m"), ("G2", "M"),
            ("C3", "m"), ("Db3", "M"), ("Db3", "M"), ("G2", "M"), ("G2", "7"), ("G2", "M")]
    if fast:
        prog = prog[:4]
    loop = bar * len(prog)
    buf = buffer(loop + 3.0)
    for b, (root, q) in enumerate(prog):
        t0 = b * bar
        chord = triad(n(root), q)
        for note in chord:
            osc_note(buf, t0, bar, midi(note + 12), TABLES["choir"], amp=0.05, attack=0.25, release=0.5,
                     vibrato=0.006, vib_rate=5.5)
        ost = [chord[0] + 12, chord[0] + 24, chord[2] + 12, chord[0] + 24, chord[1] + 12, chord[0] + 24,
               chord[2] + 12, chord[1] + 24]
        for k in range(16):
            osc_note(buf, t0 + k * beat / 4, beat / 4 * 0.6, midi(ost[k % 8]), TABLES["organ_reed"], amp=0.055,
                     attack=0.003, release=0.04)
        for k in range(8):
            osc_note(buf, t0 + k * beat / 2, beat / 2 * 0.8, midi(chord[0] - 12 + (12 if k % 4 == 3 else 0)),
                     TABLES["saw"], amp=0.09, attack=0.004, release=0.05)
        osc_note(buf, t0, beat * 0.5, midi(chord[0] + 24), TABLES["saw"], amp=0.06, attack=0.005, release=0.15)
        osc_note(buf, t0, beat * 0.5, midi(chord[2] + 12), TABLES["saw"], amp=0.05, attack=0.005, release=0.15)
        drum_kick(buf, t0)
        drum_kick(buf, t0 + beat * 1.5, 0.4)
        drum_kick(buf, t0 + beat * 2)
        drum_snare(buf, t0 + beat)
        drum_snare(buf, t0 + beat * 3)
        if b % 2 == 1:
            for k in range(4):
                timpani(buf, t0 + beat * 3 + k * beat / 4, chord[0] - 12, amp=0.18 + k * 0.05)
    lowpass(buf, 7000)
    buf = reverb(buf, mix=0.22, room=0.78)
    return finalize(fold_loop(buf, loop))


def song_epilogue(fast):
    """Re mayor, 72 BPM. Caja de música y cuerdas: el amanecer bajo El Árbol que Susurra."""
    bpm = 72
    beat = 60.0 / bpm
    bar = beat * 4
    prog = [("D3", "M"), ("A2", "M"), ("B2", "m"), ("G2", "M"), ("D3", "M"), ("A2", "M"),
            ("G2", "M"), ("A2", "sus4"), ("B2", "m"), ("G2", "M"), ("E3", "m"), ("A2", "M")]
    if fast:
        prog = prog[:4]
    loop = bar * len(prog)
    buf = buffer(loop + 4.0)
    melody = ["F#5", "A5", "E5", "C#5", "D5", "F#5", "B4", "D5", "A4", "D5", "F#5", "E5"]
    for b, (root, q) in enumerate(prog):
        t0 = b * bar
        chord = triad(n(root), q)
        for note in chord:
            osc_note(buf, t0, bar, midi(note + 12), TABLES["strings"], amp=0.04, attack=1.0, release=1.4,
                     vibrato=0.004)
        for k, note in enumerate([chord[0] + 24, chord[1] + 24, chord[2] + 24, chord[1] + 24]):
            osc_note(buf, t0 + k * beat, beat, midi(note), TABLES["musicbox"], amp=0.07, attack=0.002,
                     decay=0.9, release=0.4)
        osc_note(buf, t0, bar, midi(n(melody[b % len(melody)])), TABLES["bell"], amp=0.08, attack=0.003,
                 decay=1.6, release=1.0)
        osc_note(buf, t0 + beat * 2.5, beat * 1.5, midi(n(melody[(b + 3) % len(melody)])), TABLES["musicbox"],
                 amp=0.05, attack=0.002, decay=1.0, release=0.6)
    buf = reverb(buf, mix=0.4, room=0.87)
    return finalize(fold_loop(buf, loop))


# ================================================================================ efectos

def sfx_sword_slash():
    buf = buffer(0.35)
    svf_noise_sweep(buf, 0.0, 0.26, 5500.0, 700.0, q=0.35, amp=0.9, attack=0.01, shape=1.6)
    osc_note(buf, 0.03, 0.05, 2400.0, TABLES["bell"], amp=0.08, attack=0.001, decay=0.06, release=0.05)
    return finalize(buf, 0.85)


def sfx_hit_impact():
    buf = buffer(0.3)
    sweep_tone(buf, 0.0, 0.25, 180.0, 48.0, TABLES["sine"], amp=0.9, attack=0.001, curve=0.4, decay=0.08)
    noise_burst(buf, 0.0, 0.12, amp=0.7, decay=0.025, lowpass=0.8)
    noise_burst(buf, 0.0, 0.2, amp=0.3, decay=0.06, lowpass=0.12)
    return finalize(buf, 0.9)


def sfx_jump():
    buf = buffer(0.22)
    sweep_tone(buf, 0.0, 0.16, 260.0, 620.0, TABLES["square"], amp=0.25, attack=0.003, curve=0.6)
    svf_noise_sweep(buf, 0.0, 0.18, 900.0, 2600.0, q=0.6, amp=0.35, shape=1.4)
    return finalize(buf, 0.7)


def sfx_land():
    buf = buffer(0.18)
    sweep_tone(buf, 0.0, 0.14, 120.0, 55.0, TABLES["sine"], amp=0.7, attack=0.001, decay=0.05)
    noise_burst(buf, 0.0, 0.08, amp=0.35, decay=0.02, lowpass=0.3)
    return finalize(buf, 0.6)


def sfx_dash():
    buf = buffer(0.38)
    svf_noise_sweep(buf, 0.0, 0.34, 1800.0, 400.0, q=0.25, amp=1.0, attack=0.015, shape=1.2)
    sweep_tone(buf, 0.0, 0.25, 520.0, 180.0, TABLES["sine"], amp=0.15, attack=0.005)
    return finalize(buf, 0.8)


def sfx_purify():
    """Acorde dorado: arpegio de campanas en Do mayor que se abre en un acorde sostenido brillante."""
    buf = buffer(3.4)
    notes = ["C5", "E5", "G5", "C6", "E6", "G6"]
    for i, note in enumerate(notes):
        osc_note(buf, i * 0.07, 2.0, midi(n(note)), TABLES["bell"], amp=0.16, attack=0.002, decay=1.3, release=1.0)
    for note in ("C4", "G4", "E5"):
        osc_note(buf, 0.35, 1.8, midi(n(note)), TABLES["choir"], amp=0.07, attack=0.4, release=1.0, vibrato=0.004)
    svf_noise_sweep(buf, 0.0, 1.2, 3000.0, 9000.0, q=0.8, amp=0.12, attack=0.2, shape=1.0)
    buf = reverb(buf, mix=0.45, room=0.88)
    return finalize(buf, 0.9)


def sfx_item_pickup():
    buf = buffer(0.9)
    for i, note in enumerate(("E6", "G#6", "B6", "E7")):
        osc_note(buf, i * 0.055, 0.25, midi(n(note)), TABLES["musicbox"], amp=0.2, attack=0.002, decay=0.25,
                 release=0.2)
    buf = reverb(buf, mix=0.3)
    return finalize(buf, 0.8)


def sfx_heal():
    buf = buffer(1.2)
    for i, note in enumerate(("A4", "C#5", "E5", "A5", "C#6")):
        osc_note(buf, i * 0.08, 0.5, midi(n(note)), TABLES["bell"], amp=0.14, attack=0.01, decay=0.5, release=0.4)
    svf_noise_sweep(buf, 0.0, 0.9, 1500.0, 6000.0, q=0.9, amp=0.15, attack=0.1)
    buf = reverb(buf, mix=0.35)
    return finalize(buf, 0.8)


def sfx_boss_roar():
    """Rugido / transformación: diente de sierra grave con vibrato lento, formante y ruido rasposo."""
    buf = buffer(2.6)
    for detune, amp in ((0.0, 0.35), (0.013, 0.25), (-0.017, 0.25)):
        osc_note(buf, 0.0, 2.0, 62.0, TABLES["saw"], amp=amp, attack=0.15, release=0.5, vibrato=0.06,
                 vib_rate=7.0, detune=detune)
    sweep_tone(buf, 0.0, 2.2, 110.0, 70.0, TABLES["organ_reed"], amp=0.3, attack=0.2, curve=0.8)
    svf_noise_sweep(buf, 0.0, 2.3, 700.0, 300.0, q=0.3, amp=0.7, attack=0.2, shape=0.7)
    timpani(buf, 0.0, n("C2"), amp=0.6)
    for i in range(len(buf)):
        buf[i] = math.tanh(buf[i] * 2.5)
    lowpass(buf, 2400)
    buf = reverb(buf, mix=0.35, room=0.85)
    return finalize(buf, 0.95)


def sfx_player_hurt():
    buf = buffer(0.4)
    sweep_tone(buf, 0.0, 0.3, 420.0, 160.0, TABLES["square"], amp=0.3, attack=0.002, curve=0.7)
    noise_burst(buf, 0.0, 0.16, amp=0.5, decay=0.04, lowpass=0.5)
    sweep_tone(buf, 0.0, 0.2, 160.0, 60.0, TABLES["sine"], amp=0.6, decay=0.06)
    return finalize(buf, 0.85)


def sfx_enemy_death():
    buf = buffer(0.9)
    svf_noise_sweep(buf, 0.0, 0.8, 2500.0, 200.0, q=0.4, amp=0.7, attack=0.01, shape=1.0)
    sweep_tone(buf, 0.0, 0.6, 300.0, 60.0, TABLES["organ_reed"], amp=0.3, attack=0.005)
    buf = reverb(buf, mix=0.3)
    return finalize(buf, 0.8)


def sfx_ink_shot():
    buf = buffer(0.4)
    sweep_tone(buf, 0.0, 0.25, 700.0, 160.0, TABLES["sine"], amp=0.6, attack=0.002, curve=0.5)
    sweep_tone(buf, 0.05, 0.2, 500.0, 120.0, TABLES["sine"], amp=0.35, attack=0.002, curve=0.5)
    svf_noise_sweep(buf, 0.0, 0.3, 600.0, 1600.0, q=0.5, amp=0.2)
    return finalize(buf, 0.75)


def sfx_checkpoint():
    buf = buffer(1.6)
    svf_noise_sweep(buf, 0.0, 0.5, 300.0, 1800.0, q=0.5, amp=0.5, attack=0.05)
    for i, note in enumerate(("D5", "A5", "D6")):
        osc_note(buf, 0.18 + i * 0.12, 0.8, midi(n(note)), TABLES["bell"], amp=0.14, attack=0.003, decay=0.9,
                 release=0.6)
    buf = reverb(buf, mix=0.4)
    return finalize(buf, 0.8)


def sfx_seal_open():
    buf = buffer(2.6)
    svf_noise_sweep(buf, 0.0, 2.0, 400.0, 8000.0, q=0.7, amp=0.35, attack=0.4, shape=0.8)
    for i, note in enumerate(("D4", "A4", "D5", "F#5", "A5", "D6")):
        osc_note(buf, 0.3 + i * 0.15, 1.0, midi(n(note)), TABLES["choir"], amp=0.06, attack=0.2, release=0.8)
        osc_note(buf, 0.3 + i * 0.15, 0.6, midi(n(note) + 12), TABLES["bell"], amp=0.08, attack=0.003, decay=0.8,
                 release=0.4)
    buf = reverb(buf, mix=0.45, room=0.88)
    return finalize(buf, 0.85)


def sfx_portal():
    buf = buffer(2.0)
    osc_note(buf, 0.0, 1.6, 110.0, TABLES["organ"], amp=0.3, attack=0.4, release=0.4, vibrato=0.02, vib_rate=3.0)
    svf_noise_sweep(buf, 0.0, 1.8, 300.0, 3000.0, q=0.5, amp=0.4, attack=0.3, shape=0.8)
    buf = reverb(buf, mix=0.4)
    return finalize(buf, 0.85)


def sfx_ui_click():
    buf = buffer(0.12)
    osc_note(buf, 0.0, 0.04, 1300.0, TABLES["square"], amp=0.25, attack=0.001, decay=0.02, release=0.02)
    osc_note(buf, 0.0, 0.06, 650.0, TABLES["bell"], amp=0.2, attack=0.001, decay=0.04, release=0.02)
    return finalize(buf, 0.6)


def sfx_ui_hover():
    buf = buffer(0.1)
    osc_note(buf, 0.0, 0.04, 2100.0, TABLES["sine"], amp=0.25, attack=0.002, decay=0.025, release=0.02)
    return finalize(buf, 0.4)


def sfx_typewriter():
    buf = buffer(0.06)
    noise_burst(buf, 0.0, 0.04, amp=0.6, decay=0.006, lowpass=0.9, highpass=0.5)
    osc_note(buf, 0.0, 0.015, 1800.0, TABLES["sine"], amp=0.15, attack=0.001, decay=0.008, release=0.01)
    return finalize(buf, 0.35)


MUSIC = {
    "mus_menu_theme": song_menu,
    "mus_exploration": song_exploration,
    "mus_intro_story": song_intro,
    "mus_boss_battle": song_boss,
    "mus_epilogue": song_epilogue,
}

SFX = {
    "sfx_sword_slash": sfx_sword_slash, "sfx_hit_impact": sfx_hit_impact, "sfx_jump": sfx_jump,
    "sfx_land": sfx_land, "sfx_dash": sfx_dash, "sfx_purify": sfx_purify, "sfx_item_pickup": sfx_item_pickup,
    "sfx_heal": sfx_heal, "sfx_boss_roar": sfx_boss_roar, "sfx_player_hurt": sfx_player_hurt,
    "sfx_enemy_death": sfx_enemy_death, "sfx_ink_shot": sfx_ink_shot, "sfx_checkpoint": sfx_checkpoint,
    "sfx_seal_open": sfx_seal_open, "sfx_portal": sfx_portal, "sfx_ui_click": sfx_ui_click,
    "sfx_ui_hover": sfx_ui_hover, "sfx_typewriter": sfx_typewriter,
}


def main():
    p = argparse.ArgumentParser(description="Audio procedural de The Keeper of Memories")
    p.add_argument("--only", choices=["music", "sfx"], default=None)
    p.add_argument("--fast", action="store_true", help="música corta (4 compases) para probar")
    args = p.parse_args()
    if args.only in (None, "sfx"):
        for name, fn in SFX.items():
            write_wav(os.path.join(OUT_SFX, name + ".wav"), fn())
    if args.only in (None, "music"):
        for name, fn in MUSIC.items():
            write_wav(os.path.join(OUT_MUSIC, name + ".wav"), fn(args.fast))
    print("[KOM] Audio listo.")


if __name__ == "__main__":
    main()
