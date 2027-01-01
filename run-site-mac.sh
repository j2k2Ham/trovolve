#!/bin/bash
# Starts Trovolve on a Mac for development: builds and starts the service (port 7071) and the page's
# development server (port 3000, or the next free one), then opens the page in the browser.
# Ctrl+C stops both. Running it again while a copy runs stops that copy first, so it is also how to restart.
#
#   ./run-site-mac.sh             build, start and open the browser
#   ./run-site-mac.sh --no-build  start what was last built
#   ./run-site-mac.sh --no-open   do not open the browser
#   ./run-site-mac.sh --stop      stop a copy that is running, and exit
#
# Needs the .NET 11 SDK and Node. Put in the home folder (~/.dotnet, ~/.local/node), they are found even
# when this Terminal has not read ~/.zprofile.

set -euo pipefail

SERVICE_PORT=7071
PAGE_PORT=3000
build=1
open_browser=1
stop_only=0
for arg in "$@"; do
  case "$arg" in
    --no-build) build=0 ;;
    --no-open) open_browser=0 ;;
    --stop) stop_only=1 ;;
    -h|--help) sed -n '2,12p' "$0" | sed 's/^# \{0,1\}//'; exit 0 ;;
    *) echo "Unknown option: $arg (try --help)" >&2; exit 2 ;;
  esac
done

root="$(cd "$(dirname "$0")" && pwd)"
cd "$root"

[ -x "$HOME/.dotnet/dotnet" ] && export DOTNET_ROOT="${DOTNET_ROOT:-$HOME/.dotnet}" && export PATH="$HOME/.dotnet:$HOME/.dotnet/tools:$PATH"
[ -x "$HOME/.local/node/bin/node" ] && export PATH="$HOME/.local/node/bin:$PATH"
command -v dotnet >/dev/null || { echo "The .NET SDK was not found. Install the .NET 11 SDK first." >&2; exit 1; }
command -v npm >/dev/null || { echo "Node was not found. Install Node first." >&2; exit 1; }

section() { printf '\n\033[36m=== %s ===\033[0m\n' "$1"; }

# Stops only a copy of Trovolve started from this folder (its working folder is here), never another program.
stop_running_copy() {
  local found=0 pid cwd port
  local candidates
  candidates="$(pgrep -f "Trovolve.Server.dll|next dev|next-server" 2>/dev/null || true)"
  for port in $SERVICE_PORT $(seq 3000 3009); do
    candidates="$candidates $(lsof -nP -t -iTCP:"$port" -sTCP:LISTEN 2>/dev/null || true)"
  done
  for pid in $(echo "$candidates" | tr ' ' '\n' | sort -u); do
    [ "$pid" = "$$" ] && continue
    cwd="$(lsof -a -p "$pid" -d cwd -Fn 2>/dev/null | sed -n 's/^n//p' || true)"
    case "$cwd" in "$root"|"$root"/*) kill "$pid" 2>/dev/null && found=1 ;; esac
  done
  if [ $found = 1 ]; then
    echo "Stopped the copy of Trovolve that was running."
    for _ in $(seq 1 20); do
      lsof -nP -iTCP:$SERVICE_PORT -sTCP:LISTEN >/dev/null 2>&1 || break
      sleep 0.5
    done
  fi
}

stop_running_copy
[ $stop_only = 1 ] && exit 0

if lsof -nP -iTCP:$SERVICE_PORT -sTCP:LISTEN >/dev/null 2>&1; then
  echo "Port $SERVICE_PORT is taken by another program:" >&2
  lsof -nP -iTCP:$SERVICE_PORT -sTCP:LISTEN >&2
  exit 1
fi
while lsof -nP -iTCP:$PAGE_PORT -sTCP:LISTEN >/dev/null 2>&1; do
  PAGE_PORT=$((PAGE_PORT + 1))
  [ $PAGE_PORT -gt 3009 ] && { echo "Ports 3000 to 3009 are all taken." >&2; exit 1; }
done

if [ $build = 1 ]; then
  section "Building the service"
  dotnet build Trovolve.Server/Trovolve.Server.csproj -nodeReuse:false -v q -nologo
fi
service_dll="Trovolve.Server/bin/Debug/net11.0/Trovolve.Server.dll"
[ -f "$service_dll" ] || { echo "$service_dll is not built yet. Run without --no-build." >&2; exit 1; }

if [ ! -d Trovolve.ReactUI/node_modules ]; then
  section "Installing the page's packages"
  (cd Trovolve.ReactUI && npm install)
fi

# Each part in a process group of its own, so that stopping it stops what it started too (next dev's workers).
set -m
pids=()
cleanup() {
  trap - INT TERM EXIT
  echo
  section "Stopping"
  for pid in "${pids[@]}"; do kill -TERM -"$pid" 2>/dev/null || true; done
  wait 2>/dev/null || true
}
trap cleanup INT TERM EXIT

# Signing in to a Trovolve account goes to Neon's development branch, whose addresses are in the accounts server's own
# settings, which git ignores. Without them, or with another branch's, Trovolve shows no account (as dev-start.ps1 does).
account_settings="Trovolve.Accounts/.env.local"
named() { sed -n "s/^$1=\"\{0,1\}\([^\"]*\)\"\{0,1\}[[:space:]]*\$/\1/p" "$account_settings" | tr -d '\r' | tail -1; }
account_arguments=()
if [ -f "$account_settings" ] && [ "$(named NEON_BRANCH)" = development ]; then
  account_arguments=("--Accounts:AuthUrl=$(named NEON_AUTH_BASE_URL)"
    "--Accounts:ServerUrl=https://$(named NEON_BRANCH_ID)-accounts$(named NEON_FUNCTION_HOST_SUFFIX)")
fi

section "Starting the service on http://localhost:$SERVICE_PORT"
# An empty list is written the long way, as a Mac's own bash (3.2) takes it for one never set.
dotnet "$service_dll" --urls "http://localhost:$SERVICE_PORT" \
  "--Cors:Origins:0=http://localhost:$PAGE_PORT" "--Cors:Origins:1=http://127.0.0.1:$PAGE_PORT" \
  ${account_arguments[@]+"${account_arguments[@]}"} 2>&1 \
  | sed -l $'s/^/\033[33m[service]\033[0m /' &
pids+=("$(jobs -p | tail -1)")

section "Starting the page on http://localhost:$PAGE_PORT"
(cd Trovolve.ReactUI && NEXT_PUBLIC_API_BASE="http://localhost:$SERVICE_PORT/api" npx next dev -p "$PAGE_PORT") 2>&1 \
  | sed -l $'s/^/\033[32m[page]\033[0m /' &
pids+=("$(jobs -p | tail -1)")

url="http://localhost:$PAGE_PORT"
ready=0
for _ in $(seq 1 90); do
  if curl -s -o /dev/null -f "http://localhost:$SERVICE_PORT/api/about" && curl -s -o /dev/null -f "$url/"; then ready=1; break; fi
  sleep 1
done
if [ $ready = 1 ]; then
  section "Trovolve is running at $url  (Ctrl+C stops it)"
  [ $open_browser = 1 ] && open "$url"
else
  section "Still not answering after 90 seconds: see what each printed above. Ctrl+C stops it."
fi

wait
