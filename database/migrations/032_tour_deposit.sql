-- 032_tour_deposit.sql
-- "Đặt cọc 50%" for tour orders. A tour leaving in Booking:Deposit:MinDaysBeforeDeparture days or more (and not a
-- non-refundable departure) may be confirmed with a deposit; the rest is due by the end of the Vietnam day
-- departure − Booking:Deposit:BalanceDueDaysBefore, or the hold-expiry job cancels the order under the cancellation
-- policy. Existing orders are paid in full: plan 'full', nothing owed.
-- * bookings.payment_plan: how the customer chose to pay.
-- * bookings.deposit_amount: the deposit asked for (50% of the total after discount, rounded up to 1.000 đ).
-- * bookings.balance_due: what the customer still owes (0 = paid in full). Kept by every change of the order
--   (partial cancellation, date change) so it never has to be rebuilt from fees.
-- * bookings.balance_due_at: UTC instant the balance is overdue (end of the due day, Vietnam time).
-- * bookings.balance_reminder_sent_at: the one reminder email, sent ReminderDaysBefore days before the due day.
-- * bookings.order_value: the order's value after changes (travellers removed, new date); NULL = total. bookings.total
--   keeps the price at booking (6b/6c never change it), so deposit orders settle against this instead.
-- * payments.purpose: full payment, deposit or balance (one row per payment already; shown as payment history).
-- Run inside the application database, after 031:
--   docker exec -i saihanh-mysql sh -c 'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysql -uroot saihanh_db' \
--     < database/migrations/032_tour_deposit.sql

ALTER TABLE bookings
  ADD COLUMN payment_plan ENUM('full', 'deposit') NOT NULL DEFAULT 'full' AFTER payment_due_at,
  ADD COLUMN deposit_amount DECIMAL(15,2) NULL AFTER payment_plan,
  ADD COLUMN balance_due DECIMAL(15,2) NOT NULL DEFAULT 0 AFTER deposit_amount,
  ADD COLUMN balance_due_at DATETIME(6) NULL COMMENT 'UTC' AFTER balance_due,
  ADD COLUMN balance_reminder_sent_at DATETIME(6) NULL COMMENT 'UTC' AFTER balance_due_at,
  ADD COLUMN order_value DECIMAL(15,2) NULL COMMENT 'Value after changes; NULL = total' AFTER balance_reminder_sent_at,
  ADD INDEX idx_bookings_balance_due_at (balance_due_at),
  ADD CONSTRAINT chk_bookings_balance_due CHECK (balance_due >= 0);

ALTER TABLE payments
  ADD COLUMN purpose ENUM('full', 'deposit', 'balance') NOT NULL DEFAULT 'full' AFTER amount;

-- The hold-expiry job cancels overdue deposit orders and logs it: a system action has no operator.
ALTER TABLE audit_logs
  MODIFY COLUMN actor_user_id BIGINT UNSIGNED NULL COMMENT 'NULL = done by the system (scheduled job)';
