# Issue #82, on the emulator's host once it has booted (android16/emulator.sh). Expects the set with its made copies and
# issue #82's copies in $RUNNER_TEMP/set (originals/, iphone-jpeg/, made/, other/) and Probe76's dex in
# $RUNNER_TEMP/classes.dex. NAME names the system image. Writes measures/<NAME>/:
#   about.txt      the build
#   warm-up.txt    a few HEIC decoded once before measuring, as ADR 0003's check does after a warm-up
#   try-<way>.txt  each of issue #82's copies decoded that way: the colour space in the header and on the bitmap, or why not
#   conv.jsonl     every picture decoded the converting way (ADR 0003 for every format but a HEIC its reader reads)
#   id.jsonl       every picture decoded as Trovolve does today (sRGB asked for)
set -eu
adb=adb
out="measures/$NAME"
mkdir -p "$out"
{
  echo "release $($adb shell getprop ro.build.version.release | tr -d '\r') sdk $($adb shell getprop ro.build.version.sdk | tr -d '\r')"
  echo "fingerprint $($adb shell getprop ro.build.fingerprint | tr -d '\r')"
} > "$out/about.txt"
echo "::notice title=$NAME::$(head -1 "$out/about.txt")"

$adb push "$RUNNER_TEMP/classes.dex" /data/local/tmp/p.dex >/dev/null
$adb shell mkdir -p /data/local/tmp/set
for folder in originals iphone-jpeg made other; do $adb push "$RUNNER_TEMP/set/$folder" /data/local/tmp/set/ >/dev/null; done

run() { $adb shell "CLASSPATH=/data/local/tmp/p.dex app_process /system/bin Probe76 $*" < /dev/null | tr -d '\r'; }
run try conv /data/local/tmp/set/originals/IMG_3043.HEIC /data/local/tmp/set/originals/IMG_3044.HEIC \
  /data/local/tmp/set/originals/IMG_3091.HEIC /data/local/tmp/set/other/formats/IMG_3043.lossy.webp > "$out/warm-up.txt" || true

other=$(cd "$RUNNER_TEMP/set" && ls other/profiles/* other/formats/* | sed 's|^|/data/local/tmp/set/|')
for way in conv id; do
  : > "$out/try-$way.txt"
  echo "$other" | xargs -n 20 | while read -r batch; do run try "$way" $batch >> "$out/try-$way.txt" || true; done
done

tool=research/decoder-stand-in-set/score/bin/Release/net11.0/StandIn
for way in conv id; do
  $tool measure "$NAME-$way" "$RUNNER_TEMP/set" "$out/$way.jsonl" \
    "adb exec-out \"CLASSPATH=/data/local/tmp/p.dex app_process /system/bin Probe76 rgb $way /data/local/tmp/set/{rel} 2>/dev/null\" > \"{out}\"" | tail -1
done
grep -c '"error"' "$out"/*.jsonl || true
