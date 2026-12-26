-- 031_demand_forecast.sql
-- Demand forecasting per departure (docs/forecast-theory.md). Two tables, nothing else changes:
-- * departure_booking_history: booking curves of past departures (cumulative paid guests N days before leaving).
--   Simulated rows (is_simulated = 1) feed the demo model only; no fake orders or payments are created, so
--   revenue and statistics stay true. The seed (database/seeds/forecast-history.mjs) goes into saihanh_public only.
-- * departure_forecasts: one row per departure per run of the forecast job; the newest row is the current forecast.
-- Run inside the application database, after 030:
--   docker exec -i saihanh-mysql sh -c 'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysql -uroot saihanh_db' \
--     < database/migrations/031_demand_forecast.sql

CREATE TABLE departure_booking_history (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  tour_id BIGINT UNSIGNED NOT NULL,
  departure_date DATE NOT NULL,
  capacity INT UNSIGNED NOT NULL,
  min_guests INT UNSIGNED NOT NULL,
  days_before SMALLINT UNSIGNED NOT NULL COMMENT 'Days before departure_date (0 = the day it left)',
  cumulative_paid INT UNSIGNED NOT NULL COMMENT 'Paid guests (adults + children) booked by then',
  is_simulated TINYINT(1) NOT NULL DEFAULT 1,
  CONSTRAINT fk_booking_history_tour FOREIGN KEY (tour_id) REFERENCES tours (id),
  CONSTRAINT uq_booking_history_point UNIQUE (tour_id, departure_date, days_before, is_simulated),
  CHECK (cumulative_paid <= capacity)
) ENGINE=InnoDB;

CREATE TABLE departure_forecasts (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  departure_id BIGINT UNSIGNED NOT NULL,
  computed_at DATETIME(6) NOT NULL COMMENT 'UTC',
  method VARCHAR(20) NOT NULL COMMENT 'naive | pickup | seasonal',
  predicted DECIMAL(7,2) NULL COMMENT 'NULL when there was not enough history to forecast',
  low INT UNSIGNED NULL,
  high INT UNSIGNED NULL,
  risk VARCHAR(10) NULL COMMENT 'high | medium | low: chance of ending under min_guests',
  risk_probability DECIMAL(5,4) NULL,
  paid_now INT UNSIGNED NOT NULL,
  days_before SMALLINT UNSIGNED NOT NULL,
  basis VARCHAR(20) NULL COMMENT 'History used: tour | region_duration | all',
  trained_on_simulated TINYINT(1) NOT NULL DEFAULT 0,
  CONSTRAINT fk_departure_forecasts_departure FOREIGN KEY (departure_id) REFERENCES tour_departures (id),
  INDEX idx_departure_forecasts_latest (departure_id, computed_at)
) ENGINE=InnoDB;
