# Issue #161: the one zip Test Lab pushes to each phone (/data/local/tmp/trovolve-161.zip), with its own SHA256SUMS, which
# Measure161 checks on the phone, and list.txt, the order the phone takes the files in, most needed first:
#   other/cameras/   issue #84's 54 camera-shaped files (cameras84.zip's other/cameras)
#   other/samples/   Android CTS's 10-bit HEIC (OPPO's), fetched from its source and checked by issue #84's sum
#   other/hdr/       issue #92's PQ and HLG copies (hdr92.zip's other/hdr) of every third stand-in capture with a gain map
# The order: IMG_3043's camera files (10-bit 4:2:0 and the wide ones first), the CTS file, six captures' HDR copies, the
# other three originals' camera files, then the rest of the HDR copies.
# Usage: pack161.sh <cameras folder> <hdr folder> <out zip>; run from the repository's root.
set -eu
cameras=$1; hdr=$2; out=$(realpath -m "$3")
samples=$(git show origin/research/heif-other-cameras:research/heif-other-cameras/score84/SAMPLES-SHA256SUMS)
work=$(mktemp -d)
mkdir -p "$work/other/cameras" "$work/other/samples" "$work/other/hdr"
kinds="g420s i420s w420s8 i420s8-big g420hlg-t g420s8 i420s8 g422s g422s-t g422pq-t g422hlg-t g444s i422s i444s w422s-t"
# Not every original has every variant (54 files of 60).
cams() { for k in $kinds; do if [ -e "$cameras/$1.$k.heic" ]; then echo "other/cameras/$1.$k.heic"; fi; done; }
ids=$(cd "$hdr" && ls *.pq.heic | sed 's/\.pq\.heic$//' | LC_ALL=C sort | awk 'NR % 3 == 1')
hdrs() { for id in "$@"; do echo "other/hdr/$id.pq.heic"; echo "other/hdr/$id.hlg.heic"; done; }
{
  cams IMG_3043
  echo other/samples/cts-heifimage_10bit.heic
  hdrs $(echo "$ids" | head -6)
  for id in IMG_3044 IMG_3049 IMG_3137; do cams $id; done
  hdrs $(echo "$ids" | tail -n +7)
} > "$work/list.txt"
while read -r rel; do
  case "$rel" in
    other/cameras/*) cp "$cameras/${rel#other/cameras/}" "$work/$rel" ;;
    other/hdr/*) cp "$hdr/${rel#other/hdr/}" "$work/$rel" ;;
  esac
done < "$work/list.txt"
curl -sSf 'https://android.googlesource.com/platform/cts/+/refs/heads/main/tests/tests/graphics/res/raw/heifimage_10bit.heic?format=TEXT' \
  | base64 -d > "$work/other/samples/cts-heifimage_10bit.heic"
(cd "$work/other/samples" && echo "$samples" | grep ' \*cts-heifimage_10bit.heic$' | sha256sum -c -)
echo "$(wc -l < "$work/list.txt") files: $(grep -c cameras "$work/list.txt") camera-shaped, $(grep -c hdr/ "$work/list.txt") HDR"
(cd "$work" && find . -type f ! -name SHA256SUMS | sed 's|^\./||' | LC_ALL=C sort | xargs sha256sum > SHA256SUMS)
mkdir -p "$(dirname "$out")"; rm -f "$out"
(cd "$work" && zip -q -0 -r "$out" .)
ls -l "$out"
rm -rf "$work"
