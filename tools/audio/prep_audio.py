#!/usr/bin/env python3
"""Reproduce all game audio for "Kfitsa Gdola 3D" from the CC0 sources in _downloads/.

    python3 -I tools/audio/prep_audio.py            # everything
    python3 -I tools/audio/prep_audio.py sfx        # only SFX
    python3 -I tools/audio/prep_audio.py music      # only music + jingles
    python3 -I tools/audio/prep_audio.py coin jump_1 level   # selected outputs

Pure Python 3 (no numpy). Needs system libsndfile (decode/encode Vorbis) and
gst-launch-1.0 (only for resampling 48 kHz sources). Also regenerates AUDIO_CREDITS.md.
Downloaded files are only *read* as audio data; nothing from _downloads is executed.
"""
import math
import os
import random
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import alib  # noqa: E402
from alib import SR, secs, zeros, mix, concat  # noqa: E402

ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
DL = os.path.join(ROOT, "_downloads")
OUT_SFX = os.path.join(ROOT, "Assets", "Resources", "Audio", "Sfx")
OUT_MUS = os.path.join(ROOT, "Assets", "Resources", "Audio", "Music")
CREDITS = os.path.join(HERE, "AUDIO_CREDITS.md")

# --------------------------------------------------------------------------- sources
K = "Kenney (www.kenney.nl)"
SOURCES = {
    "k_interface": ("Interface Sounds (Kenney)", K, "https://kenney.nl/assets/interface-sounds", "interface-sounds/x/Audio"),
    "k_impact": ("Impact Sounds (Kenney)", K, "https://kenney.nl/assets/impact-sounds", "impact-sounds/x/Audio"),
    "k_digital": ("Digital Audio (Kenney)", K, "https://kenney.nl/assets/digital-audio", "digital-audio/x/Audio"),
    "k_jingles": ("Music Jingles (Kenney)", K, "https://kenney.nl/assets/music-jingles", "music-jingles/x/Audio"),
    "k_rpg": ("RPG Audio (Kenney)", K, "https://kenney.nl/assets/rpg-audio", "rpg-audio/x/Audio"),
    "k_casino": ("Casino Audio (Kenney)", K, "https://kenney.nl/assets/casino-audio", "casino-audio/x/Audio"),
    "k_scifi": ("Sci-fi Sounds (Kenney)", K, "https://kenney.nl/assets/sci-fi-sounds", "sci-fi-sounds/x/Audio"),
    "rd_100": ("100 CC0 SFX", "rubberduck", "https://opengameart.org/content/100-cc0-sfx", "oga-sfx-100-cc0-sfx/x"),
    "rd_water": ("40 CC0 water / splash / slime SFX", "rubberduck", "https://opengameart.org/content/40-cc0-water-splash-slime-sfx", "oga-sfx-water-splash-slime/x"),
    "rd_creature": ("80 CC0 creature SFX", "rubberduck", "https://opengameart.org/content/80-cc0-creature-sfx", "oga-sfx-80-creature/x"),
    "rd_rpg": ("80 CC0 RPG SFX", "rubberduck", "https://opengameart.org/content/80-cc0-rpg-sfx", "oga-sfx-80-rpg/x"),
    "swishes": ("Swishes Sound Pack", "artisticdude", "https://opengameart.org/content/swishes-sound-pack", "oga-sfx-swishes/x/swishes"),
    "boing": ("BOING!", "Aeva", "https://opengameart.org/content/boing", "oga-sfx-boing"),
    # music
    "m_apple": ("Apple Cider", "Zane Little Music", "https://opengameart.org/content/apple-cider", "oga-music-apple-cider"),
    "m_starfish": ("Starfishario", "iamoneabe", "https://opengameart.org/content/starfishario", "oga-music-starfishario"),
    "m_sunflower": ("Sunflower Valley", "isaiah658", "https://opengameart.org/content/sunflower-valley", "oga-music-sunflower-valley"),
    "m_synesthesia": ("Synesthesia", "Zane Little Music", "https://opengameart.org/content/synesthesia", "oga-music-synesthesia"),
    "m_pursuit": ("Determined Pursuit (epic orchestra loop)", "Emma_MA", "https://opengameart.org/content/determined-pursuit-epic-orchestra-loop", "oga-music-determined-pursuit"),
    "j_racing": ("Racing Game Finish & Jingle", "MintoDog", "https://opengameart.org/content/racing-game-finish-jingle", "oga-jingle-racing-finish/x/ogg_Racing Game Finish & Jingle"),
    "j_cozy": ("Cozy Puzzle Jingle & Result", "MintoDog", "https://opengameart.org/content/cozy-puzzle-jingle-result", "oga-jingle-cozy-puzzle/x/ogg_Cozy Puzzle Jingle & Result"),
}

_cache = {}


def src(key, fname, st=0.0, trim=True, norm=True):
    """Load a source file as a mono, trimmed, peak-normalised (1.0) signal, optionally pitch-shifted (semitones, varispeed)."""
    path = os.path.join(DL, SOURCES[key][3], fname)
    if path not in _cache:
        _cache[path] = alib.load(path, mono=True)[0]
    s = _cache[path]
    if trim:
        s = alib.trim(s, alib.db(alib.peak([s])) - 50, pad_ms=1)
    if st:
        s = alib.resample_speed(s, alib.semis(st))
    if norm:
        s = alib.gain(s, 1.0 / max(1e-9, alib.peak([s])))
    return s


def cut(sig, dur, fade_s):
    """Keep the first `dur` seconds and fade the end out over `fade_s`."""
    s = sig[:secs(dur)]
    return alib.fade(s, 1.0, fade_s * 1000)


# --------------------------------------------------------------------------- synthesis building blocks
def sweep(f0, f1, dur, shape="sine", vib_rate=0.0, vib_depth=0.0, curve="exp", mid=None):
    """Pitch sweep f0->f1 (optionally via `mid` at half time)."""
    def f(t):
        x = min(1.0, t / dur)
        if mid is not None:
            a, b, x = (f0, mid, x * 2) if x < 0.5 else (mid, f1, (x - 0.5) * 2)
        else:
            a, b = f0, f1
        fr = a * (b / a) ** x if curve == "exp" else a + (b - a) * x
        if vib_rate:
            fr *= 1 + vib_depth * math.sin(2 * math.pi * vib_rate * t)
        return fr
    return alib.osc(f, dur, shape)


def toon_voice(f0, f1, dur, tau, vib_rate=0.0, vib_depth=0.0, mid=None, tri=0.35):
    """Soft 'cartoon' tone: sine + some triangle, exponential decay envelope."""
    a = sweep(f0, f1, dur, "sine", vib_rate, vib_depth, mid=mid)
    b = sweep(f0, f1, dur, "tri", vib_rate, vib_depth, mid=mid)
    s = mix((a, 0, 1 - tri), (b, 0, tri))
    return alib.mul(s, alib.env_exp(len(s), tau, attack=0.004))


def partials(f, dur, ratios, amps, taus, attack=0.002):
    n = secs(dur)
    out = zeros(n)
    for r, a, tau in zip(ratios, amps, taus):
        fr = f * r
        if fr > SR * 0.45:
            continue
        k = 2 * math.pi * fr / SR
        A = secs(attack)
        for i in range(n):
            e = (i / A if i < A else 1.0) * math.exp(-i / (tau * SR))
            out[i] += a * e * math.sin(k * i)
    return out


def chime(f, dur=0.6, tau=0.25):
    return partials(f, dur, [1, 2, 3, 4.2], [1, 0.35, 0.16, 0.07], [tau, tau * 0.6, tau * 0.4, tau * 0.25])


def marimba(f, dur=0.6, tau=0.22):
    return partials(f, dur, [1, 3.93, 9.0], [1, 0.3, 0.06], [tau, tau * 0.25, tau * 0.1], attack=0.001)


def sparkle(dur, rate=50, seed=7, lo=3000, hi=7500):
    rnd = random.Random(seed)
    parts = []
    t = 0.0
    while t < dur:
        g = 0.5 + 0.5 * rnd.random()
        g *= (1 - t / dur) ** 1.5
        parts.append((partials(rnd.uniform(lo, hi), 0.08, [1], [1], [0.025]), t, g))
        t += rnd.expovariate(rate)
    return mix(*parts)


def svf(sig, fc_fn, q=1.0, mode="band"):
    """Chamberlin state-variable filter with time-varying cutoff (fc_fn(t) -> Hz). q = damping (1/Q)."""
    out = zeros(len(sig))
    low = band = 0.0
    const = not callable(fc_fn)
    f = 2 * math.sin(math.pi * min(fc_fn if const else 1000, SR / 6) / SR)
    for i, x in enumerate(sig):
        if not const and (i & 15) == 0:
            f = 2 * math.sin(math.pi * min(fc_fn(i / SR), SR / 6.5) / SR)
        low += f * band
        high = x - low - q * band
        band += f * high
        out[i] = band if mode == "band" else (low if mode == "low" else high)
    return out


def whoosh(dur, fc_fn, q=0.8, env=None, seed=3):
    n = noise(dur, seed)
    s = svf(n, fc_fn, q)
    if env is None:
        env = lambda t: math.sin(math.pi * min(1.0, t / dur)) ** 1.5
    return alib.array.array("f", [v * env(i / SR) for i, v in enumerate(s)])


def noise(dur, seed=1):
    return alib.noise(dur, seed)


def thump(f0=140, f1=40, dur=0.35, tau=0.1):
    s = sweep(f0, f1, dur, "sine")
    return alib.mul(s, alib.env_exp(len(s), tau, attack=0.002))


def pop(f0=550, f1=180, dur=0.06):
    s = sweep(f0, f1, dur, "sine")
    return alib.mul(s, alib.env_exp(len(s), dur / 3, attack=0.001))


def loopify(sig, loop_len, xfade, equal_power=True):
    """Make sig[0:loop_len] loop seamlessly by cross-fading its continuation (sig[loop_len:]) into the head."""
    L, X = secs(loop_len), secs(xfade)
    out = alib.array.array("f", sig[:L])
    for i in range(X):
        w = i / X
        a, b = (math.sin(w * math.pi / 2), math.cos(w * math.pi / 2)) if equal_power else (w, 1 - w)
        out[i] = sig[i] * a + sig[L + i] * b
    return out


def circular(events, period):
    """Place (sig, t, gain) events in a circular buffer of `period` seconds (perfectly loopable)."""
    n = secs(period)
    out = zeros(n)
    for s, t, g in events:
        o = secs(t)
        for i in range(len(s)):
            out[(o + i) % n] += s[i] * g
    return out


# --------------------------------------------------------------------------- SFX recipes
RECIPES = {}


def sfx(name, sources, how, loop=False):
    def deco(fn):
        RECIPES[name] = dict(fn=fn, sources=sources, how=how, loop=loop, kind="sfx")
        return fn
    return deco


SYN = "synthesised in Python (tools/audio/prep_audio.py)"


def jump_tone(k):
    return toon_voice(330 * k, 760 * k, 0.2, 0.06, tri=0.3)


@sfx("jump_1", [("k_rpg", "cloth1.ogg")], SYN + ": rising sine/triangle sweep 330->760 Hz + soft cloth swish layer")
def _():
    return mix((jump_tone(1.0), 0, 1.0), (src("k_rpg", "cloth1.ogg"), 0, 0.22))


@sfx("jump_2", [("k_rpg", "cloth1.ogg")], SYN + ": as jump_1, +4 semitones (combo step 2)")
def _():
    return mix((jump_tone(alib.semis(4)), 0, 1.0), (src("k_rpg", "cloth1.ogg", 2), 0, 0.22))


@sfx("jump_3", [("k_rpg", "cloth1.ogg"), ("swishes", "swish-7.wav")], SYN + ": as jump_1, +7 semitones, with chime flourish (G6/C7) and swish (combo step 3)")
def _():
    k = alib.semis(7)
    return mix((jump_tone(k), 0, 1.0), (src("k_rpg", "cloth1.ogg", 4), 0, 0.2),
               (chime(1568, 0.35, 0.09), 0.08, 0.22), (chime(2093, 0.4, 0.1), 0.13, 0.2),
               (src("swishes", "swish-7.wav"), 0.03, 0.35))


@sfx("long_jump", [("swishes", "swish-7.wav")], SYN + ": long rising sweep 260->700 Hz + band-passed noise whoosh 500->1800 Hz + swish")
def _():
    return mix((toon_voice(260, 700, 0.42, 0.13), 0, 0.9),
               (whoosh(0.5, lambda t: 500 * 3.6 ** (t / 0.5), 0.7), 0, 0.55),
               (src("swishes", "swish-7.wav"), 0.04, 0.4))


@sfx("backflip", [("swishes", "swish-3.wav")], SYN + ": sweep 280->840 Hz with vibrato + rotating noise whoosh (400->2200->600 Hz) + swish")
def _():
    fc = lambda t: 400 * (5.5 ** math.sin(math.pi * min(1, t / 0.55)))
    return mix((toon_voice(280, 840, 0.4, 0.12, vib_rate=9, vib_depth=0.02), 0, 0.85),
               (whoosh(0.55, fc, 0.7, seed=5), 0, 0.6), (src("swishes", "swish-3.wav"), 0.14, 0.45))


@sfx("side_flip", [("swishes", "swish-9.wav")], SYN + ": sweep 350->900->700 Hz + noise whoosh 700->2500 Hz + swish")
def _():
    return mix((toon_voice(350, 700, 0.38, 0.12, mid=900), 0, 0.85),
               (whoosh(0.45, lambda t: 700 * 3.6 ** (t / 0.45), 0.75, seed=6), 0, 0.6),
               (src("swishes", "swish-9.wav"), 0.06, 0.45))


@sfx("spin", [], SYN + ": band-passed noise with 7 Hz swirling centre frequency and amplitude (air spin whoosh)")
def _():
    d = 0.6
    fc = lambda t: 1000 + 650 * math.sin(2 * math.pi * 7 * t)
    env = lambda t: (0.45 + 0.55 * math.sin(2 * math.pi * 7 * t - math.pi / 2) ** 2) * min(1, t / 0.04) * min(1, (d - t) / 0.2)
    return whoosh(d, fc, 0.9, env, seed=11)


@sfx("ground_pound_spin", [], SYN + ": accelerating (6->16 Hz) swirling noise whoosh rising 600->2600 Hz + rising triangle tone")
def _():
    d = 0.45
    ph = lambda t: 2 * math.pi * (6 * t + 5 * t * t / d)
    fc = lambda t: (600 * (2600 / 600) ** (t / d)) * (1 + 0.35 * math.sin(ph(t)))
    env = lambda t: (0.4 + 0.6 * math.sin(ph(t)) ** 2) * min(1, t / 0.03) * min(1, (d - t) / 0.06)
    return mix((whoosh(d, fc, 0.8, env, seed=12), 0, 1.0), (toon_voice(300, 1000, d, 0.3, tri=0.6), 0, 0.3))


@sfx("ground_pound_land", [("k_impact", "impactSoft_heavy_000.ogg"), ("k_impact", "impactPunch_heavy_001.ogg")],
     SYN + " sub thump (150->38 Hz) + Kenney impactSoft_heavy_000 pitched -3 st + impactPunch_heavy_001 + low-passed noise debris, soft-clipped")
def _():
    deb = alib.mul(svf(noise(0.4, 21), 1500, 1.2, "low"), alib.env_exp(secs(0.4), 0.08))
    s = mix((thump(150, 38, 0.5, 0.13), 0, 1.0), (src("k_impact", "impactSoft_heavy_000.ogg", -3), 0, 0.8),
            (src("k_impact", "impactPunch_heavy_001.ogg"), 0, 0.55), (deb, 0.005, 0.5))
    return alib.soft_clip(s, 1.3)


@sfx("dive", [("swishes", "swish-4.wav")], SYN + ": falling noise whoosh 2200->600 Hz + falling triangle tone 700->350 Hz + swish")
def _():
    return mix((whoosh(0.42, lambda t: 2200 * (600 / 2200) ** (t / 0.42), 0.8, seed=13), 0, 1.0),
               (toon_voice(700, 350, 0.3, 0.1, tri=0.6), 0, 0.3), (src("swishes", "swish-4.wav"), 0, 0.5))


@sfx("roll", [("k_rpg", "cloth3.ogg"), ("k_impact", "impactSoft_medium_001.ogg")],
     SYN + " low tumbling whoosh (350->900->350 Hz) + Kenney cloth3 + soft contact thud impactSoft_medium_001")
def _():
    fc = lambda t: 350 * (2.6 ** math.sin(math.pi * min(1, t / 0.45)))
    return mix((whoosh(0.45, fc, 0.9, seed=14), 0, 0.8), (src("k_rpg", "cloth3.ogg"), 0.02, 0.6),
               (src("k_impact", "impactSoft_medium_001.ogg"), 0, 0.45))


def friction(dur, fc=1800, seed=15, grain=40):
    n = noise(dur + 0.1, seed)
    s = svf(n, fc, 0.45)
    am = svf(noise(dur + 0.1, seed + 1), grain, 1.0, "low")
    m = alib.peak([am]) or 1
    return alib.array.array("f", [v * (0.55 + 0.45 * a / m) for v, a in zip(s, am)])


@sfx("skid", [("k_casino", "card-slide-2.ogg")], SYN + " grainy band-passed friction noise (2 kHz) with a falling rubber-squeak tone + Kenney card-slide-2 slowed 0.75x")
def _():
    d = 0.42
    f = friction(d, 2000, 15)[:secs(d)]
    env = [min(1, i / secs(0.01)) * (1 - i / secs(d)) ** 1.3 for i in range(secs(d))]
    f = alib.mul(f, env)
    return mix((f, 0, 1.0), (toon_voice(1450, 1100, d, 0.18, tri=0.6), 0, 0.12),
               (src("k_casino", "card-slide-2.ogg", -5), 0, 0.45))


@sfx("wall_slide", [], SYN + ": grainy band-passed friction noise (1.7 kHz), 0.8 s seamless loop (equal-power wrap cross-fade)", loop=True)
def _():
    return loopify(friction(1.1, 1700, 16, 35), 0.8, 0.2)


@sfx("wall_jump", [("k_impact", "impactSoft_medium_002.ogg"), ("swishes", "swish-6.wav")],
     SYN + " jump sweep (+2 st) + Kenney impactSoft_medium_002 wall kick + swish")
def _():
    return mix((src("k_impact", "impactSoft_medium_002.ogg"), 0, 0.7), (jump_tone(alib.semis(2)), 0.02, 0.9),
               (src("swishes", "swish-6.wav"), 0.02, 0.5))


@sfx("ledge_grab", [("k_rpg", "handleSmallLeather.ogg"), ("k_impact", "impactSoft_medium_000.ogg"), ("k_rpg", "cloth2.ogg")],
     "Layered: Kenney handleSmallLeather (grip) + impactSoft_medium_000 (soft hand thud) + cloth2")
def _():
    return mix((src("k_rpg", "handleSmallLeather.ogg"), 0, 0.8), (src("k_impact", "impactSoft_medium_000.ogg"), 0, 0.6),
               (src("k_rpg", "cloth2.ogg"), 0.01, 0.4))


@sfx("ledge_climb", [("k_rpg", "cloth1.ogg"), ("k_impact", "footstep_concrete_001.ogg")],
     "Layered: Kenney cloth1 + " + SYN + " small 'hup' sweep 240->420 Hz + footstep_concrete_001 as the foot lands")
def _():
    return mix((src("k_rpg", "cloth1.ogg"), 0, 0.6), (toon_voice(240, 420, 0.2, 0.07), 0.05, 0.35),
               (src("k_impact", "footstep_concrete_001.ogg"), 0.3, 0.7))


@sfx("land_soft", [("k_impact", "impactSoft_medium_001.ogg"), ("k_impact", "footstep_grass_002.ogg")],
     "Layered: Kenney impactSoft_medium_001 + footstep_grass_002")
def _():
    return mix((src("k_impact", "impactSoft_medium_001.ogg"), 0, 1.0), (src("k_impact", "footstep_grass_002.ogg"), 0, 0.55))


@sfx("land_hard", [("k_impact", "impactSoft_heavy_001.ogg"), ("k_impact", "footstep_concrete_002.ogg")],
     "Layered: Kenney impactSoft_heavy_001 + footstep_concrete_002 + " + SYN + " sub thump 120->42 Hz")
def _():
    return mix((src("k_impact", "impactSoft_heavy_001.ogg"), 0, 1.0), (thump(120, 42, 0.28, 0.07), 0, 0.8),
               (src("k_impact", "footstep_concrete_002.ogg"), 0, 0.5))


for _i in range(4):
    def _mk(i):
        @sfx("step_grass_%d" % (i + 1), [("k_impact", "footstep_grass_%03d.ogg" % i)], "Kenney footstep_grass_%03d, trimmed/normalised" % i)
        def _g():
            return src("k_impact", "footstep_grass_%03d.ogg" % i)

        @sfx("step_stone_%d" % (i + 1), [("k_impact", "footstep_concrete_%03d.ogg" % i)], "Kenney footstep_concrete_%03d, trimmed/normalised" % i)
        def _s():
            return src("k_impact", "footstep_concrete_%03d.ogg" % i)
    _mk(_i)


@sfx("punch", [("swishes", "swish-11.wav"), ("k_impact", "impactPunch_medium_000.ogg")], "Layered: swish-11 then Kenney impactPunch_medium_000 (+35 ms)")
def _():
    return mix((src("swishes", "swish-11.wav"), 0, 0.7), (src("k_impact", "impactPunch_medium_000.ogg"), 0.035, 1.0))


def coin_notes(f1, f2):
    a = alib.fade(chime(f1, 0.085, 0.2), 1, 8)
    return mix((a, 0, 0.8), (chime(f2, 0.55, 0.14), 0.075, 1.0))


@sfx("coin", [], SYN + ": two-note additive chime B5 -> E6")
def _():
    return coin_notes(987.77, 1318.51)


@sfx("coin_blue", [], SYN + ": higher two-note chime E6 -> B6 with sparkle tail")
def _():
    return mix((coin_notes(1318.51, 1975.53), 0, 1.0), (sparkle(0.45, 45, 8), 0.1, 0.25))


@sfx("star_appear", [], SYN + ": fast rising chime arpeggio C6-E6-G6-C7-E7, tremolo shimmer pad and rising airy whoosh")
def _():
    notes = [1046.5, 1318.5, 1568.0, 2093.0, 2637.0]
    parts = [(chime(f, 1.1, 0.35), i * 0.07, 0.6) for i, f in enumerate(notes)]
    d = 1.5
    sh = mix(*[(alib.osc(f, d), 0, 0.33) for f in (2093.0, 2637.0, 3136.0)])
    env = [min(1, t / secs(0.3)) * min(1, (secs(d) - t) / secs(0.8)) * (0.6 + 0.4 * math.sin(2 * math.pi * 12 * t / SR)) for t in range(secs(d))]
    parts.append((alib.mul(sh, env), 0.1, 0.25))
    parts.append((whoosh(0.55, lambda t: 800 * 6 ** (t / 0.55), 0.8, seed=31), 0, 0.3))
    return mix(*parts)


@sfx("star_collect", [], SYN + ": short sparkle burst - quick G6-C7-E7-G7-C8 chime run + random high sparkle grains + airy noise")
def _():
    notes = [1568.0, 2093.0, 2637.0, 3136.0, 4186.0]
    parts = [(chime(f, 0.55, 0.12), i * 0.035, 0.8 - 0.08 * i) for i, f in enumerate(notes)]
    parts.append((sparkle(0.6, 70, 9), 0.02, 0.35))
    air = alib.mul(svf(noise(0.3, 33), 6000, 1.0, "high"), alib.env_exp(secs(0.3), 0.05))
    parts.append((air, 0, 0.2))
    return mix(*parts)


@sfx("heart", [], SYN + ": warm marimba arpeggio E5-A5-C#6")
def _():
    return mix((marimba(659.26, 0.5), 0, 0.8), (marimba(880.0, 0.6), 0.09, 0.85), (marimba(1108.73, 0.9, 0.3), 0.18, 1.0),
               (chime(2217.5, 0.6, 0.15), 0.18, 0.12))


@sfx("checkpoint", [], SYN + ": bell arpeggio C5-E5-G5-C6 with a high C7 sparkle")
def _():
    notes = [523.25, 659.26, 783.99, 1046.5]
    parts = [(chime(f, 1.3 if i == 3 else 0.6, 0.45 if i == 3 else 0.2), i * 0.08, 0.8) for i, f in enumerate(notes)]
    parts.append((chime(2093.0, 0.9, 0.25), 0.24, 0.3))
    return mix(*parts)


@sfx("secret", [], SYN + ": original discovery chime - ascending D-major-9 arpeggio (D5 F#5 A5 C#6 E6 F#6) with shimmer")
def _():
    notes = [587.33, 739.99, 880.0, 1108.73, 1318.51, 1479.98]
    parts = [(chime(f, 1.4 if i == 5 else 0.5, 0.5 if i == 5 else 0.16), i * 0.095, 0.75) for i, f in enumerate(notes)]
    parts.append((sparkle(0.9, 35, 10, 2500, 6000), 0.45, 0.22))
    return mix(*parts)


@sfx("stomp", [("rd_water", "slime_04.ogg"), ("boing", "boing.flac")],
     "Layered: rubberduck slime_04 squish + Aeva BOING! pitched +5 st, cut to 0.6 s + " + SYN + " small up-sweep")
def _():
    b = cut(src("boing", "boing.flac", 5), 0.6, 0.25)
    return mix((src("rd_water", "slime_04.ogg"), 0, 0.85), (b, 0.03, 0.8), (toon_voice(300, 700, 0.14, 0.05), 0.03, 0.3))


@sfx("enemy_hit", [("k_impact", "impactPunch_medium_001.ogg")], "Kenney impactPunch_medium_001 + " + SYN + " 'bonk' sine drop 880->440 Hz")
def _():
    bonk = alib.mul(sweep(880, 440, 0.12), alib.env_exp(secs(0.12), 0.04))
    return mix((src("k_impact", "impactPunch_medium_001.ogg"), 0, 1.0), (bonk, 0, 0.55))


@sfx("enemy_die", [], SYN + ": cartoon poof - noise through a low-pass sweeping 7 kHz->400 Hz + pop + sparkles")
def _():
    d = 0.5
    n = svf(noise(d, 41), lambda t: 7000 * (400 / 7000) ** (t / d), 1.1, "low")
    n = alib.mul(n, alib.env_exp(len(n), 0.12, attack=0.003))
    return mix((n, 0, 1.0), (pop(500, 180, 0.07), 0, 0.6), (sparkle(0.35, 40, 11), 0.05, 0.2))


@sfx("bat_flap", [("k_rpg", "cloth2.ogg")], "Kenney cloth2 pitched +7 st, 4 flaps per 0.5 s placed in a circular buffer (seamless loop) + " + SYN + " low air puffs", loop=True)
def _():
    flap = cut(src("k_rpg", "cloth2.ogg", 7), 0.09, 0.03)
    puff = alib.mul(svf(noise(0.1, 51), 600, 1.0, "low"), alib.env_exp(secs(0.1), 0.03, attack=0.01))
    ev = []
    for i, g in enumerate((1.0, 0.85, 0.95, 0.8)):
        ev += [(flap, i * 0.125, g), (puff, i * 0.125, 0.8 * g)]
    return circular(ev, 0.5)


@sfx("slime_move", [("rd_water", "slime_15.ogg")], "rubberduck slime_15 + " + SYN + " tiny 'blub' sine 250->400 Hz")
def _():
    blub = alib.mul(sweep(250, 400, 0.09), alib.env_exp(secs(0.09), 0.03))
    return mix((src("rd_water", "slime_15.ogg"), 0, 1.0), (blub, 0.02, 0.25))


@sfx("hurt", [("k_impact", "impactPunch_medium_002.ogg")], SYN + " falling wobbly toon tone 750->320 Hz (14 Hz vibrato) + Kenney impactPunch_medium_002")
def _():
    v = toon_voice(750, 320, 0.4, 0.13, vib_rate=14, vib_depth=0.03, tri=0.5)
    return mix((v, 0, 1.0), (src("k_impact", "impactPunch_medium_002.ogg"), 0, 0.6))


@sfx("death", [("k_impact", "impactSoft_medium_000.ogg")], SYN + " slide-whistle fall 1050->190 Hz with vibrato + soft Kenney impactSoft_medium_000 plop")
def _():
    d = 1.0
    w = mix((sweep(1050, 190, d, vib_rate=6.5, vib_depth=0.015), 0, 1.0), (sweep(2100, 380, d, vib_rate=6.5, vib_depth=0.015), 0, 0.12))
    w = alib.mul(w, alib.env_adsr(len(w), 0.02, 0.1, 0.85, 0.2))
    return mix((w, 0, 1.0), (src("k_impact", "impactSoft_medium_000.ogg"), d - 0.02, 0.4))


@sfx("respawn", [], SYN + ": rising airy whoosh 300->4000 Hz into a C5-G5-C6-E6-G6-C7 chime arpeggio")
def _():
    wh = whoosh(0.6, lambda t: 300 * (4000 / 300) ** (t / 0.6), 0.8, lambda t: (t / 0.6) ** 2 * min(1, (0.6 - t) / 0.05), seed=61)
    notes = [523.25, 783.99, 1046.5, 1318.51, 1568.0, 2093.0]
    parts = [(wh, 0, 0.5)] + [(chime(f, 0.7, 0.2), 0.3 + i * 0.06, 0.6) for i, f in enumerate(notes)]
    return mix(*parts)


@sfx("splash", [("rd_water", "splash_07.ogg"), ("rd_water", "bubble_01.ogg")], "rubberduck splash_07 + bubble_01 + " + SYN + " low water thump")
def _():
    return mix((src("rd_water", "splash_07.ogg"), 0, 1.0), (thump(180, 70, 0.2, 0.05), 0, 0.45),
               (src("rd_water", "bubble_01.ogg"), 0.15, 0.35))


@sfx("water_out", [("rd_water", "splash_09.ogg"), ("rd_water", "splash_12.ogg"), ("rd_water", "bubble_02.ogg")],
     "Layered rubberduck splash_09 + splash_12 + bubble_02 (drips)")
def _():
    return mix((src("rd_water", "splash_09.ogg"), 0, 1.0), (src("rd_water", "splash_12.ogg"), 0.05, 0.6),
               (src("rd_water", "bubble_02.ogg"), 0.12, 0.4))


@sfx("boss_roar", [("rd_rpg", "creature_roar_03.ogg"), ("rd_creature", "roar_02.ogg")],
     "rubberduck creature_roar_03 slowed (-3 st) + roar_02 (-4 st) layered, gentle saturation")
def _():
    s = mix((src("rd_rpg", "creature_roar_03.ogg", -3), 0, 1.0), (src("rd_creature", "roar_02.ogg", -4), 0.05, 0.5))
    return alib.soft_clip(s, 1.2)


@sfx("boss_hit", [("k_impact", "impactPunch_heavy_000.ogg")], "Kenney impactPunch_heavy_000 + " + SYN + " wobbly 'bwong' 420->210 Hz + sub thump")
def _():
    bw = toon_voice(420, 210, 0.4, 0.12, vib_rate=18, vib_depth=0.04, tri=0.6)
    return mix((src("k_impact", "impactPunch_heavy_000.ogg"), 0, 1.0), (bw, 0, 0.5), (thump(130, 50, 0.3, 0.08), 0, 0.6))


@sfx("boss_stomp", [("k_impact", "impactSoft_heavy_002.ogg"), ("k_scifi", "lowFrequency_explosion_001.ogg")],
     SYN + " deep sub thump 100->32 Hz + Kenney impactSoft_heavy_002 (-5 st) + lowFrequency_explosion_001 + debris noise, soft-clipped")
def _():
    deb = alib.mul(svf(noise(0.6, 71), 1200, 1.2, "low"), alib.env_exp(secs(0.6), 0.15))
    s = mix((thump(100, 32, 0.8, 0.2), 0, 1.0), (src("k_impact", "impactSoft_heavy_002.ogg", -5), 0, 0.8),
            (src("k_scifi", "lowFrequency_explosion_001.ogg"), 0, 0.5), (deb, 0.01, 0.35))
    return alib.soft_clip(s, 1.3)


@sfx("boss_fireball", [("rd_rpg", "spell_fire_06.ogg")], "rubberduck spell_fire_06 + " + SYN + " rising whoosh 400->1600 Hz + launch thump")
def _():
    return mix((src("rd_rpg", "spell_fire_06.ogg"), 0, 1.0), (whoosh(0.6, lambda t: 400 * 4 ** (t / 0.6), 0.7, seed=81), 0, 0.55),
               (thump(90, 40, 0.3, 0.08), 0, 0.4))


@sfx("boss_explode", [("k_scifi", "explosionCrunch_001.ogg"), ("k_scifi", "lowFrequency_explosion_000.ogg"), ("rd_100", "explosion.ogg")],
     "Layered Kenney explosionCrunch_001 + lowFrequency_explosion_000 + rubberduck explosion + " + SYN + " toon pops and sparkle tail")
def _():
    parts = [(src("k_scifi", "explosionCrunch_001.ogg"), 0, 1.0), (src("k_scifi", "lowFrequency_explosion_000.ogg"), 0, 0.8),
             (src("rd_100", "explosion.ogg"), 0.02, 0.5), (sparkle(0.9, 30, 12), 0.3, 0.2)]
    for i, t in enumerate((0.25, 0.42, 0.6)):
        parts.append((pop(650 - 80 * i, 200, 0.06), t, 0.35))
    return alib.soft_clip(mix(*parts), 1.1)


@sfx("bounce_pad", [("boing", "boing.flac"), ("k_impact", "impactSoft_medium_000.ogg")],
     "Aeva BOING! pitched +2 st, cut to 0.9 s + Kenney impactSoft_medium_000 + " + SYN + " up-sweep 260->1000 Hz")
def _():
    b = cut(src("boing", "boing.flac", 2), 0.9, 0.35)
    return mix((b, 0, 1.0), (toon_voice(260, 1000, 0.25, 0.09, tri=0.5), 0, 0.35), (src("k_impact", "impactSoft_medium_000.ogg"), 0, 0.5))


@sfx("breakable_crate", [("k_impact", "impactWood_heavy_000.ogg"), ("k_impact", "impactPlank_medium_002.ogg"),
                         ("k_impact", "impactPlank_medium_001.ogg"), ("rd_100", "wooden_02.ogg")],
     "Layered Kenney impactWood_heavy_000 + impactPlank_medium_002 + impactPlank_medium_001 + rubberduck wooden_02 + noise crunch")
def _():
    cr = alib.mul(svf(noise(0.2, 91), 2500, 0.8), alib.env_exp(secs(0.2), 0.05))
    return mix((src("k_impact", "impactWood_heavy_000.ogg"), 0, 1.0), (src("k_impact", "impactPlank_medium_002.ogg"), 0.01, 0.8),
               (src("k_impact", "impactPlank_medium_001.ogg"), 0.045, 0.6), (src("rd_100", "wooden_02.ogg"), 0.07, 0.5), (cr, 0, 0.25))


@sfx("door_open", [("k_rpg", "doorOpen_1.ogg")], "Kenney doorOpen_1, trimmed/normalised")
def _():
    return src("k_rpg", "doorOpen_1.ogg")


for _n, _f in (("ui_move", "select_002.ogg"), ("ui_select", "confirmation_001.ogg"), ("ui_back", "back_002.ogg"),
               ("ui_slider", "tick_002.ogg"), ("pause_open", "maximize_006.ogg"), ("pause_close", "minimize_006.ogg")):
    def _mk2(n, f):
        @sfx(n, [("k_interface", f)], "Kenney %s, trimmed/normalised" % f)
        def _u():
            return src("k_interface", f)
    _mk2(_n, _f)


@sfx("update_available", [], SYN + ": friendly marimba notification A5-D6-F#6")
def _():
    return mix((marimba(880.0, 0.4), 0, 0.8), (marimba(1174.66, 0.45), 0.12, 0.85), (marimba(1479.98, 0.8, 0.3), 0.24, 1.0))


# --------------------------------------------------------------------------- music
def limiter(chans, ceiling_db=-1.5, look_ms=5.0, release_ms=120.0, circular_pad=False):
    """Stereo-linked look-ahead peak limiter (offline)."""
    n = len(chans[0])
    pad = secs(0.5) if circular_pad else 0
    if pad:
        chans = [concat(c[-pad:], c, c[:pad]) for c in chans]
    N = len(chans[0])
    ceil = 10 ** (ceiling_db / 20)
    LA = max(1, secs(look_ms / 1000))
    req = alib.array.array("f", [1.0] * N)
    for c in chans:
        for i in range(N):
            a = abs(c[i])
            if a > ceil:
                g = ceil / a
                if g < req[i]:
                    req[i] = g
    # forward min over [i, i+LA)
    from collections import deque
    gmin = alib.array.array("f", [1.0] * N)
    dq = deque()
    for j in range(N + LA):
        if j < N:
            while dq and req[dq[-1]] >= req[j]:
                dq.pop()
            dq.append(j)
        i = j - LA + 1
        if 0 <= i < N:
            while dq[0] < i:
                dq.popleft()
            gmin[i] = req[dq[0]]
    # trailing moving average of length LA (smooth attack, still <= req at the peak)
    gs = alib.array.array("f", [1.0] * N)
    acc = float(LA)
    hist = deque([1.0] * LA)
    for i in range(N):
        acc += gmin[i] - hist.popleft()
        hist.append(gmin[i])
        gs[i] = acc / LA
    rel = math.exp(-1.0 / (release_ms / 1000 * SR))
    g = 1.0
    for i in range(N):
        t = gs[i]
        g = t if t < g else t + (g - t) * rel
        gs[i] = g
    out = [alib.array.array("f", [x * y for x, y in zip(c, gs)]) for c in chans]
    if pad:
        out = [c[pad:pad + n] for c in out]
    return out


def music_loop_from_repeat(chans, start_s, loop_samples, xfade_s=0.03):
    s, L, X = secs(start_s), loop_samples, secs(xfade_s)
    out = []
    for c in chans:
        o = alib.array.array("f", c[s:s + L])
        for i in range(X):
            w = i / X
            o[i] = c[s + i] * w + c[s + L + i] * (1 - w)
        out.append(o)
    return out


def smooth_wrap(chans, n_smooth=128):
    """For files authored as loops: remove any residual sample step at the wrap point."""
    out = []
    for c in chans:
        c = alib.array.array("f", c)
        d = c[-1] - c[0]
        slope = c[1] - c[0]
        d += slope * 0  # keep simple: match levels
        for i in range(n_smooth):
            c[i] += d * (1 - i / n_smooth) ** 2
        out.append(c)
    return out


def loudness_match(chans, target=-16.0, ceiling_db=-1.5, loop=True):
    L0 = alib.lufs(chans)
    g = 10 ** ((target - L0) / 20)
    chans = [alib.gain(c, g) for c in chans]
    if alib.peak(chans) > 10 ** (ceiling_db / 20):
        chans = limiter(chans, ceiling_db, circular_pad=loop)
        # re-trim gain after limiting (limiting lowers loudness slightly)
        L1 = alib.lufs(chans)
        if abs(L1 - target) > 0.3:
            chans = [alib.gain(c, 10 ** ((target - L1) / 20)) for c in chans]
            if alib.peak(chans) > 10 ** (ceiling_db / 20):
                chans = limiter(chans, ceiling_db, circular_pad=loop)
    return chans


def stereo(chans):
    return chans if len(chans) == 2 else [chans[0], alib.array.array("f", chans[0])]


def music(name, sources, how, kind="music"):
    def deco(fn):
        RECIPES[name] = dict(fn=fn, sources=sources, how=how, loop=(kind == "music"), kind=kind)
        return fn
    return deco


def msrc(key, fname):
    return stereo(alib.load(os.path.join(DL, SOURCES[key][3], fname)))


@music("menu", [("m_apple", "apple_cider.wav")],
       "Seamless loop cut from the full song: loop 17.990 s -> +105.600 s (4,656,960 samples = 44 bars @100 BPM, found by self-similarity; "
       "the song repeats the section, waveform correlation 0.91-0.98), 30 ms cross-fade of the repeat into the loop head. 18 s soft intro and the ending are dropped. "
       "Loudness-normalised to -16 LUFS, look-ahead limiter at -2 dBFS")
def _():
    return music_loop_from_repeat(msrc("m_apple", "apple_cider.wav"), 17.99, 4656960)


@music("hub", [("m_starfish", "starfish.wav")],
       "Authored as a loop by the composer ('loopable'); 240.000 s = 80 bars @80 BPM, no intro, wrap step checked; wrap-point micro-smoothing (3 ms), loudness-normalised to -16 LUFS, limiter at -2 dBFS")
def _():
    return smooth_wrap(msrc("m_starfish", "starfish.wav"))


@music("level", [("m_sunflower", "Sunflower-Valley-isaiah658.ogg")],
       "Seamless loop cut from the full song: loop 3.350 s -> +99.840 s (4,402,944 samples = 52 bars @125 BPM; the song repeats from there, waveform correlation 0.99), "
       "30 ms cross-fade of the repeat into the loop head; first bar and the final ~40 s/ending are dropped. -16 LUFS, limiter at -2 dBFS")
def _():
    return music_loop_from_repeat(msrc("m_sunflower", "Sunflower-Valley-isaiah658.ogg"), 3.35, 4402944)


@music("magic", [("m_synesthesia", "synesthesia.wav")],
       "The composer's loopable version, used whole (155.5 s); wrap-point micro-smoothing (3 ms), loudness-normalised to -16 LUFS, limiter at -2 dBFS. Plays during the magic-flower moment")
def _():
    return smooth_wrap(msrc("m_synesthesia", "synesthesia.wav"))


@music("boss", [("m_pursuit", "determined_pursuit_loop.wav")],
       "Authored as a 108.000 s loop (54 bars @120 BPM, no intro); wrap-point micro-smoothing, -16 LUFS, limiter at -2 dBFS")
def _():
    return smooth_wrap(msrc("m_pursuit", "determined_pursuit_loop.wav"))


def jingle_finish(chans, fade_ms=150):
    chans = [alib.array.array("f", c) for c in chans]
    pk = alib.peak(chans)
    th = 10 ** ((alib.db(pk) - 60) / 20)
    n = len(chans[0])
    a = 0
    while a < n and max(abs(c[a]) for c in chans) < th:
        a += 1
    b = n - 1
    while b > a and max(abs(c[b]) for c in chans) < th:
        b -= 1
    chans = [alib.fade(c[max(0, a - 10):b + 1], 2, fade_ms) for c in chans]
    return chans


@music("jingle_star", [("j_racing", "Race Finish Best/Race Finish Best (Jingle).ogg")],
       "Used as-is: trimmed leading/trailing silence, 150 ms end fade, loudness-normalised to -16 LUFS (limiter -2 dBFS)", kind="jingle")
def _():
    return jingle_finish(msrc("j_racing", "Race Finish Best/Race Finish Best (Jingle).ogg"))


@music("jingle_clear", [("j_cozy", "Cozy Puzzle Clear (Jingle).ogg")],
       "Used as-is: trimmed silence, 150 ms end fade, -16 LUFS (limiter -2 dBFS). Use for both level clear and boss defeated", kind="jingle")
def _():
    return jingle_finish(msrc("j_cozy", "Cozy Puzzle Clear (Jingle).ogg"))


@music("jingle_death", [("k_jingles", "Sax jingles/jingles_SAX07.ogg")],
       "Kenney jingles_SAX07 (descending F-E-Eb-D 'wah-wah' phrase), trimmed, 150 ms end fade, -16 LUFS", kind="jingle")
def _():
    return jingle_finish(msrc("k_jingles", "Sax jingles/jingles_SAX07.ogg"))


# --------------------------------------------------------------------------- output
def finish_sfx(sig, loop):
    if not loop:
        pk = alib.peak([sig])
        sig = alib.trim(sig, alib.db(pk) - 55, pad_ms=2)
        fo = min(30.0, max(8.0, len(sig) / SR * 1000 * 0.12))
        sig = alib.fade(sig, 2.0, fo)
    chans = alib.normalize([sig], -3.0)
    # loudness sanity so the set plays at similar perceived levels:
    # very quiet-bodied sounds are lifted (max +8 dB, peaks limited to -3 dBFS); very dense ones capped.
    if len(chans[0]) >= 0.4 * SR:
        L = alib.lufs(chans)
        if L < -22.0:
            g = min(8.0, -21.0 - L)
            chans = limiter([alib.gain(chans[0], 10 ** (g / 20))], -3.0, 2.0, 60.0, circular_pad=loop)
        elif L > -13.0:
            chans = [alib.gain(chans[0], 10 ** ((-13.0 - L) / 20))]
    return chans


def build(name):
    r = RECIPES[name]
    if r["kind"] == "sfx":
        chans = finish_sfx(r["fn"](), r["loop"])
        path = os.path.join(OUT_SFX, name + ".ogg")
    else:
        chans = loudness_match(r["fn"](), -16.0, -2.0, loop=r["loop"])
        fname = {"jingle_star": "jingle_star", "jingle_clear": "jingle_clear", "jingle_death": "jingle_death"}.get(name, name)
        path = os.path.join(OUT_MUS, fname + ".ogg")
    alib.save(path, chans, SR, quality=0.5)
    print("wrote", os.path.relpath(path, ROOT), "%.2fs" % (len(chans[0]) / SR), flush=True)


def write_credits():
    lines = ["# Audio credits - Kfitsa Gdola 3D", "",
             "All sources are **CC0 1.0 (public domain dedication)**; licence verified on each source page / pack License.txt. "
             "Attribution is not required but given here. Files are regenerated by `python3 -I tools/audio/prep_audio.py` "
             "from the archives in `_downloads/`.", "",
             "Common processing: SFX = mono, 44.1 kHz, trimmed silence (-55 dB re. peak), 2 ms fade-in / 8-30 ms fade-out "
             "(none on loops), peak-normalised to -3 dBFS; sounds >= 0.4 s whose loudness is below -22 LUFS are lifted "
             "(max +8 dB, look-ahead limited at -3 dBFS) and any above -13 LUFS are turned down to -13 LUFS, so the set "
             "plays at similar perceived levels; Ogg Vorbis q5 (libsndfile). Music = stereo, 44.1 kHz, integrated loudness "
             "-16 LUFS (BS.1770 gated), look-ahead limiter at -2 dBFS sample peak, Ogg Vorbis q5.", ""]
    for kind, title, folder in (("sfx", "Sound effects", "Assets/Resources/Audio/Sfx"), ("music", "Music loops", "Assets/Resources/Audio/Music"),
                                ("jingle", "Jingles", "Assets/Resources/Audio/Music")):
        lines += ["## %s (`%s/`)" % (title, folder), ""]
        for name, r in RECIPES.items():
            if r["kind"] != kind:
                continue
            if r["sources"]:
                used = {}
                for key, f in r["sources"]:
                    used.setdefault(key, []).append(os.path.basename(f))
                srcs = "; ".join("%s by %s, %s [%s]" % (SOURCES[k][0], SOURCES[k][1], SOURCES[k][2], ", ".join(fs))
                                 for k, fs in used.items())
            else:
                srcs = "original synthesis (no samples), by this project's tooling"
            lines.append("- `%s.ogg` -> %s - licence CC0 - processing: %s%s." % (
                name, srcs, r["how"], " (seamless loop)" if (r["loop"] and kind == "sfx" and "loop" not in r["how"]) else ""))
        lines.append("")
    lines += ["Synthesised sounds were generated from scratch by `tools/audio/prep_audio.py` (additive sine/triangle "
              "voices, chimes, filtered noise) and are released under CC0 as well.", ""]
    with open(CREDITS, "w", encoding="utf-8") as fh:
        fh.write("\n".join(lines))
    print("wrote", os.path.relpath(CREDITS, ROOT))


def main(argv):
    os.makedirs(OUT_SFX, exist_ok=True)
    os.makedirs(OUT_MUS, exist_ok=True)
    names = list(RECIPES)
    if argv:
        sel = []
        for a in argv:
            if a == "sfx":
                sel += [n for n in names if RECIPES[n]["kind"] == "sfx"]
            elif a == "music":
                sel += [n for n in names if RECIPES[n]["kind"] != "sfx"]
            elif a == "credits":
                pass
            elif a in RECIPES:
                sel.append(a)
            else:
                sys.exit("unknown output: " + a)
        names = sel
    for n in names:
        build(n)
    write_credits()


if __name__ == "__main__":
    main(sys.argv[1:])
