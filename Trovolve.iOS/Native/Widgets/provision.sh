#!/bin/sh
# provision.sh <profile> <bundle id> <widgets' bundle> <entitlements> <entitlements to write>
# Puts the widgets' own provisioning profile in their extension, and writes what the extension is to be signed with: its
# App Group, and what the profile says of who made it. Xcode does both for an extension it builds; .NET does them for the
# app alone, and without them iOS keeps the widgets out of the App Group and Apple refuses the upload.
set -eu
profile=$1 id=$2 bundle=$3 entitlements=$4 signed=$5
stop() { echo "error : The widgets' provisioning profile, $profile: $1" >&2; exit 1; }

[ -f "$profile" ] || stop "there is no such file."
read=$(mktemp)
trap 'rm -f "$read"' EXIT
security cms -D -i "$profile" -o "$read" || stop "it could not be read."
# What the profile allows by this name, and nothing where it does not name it.
allowed() { /usr/libexec/PlistBuddy -c "Print :Entitlements:$1" "$read" 2>/dev/null || true; }

team=$(allowed com.apple.developer.team-identifier)
[ "$(allowed application-identifier)" = "$team.$id" ] || stop "it is for $(allowed application-identifier), not $id."
group=$(/usr/libexec/PlistBuddy -c 'Print :com.apple.security.application-groups:0' "$entitlements")
allowed com.apple.security.application-groups | grep -qF "$group" || stop "it does not allow the App Group $group."

cp "$profile" "$bundle/embedded.mobileprovision"
cp "$entitlements" "$signed"
add() { /usr/libexec/PlistBuddy -c "Add :$1 $2 $3" "$signed"; }
add application-identifier string "$team.$id"
add com.apple.developer.team-identifier string "$team"
# A debugger may join only a build made to try on a device; TestFlight takes only one its profile marks for it.
add get-task-allow bool "$(allowed get-task-allow)"
if [ "$(allowed beta-reports-active)" = true ]; then add beta-reports-active bool true; fi
