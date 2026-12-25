-- 027_partner_payment_deadline.sql
-- Hotel and ordinary flight orders are partner quotes: once staff confirm with the partner (awaiting_payment), the
-- customer has until payment_due_at (UTC, Booking:PartnerPaymentHours after confirmation, default 24) to pay; the
-- background job then cancels the order exactly once. Kept apart from hold_expires_at, which marks seat holds
-- (tours, flight deals) and must stay NULL for partner orders.
-- Run inside the application database, after 026:
--   docker exec -i saihanh-mysql sh -c 'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysql -uroot saihanh_db' \
--     < database/migrations/027_partner_payment_deadline.sql

ALTER TABLE bookings
  ADD COLUMN payment_due_at DATETIME(6) NULL
    COMMENT 'UTC; partner orders only: pay before this once the partner confirmed, else cancelled'
    AFTER hold_expires_at,
  ADD INDEX idx_bookings_payment_due_at (payment_due_at);
