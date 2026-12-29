# The steps of smoke.sh (sourced by it): each prints ✅ or stops the run with ❌ through `check`.

step_sign_in() {
  # Sessions live in cookie jars on disk, so signing in inside $(...) still keeps them.
  check "a. Đăng nhập $CUSTOMER" "$(sign_in customer "$CUSTOMER" && echo true)"
  check "a. Đăng nhập $ADMIN" "$(sign_in admin "$ADMIN" && echo true)"
}

quote() { # quote <departure> <adults>: the fare class name of the quote
  call customer POST /api/bookings/tours/quote "{\"departureId\":\"$1\",\"adultCount\":$2,\"childCount\":0}" \
    | jq -r '.data.fare.name // "không có hạng"'
}

step_fare_quotes() {
  local one six
  one=$(quote "$FARE_DEMO" 1)
  check "b. Lịch #$FARE_DEMO, 1 khách: hạng \"$one\" (cần Siêu tiết kiệm)" \
    "$([[ $(http_status) == 200 && $one == "Siêu tiết kiệm" ]] && echo true)"
  six=$(quote "$FARE_DEMO" 6)
  check "b. Lịch #$FARE_DEMO, 6 khách: hạng \"$six\" (cần Ưu đãi)" \
    "$([[ $(http_status) == 200 && $six == "Ưu đãi" ]] && echo true)"
}

# A refundable departure 20+ days ahead with free seats, outside the demo dates the presentation uses.
pick_deposit_departure() {
  db_query "$DEMO_DB" <<'SQL'
SELECT d.id FROM tour_departures d JOIN tours t ON t.id = d.tour_id
WHERE d.status IN ('open', 'guaranteed') AND d.is_non_refundable = 0 AND t.status = 'published'
  AND d.departure_date >= CURDATE() + INTERVAL 20 DAY AND d.capacity - d.reserved_seats >= 2
  AND COALESCE(d.meeting_point, '') NOT LIKE 'Dữ liệu demo%'
ORDER BY d.departure_date, d.id LIMIT 1;
SQL
}

pay() { # pay <booking>: simulated payment of what is due now; prints the order
  call customer POST "/api/bookings/$1/pay" "{\"idempotencyKey\":\"smoke-$(uuidgen)\",\"gateway\":\"simulated\"}"
}

step_deposit_then_balance() {
  local fare body order total paid due
  booking_departure=$(pick_deposit_departure)
  check "c. Có lịch còn ≥ 20 ngày để đặt cọc (#$booking_departure)" "$([[ -n $booking_departure ]] && echo true)"
  fare=$(call customer POST /api/bookings/tours/quote \
    "{\"departureId\":\"$booking_departure\",\"adultCount\":1,\"childCount\":0}" | jq -r '.data.fare.code // empty')
  body=$(jq -n --arg d "$booking_departure" --arg f "$fare" --arg n "$MARK Khách Thử" '{departureId: $d,
    adultCount: 1, childCount: 0, paymentPlan: "deposit", fareClass: (if $f == "" then null else $f end),
    passengers: [{fullName: $n, passengerType: "adult"}]}')
  booking_id=$(call customer POST /api/bookings/tours "$body" | jq -r '.data.id // empty')
  check "c. Tạo đơn đặt cọc 50% (#$booking_id)" "$([[ $(http_status) == 201 && -n $booking_id ]] && echo true)"
  order=$(pay "$booking_id")
  read -r total paid due < <(jq -r '.data | "\(.total) \(.payment.amountPaid) \(.payment.balanceDue)"' <<<"$order")
  check "c. Trả cọc: confirmed, đã trả $paid / $total, còn nợ $due" "$(jq -r --argjson t "$total" '.data |
    .itemStatus == "confirmed" and .payment.plan == "deposit" and .payment.balanceDue > 0
    and (.payment.amountPaid + .payment.balanceDue == $t)
    and ((.payment.balanceDue - $t / 2) | if . < 0 then -. else . end) <= 1000' <<<"$order")"
  call customer GET "/api/bookings/$booking_id/ticket" >/dev/null
  check "c. Còn nợ thì chưa có vé (HTTP $(http_status))" "$([[ $(http_status) != 200 ]] && echo true)"
  order=$(pay "$booking_id")
  check "d. Trả phần còn lại: còn nợ 0" "$(jq -r '.data.payment.balanceDue == 0' <<<"$order")"
  call customer GET "/api/bookings/$booking_id/ticket" >/dev/null
  check "d. Có vé" "$([[ $(http_status) == 200 ]] && echo true)"
}

unread_of_mine() { # unread staff replies on the smoke request, as demo01 sees them in the list
  call customer GET /api/me/service-requests | jq -r --arg id "$request_id" '.data[] | select(.id == $id)
    | .unreadMessages'
}

step_service_request() {
  local travel body code reply
  travel=$(date -v+60d +%F)
  body=$(jq -n --arg n "$MARK Khách" --arg d "$travel" '{serviceType: "visa", fullName: $n, phone: "0903123456",
    consent: true, details: {country: "Nhật Bản", visaType: "tourist", travelDate: $d, applicants: 1}}')
  code=$(call customer POST /api/service-requests "$body" | jq -r '.data.code // empty')
  request_id=$(call customer GET /api/me/service-requests | jq -r --arg c "$code" '.data[] | select(.code == $c)
    | .id')
  check "e. $CUSTOMER gửi yêu cầu $code, có trong Yêu cầu của tôi" "$([[ -n $request_id ]] && echo true)"
  reply=$(call admin POST "/api/admin/service-requests/$request_id/replies" \
    "{\"message\":\"$MARK: SàiHành đã nhận yêu cầu visa của anh/chị.\"}")
  check "e. Admin trả lời (email: $(jq -r '.data.messages[-1].emailStatus' <<<"$reply"))" \
    "$(jq -r '.data.summary.status == "contacted" and (.data.messages | length) == 1' <<<"$reply")"
  check "e. Khách thấy 1 tin chưa đọc" "$([[ $(unread_of_mine) == 1 ]] && echo true)"
  call customer GET "/api/me/service-requests/$request_id" >/dev/null
  check "e. Mở yêu cầu thì hết chưa đọc" "$([[ $(unread_of_mine) == 0 ]] && echo true)"
  call customer POST "/api/me/service-requests/$request_id/messages" "{\"message\":\"$MARK: cảm ơn, em hỏi thêm.\"}" \
    >/dev/null
  check "e. Khách trả lời lại" "$([[ $(http_status) == 200 ]] && echo true)"
  check "e. Admin thấy cờ khách trả lời mới" "$(call admin GET "/api/admin/service-requests?q=$code" \
    | jq -r --arg id "$request_id" '[.data[] | select(.id == $id) | .unreadCustomerMessages] == [1]')"
}

step_assistant() {
  local day question reply
  day=$(db_query "$DEMO_DB" <<<"SELECT DATE_FORMAT(departure_date, '%d/%m/%Y') FROM tour_departures
    WHERE id = $FARE_DEMO_ASSISTANT")
  question="Lịch SH-MB-008 ngày $day phân bổ chỗ theo hạng giá thế nào?"
  reply=$(call admin POST /api/admin/assistant/chat "$(jq -n --arg q "$question" '{message: $q, history: []}')")
  check "f. Trợ lý (không dùng AI) trả đúng lịch SH-MB-008 ngày $day" "$(jq -r --arg l "Lịch SH-MB-008 ngày $day:" \
    '.data.usedAi == false and (.data.reply | contains($l)) and (.data.cards | length) <= 5' <<<"$reply")"
}
