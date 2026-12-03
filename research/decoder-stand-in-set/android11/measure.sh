# Issue #73, on the emulator's host once it has started. Expects the set in $RUNNER_TEMP/set, the HEIC originals alone
# in $RUNNER_TEMP/heic/originals, and the dex of android/Decode.java and android11/Probe.java in $RUNNER_TEMP/classes.dex.
#   1. analyse: six HEIC, ImageDecoder's own pixels against MediaCodec's YCbCr read in full and in limited range;
#   2. android-apiNN: the originals and iPhone JPEGs through ImageDecoder, as Trovolve's Android analyzer decodes;
#   3. android-apiNN-mc: the HEIC originals through a HEIF reader of Trovolve's own around MediaCodec;
#   4. android-apiNN-fix: the HEIC originals through ImageDecoder with Android 11's limited-range reading undone.
set -eu
name=$MEASURE_NAME
adb wait-for-device
echo "::notice title=Emulator::Android $(adb shell getprop ro.build.version.release | tr -d '\r') (API $(adb shell getprop ro.build.version.sdk | tr -d '\r')), $(adb shell getprop ro.product.model | tr -d '\r')"
adb push "$RUNNER_TEMP/classes.dex" /data/local/tmp/probe.dex
adb shell mkdir -p /data/local/tmp/set
for folder in originals iphone-jpeg; do adb push "$RUNNER_TEMP/set/$folder" /data/local/tmp/set/ >/dev/null; done
mkdir -p measures
run='CLASSPATH=/data/local/tmp/probe.dex app_process /system/bin'
files=""
for f in IMG_3043 IMG_3067 IMG_3141 IMG_E3045 IMG_3058 IMG_3124; do files="$files /data/local/tmp/set/originals/$f.HEIC"; done
adb shell "$run Probe analyse $files" | tr -d '\r' | sed 's|/data/local/tmp/set/||' | tee "measures/analyse-$name.txt"
tool=research/decoder-stand-in-set/score/bin/Release/net11.0/StandIn
$tool measure "$name" "$RUNNER_TEMP/set" "measures/$name.jsonl" \
  "adb exec-out \"$run Decode /data/local/tmp/set/{rel} 2>/dev/null\" > \"{out}\"" | tail -1
$tool measure "$name-mc" "$RUNNER_TEMP/heic" "measures/$name-mc.jsonl" \
  "adb exec-out \"$run Probe mc /data/local/tmp/set/{rel} 2>/dev/null\" > \"{out}\"" | tail -1
$tool measure "$name-fix" "$RUNNER_TEMP/heic" "measures/$name-fix.jsonl" \
  "adb exec-out \"$run Probe fix /data/local/tmp/set/{rel} 2>/dev/null\" > \"{out}\"" | tail -1
adb logcat -d > "measures/logcat-$name.txt" 2>/dev/null || true
