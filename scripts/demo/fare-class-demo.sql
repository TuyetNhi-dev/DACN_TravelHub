-- DỮ LIỆU DEMO, chỉ cho saihanh_public (chạy qua scripts/demo/fare-class-demo.sh, không chạy tay vào saihanh_db).
-- Hai lịch khởi hành có dự báo VƯỢT số chỗ, để thấy hạng giá rẻ bị đóng vì giới hạn (docs/research/
-- revenue-management.md). Lịch thật hiện có cầu dưới cung nên giới hạn ít khi bị chạm. Mỗi lịch demo:
-- * là bản sao một lịch mở bán của tour, ngày khởi hành 45–60 ngày tới, điểm hẹn ghi rõ "Dữ liệu demo";
-- * có một dòng dự báo giả định (trained_on_simulated = 1) và ba hạng giá mặc định với mức giữ chỗ đúng như
--   FarePlanner tính cho dự báo đó khi chưa bán chỗ nào (khóa bằng FarePlannerTests.Demo_departures_...).
-- Chạy lại nhiều lần được: lịch đã có thì giữ nguyên (kể cả đơn đã đặt), chỉ ghi lại dự báo và hạng giá.
-- "Tính lại dự báo" (hoặc job 2 giờ sáng) thay dự báo demo bằng dự báo thật: chạy lại script trước buổi demo.

SET NAMES utf8mb4;

DROP TEMPORARY TABLE IF EXISTS demo_specs;
CREATE TEMPORARY TABLE demo_specs (
  tour_code VARCHAR(30), marker VARCHAR(255), capacity INT, predicted DECIMAL(7,2), low INT, high INT,
  saver_level INT, super_level INT
);
INSERT INTO demo_specs VALUES
  ('SH-MB-008', 'Dữ liệu demo hạng giá (A): dự báo 34 khách cho 20 chỗ, hạng Siêu tiết kiệm đóng', 20, 34, 28, 40, 8, 20),
  ('SH-MT-016', 'Dữ liệu demo hạng giá (B): dự báo 32 khách cho 25 chỗ, Siêu tiết kiệm còn cho nhóm tối đa 5', 25, 32,
    26, 38, 7, 20);

DROP TEMPORARY TABLE IF EXISTS demo_days;
CREATE TEMPORARY TABLE demo_days (n INT);
INSERT INTO demo_days VALUES (45), (46), (47), (48), (49), (50), (51), (52), (53), (54), (55), (56), (57), (58), (59),
  (60);

-- The newest refundable departure of each demo tour is the template (price, branch, pickup point).
DROP TEMPORARY TABLE IF EXISTS demo_templates;
CREATE TEMPORARY TABLE demo_templates AS
SELECT s.*, (SELECT d.id FROM tour_departures d JOIN tours t ON t.id = d.tour_id
             WHERE t.code = s.tour_code AND t.status = 'published' AND d.is_non_refundable = 0
               AND NOT (d.meeting_point <=> s.marker)
             ORDER BY d.departure_date DESC, d.id DESC LIMIT 1) AS template_id
FROM demo_specs s;

-- Creates the departure once, on the first free date 45–60 days ahead.
INSERT INTO tour_departures (tour_id, operating_branch_id, departure_location_id, departure_date, return_date,
    capacity, min_guests, reserved_seats, adult_price, child_price, infant_price, is_non_refundable, status,
    sales_close_days, meeting_point, meeting_time)
SELECT t.tour_id, t.operating_branch_id, t.departure_location_id, free.day,
    free.day + INTERVAL DATEDIFF(t.return_date, t.departure_date) DAY, s.capacity, t.min_guests, 0, t.adult_price,
    t.child_price, t.infant_price, 0, 'open', 2, s.marker, t.meeting_time
FROM demo_templates s
JOIN tour_departures t ON t.id = s.template_id
JOIN LATERAL (
  SELECT MIN(CURDATE() + INTERVAL dd.n DAY) AS day FROM demo_days dd
  WHERE NOT EXISTS (SELECT 1 FROM tour_departures x WHERE x.tour_id = t.tour_id
    AND x.departure_location_id = t.departure_location_id AND x.departure_date = CURDATE() + INTERVAL dd.n DAY)
) free ON free.day IS NOT NULL
WHERE NOT EXISTS (SELECT 1 FROM tour_departures x WHERE x.tour_id = t.tour_id AND x.meeting_point = s.marker);

DROP TEMPORARY TABLE IF EXISTS demo_departures;
CREATE TEMPORARY TABLE demo_departures AS
SELECT d.id, d.departure_date, s.predicted, s.low, s.high, s.saver_level, s.super_level
FROM demo_specs s JOIN tour_departures d ON d.meeting_point = s.marker;

DELETE f FROM departure_forecasts f JOIN demo_departures d ON d.id = f.departure_id;
INSERT INTO departure_forecasts (departure_id, computed_at, method, predicted, low, high, risk, risk_probability,
    paid_now, days_before, basis, trained_on_simulated)
SELECT d.id, UTC_TIMESTAMP(6), 'pickup', d.predicted, d.low, d.high, 'low', 0, 0,
    DATEDIFF(d.departure_date, CURDATE()), 'tour', 1
FROM demo_departures d;

-- The default classes (RevenueManagement:FareClasses): 100% to the cut-off, 85% to D-14, 70% to D-30; demand
-- shares 30/40/30 (an assumption, see the report).
DELETE c FROM departure_fare_classes c JOIN demo_departures d ON d.id = c.departure_id;
-- One statement per class: MySQL cannot open a temporary table twice in one query.
INSERT INTO departure_fare_classes (departure_id, fare_class, class_rank, price_ratio, sales_until_days,
    protection_level, forecast_demand, computed_at)
SELECT d.id, 'standard', 0, 1.0000, NULL, 0, d.predicted * 0.30, UTC_TIMESTAMP(6) FROM demo_departures d;
INSERT INTO departure_fare_classes (departure_id, fare_class, class_rank, price_ratio, sales_until_days,
    protection_level, forecast_demand, computed_at)
SELECT d.id, 'saver', 1, 0.8500, 14, d.saver_level, d.predicted * 0.40, UTC_TIMESTAMP(6) FROM demo_departures d;
INSERT INTO departure_fare_classes (departure_id, fare_class, class_rank, price_ratio, sales_until_days,
    protection_level, forecast_demand, computed_at)
SELECT d.id, 'super_saver', 2, 0.7000, 30, d.super_level, d.predicted * 0.30, UTC_TIMESTAMP(6)
FROM demo_departures d;

SELECT d.id AS departure_id, t.code AS tour, d.departure_date, d.capacity, d.reserved_seats, d.meeting_point
FROM demo_departures x JOIN tour_departures d ON d.id = x.id JOIN tours t ON t.id = d.tour_id ORDER BY d.id;
