"""Builds the maps of the planets: python design/planets/make.py [preview.png]
Every map is 512 x 256, longitude from -180 to 180, north on top: what lies there (material) and how much lighter or darker it is."""
import sys, zlib
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw
from earth_coast import LAND, WATER, points

W, H, K = 512, 256, 4
OUT = Path(__file__).parent.parent.parent / "src/FocusRocket.App/Assets/Planets"
lon, lat = np.meshgrid((np.arange(W) + .5) / W * 360 - 180, 90 - (np.arange(H) + .5) / H * 180)
rad = np.pi / 180
X, Y, Z = np.cos(lat * rad) * np.sin(lon * rad), np.sin(lat * rad), np.cos(lat * rad) * np.cos(lon * rad)
rng = np.random.default_rng(7)


def noise(x, y, z, octaves=5, seed=0):
    """Smooth noise on the ball, from 0 to 1, without a seam."""
    table = np.random.default_rng(100 + seed).random((64, 64, 64))
    total, weight, a = 0, 0, 1.0
    for _ in range(octaves):
        i, j, k = (np.floor(v).astype(int) for v in (x, y, z)); u, v, w = x - i, y - j, z - k
        u, v, w = (t * t * (3 - 2 * t) for t in (u, v, w)); g = lambda p, q, r: table[(i + p) & 63, (j + q) & 63, (k + r) & 63]
        total = total + a * (((g(0, 0, 0) * (1 - u) + g(1, 0, 0) * u) * (1 - v) + (g(0, 1, 0) * (1 - u) + g(1, 1, 0) * u) * v) * (1 - w) + ((g(0, 0, 1) * (1 - u) + g(1, 0, 1) * u) * (1 - v) + (g(0, 1, 1) * (1 - u) + g(1, 1, 1) * u) * v) * w)
        weight += a; a *= .5; x, y, z = x * 2 + 7.3, y * 2 + 1.7, z * 2 + 4.1
    return total / weight


def ball(f, seed, octaves=5): return noise(X * f + 20, Y * f + 20, Z * f + 20, octaves, seed)


def draw(shapes, image, value):
    for text in shapes.values():
        p = points(text)
        for turn in (0, -360, 360):
            q = [((x + turn + 180) / 360 * W * K, (90 - y) / 180 * H * K) for x, y in p]
            if max(a for a, _ in q) > 0 and min(a for a, _ in q) < W * K: ImageDraw.Draw(image).polygon(q, fill=value)


def away(lo, la):
    """Angle in degrees from a point of the ball."""
    return np.degrees(np.arccos(np.clip(X * np.cos(la * rad) * np.sin(lo * rad) + Y * np.sin(la * rad) + Z * np.cos(la * rad) * np.cos(lo * rad), -1, 1)))


def spot(lo, la, rx, ry=None, turn=0):
    """Below 1 inside an ellipse with half-axes rx and ry degrees."""
    ry = ry or rx; dx = ((lon - lo + 180) % 360 - 180) * np.cos(la * rad); dy = lat - la; t = turn * rad
    return np.hypot((dx * np.cos(t) + dy * np.sin(t)) / rx, (dy * np.cos(t) - dx * np.sin(t)) / ry)


def box(w, e, s, n): return (lon >= w) & (lon <= e) & (lat >= s) & (lat <= n)


def save(name, material, shift):
    OUT.mkdir(parents=True, exist_ok=True); s = np.clip(np.round(shift * 100 / 4) * 4, -100, 100).astype(np.int8)
    (OUT / f"{name}.map").write_bytes(zlib.compress(material.astype(np.uint8).tobytes() + s.tobytes(), 9)); return material.astype(int), s / 100


def earth():
    big = Image.new("L", (W * K, H * K), 0); draw(LAND, big, 1); draw(WATER, big, 0)
    share = np.asarray(big, float).reshape(H, K, W, K).mean((1, 3)); land = share >= .5
    n, m = ball(5, 1), ball(9, 2); wob = (n - .5) * 24; la, lo = lat + wob * .6, lon + wob + (m - .5) * 5
    OCEAN, FOREST, GRASS, DESERT, ROCK, ICE = range(6)
    r = lambda w, e, s, t: (lo >= w) & (lo <= e) & (la >= s) & (la <= t)
    mat = np.full((H, W), GRASS)
    mat[(la > 48) | (la > 42) & (n > .47)] = FOREST                                             # taiga and the woods of Europe and Canada
    mat[r(-10, 45, 36, 48) & (m > .5)] = GRASS; mat[r(28, 100, 44, 53)] = GRASS; mat[r(-114, -96, 32, 52)] = GRASS   # steppes and prairies
    mat[r(-95, -70, 29, 49)] = FOREST; mat[r(-125, -114, 41, 60)] = FOREST
    for q in (r(-80, -48, -14, 6), r(-58, -40, -26, -10) & (n > .52), r(8, 31, -6, 5), r(-14, 10, 4, 8), r(-92, -76, 7, 18), r(92, 125, 8, 27), r(95, 155, -11, 8), r(103, 122, 22, 34), r(73, 77, 8, 18), r(126, 146, 30, 48), r(49, 51, -20, -12), r(149.5, 156, -40, -24), r(144.5, 149, -20, -14), r(166, 179, -47, -34), r(-75, -71, -50, -37)): mat[q] = FOREST
    for q in (r(-18, 36, 16, 32), r(34, 60, 13, 34), r(42, 52, 1, 12), r(46, 72, 27, 42), r(52, 70, 38, 46), r(68, 75, 24, 30), r(75, 92, 36, 43), r(90, 112, 38, 46), r(12, 23, -30, -17), r(117, 143, -31, -19), r(-119, -104, 27, 40), r(-72, -68, -28, -17), r(-71, -65, -50, -36)): mat[q] = DESERT
    mat[r(-10, 11, 34, 38)] = GRASS; mat[r(29.5, 32, 22, 32) & (abs(lon - 31.5) < .8)] = GRASS                         # the Atlas coast and the Nile
    high = np.minimum.reduce([spot(88, 32, 14, 4.5), spot(76, 38, 6, 5), spot(-69, -18, 3.2, 10), spot(-72, -36, 1.6, 12), spot(-77, -5, 2, 9), spot(-110, 42, 5, 9, 25), spot(-123, 54, 4, 8, 30), spot(9, 46.4, 5, 1.4), spot(44, 42.7, 5, 1.2), spot(59.5, 60, 1.2, 8), spot(97, 49, 8, 3), spot(-151, 63, 8, 2.5), spot(-73.5, -12.5, 2.2, 4)])
    mat[high < 1] = ROCK; mat[(la > 68) & (lat > 64)] = ROCK
    snow = np.minimum.reduce([spot(86, 29.5, 10, 1.6, -12), spot(76, 36.5, 4, 1.6, -30), spot(9, 46.6, 3.4, .9), spot(-70, -33, .9, 5), spot(-150, 62.5, 5, 1.4)])
    mat[snow < 1] = ICE
    white = Image.new("L", (W * K, H * K), 0); draw({"greenland": LAND["greenland"]}, white, 1); white = np.asarray(white, float).reshape(H, K, W, K).mean((1, 3)) >= .5
    mat[white & (away(-51, 64) > 2.4)] = ICE; mat[lat < -60] = ICE; mat[box(-95, -60, 78, 84) | box(-20, -15, 63.8, 65.2) | box(10, 30, 78.5, 81) | box(58, 70, 75.2, 77.5) | box(44, 107, 78.8, 82)] = ICE
    mat[~land] = OCEAN; frozen = ~land & ((lat > 81 + (n - .5) * 14) | (lat < -68 + (n - .5) * 10)); mat[frozen] = ICE
    near = np.asarray(Image.fromarray((land * 255).astype(np.uint8)).resize((W // 4, H // 4), Image.BOX).resize((W, H), Image.BICUBIC), float) / 255
    shift = np.where(land, (m - .5) * .34, np.clip(near * .5, 0, .16) - .05 + (n - .5) * .12)
    shift[(mat == ROCK) & (m > .55)] += .08; shift[frozen] -= .06; coast = land & (np.roll(land, 1, 0) & np.roll(land, -1, 0) & np.roll(land, 1, 1) & np.roll(land, -1, 1) == 0); shift[coast & (mat != ICE)] -= .05
    return save("earth", mat, shift)


def clouds():
    swirl = ball(3.2, 11, 3) * 5; a = noise(X * 2.6 + swirl * .35 + 20, Y * 6 + 20, Z * 2.6 + swirl * .35 + 20, 5, 12)
    belt = .05 * np.exp(-((lat - 5) / 6) ** 2) + .05 * np.exp(-((abs(lat) - 50) / 9) ** 2) - .06 * np.exp(-((abs(lat) - 24) / 9) ** 2) - .06 * (abs(lat) > 66)
    d = a + belt; d = d - np.quantile(d, .87); return save("clouds", (d > 0).astype(int), d * 2.4 - .16)  # an eighth of the sky, so that the land is easy to recognise


def moon():
    n, m = ball(6, 21), ball(14, 22, 4); edge = 1 + (n - .5) * .55
    seas = [(-16, 34, 18), (-27, 24, 12), (17.5, 28, 10.5), (31, 9, 14, 10), (24, 4, 8), (59, 17, 9, 6.6), (51, -6, 9, 12), (35.5, -15, 6), (3.6, 13.3, 5), (-17, -20, 12, 9), (-38.6, -24.4, 6.6), (-24, -10, 8), (-33, 6, 10, 9), (-55, 20, 16, 25), (-50, -2, 10, 9), (-62, 45, 9, 10), (-20, 56, 24, 4), (18, 56, 24, 3.6), (1.7, 2.4, 4.4), (81, 57, 5), (86, 13, 5, 6), (87, -2, 5, 7), (147, 27, 5), (-93, -19, 5), (129, -20, 3.4), (164, -34, 6)]
    sea = np.minimum.reduce([spot(*s) for s in seas]) < edge; shift = np.where(sea, -.26 + (m - .5) * .16, .05 + (m - .5) * .2)
    basin = away(-169, -53); shift[(basin < 33) & ~sea] -= .07
    small = [(rng.uniform(-180, 180), np.degrees(np.arcsin(rng.uniform(-1, 1))), .9 + 2.6 * rng.random() ** 3) for _ in range(420)]
    named = [(-14.4, -58.4, 3.8), (-6, -51, 2.6), (3, -40, 2), (-4, -33, 2.2), (0, -14, 2.6), (-2, -9, 2.4), (25, -11.5, 2), (26, -18, 1.8), (61, -9, 2.4), (60.5, -25, 2.6), (64, -45, 2.6), (15, -42, 3), (10, -30, 2.4), (-22, -50, 2), (-62, -50, 2.6), (-68, -5, 3.4), (47, 47, 1.7), (39, 50, 1.8), (17, 50, 2)]
    for lo_, la_, r_ in small + named:
        inside = sea[int((90 - la_) / 180 * H) % H, int((lo_ + 180) / 360 * W) % W]
        if inside and r_ < 2: continue
        d = away(lo_, la_) / r_; shift[(d < .8)] -= .12; shift[(d >= .8) & (d < 1.25)] += .13
    d = away(-9.4, 51.6); shift[d < 2.2] = -.3
    # Young craters with bright rays: Tycho, Copernicus, Kepler, Aristarchus, Proclus, Langrenus
    for lo_, la_, r_, ray, count, power in ((-11.4, -43.3, 2, 62, 13, .24), (-20, 9.6, 2.2, 15, 11, .24), (-38, 8, 1.4, 9, 9, .2), (-47.5, 23.7, 1.7, 8, 8, .3), (46.8, 16.1, 1.2, 9, 6, .2), (61, -9, 1.6, 8, 7, .12), (-104, 5, 1.6, 20, 9, .2), (104, 36, 1.6, 16, 8, .2)):
        d = away(lo_, la_); dx = ((lon - lo_ + 180) % 360 - 180) * np.cos(la_ * rad); ang = np.arctan2(lat - la_, dx); beam = np.abs(np.sin(ang * count / 2 + lo_)) ** 7 + .22 * (d < ray * .34)
        shift += power * np.clip(beam, 0, 1) * np.clip(1 - d / ray, 0, 1) ** .7 * (d > r_); shift[d < r_ * 1.5] += .22; shift[d < r_ * .7] -= .2
    return save("moon", np.zeros((H, W), int), shift)


def mars():
    n, m = ball(5, 31), ball(12, 32, 4); edge = 1 + (n - .5) * .8; DUST, DARK, CAP = range(3)
    dark = [(70, 10, 6, 12, -8), (66, -4, 9, 5), (40, -9, 20, 3.6), (8, -9, 14, 4), (-4, -4, 5, 5), (-28, -24, 24, 9, 8), (-52, -34, 16, 7), (-30, 47, 15, 10), (-42, 36, 7, 7), (100, -20, 20, 8, -18), (130, -28, 24, 7, -10), (165, -34, 24, 6), (-160, -32, 22, 7, 8), (-125, -38, 20, 6), (-86, -26, 6, 4), (108, 50, 20, 8), (20, -36, 24, 6), (90, -50, 26, 6)]
    d = np.minimum.reduce([spot(*s) for s in dark]) < edge; shift = (m - .5) * .26 + .03; mat = np.where(d, DARK, DUST); shift[d] = (m[d] - .5) * .3
    for lo_, la_, rx, ry in ((70, -43, 17, 10), (-43, -50, 8, 7), (88, 13, 7, 6)): q = spot(lo_, la_, rx, ry) < edge; mat[q] = DUST; shift[q] = .14
    valley = np.minimum.reduce([spot(-100, -6, 7, 2.6), spot(-88, -7, 9, 1.8, -4), spot(-73, -10, 11, 2.4, -8), spot(-58, -13, 9, 2, -4), spot(-42, -11, 7, 2.6, 24), spot(-34, -4, 4, 5)]); mat[valley < 1] = DARK; shift[valley < 1] = -.22
    for lo_, la_, r_ in ((-134, 18.6, 5.6), (-121, -8.4, 3.6), (-113, 1.5, 3.2), (-104.5, 11.8, 3.6), (147, 25, 3), (-110, 40, 5)): d = away(lo_, la_) / r_; mat[d < 1.15] = DUST; shift[(d >= .85) & (d < 1.2)] = -.16; shift[d < .85] = .2; shift[d < .25] = -.12
    cap = (lat > 79 + (n - .5) * 12) | (lat < -82 + (n - .5) * 10); mat[cap] = CAP; shift[cap] = .02
    return save("mars", mat, shift)


def jupiter():
    wave = (ball(7, 41, 4) - .5) * 9 + (noise(X * 3 + 20, Y * 16 + 20, Z * 3 + 20, 4, 42) - .5) * 8; la = lat + wave * .55; LIGHT, BELT = 0, 1
    belt = ((la > 7) & (la < 19)) | ((la < -7) & (la > -21)) | ((la > 26) & (la < 31)) | ((la < -28) & (la > -34)) | ((la > 40) & (la < 45)) | ((la < -42) & (la > -48)); mat = np.where(belt, BELT, LIGHT); shift = (noise(X * 5 + 20, Y * 22 + 20, Z * 5 + 20, 4, 43) - .5) * .34
    shift[abs(lat) > 52] -= .16; shift[(abs(la) < 6)] += .08; hollow = spot(-20, -21, 19, 9) < 1; mat[hollow] = LIGHT; shift[hollow] = .12; red = spot(-20, -22, 13, 6.4); mat[red < 1] = 2; shift[red < 1] = np.where(red[red < 1] < .55, .06, -.1)
    return save("jupiter", mat, shift)


def saturn():
    la = lat + (ball(5, 51, 3) - .5) * 3; shift = .1 * np.cos(la * rad * 9) + .05 * np.cos(la * rad * 23) + (ball(9, 52, 3) - .5) * .06; shift[abs(lat) > 62] -= .14; shift[abs(lat) < 9] += .07
    return save("saturn", np.zeros((H, W), int), shift)


def uranus():
    shift = (ball(4, 61, 3) - .5) * .08 + .05 * np.cos(lat * rad * 5); shift[lat > 55] += .1  # almost even, with a bright cap over the pole
    return save("uranus", np.zeros((H, W), int), shift)


def neptune():
    la = lat + (ball(5, 71) - .5) * 8; shift = .07 * np.cos(la * rad * 7) + (ball(9, 72, 4) - .5) * .12
    shift[spot(10, -20, 15, 7) < 1] = -.24; white = np.minimum.reduce([spot(12, -29, 12, 1.8, 6), spot(60, -42, 10, 1.6), spot(-70, 27, 16, 1.6, -5), spot(-20, 8, 9, 1.3)]); shift[white < 1] = .3  # the Great Dark Spot and the white clouds around it
    return save("neptune", np.zeros((H, W), int), shift)


def pluto():
    n, m = ball(5, 81), ball(13, 82, 4); edge = 1 + (n - .5) * .8; TAN, DARK, ICE = range(3)
    mat = np.full((H, W), TAN); shift = (m - .5) * .3; dark = np.minimum.reduce([spot(105, -9, 50, 13), spot(-105, -12, 30, 9)]) < edge; mat[dark] = DARK; shift[dark] = (m[dark] - .5) * .3
    heart = np.minimum.reduce([spot(176, 22, 15, 24, -12), spot(-160, 6, 19, 17, 25)]) < 1 + (n - .5) * .35; mat[heart] = ICE; shift[heart] = (m[heart] - .5) * .12  # the bright heart that everybody knows
    return save("pluto", mat, shift)


COLOURS = {  # only for the preview; the program has its own ramps
    "earth": ["#2f86a8", "#4f8f55", "#a9ad5c", "#edb870", "#b3a592", "#fdf3e4"], "clouds": ["#1d1026", "#ffffff"], "moon": ["#d9b7a0"], "mars": ["#d9743f", "#7d3d33", "#fff3e6"], "jupiter": ["#f0d2a4", "#b9764f", "#d2563f"], "saturn": ["#e2bb7d"], "uranus": ["#9fd6d6"], "neptune": ["#4a78d2"], "pluto": ["#c9a98a", "#6b3f38", "#f7f0e6"]}


def preview(maps, path):
    rows = []
    for name, (mat, shift) in maps.items():
        c = np.array([[int(h[i:i + 2], 16) for i in (1, 3, 5)] for h in COLOURS[name]], float)[mat] * (1 + shift[..., None] * 1.3); rows.append(np.clip(c, 0, 255).astype(np.uint8))
    if len(rows) % 2: rows.append(np.zeros_like(rows[0]))
    a = np.vstack([np.hstack(rows[i:i + 2]) for i in range(0, len(rows), 2)]); Image.fromarray(a).save(path)


if __name__ == "__main__":
    maps = {f.__name__: f() for f in (earth, clouds, moon, mars, jupiter, saturn, uranus, neptune, pluto)}
    for f in sorted(OUT.glob("*.map")): print(f.name, f.stat().st_size)
    if len(sys.argv) > 1: preview(maps, sys.argv[1])
