"""
Paints the textures of the Goal Rush Arena content pack: the pitch, the evening sky, the far crowd, concrete,
the grass around the pitch and the match ball. Everything is drawn by this script (original, no licence needed).

Run with any Python that has numpy (Blender's own does):
  "C:/Program Files/Blender Foundation/Blender 5.2/5.2/python/bin/python.exe" Tools/content/make_textures.py Assets/_Project/Content/Textures

Optional second argument: a comma-separated list of names (pitch,sky,crowd,concrete,apron,ball).
"""
import os
import struct
import sys
import zlib

import numpy as np

rng = np.random.default_rng(11)


def save_png(path, img):
    """img: float array (h, w, 3 or 4) in 0..1."""
    a = (np.clip(img, 0, 1) * 255.0 + 0.5).astype(np.uint8)
    h, w, c = a.shape
    raw = np.empty((h, 1 + w * c), dtype=np.uint8)
    raw[:, 0] = 0
    raw[:, 1:] = a.reshape(h, w * c)

    def chunk(tag, data):
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF)

    with open(path, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n")
        f.write(chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 2 if c == 3 else 6, 0, 0, 0)))
        f.write(chunk(b"IDAT", zlib.compress(raw.tobytes(), 6)))
        f.write(chunk(b"IEND", b""))
    print("[MFR] wrote %s (%dx%d, %.1f MB)" % (path, w, h, os.path.getsize(path) / 1048576.0), flush=True)


def fractal(h, w, power=1.6, seed=0, stretch=(1.0, 1.0)):
    """Tileable fractal noise in 0..1: white noise with its spectrum tilted toward the low frequencies."""
    r = np.random.default_rng(seed)
    spec = np.fft.rfft2(r.standard_normal((h, w)).astype(np.float32))
    fy = np.fft.fftfreq(h)[:, None] * h * stretch[0]
    fx = np.fft.rfftfreq(w)[None, :] * w * stretch[1]
    f = np.sqrt(fx * fx + fy * fy)
    f[0, 0] = 1.0
    spec = spec / f ** power
    spec[0, 0] = 0
    out = np.fft.irfft2(spec, (h, w)).astype(np.float32)
    lo, hi = np.percentile(out, 0.5), np.percentile(out, 99.5)
    return np.clip((out - lo) / (hi - lo), 0, 1)


def smoothstep(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def lerp(a, b, t):
    return a + (b - a) * t


def rgb(*c):
    return np.array(c, dtype=np.float32)


# ---------------------------------------------------------------- pitch

def pitch(w=4096, h=2048, stripes=12):
    x = (np.arange(w, dtype=np.float32) + 0.5) / w
    y = (np.arange(h, dtype=np.float32) + 0.5) / h
    X, Y = np.meshgrid(x, y)
    light, dark = rgb(0.262, 0.565, 0.205), rgb(0.205, 0.468, 0.165)
    # Mown stripes across the length, soft-edged, with fainter bands the other way.
    s = np.sin(X * stripes * np.pi)
    stripe = smoothstep(-0.05, 0.05, s)
    cross = smoothstep(-0.08, 0.08, np.sin(Y * 8 * np.pi)) * 0.5 + 0.25
    tone = stripe * 0.82 + cross * 0.18
    img = lerp(dark[None, None, :], light[None, None, :], tone[:, :, None])
    # Patches of thicker and thinner turf, and blades: fine noise drawn out along the mowing direction.
    patches = fractal(h, w, 1.9, 1) - 0.5
    blades_a = fractal(h, w, 0.35, 2, (0.35, 1.0)) - 0.5   # stretched along Y
    blades_b = fractal(h, w, 0.35, 3, (1.0, 0.35)) - 0.5   # stretched along X
    blades = np.where(stripe > 0.5, blades_a, blades_b)
    fine = fractal(h, w, 0.05, 4) - 0.5
    v = patches * 0.16 + blades * 0.2 + fine * 0.08
    img[:, :, 0] += v * 0.75
    img[:, :, 1] += v * 1.15
    img[:, :, 2] += v * 0.55
    # A warmer, drier tinge here and there.
    dry = smoothstep(0.62, 0.9, fractal(h, w, 2.2, 5)) * 0.1
    img[:, :, 0] += dry * 0.5
    img[:, :, 2] -= dry * 0.25
    # Wear where the game is played hardest: both goal mouths and the centre.
    for cx, cy, rx, ry, amt in ((0.035, 0.5, 0.05, 0.11, 0.16), (0.965, 0.5, 0.05, 0.11, 0.16), (0.5, 0.5, 0.035, 0.06, 0.07)):
        d = np.sqrt(((X - cx) / rx) ** 2 + ((Y - cy) / ry) ** 2)
        wear = (1 - smoothstep(0.2, 1.0, d)) * amt * (0.6 + 0.8 * fractal(h, w, 1.2, 6))
        img[:, :, 0] += wear * 0.25
        img[:, :, 1] -= wear * 0.25
        img[:, :, 2] -= wear * 0.05
    # Floodlights: a touch brighter in the middle than at the edges.
    edge = np.maximum(np.abs(X - 0.5), np.abs(Y - 0.5)) * 2
    img *= (1.03 - 0.1 * smoothstep(0.55, 1.0, edge))[:, :, None]
    return img


def apron(size=1024):
    base = rgb(0.17, 0.39, 0.16)
    img = np.broadcast_to(base[None, None, :], (size, size, 3)).copy()
    v = (fractal(size, size, 1.8, 20) - 0.5) * 0.16 + (fractal(size, size, 0.3, 21) - 0.5) * 0.16
    img[:, :, 0] += v * 0.7
    img[:, :, 1] += v * 1.1
    img[:, :, 2] += v * 0.5
    return img


# ---------------------------------------------------------------- sky

def sky(w=4096, h=1024):
    """Around the horizon in X; from 9 degrees below the horizon (bottom) to straight up (top) in Y."""
    v = 1.0 - (np.arange(h, dtype=np.float32) + 0.5) / h
    elev = -9.0 + v * 99.0                      # degrees
    u = (np.arange(w, dtype=np.float32) + 0.5) / w
    U, E = np.meshgrid(u, elev)
    zenith, mid, low, ground = rgb(0.015, 0.03, 0.105), rgb(0.04, 0.10, 0.30), rgb(0.17, 0.30, 0.60), rgb(0.03, 0.05, 0.09)
    t1 = smoothstep(0.0, 22.0, E)[:, :, None]
    t2 = smoothstep(18.0, 75.0, E)[:, :, None]
    img = lerp(lerp(low[None, None, :], mid[None, None, :], t1), zenith[None, None, :], t2)
    # The last of the sunset on one side, a cool city glow all round.
    az = np.minimum(np.abs(U - 0.22), 1 - np.abs(U - 0.22))
    sun = np.exp(-(az / 0.11) ** 2) * np.exp(-np.maximum(E, 0) / 9.0)
    img += sun[:, :, None] * rgb(0.95, 0.42, 0.2)[None, None, :] * 0.85
    wide = np.exp(-(az / 0.26) ** 2) * np.exp(-np.maximum(E, 0) / 16.0)
    img += wide[:, :, None] * rgb(0.5, 0.2, 0.35)[None, None, :] * 0.4
    haze = np.exp(-np.maximum(E, 0) / 5.0)
    img += haze[:, :, None] * rgb(0.16, 0.2, 0.3)[None, None, :] * 0.5

    # Stars, thinning toward the horizon.
    stars = np.zeros((h, w), dtype=np.float32)
    count = 5200
    sx = rng.integers(0, w, count)
    se = np.degrees(np.arcsin(rng.uniform(np.sin(np.radians(8)), 1.0, count)))
    sy = np.clip(((1.0 - (se + 9.0) / 99.0) * h).astype(int), 0, h - 1)
    sb = rng.uniform(0, 1, count) ** 5 * 1.4 + 0.12
    for dx, dy, k in ((0, 0, 1.0), (1, 0, 0.35), (-1, 0, 0.35), (0, 1, 0.35), (0, -1, 0.35)):
        np.add.at(stars, (np.clip(sy + dy, 0, h - 1), (sx + dx) % w), sb * k)
    stars *= smoothstep(6.0, 30.0, E)
    tint = lerp(rgb(0.8, 0.88, 1.0), rgb(1.0, 0.93, 0.8), rng.uniform(0, 1, (h, w, 1)).astype(np.float32))

    # The moon with a soft halo.
    mu, me, mr = 0.69, 34.0, 2.3
    du = np.minimum(np.abs(U - mu), 1 - np.abs(U - mu)) * 360.0 * np.cos(np.radians(me))
    d = np.sqrt(du ** 2 + (E - me) ** 2)
    moon = 1 - smoothstep(mr - 0.12, mr + 0.12, d)
    craters = fractal(h, w, 1.4, 31)
    halo = np.exp(-(d / 7.0) ** 2) * 0.22 + np.exp(-(d / 20.0) ** 2) * 0.08

    # Clouds: broad banks low in the sky, catching the glow from below.
    n = fractal(h, w, 1.75, 32, (3.2, 1.0))
    detail = fractal(h, w, 1.2, 33, (2.0, 1.0))
    cover = smoothstep(0.52, 0.78, n * 0.75 + detail * 0.25)
    cover *= smoothstep(-1.0, 6.0, E) * (1 - smoothstep(38.0, 68.0, E))
    lit = smoothstep(0.4, 0.9, detail)
    cloud_dark, cloud_light = rgb(0.06, 0.10, 0.24), rgb(0.26, 0.34, 0.6)
    cloud = lerp(cloud_dark[None, None, :], cloud_light[None, None, :], lit[:, :, None])
    cloud += (sun * 1.6 + wide * 0.5)[:, :, None] * rgb(0.95, 0.5, 0.35)[None, None, :]
    cloud += (halo * 1.5)[:, :, None]

    img += (stars * (1 - cover))[:, :, None] * tint
    img += halo[:, :, None] * rgb(0.75, 0.82, 1.0)[None, None, :]
    img = lerp(img, (rgb(0.96, 0.95, 0.88)[None, None, :] * (0.82 + 0.18 * craters)[:, :, None]), moon[:, :, None])
    img = lerp(img, cloud, (cover * 0.88)[:, :, None])
    # Below the horizon: dark land with a few far-off lights.
    below = (1 - smoothstep(-1.2, 0.2, E))[:, :, None]
    img = lerp(img, np.broadcast_to(ground[None, None, :], img.shape), below)
    lights = np.zeros((h, w), dtype=np.float32)
    lc = 900
    lx = rng.integers(0, w, lc)
    le = rng.uniform(-3.5, -0.3, lc)
    ly = np.clip(((1.0 - (le + 9.0) / 99.0) * h).astype(int), 0, h - 1)
    np.add.at(lights, (ly, lx), rng.uniform(0.3, 1.0, lc))
    np.add.at(lights, (ly, (lx + 1) % w), rng.uniform(0.1, 0.5, lc))
    img += lights[:, :, None] * rgb(1.0, 0.82, 0.5)[None, None, :]
    return img


# ---------------------------------------------------------------- crowd

SHIRTS = [(0.16, 0.42, 0.95), (0.95, 0.27, 0.22), (0.96, 0.96, 0.96), (1.0, 0.8, 0.18), (0.15, 0.18, 0.3), (0.25, 0.75, 0.4),
          (0.16, 0.42, 0.95), (0.95, 0.27, 0.22), (0.96, 0.96, 0.96), (0.55, 0.3, 0.85), (0.95, 0.5, 0.15), (0.5, 0.75, 0.95)]
SKINS = [(1.0, 0.84, 0.7), (0.93, 0.72, 0.55), (0.74, 0.52, 0.36), (0.47, 0.31, 0.21), (0.87, 0.65, 0.48)]
HAIRS = [(0.1, 0.07, 0.05), (0.38, 0.22, 0.1), (0.85, 0.7, 0.3), (0.05, 0.05, 0.06), (0.6, 0.18, 0.1), (0.75, 0.75, 0.78)]


def blob(img, cx, cy, rx, ry, color, shade=0.35, squash=2.0):
    """A soft-edged, top-lit ellipse (squash > 2 makes it boxier). Wraps around in X."""
    h, w, _ = img.shape
    for off in (-w, 0, w):
        x0, x1 = int(np.floor(cx + off - rx - 2)), int(np.ceil(cx + off + rx + 2))
        y0, y1 = int(np.floor(cy - ry - 2)), int(np.ceil(cy + ry + 2))
        x0c, x1c, y0c, y1c = max(x0, 0), min(x1, w), max(y0, 0), min(y1, h)
        if x0c >= x1c or y0c >= y1c:
            continue
        yy, xx = np.mgrid[y0c:y1c, x0c:x1c].astype(np.float32)
        dx, dy = (xx - (cx + off)) / rx, (yy - cy) / ry
        d = (np.abs(dx) ** squash + np.abs(dy) ** squash) ** (1.0 / squash)
        a = 1 - smoothstep(1.0 - 1.5 / max(rx, ry), 1.0 + 1.5 / max(rx, ry), d)
        light = 1.0 - shade * (dy * 0.5 + 0.5) - 0.12 * np.clip(dx, -1, 1)
        col = np.array(color, dtype=np.float32)[None, None, :] * light[:, :, None]
        img[y0c:y1c, x0c:x1c] = lerp(img[y0c:y1c, x0c:x1c], col, a[:, :, None])


def crowd(size=1024, rows=8, per_row=13):
    img = np.empty((size, size, 3), dtype=np.float32)
    row_h = size / rows
    # Seats and steps behind the people.
    yy = (np.arange(size) % row_h) / row_h
    img[:] = lerp(rgb(0.05, 0.07, 0.13)[None, :], rgb(0.13, 0.17, 0.3)[None, :], smoothstep(0.55, 1.0, yy)[:, None])[:, None, :]
    spacing = size / per_row
    r = np.random.default_rng(5)
    for row in range(rows):                       # top of the picture (furthest back) first
        top = row * row_h
        shift = spacing * 0.5 * (row % 2)
        for i in range(per_row):
            if r.uniform() < 0.07:
                # An empty seat.
                blob(img, shift + (i + 0.5) * spacing, top + row_h * 0.72, spacing * 0.36, row_h * 0.26, (0.16, 0.22, 0.42), 0.3, 4.0)
                continue
            cx = shift + (i + 0.5) * spacing + r.uniform(-4, 4)
            lift = r.uniform(-5, 5)
            shirt = SHIRTS[r.integers(len(SHIRTS))]
            skin = SKINS[r.integers(len(SKINS))]
            hair = HAIRS[r.integers(len(HAIRS))]
            hy = top + row_h * 0.3 + lift
            by = top + row_h * 0.78 + lift
            up = r.uniform() < 0.24
            # Shoulders and chest.
            blob(img, cx, by, spacing * 0.43, row_h * 0.36, shirt, 0.42, 2.6)
            if up:
                for side in (-1, 1):
                    blob(img, cx + side * spacing * 0.36, hy - row_h * 0.02, spacing * 0.09, row_h * 0.3, shirt, 0.3, 2.4)
                    blob(img, cx + side * spacing * 0.36, hy - row_h * 0.3, spacing * 0.085, row_h * 0.08, skin, 0.25)
            # A scarf on some.
            if r.uniform() < 0.3:
                scarf = SHIRTS[r.integers(4)]
                blob(img, cx, by - row_h * 0.25, spacing * 0.3, row_h * 0.07, scarf, 0.25, 3.0)
            # Head, hair, and a cap now and then.
            blob(img, cx, hy, spacing * 0.2, row_h * 0.2, skin, 0.3)
            kind = r.uniform()
            if kind < 0.72:
                blob(img, cx, hy - row_h * 0.085, spacing * 0.205, row_h * 0.13, hair, 0.25)
            elif kind < 0.86:
                cap = SHIRTS[r.integers(len(SHIRTS))]
                blob(img, cx, hy - row_h * 0.1, spacing * 0.21, row_h * 0.11, cap, 0.3, 3.0)
    # Grain so it doesn't look printed.
    img *= (0.92 + 0.16 * fractal(size, size, 0.6, 41))[:, :, None]
    return img


def concrete(size=1024):
    base = rgb(0.5, 0.52, 0.57)
    img = np.broadcast_to(base[None, None, :], (size, size, 3)).copy()
    v = (fractal(size, size, 1.6, 50) - 0.5) * 0.14 + (fractal(size, size, 0.2, 51) - 0.5) * 0.08
    img += v[:, :, None]
    # Streaks running down, and joints between the cast panels.
    streak = (fractal(size, size, 1.3, 52, (0.08, 1.0)) - 0.5) * 0.08
    img += streak[:, :, None]
    for k in range(4):
        p = int(size * k / 4)
        img[:, p:p + 3] *= 0.78
        img[p:p + 3, :] *= 0.8
    return img


# ---------------------------------------------------------------- ball

def ball(w=1024, h=512):
    """A classic football (12 black pentagons, 20 white hexagons with seams) unwrapped for a sphere."""
    phi = (1 + 5 ** 0.5) / 2
    verts = []
    for a in (-1, 1):
        for b in (-phi, phi):
            verts += [(0, a, b), (a, b, 0), (b, 0, a)]
    verts = np.array(verts, dtype=np.float32)
    verts /= np.linalg.norm(verts, axis=1)[:, None]
    # Face centres: every triple of vertices that are all neighbours.
    faces = []
    for i in range(12):
        for j in range(i + 1, 12):
            for k in range(j + 1, 12):
                if verts[i] @ verts[j] > 0.4 and verts[j] @ verts[k] > 0.4 and verts[i] @ verts[k] > 0.4:
                    c = verts[i] + verts[j] + verts[k]
                    faces.append(c / np.linalg.norm(c))
    faces = np.array(faces, dtype=np.float32)
    u = (np.arange(w, dtype=np.float32) + 0.5) / w * 2 * np.pi
    lat = (0.5 - (np.arange(h, dtype=np.float32) + 0.5) / h) * np.pi
    U, L = np.meshgrid(u, lat)
    p = np.stack([np.cos(L) * np.cos(U), np.sin(L), np.cos(L) * np.sin(U)], axis=2)
    dv = np.arccos(np.clip(p @ verts.T, -1, 1))            # angle to each pentagon centre
    df = np.arccos(np.clip(p @ faces.T, -1, 1))            # angle to each hexagon centre
    # Panels are the cells nearest each centre, pentagons weighted so they come out the right size.
    cells = np.concatenate([dv * 1.42, df], axis=2)
    order = np.sort(cells, axis=2)
    seam = 1 - smoothstep(0.012, 0.03, order[:, :, 1] - order[:, :, 0])
    is_pent = (np.argmin(cells, axis=2) < 12).astype(np.float32)
    white, black = rgb(0.97, 0.97, 0.95), rgb(0.07, 0.08, 0.12)
    img = lerp(white[None, None, :], black[None, None, :], is_pent[:, :, None])
    img = lerp(img, rgb(0.16, 0.17, 0.2)[None, None, :], (seam * (1 - is_pent) * 0.9)[:, :, None])
    img = lerp(img, rgb(0.2, 0.21, 0.25)[None, None, :], (seam * is_pent * 0.5)[:, :, None])
    # Panels bulge a little: lighter in the middle of each one.
    img *= (0.9 + 0.1 * smoothstep(0.0, 0.12, order[:, :, 1] - order[:, :, 0]))[:, :, None]
    return img


MAKERS = {"pitch": pitch, "sky": sky, "crowd": crowd, "concrete": concrete, "apron": apron, "ball": ball}


def main():
    out = sys.argv[1] if len(sys.argv) > 1 else "."
    names = sys.argv[2].split(",") if len(sys.argv) > 2 else list(MAKERS)
    os.makedirs(out, exist_ok=True)
    for name in names:
        save_png(os.path.join(out, name + ".png"), MAKERS[name]())


main()
