#!/usr/bin/env bash
# Offline build + every quality gate.
#   Linux:   needs dotnet SDK 8 or newer, mono (with libgdiplus), Xvfb.
#   Windows: run in Git Bash; needs only the dotnet SDK (.NET Framework runs the programs itself).
#   ./build-offline.sh          full run (includes Long tests and the 2 x 20 s benchmark)
#   ./build-offline.sh --quick  skips [Category("Long")] tests and the benchmark
set -euo pipefail

ROOT="$(realpath "$(dirname "$0")")"
cd "$ROOT"
QUICK=""
[[ "${1:-}" == "--quick" ]] && QUICK="--quick"

export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1
# Tests run in the pilot's time zone (UTC+2): a machine in UTC hid the 1.1.0 "No link" bug.
export TZ=Europe/Kyiv
mkdir -p /tmp/emptyfeed
WIN=""
case "$(uname -s)" in MINGW*|MSYS*) WIN=1 ;; esac
if [[ -n "$WIN" ]]; then
  P="-c Release --nologo -v q --source $(cygpath -m /tmp/emptyfeed)"
  ZONES="local"   # .NET on Windows ignores TZ: the PC's own time zone is used
else
  P="-c Release --nologo -v q --source /tmp/emptyfeed -p:FrameworkPathOverride=/usr/lib/mono/4.7.2-api -p:AutomaticallyUseReferenceAssemblyPackages=false"
  ZONES="Europe/Kyiv UTC America/New_York"
fi
OUT="$ROOT/out"
rm -rf "$OUT"; mkdir -p "$OUT"
step() { echo; echo "=== $* ==="; }

# Test programs get a throw-away user profile on Windows: they must not touch the real MotorGuard settings and log.
runner() {
  if [[ -n "$WIN" ]]; then
    local home; home="$(mktemp -d)"; mkdir -p "$home/AppData/Local"
    USERPROFILE="$(cygpath -w "$home")" "$ROOT/tools/TestRunner/bin/Release/TestRunner.exe" "$@"
  else mono "$ROOT/tools/TestRunner/bin/Release/TestRunner.exe" "$@"; fi
}

# host <log> <stub shape> <E2EHost arguments>: runs in its own folder and profile, in the background on Windows
# (follow with "wait"). The caller checks the log; a crash leaves no result line there.
host() {
  local log="$1" shape="$2" d; shift 2
  d="$(mktemp -d)"; mkdir -p "$d/AppData/Local"
  cp tools/E2E/Host/bin/Release/E2EHost.exe "tools/E2E/Stub$shape/bin/Release/MissionPlanner.dll" "$DLL" "$d/"
  if [[ -n "$WIN" ]]; then
    ( cd "$d" && USERPROFILE="$(cygpath -w "$d")" ./E2EHost.exe "$@" >"$log" 2>&1 || true; cd "$ROOT"; rm -rf "$d" ) &
  else
    ( cd "$d" && HOME="$d" mono E2EHost.exe "$@" 2>&1 | grep -v "^Gtk" >"$log" || true ); rm -rf "$d"
  fi
}

# one shared Xvfb for all UI work; only our own PID is ever stopped
XPID=""
cleanup() { [[ -n "$XPID" ]] && kill "$XPID" 2>/dev/null || true; }
trap cleanup EXIT
if [[ -z "$WIN" ]]; then
  # Xvfb picks a free display itself and reports it (no collisions with other X servers)
  DFILE="$(mktemp)"
  Xvfb -displayfd 9 -screen 0 1920x1080x24 -nolisten tcp 9>"$DFILE" >/dev/null 2>&1 &
  XPID=$!
  for _ in $(seq 50); do [[ -s "$DFILE" ]] && break; sleep 0.1; done
  [[ -s "$DFILE" ]] || { echo "Xvfb did not start"; exit 1; }
  export DISPLAY=":$(head -1 "$DFILE")"
  rm -f "$DFILE"
fi

step "Build (zero warnings: TreatWarningsAsErrors)"
for p in refstubs/MissionPlanner tools/NUnitShim tools/TestRunner; do dotnet build "$p" $P; done
dotnet build src/MotorGuard.Core $P
dotnet build src/MotorGuard.Plugin $P -p:UseRefStubs=true
dotnet build tests/MotorGuard.Tests $P -p:UseNUnitShim=true
dotnet build tests/MotorGuard.Plugin.Tests $P -p:UseNUnitShim=true -p:UseRefStubs=true
dotnet build tools/E2E/StubRelease $P
dotnet build tools/E2E/StubDev $P
dotnet build tools/E2E/Host $P
dotnet build tools/Audit -c Release --nologo -v q -p:AuditFramework="net$(dotnet --version | cut -d. -f1).0"   # the installed SDK, no download
DLL="$ROOT/src/MotorGuard.Plugin/bin/Release/MotorGuard.dll"
cp "$DLL" "$OUT/"

step "Gate 1: core tests"
runner tests/MotorGuard.Tests/bin/Release/MotorGuard.Tests.dll $QUICK | tee "$OUT/core-tests.txt" | grep -E "FAIL|RESULT|heap|smoothing" || true
grep -q "failed 0" "$OUT/core-tests.txt"

step "Gate 2: UI tests"
runner tests/MotorGuard.Plugin.Tests/bin/Release/MotorGuard.Plugin.Tests.dll $QUICK 2>&1 | grep -v "^Gtk" | tee "$OUT/ui-tests.txt" | grep -E "FAIL|RESULT|cycles|paint:" || true
grep -q "failed 0" "$OUT/ui-tests.txt"
cp -r tests/MotorGuard.Plugin.Tests/bin/Release/previews "$OUT/previews"

step "Gate 3: read-only audit of the compiled DLL"
dotnet tools/Audit/bin/Release/Audit.dll "$DLL" tools/Audit/approved-strings.txt | tee "$OUT/audit.txt"
grep -q "AUDIT PASS" "$OUT/audit.txt"

step "Gate 4: end-to-end against two Mission Planner shapes, time zones: $ZONES"
for ZONE in $ZONES; do
  for SHAPE in Release Dev; do TZ="$ZONE" host "$OUT/e2e-$SHAPE-${ZONE//\//_}.txt" "$SHAPE" e2e MotorGuard.dll; done
done
if [[ -z "$QUICK" ]]; then host "$OUT/soak.txt" Release soak MotorGuard.dll 60; fi   # Gate 4b, at the same time on Windows
[[ -z "$WIN" ]] || wait
for LOG in "$OUT"/e2e-*.txt; do
  grep -E "FAIL|CRASH|E2E" "$LOG" || true
  grep -q "failed 0" "$LOG"
done

if [[ -z "$QUICK" ]]; then
  step "Gate 4b: 60 s chaos soak (link flaps, throwing getters, garbage, open/close)"
  grep -E "FAIL|CRASH|SOAK|blocks|memory" "$OUT/soak.txt" || true
  grep -q "failed 0" "$OUT/soak.txt"

  step "Gate 5: performance (closed / solid / background 40 % / transparent / 8 motors, alternating, 2 x 20 s each)"
  # one at a time, each with fresh settings: a remembered open window must not leak into the closed baseline
  for r in 1 2; do for m in "0 solid" "1 solid" "1 bg40" "1 transparent" "1 solid 8"; do
    host "$OUT/bench-run.txt" Release bench MotorGuard.dll 20 $m
    [[ -z "$WIN" ]] || wait
    grep BENCH "$OUT/bench-run.txt" | tee -a "$OUT/bench.txt"
  done; done
  rm -f "$OUT/bench-run.txt"
  if grep -q "violations=[1-9]" "$OUT/bench.txt"; then echo "writes on Mission Planner objects"; exit 1; fi
fi

step "ALL GATES PASSED"
echo "Plugin: $OUT/MotorGuard.dll"
