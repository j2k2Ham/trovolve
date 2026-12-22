"""Issue #83: one picture a phone reduced (Measure83's <rel>.work.gz) written as StandIn reads a decoder's output:
width and height as little-endian int32, then RGB. Its whole size goes back into the measures after (score83.py).

    python -I unwork.py <rel>.work.gz <out>
"""
import gzip
import struct
import sys

data = gzip.open(sys.argv[1]).read()
whole_w, whole_h, w, h = struct.unpack('<4i', data[:16])
if len(data) != 16 + w * h * 3:
    sys.exit(f'{len(data)} bytes for {w} x {h}')
with open(sys.argv[2], 'wb') as f:
    f.write(struct.pack('<2i', w, h) + data[16:])
