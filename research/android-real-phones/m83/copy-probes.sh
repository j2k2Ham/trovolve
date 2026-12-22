# Issue #83: copies the emulator's probes into the probe app's test, unchanged but for a package line first, so that a
# real phone runs the very code the emulator's measures came from: Probe.java (issue #73), Probe76.java (#76) and
# Probe84.java (#84). Run from the repository's root, with both research branches fetched.
set -eu
dst=research/android-real-phones/probe/src/androidTest/java/com/lostcreekforge/trovolve/probe
for spec in \
  research/decoder-stand-in-set:research/decoder-stand-in-set/android11/Probe.java \
  research/decoder-stand-in-set:research/decoder-stand-in-set/nclx76/Probe76.java \
  research/heif-other-cameras:research/heif-other-cameras/score84/Probe84.java; do
  branch=${spec%%:*}
  {
    echo "package com.lostcreekforge.trovolve.probe; // ${spec#*:} at $(git rev-parse --short "origin/$branch"), otherwise unchanged"
    git show "origin/$spec"
  } > "$dst/$(basename "${spec#*:}")"
done
ls -l "$dst"
