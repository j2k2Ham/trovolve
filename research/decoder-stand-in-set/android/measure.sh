# Runs on the emulator's host once it has started: the set onto the emulator, then each picture decoded there by
# Decode.java and measured here. Expects the set in $RUNNER_TEMP/set and decode's dex in $RUNNER_TEMP/classes.dex.
set -eu
adb wait-for-device
echo "::notice title=Emulator::Android $(adb shell getprop ro.build.version.release | tr -d '\r'), $(adb shell getprop ro.product.model | tr -d '\r')"
adb push "$RUNNER_TEMP/classes.dex" /data/local/tmp/decode.dex
adb shell mkdir -p /data/local/tmp/set
for folder in originals iphone-jpeg made; do adb push "$RUNNER_TEMP/set/$folder" /data/local/tmp/set/ >/dev/null; done
mkdir -p measures
research/decoder-stand-in-set/score/bin/Release/net11.0/StandIn measure android-emulator "$RUNNER_TEMP/set" measures/android-emulator.jsonl \
  'adb exec-out "CLASSPATH=/data/local/tmp/decode.dex app_process /system/bin Decode /data/local/tmp/set/{rel} 2>/dev/null" > "{out}"' | tail -1
