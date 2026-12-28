#!/usr/bin/env bash
# Public demo from this Mac (docs/setup/deploy.md): a Cloudflare quick tunnel to the frontend, plus a backend started
# here with public-demo settings on the separate database saihanh_public. Ctrl+C stops the tunnel and that backend.
# Before: docker compose up -d; scripts/demo/init-public-db.sh (once); local backend stopped;
#         cd frontend && npm run build && npm start -- -H 127.0.0.1
# Settings are environment variables of the backend process only: user-secrets and the local demo stay as they are.
set -euo pipefail
cd "$(dirname "$0")/../.."

readonly FRONTEND="http://127.0.0.1:3000"
readonly BACKEND="http://127.0.0.1:5108"
readonly PUBLIC_DB=saihanh_public
readonly TUNNEL_WAIT_SECONDS=30
readonly BACKEND_WAIT_SECONDS=120
stamp=$(date +%Y%m%d-%H%M%S)
readonly TUNNEL_LOG=".local/public-demo-$stamp-tunnel.log"
readonly BACKEND_LOG=".local/public-demo-$stamp-backend.log"
tunnel_pid=""
backend_pid=""

fail() { echo "Dừng: $*" >&2; exit 1; }

find_cloudflared() {
  if command -v cloudflared >/dev/null; then command -v cloudflared
  elif [[ -x "$HOME/tools/cloudflared" ]]; then echo "$HOME/tools/cloudflared"
  else fail "chưa có cloudflared (xem docs/setup/deploy.md, mục cài cloudflared)."
  fi
}

check_database() {
  local health
  health=$(docker inspect -f '{{.State.Health.Status}}' saihanh-mysql 2>/dev/null) || health=""
  [[ "$health" == healthy ]] || fail "MySQL Docker (saihanh-mysql) chưa chạy: docker compose up -d."
  docker exec saihanh-mysql sh -c 'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysql -uroot -N -e "SHOW DATABASES"' \
    | grep -qx "$PUBLIC_DB" || fail "chưa có $PUBLIC_DB: chạy scripts/demo/init-public-db.sh."
}

# Only `next start` on loopback: the dev server is slow and leaky for visitors, and *:3000 would let anyone on the
# Wi-Fi reach Next directly and choose their own X-Forwarded-For.
check_frontend() {
  local addresses pid parent
  addresses=$(lsof -nP -iTCP:3000 -sTCP:LISTEN -Fn 2>/dev/null | sed -n 's/^n//p')
  [[ -n "$addresses" ]] || fail "frontend chưa chạy: cd frontend && npm run build && npm start -- -H 127.0.0.1."
  if grep -qvE '^(127\.0\.0\.1|\[::1\]):3000$' <<<"$addresses"; then
    fail "frontend nghe cả mạng ngoài ($(tr '\n' ' ' <<<"$addresses")). Chạy lại: npm start -- -H 127.0.0.1"
  fi
  pid=$(lsof -nP -iTCP:3000 -sTCP:LISTEN -t | head -1)
  parent=$(ps -o ppid= -p "$pid" | tr -d ' ')
  if ps -o command= -p "$pid" -p "$parent" | grep -qE 'next dev|npm run dev|scripts/dev\.cjs'; then
    fail "frontend đang chạy next dev. Dùng bản build: npm run build && npm start -- -H 127.0.0.1"
  fi
  curl -fsS -o /dev/null --max-time 10 "$FRONTEND/" || fail "frontend không trả lời ở $FRONTEND."
}

check_backend_port_free() {
  if lsof -nP -iTCP:5108 -sTCP:LISTEN >/dev/null 2>&1; then
    fail "cổng 5108 đang bận (backend local?). Tắt nó trước; script tự chạy backend công khai."
  fi
}

cleanup() {
  trap - EXIT INT TERM
  echo
  echo "Đang tắt tunnel và backend công khai..."
  [[ -n "$tunnel_pid" ]] && kill "$tunnel_pid" 2>/dev/null || true
  [[ -n "$backend_pid" ]] && kill "$backend_pid" 2>/dev/null || true
  # dotnet run starts the API as a child; the port was free before this script, so whatever holds it now is ours.
  lsof -nP -iTCP:5108 -sTCP:LISTEN -t 2>/dev/null | xargs kill 2>/dev/null || true
  sleep 1
  if lsof -nP -iTCP:5108 -sTCP:LISTEN >/dev/null 2>&1; then echo "Cổng 5108 vẫn bận, kiểm tra lại." >&2
  else echo "Đã tắt. Cổng 5108 trống. Frontend (3000) vẫn chạy: tự tắt nó khi xong."
  fi
}

start_tunnel() {
  local url="" i
  "$CLOUDFLARED" tunnel --no-autoupdate --url "$FRONTEND" >"$TUNNEL_LOG" 2>&1 &
  tunnel_pid=$!
  for ((i = 0; i < TUNNEL_WAIT_SECONDS; i++)); do
    url=$(grep -oE 'https://[a-z0-9-]+\.trycloudflare\.com' "$TUNNEL_LOG" | head -1 || true)
    [[ -n "$url" ]] && break
    kill -0 "$tunnel_pid" 2>/dev/null || fail "cloudflared dừng, xem $TUNNEL_LOG."
    sleep 1
  done
  [[ -n "$url" ]] || fail "không lấy được link tunnel sau ${TUNNEL_WAIT_SECONDS}s, xem $TUNNEL_LOG."
  TUNNEL_URL="$url"
}

start_backend() {
  local i
  # Empty Google ClientId: the new address is not an authorised origin, and the button hides itself without one.
  env Database__Name="$PUBLIC_DB" \
    Vnpay__ReturnUrl="$TUNNEL_URL/payment/result" \
    Email__FrontendBaseUrl="$TUNNEL_URL" \
    Google__ClientId= \
    Ai__ChatsPerMinute=3 \
    Ai__GlobalChatsPerMinute=10 \
    Booking__ReminderEnabled=false \
    Booking__SimulatedPaymentEnabled=true \
    RevenueManagement__FareClassesEnabled=true \
    PublicDemo__TrustForwardedProto=true \
    dotnet run --project backend/src/TravelHub.Api --launch-profile http >"$BACKEND_LOG" 2>&1 &
  backend_pid=$!
  for ((i = 0; i < BACKEND_WAIT_SECONDS; i++)); do
    curl -fsS -o /dev/null --max-time 5 "$BACKEND/api/health/database" 2>/dev/null && return 0
    kill -0 "$backend_pid" 2>/dev/null || fail "backend dừng, xem $BACKEND_LOG."
    sleep 1
  done
  fail "backend không lên sau ${BACKEND_WAIT_SECONDS}s, xem $BACKEND_LOG."
}

print_summary() {
  echo
  echo "================ BẢN DEMO CÔNG KHAI ================"
  echo "Link:  $TUNNEL_URL"
  if command -v qrencode >/dev/null; then qrencode -t ansiutf8 "$TUNNEL_URL"; fi
  echo "VNPAY: ReturnUrl đã đặt = $TUNNEL_URL/payment/result"
  echo "       IPN URL cần dán vào trang merchant sandbox = $TUNNEL_URL/api/payments/vnpay/ipn"
  echo "DB:    $PUBLIC_DB (đặt mật khẩu demo: DB_NAME=$PUBLIC_DB scripts/demo/set-demo-password.sh)"
  echo "Log:   $BACKEND_LOG, $TUNNEL_LOG"
  echo "Link mới có thể mất 1-2 phút mới mở được. Ctrl+C để tắt."
  echo "===================================================="
}

mkdir -p .local
CLOUDFLARED=$(find_cloudflared)
check_database
check_frontend
check_backend_port_free
trap cleanup EXIT INT TERM
start_tunnel
start_backend
print_summary
wait "$tunnel_pid" || true
