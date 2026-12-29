#!/usr/bin/env bash
# One command before the defense: prints a ✅/❌ checklist. Reads both databases; writes only saihanh_public
# (fare-class demo data, a forecast + fare plan run like the ADMIN "Tính lại dự báo" button, and smoke.sh, which
# cleans up after itself). Never writes saihanh_db.
# Usage: DEMO_PASSWORD="$(pbpaste)" scripts/demo/prepare-defense.sh; pbcopy < /dev/null
#        (without DEMO_PASSWORD the steps that sign in are skipped and reported ❌)
set -uo pipefail
cd "$(dirname "$0")/../.."
source scripts/demo/lib/api.sh

readonly DATABASES=(saihanh_db saihanh_public)
readonly DEMO_ACCOUNTS=7
problems=0
fail() { bad "$*"; problems=$((problems + 1)); }

check_docker() {
  local health
  health=$(docker inspect -f '{{.State.Health.Status}}' "$DEMO_CONTAINER" 2>/dev/null) || health=""
  if [[ "$health" == healthy ]]; then ok "Docker $DEMO_CONTAINER đang chạy"
  else fail "Docker $DEMO_CONTAINER chưa chạy: docker compose up -d"; return 1; fi
}

check_migrations() {
  local db missing
  for db in "${DATABASES[@]}"; do
    missing=$( { db_query "$db" <database/checks/migration_status.sql | awk -F'\t' '$2 != "có" && $2 !~ /^không xác định/'
      db_query "$db" <database/checks/migration_marks_024_035.sql | awk -F'\t' '$2 != 1'; } | cut -f1 | tr '\n' ' ')
    if [[ -z "${missing// }" ]]; then ok "$db: đủ migration 002–035"
    else fail "$db thiếu migration: $missing(lệnh ở đầu từng file database/migrations/)"; fi
  done
}

check_git_and_build() {
  local branch build_time source_time
  branch=$(git branch --show-current)
  if [[ "$branch" == main ]]; then ok "Đang ở nhánh main"; else fail "Đang ở nhánh $branch: git checkout main"; fi
  if [[ -z "$(git status --porcelain)" ]]; then ok "Working tree sạch"; else fail "Có thay đổi chưa commit"; fi
  source_time=$(git log -1 --format=%ct -- frontend)
  build_time=$(stat -f %m frontend/.next/BUILD_ID 2>/dev/null || echo 0)
  if ((build_time >= source_time)); then ok "Frontend đã build sau commit frontend cuối"
  else fail "Frontend chưa build từ commit hiện tại: (cd frontend && npm run build && npm start -- -H 127.0.0.1)"; fi
}

check_accounts() {
  local db active
  for db in "${DATABASES[@]}"; do
    active=$(db_query "$db" <<<"SELECT COUNT(*) FROM users WHERE email LIKE '%@saihanh.example' AND status = 'active'")
    if [[ "$active" == "$DEMO_ACCOUNTS" ]]; then ok "$db: $DEMO_ACCOUNTS tài khoản demo đang hoạt động"
    else fail "$db: $active/$DEMO_ACCOUNTS tài khoản demo đang hoạt động"; fi
  done
}

# The same run as the ADMIN button: POST /api/admin/forecasts/recompute as quantri (audited like a click).
recompute_forecasts() {
  local log=".local/prepare-defense-$(date +%Y%m%d-%H%M%S).log" result
  api_start "$log" || { fail "Không chạy được backend tạm để tính lại dự báo"; return; }
  if sign_in admin quantri@saihanh.example; then
    result=$(call admin POST /api/admin/forecasts/recompute)
    if [[ "$(http_status)" == 200 ]]; then ok "Tính lại dự báo và hạng giá: $(jq -r '.data.computed' <<<"$result") lịch"
    else fail "Tính lại dự báo lỗi (HTTP $(http_status))"; fi
  else fail "Đăng nhập quantri lỗi: kiểm tra DEMO_PASSWORD"; fi
  api_stop
}

mkdir -p .local
echo "=== Chuẩn bị buổi bảo vệ ($(date '+%d/%m/%Y %H:%M')) ==="
check_docker || { echo "Dừng: cần Docker trước."; exit 1; }
check_migrations
check_git_and_build
check_accounts
if bash scripts/demo/fare-class-demo.sh >/dev/null; then ok "Dữ liệu demo hạng giá (fare-class-demo.sh)"
else fail "fare-class-demo.sh lỗi"; fi
if [[ -n "${DEMO_PASSWORD:-}" ]]; then
  recompute_forecasts
  if bash scripts/demo/smoke.sh; then ok "smoke.sh: tất cả ✅"; else fail "smoke.sh có ❌ (xem phía trên)"; fi
else
  fail "Chưa có DEMO_PASSWORD: chưa tính lại dự báo, chưa chạy smoke.sh"
  echo "   Chạy lại: DEMO_PASSWORD=\"\$(pbpaste)\" scripts/demo/prepare-defense.sh; pbcopy < /dev/null"
fi
echo "---"
echo "Nhắc: sau buổi bảo vệ, TẮT link công khai (Ctrl+C ở cửa sổ public-demo.sh) và frontend ở cổng 3000."
if ((problems == 0)); then echo "SẴN SÀNG: tất cả ✅"; else echo "CÒN $problems mục ❌"; exit 1; fi
