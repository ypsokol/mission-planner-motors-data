#!/usr/bin/env bash
# Offline build + every quality gate. Needs: dotnet SDK 8, mono (with libgdiplus), Xvfb.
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
P="-c Release --nologo -v q --source /tmp/emptyfeed -p:FrameworkPathOverride=/usr/lib/mono/4.7.2-api -p:AutomaticallyUseReferenceAssemblyPackages=false"
OUT="$ROOT/out"
rm -rf "$OUT"; mkdir -p "$OUT"
step() { echo; echo "=== $* ==="; }

# one shared Xvfb for all UI work; only our own PID is ever stopped
XPID=""
cleanup() { [[ -n "$XPID" ]] && kill "$XPID" 2>/dev/null || true; }
trap cleanup EXIT
# Xvfb picks a free display itself and reports it (no collisions with other X servers)
DFILE="$(mktemp)"
Xvfb -displayfd 9 -screen 0 1920x1080x24 -nolisten tcp 9>"$DFILE" >/dev/null 2>&1 &
XPID=$!
for _ in $(seq 50); do [[ -s "$DFILE" ]] && break; sleep 0.1; done
[[ -s "$DFILE" ]] || { echo "Xvfb did not start"; exit 1; }
export DISPLAY=":$(head -1 "$DFILE")"
rm -f "$DFILE"

step "Build (zero warnings: TreatWarningsAsErrors)"
for p in refstubs/MissionPlanner tools/NUnitShim tools/TestRunner; do dotnet build "$p" $P; done
dotnet build src/MotorGuard.Core $P
dotnet build src/MotorGuard.Plugin $P -p:UseRefStubs=true
dotnet build tests/MotorGuard.Tests $P -p:UseNUnitShim=true
dotnet build tests/MotorGuard.Plugin.Tests $P -p:UseNUnitShim=true -p:UseRefStubs=true
dotnet build tools/E2E/StubRelease $P
dotnet build tools/E2E/StubDev $P
dotnet build tools/E2E/Host $P
dotnet build tools/Audit -c Release --nologo -v q
DLL="$ROOT/src/MotorGuard.Plugin/bin/Release/MotorGuard.dll"
cp "$DLL" "$OUT/"

RUNNER="mono $ROOT/tools/TestRunner/bin/Release/TestRunner.exe"

step "Gate 1: core tests"
$RUNNER tests/MotorGuard.Tests/bin/Release/MotorGuard.Tests.dll $QUICK | tee "$OUT/core-tests.txt" | grep -E "FAIL|RESULT|heap|smoothing" || true
grep -q "failed 0" "$OUT/core-tests.txt"

step "Gate 2: UI tests (Xvfb $DISPLAY)"
$RUNNER tests/MotorGuard.Plugin.Tests/bin/Release/MotorGuard.Plugin.Tests.dll $QUICK 2>&1 | grep -v "^Gtk" | tee "$OUT/ui-tests.txt" | grep -E "FAIL|RESULT|cycles|paint:" || true
grep -q "failed 0" "$OUT/ui-tests.txt"
cp -r tests/MotorGuard.Plugin.Tests/bin/Release/previews "$OUT/previews"

step "Gate 3: read-only audit of the compiled DLL"
dotnet tools/Audit/bin/Release/Audit.dll "$DLL" tools/Audit/approved-strings.txt | tee "$OUT/audit.txt"
grep -q "AUDIT PASS" "$OUT/audit.txt"

step "Gate 4: end-to-end against two Mission Planner shapes, in three time zones"
for ZONE in Europe/Kyiv UTC America/New_York; do
for SHAPE in Release Dev; do
  D="$(mktemp -d)"
  cp tools/E2E/Host/bin/Release/E2EHost.exe "tools/E2E/Stub$SHAPE/bin/Release/MissionPlanner.dll" "$DLL" "$D/"
  LOG="$OUT/e2e-$SHAPE-${ZONE//\//_}.txt"
  ( cd "$D" && TZ="$ZONE" HOME="$D" mono E2EHost.exe e2e MotorGuard.dll 2>&1 | grep -v "^Gtk" ) | tee "$LOG" | grep -E "FAIL|E2E" || true
  grep -q "failed 0" "$LOG"
  rm -rf "$D"
done
done

if [[ -z "$QUICK" ]]; then
  step "Gate 4b: 60 s chaos soak (link flaps, throwing getters, garbage, open/close)"
  D="$(mktemp -d)"
  cp tools/E2E/Host/bin/Release/E2EHost.exe tools/E2E/StubRelease/bin/Release/MissionPlanner.dll "$DLL" "$D/"
  ( cd "$D" && HOME="$D" mono E2EHost.exe soak MotorGuard.dll 60 2>&1 | grep -v "^Gtk" ) | tee "$OUT/soak.txt" | grep -E "FAIL|SOAK|blocks|memory" || true
  grep -q "failed 0" "$OUT/soak.txt"
  rm -rf "$D"

  step "Gate 5: performance (closed / solid / background 40 % / transparent, alternating, 2 x 20 s each)"
  D="$(mktemp -d)"
  cp tools/E2E/Host/bin/Release/E2EHost.exe tools/E2E/StubRelease/bin/Release/MissionPlanner.dll "$DLL" "$D/"
  for r in 1 2; do for m in "0 solid" "1 solid" "1 bg40" "1 transparent"; do
    H="$(mktemp -d)"   # fresh settings per run: a remembered open window must not leak into the closed baseline
    ( cd "$D" && HOME="$H" mono E2EHost.exe bench MotorGuard.dll 20 $m 2>&1 | grep BENCH )
    rm -rf "$H"
  done; done | tee "$OUT/bench.txt"
  rm -rf "$D"
  ! grep -q "violations=[1-9]" "$OUT/bench.txt"
fi

step "ALL GATES PASSED"
echo "Plugin: $OUT/MotorGuard.dll"
