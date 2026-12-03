# Issue #74, on the emulator's host once it has booted (emulator.sh). Expects the set in $RUNNER_TEMP/set, the stripped
# variants in $RUNNER_TEMP/v/<variant>/originals (strip_items.py), the HEIC alone in $RUNNER_TEMP/heic/originals and
# Probe16's dex in $RUNNER_TEMP/classes.dex. NAME names the system image in the measures. Writes measures/<NAME>/:
#   about.txt         the build, the media modules and the picture libraries on the image
#   methods.txt       the gain-map members Android has (Probe16 methods)
#   try-*.txt         each HEIC decoded each way, ok or the error
#   logcat.txt        what Android logged while three HEIC were decoded as Trovolve does
#   <set>__<way>.jsonl  Trovolve's measures of what decoded (StandIn measure)
set -eu
adb=adb
out="measures/$NAME"
mkdir -p "$out"
run() { $adb shell "CLASSPATH=/data/local/tmp/p.dex app_process /system/bin Probe16 $*" | tr -d '\r'; }
{
  echo "release $($adb shell getprop ro.build.version.release | tr -d '\r') sdk $($adb shell getprop ro.build.version.sdk | tr -d '\r')"
  echo "fingerprint $($adb shell getprop ro.build.fingerprint | tr -d '\r')"
  echo "abi $($adb shell getprop ro.product.cpu.abi | tr -d '\r')"
  echo "media.avif.crabbyavif [$($adb shell getprop media.avif.crabbyavif | tr -d '\r')]"
  echo "== media modules"
  $adb shell pm list packages --apex-only --show-versioncode 2>/dev/null | tr -d '\r' | grep -iE 'media|swcodec' || true
  echo "== picture libraries"
  $adb shell 'ls /system/lib64 /apex/*/lib64 2>/dev/null' | tr -d '\r' | grep -iE 'heif|heic|avif|crabby|ultrahdr|jpegr|gainmap|dav1d|gav1|skia|hwui' | sort -u || true
  echo "== codecs"
  $adb shell dumpsys media.player 2>/dev/null | tr -d '\r' | grep -iE 'hevc|heic|heif|image' | head -40 || true
} > "$out/about.txt"
cat "$out/about.txt" | head -5
echo "::notice title=$NAME::$(head -1 "$out/about.txt")"

$adb push "$RUNNER_TEMP/classes.dex" /data/local/tmp/p.dex >/dev/null
$adb shell mkdir -p /data/local/tmp/set /data/local/tmp/v
for folder in originals iphone-jpeg; do $adb push "$RUNNER_TEMP/set/$folder" /data/local/tmp/set/ >/dev/null; done
for v in notmap nogain bare; do $adb push "$RUNNER_TEMP/v/$v" /data/local/tmp/v/ >/dev/null; done

run methods > "$out/methods.txt" || true
heic=$(cd "$RUNNER_TEMP/set" && ls originals/IMG_*.HEIC)
on() { echo "$heic" | sed "s|^|$1/|" | tr '\n' ' '; }
for way in id native small ng lowram pp ppnative bf region; do run try "$way" $(on /data/local/tmp/set) > "$out/try-originals-$way.txt" 2>&1 || true; done
for v in notmap nogain bare; do run try id $(on /data/local/tmp/v/$v) > "$out/try-$v-id.txt" 2>&1 || true; done
# Android 17 failed some HEIC as Trovolve decodes them early in run 47009438794 and none later: the same again, last.
run try id $(on /data/local/tmp/set) > "$out/try-originals-id-again.txt" 2>&1 || true
for f in "$out"/try-*.txt; do echo "$(basename "$f"): $(grep -c '| ok ' "$f") of $(wc -l < "$f") decoded"; done | tee "$out/try-summary.txt"

# What Android says while it fails: two captures with a gain map and a panorama, as Trovolve decodes them.
$adb logcat -c
run try id /data/local/tmp/set/originals/IMG_3043.HEIC /data/local/tmp/set/originals/IMG_E3045.HEIC /data/local/tmp/set/originals/IMG_3058.HEIC > /dev/null || true
sleep 2
$adb logcat -d -v brief | tr -d '\r' > "$out/logcat.txt" || true
# The same capture through BitmapFactory, which decoded every HEIC where ImageDecoder did not (run 47009438794).
$adb logcat -c
run try bf /data/local/tmp/set/originals/IMG_3043.HEIC > /dev/null || true
sleep 2
$adb logcat -d -v brief | tr -d '\r' > "$out/logcat-bf.txt" || true

tool=research/decoder-stand-in-set/score/bin/Release/net11.0/StandIn
measure() { # <local set> <device set> <way> <jsonl>
  $tool measure "$NAME-$3" "$1" "$out/$4.jsonl" \
    "adb exec-out \"CLASSPATH=/data/local/tmp/p.dex app_process /system/bin Probe16 rgb $3 $2/{rel} 2>/dev/null\" > \"{out}\"" | tail -1
}
measure "$RUNNER_TEMP/set" /data/local/tmp/set id orig__id
for v in notmap nogain bare; do measure "$RUNNER_TEMP/v/$v" "/data/local/tmp/v/$v" id "$v"__id; done
for way in native ppnative pp lowram bf; do measure "$RUNNER_TEMP/heic" /data/local/tmp/set "$way" orig__"$way"; done
