-- 033_fare_classes.sql
-- Revenue management (docs/research/revenue-management.md): fare classes per departure with a last purchase day,
-- and nested protection levels recomputed every night by the forecast job (EMSR-b on the demand still to come).
-- * departure_fare_classes: one row per departure and class, copied from RevenueManagement:FareClasses when the job
--   first sees an on-sale departure (non-refundable departures get none and keep their single price). price_ratio and
--   sales_until_days stay with the departure, so a later change of the settings never reprices it.
--   protection_level = seats kept for the dearer classes than this one (0 for the dearest).
-- * bookings.fare_class: the class the order bought; every existing order (and every hotel or flight order) is
--   'standard'. Seats are sold by class only when RevenueManagement:FareClassesEnabled is true.
-- Run inside the application database, after 032 (take a backup first):
--   docker exec saihanh-mysql sh -c 'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysqldump -uroot --single-transaction \
--     --routines saihanh_db' > .local/saihanh_db_before_033_$(date +%Y%m%d-%H%M%S).sql
--   docker exec -i saihanh-mysql sh -c 'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysql -uroot saihanh_db' \
--     < database/migrations/033_fare_classes.sql

CREATE TABLE departure_fare_classes (
  departure_id BIGINT UNSIGNED NOT NULL,
  fare_class VARCHAR(20) NOT NULL COMMENT 'Code from RevenueManagement:FareClasses, e.g. standard',
  class_rank TINYINT UNSIGNED NOT NULL COMMENT '0 = dearest',
  price_ratio DECIMAL(5,4) NOT NULL COMMENT 'Of the departure fares (adult, child); infants keep their fare',
  sales_until_days SMALLINT UNSIGNED NULL COMMENT 'On sale while days before departure >= this; NULL = to cut-off',
  protection_level INT UNSIGNED NOT NULL DEFAULT 0 COMMENT 'Seats kept for the dearer classes',
  forecast_demand DECIMAL(7,2) NULL COMMENT 'Demand still to come for this class at the last computation',
  computed_at DATETIME(6) NULL COMMENT 'UTC; NULL = never computed',
  PRIMARY KEY (departure_id, fare_class),
  UNIQUE KEY uq_departure_fare_classes_rank (departure_id, class_rank),
  CONSTRAINT fk_departure_fare_classes_departure FOREIGN KEY (departure_id) REFERENCES tour_departures (id)
    ON DELETE CASCADE,
  CONSTRAINT chk_departure_fare_classes_ratio CHECK (price_ratio > 0 AND price_ratio <= 1)
);

ALTER TABLE bookings
  ADD COLUMN fare_class VARCHAR(20) NOT NULL DEFAULT 'standard' COMMENT 'Fare class bought (tours)' AFTER order_value;
