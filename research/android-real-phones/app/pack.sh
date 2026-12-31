# Issue #187: what each phone is given of the stand-in set, as one zip and its list of files.
#   few    enough to show the way there and back, for a virtual phone
#   whole  all but what an emulator has shown and a real phone adds nothing to: the 12/13/6 and 1/13/6 nclx twins, and
#          two of every three captures' HDR copies (the third kept is the one issue #161 took)
# Usage: pack.sh <the set laid out as files> <few|whole> <out folder>
set -eu
here=$(dirname "$(realpath "$0")")
from=$1; which=$2; out=$(realpath -m "$3"); mkdir -p "$out"
cd "$from"
find . -type f | sed 's|^\./||' | LC_ALL=C sort > "$out/all.txt"
if [ "$which" = few ]; then
  grep -E 'IMG_3043|IMG_3044' "$out/all.txt" | grep -vE '^nclx/1(2-13|-13)-6/' > "$out/given.txt"
else
  ids=$(ls other/hdr/*.pq.heic | sed 's|.*/||; s/\.pq\.heic$//' | LC_ALL=C sort | awk 'NR % 3 == 1')
  grep -vE '^nclx/(12-13-6|1-13-6)/|^other/hdr/' "$out/all.txt" > "$out/given.txt"
  for id in $ids; do for kind in pq hlg; do echo "other/hdr/$id.$kind.heic"; done; done >> "$out/given.txt"
fi
# The app waits for this one before it reads any.
grep -qx 'originals/IMG_3043.HEIC' "$out/given.txt"
rm "$out/all.txt"
zip -q -0 "$out/stand-in.zip" -@ < "$out/given.txt"
# And a photo of 48 megapixels (IMG_3043 enlarged and saved by a Mac), read apart as the yardstick has none.
(cd "$here" && zip -q -0 "$out/stand-in.zip" large/*)
echo "$(wc -l < "$out/given.txt") pictures: $(cut -d/ -f1,2 "$out/given.txt" | sed 's|/IMG_.*||; s|/[^/]*\.[A-Za-z]*$||' | sort | uniq -c | tr -s ' ' | tr '\n' ';')"
ls -l "$out"
