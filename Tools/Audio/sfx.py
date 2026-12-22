#!/usr/bin/env python3
"""
Synthesizes every Shiftshape sound effect from code (no recordings), so they can be tweaked and rebuilt.

    python3 Tools/Audio/sfx.py Assets/Resources/Audio/SFX            # all sounds
    python3 Tools/Audio/sfx.py <out> jump attack hurt                 # only these

Writes <out>/<name>.wav (44.1 kHz, 16-bit mono). Needs numpy.
Sound names are what the game asks for: Sfx.Play("jump"). Enemy sounds are "<art set>_<clip>" (e.g. "bull_charge"),
played by EnemySpriteAnimator when that animation starts; "<clip>" alone is the fallback for every enemy.
"""
import os
import sys
import wave
import zlib

import numpy as np

SR = 44100
rng = np.random.default_rng(7)


# ============================================================ building blocks

def t_axis(dur):
    return np.arange(int(SR * dur)) / SR


def sweep(f0, f1, dur, curve="exp"):
    """Frequency over time, f0 -> f1."""
    n = int(SR * dur)
    x = np.linspace(0.0, 1.0, n, endpoint=False)
    if curve == "exp" and f0 > 0 and f1 > 0:
        return f0 * (f1 / f0) ** x
    return f0 + (f1 - f0) * x


def osc(freq, kind="sine", duty=0.5):
    """freq: array (per sample). Returns the waveform."""
    phase = np.cumsum(freq) / SR
    p = phase % 1.0
    if kind == "sine":
        return np.sin(2 * np.pi * phase)
    if kind == "square":
        return np.where(p < duty, 1.0, -1.0)
    if kind == "tri":
        return 4.0 * np.abs(p - 0.5) - 1.0
    if kind == "saw":
        return 2.0 * p - 1.0
    raise ValueError(kind)


def tone(f0, f1, dur, kind="sine", curve="exp", duty=0.5, vib=0.0, vib_rate=6.0):
    f = sweep(f0, f1, dur, curve)
    if vib:
        f = f * (1.0 + vib * np.sin(2 * np.pi * vib_rate * t_axis(dur)))
    return osc(f, kind, duty)


def noise(dur):
    return rng.uniform(-1.0, 1.0, int(SR * dur))


def lowpass(x, cutoff):
    """One-pole low-pass. cutoff: Hz, or an array (per sample) for a moving filter."""
    c = np.broadcast_to(np.asarray(cutoff, dtype=float), x.shape)
    a = 1.0 - np.exp(-2 * np.pi * c / SR)
    y = np.empty_like(x)
    acc = 0.0
    for i in range(len(x)):
        acc += a[i] * (x[i] - acc)
        y[i] = acc
    return y


def highpass(x, cutoff):
    return x - lowpass(x, cutoff)


def bandpass(x, lo, hi):
    return highpass(lowpass(x, hi), lo)


def env(dur, attack=0.005, release=None, hold=0.0, curve=3.0):
    """Quick attack, optional hold, then a curved decay to 0 at the end."""
    n = int(SR * dur)
    e = np.ones(n)
    a = max(1, int(SR * attack))
    e[:a] = np.linspace(0, 1, a)
    h = a + int(SR * hold)
    if h < n:
        x = np.linspace(0, 1, n - h)
        e[h:] = (1 - x) ** curve
    return e


def adsr(dur, a=0.01, d=0.05, s=0.6, r=0.1):
    n = int(SR * dur)
    e = np.full(n, s)
    na, nd, nr = int(SR * a), int(SR * d), int(SR * r)
    na = max(na, 1)
    e[:na] = np.linspace(0, 1, na)
    e[na:na + nd] = np.linspace(1, s, len(e[na:na + nd]))
    if nr > 0:
        e[-nr:] = e[-nr:] * np.linspace(1, 0, nr)
    return e


def pad(x, dur):
    n = int(SR * dur)
    if len(x) >= n:
        return x[:n]
    return np.concatenate([x, np.zeros(n - len(x))])


def mix(*parts):
    """parts: (signal, start_seconds, gain)."""
    end = max(int(SR * s) + len(x) for x, s, g in parts)
    out = np.zeros(end)
    for x, s, g in parts:
        i = int(SR * s)
        out[i:i + len(x)] += x * g
    return out


def crush(x, steps=24):
    """A touch of bit-crush for a retro edge."""
    return np.round(x * steps) / steps


def echo(x, delay=0.09, fb=0.35, taps=3):
    out = pad(x, len(x) / SR + delay * taps)
    d = int(SR * delay)
    for k in range(1, taps + 1):
        out[d * k:d * k + len(x)] += x * (fb ** k)
    return out


def finish(x, peak=0.8, fade=0.004):
    x = x - np.mean(x)
    m = np.max(np.abs(x)) or 1.0
    x = x / m * peak
    f = int(SR * fade)
    if f and len(x) > 2 * f:
        x[:f] *= np.linspace(0, 1, f)
        x[-f:] *= np.linspace(1, 0, f)
    return x


def notes(freqs, step, kind="square", length=None, duty=0.5, gain_decay=1.0):
    """A quick arpeggio: each note `step` seconds after the last."""
    length = length or step * 1.6
    parts = []
    for i, f in enumerate(freqs):
        parts.append((tone(f, f, length, kind, duty=duty) * env(length, 0.003, curve=2.0), i * step, gain_decay ** i))
    return mix(*parts)


def thud(dur=0.25, f0=140, f1=45, gain_noise=0.5, cutoff=900):
    body = tone(f0, f1, dur, "sine") * env(dur, 0.002, curve=2.5)
    grit = lowpass(noise(dur), cutoff) * env(dur, 0.001, curve=6)
    return body + grit * gain_noise


def whoosh(dur, lo, hi, rise=True, q=1.0):
    n = noise(dur)
    c = sweep(lo, hi, dur) if rise else sweep(hi, lo, dur)
    x = lowpass(n, c)
    x = highpass(x, np.asarray(c) * 0.35 * q)
    e = np.sin(np.linspace(0, np.pi, len(x))) ** 1.5
    return x * e


def roar(dur, f0, f1, growl=30.0, cutoff=1400, kind="saw"):
    base = tone(f0, f1, dur, kind, vib=0.04, vib_rate=growl)
    rough = lowpass(noise(dur), cutoff) * 0.6
    x = (base + rough) * (1.0 + 0.5 * np.sin(2 * np.pi * growl * t_axis(dur)))
    x = lowpass(x, cutoff)
    return x * adsr(dur, 0.06, 0.1, 0.8, dur * 0.45)


def chirp(f0, f1, dur, kind="sine"):
    return tone(f0, f1, dur, kind) * env(dur, 0.003, curve=2.0)


def shimmer(dur, freqs, kind="sine", rate=18.0):
    x = sum(tone(f, f, dur, kind) for f in freqs) / len(freqs)
    trem = 0.6 + 0.4 * np.sin(2 * np.pi * rate * t_axis(dur))
    return x * trem


# ============================================================ the sounds

S = {}


def sound(name):
    def deco(fn):
        S[name] = fn
        return fn
    return deco


# ---------------------------------------------------------------- player

@sound("jump")
def _():
    x = tone(220, 520, 0.12, "square", duty=0.25) * env(0.12, 0.002, curve=2)
    return lowpass(x, 3200)


@sound("land")
def _():
    return thud(0.12, 120, 50, 0.7, 700)


@sound("attack")
def _():
    sw = whoosh(0.14, 900, 5000, rise=False)
    tick = chirp(1200, 500, 0.04, "tri")
    return mix((sw, 0, 1.0), (tick, 0, 0.25))


@sound("attack_hit")
def _():
    snap = highpass(noise(0.05), 1500) * env(0.05, 0.0005, curve=5)
    body = tone(420, 160, 0.09, "square", duty=0.3) * env(0.09, 0.001, curve=3)
    return mix((snap, 0, 0.9), (lowpass(body, 2500), 0, 0.6))


@sound("pogo")
def _():
    hit = S["attack_hit"]()
    up = tone(300, 700, 0.1, "tri") * env(0.1, 0.002)
    return mix((hit, 0, 1.0), (up, 0.02, 0.5))


@sound("hurt")
def _():
    buzz = tone(300, 90, 0.28, "saw") * env(0.28, 0.002, curve=1.8)
    crunch = lowpass(noise(0.15), 2500) * env(0.15, 0.001, curve=4)
    return crush(mix((lowpass(buzz, 1800), 0, 0.8), (crunch, 0, 0.6)), 20)


@sound("die")
def _():
    fall = tone(500, 60, 0.9, "square", duty=0.4) * env(0.9, 0.005, curve=1.3)
    return echo(crush(lowpass(fall, 2000), 16), 0.12, 0.3)


@sound("heal")
def _():
    return echo(notes([523, 659, 784, 1047], 0.07, "tri", 0.25), 0.08, 0.3, 2)


@sound("heal_charge")
def _():
    d = 1.0   # as long as the heal's hold (PlayerHeal.holdTime)
    return shimmer(d, [392, 588], "tri", 10) * adsr(d, 0.25, 0.1, 0.8, 0.1)


@sound("dash")
def _():
    sw = whoosh(0.22, 400, 3500, rise=True)
    body = tone(160, 90, 0.18, "saw") * env(0.18, 0.003)
    return mix((sw, 0, 1.0), (lowpass(body, 900), 0, 0.5))


@sound("walljump")
def _():
    scrape = bandpass(noise(0.06), 800, 3000) * env(0.06, 0.001, curve=3)
    up = tone(260, 640, 0.12, "square", duty=0.2) * env(0.12, 0.002, curve=2)
    return mix((scrape, 0, 0.7), (lowpass(up, 3000), 0.01, 0.8))


@sound("flap")
def _():
    w = lowpass(noise(0.16), sweep(2400, 500, 0.16)) * (np.sin(np.linspace(0, np.pi, int(SR * 0.16))) ** 2)
    return w


@sound("absorb_charge")
def _():
    d = 1.2   # as long as the Absorb's hold (AbsorbInteractor.holdTime)
    x = tone(180, 720, d, "saw", vib=0.02, vib_rate=9) * adsr(d, 0.2, 0.1, 0.8, 0.15)
    return lowpass(x, sweep(500, 3500, d))


@sound("absorb")
def _():
    rise = tone(300, 1400, 0.25, "square", duty=0.3) * env(0.25, 0.005, curve=1)
    chord = shimmer(0.7, [523, 784, 1047], "tri", 14) * env(0.7, 0.01, curve=2)
    return echo(mix((lowpass(rise, 3000), 0, 0.5), (chord, 0.2, 0.8)), 0.1, 0.3)


@sound("ability_get")
def _():
    a = notes([392, 523, 659, 784], 0.09, "square", 0.3, duty=0.25)
    b = shimmer(1.0, [784, 988, 1175], "tri", 8) * env(1.0, 0.02, curve=2)
    return echo(lowpass(mix((a, 0, 0.6), (b, 0.36, 0.7)), 4000), 0.12, 0.3)


@sound("form_on")
def _():
    rise = tone(200, 900, 0.3, "tri", vib=0.05, vib_rate=20) * env(0.3, 0.01, curve=1)
    sp = highpass(noise(0.3), 3000) * env(0.3, 0.01, curve=2) * 0.3
    return mix((rise, 0, 1.0), (sp, 0, 1.0))


@sound("form_off")
def _():
    return tone(700, 180, 0.25, "tri") * env(0.25, 0.005, curve=1.5)


@sound("no_essence")
def _():
    return lowpass(tone(160, 140, 0.18, "square", duty=0.5) * env(0.18, 0.002, hold=0.08, curve=2), 1200)


# ---------------------------------------------------------------- enemies (generic)

@sound("enemy_die")
def _():
    pop = thud(0.2, 260, 60, 0.6, 2500)
    spark = notes([880, 660, 440], 0.04, "square", 0.06, duty=0.25)
    return mix((pop, 0, 1.0), (lowpass(spark, 3000), 0.02, 0.35))


@sound("stagger")
def _():
    # the Shift Window opens: a dizzy wobble that invites the Absorb
    x = tone(600, 600, 0.6, "tri", vib=0.12, vib_rate=7) * env(0.6, 0.01, curve=1.5)
    bell = tone(1200, 1200, 0.5, "sine") * env(0.5, 0.002, curve=3)
    return mix((x, 0, 0.7), (bell, 0, 0.35))


@sound("windup")
def _():
    return lowpass(tone(120, 260, 0.3, "saw") * adsr(0.3, 0.05, 0.05, 0.8, 0.05), 1200)


@sound("charge")
def _():
    steps = mix(*[(thud(0.09, 110, 50, 0.6, 600), i * 0.09, 1.0) for i in range(5)])
    return steps


@sound("roar")
def _():
    return roar(0.9, 140, 90)


# ---------------------------------------------------------------- donors and ordinary enemies

@sound("grasshopper_crouch")
def _():
    # chirp chirp
    c = tone(3800, 3800, 0.035, "square", duty=0.3) * env(0.035, 0.001, curve=1)
    return lowpass(mix((c, 0, 1.0), (c, 0.07, 0.9), (c, 0.14, 0.8)), 6000)


@sound("grasshopper_jump")
def _():
    return lowpass(tone(500, 1600, 0.1, "square", duty=0.2) * env(0.1, 0.001, curve=2), 4500)


@sound("grasshopper_cling")
def _():
    return bandpass(noise(0.05), 1500, 5000) * env(0.05, 0.001, curve=3)


@sound("bull_windup")
def _():
    snort = bandpass(noise(0.3), 200, 1500) * adsr(0.3, 0.03, 0.05, 0.7, 0.15)
    paw = thud(0.08, 90, 45, 0.5, 500)
    return mix((snort, 0, 0.9), (paw, 0.22, 0.6), (paw, 0.36, 0.6))


@sound("bull_charge")
def _():
    steps = mix(*[(thud(0.1, 95, 40, 0.8, 500), i * 0.08, 1.0) for i in range(7)])
    bellow = roar(0.5, 110, 80, 25, 900)
    return mix((steps, 0, 1.0), (bellow, 0, 0.45))


@sound("bull_dazed")
def _():
    bonk = thud(0.25, 200, 60, 0.4, 1500)
    birds = notes([1400, 1600, 1400, 1600], 0.08, "sine", 0.08)
    return mix((bonk, 0, 1.0), (birds, 0.12, 0.3))


@sound("beetle_windup")
def _():
    return lowpass(tone(300, 520, 0.25, "square", duty=0.25) * adsr(0.25, 0.02, 0.05, 0.7, 0.05), 1800)


@sound("beetle_charge")
def _():
    return mix(*[(bandpass(noise(0.04), 900, 4000) * env(0.04, 0.001), i * 0.05, 1.0) for i in range(8)])


@sound("beetle_dazed")
def _():
    return thud(0.2, 260, 90, 0.4, 2500)


# ---------------------------------------------------------------- bosses

@sound("mantis_roar")
def _():
    hiss = bandpass(noise(1.0), 1500, 7000) * adsr(1.0, 0.05, 0.1, 0.7, 0.4)
    clicks = mix(*[(tone(2400, 1800, 0.02, "square") * env(0.02, 0.001), i * 0.06, 1.0) for i in range(12)])
    return mix((hiss, 0, 0.8), (lowpass(clicks, 5000), 0.05, 0.35), (roar(0.9, 220, 160, 40, 2500), 0, 0.5))


@sound("mantis_windup")
def _():
    # blades drawn: a metallic scrape upward
    s = bandpass(noise(0.35), sweep(1500, 5000, 0.35), sweep(3000, 9000, 0.35))
    ring = tone(2200, 2600, 0.35, "sine") * adsr(0.35, 0.05, 0.05, 0.6, 0.1)
    return mix((s * adsr(0.35, 0.05, 0.05, 0.8, 0.1), 0, 0.8), (ring, 0, 0.25))


@sound("mantis_dash")
def _():
    return mix((whoosh(0.3, 600, 6000), 0, 1.0), (tone(1800, 900, 0.15, "sine") * env(0.15, 0.002), 0, 0.3))


@sound("mantis_leap")
def _():
    return mix((whoosh(0.25, 400, 3000), 0, 0.8), (S["grasshopper_jump"](), 0, 0.5))


@sound("mantis_dive")
def _():
    return whoosh(0.4, 300, 5000, rise=True)


@sound("shockwave")
def _():
    boom = thud(0.6, 90, 30, 0.8, 500)
    rumble = lowpass(noise(0.8), 250) * env(0.8, 0.01, curve=1.5)
    return mix((boom, 0, 1.0), (rumble, 0, 0.7))


@sound("gloamwing_shriek")
def _():
    d = 0.9
    x = tone(1400, 2200, d, "saw", vib=0.06, vib_rate=28) * adsr(d, 0.05, 0.1, 0.8, 0.35)
    x2 = tone(1460, 2100, d, "square", duty=0.3, vib=0.05, vib_rate=31) * adsr(d, 0.05, 0.1, 0.8, 0.35)
    return echo(lowpass(x + 0.5 * x2, 5000), 0.11, 0.35)


@sound("gloamwing_windup")
def _():
    return mix(*[(S["flap"](), i * 0.12, 1.0 - i * 0.1) for i in range(3)])


@sound("gloamwing_swoop")
def _():
    return whoosh(0.6, 300, 2500, rise=False)


@sound("gloamwing_cast")
def _():
    return echo(shimmer(0.5, [660, 990], "tri", 22) * adsr(0.5, 0.1, 0.1, 0.7, 0.2), 0.09, 0.4)


@sound("orb")
def _():
    return echo(chirp(1100, 500, 0.18, "tri"), 0.07, 0.3, 2)


@sound("golem_roar")
def _():
    grind = bandpass(noise(1.1), 80, 900) * adsr(1.1, 0.1, 0.1, 0.8, 0.4)
    return mix((roar(1.1, 70, 50, 14, 700, "square"), 0, 0.8), (grind, 0, 0.8))


@sound("golem_raise")
def _():
    return bandpass(noise(0.45), 150, 1500) * adsr(0.45, 0.1, 0.05, 0.8, 0.1)


@sound("golem_slam")
def _():
    return mix((S["shockwave"](), 0, 1.0), (S["porcelain_crack"](), 0.03, 0.5))


@sound("golem_windup")
def _():
    return lowpass(tone(60, 130, 0.5, "saw") * adsr(0.5, 0.1, 0.05, 0.8, 0.1), 700)


@sound("golem_charge")
def _():
    return mix(*[(thud(0.16, 70, 30, 0.9, 400), i * 0.16, 1.0) for i in range(5)])


@sound("golem_stunned")
def _():
    crack = S["porcelain_crack"]()
    bonk = thud(0.4, 120, 40, 0.5, 800)
    return mix((bonk, 0, 1.0), (crack, 0, 0.8))


@sound("golem_leap")
def _():
    return whoosh(0.35, 200, 1500)


@sound("falling_shard")
def _():
    return chirp(2600, 2000, 0.25, "sine") * 0.6


@sound("porcelain_crack")
def _():
    parts = []
    for i in range(6):
        f = rng.uniform(2500, 6000)
        tinkle = tone(f, f * 0.98, 0.12, "sine") * env(0.12, 0.001, curve=4)
        parts.append((tinkle, i * rng.uniform(0.01, 0.03), rng.uniform(0.3, 0.7)))
    snap = highpass(noise(0.05), 2500) * env(0.05, 0.0005, curve=4)
    return mix((snap, 0, 1.0), *parts)


@sound("boss_die")
def _():
    boom = thud(1.2, 120, 25, 0.9, 700)
    fall = tone(600, 80, 1.4, "square", duty=0.4) * env(1.4, 0.01, curve=1.3)
    return echo(mix((boom, 0, 1.0), (lowpass(fall, 1500), 0.05, 0.5)), 0.15, 0.3)


# ---------------------------------------------------------------- world

@sound("shard")
def _():
    return notes([1568, 2093], 0.05, "square", 0.08, duty=0.25) * 0.8


@sound("bench")
def _():
    a = notes([392, 494, 587, 784], 0.12, "tri", 0.5)
    pad_ = shimmer(1.2, [392, 587], "sine", 4) * env(1.2, 0.3, curve=1.5)
    return echo(mix((a, 0, 0.7), (pad_, 0.1, 0.5)), 0.14, 0.3)


@sound("door")
def _():
    return whoosh(0.35, 200, 1200, rise=True) * 0.8


@sound("wall_break")
def _():
    return mix((thud(0.5, 110, 40, 0.9, 1500), 0, 1.0), (S["porcelain_crack"](), 0.02, 0.6),
               (lowpass(noise(0.6), 600) * env(0.6, 0.01, curve=2), 0.05, 0.5))


@sound("gate_open")
def _():
    grind = bandpass(noise(0.8), 100, 900) * adsr(0.8, 0.05, 0.1, 0.7, 0.2)
    clunk = thud(0.25, 150, 50, 0.6, 900)
    return mix((grind, 0, 0.8), (clunk, 0.75, 1.0))


@sound("lever")
def _():
    return mix((thud(0.12, 300, 120, 0.6, 3000), 0, 1.0), (thud(0.1, 200, 90, 0.4, 2000), 0.12, 0.8))


@sound("item_get")
def _():
    return echo(notes([523, 659, 784, 1047, 1319], 0.08, "square", 0.3, duty=0.25), 0.1, 0.3)


@sound("buy")
def _():
    return mix((notes([1319, 1568], 0.06, "square", 0.1, duty=0.25), 0, 0.7), (S["item_get"](), 0.15, 0.6))


@sound("splash")
def _():
    return lowpass(noise(0.4), sweep(4000, 600, 0.4)) * env(0.4, 0.005, curve=2)


# ---------------------------------------------------------------- UI

@sound("ui_move")
def _():
    return lowpass(tone(880, 880, 0.04, "square", duty=0.25) * env(0.04, 0.001, curve=2), 4000)


@sound("ui_confirm")
def _():
    return lowpass(notes([880, 1319], 0.05, "square", 0.08, duty=0.25), 5000)


@sound("ui_back")
def _():
    return lowpass(notes([660, 440], 0.05, "square", 0.08, duty=0.25), 4000)


@sound("pause")
def _():
    return lowpass(notes([1047, 784], 0.06, "tri", 0.12), 5000)


@sound("map_open")
def _():
    paper = bandpass(noise(0.25), 1500, 7000) * env(0.25, 0.02, curve=2)
    return mix((paper, 0, 0.8), (chirp(600, 900, 0.12, "tri"), 0.05, 0.3))


# ============================================================ writing

# Peak level per sound (default 0.8): sounds heard all the time are quieter, so they don't tire the ear.
LEVEL = {
    "jump": 0.45, "land": 0.35, "attack": 0.5, "attack_hit": 0.6, "pogo": 0.6, "flap": 0.5, "shard": 0.4,
    "walljump": 0.55, "dash": 0.65, "no_essence": 0.35, "heal_charge": 0.45, "absorb_charge": 0.5,
    "grasshopper_cling": 0.4, "grasshopper_crouch": 0.5, "grasshopper_jump": 0.45,
    "windup": 0.5, "beetle_windup": 0.45, "beetle_charge": 0.55, "golem_windup": 0.6, "charge": 0.6,
    "falling_shard": 0.35, "orb": 0.5, "door": 0.5,
    "ui_move": 0.35, "ui_confirm": 0.45, "ui_back": 0.45, "pause": 0.45, "map_open": 0.5,
}

def write(path, x):
    pcm = (np.clip(x, -1, 1) * 32767).astype("<i2")
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(pcm.tobytes())


def main():
    if len(sys.argv) < 2:
        print(__doc__)
        sys.exit(1)
    out = sys.argv[1]
    names = sys.argv[2:] or list(S)
    os.makedirs(out, exist_ok=True)
    for name in names:
        global rng
        rng = np.random.default_rng(zlib.crc32(name.encode()))   # same sound on every run
        x = finish(S[name](), LEVEL.get(name, 0.8))
        write(os.path.join(out, name + ".wav"), x)
        print(f"{name:22s} {len(x) / SR:5.2f}s")


if __name__ == "__main__":
    main()
