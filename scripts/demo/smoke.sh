#!/usr/bin/env bash
# End-to-end check over HTTP on saihanh_public (never saihanh_db): fare class quote, deposit then balance (simulated
# payment), a service request answered both ways, and the back-office assistant without a model. Starts its own
# backend on SMOKE_PORT (default 5199, never 3000 or 5108), deletes exactly the rows it created, compares row counts.
# Stops at the first ❌ and changes no business rule.
# Usage: DEMO_PASSWORD="$(pbpaste)" scripts/demo/smoke.sh; pbcopy < /dev/null
set -euo pipefail
cd "$(dirname "$0")/../.."
source scripts/demo/lib/api.sh

: "${DEMO_PASSWORD:?Thiếu DEMO_PASSWORD (mật khẩu chung của 7 tài khoản demo)}"
readonly CUSTOMER=demo01@saihanh.example
readonly ADMIN=quantri@saihanh.example
readonly FARE_DEMO=1284
readonly FARE_DEMO_ASSISTANT=1283
readonly MARK="SMOKE $(date +%H%M%S)"
LOG=".local/smoke-$(date +%Y%m%d-%H%M%S).log"
booking_id=""
booking_departure=""
request_id=""
failed=0

# Rows of the tables this script writes, and every held seat: equal before and after.
counts() {
  db_query "$DEMO_DB" <<'SQL'
SELECT CONCAT_WS(',', (SELECT COUNT(*) FROM bookings), (SELECT COUNT(*) FROM booking_items),
  (SELECT COUNT(*) FROM booking_passengers), (SELECT COUNT(*) FROM payments), (SELECT COUNT(*) FROM tour_tickets),
  (SELECT COUNT(*) FROM service_requests), (SELECT COUNT(*) FROM service_request_messages),
  (SELECT COUNT(*) FROM audit_logs), (SELECT SUM(reserved_seats) FROM tour_departures));
SQL
}

# Deletes only the ids this run created (children first, no cascading keys) and gives the held seat back.
cleanup_rows() {
  if [[ -n "$booking_id" ]]; then
    db_query "$DEMO_DB" <<SQL
START TRANSACTION;
DELETE t FROM tour_tickets t JOIN booking_items i ON i.id = t.booking_item_id WHERE i.booking_id = $booking_id;
DELETE p FROM booking_passengers p JOIN booking_items i ON i.id = p.booking_item_id WHERE i.booking_id = $booking_id;
DELETE d FROM tour_booking_details d JOIN booking_items i ON i.id = d.booking_item_id WHERE i.booking_id = $booking_id;
DELETE FROM payments WHERE booking_id = $booking_id;
DELETE FROM booking_changes WHERE booking_id = $booking_id;
DELETE FROM booking_items WHERE booking_id = $booking_id;
DELETE FROM bookings WHERE id = $booking_id;
UPDATE tour_departures SET reserved_seats = reserved_seats - 1 WHERE id = $booking_departure;
COMMIT;
SQL
  fi
  if [[ -n "$request_id" ]]; then
    db_query "$DEMO_DB" <<SQL
START TRANSACTION;
DELETE FROM service_request_messages WHERE service_request_id = $request_id;
DELETE FROM service_request_notes WHERE service_request_id = $request_id;
DELETE FROM audit_logs WHERE entity_type = 'service_request' AND entity_id = '$request_id';
DELETE FROM service_requests WHERE id = $request_id;
COMMIT;
SQL
  fi
}

finish() {
  local status=$?
  trap - EXIT INT TERM
  cleanup_rows || bad "dọn dữ liệu lỗi: kiểm tra đơn #$booking_id, yêu cầu #$request_id"
  api_stop
  local after; after=$(counts)
  if [[ "$after" == "$BEFORE" ]]; then ok "g. Dọn dữ liệu: số dòng trước = sau ($after)"
  else bad "g. Số dòng khác: trước $BEFORE, sau $after"; status=1; fi
  if ((status == 0 && failed == 0)); then echo "KẾT QUẢ: tất cả ✅"; else echo "KẾT QUẢ: có ❌ (log: $LOG)"; fi
  exit $((status == 0 && failed == 0 ? 0 : 1))
}

# check <label> <condition result "true"> : prints the step, stops the run on the first failure.
check() {
  if [[ "$2" == true ]]; then ok "$1"; else bad "$1 (HTTP $(http_status))"; failed=1; exit 1; fi
}

source scripts/demo/smoke-steps.sh

mkdir -p .local
BEFORE=$(counts)
trap finish EXIT INT TERM
api_start "$LOG"
step_sign_in
step_fare_quotes
step_deposit_then_balance
step_service_request
step_assistant
