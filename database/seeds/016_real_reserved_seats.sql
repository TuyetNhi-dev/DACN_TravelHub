-- 016_real_reserved_seats.sql
-- Seed 010 ghi reserved_seats là "số chỗ đã bán giả lập" không có đơn nào đứng sau, để trang có lịch "Còn 1–4 chỗ".
-- Hệ thống hứa số chỗ là thật (giữ chỗ bằng UPDATE có điều kiện), nên số bịa này mâu thuẫn với chính nó: danh sách
-- đoàn ít khách hơn số chỗ đã giữ, thống kê lấp đầy sai. Seed này đặt reserved_seats của các lịch tour SH-* bằng
-- đúng số chỗ (người lớn + trẻ em) của các đơn còn giữ chỗ (pending, confirmed, completed) trên lịch đó.
-- Chỉ hạ, không bao giờ tăng; lịch tour khác (SEA*, TOUR0*) không đổi. Chạy SAU khi các đơn hiện có đã nằm trong DB;
-- chạy lại được (lần sau không còn gì để hạ). Seed demo 000 trả chỗ bằng phép trừ theo đơn, vẫn đúng sau seed này.
SET NAMES utf8mb4;
START TRANSACTION;

UPDATE tour_departures d
JOIN tours t ON t.id = d.tour_id
LEFT JOIN (
  SELECT td.tour_departure_id AS id, SUM(td.adult_count + td.child_count) AS seats
  FROM tour_booking_details td
  JOIN booking_items i ON i.id = td.booking_item_id
  WHERE i.status IN ('pending', 'confirmed', 'completed')
  GROUP BY td.tour_departure_id
) booked ON booked.id = d.id
SET d.reserved_seats = COALESCE(booked.seats, 0)
WHERE t.code LIKE 'SH-%' AND d.reserved_seats > COALESCE(booked.seats, 0);

SELECT ROW_COUNT() AS departures_lowered;
COMMIT;
