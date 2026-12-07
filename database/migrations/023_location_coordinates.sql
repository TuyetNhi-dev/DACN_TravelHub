-- 023_location_coordinates.sql
-- Adds destination coordinates so the tour page and the assistant can show the weather (Open-Meteo needs lat/lon).
-- Nullable: a location without coordinates simply shows no weather. Values come from seeds/011.
-- Run AFTER 022 on the operator-selected database.

ALTER TABLE locations
  ADD COLUMN latitude DECIMAL(9,6) NULL AFTER location_type,
  ADD COLUMN longitude DECIMAL(9,6) NULL AFTER latitude,
  ADD CONSTRAINT chk_locations_latitude CHECK (latitude IS NULL OR latitude BETWEEN -90 AND 90),
  ADD CONSTRAINT chk_locations_longitude CHECK (longitude IS NULL OR longitude BETWEEN -180 AND 180);
