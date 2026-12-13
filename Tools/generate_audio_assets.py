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
  mus_boss_battle     Re menor épico, 160 BPM: galope de bajo y guitarra saturada, coro por formantes,
                      tema en metal, taikos y redoble (jefe, fase 1)
  mus_boss_phase2     El mismo tema un semitono arriba, 174 BPM, doble bombo (jefe, fase 2)
  mus_epilogue        Re mayor, caja de música y cuerdas (El Árbol que Susurra / créditos)
SFX:
  corte de espada, impacto, salto, dash, aterrizaje, purificación (acorde dorado), ítem, curación,
  rugido/transformación del jefe, daño recibido, muerte de enemigo, disparo de tinta, checkpoint,
  apertura de sello, portal, clic y hover de UI, tecla de máquina de escribir, pasos de bota (4),
  pisada pesada de armadura, choques de espada (3), cortes alternos (2), tajo pesado,
  corte ascendente, picada, onda de choque, planeo, zarpazo del jefe, Pluma de Luz y Ascensión,
  arco (tensar y disparar la Flecha de Luz), moneda y trago de poción.
Voz (síntesis de formantes, ver voice()):
  vox_attack_1..3, vox_attack_heavy, vox_jump, vox_dash, vox_hurt_1..2, vox_death,
  vox_transform                                                                 (el Guardián)
  vox_boss_growl                                                                (el Devorador)

Uso:
  python Tools/generate_audio_assets.py [--only music|sfx|voice] [--names nombre ...] [--fast]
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


# ================================================================================ voz (formantes)
#
# Gritos y gruñidos sin grabaciones: síntesis fuente-filtro (modelo de Klatt simplificado).
#   Fuente: tren de pulsos glotales de Rosenberg (derivada del flujo = radiación labial) + ruido de
#   aspiración, con jitter (deriva de tono) y "rasp" (pulsos alternos más débiles = voz rasgada).
#   Filtro: cascada de 4 resonadores de dos polos en F1..F4 de la vocal; las vocales se interpolan
#   en el tiempo ("hya" = i → a) y todo se puede desplazar (shift < 1 = tracto más largo, más grave).

VOWELS = {
    "a": (730.0, 1090.0, 2440.0, 3300.0),
    "uh": (640.0, 1190.0, 2390.0, 3300.0),
    "ae": (660.0, 1720.0, 2410.0, 3300.0),
    "e": (530.0, 1840.0, 2480.0, 3300.0),
    "i": (300.0, 2200.0, 2950.0, 3400.0),
    "o": (570.0, 840.0, 2410.0, 3300.0),
    "u": (320.0, 870.0, 2240.0, 3300.0),
}
FORMANT_BW = (80.0, 100.0, 140.0, 220.0)


def interp(points, t):
    """Interpolación lineal por tramos: points = [(t 0..1, valor)]."""
    if t <= points[0][0]:
        return points[0][1]
    for (t0, v0), (t1, v1) in zip(points, points[1:]):
        if t <= t1:
            k = (t - t0) / (t1 - t0) if t1 > t0 else 1.0
            return v0 + (v1 - v0) * k
    return points[-1][1]


def vowel_at(points, t, shift=1.0):
    """Formantes interpolados entre vocales: points = [(t 0..1, 'a')]."""
    if t <= points[0][0] or len(points) == 1:
        return [f * shift for f in VOWELS[points[0][1]]]
    for (t0, v0), (t1, v1) in zip(points, points[1:]):
        if t <= t1:
            k = (t - t0) / (t1 - t0) if t1 > t0 else 1.0
            return [(a + (b - a) * k) * shift for a, b in zip(VOWELS[v0], VOWELS[v1])]
    return [f * shift for f in VOWELS[points[-1][1]]]


def resonator(freq, bw):
    """Coeficientes de un resonador de dos polos con ganancia unitaria en continua (Klatt)."""
    r = math.exp(-math.pi * bw / SR)
    c = -r * r
    b = 2.0 * r * math.cos(2.0 * math.pi * min(freq, SR * 0.45) / SR)
    return 1.0 - b - c, b, c


def formant_cascade(src, formants_at, block=32, bws=FORMANT_BW):
    """Pasa src por 4 resonadores en cascada; formants_at(t 0..1) → [F1, F2, F3, F4]."""
    total = len(src)
    out = array("f", bytes(4 * total))
    y = [0.0] * 8
    co = None
    for i in range(total):
        if i % block == 0:
            co = [resonator(f, bw) for f, bw in zip(formants_at(i / total), bws)]
        x = src[i]
        for k in range(4):
            a, b, c = co[k]
            v = a * x + b * y[2 * k] + c * y[2 * k + 1]
            y[2 * k + 1] = y[2 * k]
            y[2 * k] = v
            x = v
        out[i] = x
    return out


def voice(dur, f0, vowels, amp, breath, oq=0.45, rasp=0.0, jitter=0.012, shift=1.0, drive=1.4,
          room=0.1, peak=0.85):
    """Un grito o gruñido. f0/amp/breath: [(t, valor)]; vowels: [(t, 'a')]."""
    total = int(dur * SR)
    src = array("f", bytes(4 * total))
    phase = 0.0
    prev_g = 0.0
    pulse_amp = 1.0
    wander = 0.0
    count = 0
    for i in range(total):
        t = i / total
        wander += (rng.random() * 2.0 - 1.0) * 0.08 - wander * 0.01
        f = interp(f0, t) * (1.0 + jitter * wander)
        phase += f / SR
        if phase >= 1.0:
            phase -= 1.0
            count += 1
            # Voz rasgada: pulsos alternos más débiles (subarmónico) y algo de azar.
            pulse_amp = 1.0 - rasp * (0.55 if count % 2 else 0.1) * (0.5 + rng.random() * 0.5)
        if phase < oq * 0.75:
            g = 0.5 - 0.5 * math.cos(math.pi * phase / (oq * 0.75))
        elif phase < oq:
            g = math.cos(0.5 * math.pi * (phase - oq * 0.75) / (oq * 0.25))
        else:
            g = 0.0
        dg = (g - prev_g) * (SR / max(f, 40.0)) * 0.12
        prev_g = g
        a = interp(amp, t)
        noise = (rng.random() * 2.0 - 1.0) * interp(breath, t) * 0.35 * (0.5 + 0.5 * g + 0.5 * (1.0 - a))
        src[i] = dg * pulse_amp * a + noise
    out = formant_cascade(src, lambda t: vowel_at(vowels, t, shift))
    # Se normaliza antes de saturar: drive mide cuánto se "aprieta" la voz, no el nivel de entrada.
    pk = max(abs(v) for v in out) or 1.0
    norm = math.tanh(drive)
    for i in range(total):
        out[i] = math.tanh(out[i] / pk * drive) / norm
    buf = buffer(dur + 0.25)
    for i in range(total):
        buf[i] = out[i]
    if room > 0.0:
        buf = reverb(buf, mix=room, room=0.6, damp=0.4)
    return finalize(buf, peak)


# Gritos del Guardián (voz masculina, 120–250 Hz).

def vox_attack_1():
    """«¡Ha!» corto y seco."""
    return voice(0.24, [(0, 150), (0.25, 178), (1, 132)], [(0, "a"), (0.7, "a"), (1, "uh")],
                 [(0, 0), (0.14, 1), (0.55, 0.85), (1, 0)], [(0, 1.0), (0.16, 0.35), (0.4, 0.08), (1, 0.2)],
                 oq=0.4, drive=1.6)


def vox_attack_2():
    """«¡Hya!»: de i a a, sube y cae."""
    return voice(0.3, [(0, 160), (0.3, 195), (1, 145)], [(0, "i"), (0.28, "ae"), (0.6, "a"), (1, "uh")],
                 [(0, 0), (0.12, 0.8), (0.3, 1), (0.7, 0.8), (1, 0)], [(0, 0.8), (0.12, 0.25), (0.4, 0.06), (1, 0.2)],
                 oq=0.38, drive=1.7)


def vox_attack_3():
    """«¡Hah!» grave, más aire."""
    return voice(0.22, [(0, 138), (0.3, 150), (1, 118)], [(0, "uh"), (0.5, "a"), (1, "uh")],
                 [(0, 0), (0.18, 0.9), (0.6, 0.7), (1, 0)], [(0, 1.0), (0.2, 0.5), (0.5, 0.2), (1, 0.3)],
                 oq=0.45, drive=1.5)


def vox_attack_heavy():
    """«¡Hyaaah!» del remate: tenso, rasgado y largo."""
    return voice(0.62, [(0, 170), (0.18, 232), (0.6, 218), (1, 158)],
                 [(0, "i"), (0.15, "ae"), (0.35, "a"), (0.8, "a"), (1, "uh")],
                 [(0, 0), (0.1, 0.85), (0.25, 1), (0.75, 0.9), (1, 0)], [(0, 0.9), (0.1, 0.3), (0.3, 0.12), (1, 0.3)],
                 oq=0.32, rasp=0.35, jitter=0.02, drive=2.2, room=0.14)


def vox_jump():
    """«¡Hup!»: corte brusco al cerrar los labios."""
    return voice(0.16, [(0, 148), (1, 176)], [(0, "uh"), (1, "u")],
                 [(0, 0), (0.25, 1), (0.78, 0.9), (0.84, 0), (1, 0)], [(0, 0.9), (0.25, 0.3), (0.8, 0.1), (1, 0)],
                 oq=0.45, drive=1.4, room=0.06, peak=0.8)


def vox_dash():
    """«¡Hmf!»: exhalación con poca voz."""
    return voice(0.22, [(0, 132), (1, 112)], [(0, "uh"), (1, "o")],
                 [(0, 0), (0.15, 0.35), (0.6, 0.2), (1, 0)], [(0, 0.2), (0.1, 1.0), (0.6, 0.6), (1, 0)],
                 oq=0.5, drive=1.2, room=0.05, peak=0.75)


def vox_hurt_1():
    """«¡Agh!» de dolor."""
    return voice(0.36, [(0, 245), (0.25, 215), (1, 148)], [(0, "ae"), (0.3, "a"), (1, "uh")],
                 [(0, 0), (0.06, 1), (0.6, 0.75), (1, 0)], [(0, 0.6), (0.1, 0.25), (1, 0.35)],
                 oq=0.34, rasp=0.4, jitter=0.025, drive=2.0)


def vox_hurt_2():
    """«¡Ugh!» seco, como un golpe en el estómago."""
    return voice(0.3, [(0, 205), (0.3, 180), (1, 128)], [(0, "uh"), (0.6, "uh"), (1, "o")],
                 [(0, 0), (0.05, 1), (0.5, 0.7), (1, 0)], [(0, 0.5), (0.1, 0.2), (1, 0.4)],
                 oq=0.36, rasp=0.3, jitter=0.02, drive=1.9)


def vox_death():
    """Grito largo que se apaga."""
    return voice(1.35, [(0, 225), (0.15, 252), (0.5, 205), (0.8, 150), (1, 92)],
                 [(0, "a"), (0.5, "a"), (0.8, "o"), (1, "u")],
                 [(0, 0), (0.05, 1), (0.45, 0.9), (0.8, 0.45), (1, 0)], [(0, 0.5), (0.1, 0.2), (0.7, 0.4), (1, 0.8)],
                 oq=0.34, rasp=0.45, jitter=0.035, drive=2.1, room=0.22, peak=0.9)


def vox_boss_growl():
    """Gruñido del Devorador al atacar: tracto enorme (shift 0,72), voz rasgada y saturada."""
    a = voice(0.6, [(0, 62), (0.2, 78), (1, 52)], [(0, "o"), (0.3, "a"), (1, "uh")],
              [(0, 0), (0.12, 1), (0.7, 0.85), (1, 0)], [(0, 0.8), (0.2, 0.5), (1, 0.6)],
              oq=0.55, rasp=0.75, jitter=0.05, shift=0.72, drive=3.2, room=0.25, peak=0.9)
    sweep_tone(a, 0.0, 0.5, 90.0, 48.0, TABLES["sine"], amp=0.35, attack=0.02, curve=0.6)
    return finalize(a, 0.92)


# Efectos de movimiento.

def sfx_footstep(variant):
    """Bota sobre piedra (4 variantes): golpe grave del talón, «tac» de la punta y arenilla que cruje."""
    buf = buffer(0.24)
    base = (92.0, 84.0, 100.0, 78.0)[variant]
    toe = 0.042 + 0.009 * variant
    sweep_tone(buf, 0.0, 0.09, base * 1.8, base, TABLES["sine"], amp=0.95, attack=0.001, decay=0.028)
    noise_burst(buf, 0.0, 0.06, amp=0.6, decay=0.012, lowpass=0.35)
    noise_burst(buf, toe, 0.05, amp=0.4, decay=0.008, lowpass=0.7, highpass=0.35)
    sweep_tone(buf, toe, 0.05, base * 2.6, base * 1.6, TABLES["sine"], amp=0.35, attack=0.001, decay=0.014)
    for k in range(3):
        noise_burst(buf, toe + 0.012 + k * 0.014 + rng.random() * 0.01, 0.02, amp=0.07, decay=0.004,
                    lowpass=0.9, highpass=0.6)
    buf = reverb(buf, mix=0.12, room=0.7)
    return finalize(buf, 0.78)


def sfx_heavy_step():
    """Pisada de armadura de piedra (Caballero Gárgola y el Devorador): retumbe grave + traqueteo metálico."""
    buf = buffer(0.55)
    sweep_tone(buf, 0.0, 0.32, 115.0, 36.0, TABLES["sine"], amp=1.0, attack=0.001, curve=0.4, decay=0.09)
    noise_burst(buf, 0.0, 0.14, amp=0.7, decay=0.025, lowpass=0.22)
    noise_burst(buf, 0.004, 0.06, amp=0.3, decay=0.01, lowpass=0.75, highpass=0.4)
    for k, f in enumerate((640.0, 910.0, 1270.0)):
        osc_note(buf, 0.02 + 0.025 * k, 0.04, f, TABLES["bell"], amp=0.07, attack=0.001, decay=0.05, release=0.06)
    for i in range(len(buf)):
        buf[i] = math.tanh(buf[i] * 1.5)
    buf = reverb(buf, mix=0.2, room=0.78)
    return finalize(buf, 0.9)


def sfx_sword_clang(variant):
    """Golpe de espada (3 variantes): chasquido del filo y parciales metálicos inarmónicos que vibran."""
    buf = buffer(0.75)
    f0 = (1180.0, 1330.0, 1040.0)[variant]
    noise_burst(buf, 0.0, 0.03, amp=0.9, decay=0.004, lowpass=1.0, highpass=0.6)
    noise_burst(buf, 0.0, 0.08, amp=0.35, decay=0.02, lowpass=0.5)
    partials = ((0.61, 0.12, 0.14), (1.0, 0.32, 0.24), (2.32, 0.2, 0.16), (3.87, 0.14, 0.1), (5.41, 0.09, 0.07))
    for ratio, amp, decay in partials:
        osc_note(buf, 0.0, 0.5, f0 * ratio * (1.0 + 0.004 * variant), TABLES["sine"], amp=amp, attack=0.0008,
                 decay=decay, release=0.12, vibrato=0.002, vib_rate=31.0 + 7.0 * variant)
    sweep_tone(buf, 0.0, 0.12, 280.0, 90.0, TABLES["sine"], amp=0.55, attack=0.001, decay=0.04)
    buf = reverb(buf, mix=0.22, room=0.8)
    return finalize(buf, 0.86)


def sfx_sword_slash_variant(variant):
    """Más cortes de espada para alternar en el combo: cambia el barrido y el destello del filo."""
    buf = buffer(0.36)
    f_hi, f_lo, glint = ((6200.0, 800.0, 2700.0), (4800.0, 600.0, 2150.0))[variant]
    svf_noise_sweep(buf, 0.0, 0.25, f_hi, f_lo, q=0.32, amp=0.9, attack=0.012, shape=1.5)
    osc_note(buf, 0.025, 0.05, glint, TABLES["bell"], amp=0.08, attack=0.001, decay=0.06, release=0.05)
    return finalize(buf, 0.85)


def sfx_slash_heavy():
    """Tajo de remate: barrido más grave y largo con un timbre metálico."""
    buf = buffer(0.55)
    svf_noise_sweep(buf, 0.0, 0.42, 4200.0, 350.0, q=0.3, amp=1.0, attack=0.02, shape=1.3)
    sweep_tone(buf, 0.0, 0.3, 300.0, 90.0, TABLES["sine"], amp=0.25, attack=0.01)
    for f in (1850.0, 2780.0, 3710.0):
        osc_note(buf, 0.05, 0.06, f, TABLES["bell"], amp=0.05, attack=0.001, decay=0.18, release=0.15)
    buf = reverb(buf, mix=0.15)
    return finalize(buf, 0.88)


def sfx_rising_slash():
    """Corte ascendente: barrido que sube."""
    buf = buffer(0.42)
    svf_noise_sweep(buf, 0.0, 0.36, 500.0, 6500.0, q=0.35, amp=0.9, attack=0.03, shape=1.2)
    sweep_tone(buf, 0.0, 0.25, 220.0, 700.0, TABLES["square"], amp=0.08, attack=0.005)
    return finalize(buf, 0.82)


def sfx_plunge():
    """Picada: silbido que cae."""
    buf = buffer(0.5)
    svf_noise_sweep(buf, 0.0, 0.45, 5000.0, 600.0, q=0.6, amp=0.8, attack=0.04, shape=0.8)
    sweep_tone(buf, 0.0, 0.4, 1200.0, 260.0, TABLES["sine"], amp=0.12, attack=0.02, curve=0.7)
    return finalize(buf, 0.8)


def sfx_shockwave():
    """Onda de choque al aterrizar la picada: estruendo grave y escombros."""
    buf = buffer(1.0)
    sweep_tone(buf, 0.0, 0.7, 140.0, 32.0, TABLES["sine"], amp=1.0, attack=0.001, curve=0.35, decay=0.22)
    noise_burst(buf, 0.0, 0.3, amp=0.8, decay=0.05, lowpass=0.5)
    noise_burst(buf, 0.0, 0.8, amp=0.4, decay=0.25, lowpass=0.08)
    for k in range(6):
        noise_burst(buf, 0.08 + k * 0.06 + rng.random() * 0.03, 0.04, amp=0.15, decay=0.01, lowpass=0.7,
                    highpass=0.4)
    for i in range(len(buf)):
        buf[i] = math.tanh(buf[i] * 1.8)
    buf = reverb(buf, mix=0.25, room=0.8)
    return finalize(buf, 0.92)


def sfx_glide():
    """Planeo de páginas: aleteo de papel (ruido modulado en amplitud)."""
    buf = buffer(0.6)
    svf_noise_sweep(buf, 0.0, 0.55, 2500.0, 1800.0, q=0.5, amp=0.9, attack=0.05, shape=1.0)
    for i in range(len(buf)):
        t = i / SR
        buf[i] *= 0.45 + 0.55 * abs(math.sin(2.0 * math.pi * 14.0 * t))
    return finalize(buf, 0.55)


def sfx_boss_slash():
    """Zarpazo del jefe: barrido enorme y grave."""
    buf = buffer(0.8)
    svf_noise_sweep(buf, 0.0, 0.6, 2500.0, 180.0, q=0.25, amp=1.0, attack=0.03, shape=1.1)
    sweep_tone(buf, 0.0, 0.5, 160.0, 45.0, TABLES["saw"], amp=0.25, attack=0.01, curve=0.6)
    for i in range(len(buf)):
        buf[i] = math.tanh(buf[i] * 1.6)
    lowpass(buf, 3500)
    buf = reverb(buf, mix=0.22)
    return finalize(buf, 0.9)


def sfx_light_shot():
    """Pluma de Luz: chispazo brillante que sube + soplo corto."""
    buf = buffer(0.4)
    sweep_tone(buf, 0.0, 0.18, 900.0, 2600.0, TABLES["sine"], amp=0.35, attack=0.002, curve=0.5)
    for i, note in enumerate(("E6", "B6")):
        osc_note(buf, 0.01 + i * 0.03, 0.08, midi(n(note)), TABLES["bell"], amp=0.12, attack=0.001, decay=0.12,
                 release=0.1)
    svf_noise_sweep(buf, 0.0, 0.2, 2500.0, 7000.0, q=0.5, amp=0.45, attack=0.005, shape=1.5)
    buf = reverb(buf, mix=0.2)
    return finalize(buf, 0.75)


def sfx_bow_draw():
    """Arco que se tensa: crujido de madera (ruido filtrado que sube) y la cuerda que se estira."""
    buf = buffer(0.35)
    svf_noise_sweep(buf, 0.0, 0.22, 500.0, 1400.0, q=2.5, amp=0.25, attack=0.12, shape=1.0)
    sweep_tone(buf, 0.02, 0.2, 140.0, 190.0, TABLES["sine"], amp=0.12, attack=0.1, curve=1.0)
    buf = reverb(buf, mix=0.15)
    return finalize(buf, 0.6)


def sfx_bow_shot():
    """Flecha de Luz: chasquido grave de la cuerda (cae de tono), silbido del aire y destello dorado."""
    buf = buffer(0.55)
    sweep_tone(buf, 0.0, 0.16, 240.0, 95.0, TABLES["sine"], amp=0.55, attack=0.001, curve=0.6, decay=0.08)
    noise_burst(buf, 0.0, 0.05, amp=0.35, decay=0.02, lowpass=0.6)
    svf_noise_sweep(buf, 0.02, 0.28, 6000.0, 1800.0, q=0.7, amp=0.35, attack=0.01, shape=1.6)
    for i, note in enumerate(("B6", "E7")):
        osc_note(buf, 0.03 + i * 0.03, 0.08, midi(n(note)), TABLES["bell"], amp=0.07, attack=0.001, decay=0.12,
                 release=0.1)
    buf = reverb(buf, mix=0.18)
    return finalize(buf, 0.8)


def sfx_coin():
    """Moneda: dos campanitas agudas (quinta justa), como una moneda que tintinea."""
    buf = buffer(0.5)
    osc_note(buf, 0.0, 0.08, midi(n("B6")), TABLES["bell"], amp=0.22, attack=0.001, decay=0.1, release=0.08)
    osc_note(buf, 0.06, 0.22, midi(n("E7")), TABLES["bell"], amp=0.22, attack=0.001, decay=0.25, release=0.15)
    buf = reverb(buf, mix=0.2)
    return finalize(buf, 0.7)


def sfx_potion_drink():
    """Beber: tres tragos (tonos graves que suben con burbujeo) y un brillo curativo al final."""
    buf = buffer(0.9)
    for i in range(3):
        t = i * 0.13
        sweep_tone(buf, t, 0.09, 160.0 + i * 15, 320.0 + i * 20, TABLES["sine"], amp=0.35, attack=0.01, curve=1.4,
                   decay=0.06)
        svf_noise_sweep(buf, t + 0.02, 0.06, 900.0, 2200.0, q=3.0, amp=0.12, attack=0.01, shape=1.0)
    for i, note in enumerate(("E5", "A5", "C#6")):
        osc_note(buf, 0.42 + i * 0.05, 0.3, midi(n(note)), TABLES["bell"], amp=0.1, attack=0.005, decay=0.3,
                 release=0.25)
    buf = reverb(buf, mix=0.25)
    return finalize(buf, 0.75)


def sfx_transform_burst():
    """Ascensión: subida de coro y ruido, estallido grave y acorde mayor brillante."""
    buf = buffer(2.8)
    svf_noise_sweep(buf, 0.0, 0.5, 300.0, 8000.0, q=0.5, amp=0.5, attack=0.49, shape=1.0)
    for note in ("D4", "A4", "D5", "F#5", "A5"):
        osc_note(buf, 0.0, 0.45, midi(n(note)), TABLES["choir"], amp=0.05, attack=0.4, release=0.1, vibrato=0.006)
    sweep_tone(buf, 0.48, 1.2, 160.0, 36.0, TABLES["sine"], amp=0.9, attack=0.001, curve=0.35, decay=0.3)
    noise_burst(buf, 0.48, 0.6, amp=0.6, decay=0.12, lowpass=0.5)
    for i, note in enumerate(("D5", "F#5", "A5", "D6", "F#6", "A6")):
        osc_note(buf, 0.5 + i * 0.04, 1.4, midi(n(note)), TABLES["bell"], amp=0.12, attack=0.002, decay=1.0, release=0.8)
    for note in ("D4", "A4", "F#5", "D5"):
        osc_note(buf, 0.5, 1.6, midi(n(note)), TABLES["choir"], amp=0.07, attack=0.05, release=0.8, vibrato=0.005)
    buf = reverb(buf, mix=0.4, room=0.88)
    return finalize(buf, 0.92)


def sfx_transform_end():
    """Fin de la Ascensión: brillo que baja y se apaga."""
    buf = buffer(1.4)
    for i, note in enumerate(("A6", "F#6", "D6", "A5")):
        osc_note(buf, i * 0.08, 0.5, midi(n(note)), TABLES["bell"], amp=0.12, attack=0.002, decay=0.5, release=0.4)
    svf_noise_sweep(buf, 0.0, 0.9, 6000.0, 400.0, q=0.6, amp=0.25, attack=0.02, shape=1.2)
    buf = reverb(buf, mix=0.4)
    return finalize(buf, 0.75)


def vox_transform():
    """Grito de poder largo: «¡Haaaaah!» que sube y se sostiene, rasgado."""
    return voice(1.2, [(0, 150), (0.2, 210), (0.5, 240), (0.85, 232), (1, 190)],
                 [(0, "uh"), (0.15, "a"), (0.85, "a"), (1, "uh")],
                 [(0, 0), (0.12, 0.8), (0.3, 1), (0.85, 0.95), (1, 0)], [(0, 0.9), (0.15, 0.3), (0.5, 0.12), (1, 0.4)],
                 oq=0.32, rasp=0.38, jitter=0.03, drive=2.3, room=0.25, peak=0.9)


# ================================================================================ música épica del jefe

def compress(buf, threshold=0.3, ratio=4.0, attack=0.004, release=0.15):
    """Compresor de picos (seguidor de envolvente): sube la sonoridad percibida sin saturar."""
    a_att = math.exp(-1.0 / (attack * SR))
    a_rel = math.exp(-1.0 / (release * SR))
    env = 0.0
    for i in range(len(buf)):
        x = abs(buf[i])
        if x > env:
            env = a_att * env + (1.0 - a_att) * x
        else:
            env = a_rel * env + (1.0 - a_rel) * x
        if env > threshold:
            buf[i] *= (threshold + (env - threshold) / ratio) / env
    return buf


def hihat(buf, t, amp=0.06, open_=False):
    noise_burst(buf, t, 0.25 if open_ else 0.05, amp=amp, decay=0.07 if open_ else 0.012, lowpass=1.0,
                highpass=0.3)


def crash(buf, t, amp=0.16):
    noise_burst(buf, t, 2.0, amp=amp, attack=0.001, decay=0.6, lowpass=1.0, highpass=0.35)
    for f in (3150.0, 4470.0, 5320.0, 6880.0):
        osc_note(buf, t, 0.05, f, TABLES["sine"], amp=amp * 0.08, attack=0.001, decay=0.7, release=0.5)


def taiko(buf, t, amp=0.5):
    sweep_tone(buf, t, 0.6, 105.0, 55.0, TABLES["sine"], amp=amp, attack=0.001, curve=0.3, decay=0.22)
    noise_burst(buf, t, 0.12, amp=amp * 0.35, decay=0.04, lowpass=0.12)


def big_kick(buf, t, amp=0.6):
    drum_kick(buf, t, amp)
    noise_burst(buf, t, 0.012, amp=amp * 0.3, decay=0.003, lowpass=0.9)


def big_snare(buf, t, amp=0.3):
    sweep_tone(buf, t, 0.14, 230.0, 165.0, TABLES["sine"], amp=amp * 0.8, decay=0.05)
    noise_burst(buf, t, 0.3, amp=amp, decay=0.1, lowpass=0.75, highpass=0.6)


def song_boss_epic(fast, phase=1):
    """Re menor épico (fase 1, 160 BPM) o Mi bemol menor (fase 2, 174 BPM).

    32 compases en cuatro secciones:
      A (riff)      galope de bajo y guitarra saturada, cuerdas en semicorcheas, coro en acordes.
      B (tema)      el tema heroico en el coro sobre acordes largos de guitarra.
      C (quiebre)   taikos y órgano, luego bombo a negras y un redoble con subida de ruido.
      D (clímax)    todo junto: tema en metal + coro, doble bombo, platos cada dos compases.
    La fase 2 sube un semitono, acelera, usa doble bombo en A y D, hi-hats en semicorcheas y coro más alto.
    """
    p2 = phase == 2
    bpm = 174 if p2 else 160
    tr = 1 if p2 else 0
    beat = 60.0 / bpm
    bar = beat * 4
    sec_a = [("D3", "m"), ("D3", "m"), ("Bb2", "M"), ("Bb2", "M"), ("G2", "m"), ("G2", "m"), ("A2", "M"),
             ("A2", "7")]
    sec_b = [("D3", "m"), ("Bb2", "M"), ("F2", "M"), ("C3", "M"), ("D3", "m"), ("Bb2", "M"), ("G2", "m"),
             ("A2", "M")]
    sec_c = [("D3", "m"), ("Eb3", "M"), ("D3", "m"), ("Eb3", "M"), ("Bb2", "M"), ("C3", "M"), ("G2", "m"),
             ("A2", "7")]
    sections = [("A", sec_a), ("B", sec_b), ("C", sec_c), ("D", sec_b)]
    if fast:
        sections = [("A", sec_a[:2]), ("D", sec_b[:2])]
    bars = [(name, i, root, q) for name, prog in sections for i, (root, q) in enumerate(prog)]
    loop = bar * len(bars)

    mix = buffer(loop + 3.0)
    guitar = buffer(loop + 3.0)
    bass = buffer(loop + 3.0)
    choir = buffer(loop + 3.0)
    lead = buffer(loop + 3.0)

    theme = [(0, 0, "A4", 1), (0, 1, "D5", 1), (0, 2, "E5", 1), (0, 3, "F5", 1),
             (1, 0, "F5", 2), (1, 2, "D5", 1), (1, 3, "F5", 1),
             (2, 0, "C6", 2), (2, 2, "A5", 1), (2, 3, "F5", 1),
             (3, 0, "G5", 3), (3, 3, "E5", 1),
             (4, 0, "F5", 1), (4, 1, "E5", 1), (4, 2, "D5", 1), (4, 3, "A5", 1),
             (5, 0, "Bb5", 2), (5, 2, "A5", 1), (5, 3, "G5", 1),
             (6, 0, "G5", 1), (6, 1, "A5", 1), (6, 2, "Bb5", 1), (6, 3, "D6", 1),
             (7, 0, "C#6", 3), (7, 3, "A5", 1)]

    gallop = [0.0, 0.5, 0.75]  # corchea + dos semicorcheas por pulso

    for b, (sec, i, root, q) in enumerate(bars):
        t0 = b * bar
        chord = [x + tr for x in triad(n(root), q)]
        r = chord[0]
        last_of_section = i == 7

        # --- bajo (sierra grave en galope) y sub-bajo
        osc_note(bass, t0, bar * 0.98, midi(r - 24), TABLES["sine"], amp=0.16, attack=0.01, release=0.05)
        if sec != "C" or i >= 4:
            for k in range(4):
                for g in gallop:
                    osc_note(bass, t0 + (k + g) * beat, beat * 0.22, midi(r - 12), TABLES["saw"], amp=0.11,
                             attack=0.003, release=0.04)

        # --- guitarra saturada (quinta + octava)
        power = [r - 12, r - 5, r]
        if sec in ("A", "D") or (sec == "C" and i >= 4):
            for k in range(4):
                for g in gallop:
                    accent = g == 0.0 and k in (0, 2)
                    for note in power:
                        osc_note(guitar, t0 + (k + g) * beat, beat * (0.4 if accent else 0.18), midi(note),
                                 TABLES["saw"], amp=0.07 if accent else 0.045, attack=0.002, release=0.03,
                                 detune=0.003 * (note - r))
        elif sec == "B":
            for note in power:
                for d in (-0.004, 0.004):
                    osc_note(guitar, t0, bar * 0.96, midi(note), TABLES["saw"], amp=0.04, attack=0.01,
                             release=0.1, detune=d)

        # --- cuerdas en semicorcheas (staccato)
        if sec != "C" or i >= 4:
            ost = [r, r + 12, chord[2], r + 12, chord[1], r + 12, chord[2], chord[1] + 12]
            octave = 24 if (p2 and sec == "D") else 12
            for k in range(16):
                osc_note(mix, t0 + k * beat / 4, beat / 4 * 0.55, midi(ost[k % 8] + octave), TABLES["strings"],
                         amp=0.04, attack=0.003, release=0.05)

        # --- coro ("ah" por formantes): acordes largos; en B y D canta el tema
        choir_amp = 0.05 if p2 else 0.04
        for note in chord:
            for d in (-0.005, 0.0, 0.006):
                osc_note(choir, t0, bar, midi(note + 12), TABLES["saw"], amp=choir_amp, attack=0.18, release=0.4,
                         vibrato=0.006, vib_rate=5.2, detune=d)
        if p2:
            for d in (-0.004, 0.005):
                osc_note(choir, t0, bar, midi(chord[2] + 24), TABLES["saw"], amp=choir_amp * 0.7, attack=0.2,
                         release=0.4, vibrato=0.006, vib_rate=5.4, detune=d)
        if sec in ("B", "D"):
            for tb, off, note, beats in theme:
                if tb != i:
                    continue
                m = n(note) + tr
                for d in (-0.004, 0.0, 0.005):
                    osc_note(choir, t0 + off * beat, beats * beat * 0.95, midi(m - (12 if sec == "D" else 0)),
                             TABLES["saw"], amp=0.07, attack=0.05, release=0.15, vibrato=0.008, vib_rate=5.5,
                             detune=d)
                if sec == "D":
                    # metal (sierra con vibrato retardado) a la octava
                    osc_note(lead, t0 + off * beat, beats * beat * 0.95, midi(m), TABLES["saw"], amp=0.09,
                             attack=0.03, release=0.12, vibrato=0.007, vib_rate=5.8)
                    osc_note(lead, t0 + off * beat, beats * beat * 0.95, midi(m), TABLES["saw"], amp=0.06,
                             attack=0.03, release=0.12, vibrato=0.007, vib_rate=5.8, detune=0.005)

        # --- órgano y campanas
        if sec == "C" and i < 4:
            for note in chord:
                osc_note(mix, t0, bar, midi(note), TABLES["organ"], amp=0.06, attack=0.3, release=0.6)
            osc_note(mix, t0, bar, midi(r - 12), TABLES["organ_reed"], amp=0.07, attack=0.3, release=0.6)
        if i == 0 or (sec == "C" and i in (2, 4)):
            for note in (r + 12, r + 24):
                osc_note(mix, t0, bar, midi(note), TABLES["bell"], amp=0.09, attack=0.002, decay=1.5, release=1.0)

        # --- batería
        if i == 0 and sec != "C":
            crash(mix, t0)
        if sec == "D" and i % 2 == 0 and i > 0:
            crash(mix, t0, 0.12)
        if sec == "C" and i < 4:
            taiko(mix, t0, 0.55)
            taiko(mix, t0 + beat * 2, 0.45)
            taiko(mix, t0 + beat * 3.5, 0.3)
            if i == 3:
                for k in range(4):
                    taiko(mix, t0 + beat * 3 + k * beat / 4, 0.3 + k * 0.07)
        elif sec == "C" and i in (4, 5):
            for k in range(4):
                big_kick(mix, t0 + k * beat, 0.55)
            for k in range(8):
                hihat(mix, t0 + k * beat / 2, 0.05)
        elif sec == "C":
            # redoble que se acelera hacia el clímax
            hits = 8 if i == 6 else 16
            for k in range(hits):
                big_snare(mix, t0 + k * bar / hits, 0.12 + 0.18 * (k / hits) + (0.1 if i == 7 else 0.0))
            big_kick(mix, t0, 0.5)
            big_kick(mix, t0 + beat * 2, 0.5)
        else:
            double = p2 and sec in ("A", "D")
            if double:
                for k in range(16):
                    big_kick(mix, t0 + k * beat / 4, 0.42 if k % 4 else 0.58)
            elif sec == "B":
                big_kick(mix, t0, 0.6)
                big_kick(mix, t0 + beat * 2, 0.55)
                big_kick(mix, t0 + beat * 2.5, 0.4)
            else:
                for off in (0.0, 1.5, 2.0, 3.5):
                    big_kick(mix, t0 + off * beat, 0.6)
            big_snare(mix, t0 + beat)
            big_snare(mix, t0 + beat * 3)
            sixteenths = p2 or sec == "D"
            step = 4 if sixteenths else 2
            for k in range(4 * step):
                hihat(mix, t0 + k * beat / step, 0.06 if k % step == 0 else 0.035)
            if last_of_section:
                for k in range(4):
                    taiko(mix, t0 + beat * 3 + k * beat / 4, 0.3 + k * 0.08)

        if sec == "C" and i == 6:
            svf_noise_sweep(mix, t0, bar * 2, 250.0, 7000.0, q=0.6, amp=0.25, attack=bar * 2 - 0.01, shape=1.0)

    # Guitarra: saturación fuerte y dos pasabajos (gabinete).
    for k in range(len(guitar)):
        guitar[k] = math.tanh(guitar[k] * 7.0) * 0.16
    lowpass(guitar, 3200)
    lowpass(guitar, 4200)
    for k in range(len(bass)):
        bass[k] = math.tanh(bass[k] * 2.5) * 0.35
    lowpass(bass, 1100)
    # Coro: vocal "a" que se abre/cierra lentamente hacia "o".
    choir_rms = math.sqrt(sum(v * v for v in choir) / len(choir)) or 1.0
    sung = formant_cascade(choir, lambda t: vowel_at([(0, "a"), (0.5, "o"), (0.75, "a"), (1, "a")], t, 1.15),
                           block=128, bws=(90.0, 110.0, 160.0, 250.0))
    sung_rms = math.sqrt(sum(v * v for v in sung) / len(sung)) or 1.0
    g_choir = choir_rms / sung_rms * (1.15 if p2 else 1.0)
    lowpass(lead, 2600)
    for k in range(len(mix)):
        mix[k] += guitar[k] + bass[k] + sung[k] * g_choir + lead[k]

    lowpass(mix, 8500)
    mix = reverb(mix, mix=0.2, room=0.8)
    compress(mix, threshold=0.28, ratio=4.0)
    return finalize(fold_loop(mix, loop), 0.9)


def song_boss_phase2(fast):
    return song_boss_epic(fast, phase=2)


MUSIC = {
    "mus_menu_theme": song_menu,
    "mus_exploration": song_exploration,
    "mus_intro_story": song_intro,
    "mus_boss_battle": song_boss_epic,
    "mus_boss_phase2": song_boss_phase2,
    "mus_epilogue": song_epilogue,
}

SFX = {
    "sfx_sword_slash": sfx_sword_slash, "sfx_hit_impact": sfx_hit_impact, "sfx_jump": sfx_jump,
    "sfx_land": sfx_land, "sfx_dash": sfx_dash, "sfx_purify": sfx_purify, "sfx_item_pickup": sfx_item_pickup,
    "sfx_heal": sfx_heal, "sfx_boss_roar": sfx_boss_roar, "sfx_player_hurt": sfx_player_hurt,
    "sfx_enemy_death": sfx_enemy_death, "sfx_ink_shot": sfx_ink_shot, "sfx_checkpoint": sfx_checkpoint,
    "sfx_seal_open": sfx_seal_open, "sfx_portal": sfx_portal, "sfx_ui_click": sfx_ui_click,
    "sfx_ui_hover": sfx_ui_hover, "sfx_typewriter": sfx_typewriter,
    "sfx_footstep_1": lambda: sfx_footstep(0), "sfx_footstep_2": lambda: sfx_footstep(1),
    "sfx_footstep_3": lambda: sfx_footstep(2), "sfx_footstep_4": lambda: sfx_footstep(3),
    "sfx_heavy_step": sfx_heavy_step,
    "sfx_sword_clang_1": lambda: sfx_sword_clang(0), "sfx_sword_clang_2": lambda: sfx_sword_clang(1),
    "sfx_sword_clang_3": lambda: sfx_sword_clang(2),
    "sfx_sword_slash_2": lambda: sfx_sword_slash_variant(0), "sfx_sword_slash_3": lambda: sfx_sword_slash_variant(1),
    "sfx_slash_heavy": sfx_slash_heavy, "sfx_rising_slash": sfx_rising_slash, "sfx_plunge": sfx_plunge,
    "sfx_shockwave": sfx_shockwave, "sfx_glide": sfx_glide, "sfx_boss_slash": sfx_boss_slash,
    "sfx_light_shot": sfx_light_shot, "sfx_transform": sfx_transform_burst, "sfx_transform_end": sfx_transform_end,
    "sfx_bow_draw": sfx_bow_draw, "sfx_bow_shot": sfx_bow_shot, "sfx_coin": sfx_coin,
    "sfx_potion_drink": sfx_potion_drink,
}

VOICE = {
    "vox_attack_1": vox_attack_1, "vox_attack_2": vox_attack_2, "vox_attack_3": vox_attack_3,
    "vox_attack_heavy": vox_attack_heavy, "vox_jump": vox_jump, "vox_dash": vox_dash,
    "vox_hurt_1": vox_hurt_1, "vox_hurt_2": vox_hurt_2, "vox_death": vox_death,
    "vox_boss_growl": vox_boss_growl, "vox_transform": vox_transform,
}


def main():
    p = argparse.ArgumentParser(description="Audio procedural de The Keeper of Memories")
    p.add_argument("--only", choices=["music", "sfx", "voice"], default=None)
    p.add_argument("--names", nargs="*", default=None, help="genera solo estos archivos (sin extensión)")
    p.add_argument("--fast", action="store_true", help="música corta (4 compases) para probar")
    args = p.parse_args()

    def wanted(name):
        return args.names is None or name in args.names

    if args.only in (None, "sfx"):
        for name, fn in SFX.items():
            if wanted(name):
                write_wav(os.path.join(OUT_SFX, name + ".wav"), fn())
    if args.only in (None, "voice"):
        for name, fn in VOICE.items():
            if wanted(name):
                write_wav(os.path.join(OUT_SFX, name + ".wav"), fn())
    if args.only in (None, "music"):
        for name, fn in MUSIC.items():
            if wanted(name):
                write_wav(os.path.join(OUT_MUSIC, name + ".wav"), fn(args.fast))
    print("[KOM] Audio listo.")


if __name__ == "__main__":
    main()
