-- 034_unconstrained_demand.sql
-- Unconstrained demand next to the forecast (docs/research/revenue-management.md, "Nhu cầu chưa kẹp"). predicted /
-- low / high stay "guests expected" = min(demand, capacity) for the warnings and the chart; demand / demand_low /
-- demand_high are the same pickup model without the capacity cap, read by the nightly fare plan (EMSR-b). NULL for
-- rows written before this migration; the plan then falls back to predicted.
-- Run inside the application database, after 033 (take a backup first):
--   docker exec saihanh-mysql sh -c 'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysqldump -uroot --single-transaction \
--     --routines saihanh_db' > .local/saihanh_db_before_034_$(date +%Y%m%d-%H%M%S).sql
--   docker exec -i saihanh-mysql sh -c 'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysql -uroot saihanh_db' \
--     < database/migrations/034_unconstrained_demand.sql

ALTER TABLE departure_forecasts
  ADD COLUMN demand DECIMAL(7,2) NULL COMMENT 'Unconstrained demand (no capacity cap); NULL before 034' AFTER high,
  ADD COLUMN demand_low INT UNSIGNED NULL AFTER demand,
  ADD COLUMN demand_high INT UNSIGNED NULL AFTER demand_low;
