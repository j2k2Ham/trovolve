# Issue #73: each Android decoder's reading of the stand-in set's HEIC originals against Magick.NET's (measures-70's
# magick.jsonl), as issue #72's table has it: affLuma median and max, the mean level of each channel, sharpness, and
# Magick.NET's verdict on each HEIC and its capture's iPhone JPEG (both through the same decoder) with ADR 0003's bar.
# Usage: python3 -I score73.py <measures folder> [<magick.jsonl>]
# A decoder <name>.jsonl may hold HEIC only; its JPEGs are then taken from <base>.jsonl, where <base> is <name> up to
# its last "-" (android-api30-mc takes android-api30's JPEGs). Pure Python: nothing to install.
import json, math, os, sys

CANDIDATE_BITS, ASPECT, SIMILAR, SAME, BAR = 8, 0.02, 2.0, 0.5, 0.40
N = 32


def load(path):
    out = {}
    for line in open(path, encoding="utf-8"):
        if not line.strip():
            continue
        e = json.loads(line)
        if "error" in e:
            out[e["file"]] = {"error": e["error"]}
            continue
        sig = bytes.fromhex(e["sig"])
        px = len(sig) // 3
        luma = [0.299 * sig[i * 3] + 0.587 * sig[i * 3 + 1] + 0.114 * sig[i * 3 + 2] for i in range(px)]
        mean = [sum(sig[i * 3 + k] for i in range(px)) / px for k in range(3)]
        g = [luma[y * N + x + 1] - luma[y * N + x] for y in range(N) for x in range(N - 1)]
        g += [luma[(y + 1) * N + x] - luma[y * N + x] for y in range(N - 1) for x in range(N)]
        out[e["file"]] = {"w": e["w"], "h": e["h"], "hash": int(e["hash"], 16), "luma": luma, "grad": g, "mean": mean,
                          "lap": e["lap"], "ms": e.get("ms")}
    return out


def stats(v):
    m = sum(v) / len(v)
    return m, math.sqrt(sum((t - m) ** 2 for t in v) / len(v))


def normalised(x, y):
    mx, sx = stats(x)
    my, sy = stats(y)
    if sx < 1e-6 or sy < 1e-6:
        return abs(mx - my)
    return sum(abs((a - mx) / sx - (b - my) / sy) for a, b in zip(x, y)) / len(x) * (sx + sy) / 2


def verdict(pa, pb, name_a, name_b):
    aff = normalised(pa["luma"], pb["luma"])
    if bin(pa["hash"] ^ pb["hash"]).count("1") > CANDIDATE_BITS:
        return None, aff
    ra, rb = pa["w"] / pa["h"], pb["w"] / pb["h"]
    if abs(ra - rb) / max(ra, rb) > ASPECT:
        return None, aff
    if normalised(pa["grad"], pb["grad"]) > SIMILAR:
        return None, aff
    # The iPhone JPEG carries its HEIC's capture time to the millisecond, so the same capture is held to SAME;
    # an edit (IMG_E) and a name without the E are never the same picture.
    same = name_a.startswith("IMG_E") == name_b.startswith("IMG_E") and aff <= SAME
    return ("duplicate" if same else "similar"), aff


def median(xs):
    xs = sorted(xs)
    return xs[len(xs) // 2] if xs else float("nan")


def jpeg_of(name, files):
    n = name.rsplit(".", 1)[0].replace("IMG_E", "IMG_")
    if not name.startswith("IMG_E") and f"originals/IMG_E{n[4:]}.HEIC" in files:
        return None
    j = f"iphone-jpeg/{n}.JPEG"
    return j if j in files else None


def main():
    folder = sys.argv[1]
    yard = load(sys.argv[2] if len(sys.argv) > 2 else os.path.join(folder, "magick.jsonl"))
    heic = sorted(f for f in yard if f.startswith("originals/") and f.endswith(".HEIC"))
    names = sorted(os.path.basename(f)[:-6] for f in os.listdir(folder) if f.endswith(".jsonl") and f != "magick.jsonl")
    decoders = {n: load(os.path.join(folder, n + ".jsonl")) for n in names}
    print("| Decoder | HEIC decoded | affLuma vs Magick.NET, median / max | mean level R, G, B (median) | sharpness / Magick.NET | "
          "verdict vs iPhone JPEG as Magick.NET's | over 0.40 | JPEG affLuma median | ms per HEIC (median) |")
    print("|---|---|---|---|---|---|---|---|---|")
    for n in names:
        d = dict(decoders.get(n.rsplit("-", 1)[0], {})) if "-" in n else {}
        d = {k: v for k, v in d.items() if not k.endswith(".HEIC")}
        d.update(decoders[n])
        ok = [f for f in heic if f in d and "error" not in d[f]]
        if not ok:
            print(f"| {n} | 0 | | | | | | | |")
            continue
        aff = [normalised(d[f]["luma"], yard[f]["luma"]) for f in ok]
        shift = [[d[f]["mean"][k] - yard[f]["mean"][k] for f in ok] for k in range(3)]
        lap = sorted(d[f]["lap"] / yard[f]["lap"] for f in ok)
        files = set(d)
        agree = total = over = 0
        for f in ok:
            j = jpeg_of(os.path.basename(f), files)
            if j is None or "error" in d[j] or j not in yard:
                continue
            total += 1
            want, _ = verdict(yard[f], yard[j], os.path.basename(f), os.path.basename(j))
            got, a = verdict(d[f], d[j], os.path.basename(f), os.path.basename(j))
            agree += got == want
            over += a > BAR
        jpegs = [normalised(d[f]["luma"], yard[f]["luma"]) for f in d if f.startswith("iphone-jpeg/") and f in yard and "error" not in d[f]]
        ms = [d[f]["ms"] for f in ok if d[f].get("ms") is not None]
        print(f"| {n} | {len(ok)} of {len(heic)} | {median(aff):.3f} / {max(aff):.3f} | "
              f"{median(shift[0]):+.2f}, {median(shift[1]):+.2f}, {median(shift[2]):+.2f} | {lap[0]:.3f} to {lap[-1]:.3f} | "
              f"{agree} of {total} | {over} | {median(jpegs):.3f} | {median(ms) if ms else ''} |")


main()
