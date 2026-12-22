"""
Makes every sound file of the Goal Rush Arena content pack: three music tracks, the crowd (bed, chants, roar,
"ooh", applause), referee whistles and the short jingles. All of it is synthesised here, so it is original and
needs no licence.

Run with any Python that has numpy (Blender's own does):
  "C:/Program Files/Blender Foundation/Blender 5.2/5.2/python/bin/python.exe" Tools/content/make_audio.py Assets/_Project/Content/Audio

Optional second argument: a comma-separated list of names to make (e.g. "music_menu,roar").
"""
import os
import struct
import sys
import wave

import numpy as np

SR = 44100
rng = np.random.default_rng(7)


# ---------------------------------------------------------------- basics

def midi(n):
    return 440.0 * 2.0 ** ((n - 69) / 12.0)


def secs(n):
    return int(round(n * SR))


def env_adsr(n, a, d, s, r):
    """Attack/decay/sustain/release envelope over n samples (times in seconds)."""
    a_n, d_n, r_n = max(1, secs(a)), max(1, secs(d)), max(1, secs(r))
    e = np.full(n, s, dtype=np.float32)
    k = min(a_n, n)
    e[:k] = np.linspace(0, 1, k, endpoint=False)
    k2 = min(a_n + d_n, n)
    if k2 > a_n:
        e[a_n:k2] = np.linspace(1, s, k2 - a_n, endpoint=False)
    k3 = min(r_n, n)
    e[n - k3:] *= np.linspace(1, 0, k3)
    return e


def fft_filter(x, shape):
    """Filters x with a gain curve: shape(freqs) -> gains."""
    n = len(x)
    spec = np.fft.rfft(x)
    f = np.fft.rfftfreq(n, 1.0 / SR)
    return np.fft.irfft(spec * shape(f), n).astype(np.float32)


def lowpass(x, cutoff, order=2):
    return fft_filter(x, lambda f: 1.0 / np.sqrt(1.0 + (f / cutoff) ** (2 * order)))


def highpass(x, cutoff, order=2):
    return fft_filter(x, lambda f: 1.0 - 1.0 / np.sqrt(1.0 + (f / cutoff) ** (2 * order)))


def bandpass(x, lo, hi, order=2):
    return highpass(lowpass(x, hi, order), lo, order)


def formants(x, peaks, floor=0.02):
    """Vowel-like filter: peaks = [(freq, width, gain), ...]."""
    def shape(f):
        g = np.full_like(f, floor)
        for fc, bw, gain in peaks:
            g += gain * np.exp(-0.5 * ((f - fc) / bw) ** 2)
        return g
    return fft_filter(x, shape)


def saw(freq, n, phase=0.0, harmonics=None):
    """Band-limited saw. freq may be a number or an array (then a naive saw, low-passed by the caller)."""
    t = np.arange(n) / SR
    if np.isscalar(freq):
        top = int(min(harmonics or 60, (SR * 0.45) // max(freq, 1.0)))
        out = np.zeros(n, dtype=np.float32)
        for h in range(1, top + 1):
            out += (np.sin(2 * np.pi * freq * h * t + phase * h) / h).astype(np.float32)
        return out * 0.6
    ph = np.cumsum(freq) / SR + phase
    return (2.0 * (ph % 1.0) - 1.0).astype(np.float32)


def square(freq, n, harmonics=40):
    t = np.arange(n) / SR
    top = int(min(harmonics, (SR * 0.45) // max(freq, 1.0)))
    out = np.zeros(n, dtype=np.float32)
    for h in range(1, top + 1, 2):
        out += (np.sin(2 * np.pi * freq * h * t) / h).astype(np.float32)
    return out * 0.8


def sine(freq, n, phase=0.0):
    if np.isscalar(freq):
        return np.sin(2 * np.pi * freq * np.arange(n) / SR + phase).astype(np.float32)
    return np.sin(2 * np.pi * np.cumsum(freq) / SR + phase).astype(np.float32)


def noise(n):
    return rng.standard_normal(n).astype(np.float32)


def pan(mono, p):
    """Mono -> stereo at pan p (-1 left .. 1 right), equal power."""
    a = (p + 1.0) * 0.25 * np.pi
    return np.stack([mono * np.cos(a), mono * np.sin(a)], axis=1).astype(np.float32)


def mix(bus, x, at, gain=1.0):
    """Adds a mono or stereo clip into a stereo bus at a sample offset."""
    if at >= len(bus):
        return
    if x.ndim == 1:
        x = np.stack([x, x], axis=1)
    n = min(len(x), len(bus) - at)
    bus[at:at + n] += x[:n] * gain


def reverb(stereo, seconds=1.6, wet=0.22, bright=6000.0, pre=0.015):
    """Convolution reverb with a made-up room: two decaying noise tails, one per ear."""
    n = secs(seconds)
    t = np.arange(n) / SR
    out = np.zeros((len(stereo) + n, 2), dtype=np.float32)
    out[:len(stereo)] += stereo * (1.0 - wet * 0.5)
    size = 1
    while size < len(stereo) + n:
        size *= 2
    for ch in range(2):
        ir = noise(n) * np.exp(-t * (6.9 / seconds))
        ir = lowpass(ir, bright, 1)
        ir[:secs(pre)] = 0
        ir /= np.sqrt(np.sum(ir ** 2)) + 1e-9
        src = stereo[:, ch] * 0.6 + stereo[:, 1 - ch] * 0.4
        tail = np.fft.irfft(np.fft.rfft(src, size) * np.fft.rfft(ir, size), size)[:len(out)]
        out[:, ch] += tail.astype(np.float32) * wet
    return out


def finish(stereo, peak=0.89, drive=1.0):
    """Gentle saturation and normalising."""
    x = np.tanh(stereo * drive)
    m = np.max(np.abs(x)) + 1e-9
    return (x * (peak / m)).astype(np.float32)


def loopable(stereo, length, tail):
    """Folds whatever rings on after `length` samples back onto the start, so the loop point is seamless."""
    out = stereo[:length].copy()
    extra = stereo[length:length + tail]
    out[:len(extra)] += extra
    return out


def crossfade_loop(stereo, fade):
    """Makes a steady texture loop by blending its end into its start."""
    n = len(stereo) - fade
    a = np.linspace(0, 1, fade, dtype=np.float32)[:, None]
    out = stereo[:n].copy()
    out[:fade] = stereo[:fade] * np.sqrt(a) + stereo[n:n + fade] * np.sqrt(1 - a)
    return out


def save(folder, name, stereo):
    path = os.path.join(folder, name + ".wav")
    data = np.clip(stereo, -1, 1)
    pcm = (data * 32767.0).astype("<i2")
    with wave.open(path, "wb") as w:
        w.setnchannels(2 if pcm.ndim == 2 else 1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(pcm.tobytes())
    print("[MFR] wrote %s (%.1f s)" % (path, len(pcm) / SR), flush=True)


# ---------------------------------------------------------------- instruments

def kick_drum(punch=1.0):
    n = secs(0.42)
    t = np.arange(n) / SR
    f = 46.0 + 150.0 * np.exp(-t * 34.0)
    body = sine(f, n) * np.exp(-t * 9.0)
    click = highpass(noise(n), 2500) * np.exp(-t * 260.0) * 0.35
    return np.tanh((body * 1.5 + click) * punch).astype(np.float32)


def snare_drum():
    n = secs(0.3)
    t = np.arange(n) / SR
    body = sine(190.0 + 60.0 * np.exp(-t * 40.0), n) * np.exp(-t * 22.0) * 0.6
    rattle = bandpass(noise(n), 1200, 9000) * np.exp(-t * 16.0)
    return (body + rattle * 0.9).astype(np.float32)


def clap(spread=0.012, people=5):
    n = secs(0.28)
    out = np.zeros(n, dtype=np.float32)
    t = np.arange(n) / SR
    for i in range(people):
        d = int(rng.uniform(0, spread) * SR * (i + 1) / people * 2)
        burst = bandpass(noise(n), 900, 3800) * np.exp(-t * rng.uniform(55, 95))
        out[d:] += burst[:n - d]
    return out * 0.7


def hat(open_=False):
    n = secs(0.3 if open_ else 0.07)
    t = np.arange(n) / SR
    return (highpass(noise(n), 7000) * np.exp(-t * (11.0 if open_ else 70.0)) * 0.5).astype(np.float32)


def shaker():
    n = secs(0.09)
    t = np.arange(n) / SR
    e = np.sin(np.pi * np.clip(t / 0.09, 0, 1)) ** 2
    return (bandpass(noise(n), 4000, 11000) * e * 0.35).astype(np.float32)


def conga(pitch):
    n = secs(0.25)
    t = np.arange(n) / SR
    tone = sine(pitch * (1.0 + 0.25 * np.exp(-t * 60.0)), n) * np.exp(-t * 14.0)
    slap = bandpass(noise(n), 800, 3000) * np.exp(-t * 120.0) * 0.3
    return (tone * 0.8 + slap).astype(np.float32)


def crash():
    n = secs(2.2)
    t = np.arange(n) / SR
    return (highpass(noise(n), 4500) * np.exp(-t * 2.2) * 0.5).astype(np.float32)


def riser(seconds):
    n = secs(seconds)
    t = np.arange(n) / SR
    x = noise(n)
    out = np.zeros(n, dtype=np.float32)
    # A sweep made of a few band-passed layers fading in one after another.
    for i, (lo, hi) in enumerate([(300, 900), (900, 2500), (2500, 6000), (6000, 12000)]):
        g = np.clip((t / seconds - i * 0.2) / 0.4, 0, 1) ** 2
        out += bandpass(x, lo, hi) * g
    return out * (t / seconds) ** 2 * 0.4


def bass_note(freq, n, bright=1.0):
    raw = saw(freq, n) + sine(freq * 0.5, n) * 0.6
    dark = lowpass(raw, 260 * bright)
    open_ = lowpass(raw, 1500 * bright)
    t = np.arange(n) / SR
    k = np.exp(-t * 9.0)
    return ((open_ * k + dark * (1 - k)) * env_adsr(n, 0.004, 0.12, 0.75, 0.04)).astype(np.float32)


def pluck_note(freq, n, bright=1.0):
    raw = saw(freq, n) * 0.6 + square(freq * 2.0, n) * 0.25
    t = np.arange(n) / SR
    dark = lowpass(raw, 900 * bright)
    open_ = lowpass(raw, 5200 * bright)
    k = np.exp(-t * 18.0)
    return ((open_ * k + dark * (1 - k)) * np.exp(-t * 6.0) * env_adsr(n, 0.002, 0.05, 1.0, 0.02)).astype(np.float32)


def lead_note(freq, n, vibrato=5.5):
    t = np.arange(n) / SR
    depth = np.clip((t - 0.12) / 0.2, 0, 1) * 0.006
    f = freq * (1.0 + depth * np.sin(2 * np.pi * vibrato * t))
    raw = saw(f * 1.004, n) + saw(f * 0.996, n, 0.3) + sine(f, n) * 0.5
    return (lowpass(raw, 4200) * env_adsr(n, 0.012, 0.1, 0.8, 0.07) * 0.5).astype(np.float32)


def brass_note(freq, n):
    t = np.arange(n) / SR
    raw = saw(freq, n) + saw(freq * 1.006, n, 1.0) * 0.8 + saw(freq * 0.5, n) * 0.4
    dark = lowpass(raw, 700)
    open_ = lowpass(raw, 3600)
    k = np.clip(t / 0.05, 0, 1) * np.exp(-t * 3.5) * 0.9 + 0.1
    return ((open_ * k + dark * (1 - k)) * env_adsr(n, 0.015, 0.08, 0.85, 0.06) * 0.55).astype(np.float32)


def pad_chord(freqs, n):
    out = np.zeros((n, 2), dtype=np.float32)
    for f in freqs:
        for det, p in ((0.994, -0.6), (1.0, 0.0), (1.007, 0.6)):
            v = saw(f * det, n, rng.uniform(0, 6.28), harmonics=24)
            out += pan(v, p)
    mono_l = lowpass(out[:, 0], 2300)
    mono_r = lowpass(out[:, 1], 2300)
    e = env_adsr(n, 0.35, 0.3, 0.85, 0.45)
    return np.stack([mono_l * e, mono_r * e], axis=1).astype(np.float32) * 0.1


def bell_note(freq, n):
    t = np.arange(n) / SR
    out = sine(freq, n) * np.exp(-t * 5.0) + sine(freq * 2.76, n) * np.exp(-t * 9.0) * 0.35 + sine(freq * 5.4, n) * np.exp(-t * 14.0) * 0.15
    return (out * env_adsr(n, 0.002, 0.05, 1.0, 0.03) * 0.5).astype(np.float32)


# ---------------------------------------------------------------- music

SCALE_MAJOR = [0, 2, 4, 5, 7, 9, 11]


def degree(key, deg, octave=0):
    """A scale degree (0 = tonic of the major key) as a MIDI note."""
    o, d = divmod(deg, 7)
    return key + SCALE_MAJOR[d] + 12 * (o + octave)


def chord_notes(key, root_deg, octave=0):
    """Diatonic triad on a scale degree."""
    return [degree(key, root_deg + k, octave) for k in (0, 2, 4)]


def make_song(spec):
    bpm = spec["bpm"]
    key = spec["key"]
    beat = 60.0 / bpm
    step = beat / 4.0
    bar = beat * 4.0
    sections = spec["sections"]
    total_bars = sum(s["bars"] for s in sections)
    n_total = secs(total_bars * bar)
    tail = secs(3.0)
    drums = np.zeros((n_total + tail, 2), dtype=np.float32)
    music = np.zeros((n_total + tail, 2), dtype=np.float32)
    bassb = np.zeros((n_total + tail, 2), dtype=np.float32)
    duck = np.ones(n_total + tail, dtype=np.float32)

    kd, sd, cl, hh, oh, sh, cr = kick_drum(), snare_drum(), clap(), hat(), hat(True), shaker(), crash()
    congas = [conga(f) for f in (185.0, 247.0, 330.0)]
    swing = spec.get("swing", 0.0)

    def at(bar_i, st):
        sw = swing * step if st % 2 == 1 else 0.0
        return secs(bar_i * bar + st * step + sw)

    cache = {}

    def voice(kind, note_, steps_, bright=1.0):
        k = (kind, note_, steps_, bright)
        if k not in cache:
            n = secs(steps_ * step) + secs(0.08)
            f = midi(note_)
            cache[k] = {"bass": lambda: bass_note(f, n, bright), "pluck": lambda: pluck_note(f, max(n, secs(0.5)), bright),
                        "lead": lambda: lead_note(f, n), "brass": lambda: brass_note(f, n), "bell": lambda: bell_note(f, max(n, secs(0.9)))}[kind]()
        return cache[k]

    prog = spec["chords"]          # scale degrees, one per bar, repeating
    bar0 = 0
    for sec in sections:
        layers = sec["layers"]
        for b in range(sec["bars"]):
            g = bar0 + b
            root = prog[g % len(prog)]
            triad = chord_notes(key, root, 0)
            last = b == sec["bars"] - 1
            # Drums.
            if "kick" in layers:
                pattern = spec["kick"]
                for st in pattern:
                    mix(drums, kd, at(g, st), 0.95)
                    a = at(g, st)
                    e = secs(0.22)
                    duck[a:a + e] = np.minimum(duck[a:a + e], np.linspace(0.35, 1.0, e)[:len(duck[a:a + e])])
            if "snare" in layers:
                for st in spec.get("snare", [4, 12]):
                    mix(drums, sd, at(g, st), 0.6)
                    mix(drums, pan(cl, 0.15), at(g, st), 0.5)
                if last and sec.get("fill", True):
                    for st in (10, 13, 14, 15):
                        mix(drums, sd, at(g, st), 0.35 + 0.08 * (st - 10))
            if "clap" in layers:
                for st in (4, 12):
                    mix(drums, pan(cl, -0.1), at(g, st), 0.7)
            if "hats" in layers:
                for st in range(0, 16, 2):
                    mix(drums, pan(hh, 0.25), at(g, st), 0.5 if st % 4 else 0.32)
                for st in spec.get("openhat", [2, 6, 10, 14]):
                    mix(drums, pan(oh, 0.25), at(g, st), 0.32)
            if "hats16" in layers:
                for st in range(16):
                    mix(drums, pan(hh, -0.2), at(g, st), 0.2 + 0.18 * (st % 4 == 2))
            if "shaker" in layers:
                for st in range(16):
                    mix(drums, pan(sh, -0.35), at(g, st), 0.5 + 0.4 * (st % 4 == 0))
            if "congas" in layers:
                for st, which in spec.get("conga", [(2, 0), (5, 1), (7, 2), (10, 0), (13, 1), (14, 2)]):
                    mix(drums, pan(congas[which], 0.4 - 0.4 * which), at(g, st), 0.55)
            if b == 0 and sec.get("crash"):
                mix(drums, pan(cr, 0.0), at(g, 0), 0.6)
            if last and sec.get("riser"):
                r = riser(bar)
                mix(music, pan(r, 0.0), at(g, 0), 0.8)
            # Bass.
            if "bass" in layers:
                for st, ln, off in spec["bass"]:
                    note_ = degree(key, root, -2) + off
                    mix(bassb, voice("bass", note_, ln), at(g, st), 0.5)
            # Chords.
            if "pad" in layers and g % 1 == 0:
                mix(music, pad_chord([midi(n_) for n_ in chord_notes(key, root, -1)] + [midi(triad[0])], secs(bar) + secs(0.4)), at(g, 0), 0.9)
            if "stabs" in layers:
                for st in spec.get("stabs", [0, 3, 6, 10, 13]):
                    for i, n_ in enumerate(triad):
                        mix(music, pan(voice("brass", n_, 2), -0.3 + 0.3 * i), at(g, st), 0.3)
            if "arp" in layers:
                order = spec.get("arp", [0, 1, 2, 1, 0, 2, 1, 2])
                for i, st in enumerate(range(0, 16, 2)):
                    n_ = triad[order[i % len(order)]] + (12 if i % 4 == 3 else 0)
                    mix(music, pan(voice("pluck", n_, 2, sec.get("bright", 1.0)), 0.45 * (1 if i % 2 else -1)), at(g, st), 0.42)
            if "arp16" in layers:
                order = [0, 1, 2, 1, 2, 1, 0, 2, 0, 2, 1, 2, 0, 1, 2, 1]
                for st in range(16):
                    n_ = triad[order[st]] + 12
                    mix(music, pan(voice("pluck", n_, 1, 1.2), 0.55 * (1 if st % 2 else -1)), at(g, st), 0.26)
            # Melodies: written as (step, scale degree, length) per bar of an 8-bar phrase.
            for layer, kind, gain, octave in (("lead", "lead", 0.5, 1), ("bells", "bell", 0.4, 2), ("brasslead", "brass", 0.42, 1)):
                if layer in layers:
                    phrase = spec["melody" + sec.get("melody", "A")]
                    for st, deg, ln in phrase[b % len(phrase)]:
                        mix(music, pan(voice(kind, degree(key, deg, octave), ln), 0.08), at(g, st), gain)
        bar0 += sec["bars"]

    # Pump everything but the drums under the kick, then glue it together.
    music *= duck[:, None]
    bassb *= (0.5 + 0.5 * duck)[:, None]
    wet = reverb(music, 1.9, 0.26)[:n_total + tail]
    drum_room = reverb(drums, 0.5, 0.1, 9000)[:n_total + tail]
    full = wet + drum_room * 0.95 + bassb
    full = loopable(full, n_total, tail)
    return finish(full, 0.9, 1.25)


def phrase(rows):
    return [[tuple(x) for x in row] for row in rows]


SONGS = {
    # Menu theme: bright, bouncy, the tune you hum. C major, vi-IV-I-V.
    "music_menu": dict(
        bpm=118, key=60, chords=[5, 3, 0, 4], kick=[0, 6, 8, 14], snare=[4, 12],
        bass=[(0, 3, 0), (3, 2, 0), (6, 2, 12), (8, 3, 0), (11, 2, 7), (14, 2, 12)],
        melodyA=phrase([
            [(0, 9, 3), (3, 9, 2), (6, 8, 2), (8, 7, 4), (12, 5, 4)],
            [(0, 7, 3), (3, 7, 2), (6, 5, 2), (8, 7, 4), (12, 8, 4)],
            [(0, 9, 3), (3, 11, 3), (6, 9, 2), (8, 8, 4), (12, 7, 4)],
            [(0, 8, 6), (6, 6, 2), (8, 8, 4), (12, 4, 4)],
            [(0, 9, 3), (3, 9, 2), (6, 8, 2), (8, 7, 2), (10, 9, 2), (12, 12, 4)],
            [(0, 11, 3), (3, 10, 3), (6, 9, 2), (8, 7, 4), (12, 5, 4)],
            [(0, 11, 3), (3, 9, 3), (6, 7, 2), (8, 9, 4), (12, 11, 4)],
            [(0, 8, 8), (8, 6, 4), (12, 8, 2), (14, 9, 2)],
        ]),
        melodyB=phrase([
            [(0, 12, 2), (2, 11, 2), (4, 9, 4), (10, 9, 2), (12, 11, 4)],
            [(0, 10, 2), (2, 9, 2), (4, 7, 4), (10, 7, 2), (12, 9, 4)],
            [(0, 9, 2), (2, 7, 2), (4, 9, 2), (6, 11, 2), (8, 14, 6)],
            [(0, 13, 4), (4, 11, 4), (8, 8, 8)],
            [(0, 12, 2), (2, 11, 2), (4, 9, 4), (10, 9, 2), (12, 11, 4)],
            [(0, 10, 2), (2, 9, 2), (4, 7, 4), (10, 9, 2), (12, 10, 4)],
            [(0, 11, 3), (3, 12, 3), (6, 14, 2), (8, 16, 8)],
            [(0, 15, 4), (4, 13, 4), (8, 11, 4), (12, 8, 4)],
        ]),
        sections=[
            dict(bars=4, layers={"pad", "arp", "shaker"}, bright=0.6, fill=False, riser=True),
            dict(bars=8, layers={"kick", "snare", "hats", "bass", "arp", "pad"}, crash=True),
            dict(bars=8, layers={"kick", "snare", "hats", "bass", "arp", "pad", "lead"}, melody="A", crash=True),
            dict(bars=8, layers={"kick", "snare", "hats", "shaker", "bass", "arp16", "pad", "lead", "stabs"}, melody="B", crash=True),
            dict(bars=4, layers={"pad", "bells", "clap", "shaker"}, melody="A", riser=True, fill=False),
            dict(bars=8, layers={"kick", "snare", "hats", "shaker", "bass", "arp", "pad", "lead", "bells"}, melody="A", crash=True),
            dict(bars=8, layers={"kick", "snare", "hats", "hats16", "bass", "arp16", "pad", "brasslead", "stabs"}, melody="B", crash=True),
            dict(bars=4, layers={"kick", "hats", "bass", "arp", "pad"}, fill=True),
        ]),
    # Match-day anthem: four-on-the-floor, brass stabs, big chorus. D minor feel (F major, vi-IV-I-V from D).
    "music_stadium": dict(
        bpm=126, key=65, chords=[5, 3, 0, 4, 5, 3, 4, 4], kick=[0, 4, 8, 12], snare=[4, 12], openhat=[2, 6, 10, 14],
        bass=[(2, 2, 0), (6, 2, 0), (10, 2, 0), (14, 2, 12)], stabs=[0, 3, 6, 11, 14],
        melodyA=phrase([
            [(0, 5, 2), (2, 7, 2), (4, 9, 4), (8, 9, 2), (10, 8, 2), (12, 7, 4)],
            [(0, 7, 2), (2, 8, 2), (4, 10, 4), (8, 10, 2), (10, 9, 2), (12, 7, 4)],
            [(0, 9, 4), (4, 11, 4), (8, 9, 2), (10, 8, 2), (12, 7, 4)],
            [(0, 8, 6), (6, 8, 2), (8, 11, 8)],
            [(0, 5, 2), (2, 7, 2), (4, 9, 4), (8, 9, 2), (10, 11, 2), (12, 12, 4)],
            [(0, 12, 2), (2, 10, 2), (4, 10, 4), (8, 9, 2), (10, 7, 2), (12, 9, 4)],
            [(0, 8, 4), (4, 8, 2), (6, 9, 2), (8, 11, 4), (12, 13, 4)],
            [(0, 11, 12), (12, 8, 4)],
        ]),
        melodyB=phrase([
            [(0, 12, 6), (6, 11, 2), (8, 9, 8)],
            [(0, 10, 6), (6, 9, 2), (8, 7, 8)],
            [(0, 9, 4), (4, 11, 4), (8, 14, 8)],
            [(0, 13, 4), (4, 11, 4), (8, 11, 2), (10, 12, 2), (12, 13, 4)],
            [(0, 12, 6), (6, 11, 2), (8, 9, 8)],
            [(0, 10, 6), (6, 12, 2), (8, 14, 8)],
            [(0, 15, 4), (4, 13, 4), (8, 11, 4), (12, 13, 4)],
            [(0, 15, 8), (8, 13, 4), (12, 11, 4)],
        ]),
        sections=[
            dict(bars=4, layers={"kick", "pad", "hats16"}, fill=True, riser=True),
            dict(bars=8, layers={"kick", "snare", "hats", "bass", "pad", "stabs"}, crash=True),
            dict(bars=8, layers={"kick", "snare", "hats", "bass", "pad", "arp", "brasslead"}, melody="A", crash=True),
            dict(bars=8, layers={"kick", "snare", "hats", "hats16", "bass", "pad", "stabs", "lead", "arp16"}, melody="B", crash=True),
            dict(bars=8, layers={"pad", "clap", "bells", "arp"}, melody="A", bright=0.7, riser=True, fill=False),
            dict(bars=8, layers={"kick", "snare", "hats", "hats16", "bass", "pad", "stabs", "lead", "arp16"}, melody="B", crash=True),
            dict(bars=8, layers={"kick", "snare", "hats", "bass", "pad", "arp", "brasslead", "bells"}, melody="A", crash=True),
            dict(bars=4, layers={"kick", "hats", "bass", "pad", "stabs"}, fill=True),
        ]),
    # Street football: laid-back groove with hand percussion and bells. G major, I-vi-IV-V.
    "music_street": dict(
        bpm=102, key=55, chords=[0, 5, 3, 4], kick=[0, 7, 10], snare=[4, 12], swing=0.3, openhat=[6, 14],
        bass=[(0, 2, 0), (3, 1, 0), (4, 2, 7), (7, 2, 0), (10, 2, 12), (13, 2, 7)], arp=[0, 2, 1, 2, 0, 1, 2, 1],
        stabs=[2, 7, 10], conga=[(2, 0), (3, 0), (6, 1), (9, 2), (11, 1), (14, 0), (15, 2)],
        melodyA=phrase([
            [(0, 4, 2), (3, 7, 2), (6, 9, 2), (8, 7, 4), (14, 9, 2)],
            [(0, 9, 2), (3, 7, 2), (6, 5, 2), (8, 7, 6)],
            [(0, 8, 2), (3, 10, 2), (6, 12, 2), (8, 10, 4), (14, 8, 2)],
            [(0, 8, 4), (4, 6, 2), (6, 8, 2), (8, 11, 8)],
            [(0, 4, 2), (3, 7, 2), (6, 9, 2), (8, 11, 4), (14, 12, 2)],
            [(0, 12, 2), (3, 9, 2), (6, 7, 2), (8, 9, 6)],
            [(0, 10, 2), (3, 12, 2), (6, 14, 2), (8, 12, 2), (10, 10, 2), (12, 8, 4)],
            [(0, 8, 6), (6, 6, 2), (8, 4, 8)],
        ]),
        melodyB=phrase([
            [(0, 11, 3), (3, 9, 3), (6, 7, 2), (10, 9, 2), (12, 11, 4)],
            [(0, 12, 3), (3, 9, 3), (6, 7, 2), (10, 5, 2), (12, 7, 4)],
            [(0, 10, 3), (3, 8, 3), (6, 7, 2), (10, 8, 2), (12, 10, 4)],
            [(0, 11, 4), (4, 13, 4), (8, 15, 8)],
            [(0, 14, 3), (3, 11, 3), (6, 9, 2), (10, 11, 2), (12, 14, 4)],
            [(0, 12, 3), (3, 9, 3), (6, 7, 2), (10, 9, 2), (12, 12, 4)],
            [(0, 12, 2), (2, 10, 2), (4, 8, 2), (6, 10, 2), (8, 12, 2), (10, 14, 2), (12, 15, 4)],
            [(0, 15, 8), (8, 13, 4), (12, 11, 4)],
        ]),
        sections=[
            dict(bars=4, layers={"shaker", "congas", "arp"}, bright=0.7, fill=False),
            dict(bars=8, layers={"kick", "snare", "shaker", "congas", "bass", "arp"}, crash=True),
            dict(bars=8, layers={"kick", "snare", "shaker", "congas", "bass", "arp", "pad", "bells"}, melody="A"),
            dict(bars=8, layers={"kick", "snare", "hats", "shaker", "congas", "bass", "pad", "stabs", "lead"}, melody="B", crash=True),
            dict(bars=4, layers={"congas", "shaker", "pad", "bells"}, melody="A", fill=False, riser=True),
            dict(bars=8, layers={"kick", "snare", "hats", "shaker", "congas", "bass", "arp", "pad", "lead"}, melody="A", crash=True),
            dict(bars=8, layers={"kick", "snare", "hats", "shaker", "congas", "bass", "arp16", "pad", "stabs", "brasslead"}, melody="B", crash=True),
            dict(bars=4, layers={"kick", "shaker", "congas", "bass", "arp"}, fill=True),
        ]),
}


# ---------------------------------------------------------------- crowd

VOWELS = {
    "o": [(500, 110, 1.0), (880, 130, 0.6), (2550, 300, 0.2)],
    "a": [(760, 130, 1.0), (1250, 160, 0.7), (2700, 320, 0.25)],
    "e": [(520, 110, 1.0), (1850, 200, 0.55), (2600, 300, 0.25)],
    "u": [(350, 90, 1.0), (800, 120, 0.45), (2300, 300, 0.12)],
}


def crowd_noise(n, level=1.0):
    """The wash of a full stadium: noise shaped like thousands of voices at once."""
    out = np.zeros((n, 2), dtype=np.float32)
    for ch in range(2):
        x = noise(n)
        x = formants(x, [(450, 260, 1.0), (1050, 420, 0.75), (2300, 700, 0.3), (4200, 1200, 0.08)], 0.004)
        out[:, ch] = x
    mid = (out[:, 0] + out[:, 1]) * 0.5
    out[:, 0] = out[:, 0] * 0.7 + mid * 0.3
    out[:, 1] = out[:, 1] * 0.7 + mid * 0.3
    return out / (np.max(np.abs(out)) + 1e-9) * level


def slow_lfo(n, rate=0.25, depth=0.3):
    """A slowly wandering gain, like a crowd's swell."""
    k = max(4, int(n / SR * rate) + 4)
    pts = rng.uniform(1.0 - depth, 1.0, k)
    x = np.linspace(0, k - 1, n)
    return np.interp(x, np.arange(k), pts).astype(np.float32)


def shout(seconds, f0, glide=0.0, vowel="a", breath=0.25):
    """One person shouting: a buzzy voice through a vowel filter."""
    n = secs(seconds)
    t = np.arange(n) / SR
    f = f0 * (1.0 + glide * t / seconds) * (1.0 + 0.012 * np.sin(2 * np.pi * rng.uniform(4.5, 6.5) * t + rng.uniform(0, 6.28)))
    src = saw(f, n, rng.uniform(0, 1)) + noise(n) * breath
    v = formants(src, VOWELS[vowel], 0.01)
    e = np.sin(np.pi * np.clip(t / seconds, 0, 1)) ** 0.6
    return (v / (np.max(np.abs(v)) + 1e-9) * e).astype(np.float32)


def choir(seconds, note_hz, vowel="o", people=36, glide=0.0, spread=0.03, attack=0.06, release=0.12):
    """Many voices on one note, each slightly off in pitch and timing: a terrace singing."""
    n = secs(seconds)
    out = np.zeros((n, 2), dtype=np.float32)
    t = np.arange(n) / SR
    for i in range(people):
        octave = rng.choice([0.5, 1.0, 1.0, 1.0, 2.0], p=[0.25, 0.25, 0.25, 0.15, 0.1])
        f0 = note_hz * octave * 2.0 ** (rng.normal(0, 0.22) / 12.0)
        f = f0 * (1.0 + glide * t / seconds) * (1.0 + 0.015 * np.sin(2 * np.pi * rng.uniform(4, 7) * t + rng.uniform(0, 6.28)))
        src = saw(f, n, rng.uniform(0, 1)) + noise(n) * 0.2
        d = int(abs(rng.normal(0, spread)) * SR)
        v = np.zeros(n, dtype=np.float32)
        v[d:] = src[:n - d]
        out += pan(v, rng.uniform(-0.9, 0.9)) * rng.uniform(0.5, 1.0)
    for ch in range(2):
        out[:, ch] = formants(out[:, ch], VOWELS[vowel], 0.012)
    e = env_adsr(n, attack, 0.05, 0.9, release)
    out *= e[:, None]
    return out / (np.max(np.abs(out)) + 1e-9)


def crowd_claps(people=40, spread=0.03):
    """One clap by a whole stand: lots of single claps a few hundredths of a second apart."""
    n = secs(0.4)
    out = np.zeros((n, 2), dtype=np.float32)
    t = np.arange(n) / SR
    for i in range(people):
        d = int(abs(rng.normal(0, spread)) * SR)
        lo = rng.uniform(700, 1300)
        burst = bandpass(noise(secs(0.08)), lo, lo * rng.uniform(2.5, 4.0)) * np.exp(-np.arange(secs(0.08)) / SR * rng.uniform(60, 130))
        mix(out, pan(burst.astype(np.float32), rng.uniform(-1, 1)), d, rng.uniform(0.4, 1.0))
    return out / (np.max(np.abs(out)) + 1e-9)


def bass_drum_hit():
    n = secs(0.5)
    t = np.arange(n) / SR
    return (sine(58.0 + 40.0 * np.exp(-t * 30.0), n) * np.exp(-t * 7.0) + lowpass(noise(n), 400) * np.exp(-t * 40.0) * 0.5).astype(np.float32)


def make_crowd_bed(seconds=48.0):
    """A full ground murmuring: the wash, single shouts, far-off claps, a horn and a drum now and then."""
    fade = secs(3.0)
    n = secs(seconds) + fade
    bed = crowd_noise(n) * slow_lfo(n, 0.35, 0.35)[:, None] * 0.55
    low = np.stack([lowpass(noise(n), 220), lowpass(noise(n), 220)], axis=1) * 0.5
    bed += low * slow_lfo(n, 0.2, 0.4)[:, None]
    # Individual voices poking out of the wash.
    for i in range(int(seconds * 5)):
        v = shout(rng.uniform(0.25, 1.1), rng.uniform(120, 330), rng.uniform(-0.25, 0.3), rng.choice(list("aeou")))
        mix(bed, pan(lowpass(v, 3000), rng.uniform(-1, 1)), rng.integers(0, n - secs(1.2)), rng.uniform(0.02, 0.09))
    # Whistles from the stands.
    for i in range(int(seconds / 3.5)):
        ln = rng.uniform(0.25, 0.7)
        m = secs(ln)
        tt = np.arange(m) / SR
        f = rng.uniform(1700, 2900) * (1.0 + rng.uniform(-0.15, 0.25) * tt / ln)
        w = sine(f, m) * np.sin(np.pi * tt / ln) ** 2
        mix(bed, pan(w.astype(np.float32), rng.uniform(-1, 1)), rng.integers(0, n - m), rng.uniform(0.012, 0.035))
    # A supporters' drum and a few rounds of clapping in the distance.
    hit = bass_drum_hit()
    cp = crowd_claps(24, 0.04)
    for start in np.arange(6.0, seconds - 6.0, 13.0):
        base = start + rng.uniform(-1.5, 1.5)
        for k, off in enumerate([0.0, 0.5, 1.0, 1.25, 1.5, 2.5, 3.0, 3.5, 3.75, 4.0]):
            mix(bed, pan(hit, -0.5), secs(base + off), 0.16)
            mix(bed, cp, secs(base + off), 0.07)
    # A horn, far away.
    for i in range(3):
        ln = rng.uniform(0.8, 1.6)
        m = secs(ln)
        h = lowpass(saw(rng.choice([233.0, 246.9, 220.0]), m), 900) * env_adsr(m, 0.08, 0.1, 0.9, 0.2)
        mix(bed, pan(h.astype(np.float32), rng.uniform(-0.8, 0.8)), rng.integers(0, n - m), 0.035)
    bed = reverb(bed, 1.4, 0.3, 4000)[:n]
    return finish(crossfade_loop(bed, fade), 0.7, 1.1)


def make_chant(pattern, bpm, root, vowel_cycle="oaoa", claps=None, rounds=2):
    """
    A terrace chant: pattern = [(beat, length_beats, semitones_from_root), ...] sung by the choir, with optional
    hand claps and the supporters' drum on the beats.
    """
    beat = 60.0 / bpm
    length_beats = max(b + ln for b, ln, _ in pattern)
    length_beats = int(np.ceil(length_beats / 4.0) * 4)
    n = secs(length_beats * beat * rounds) + secs(2.5)
    out = np.zeros((n, 2), dtype=np.float32)
    hit = bass_drum_hit()
    cp = crowd_claps(48, 0.028)
    for r in range(rounds):
        base = r * length_beats * beat
        for i, (b, ln, semi) in enumerate(pattern):
            v = choir(ln * beat * 0.94, root * 2.0 ** (semi / 12.0), vowel_cycle[i % len(vowel_cycle)], people=30)
            mix(out, v, secs(base + b * beat), 0.8)
        for b in (claps or []):
            mix(out, cp, secs(base + b * beat), 0.45)
        for b in range(0, length_beats, 2):
            mix(out, pan(hit, -0.3), secs(base + b * beat), 0.5)
    wash = crowd_noise(n) * 0.16 * slow_lfo(n, 0.5, 0.3)[:, None]
    out += wash
    out = reverb(out, 1.6, 0.34, 3800)[:n]
    fade = secs(1.2)
    out[:secs(0.3)] *= np.linspace(0, 1, secs(0.3))[:, None]
    out[-fade:] *= np.linspace(1, 0, fade)[:, None]
    return finish(out, 0.8, 1.2)


def make_clap_chant(bpm=112, rounds=4):
    """Clap, clap, clap-clap-clap — and a shout on the gap."""
    beat = 60.0 / bpm
    n = secs(rounds * 4 * beat) + secs(2.0)
    out = np.zeros((n, 2), dtype=np.float32)
    cp = crowd_claps(60, 0.03)
    hit = bass_drum_hit()
    for r in range(rounds):
        base = r * 4 * beat
        for b in (0.0, 1.0, 2.0, 2.5, 3.0):
            mix(out, cp, secs(base + b * beat), 0.8)
            mix(out, pan(hit, 0.2), secs(base + b * beat), 0.35)
        mix(out, choir(beat * 0.45, 196.0, "e", people=26, attack=0.02, release=0.08), secs(base + 3.5 * beat), 0.6)
    out += crowd_noise(n) * 0.14
    out = reverb(out, 1.4, 0.3, 4200)[:n]
    fade = secs(1.0)
    out[-fade:] *= np.linspace(1, 0, fade)[:, None]
    return finish(out, 0.8, 1.2)


def make_roar(seconds=7.0):
    """A goal: the ground erupts, then settles into applause."""
    n = secs(seconds)
    t = np.arange(n) / SR
    swell = np.clip(t / 0.18, 0, 1) * (0.35 + 0.65 * np.exp(-np.maximum(0, t - 1.2) * 0.75))
    wash = crowd_noise(n) * swell[:, None]
    bright = np.stack([bandpass(noise(n), 1500, 6000), bandpass(noise(n), 1500, 6000)], axis=1) * (swell ** 2)[:, None] * 0.5
    out = wash * 1.1 + bright
    for i in range(70):
        st = abs(rng.normal(0.05, 0.25))
        v = shout(rng.uniform(0.6, 1.8), rng.uniform(150, 380), rng.uniform(0.05, 0.5), rng.choice(list("aae")))
        mix(out, pan(v, rng.uniform(-1, 1)), secs(st), rng.uniform(0.03, 0.09))
    yeah = choir(1.6, 220.0, "a", people=40, glide=0.12, spread=0.08, attack=0.12, release=0.5)
    mix(out, yeah, secs(0.05), 0.45)
    cp = crowd_claps(30, 0.05)
    for i in range(int((seconds - 1.5) * 9)):
        mix(out, cp, secs(1.3 + i / 9.0 + rng.uniform(-0.04, 0.04)), 0.1 * np.exp(-i / 40.0))
    out = reverb(out, 1.6, 0.3, 5000)[:n]
    fade = secs(1.5)
    out[-fade:] *= np.linspace(1, 0, fade)[:, None] ** 1.5
    return finish(out, 0.92, 1.4)


def make_ooh(seconds=2.4):
    """A near miss: thousands of people going "ooooh"."""
    n = secs(seconds)
    v = choir(seconds, 196.0, "u", people=46, glide=-0.3, spread=0.09, attack=0.1, release=0.9)
    t = np.arange(n) / SR
    wash = crowd_noise(n) * (np.clip(t / 0.1, 0, 1) * np.exp(-t * 1.2))[:, None] * 0.5
    out = reverb(v * 0.8 + wash, 1.5, 0.35, 3500)[:n]
    fade = secs(0.8)
    out[-fade:] *= np.linspace(1, 0, fade)[:, None]
    return finish(out, 0.75, 1.1)


def make_applause(seconds=5.0):
    n = secs(seconds)
    out = np.zeros((n, 2), dtype=np.float32)
    t = np.arange(n) / SR
    cp = [crowd_claps(8, 0.02) for _ in range(6)]
    count = int(seconds * 110)
    for i in range(count):
        at_ = rng.uniform(0, seconds - 0.4)
        g = np.clip(at_ / 0.4, 0, 1) * np.exp(-max(0, at_ - 1.5) * 0.6)
        mix(out, cp[i % len(cp)], secs(at_), 0.25 * g * rng.uniform(0.5, 1.0))
    out += crowd_noise(n) * (0.2 * np.clip(t / 0.3, 0, 1) * np.exp(-t * 0.5))[:, None]
    for i in range(10):
        v = shout(rng.uniform(0.3, 0.8), rng.uniform(160, 320), rng.uniform(0, 0.3), "a")
        mix(out, pan(v, rng.uniform(-1, 1)), secs(rng.uniform(0, 2.5)), 0.05)
    out = reverb(out, 1.3, 0.28, 5000)[:n]
    fade = secs(1.2)
    out[-fade:] *= np.linspace(1, 0, fade)[:, None]
    return finish(out, 0.8, 1.2)


def make_whistle(blasts):
    """A referee's pea whistle: blasts = [(start, length), ...]."""
    n = secs(blasts[-1][0] + blasts[-1][1] + 0.5)
    mono = np.zeros(n, dtype=np.float32)
    for start, ln in blasts:
        m = secs(ln)
        t = np.arange(m) / SR
        trill = 1.0 + 0.5 * np.sin(2 * np.pi * 34.0 * t + 0.4 * np.sin(2 * np.pi * 5 * t))
        f = 2850.0 + 90.0 * np.sin(2 * np.pi * 34.0 * t)
        tone = sine(f, m) * 0.7 + sine(f * 1.07, m) * 0.35 + sine(f * 2.0, m) * 0.12
        breath = bandpass(noise(m), 2000, 9000) * 0.25
        e = np.clip(t / 0.012, 0, 1) * np.clip((ln - t) / 0.05, 0, 1)
        mono[secs(start):secs(start) + m] += ((tone * trill * 0.6 + breath) * e).astype(np.float32)
    out = reverb(pan(mono, 0.0), 1.2, 0.3, 7000)[:n]
    return finish(out, 0.7, 1.0)


def make_jingle(notes, bpm, kind="brass", tail=1.6, key=60, with_drums=True):
    """A short fanfare: notes = [(beat, length_beats, [scale degrees])]."""
    beat = 60.0 / bpm
    total = max(b + ln for b, ln, _ in notes)
    n = secs(total * beat + tail)
    bus = np.zeros((n, 2), dtype=np.float32)
    drum = np.zeros((n, 2), dtype=np.float32)
    make = {"brass": brass_note, "bell": bell_note, "lead": lead_note, "pluck": pluck_note}[kind]
    for b, ln, degs in notes:
        for i, d in enumerate(degs):
            m = secs(ln * beat) + secs(0.1)
            mix(bus, pan(make(midi(degree(key, d, 0)), max(m, secs(0.3))), -0.3 + 0.3 * i), secs(b * beat), 0.5)
            if i == 0:
                mix(bus, pan(bass_note(midi(degree(key, d, -2)), m), 0.0), secs(b * beat), 0.35)
        if with_drums:
            mix(drum, kick_drum(), secs(b * beat), 0.6)
    if with_drums:
        mix(drum, crash(), secs(notes[-1][0] * beat), 0.5)
    out = reverb(bus, 1.8, 0.3)[:n] + drum
    fade = secs(0.6)
    out[-fade:] *= np.linspace(1, 0, fade)[:, None]
    return finish(out, 0.85, 1.2)


def make_kick_sound(power):
    """Boot on ball."""
    n = secs(0.3)
    t = np.arange(n) / SR
    thump = sine(70.0 + 130.0 * np.exp(-t * 55.0), n) * np.exp(-t * (26.0 - 8.0 * power))
    slap = bandpass(noise(n), 500, 4500 + 2500 * power) * np.exp(-t * 110.0) * (0.5 + 0.5 * power)
    air = sine(260.0, n) * np.exp(-t * 60.0) * 0.25
    out = reverb(pan((thump * 1.2 + slap + air).astype(np.float32), 0.0), 0.5, 0.12, 6000)[:n + secs(0.3)]
    return finish(out, 0.9, 1.5)


def make_net():
    n = secs(0.9)
    t = np.arange(n) / SR
    swish = bandpass(noise(n), 1500, 9000) * np.sin(np.pi * np.clip(t / 0.5, 0, 1)) ** 2 * np.exp(-t * 3.0)
    rattle = sine(310.0, n) * np.exp(-t * 16.0) * 0.2 * (1 + np.sin(2 * np.pi * 23 * t))
    out = reverb(pan((swish + rattle).astype(np.float32), 0.0), 0.8, 0.2)[:n]
    return finish(out, 0.75, 1.1)


def make_post():
    n = secs(1.2)
    t = np.arange(n) / SR
    out = np.zeros(n, dtype=np.float32)
    for k, f in enumerate([412.0, 987.0, 1630.0, 2390.0, 3275.0, 4410.0]):
        out += sine(f, n) * np.exp(-t * (4.0 + k * 2.5)) / (k + 1)
    out += bandpass(noise(n), 1000, 7000) * np.exp(-t * 180.0) * 0.6
    return finish(reverb(pan(out, 0.0), 1.0, 0.25)[:n], 0.85, 1.2)


def build(name):
    if name in SONGS:
        return make_song(SONGS[name])
    if name == "crowd_bed":
        return make_crowd_bed()
    if name == "chant_1":
        # "Ohh, oh-oh-oh, ohhh" rising and falling.
        return make_chant([(0, 2, 0), (2, 1, 0), (3, 1, 2), (4, 2, 4), (6, 2, 2), (8, 2, 0), (10, 1, 0), (11, 1, 2), (12, 3, -3)], 96, 146.8, "oooo", claps=[14, 15, 15.5])
    if name == "chant_2":
        # Two long notes and a quick answer.
        return make_chant([(0, 1.5, 5), (1.5, 1.5, 5), (3, 1, 3), (4, 1.5, 0), (5.5, 1.5, 0), (7, 1, 3), (8, 1, 5), (9, 1, 7), (10, 2, 5), (12, 3, 0)], 104, 130.8, "aoao", claps=[3.5, 7.5, 15, 15.5])
    if name == "chant_3":
        # Call and response on two notes with a clap pattern.
        return make_chant([(0, 1, 0), (1, 1, 0), (2, 2, 3), (4, 1, 0), (5, 1, 0), (6, 2, 5), (8, 1, 7), (9, 1, 5), (10, 1, 3), (11, 1, 5), (12, 3, 0)], 112, 164.8, "eaea", claps=[3, 3.5, 7, 7.5, 15])
    if name == "chant_claps":
        return make_clap_chant()
    if name == "roar":
        return make_roar()
    if name == "roar_big":
        return make_roar(9.0)
    if name == "ooh":
        return make_ooh()
    if name == "applause":
        return make_applause()
    if name == "whistle":
        return make_whistle([(0.0, 0.42)])
    if name == "whistle_full_time":
        return make_whistle([(0.0, 0.5), (0.65, 0.5), (1.3, 1.1)])
    if name == "whistle_half":
        return make_whistle([(0.0, 0.3), (0.42, 0.7)])
    if name == "jingle_goal":
        return make_jingle([(0, 0.5, [4, 7, 9]), (0.5, 0.5, [4, 7, 9]), (1, 0.5, [5, 7, 10]), (1.5, 2.5, [7, 9, 11])], 132, "brass", key=60)
    if name == "jingle_win":
        return make_jingle([(0, 0.75, [0, 2, 4]), (0.75, 0.25, [0, 2, 4]), (1, 1, [3, 5, 7]), (2, 1, [4, 6, 8]), (3, 0.5, [4, 6, 8]), (3.5, 0.5, [5, 7, 9]), (4, 3, [7, 9, 11])], 120, "brass", 2.2, key=60)
    if name == "jingle_lose":
        return make_jingle([(0, 1, [5, 7, 9]), (1, 1, [4, 6, 8]), (2, 1, [3, 5, 7]), (3, 3, [1, 3, 5])], 84, "bell", 2.0, key=57, with_drums=False)
    if name == "jingle_draw":
        return make_jingle([(0, 1, [0, 2, 4]), (1, 1, [3, 5, 7]), (2, 2.5, [0, 4, 7])], 100, "bell", 1.8, key=60, with_drums=False)
    if name == "jingle_kickoff":
        return make_jingle([(0, 0.5, [0, 4]), (0.5, 0.5, [2, 5]), (1, 1.5, [4, 7, 9])], 140, "brass", 1.2, key=62)
    if name == "jingle_reward":
        return make_jingle([(0, 0.25, [7]), (0.25, 0.25, [9]), (0.5, 0.25, [11]), (0.75, 1.2, [14, 16])], 150, "bell", 1.4, key=60, with_drums=False)
    if name == "kick_soft":
        return make_kick_sound(0.2)
    if name == "kick_hard":
        return make_kick_sound(1.0)
    if name == "net":
        return make_net()
    if name == "post":
        return make_post()
    raise KeyError(name)


ALL = ["music_menu", "music_stadium", "music_street", "crowd_bed", "chant_1", "chant_2", "chant_3", "chant_claps",
       "roar", "roar_big", "ooh", "applause", "whistle", "whistle_half", "whistle_full_time", "jingle_goal",
       "jingle_win", "jingle_lose", "jingle_draw", "jingle_kickoff", "jingle_reward", "kick_soft", "kick_hard",
       "net", "post"]


def main():
    out = sys.argv[1] if len(sys.argv) > 1 else "."
    names = sys.argv[2].split(",") if len(sys.argv) > 2 else ALL
    os.makedirs(out, exist_ok=True)
    for i, name in enumerate(names):
        global rng
        rng = np.random.default_rng(1000 + ALL.index(name) * 17)
        save(out, name, build(name))


main()
