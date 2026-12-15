#!/usr/bin/env bash
# Runs both automated test suites and prints one summary line ("Khoảnh khắc kỹ thuật" (d) in the demo script):
#   backend:  dotnet test (the opt-in database tests stay skipped: they need SAIHANH_DB_TESTS=1 and a local DB)
#   frontend: node --test tests/*.test.cjs
# Exit code is non-zero when a suite fails; its last lines are printed then. Usage: scripts/demo/run-tests.sh
set -uo pipefail
cd "$(dirname "$0")/../.."
started=$SECONDS

echo "Đang chạy test backend (dotnet test)…"
backend_out=$(cd backend && env -u SAIHANH_DB_TESTS dotnet test --nologo 2>&1)
backend_status=$?
echo "Đang chạy test frontend (node --test)…"
frontend_out=$(cd frontend && node --test tests/*.test.cjs 2>&1)
frontend_status=$?

# dotnet prints one "Passed! - Failed: 0, Passed: N, Skipped: S, Total: T" line per test project.
count() { grep -oE "$1: +[0-9]+" <<<"$backend_out" | awk '{ sum += $NF } END { print sum + 0 }'; }
node_count() { grep -E "^ℹ $1 " <<<"$frontend_out" | awk '{ print $NF }'; }

echo
echo "Backend:  $(count Passed) qua, $(count Failed) lỗi, $(count Skipped) bỏ qua" \
  "(test DB, bật bằng SAIHANH_DB_TESTS=1)"
echo "Frontend: $(node_count pass) qua, $(node_count fail) lỗi"
echo "Thời gian: $((SECONDS - started)) giây"

if [ "$backend_status" -ne 0 ]; then echo; echo "--- Backend lỗi ---"; tail -30 <<<"$backend_out"; fi
if [ "$frontend_status" -ne 0 ]; then echo; echo "--- Frontend lỗi ---"; tail -30 <<<"$frontend_out"; fi
[ "$backend_status" -eq 0 ] && [ "$frontend_status" -eq 0 ]
