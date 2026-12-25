-- 002_demo_stats.sql
-- =============================================================================================================
-- CHỈ DÙNG CHO DB LOCAL. DỮ LIỆU MÔ PHỎNG cho trang thống kê admin (/admin/thong-ke), không phải đơn hàng thật.
-- =============================================================================================================
-- Tạo 28 đơn tour DEMO-S001…DEMO-S028 của 4 khách demo (seed 001), rải trong 58 ngày gần đây và trên 4 chi nhánh,
-- để biểu đồ có số liệu cả kỳ này (30 ngày) lẫn kỳ trước (so sánh %):
--   HN 10 đơn · HCM 8 · ĐN 5 · CT 5; 21 đã thanh toán (simulated, VNPAY, SePay), 3 đã thanh toán rồi hủy và hoàn tiền
--   (phí 10%), 4 hủy vì quá hạn giữ chỗ.
-- Lịch khởi hành: lịch THẬT đang mở của từng chi nhánh, từ hôm nay + 5 tới + 90 ngày, còn ít nhất 6 chỗ (không tạo
-- lịch mới). Đơn đã thanh toán giữ chỗ trên lịch đó; 000_reset_demo.sql trả lại chỗ và xóa các đơn này (mã "DEMO-",
-- khách demo…@saihanh.example).
-- Chạy lại khi đã có DEMO-S… thì không làm gì (không nhân đôi). Thứ tự sáng ngày demo:
--   000_reset_demo.sql → 001_demo_operations.sql → 002_demo_stats.sql → scripts/demo/set-demo-password.sh
-- (001 tạo lại khách demo với hash cũ trong file, nên phải đặt lại mật khẩu demo sau cùng; xem docs/BAN-GIAO.md).
--   docker exec -i saihanh-mysql sh -c 'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysql -uroot saihanh_db' \
--     < database/seeds/demo/002_demo_stats.sql

SET NAMES utf8mb4;

SET @today = DATE(CONVERT_TZ(UTC_TIMESTAMP(), '+00:00', '+07:00'));
SET @now = UTC_TIMESTAMP(6);
-- Same text as BookingSnapshots on the backend.
SET @tour_terms = 'Chỗ được giữ cho đơn này. Nhân viên SàiHành sẽ liên hệ để xác nhận và hướng dẫn thanh toán.';

DROP PROCEDURE IF EXISTS demo_guard;
DROP PROCEDURE IF EXISTS demo_stats_booking;
DROP PROCEDURE IF EXISTS demo_stats_seed;
DELIMITER //
CREATE PROCEDURE demo_guard(IN passed BOOLEAN, IN message VARCHAR(255))
BEGIN
  IF passed IS NULL OR NOT passed THEN
    SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = message;
  END IF;
END//

-- One tour order the way BookingService writes it (adults only). p_kind: 'paid' (confirmed, seats held), 'expired'
-- (cancelled unpaid hold) or 'refunded' (paid, cancelled p_refund_days_ago days ago with a 10% fee).
CREATE PROCEDURE demo_stats_booking(IN p_code VARCHAR(50), IN p_customer BIGINT UNSIGNED,
  IN p_departure BIGINT UNSIGNED, IN p_adults INT, IN p_kind VARCHAR(10), IN p_provider VARCHAR(20),
  IN p_days_ago INT, IN p_refund_days_ago INT)
BEGIN
  DECLARE v_title, v_tour_code, v_from VARCHAR(255);
  DECLARE v_branch, v_booking, v_item, v_payment BIGINT UNSIGNED;
  DECLARE v_start, v_end DATE;
  DECLARE v_adult, v_total DECIMAL(15,2);
  DECLARE v_name VARCHAR(160);
  DECLARE v_phone VARCHAR(30);
  DECLARE v_email VARCHAR(254);
  DECLARE v_created DATETIME(6) DEFAULT @now - INTERVAL p_days_ago DAY - INTERVAL MOD(p_days_ago * 37, 600) MINUTE;
  DECLARE v_n INT DEFAULT 1;

  SELECT t.title, t.code, l.name, d.operating_branch_id, d.departure_date, d.return_date, d.adult_price
    INTO v_title, v_tour_code, v_from, v_branch, v_start, v_end, v_adult
  FROM tour_departures d
  JOIN tours t ON t.id = d.tour_id
  JOIN locations l ON l.id = d.departure_location_id
  WHERE d.id = p_departure;
  CALL demo_guard(v_title IS NOT NULL, CONCAT('Dừng: không tìm thấy lịch cho ', p_code));
  SELECT full_name, phone, email INTO v_name, v_phone, v_email FROM users WHERE id = p_customer;
  SET v_total = v_adult * p_adults;

  INSERT INTO bookings (booking_code, customer_id, selling_branch_id, contact_name, contact_phone, contact_email,
    status, currency, subtotal, discount_total, total, hold_expires_at, created_at, updated_at)
  VALUES (p_code, p_customer, v_branch, v_name, v_phone, v_email, IF(p_kind = 'paid', 'confirmed', 'cancelled'),
    'VND', v_total, 0, v_total, v_created + INTERVAL 10 MINUTE, v_created, v_created);
  SET v_booking = LAST_INSERT_ID();

  INSERT INTO booking_items (booking_id, service_type, status, quantity, unit_price, total_price, price_snapshot,
    created_at)
  VALUES (v_booking, 'tour', IF(p_kind = 'paid', 'confirmed', 'cancelled'), p_adults, v_adult, v_total,
    JSON_OBJECT('title', v_title, 'subtitle', CONCAT(v_tour_code, ' · Khởi hành từ ', v_from),
      'startDate', DATE_FORMAT(v_start, '%Y-%m-%d'), 'endDate', DATE_FORMAT(v_end, '%Y-%m-%d'),
      'priceLines', JSON_ARRAY(JSON_OBJECT('label', 'Người lớn', 'quantity', p_adults, 'unitPrice', v_adult,
        'amount', v_total)),
      'terms', @tour_terms, 'nonRefundable', CAST('false' AS JSON)),
    v_created);
  SET v_item = LAST_INSERT_ID();
  INSERT INTO tour_booking_details (booking_item_id, tour_departure_id, adult_count, child_count, infant_count)
  VALUES (v_item, p_departure, p_adults, 0, 0);
  WHILE v_n <= p_adults DO
    INSERT INTO booking_passengers (booking_item_id, full_name, passenger_type)
    VALUES (v_item, IF(v_n = 1, v_name, CONCAT('Người đi cùng ', RIGHT(p_code, 3), '-', v_n)), 'adult');
    SET v_n = v_n + 1;
  END WHILE;

  IF p_kind IN ('paid', 'refunded') THEN
    INSERT INTO payments (booking_id, provider, provider_transaction_id, idempotency_key, amount, currency, status,
      paid_at, created_at)
    VALUES (v_booking, p_provider, CONCAT('DEMO-STATS-', REPLACE(p_code, '-', '')), CONCAT(p_code, '-pay'), v_total,
      'VND', 'succeeded', v_created + INTERVAL 5 MINUTE, v_created + INTERVAL 5 MINUTE);
    SET v_payment = LAST_INSERT_ID();
  END IF;
  IF p_kind = 'paid' THEN
    UPDATE tour_departures SET reserved_seats = reserved_seats + p_adults
    WHERE id = p_departure AND reserved_seats + p_adults <= capacity;
    CALL demo_guard(ROW_COUNT() = 1, CONCAT('Dừng: lịch khởi hành không đủ chỗ cho ', p_code));
  END IF;
  IF p_kind = 'refunded' THEN
    INSERT INTO refunds (payment_id, booking_item_id, amount, reason, status, created_at)
    VALUES (v_payment, v_item, v_total - ROUND(v_total * 0.1, 0), '[DEMO] Khách hủy trước hơn 15 ngày, phí 10%',
      'succeeded', @now - INTERVAL p_refund_days_ago DAY);
  END IF;
END//

CREATE PROCEDURE demo_stats_seed()
BEGIN
  DECLARE v_done BOOLEAN DEFAULT FALSE;
  DECLARE v_code VARCHAR(50);
  DECLARE v_customer, v_departure BIGINT UNSIGNED;
  DECLARE v_adults, v_days, v_refund_days INT;
  DECLARE v_kind, v_provider VARCHAR(20);
  DECLARE plan CURSOR FOR
    SELECT p.code, u.id, d.id, p.adults, p.kind, p.provider, p.days_ago, p.refund_days_ago
    FROM demo_stats_plan p
    JOIN users u ON u.email = CONCAT('demo0', p.customer, '@saihanh.example')
    JOIN demo_stats_departures d ON d.branch_code = p.branch_code AND d.n = p.nth
    ORDER BY p.code;
  DECLARE CONTINUE HANDLER FOR NOT FOUND SET v_done = TRUE;

  OPEN plan;
  read_plan: LOOP
    FETCH plan INTO v_code, v_customer, v_departure, v_adults, v_kind, v_provider, v_days, v_refund_days;
    IF v_done THEN LEAVE read_plan; END IF;
    CALL demo_stats_booking(v_code, v_customer, v_departure, v_adults, v_kind, v_provider, v_days, v_refund_days);
  END LOOP;
  CLOSE plan;
END//
DELIMITER ;

-- saihanh_public: schema riêng của bản công khai qua tunnel (scripts/demo/init-public-db.sh).
CALL demo_guard(DATABASE() IN ('saihanh_db', 'saihanh_public'),
  'Dừng: chỉ chạy trên DB local saihanh_db hoặc saihanh_public.');
CALL demo_guard((SELECT COUNT(*) FROM users WHERE email LIKE 'demo0_@saihanh.example') = 4,
  'Dừng: chưa có 4 khách demo. Chạy 001_demo_operations.sql trước.');
SET @already = EXISTS (SELECT 1 FROM bookings WHERE booking_code LIKE 'DEMO-S%');

-- (branch, n-th departure of that branch, customer 1–4, adults, kind, provider, days ago, refund days ago)
CREATE TEMPORARY TABLE demo_stats_plan (code VARCHAR(20), branch_code VARCHAR(10), nth INT, customer INT,
  adults INT, kind VARCHAR(10), provider VARCHAR(20), days_ago INT, refund_days_ago INT);
INSERT INTO demo_stats_plan VALUES
  ('DEMO-S001', 'HN', 1, 1, 2, 'paid', 'simulated', 57, NULL),
  ('DEMO-S002', 'HCM', 1, 2, 3, 'paid', 'vnpay', 55, NULL),
  ('DEMO-S003', 'DN', 1, 3, 2, 'paid', 'simulated', 52, NULL),
  ('DEMO-S004', 'HN', 2, 4, 2, 'refunded', 'vnpay', 49, 44),
  ('DEMO-S005', 'CT', 1, 1, 2, 'paid', 'sepay', 47, NULL),
  ('DEMO-S006', 'HCM', 2, 2, 2, 'expired', 'simulated', 45, NULL),
  ('DEMO-S007', 'HN', 3, 3, 4, 'paid', 'simulated', 42, NULL),
  ('DEMO-S008', 'HCM', 3, 4, 2, 'paid', 'vnpay', 39, NULL),
  ('DEMO-S009', 'DN', 2, 1, 1, 'paid', 'simulated', 36, NULL),
  ('DEMO-S010', 'HN', 4, 2, 2, 'paid', 'sepay', 34, NULL),
  ('DEMO-S011', 'CT', 2, 3, 2, 'expired', 'simulated', 32, NULL),
  ('DEMO-S012', 'HCM', 4, 4, 3, 'paid', 'simulated', 29, NULL),
  ('DEMO-S013', 'HN', 5, 1, 2, 'paid', 'vnpay', 27, NULL),
  ('DEMO-S014', 'DN', 3, 2, 2, 'refunded', 'simulated', 25, 9),
  ('DEMO-S015', 'HN', 6, 3, 3, 'paid', 'simulated', 23, NULL),
  ('DEMO-S016', 'CT', 3, 4, 2, 'paid', 'vnpay', 21, NULL),
  ('DEMO-S017', 'HCM', 5, 1, 2, 'paid', 'sepay', 19, NULL),
  ('DEMO-S018', 'HN', 7, 2, 2, 'expired', 'simulated', 17, NULL),
  ('DEMO-S019', 'HCM', 6, 3, 4, 'paid', 'simulated', 15, NULL),
  ('DEMO-S020', 'HN', 8, 4, 2, 'refunded', 'vnpay', 13, 3),
  ('DEMO-S021', 'DN', 4, 1, 2, 'paid', 'simulated', 11, NULL),
  ('DEMO-S022', 'CT', 4, 2, 3, 'paid', 'simulated', 9, NULL),
  ('DEMO-S023', 'HN', 9, 3, 2, 'paid', 'vnpay', 7, NULL),
  ('DEMO-S024', 'HCM', 7, 4, 2, 'paid', 'simulated', 6, NULL),
  ('DEMO-S025', 'DN', 5, 1, 2, 'expired', 'simulated', 4, NULL),
  ('DEMO-S026', 'HN', 10, 2, 2, 'paid', 'sepay', 3, NULL),
  ('DEMO-S027', 'CT', 5, 3, 2, 'paid', 'simulated', 2, NULL),
  ('DEMO-S028', 'HCM', 8, 4, 3, 'paid', 'vnpay', 1, NULL);
-- Nothing to do on a rerun: the plan is emptied, so no order is written twice.
DELETE FROM demo_stats_plan WHERE @already;

CREATE TEMPORARY TABLE demo_stats_departures AS
  SELECT b.code AS branch_code, d.id,
    ROW_NUMBER() OVER (PARTITION BY b.code ORDER BY d.departure_date, d.id) AS n
  FROM tour_departures d
  JOIN tours t ON t.id = d.tour_id
  JOIN branches b ON b.id = d.operating_branch_id
  WHERE d.status = 'open' AND t.status = 'published' AND d.is_non_refundable = 0
    AND d.departure_date BETWEEN @today + INTERVAL 5 DAY AND @today + INTERVAL 90 DAY
    AND d.capacity - d.reserved_seats >= 6;
CALL demo_guard(@already OR (SELECT COUNT(*) FROM demo_stats_plan p WHERE NOT EXISTS (SELECT 1
    FROM demo_stats_departures d WHERE d.branch_code = p.branch_code AND d.n = p.nth)) = 0,
  'Dừng: một chi nhánh không đủ lịch đang mở còn 6 chỗ trong 90 ngày tới.');

START TRANSACTION;
CALL demo_stats_seed();
COMMIT;

DROP TEMPORARY TABLE demo_stats_departures;
DROP TEMPORARY TABLE demo_stats_plan;
DROP PROCEDURE demo_stats_seed;
DROP PROCEDURE demo_stats_booking;
DROP PROCEDURE demo_guard;

-- For the person running the seed.
SELECT IF(@already, 'Đã có DEMO-S… từ trước: không thêm gì.', 'Đã tạo đơn thống kê demo.') AS result;
SELECT br.code AS branch, COUNT(*) AS orders, SUM(i.status = 'confirmed') AS paid,
  SUM(i.status = 'cancelled') AS cancelled
FROM bookings b JOIN booking_items i ON i.booking_id = b.id LEFT JOIN branches br ON br.id = b.selling_branch_id
WHERE b.booking_code LIKE 'DEMO-S%' GROUP BY br.code ORDER BY br.code;
