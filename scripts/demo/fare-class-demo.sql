-- DỮ LIỆU DEMO, chỉ cho saihanh_public (chạy qua scripts/demo/fare-class-demo.sh, không chạy tay vào saihanh_db).
-- Hai lịch khởi hành NHỎ để nhu cầu chưa kẹp (docs/research/revenue-management.md, "Nhu cầu chưa kẹp") vượt số
-- chỗ: lịch sử mô phỏng sẵn có của hai tour cho khoảng 22 khách từ mốc 45 ngày, lịch demo chỉ có 12 và 16 chỗ.
-- Không thêm lịch sử giả (sẽ làm lệch dự báo các lịch thật của tour) và không ghi dự báo hay mức giữ chỗ: job dự báo
-- (hoặc "Tính lại dự báo") tự tính nhu cầu, tạo hạng giá và mức giữ chỗ, nên chạy lại job không làm mất hiệu ứng.
-- Mỗi lịch demo là bản sao một lịch mở bán của tour, ngày 45–60 ngày tới, điểm hẹn ghi rõ "Dữ liệu demo".
-- Chạy lại nhiều lần được: lịch đã có thì giữ (kể cả đơn), chỉ đặt lại số chỗ khi số chỗ đã giữ còn vừa.
-- Khách tối thiểu khoảng nửa số chỗ (6 và 8): nhu cầu vượt số chỗ thì không hợp lý khi lịch cùng lúc bị báo
-- "Nguy cơ thiếu khách cao"; bản sao min_guests của lịch mẫu (gần bằng số chỗ) gây ra hai nhãn mâu thuẫn đó.

SET NAMES utf8mb4;

DROP TEMPORARY TABLE IF EXISTS demo_specs;
CREATE TEMPORARY TABLE demo_specs (tour_code VARCHAR(30), marker_prefix VARCHAR(60), marker VARCHAR(255), capacity INT,
  min_guests INT);
INSERT INTO demo_specs VALUES
  ('SH-MB-008', 'Dữ liệu demo hạng giá (A)',
    'Dữ liệu demo hạng giá (A): lịch 12 chỗ, nhu cầu dự báo vượt số chỗ', 12, 6),
  ('SH-MT-016', 'Dữ liệu demo hạng giá (B)',
    'Dữ liệu demo hạng giá (B): lịch 16 chỗ, nhu cầu dự báo vượt số chỗ', 16, 8);

DROP TEMPORARY TABLE IF EXISTS demo_days;
CREATE TEMPORARY TABLE demo_days (n INT);
INSERT INTO demo_days VALUES (45), (46), (47), (48), (49), (50), (51), (52), (53), (54), (55), (56), (57), (58), (59),
  (60);

-- The newest refundable, non-demo departure of each demo tour is the template (price, branch, pickup point).
DROP TEMPORARY TABLE IF EXISTS demo_templates;
CREATE TEMPORARY TABLE demo_templates AS
SELECT s.*, (SELECT d.id FROM tour_departures d JOIN tours t ON t.id = d.tour_id
             WHERE t.code = s.tour_code AND t.status = 'published' AND d.is_non_refundable = 0
               AND NOT (COALESCE(d.meeting_point, '') LIKE CONCAT(s.marker_prefix, '%'))
             ORDER BY d.departure_date DESC, d.id DESC LIMIT 1) AS template_id
FROM demo_specs s;

-- Creates the departure once, on the first free date 45–60 days ahead.
INSERT INTO tour_departures (tour_id, operating_branch_id, departure_location_id, departure_date, return_date,
    capacity, min_guests, reserved_seats, adult_price, child_price, infant_price, is_non_refundable, status,
    sales_close_days, meeting_point, meeting_time)
SELECT t.tour_id, t.operating_branch_id, t.departure_location_id, free.day,
    free.day + INTERVAL DATEDIFF(t.return_date, t.departure_date) DAY, s.capacity, s.min_guests, 0,
    t.adult_price, t.child_price, t.infant_price, 0, 'open', 2, s.marker, t.meeting_time
FROM demo_templates s
JOIN tour_departures t ON t.id = s.template_id
JOIN LATERAL (
  SELECT MIN(CURDATE() + INTERVAL dd.n DAY) AS day FROM demo_days dd
  WHERE NOT EXISTS (SELECT 1 FROM tour_departures x WHERE x.tour_id = t.tour_id
    AND x.departure_location_id = t.departure_location_id AND x.departure_date = CURDATE() + INTERVAL dd.n DAY)
) free ON free.day IS NOT NULL
WHERE NOT EXISTS (SELECT 1 FROM tour_departures x WHERE x.tour_id = t.tour_id
  AND x.meeting_point LIKE CONCAT(s.marker_prefix, '%'));

-- An existing demo departure keeps its orders; it is resized only while its held seats still fit.
UPDATE tour_departures d JOIN tours t ON t.id = d.tour_id JOIN demo_specs s ON s.tour_code = t.code
SET d.capacity = s.capacity, d.min_guests = s.min_guests, d.meeting_point = s.marker
WHERE d.meeting_point LIKE CONCAT(s.marker_prefix, '%') AND d.reserved_seats <= s.capacity;

-- The first version of this script wrote forecasts above the seats by hand; the model never does (it caps guests
-- expected at the seats), so only those hand-written rows are removed. The next forecast run writes real ones.
DELETE f FROM departure_forecasts f JOIN tour_departures d ON d.id = f.departure_id
WHERE d.meeting_point LIKE 'Dữ liệu demo hạng giá (%' AND f.predicted > d.capacity;

SELECT d.id AS departure_id, t.code AS tour, d.departure_date, d.capacity, d.min_guests, d.reserved_seats,
  d.meeting_point
FROM tour_departures d JOIN tours t ON t.id = d.tour_id
WHERE d.meeting_point LIKE 'Dữ liệu demo hạng giá (%' ORDER BY d.id;
