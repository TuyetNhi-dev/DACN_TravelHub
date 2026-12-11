-- 013_itinerary_return_home.sql
-- Ngày cuối của 50 tour TOUR001–TOUR050 (seed 002) ghi "kết thúc hành trình tại {điểm đến}" trong khi khách khởi
-- hành từ thành phố khác (vd #32 đi từ TP. Hồ Chí Minh nhưng "kết thúc tại Hà Nội"): khách không được đưa về.
-- Sửa thành "đoàn về {nơi khởi hành}, kết thúc hành trình", giữ nguyên các hoạt động đứng trước; ngày cuối chỉ có
-- "Trả phòng" thì tiêu đề thành "Trả phòng, về {nơi khởi hành}". Nơi khởi hành lấy từ lịch khởi hành của tour, chỉ
-- áp dụng cho tour có đúng MỘT nơi khởi hành. Chạy lại được: dòng đã sửa không còn khớp mẫu "kết thúc hành trình tại".
SET NAMES utf8mb4;
START TRANSACTION;

UPDATE tour_itinerary_days d
JOIN (
  SELECT td.tour_id, MIN(l.name) AS home
  FROM tour_departures td
  JOIN locations l ON l.id = td.departure_location_id
  GROUP BY td.tour_id
  HAVING COUNT(DISTINCT td.departure_location_id) = 1
) h ON h.tour_id = d.tour_id
SET d.title = IF(d.title = 'Trả phòng', CONCAT('Trả phòng, về ', h.home), d.title),
    d.description = CONCAT(SUBSTRING_INDEX(d.description, 'kết thúc hành trình tại ', 1),
      'đoàn về ', h.home, ', kết thúc hành trình.')
WHERE d.description LIKE '%kết thúc hành trình tại %'
  AND d.description NOT LIKE CONCAT('%kết thúc hành trình tại ', h.home, '.');

COMMIT;
