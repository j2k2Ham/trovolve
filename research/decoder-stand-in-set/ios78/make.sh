# Issue #78: builds the iPhone probe app, mac64/probe.swift's decoding unchanged (its lines before `let args`) with
# Probe/ProbeApp.swift around it. Before building for a device, open Probe.xcodeproj in Xcode once, choose a team under
# Signing & Capabilities and a bundle id of your own. Then (bundle id B, device D, the set unpacked at <set>):
#   xcodebuild -project Probe.xcodeproj -scheme Probe -configuration Release -destination id=D -allowProvisioningUpdates build
#   xcrun devicectl device install app --device D <derived data>/Build/Products/Release-iphoneos/Probe.app
#   (copy the 179 pictures of originals/, iphone-jpeg/ and made/ into a folder, then)
#   xcrun devicectl device copy to --device D --domain-type appDataContainer --domain-identifier B --source <folder> --destination Documents/set
#   xcrun devicectl device process launch --device D --terminate-existing B thumb patches     (then thumbsw, one mode at a time: 11 GB each)
#   xcrun devicectl device copy from --device D --domain-type appDataContainer --domain-identifier B --source Documents/thumb --destination <out>/thumb
#   StandIn measure iphone-thumb <set> iphone-thumb.jsonl "cp <out>/thumb/{rel}.rgb {out}"
set -eu
here=$(cd "$(dirname "$0")" && pwd)
probe="$here/../mac64/probe.swift"
n=$(grep -n '^let args = CommandLine.arguments' "$probe" | cut -d: -f1)
{ echo "// mac64/probe.swift's decoding, unchanged (its lines 1 to $((n-1))), built into an iPhone app for issue #78."; head -n $((n-1)) "$probe"; } > "$here/Probe/Decode.swift"
