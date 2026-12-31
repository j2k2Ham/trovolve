#!/bin/sh
# describe.sh <Info.plist> <iphoneos or iphonesimulator>
# Adds to the widgets' Info.plist what Xcode writes in every bundle it builds, and .NET in the app's alone: the platform,
# the SDK and the Xcode it was built with, and that a phone's has to be 64-bit. Without them Apple refuses the upload.
set -eu
plist=$1 sdk=$2
of_sdk() { xcrun --sdk "$sdk" "$1"; }
xcode=$(xcodebuild -version)
version=$(echo "$xcode" | sed -n 's/^Xcode //p')
built=$(echo "$xcode" | sed -n 's/^Build version //p')
sdk_version=$(of_sdk --show-sdk-version)
sdk_build=$(of_sdk --show-sdk-build-version)

add() { /usr/libexec/PlistBuddy -c "Add :$1 $2 $3" "$plist"; }
add BuildMachineOSBuild string "$(sw_vers -buildVersion)"
add DTCompiler string com.apple.compilers.llvm.clang.1_0
add DTPlatformBuild string "$sdk_build"
add DTPlatformName string "$sdk"
add DTPlatformVersion string "$sdk_version"
add DTSDKBuild string "$sdk_build"
add DTSDKName string "$sdk$sdk_version"
# Xcode 26.6 is written 2660, and 26.0.1 2601.
add DTXcode string "$(echo "$version" | awk -F. '{ printf "%02d%d%d", $1, $2, $3 }')"
add DTXcodeBuild string "$built"
if [ "$sdk" = iphoneos ]; then
  add UIRequiredDeviceCapabilities array ''
  add UIRequiredDeviceCapabilities:0 string arm64
fi
