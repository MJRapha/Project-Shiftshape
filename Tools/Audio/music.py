#!/usr/bin/env python3
"""
Composes and synthesizes Shiftshape's music from code: one seamless loop per track.

    python3 Tools/Audio/music.py Assets/Resources/Audio/Music            # every track
    python3 Tools/Audio/music.py <out> boss title                         # only these
    python3 Tools/Audio/music.py <out> --wav                              # WAV instead of OGG (no ffmpeg needed)

Writes <out>/<track>.ogg (44.1 kHz stereo, Vorbis via ffmpeg). Needs numpy (and ffmpeg for OGG).
Tracks: title, dew_fields, twilight_caves, porcelain_quarry, boss. The game picks one per zone (Music.cs).

Everything is rendered into a circular buffer exactly one loop long: notes, echoes and reverb that run past the end
wrap around to the start, so the loop has no seam.
"""
import os
import subprocess
import sys
import wave
import zlib

import numpy as np

SR = 44100


# ============================================================ basics

def midi(n):
    return 440.0 * 2 ** ((n - 69) / 12.0)


NOTE = {"C": 0, "C#": 1, "Db": 1, "D": 2, "D#": 3, "Eb": 3, "E": 4, "F": 5, "F#": 6, "Gb": 6,
        "G": 7, "G#": 8, "Ab": 8, "A": 9, "A#": 10, "Bb": 10, "B": 11}


def n(name):
    """'A3' -> midi number."""
    pitch, octave = name[:-1], int(name[-1])
    return 12 * (octave + 1) + NOTE[pitch]


class Track:
    """A loop of `bars` bars at `bpm`, rendered into stereo buses that wrap around."""

    def __init__(self, name, bpm, bars, beats_per_bar=4, seed=1):
        self.name = name
        self.bpm = bpm
        self.beat = 60.0 / bpm
        self.bpb = beats_per_bar
        self.length = int(round(SR * self.beat * beats_per_bar * bars))
        self.buses = {}
        self.rng = np.random.default_rng(seed)

    def bus(self, name):
        if name not in self.buses:
            self.buses[name] = np.zeros((2, self.length))
        return self.buses[name]

    def add(self, bus, signal, beat, pan=0.0, gain=1.0):
        """Adds a mono signal starting at `beat`, wrapping past the end. pan -1 (left) .. 1 (right)."""
        b = self.bus(bus)
        start = int(round(beat * self.beat * SR)) % self.length
        idx = (start + np.arange(len(signal))) % self.length
        l = np.cos((pan + 1) * np.pi / 4) * gain
        r = np.sin((pan + 1) * np.pi / 4) * gain
        np.add.at(b[0], idx, signal * l)
        np.add.at(b[1], idx, signal * r)

    def secs(self, beats):
        return beats * self.beat


# ============================================================ circular effects (FFT)

def fft_filter(x, lo=None, hi=None, order=2):
    """Gentle high/low-pass on a looping signal (circular, so the loop stays seamless)."""
    X = np.fft.rfft(x, axis=-1)
    f = np.fft.rfftfreq(x.shape[-1], 1 / SR)
    g = np.ones_like(f)
    if hi:
        g = g / np.sqrt(1 + (f / hi) ** (2 * order))
    if lo:
        with np.errstate(divide="ignore"):
            g = g / np.sqrt(1 + (lo / np.maximum(f, 1e-6)) ** (2 * order))
    return np.fft.irfft(X * g, n=x.shape[-1], axis=-1)


def reverb(x, seconds=2.5, wet=0.3, seed=3, damp=4000):
    """Stereo reverb from a decaying noise impulse response, convolved circularly."""
    rng = np.random.default_rng(seed)
    n_ir = min(int(SR * seconds), x.shape[-1] - 1)
    t = np.arange(n_ir) / SR
    decay = np.exp(-6.9 * t / seconds)
    out = np.zeros_like(x)
    for ch in range(2):
        ir = rng.standard_normal(n_ir) * decay
        ir = fft_filter(ir[None, :], hi=damp)[0]
        ir[: int(SR * 0.012)] = 0          # a little pre-delay
        ir /= np.sqrt(np.sum(ir ** 2))
        pad = np.zeros(x.shape[-1])
        pad[:n_ir] = ir
        out[ch] = np.fft.irfft(np.fft.rfft(x[ch]) * np.fft.rfft(pad), n=x.shape[-1])
    return x * (1 - wet) + out * wet


def delay(x, seconds, feedback=0.4, taps=4, spread=0.3):
    """Ping-pong echo, circular."""
    out = x.copy()
    d = int(SR * seconds)
    for k in range(1, taps + 1):
        g = feedback ** k
        shifted = np.roll(x, d * k, axis=-1) * g
        if k % 2:   # alternate sides
            shifted = np.stack([shifted[0] * (1 - spread), shifted[1] * (1 + spread)])
        out += shifted
    return out


# ============================================================ instruments (mono signals)

def env_ar(length, attack, release, sustain_curve=0.0):
    e = np.ones(length)
    a = max(1, int(SR * attack))
    r = max(1, int(SR * release))
    e[:a] = np.linspace(0, 1, min(a, length))[: len(e[:a])]
    if r < length:
        e[-r:] *= np.linspace(1, 0, r)
    if sustain_curve:
        e *= np.exp(-sustain_curve * np.arange(length) / SR)
    return e


def additive(freq, dur, partials, decays, vib=0.0, vib_rate=5.0, detune=0.0, rng=None):
    """Sum of sine partials: partials = [(ratio, amp)], each with its own decay rate (1/s)."""
    length = int(SR * dur)
    t = np.arange(length) / SR
    f = freq * (1 + vib * np.sin(2 * np.pi * vib_rate * t))
    phase = 2 * np.pi * np.cumsum(f) / SR
    x = np.zeros(length)
    for (ratio, amp), dec in zip(partials, decays):
        if freq * ratio > SR * 0.45:
            continue
        ph0 = rng.uniform(0, 2 * np.pi) if rng is not None else 0.0
        x += amp * np.sin(phase * ratio * (1 + detune) + ph0) * np.exp(-dec * t)
    return x


def pluck(freq, dur, bright=1.0, rng=None):
    """Harp / kalimba-like: harmonics that die faster the higher they are."""
    parts = [(k, 1.0 / k ** 1.3) for k in range(1, 9)]
    decs = [2.5 + k * k * 0.9 / bright for k in range(1, 9)]
    x = additive(freq, dur + 0.6, parts, decs, rng=rng)
    return x * env_ar(len(x), 0.002, 0.05)


def marimba(freq, dur, rng=None):
    parts = [(1, 1.0), (3.98, 0.35), (9.9, 0.12)]
    decs = [5.0, 14.0, 30.0]
    x = additive(freq, min(dur, 0.8) + 0.3, parts, decs, rng=rng)
    return x * env_ar(len(x), 0.001, 0.04)


def bell(freq, dur, rng=None):
    parts = [(1, 1.0), (2.0, 0.5), (2.76, 0.4), (5.4, 0.25), (8.93, 0.1)]
    decs = [1.2, 1.6, 2.4, 4.0, 7.0]
    x = additive(freq, dur + 2.0, parts, decs, rng=rng)
    return x * env_ar(len(x), 0.002, 0.3)


def pad(freq, dur, voices=3, bright=4, rng=None):
    """Soft detuned pad: a few slightly detuned stacks of harmonics, slow attack and release."""
    length = int(SR * (dur + 1.0))
    x = np.zeros(length)
    parts = [(k, 1.0 / k) for k in range(1, bright + 1)]
    for v in range(voices):
        det = (v - (voices - 1) / 2) * 0.004
        x += additive(freq * (1 + det), dur + 1.0, parts, [0.0] * len(parts), vib=0.002, vib_rate=0.3 + v * 0.17, rng=rng)
    return x / voices * env_ar(length, min(0.8, dur * 0.4), 1.0)


def bass(freq, dur, rng=None, growl=0.0):
    parts = [(1, 1.0), (2, 0.35 + growl), (3, 0.12 + growl * 0.6), (4, growl * 0.4)]
    x = additive(freq, dur, parts, [0.6, 1.5, 3.0, 4.0], rng=rng)
    return x * env_ar(len(x), 0.006, min(0.08, dur * 0.3))


def lead(freq, dur, rng=None):
    """A reedy lead (odd harmonics), with a delayed vibrato."""
    length = int(SR * (dur + 0.15))
    parts = [(k, 1.0 / k) for k in (1, 3, 5, 7, 9)] + [(2, 0.2), (4, 0.08)]
    x = additive(freq, dur + 0.15, parts, [0.3] * len(parts), vib=0.006, vib_rate=5.5, rng=rng)
    return x * env_ar(length, 0.02, 0.15)


def kick(rng=None):
    d = 0.35
    t = np.arange(int(SR * d)) / SR
    f = 50 + 110 * np.exp(-t * 30)
    x = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t * 9)
    return x


def snare(rng):
    d = 0.25
    t = np.arange(int(SR * d)) / SR
    noise = rng.uniform(-1, 1, len(t)) * np.exp(-t * 18)
    body = np.sin(2 * np.pi * 190 * t) * np.exp(-t * 25)
    return noise * 0.7 + body * 0.6


def hat(rng, open_=False):
    d = 0.25 if open_ else 0.06
    t = np.arange(int(SR * d)) / SR
    x = rng.uniform(-1, 1, len(t))
    x = x - np.convolve(x, np.ones(3) / 3, mode="same")   # crude high-pass
    return x * np.exp(-t * (12 if open_ else 70))


def shaker(rng):
    d = 0.09
    t = np.arange(int(SR * d)) / SR
    x = rng.uniform(-1, 1, len(t))
    x = x - np.convolve(x, np.ones(5) / 5, mode="same")
    return x * np.sin(np.pi * t / d) ** 2


def drip(freq, rng):
    """A water drop: a fast upward blip."""
    d = 0.12
    t = np.arange(int(SR * d)) / SR
    f = freq * (1 + 1.5 * t / d)
    return np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t * 40)


def tom(freq, rng):
    d = 0.4
    t = np.arange(int(SR * d)) / SR
    f = freq * (1 + 0.6 * np.exp(-t * 20))
    return np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t * 8) + rng.uniform(-1, 1, len(t)) * np.exp(-t * 60) * 0.2


# ============================================================ helpers for writing parts

def chord_tones(root, kind):
    shapes = {"maj": [0, 4, 7], "min": [0, 3, 7], "maj7": [0, 4, 7, 11], "min7": [0, 3, 7, 10],
              "sus2": [0, 2, 7], "sus4": [0, 5, 7], "dom7": [0, 4, 7, 10], "add9": [0, 4, 7, 14],
              "madd9": [0, 3, 7, 14], "5": [0, 7, 12]}
    return [root + i for i in shapes[kind]]


def arpeggio(tr, bus, chords, pattern, inst, octave_shift=0, step=0.5, pan=0.0, gain=1.0, bars=None, dur=None,
             vel_jitter=0.15):
    """Plays chord tones in `pattern` order (indexes into the chord, wrapping up an octave) every `step` beats."""
    for bar, (root, kind) in enumerate(chords):
        if bars is not None and bar not in bars:
            continue
        tones = chord_tones(root + octave_shift, kind)
        steps = int(tr.bpb / step)
        for i in range(steps):
            p = pattern[i % len(pattern)]
            if p is None:
                continue
            note = tones[p % len(tones)] + 12 * (p // len(tones))
            v = gain * (1 - vel_jitter * tr.rng.random())
            tr.add(bus, inst(midi(note), dur or tr.secs(step) * 1.5, rng=tr.rng), bar * tr.bpb + i * step, pan, v)


def melody(tr, bus, notes_, inst, start_bar=0, pan=0.0, gain=1.0, transpose=0):
    """notes_: list of (beat_in_phrase, length_beats, midi or None)."""
    for beat, length, note in notes_:
        if note is None:
            continue
        tr.add(bus, inst(midi(note + transpose), tr.secs(length), rng=tr.rng), start_bar * tr.bpb + beat, pan, gain)


def phrase(spec, base_beat=0.0):
    """'D5:1 E5:1 F#5:2 -:1 A5:3' -> [(beat, length, midi)] ('-' is a rest)."""
    out, beat = [], base_beat
    for tok in spec.split():
        name, length = tok.split(":")
        length = float(length)
        out.append((beat, length, None if name == "-" else n(name)))
        beat += length
    return out


# ============================================================ the tracks

def dew_fields():
    """Zone 1: morning dew, open fields. D major with a Lydian lift, gentle and curious. 84 BPM, 24 bars."""
    tr = Track("dew_fields", 84, 24, seed=11)
    prog = [(n("D3"), "maj7"), (n("B2"), "min7"), (n("G2"), "maj7"), (n("A2"), "sus4"),
            (n("D3"), "maj7"), (n("F#2"), "min7"), (n("G2"), "add9"), (n("A2"), "sus2")]
    chords = prog * 3

    for bar, (root, kind) in enumerate(chords):
        tr.add("pad", pad(midi(root + 12), tr.secs(4), bright=3, rng=tr.rng), bar * 4, -0.2, 0.22)
        tr.add("pad", pad(midi(chord_tones(root + 12, kind)[1]), tr.secs(4), bright=3, rng=tr.rng), bar * 4, 0.25, 0.18)
        tr.add("pad", pad(midi(chord_tones(root + 12, kind)[2]), tr.secs(4), bright=3, rng=tr.rng), bar * 4, 0.0, 0.15)
        if bar >= 8:
            tr.add("bass", bass(midi(root - 12), tr.secs(2.5), rng=tr.rng), bar * 4, 0, 0.5)
            tr.add("bass", bass(midi(root - 12 + 7), tr.secs(1.2), rng=tr.rng), bar * 4 + 2.5, 0, 0.35)

    arpeggio(tr, "arp", chords, [0, 1, 2, 3, 4, 2, 3, 1], pluck, 12, step=0.5, pan=0.35, gain=0.28)

    a = phrase("A5:1.5 G#5:0.5 F#5:1 E5:1 F#5:3 -:1 D5:1 E5:1 F#5:1 A5:1 B5:3 -:1 "
               "A5:1.5 F#5:0.5 E5:1 D5:1 E5:2 C#5:2 D5:4 -:4")
    b = phrase("F#5:1 A5:1 D6:2 C#6:1 B5:1 A5:2 G#5:1 A5:1 B5:2 A5:2 -:2 "
               "F#5:1 E5:1 D5:1 E5:1 F#5:2 A5:2 E5:4 -:4")
    melody(tr, "lead", a, bell, start_bar=8, pan=-0.15, gain=0.24)
    melody(tr, "lead", b, bell, start_bar=16, pan=-0.15, gain=0.24)

    for bar in range(16, 24):
        for i in range(8):
            tr.add("perc", shaker(tr.rng), bar * 4 + i * 0.5, 0.4, 0.08 if i % 2 else 0.13)

    mixdown = (fft_filter(tr.bus("pad"), hi=2500) * 1.0 +
               fft_filter(tr.bus("arp"), lo=200, hi=6000) +
               delay(tr.bus("lead"), tr.secs(0.75), 0.35, 3) +
               tr.bus("bass") + tr.bus("perc"))
    return reverb(mixdown, 2.8, 0.32)


def twilight_caves():
    """Zone 2: dark caves, glowworms and dripping water. A minor, sparse, echoing. 70 BPM, 20 bars."""
    tr = Track("twilight_caves", 70, 20, seed=22)
    prog = [(n("A2"), "min"), (n("A2"), "min"), (n("F2"), "maj7"), (n("F2"), "maj7"),
            (n("D2"), "min7"), (n("D2"), "min7"), (n("E2"), "sus4"), (n("E2"), "maj")]
    chords = (prog * 3)[:20]

    for bar in range(0, 20, 2):
        root, kind = chords[bar]
        for i, tone in enumerate(chord_tones(root + 12, kind)[:3]):
            tr.add("pad", pad(midi(tone), tr.secs(8), voices=4, bright=2, rng=tr.rng), bar * 4, (-0.4, 0.0, 0.4)[i], 0.17)
        tr.add("bass", additive(midi(root - 12), tr.secs(8), [(1, 1.0), (2, 0.2)], [0.15, 0.4], rng=tr.rng)
               * env_ar(int(SR * tr.secs(8)), 0.4, 1.5), bar * 4, 0, 0.45)

    # glowworm bells: a slow, wandering line from the A minor pentatonic
    scale = [n(x) for x in ("A4", "C5", "D5", "E5", "G5", "A5", "C6")]
    beat = 2.0
    i = 2
    while beat < 20 * 4 - 2:
        i = int(np.clip(i + tr.rng.choice([-2, -1, -1, 1, 1, 2]), 0, len(scale) - 1))
        tr.add("bells", bell(midi(scale[i]), 1.5, rng=tr.rng), beat, tr.rng.uniform(-0.6, 0.6), 0.2)
        beat += tr.rng.choice([1.5, 2.0, 3.0, 4.0])

    # drips
    for k in range(26):
        b = tr.rng.uniform(0, 20 * 4)
        tr.add("drip", drip(tr.rng.uniform(900, 1800), tr.rng), b, tr.rng.uniform(-0.8, 0.8), 0.12)

    mixdown = (fft_filter(tr.bus("pad"), hi=1400) + fft_filter(tr.bus("bass"), hi=400) +
               delay(tr.bus("bells"), tr.secs(1.5), 0.45, 4, 0.5) +
               delay(tr.bus("drip"), tr.secs(0.75), 0.4, 3, 0.6))
    return reverb(mixdown, 4.5, 0.45, damp=3000)


def porcelain_quarry():
    """Zone 3: white porcelain cliffs and kilns. E minor / Phrygian, a working rhythm of mallets and clinks. 96 BPM, 24 bars."""
    tr = Track("porcelain_quarry", 96, 24, seed=33)
    prog = [(n("E2"), "min"), (n("E2"), "min"), (n("C2"), "maj"), (n("D2"), "maj"),
            (n("E2"), "min"), (n("F2"), "maj"), (n("D2"), "maj"), (n("B1"), "min")]
    chords = prog * 3

    # marimba ostinato: 16ths with gaps, chord tones
    pattern = [0, None, 2, 1, None, 2, 0, None, 3, None, 2, 1, None, 0, 2, None]
    arpeggio(tr, "mallet", chords, pattern, marimba, 24, step=0.25, pan=0.3, gain=0.32, vel_jitter=0.3)
    arpeggio(tr, "mallet", chords, [0, None, None, 2, None, None, 1, None], marimba, 12, step=0.5, pan=-0.3, gain=0.25,
             bars=range(8, 24))

    for bar, (root, kind) in enumerate(chords):
        tr.add("pad", pad(midi(root + 24), tr.secs(4), bright=2, rng=tr.rng), bar * 4, -0.2, 0.1)
        tr.add("pad", pad(midi(chord_tones(root + 24, kind)[1]), tr.secs(4), bright=2, rng=tr.rng), bar * 4, 0.2, 0.08)
        for b in (0, 1.5, 2.5):
            tr.add("bass", bass(midi(root), tr.secs(0.9), rng=tr.rng), bar * 4 + b, 0, 0.42)
        # low toms like hammers in the distance
        tr.add("perc", tom(70, tr.rng), bar * 4, -0.1, 0.35)
        tr.add("perc", tom(70, tr.rng), bar * 4 + 2.75, -0.1, 0.2)
        if bar >= 8:
            tr.add("perc", tom(95, tr.rng), bar * 4 + 3.5, 0.15, 0.22)

    # porcelain clinks
    for bar in range(24):
        for b in (1.0, 3.0):
            if tr.rng.random() < 0.7:
                f = midi(n("B6")) * tr.rng.choice([1.0, 1.335, 1.5])
                tr.add("clink", bell(f, 0.2, rng=tr.rng) * 0.6, bar * 4 + b, tr.rng.uniform(-0.7, 0.7), 0.1)

    a = phrase("E5:1 F5:0.5 G5:0.5 B5:2 A5:1 G5:1 F5:1 E5:3 -:4 "
               "G5:1 A5:0.5 B5:0.5 D6:2 C6:1 B5:1 A5:1 B5:5 -:4")
    melody(tr, "lead", a, pluck, start_bar=16, pan=-0.1, gain=0.26)

    mixdown = (tr.bus("mallet") + fft_filter(tr.bus("pad"), hi=2000) + fft_filter(tr.bus("bass"), hi=900) +
               tr.bus("perc") + delay(tr.bus("clink"), tr.secs(0.5), 0.35, 3, 0.6) +
               delay(tr.bus("lead"), tr.secs(0.75), 0.3, 2))
    return reverb(mixdown, 2.2, 0.28)


def boss():
    """Boss fights: C minor, driving drums and bass, a reedy lead. 140 BPM, 32 bars."""
    tr = Track("boss", 140, 32, seed=44)
    prog = [(n("C2"), "min"), (n("C2"), "min"), (n("Ab1"), "maj"), (n("Bb1"), "maj"),
            (n("C2"), "min"), (n("Eb2"), "maj"), (n("F2"), "min"), (n("G1"), "maj")]
    chords = prog * 4

    for bar, (root, kind) in enumerate(chords):
        # bass: driving 8ths with an octave jump
        for i in range(8):
            note = root + (12 if i in (3, 7) else 0)
            tr.add("bass", bass(midi(note), tr.secs(0.45), rng=tr.rng, growl=0.4), bar * 4 + i * 0.5, 0, 0.42)
        # power chord pad
        for i, tone in enumerate(chord_tones(root + 24, "5")):
            tr.add("pad", pad(midi(tone), tr.secs(4), voices=3, bright=6, rng=tr.rng), bar * 4, (-0.3, 0.3, 0.0)[i], 0.11)
        # drums
        intro = bar < 4
        for b in (0, 1.5, 2.0, 3.5) if not intro else (0, 2):
            tr.add("drums", kick(), bar * 4 + b, 0, 0.75)
        if not intro:
            for b in (1, 3):
                tr.add("drums", snare(tr.rng), bar * 4 + b, 0.05, 0.42)
        for i in range(8):
            tr.add("drums", hat(tr.rng, open_=(i == 7 and bar % 2 == 1)), bar * 4 + i * 0.5, 0.35, 0.16 if i % 2 else 0.24)
        if bar % 8 == 7 and not intro:   # a fill into the next phrase
            for i in range(4):
                tr.add("drums", tom(140 - i * 20, tr.rng), bar * 4 + 2 + i * 0.5, -0.3 + i * 0.2, 0.4)

    # 16th arpeggio from bar 8
    arpeggio(tr, "arp", chords, [0, 1, 2, 1, 3, 2, 1, 2], pluck, 36, step=0.25, pan=0.4, gain=0.16, bars=range(8, 32),
             dur=0.2)

    theme = phrase("C5:1 D5:0.5 Eb5:0.5 G5:2 F5:1 Eb5:1 D5:1 Bb4:1 C5:4 -:4 "
                   "Eb5:1 F5:0.5 G5:0.5 Ab5:2 G5:1 F5:1 Eb5:1 D5:1 G5:4 -:4")
    answer = phrase("G5:1 Ab5:1 Bb5:2 Ab5:1 G5:1 F5:1 Eb5:1 F5:1 G5:1 Ab5:2 G5:2 -:2 "
                    "C6:1.5 B5:0.5 Ab5:1 G5:1 F5:1 Eb5:1 D5:1 B4:1 C5:4 -:4")
    melody(tr, "lead", theme, lead, start_bar=8, pan=-0.1, gain=0.22)
    melody(tr, "lead", answer, lead, start_bar=16, pan=-0.1, gain=0.22)
    melody(tr, "lead", theme, lead, start_bar=24, pan=-0.1, gain=0.22, transpose=12)

    mixdown = (fft_filter(tr.bus("bass"), hi=1200) + fft_filter(tr.bus("pad"), hi=3000) + tr.bus("drums") +
               fft_filter(tr.bus("arp"), lo=400) + delay(tr.bus("lead"), tr.secs(0.75), 0.25, 2))
    return reverb(mixdown, 1.6, 0.18)


def title():
    """Title screen: slow and mysterious, a shape that keeps changing. D minor / F major. 66 BPM, 16 bars."""
    tr = Track("title", 66, 16, seed=55)
    chords = [(n("D2"), "madd9"), (n("Bb1"), "maj7"), (n("F2"), "add9"), (n("C2"), "sus2")] * 2   # two bars each

    for bar in range(16):
        root, kind = chords[bar // 2]
        if bar % 2 == 0:
            for i, tone in enumerate(chord_tones(root + 12, kind)):
                tr.add("pad", pad(midi(tone), tr.secs(8), voices=4, bright=3, rng=tr.rng), bar * 4, (-0.5, -0.15, 0.15, 0.5)[i % 4], 0.14)
            tr.add("bass", additive(midi(root - 12 + 12), tr.secs(8), [(1, 1.0), (2, 0.25)], [0.2, 0.5], rng=tr.rng)
                   * env_ar(int(SR * tr.secs(8)), 0.5, 1.5), bar * 4, 0, 0.4)

    a = phrase("A5:2 F5:1 E5:1 D5:4 -:2 C5:1 D5:1 E5:2 F5:2 G5:2 A5:2 "
               "C6:2 Bb5:1 A5:1 G5:4 -:2 F5:1 G5:1 A5:3 E5:1 D5:4 -:4")
    melody(tr, "lead", a, bell, start_bar=4, pan=0.1, gain=0.22)

    # a music-box twinkle above
    for bar in range(8, 16):
        root, kind = chords[bar // 2]
        tones = chord_tones(root + 36, kind)
        for i, b in enumerate((0, 1.5, 3)):
            tr.add("twinkle", pluck(midi(tones[(bar + i) % len(tones)]), 0.6, bright=2.0, rng=tr.rng), bar * 4 + b,
                   tr.rng.uniform(-0.6, 0.6), 0.1)

    mixdown = (fft_filter(tr.bus("pad"), hi=1800) + fft_filter(tr.bus("bass"), hi=500) +
               delay(tr.bus("lead"), tr.secs(1.0), 0.35, 3, 0.4) + delay(tr.bus("twinkle"), tr.secs(0.75), 0.4, 3, 0.6))
    return reverb(mixdown, 4.0, 0.4)


TRACKS = {"title": title, "dew_fields": dew_fields, "twilight_caves": twilight_caves,
          "porcelain_quarry": porcelain_quarry, "boss": boss}


# ============================================================ mastering and writing

def master(x, target_rms=0.12, ceiling=0.9):
    x = fft_filter(x, lo=30)                       # no rumble below hearing
    rms = np.sqrt(np.mean(x ** 2)) or 1.0
    x = x * (target_rms / rms)
    return np.tanh(x / ceiling) * ceiling          # soft limit the peaks


def write_wav(path, x):
    pcm = (np.clip(x.T, -1, 1) * 32767).astype("<i2")
    with wave.open(path, "wb") as w:
        w.setnchannels(2)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(pcm.tobytes())


def main():
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    as_wav = "--wav" in sys.argv
    if not args:
        print(__doc__)
        sys.exit(1)
    out, names = args[0], args[1:] or list(TRACKS)
    os.makedirs(out, exist_ok=True)
    for name in names:
        np.random.seed(zlib.crc32(name.encode()))
        x = master(TRACKS[name]())
        wav = os.path.join(out, name + ".wav")
        write_wav(wav, x)
        if not as_wav:
            ogg = os.path.join(out, name + ".ogg")
            subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", wav, "-c:a", "libvorbis", "-q:a", "5", ogg], check=True)
            os.remove(wav)
        print(f"{name:18s} {x.shape[1] / SR:5.1f}s")


if __name__ == "__main__":
    main()
