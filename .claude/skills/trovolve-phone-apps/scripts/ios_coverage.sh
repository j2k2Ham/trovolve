#!/bin/bash
# How much of the iPhone app's own code its self-check runs: builds the app in a copy, counts the lines and branches the
# self-check goes through on a simulator, and prints them by file. On a Mac with Xcode; about two minutes.
#
#   ios_coverage.sh <work folder> <simulator's udid> <the page's folder>
#
# Use a simulator made for this (xcrun simctl create), just erased and booted: the app is put on it afresh, but the
# Keychain and the photos outlive an uninstall. The page is one built with NEXT_PUBLIC_API_BASE=/api and no .env.local.
set -euo pipefail
work=$1; udid=$2; page=$(cd "$3" 2>/dev/null && pwd || echo "$3"); bundle=com.lostcreekforge.trovolve; app=$work/app/Trovolve.iOS.app
export PATH=$HOME/.dotnet:$PATH DOTNET_ROOT=$HOME/.dotnet

# The app started and waited for: what coverlet runs, once it has put its counters into the app's own library.
if [ "${4:-}" = run ]; then
  codesign --force --sign - --preserve-metadata=entitlements,identifier "$app"
  xcrun simctl uninstall "$udid" $bundle || true
  xcrun simctl install "$udid" "$app"
  xcrun simctl privacy "$udid" grant photos $bundle
  sqlite3 "$HOME/Library/Developer/CoreSimulator/Devices/$udid/data/Library/TCC/TCC.db" \
    "update access set auth_value=2, auth_reason=2, auth_version=2 where service='kTCCServicePhotos' and client='$bundle'"
  # The counters write to this Mac's temporary folder as the app ends, which it does of itself once it has reported.
  SIMCTL_CHILD_TROVOLVE_SELF_CHECK=1 SIMCTL_CHILD_TROVOLVE_SELF_CHECK_ENDS=1 SIMCTL_CHILD_TMPDIR=$TMPDIR \
    xcrun simctl launch --stdout="$work/out.txt" --stderr="$work/err.txt" "$udid" $bundle
  report=$(xcrun simctl get_app_container "$udid" $bundle data)/Documents/self-check.json
  for _ in $(seq 1 90); do
    grep -q '"finished":true' "$report" 2>/dev/null && break
    xcrun simctl spawn "$udid" launchctl list | grep $bundle >/dev/null || { echo "the app ended before it reported"; break; }
    sleep 1
  done
  sleep 4
  cp "$report" "$work/self-check.json"
  exit 0
fi

here=$(cd "$(dirname "$0")" && pwd); repo=$(cd "$here/../../../.." && pwd)
mkdir -p "$work/source" "$work/samples"; rm -rf "$work/app"; mkdir "$work/app"
[ -x "$work/tool/coverlet" ] || dotnet tool install coverlet.console --tool-path "$work/tool"
# Built in a copy, interpreted and with nothing trimmed: code compiled ahead of time no longer matches a library with
# counters in it, and the counters need parts of .NET the app itself does not.
rsync -a --delete --exclude bin --exclude obj --exclude node_modules --exclude .next --exclude .git --exclude out --exclude .cache "$repo/" "$work/source/"
rm -rf "$work/source/Trovolve.iOS/bin" "$work/source/Trovolve.iOS/obj"
dotnet build "$work/source/Trovolve.iOS" -c Debug -r iossimulator-arm64 -p:TrovolveSharedTargets=net10.0 -p:MtouchInterpreter=all -p:MtouchLink=None -nodeReuse:false "-p:TrovolvePage=$page" -v q
cp -R "$work/source/Trovolve.iOS/bin/Debug/net10.0-ios/iossimulator-arm64/Trovolve.iOS.app" "$work/app/"
swift "$repo/Trovolve.iOS/Native/SelfCheckSamples.swift" "$work/samples" 2>/dev/null
cp "$work/samples/IMG_0102.JPG" "$work/samples/IMG_0105.JPG"
xcrun simctl addmedia "$udid" "$work"/samples/IMG_*
"$work/tool/coverlet" "$app/Trovolve.iOS.dll" --include "[Trovolve.iOS]*" --include-test-assembly --exclude-by-file "**/*.g.cs" \
  --target "$here/ios_coverage.sh" --targetargs "$work $udid $page run" -f json -o "$work/coverage"
python3 -I - "$work/coverage.json" "$work/self-check.json" <<'PY'
import json, os, sys
total = [0, 0, 0, 0]
for file, classes in sorted((f, c) for files in json.load(open(sys.argv[1])).values() for f, c in files.items()):
    lines, branches = {}, {}
    for methods in classes.values():
        for name, method in methods.items():
            for line, hits in method['Lines'].items(): lines[int(line)] = lines.get(int(line), 0) + hits
            for b in method['Branches']: branches[(b['Line'], b['Offset'], b['EndOffset'], b['Path'], name)] = b['Hits']
    counts = [sum(v > 0 for v in lines.values()), len(lines), sum(v > 0 for v in branches.values()), len(branches)]
    total = [a + b for a, b in zip(total, counts)]
    print(f"{os.path.basename(file):28} lines {counts[0]}/{counts[1]}  branches {counts[2]}/{counts[3]}  not run: {sorted(l for l, v in lines.items() if not v)}")
print('total: lines %d/%d, branches %d/%d' % tuple(total))
report = json.load(open(sys.argv[2]))
for step in report['steps']:
    if not step['ok']: print('FAILED', step['name'], step.get('error'))
print('self-check', 'passed' if report['passed'] else 'failed', len(report['steps']), 'steps')
PY
