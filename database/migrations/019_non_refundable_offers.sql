-- 019_non_refundable_offers.sql
-- Chính sách hủy (ROADMAP 7.2): "giá ưu đãi, hủy không hoàn tiền". Run AFTER 018.
--
-- * tour_departures.is_non_refundable: a promotional departure. Its customers may still cancel (seats go back), but
--   nothing is refunded. Departures without the flag follow the fee table in configuration (Booking:CancellationTiers).
-- * hotel_offers.is_non_refundable: a cheap room rate shown as "Không hoàn hủy". Hotel orders stay partner quotes and
--   customers still cannot cancel a paid hotel order themselves; the flag only informs the customer and the staff.
-- * The flag is copied into each order's price_snapshot when it is placed, so changing it later never changes the
--   refund of an existing order. No column is added to bookings for that.
-- * Refunds of cancelled paid orders use the refunds table from 001 (pending until staff refund VNPAY manually,
--   succeeded at once for simulated payments, which move no real money).
--
-- Existing rows get FALSE: they keep the normal fee table. Not re-runnable (ADD COLUMN fails the second time).

SET NAMES utf8mb4;

ALTER TABLE tour_departures
  ADD COLUMN is_non_refundable BOOLEAN NOT NULL DEFAULT FALSE AFTER infant_price;

ALTER TABLE hotel_offers
  ADD COLUMN is_non_refundable BOOLEAN NOT NULL DEFAULT FALSE;
