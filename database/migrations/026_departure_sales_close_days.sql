-- 026_departure_sales_close_days.sql
-- Sales of a departure close this many days before it leaves, so the operator has time to finalise the group:
-- a departure is on sale while departure_date - today (Vietnam date) > sales_close_days. Default 2, allowed 0-30.
-- 0 keeps the old rule (sold until the day before departure). Existing departures get the default.
-- Run inside the application database, after 025:
--   docker exec -i saihanh-mysql sh -c 'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysql -uroot saihanh_db' \
--     < database/migrations/026_departure_sales_close_days.sql

ALTER TABLE tour_departures
  ADD COLUMN sales_close_days TINYINT UNSIGNED NOT NULL DEFAULT 2
    COMMENT 'Days before departure_date when sales close (on sale while departure_date - today > this)'
    AFTER min_guests,
  ADD CONSTRAINT chk_tour_departures_sales_close_days CHECK (sales_close_days BETWEEN 0 AND 30);
