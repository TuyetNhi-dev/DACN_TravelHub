#!/usr/bin/env bash
# Defense-day demo on this Mac only: public-demo.sh without the tunnel. Backend on saihanh_public with the same
# business settings (simulated payment, fare classes, no reminder emails); the tunnel-only ones are left out
# (TrustForwardedProto, tunnel return/email URLs, empty Google ClientId, the public assistant caps), so Google sign-in
# and links use the user-secrets of a normal local run. Frontend: the production build (npm start), never npm run dev.
# Run scripts/demo/prepare-defense.sh first. Ctrl+C stops both.
set -euo pipefail
cd "$(dirname "$0")/../.."

readonly DEMO_DB=saihanh_public
readonly FRONTEND="http://localhost:3000"
readonly BACKEND="http://127.0.0.1:5108"
readonly WAIT_SECONDS=120
stamp=$(date +%Y%m%d-%H%M%S)
readonly BACKEND_LOG=".local/defense-$stamp-backend.log"
readonly FRONTEND_LOG=".local/defense-$stamp-frontend.log"
readonly FLAGS=(
  "Database__Name=$DEMO_DB"
  "Booking__SimulatedPaymentEnabled=true"
  "RevenueManagement__FareClassesEnabled=true"
  "Booking__ReminderEnabled=false"
)
backend_pid=""
frontend_pid=""

fail() { echo "Dừng: $*" >&2; exit 1; }

check_ready() {
  local health port build_time source_time
  health=$(docker inspect -f '{{.State.Health.Status}}' saihanh-mysql 2>/dev/null) || health=""
  [[ "$health" == healthy ]] || fail "MySQL Docker (saihanh-mysql) chưa chạy: docker compose up -d."
  for port in 3000 5108; do
    lsof -nP -iTCP:"$port" -sTCP:LISTEN >/dev/null 2>&1 \
      && fail "cổng $port đang bận (bản demo công khai hoặc dev server?). Tắt nó trước."
  done
  source_time=$(git log -1 --format=%ct -- frontend)
  build_time=$(stat -f %m frontend/.next/BUILD_ID 2>/dev/null || echo 0)
  ((build_time >= source_time)) || fail "frontend chưa build từ commit hiện tại. Chạy: (cd frontend && npm run build)"
}

cleanup() {
  trap - EXIT INT TERM
  echo
  echo "Đang tắt frontend và backend..."
  [[ -n "$frontend_pid" ]] && kill "$frontend_pid" 2>/dev/null || true
  [[ -n "$backend_pid" ]] && kill "$backend_pid" 2>/dev/null || true
  # npm and dotnet run start the servers as child processes; both ports were free before, so what holds them is ours.
  lsof -nP -iTCP:3000 -iTCP:5108 -sTCP:LISTEN -t 2>/dev/null | xargs kill 2>/dev/null || true
  sleep 1
  if lsof -nP -iTCP:3000 -iTCP:5108 -sTCP:LISTEN >/dev/null 2>&1; then echo "Cổng 3000/5108 vẫn bận, kiểm tra lại." >&2
  else echo "Đã tắt. Cổng 3000 và 5108 trống."; fi
}

wait_for() { # wait_for <url> <pid> <name> <log>
  local i
  for ((i = 0; i < WAIT_SECONDS; i++)); do
    curl -fsS -o /dev/null --max-time 5 "$1" 2>/dev/null && return 0
    kill -0 "$2" 2>/dev/null || fail "$3 dừng, xem $4."
    sleep 1
  done
  fail "$3 không lên sau ${WAIT_SECONDS}s, xem $4."
}

print_summary() {
  echo
  echo "================ DEMO BẢO VỆ (localhost) ================"
  echo "Link:     $FRONTEND"
  echo "DB:       $DEMO_DB"
  echo "Cờ bật:   ${FLAGS[*]:1}"
  echo "Không có: tunnel, link công khai. Google đăng nhập theo user-secrets của máy."
  echo "Trước đó: đã chạy scripts/demo/prepare-defense.sh chưa? (checklist, tính lại dự báo, smoke.sh)"
  echo "Log:      $BACKEND_LOG, $FRONTEND_LOG"
  echo "Ctrl+C để tắt cả hai."
  echo "========================================================="
}

mkdir -p .local
check_ready
trap cleanup EXIT INT TERM
env "${FLAGS[@]}" dotnet run --project backend/src/TravelHub.Api --launch-profile http >"$BACKEND_LOG" 2>&1 &
backend_pid=$!
wait_for "$BACKEND/api/health/database" "$backend_pid" backend "$BACKEND_LOG"
(cd frontend && exec npm start -- -H 127.0.0.1) >"$FRONTEND_LOG" 2>&1 &
frontend_pid=$!
wait_for "$FRONTEND/" "$frontend_pid" frontend "$FRONTEND_LOG"
print_summary
wait "$backend_pid" || true
