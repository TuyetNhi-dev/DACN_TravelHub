-- 000_reset_demo.sql
-- =============================================================================================================
-- CHỈ DÙNG CHO DB LOCAL (MySQL Docker saihanh_db, hoặc saihanh_public của bản công khai qua tunnel).
-- KHÔNG chạy trên database dùng chung hay production.
-- =============================================================================================================
-- Xóa dữ liệu do 001_demo_operations.sql tạo ra, để chạy lại seed demo vào ngày khác:
--   - đơn có mã bắt đầu bằng "DEMO-";
--   - tài khoản demo có email dạng demo…@saihanh.example (tên miền dành riêng, không thuộc ai) và mọi dữ liệu
--     của chúng, kể cả đơn tạo thêm trên web trong buổi demo (ví dụ đơn giữ chỗ);
--   - đúng 3 mã giảm giá demo: DEMOGIAM10, DEMO500K, DEMOFLASH15;
--   - lịch khởi hành do seed demo tạo, nhận ra bằng cancel_reason bắt đầu bằng "[DEMO]". Đổi trạng thái lịch đó
--     trong admin sẽ xóa dấu này, khi đó reset giữ lại lịch và in ra để xóa tay.
-- Lịch khởi hành thật chỉ được trả lại số chỗ mà đơn demo đang giữ. Không đụng tới tour, khách sạn, chuyến bay hay tài
-- khoản khác. Nhật ký audit_logs được giữ nguyên (nhật ký thao tác không bị xóa).
-- Ba tài khoản nhân viên demo (nhanvien.hn@, quanly.hn@, quantri@saihanh.example) được GIỮ LẠI: audit_logs trỏ tới họ;
-- 001 không tạo lại khi đã có.
-- Sáng ngày demo: chạy file này rồi 001_demo_operations.sql.
--
-- Chạy trong một transaction: lỗi ở bất kỳ câu nào (ví dụ một bảng còn tham chiếu tới dữ liệu demo) thì client
-- dừng và không có gì bị xóa.
--   docker exec -i saihanh-mysql sh -c 'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysql -uroot saihanh_db' \
--     < database/seeds/demo/000_reset_demo.sql

SET NAMES utf8mb4;

DROP PROCEDURE IF EXISTS demo_guard;
DELIMITER //
CREATE PROCEDURE demo_guard(IN passed BOOLEAN, IN message VARCHAR(255))
BEGIN
  IF passed IS NULL OR NOT passed THEN
    SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = message;
  END IF;
END//
DELIMITER ;

-- saihanh_public: schema riêng của bản công khai qua tunnel (scripts/demo/init-public-db.sh).
CALL demo_guard(DATABASE() IN ('saihanh_db', 'saihanh_public'),
  'Dừng: chỉ chạy trên DB local saihanh_db hoặc saihanh_public.');
DROP PROCEDURE demo_guard;
-- Helpers 001_demo_operations.sql leaves behind when it stops on an error.
DROP PROCEDURE IF EXISTS demo_departure;
DROP PROCEDURE IF EXISTS demo_tour_booking;
DROP PROCEDURE IF EXISTS demo_status_departure;

START TRANSACTION;

CREATE TEMPORARY TABLE demo_users AS
  SELECT id FROM users WHERE email LIKE 'demo%@saihanh.example';
CREATE TEMPORARY TABLE demo_bookings AS
  SELECT id FROM bookings
  WHERE booking_code LIKE 'DEMO-%' OR customer_id IN (SELECT id FROM demo_users);
CREATE TEMPORARY TABLE demo_items AS
  SELECT id FROM booking_items WHERE booking_id IN (SELECT id FROM demo_bookings);

-- For the person running the reset: real departures demo orders used are kept (only their seats are released).
SELECT DISTINCT d.id AS kept_departure, t.code, d.departure_date, d.status
FROM tour_booking_details td
JOIN booking_items i ON i.id = td.booking_item_id
JOIN tour_departures d ON d.id = td.tour_departure_id
JOIN tours t ON t.id = d.tour_id
WHERE i.id IN (SELECT id FROM demo_items) AND (d.cancel_reason IS NULL OR d.cancel_reason NOT LIKE '[DEMO]%');

-- Seats still held by demo tour orders go back to their departures before the orders disappear.
UPDATE tour_departures d
JOIN (
  SELECT td.tour_departure_id, SUM(i.quantity) AS seats
  FROM tour_booking_details td
  JOIN booking_items i ON i.id = td.booking_item_id
  WHERE i.id IN (SELECT id FROM demo_items) AND i.status IN ('pending', 'confirmed', 'completed')
  GROUP BY td.tour_departure_id
) held ON held.tour_departure_id = d.id
SET d.reserved_seats = d.reserved_seats - held.seats;

DELETE FROM passenger_check_ins WHERE booking_item_id IN (SELECT id FROM demo_items);
DELETE FROM tour_tickets WHERE booking_item_id IN (SELECT id FROM demo_items);
DELETE FROM booking_passengers WHERE booking_item_id IN (SELECT id FROM demo_items);
DELETE FROM tour_booking_details WHERE booking_item_id IN (SELECT id FROM demo_items);
DELETE FROM hotel_booking_details WHERE booking_item_id IN (SELECT id FROM demo_items);
DELETE FROM flight_booking_details WHERE booking_item_id IN (SELECT id FROM demo_items);
DELETE FROM reviews WHERE booking_item_id IN (SELECT id FROM demo_items);
DELETE FROM refunds
  WHERE booking_item_id IN (SELECT id FROM demo_items)
     OR payment_id IN (SELECT id FROM payments WHERE booking_id IN (SELECT id FROM demo_bookings));
DELETE FROM payments WHERE booking_id IN (SELECT id FROM demo_bookings);
DELETE FROM promotion_redemptions WHERE booking_id IN (SELECT id FROM demo_bookings);
DELETE FROM booking_notes WHERE booking_id IN (SELECT id FROM demo_bookings);
DELETE FROM booking_items WHERE id IN (SELECT id FROM demo_items);
DELETE FROM bookings WHERE id IN (SELECT id FROM demo_bookings);

DELETE FROM user_role_assignments WHERE user_id IN (SELECT id FROM demo_users);
DELETE FROM cart_items WHERE user_id IN (SELECT id FROM demo_users);
DELETE FROM favorites WHERE user_id IN (SELECT id FROM demo_users);
DELETE FROM email_verification_tokens WHERE user_id IN (SELECT id FROM demo_users);
DELETE FROM price_alert_notifications
  WHERE price_alert_id IN (SELECT id FROM price_alerts WHERE user_id IN (SELECT id FROM demo_users));
DELETE FROM price_alerts WHERE user_id IN (SELECT id FROM demo_users);
DELETE FROM chat_messages
  WHERE conversation_id IN (SELECT id FROM chat_conversations WHERE user_id IN (SELECT id FROM demo_users));
DELETE FROM chat_conversations WHERE user_id IN (SELECT id FROM demo_users);
DELETE FROM ai_itineraries WHERE user_id IN (SELECT id FROM demo_users);
DELETE FROM reviews WHERE customer_id IN (SELECT id FROM demo_users);
DELETE FROM users WHERE id IN (SELECT id FROM demo_users);

-- Departures the seed created. A real customer booking on one of them makes this fail (foreign key): nothing is
-- deleted and the reset reports the error.
DELETE FROM tour_departure_suppliers
  WHERE departure_id IN (SELECT id FROM tour_departures WHERE cancel_reason LIKE '[DEMO]%');
DELETE FROM tour_departures WHERE cancel_reason LIKE '[DEMO]%';

DELETE FROM promotion_targets
  WHERE promotion_id IN (SELECT id FROM promotions WHERE code IN ('DEMOGIAM10', 'DEMO500K', 'DEMOFLASH15'));
DELETE FROM promotions WHERE code IN ('DEMOGIAM10', 'DEMO500K', 'DEMOFLASH15');

DROP TEMPORARY TABLE demo_items;
DROP TEMPORARY TABLE demo_bookings;
DROP TEMPORARY TABLE demo_users;

COMMIT;
