"""Issue #161: Tone161.java's PQ and HLG mapping against issue #92's own (curves92.py, bt2446a and to_srgb8, HLG read as
display light), on 20,000 random signals and the edges, before any phone runs it. curves92.py works in
32-bit floats and Tone161 through tables, so a level apart is expected; fails past two levels, or past one on more than
0.01% of channel values.

    python3 -I check161.py <curves92.py's folder> <java command for Tone161>
"""
import shlex
import subprocess
import sys

import numpy as np

sys.path.insert(0, sys.argv[1])
from curves92 import bt2446a, display_nits, to_srgb8  # noqa: E402

rng = np.random.default_rng(161)
signal = np.concatenate([rng.random((20000, 3)), np.array([[0, 0, 0], [1, 1, 1], [0.5, 0.5, 0.5], [0.75, 0.75, 0.75], [1, 0, 0], [0, 1, 0], [0, 0, 1]])]).astype(np.float32)
worst, beyond = {}, {}
for transfer, code in (('pq', 16), ('hlg', 18)):
    want = to_srgb8(bt2446a(display_nits(signal, transfer).astype(np.float32)).astype(np.float32)).astype(int)
    text = ''.join(f'{code} {r!r} {g!r} {b!r}\n' for r, g, b in signal.astype(float).tolist())
    got = subprocess.run(shlex.split(sys.argv[2]), input=text, capture_output=True, text=True, check=True).stdout
    got = np.array([[int(v) for v in line.split()] for line in got.splitlines()])
    diff = np.abs(got - want)
    worst[transfer], beyond[transfer] = int(diff.max()), float((diff > 1).mean())
    print(f'{transfer}: {len(signal)} signals, largest difference {diff.max()} levels, {100 * (diff == 0).mean():.2f}% of channel values exact, {100 * (diff > 1).mean():.4f}% more than one level apart')
if max(worst.values()) > 2 or max(beyond.values()) > 0.0001:
    sys.exit('Tone161 differs from curves92.py')
