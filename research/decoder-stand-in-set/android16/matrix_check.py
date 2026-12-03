"""Issue #74: which YCbCr-to-RGB conversion explains CrabbyAvif's colours? On Trovolve's 32 x 32 signatures, Magick.NET's
reading of each HEIC (libheif: BT.601, full range, then Display P3 to sRGB) is taken back to the stored Display P3 values
and their BT.601 YCbCr, made into RGB again under each hypothesis, turned into sRGB, and held to the Android signature.
An approximation: the signatures are averages of 8 x 8 blocks of the 512 picture, and the colour steps are not linear.

    python -I matrix_check.py <magick.jsonl> <android.jsonl>
"""
import json, statistics, sys

P3_FROM_SRGB = [[0.8225, 0.1774, 0.0], [0.0332, 0.9669, 0.0], [0.0171, 0.0724, 0.9108]]
SRGB_FROM_P3 = [[1.2249, -0.2247, 0.0], [-0.0420, 1.0419, 0.0], [-0.0197, -0.0786, 1.0979]]


def lin(v): v /= 255; return v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4
def enc(v): v = min(max(v, 0.0), 1.0); return 255 * (12.92 * v if v <= 0.0031308 else 1.055 * v ** (1 / 2.4) - 0.055)
def mul(m, x): return [sum(m[i][k] * x[k] for k in range(3)) for i in range(3)]


def to_p3(rgb): return [enc(c) for c in mul(P3_FROM_SRGB, [lin(c) for c in rgb])]
def to_srgb(rgb): return [enc(c) for c in mul(SRGB_FROM_P3, [lin(min(max(c, 0), 255)) for c in rgb])]


def ycc601(r, g, b):
    y = 0.299 * r + 0.587 * g + 0.114 * b
    return y, (b - y) / 1.772, (r - y) / 1.402


def rgb(y, cb, cr, kr, kb):
    kg = 1 - kr - kb
    r = y + 2 * (1 - kr) * cr
    b = y + 2 * (1 - kb) * cb
    g = (y - kr * r - kb * b) / kg
    return [r, g, b]


HYP = {
    'BT.601 full (libheif)': lambda y, cb, cr: rgb(y, cb, cr, 0.299, 0.114),
    'BT.709 full': lambda y, cb, cr: rgb(y, cb, cr, 0.2126, 0.0722),
    'BT.601 as limited': lambda y, cb, cr: rgb((y - 16) * 255 / 219, cb * 255 / 224, cr * 255 / 224, 0.299, 0.114),
    'BT.709 as limited': lambda y, cb, cr: rgb((y - 16) * 255 / 219, cb * 255 / 224, cr * 255 / 224, 0.2126, 0.0722),
    'BT.2020 full': lambda y, cb, cr: rgb(y, cb, cr, 0.2627, 0.0593),
}


def load(p):
    out = {}
    for line in open(p, encoding='utf-8'):
        e = json.loads(line)
        if 'error' in e or not e['file'].endswith('.HEIC') or not e['file'].startswith('originals/'): continue
        s = bytes.fromhex(e['sig'])
        out[e['file']] = [list(s[i * 3:i * 3 + 3]) for i in range(len(s) // 3)]
    return out


def luma(px): return [0.299 * r + 0.587 * g + 0.114 * b for r, g, b in px]


def norm(x, y):
    mx, my = statistics.fmean(x), statistics.fmean(y)
    sx, sy = statistics.pstdev(x), statistics.pstdev(y)
    if sx < 1e-6 or sy < 1e-6: return abs(mx - my)
    return sum(abs((a - mx) / sx - (b - my) / sy) for a, b in zip(x, y)) / len(x) * (sx + sy) / 2


magick, android = load(sys.argv[1]), load(sys.argv[2])
files = sorted(set(magick) & set(android))
print(f'{len(files)} HEIC through both\n\n| hypothesis | affLuma to the Android reading, median / max | mean R, G, B against it (median) |\n|---|---|---|')
WHOLE = {name: (lambda px, f=f: to_srgb(f(*ycc601(*to_p3(px))))) for name, f in HYP.items()}
WHOLE['Display P3 values taken as sRGB'] = lambda px: to_p3(px)
WHOLE['Display P3 to sRGB twice'] = lambda px: to_srgb(px)
for name, f in WHOLE.items():
    affs, shifts = [], [[], [], []]
    for file in files:
        made = [f(px) for px in magick[file]]
        a = android[file]
        affs.append(norm(luma(made), luma(a)))
        for k in range(3): shifts[k].append(statistics.fmean(p[k] for p in a) - statistics.fmean(p[k] for p in made))
    print(f'| {name} | {statistics.median(affs):.3f} / {max(affs):.3f} | {statistics.median(shifts[0]):+.2f}, {statistics.median(shifts[1]):+.2f}, {statistics.median(shifts[2]):+.2f} |')
