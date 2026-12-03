# Issue #74: installs one system image and starts it headless, without android-emulator-runner, so that any image the
# SDK lists can be tried (36.1 and 37.0 among them). Usage: emulator.sh <api> <target> <arch>; waits until it has booted.
set -eu
api=$1 target=$2 arch=$3
image="system-images;android-$api;$target;$arch"
sdk=${ANDROID_HOME:-$ANDROID_SDK_ROOT}
manager=$(ls -d "$sdk"/cmdline-tools/*/bin | sort -V | tail -1)
yes | "$manager/sdkmanager" --licenses >/dev/null || true
"$manager/sdkmanager" --install emulator platform-tools "$image" >/dev/null
export ANDROID_AVD_HOME="$RUNNER_TEMP/avd"
mkdir -p "$ANDROID_AVD_HOME"
echo no | "$manager/avdmanager" create avd -n probe -k "$image" -d pixel_6 -p "$ANDROID_AVD_HOME/probe.avd" --force >/dev/null
ls "$ANDROID_AVD_HOME"
echo "hw.ramSize=4096" >> "$ANDROID_AVD_HOME/probe.avd/config.ini"
"$sdk/emulator/emulator" -avd probe -no-window -gpu swiftshader_indirect -noaudio -no-boot-anim -no-snapshot \
  -partition-size 8192 -memory 4096 > "$RUNNER_TEMP/emulator.log" 2>&1 &
"$sdk/platform-tools/adb" wait-for-device
for i in $(seq 1 180); do
  [ "$("$sdk/platform-tools/adb" shell getprop sys.boot_completed 2>/dev/null | tr -d '\r')" = 1 ] && break
  sleep 5
done
"$sdk/platform-tools/adb" shell getprop sys.boot_completed | grep -q 1 || { tail -50 "$RUNNER_TEMP/emulator.log"; exit 1; }
echo "booted $image"
