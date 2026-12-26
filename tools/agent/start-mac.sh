#!/bin/sh
# Starts a ticket agent on the Mac and keeps the Mac awake while it works: tools/agent/start-mac.sh decoders
# Plugged in, with the lid open: macOS sleeps with the lid shut whatever is asked of it.
cd "$(dirname "$0")/../.." || exit 1
exec caffeinate -ims node tools/agent/agent.mjs start "$@"
