-- 018_tour_infants.sql
-- Giá em bé (ROADMAP 7.1, 7.1b). Run AFTER 017.
--
-- Rules agreed for this migration:
-- * An infant is under 2 years old on the departure date (checked by the API from booking_passengers.birth_date,
--   which becomes required for infants). passenger_type already allows 'infant' since 001.
-- * Infants travel on an adult's lap: they do NOT take a seat. tour_departures.reserved_seats and
--   booking_items.quantity keep counting adults + children only, so releasing seats stays unchanged.
-- * At most one infant per adult (CHECKs below; the API checks the same rule first and answers 400).
-- * tour_departures.infant_price NULL means the departure does not accept infants. It is never read as 0 or as the
--   child price: the API rejects infants on such a departure.
-- * cart_items.infant_price_seen is the price the customer saw, kept only to warn "giá đã thay đổi"
--   (same purpose as adult_price_seen / child_price_seen in 013).
--
-- Existing rows get infant_count = 0 and infant_price NULL, i.e. no infants, which is what they were.
-- Not re-runnable (ADD COLUMN fails the second time); run once per database.

SET NAMES utf8mb4;

ALTER TABLE tour_departures
  ADD COLUMN infant_price DECIMAL(15,2) NULL AFTER child_price,
  ADD CONSTRAINT chk_tour_departures_infant_price CHECK (infant_price IS NULL OR infant_price >= 0);

ALTER TABLE tour_booking_details
  ADD COLUMN infant_count SMALLINT UNSIGNED NOT NULL DEFAULT 0 AFTER child_count,
  ADD CONSTRAINT chk_tour_booking_details_infants CHECK (infant_count <= adult_count);

ALTER TABLE cart_items
  ADD COLUMN infant_count SMALLINT UNSIGNED NOT NULL DEFAULT 0 AFTER child_count,
  ADD COLUMN infant_price_seen DECIMAL(15,2) NULL AFTER child_price_seen,
  ADD CONSTRAINT chk_cart_items_infants CHECK (infant_count <= adult_count),
  ADD CONSTRAINT chk_cart_items_infant_price CHECK (infant_price_seen IS NULL OR infant_price_seen >= 0);
