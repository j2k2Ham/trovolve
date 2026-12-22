# Issue #83: the one zip Test Lab pushes to each phone (/data/local/tmp/trovolve-83.zip), from the stand-in set (fetch.sh),
# with its own SHA256SUMS, which Measure83 checks on the phone:
#   route.txt          the 179 pictures, as StandIn's Pictures takes them from originals/, iphone-jpeg/ and made/, the
#                      HEIC originals first
#   originals/ iphone-jpeg/ made/   those pictures (no videos, no edit sidecars)
#   NCLX-SHA256SUMS    the twins' sums (nclx/NCLX-SHA256SUMS), which the phone makes from the originals
#   big/               the 48-megapixel HEIC (make48.py)
#   tiles/             issue #84's tiles to offer every HEVC decoder: IMG_3043's camera-shaped files from cameras84.zip
#                      and Android CTS's 10-bit HEIC (OPPO's), fetched from its source and checked
# Usage: pack.sh <set> <big HEIC> <cameras folder (other/cameras of cameras84.zip)> <out zip>; run from the repository's root.
set -eu
setdir=$1; big=$2; cameras=$3; out=$(realpath -m "$4")
nclx=$(git show origin/research/decoder-stand-in-set:research/decoder-stand-in-set/nclx/NCLX-SHA256SUMS)
samples=$(git show origin/research/heif-other-cameras:research/heif-other-cameras/score84/SAMPLES-SHA256SUMS)
work=$(mktemp -d)
pictures() { (cd "$setdir" && find "$1" -maxdepth 1 -type f | grep -iE '\.(heic|jpe?g|png|tiff?|gif|bmp|webp)$' | LC_ALL=C sort); }
{ pictures originals | grep -i '\.heic$'; pictures originals | grep -iv '\.heic$'; pictures iphone-jpeg; pictures made; } > "$work/route.txt"
echo "$(wc -l < "$work/route.txt") pictures in the route"
while read -r rel; do mkdir -p "$work/$(dirname "$rel")"; cp "$setdir/$rel" "$work/$rel"; done < "$work/route.txt"
echo "$nclx" > "$work/NCLX-SHA256SUMS"
mkdir -p "$work/big" "$work/tiles"
cp "$big" "$work/big/"
for v in g420s8 g420s g422s g444s i420s8-big w420s8 w422s-t; do cp "$cameras/IMG_3043.$v.heic" "$work/tiles/"; done
curl -sSf 'https://android.googlesource.com/platform/cts/+/refs/heads/main/tests/tests/graphics/res/raw/heifimage_10bit.heic?format=TEXT' \
  | base64 -d > "$work/tiles/cts-heifimage_10bit.heic"
(cd "$work/tiles" && echo "$samples" | grep ' \*cts-heifimage_10bit.heic$' | sha256sum -c -)
(cd "$work" && find . -type f ! -name SHA256SUMS | sed 's|^\./||' | LC_ALL=C sort | xargs sha256sum > SHA256SUMS)
mkdir -p "$(dirname "$out")"; rm -f "$out"
(cd "$work" && zip -q -0 -r "$out" .)
ls -l "$out"
rm -rf "$work"
