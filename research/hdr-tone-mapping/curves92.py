# PROTOTYPE for issue #92, throwaway: candidate tone mappings from a PQ or HLG HEIF's decoded values to standard range.
#
# The pure part: decoded R'G'B' (BT.2020, 0..1) -> display light in cd/m2 -> a curve -> SDR linear (1.0 = SDR white,
# still BT.2020) -> sRGB. Every curve anchors BT.2408's reference white, 203 cd/m2; they differ above it (and BT.2446 and
# Reinhard below it too). tm-page.html draws the same curves.
import numpy as np

REFERENCE_WHITE = 203.0
PEAK = 1000.0  # the source peak a curve rolls off to: PQ masters and BT.2100's nominal HLG display
BT2020_Y = np.array([0.2627, 0.6780, 0.0593], dtype=np.float32)
BT2020_TO_SRGB = np.array([[1.6604910, -0.5876411, -0.0728499], [-0.1245505, 1.1328999, -0.0083494], [-0.0181508, -0.1005789, 1.1187297]], dtype=np.float32)
M1, M2, C1, C2, C3 = 0.1593017578125, 78.84375, 0.8359375, 18.8515625, 18.6875


def pq_eotf(e):
    p = np.clip(e, 0, 1) ** (1 / M2)
    return 10000.0 * (np.maximum(p - C1, 0) / (C2 - C3 * p)) ** (1 / M1)


def pq_oetf(nits):
    y = np.clip(nits / 10000.0, 0, 1) ** M1
    return ((C1 + C2 * y) / (1 + C3 * y)) ** M2


def hlg_inverse_oetf(e):
    a, b, c = 0.17883277, 0.28466892, 0.55991073
    e = np.clip(e, 0, 1)
    return np.where(e <= 0.5, e * e / 3, (np.exp((e - c) / a) + b) / 12)


def display_nits(signal, transfer):
    """Light in cd/m2, BT.2020: PQ as it is; HLG through BT.2100's OOTF for a 1000 cd/m2 display (gamma 1.2), or, for
    "hlgs", as the camera's scene light, scaled so that BT.2408's reference signal 0.75 is reference white, no OOTF."""
    if transfer == "pq":
        return pq_eotf(signal)
    if transfer == "hlgs":
        return hlg_inverse_oetf(signal) * (REFERENCE_WHITE / hlg_inverse_oetf(np.float32(0.75)))
    es = hlg_inverse_oetf(signal)
    ys = np.maximum(es @ BT2020_Y, 0)[..., None]
    return PEAK * ys ** 0.2 * es


def by_max_rgb(nits, f):
    """A curve on max(R, G, B) relative to reference white, the colour's ratios kept."""
    rel = nits / REFERENCE_WHITE
    m = np.maximum(rel.max(axis=-1, keepdims=True), 1e-9)
    return rel * (f(m) / m)


def clip(nits):
    return nits / REFERENCE_WHITE


def knee(nits, k=0.75):
    big = PEAK / REFERENCE_WHITE

    def f(m):
        x = np.maximum(m - k, 0) / (1 - k)
        top = (big - k) / (1 - k)
        return np.where(m <= k, m, k + (1 - k) * x * (1 + x / top ** 2) / (1 + x))
    return by_max_rgb(nits, f)


def reinhard(nits):
    big = PEAK / REFERENCE_WHITE
    return by_max_rgb(nits, lambda m: m * (1 + m / big ** 2) / (1 + m))


def bt2390(nits):
    """BT.2390's EETF on max(R, G, B) in PQ, from [0, 1000] to [0, 203] cd/m2."""
    ms, mt = pq_oetf(np.float32(PEAK)), pq_oetf(np.float32(REFERENCE_WHITE))
    max_lum = mt / ms
    ks = 1.5 * max_lum - 0.5

    def f(m):
        e1 = np.minimum(pq_oetf(m * REFERENCE_WHITE) / ms, 1.0)
        t = np.clip((e1 - ks) / (1 - ks), 0, 1)
        spline = (2 * t ** 3 - 3 * t ** 2 + 1) * ks + (t ** 3 - 2 * t ** 2 + t) * (1 - ks) + (-2 * t ** 3 + 3 * t ** 2) * max_lum
        e2 = np.where(e1 < ks, e1, spline)
        return pq_eotf(e2 * ms) / REFERENCE_WHITE
    return by_max_rgb(nits, f)


def bt2446a(nits):
    """BT.2446-1 Method A, from a 1000 cd/m2 HDR picture to a 100 cd/m2 SDR one, scaled so SDR's peak is SDR white."""
    rgb = np.clip(nits / PEAK, 0, 1) ** (1 / 2.4)
    y = rgb @ BT2020_Y
    cb = (rgb[..., 2] - y) / 1.8814
    cr = (rgb[..., 0] - y) / 1.4746
    rho_h = 1 + 32 * (PEAK / 10000) ** (1 / 2.4)
    yp = np.log(1 + (rho_h - 1) * y) / np.log(rho_h)
    yc = np.where(yp <= 0.7399, 1.0770 * yp, np.where(yp < 0.9909, -1.1510 * yp ** 2 + 2.7811 * yp - 0.6302, 0.5 * yp + 0.5))
    rho_s = 1 + 32 * (100 / 10000) ** (1 / 2.4)
    ys = (rho_s ** yc - 1) / (rho_s - 1)
    scale = np.where(y > 0, ys / (1.1 * np.maximum(y, 1e-9)), 0)
    cb, cr = cb * scale, cr * scale
    yt = ys - np.maximum(0.1 * cr, 0)
    r = yt + 1.4746 * cr
    b = yt + 1.8814 * cb
    g = (yt - 0.2627 * r - 0.0593 * b) / 0.6780
    return np.clip(np.stack([r, g, b], axis=-1), 0, 1) ** 2.4


def hlg_as_sdr(signal):
    """An HLG picture shown as it is on an SDR screen (BT.2100's backward compatibility): the signal through BT.1886."""
    return np.clip(signal, 0, 1) ** 2.4


CURVES = {"clip": clip, "knee": knee, "bt2390": bt2390, "bt2446a": bt2446a, "reinhard": reinhard}


def to_srgb8(sdr_bt2020):
    """SDR linear in BT.2020 -> 8-bit sRGB, out-of-gamut and above-white clipped (relative colorimetric)."""
    lin = np.clip(sdr_bt2020 @ BT2020_TO_SRGB.T, 0, 1)
    v = np.where(lin <= 0.0031308, lin * 12.92, 1.055 * lin ** (1 / 2.4) - 0.055)
    return np.round(v * 255).astype(np.uint8)
