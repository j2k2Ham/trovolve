# Issue #70: the stand-in set with its nclx twins, decoded on the emulator by android/Decode.java and measured here; then
# the colour space Android gives each HEIC (nclx/ColourOf.java). Expects the set in $RUNNER_TEMP/set and the dex there.
# MEASURE_NAME names the decoder in the measures (issue #72 measures several Android versions).
set -eu
name=${MEASURE_NAME:-android-emulator}
adb wait-for-device
echo "::notice title=Emulator::Android $(adb shell getprop ro.build.version.release | tr -d '\r'), $(adb shell getprop ro.product.model | tr -d '\r')"
adb push "$RUNNER_TEMP/classes.dex" /data/local/tmp/decode.dex
adb shell mkdir -p /data/local/tmp/set
for folder in originals iphone-jpeg nclx; do adb push "$RUNNER_TEMP/set/$folder" /data/local/tmp/set/ >/dev/null; done
mkdir -p measures
research/decoder-stand-in-set/score/bin/Release/net11.0/StandIn measure "$name" "$RUNNER_TEMP/set" "measures/$name.jsonl" \
  'adb exec-out "CLASSPATH=/data/local/tmp/decode.dex app_process /system/bin Decode /data/local/tmp/set/{rel} 2>/dev/null" > "{out}"' | tail -1
files=$(cd "$RUNNER_TEMP/set" && ls originals/IMG_*.HEIC nclx/*/IMG_*.HEIC | sed 's|^|/data/local/tmp/set/|' | tr '\n' ' ')
adb shell "CLASSPATH=/data/local/tmp/decode.dex app_process /system/bin ColourOf $files" | tr -d '\r' | sed 's|/data/local/tmp/set/||' > "measures/colour-$name.txt"
head -3 "measures/colour-$name.txt"
