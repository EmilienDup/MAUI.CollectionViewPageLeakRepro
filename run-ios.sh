#!/bin/zsh
# Builds, installs and runs the scenarios on an iOS simulator, printing the [REPRO] lines.
#
# Usage: ./run-ios.sh [stock|handlerfix|reloadfix] [simulator udid]
#   stock:      stock MAUI (default)
#   handlerfix: LeakFreeCollectionViewHandler
#   reloadfix:  stock handler, IHotReloadableView.ReloadHandler cleared when a page is popped
# The simulator defaults to the first booted one.
#
# Env: SCENARIOS=1,7 (indices, see Harness/Scenarios.cs)  IDLE=15,30 (re-checks after the run, in s)
#      CONFIG=Debug|Release  LOG=path  SKIP_BUILD=1
#      DIAG=127.0.0.1:9100,nosuspend,listen (diagnostic port for dotnet-gcdump through dotnet-dsrouter)
#
# The app keeps running after "DONE", so heap / leaks / dotnet-gcdump can be pointed at it.
set -e
cd "${0:A:h}"
MODE=${1:-stock}
UDID=${2:-$(xcrun simctl list devices booted | grep -oE '[0-9A-F-]{36}' | head -1)}
CONFIG=${CONFIG:-Debug}
BUNDLE=com.repro.collectionviewpageleak
LOG=${LOG:-${TMPDIR:-/tmp}/cvpageleak-ios-$MODE.log}

if [[ -z "$SKIP_BUILD" ]]; then
  dotnet build -f net11.0-ios -r iossimulator-arm64 -c "$CONFIG" -v q -nologo | grep -E " error |Build succeeded" | sort -u
  xcrun simctl install "$UDID" "bin/$CONFIG/net11.0-ios/iossimulator-arm64/CollectionViewPageLeakRepro.app"
fi

: > "$LOG"
SIMCTL_CHILD_REPRO_AUTORUN=1 SIMCTL_CHILD_REPRO_MODE=$MODE SIMCTL_CHILD_REPRO_SCENARIOS=$SCENARIOS SIMCTL_CHILD_REPRO_IDLE=$IDLE \
SIMCTL_CHILD_DOTNET_DiagnosticPorts=$DIAG \
  xcrun simctl launch --console-pty --terminate-running-process "$UDID" "$BUNDLE" > "$LOG" 2>&1 &
for i in {1..900}; do grep -qE '\[REPRO\] (DONE|ERROR)' "$LOG" && break; sleep 1; done
grep -o '\[REPRO\].*' "$LOG"
echo "app pid: $(pgrep -n -f 'CollectionViewPageLeakRepro.app/CollectionViewPageLeakRepro')"
