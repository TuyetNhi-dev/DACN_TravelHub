-- 030_date_change.sql
-- "Đổi ngày khởi hành" (plan-biz-6, 6c): a date change row in booking_changes records the departure the order left
-- and the one it moved to. Both stay NULL on partial cancellations.
-- Run inside the application database, after 029:
--   docker exec -i saihanh-mysql sh -c 'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysql -uroot saihanh_db' \
--     < database/migrations/030_date_change.sql

ALTER TABLE booking_changes
  ADD COLUMN from_departure_id BIGINT UNSIGNED NULL AFTER refund_id,
  ADD COLUMN to_departure_id BIGINT UNSIGNED NULL AFTER from_departure_id,
  ADD CONSTRAINT fk_booking_changes_from_departure FOREIGN KEY (from_departure_id) REFERENCES tour_departures (id),
  ADD CONSTRAINT fk_booking_changes_to_departure FOREIGN KEY (to_departure_id) REFERENCES tour_departures (id);
