-- 029_partial_cancel.sql
-- Changes to a paid tour order after booking (plan-biz-6, 6b and 6c):
--   * booking_passengers.cancelled_at / cancelled_by_user_id: a traveller staff removed from the order. The row is
--     kept for the record; group list, check-in, ticket and order pages read only travellers still on the order.
--   * booking_changes: one row per change (partial cancellation now, date change in 6c), with the seats it moved,
--     the money it returned (amount_delta < 0) and the fee kept, the refund it queued, the line the customer reads
--     (summary) and the staff reason (internal).
-- Run inside the application database, after 028:
--   docker exec -i saihanh-mysql sh -c 'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysql -uroot saihanh_db' \
--     < database/migrations/029_partial_cancel.sql

ALTER TABLE booking_passengers
  ADD COLUMN cancelled_at DATETIME(6) NULL COMMENT 'UTC; removed from the order by staff',
  ADD COLUMN cancelled_by_user_id BIGINT UNSIGNED NULL,
  ADD CONSTRAINT fk_booking_passengers_cancelled_by FOREIGN KEY (cancelled_by_user_id) REFERENCES users (id);

CREATE TABLE booking_changes (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  booking_id BIGINT UNSIGNED NOT NULL,
  change_type ENUM('partial_cancel', 'date_change') NOT NULL,
  seats_delta INT NOT NULL DEFAULT 0 COMMENT 'Seats the change took (+) or gave back (-) on the departure',
  amount_delta DECIMAL(15,2) NOT NULL DEFAULT 0 COMMENT 'Money returned to the customer is negative',
  fee_amount DECIMAL(15,2) NOT NULL DEFAULT 0,
  refund_id BIGINT UNSIGNED NULL,
  summary VARCHAR(500) NOT NULL COMMENT 'What happened, as the customer reads it',
  reason VARCHAR(500) NULL COMMENT 'Staff reason, internal',
  created_by_user_id BIGINT UNSIGNED NULL,
  created_at DATETIME(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6) COMMENT 'UTC',
  CONSTRAINT fk_booking_changes_booking FOREIGN KEY (booking_id) REFERENCES bookings (id),
  CONSTRAINT fk_booking_changes_refund FOREIGN KEY (refund_id) REFERENCES refunds (id),
  CONSTRAINT fk_booking_changes_created_by FOREIGN KEY (created_by_user_id) REFERENCES users (id),
  INDEX idx_booking_changes_booking (booking_id, created_at)
) ENGINE=InnoDB;
