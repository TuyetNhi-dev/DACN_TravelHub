-- 015_hotel_names.sql
-- Tên 100 khách sạn mẫu của seed 002 ("TravelHub {Riverside|Ocean|Garden|Central|Boutique} {thành phố} (DEMO)"):
-- bỏ tiền tố "TravelHub" (tên cũ của dự án, lệch thương hiệu SàiHành, và SàiHành là đại lý chứ không sở hữu khách
-- sạn), và đổi "Ocean" thành "Lotus" ở 10 nơi không có biển (Đà Lạt, Sa Pa, Hà Giang…). Giữ hậu tố "(DEMO)" và mô tả
-- "Tên khách sạn giả lập": đây vẫn là dữ liệu mô phỏng. Đổi cả tên đối tác (partners) của từng khách sạn.
-- Đơn cũ không đổi: tên khách sạn trên đơn nằm trong price_snapshot lúc đặt.
-- Chạy lại được: chỉ đổi tên còn khớp mẫu cũ.
SET NAMES utf8mb4;
START TRANSACTION;

UPDATE hotels h
JOIN locations l ON l.id = h.location_id
SET h.name = CONCAT('Lotus ', SUBSTRING(h.name, LENGTH('TravelHub Ocean ') + 1))
WHERE h.name LIKE 'TravelHub Ocean %'
  AND l.name IN ('TP. Hồ Chí Minh', 'Hà Nội', 'Đà Lạt', 'Sa Pa', 'Huế', 'Cần Thơ', 'Ninh Bình', 'Hà Giang',
    'An Giang', 'Buôn Ma Thuột');

UPDATE hotels SET name = SUBSTRING(name, LENGTH('TravelHub ') + 1) WHERE name LIKE 'TravelHub %';

-- A hotel's partner carries the same name.
UPDATE partners p
JOIN hotels h ON h.partner_id = p.id
SET p.name = h.name
WHERE p.partner_type = 'hotel' AND p.name LIKE 'TravelHub %';

COMMIT;

SELECT SUBSTRING_INDEX(name, ' ', 1) AS template, COUNT(*) AS hotels FROM hotels GROUP BY template ORDER BY template;
SELECT COUNT(*) AS names_still_travelhub FROM hotels WHERE name LIKE 'TravelHub%';
