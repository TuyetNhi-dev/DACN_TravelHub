-- 001_demo_operations.sql
-- =============================================================================================================
-- CHỈ DÙNG CHO DB LOCAL. DỮ LIỆU MÔ PHỎNG cho buổi demo, không phải khách hay đơn hàng thật.
-- =============================================================================================================
-- Tạo:
--   - Điểm và giờ tập trung cho lịch check-in và lịch của DEMO-0010.
--   - 4 khách demo: demo01…demo04@saihanh.example (tên miền dành riêng, không thuộc ai), tên "Khách Demo 0N",
--     số điện thoại đầu 0123 (đầu số đã ngừng dùng). Mật khẩu chung KHÔNG ghi ở đây; file chỉ chứa hash PBKDF2
--     tạo bằng PasswordHasher của ASP.NET Core (210.000 vòng, như AuthOptions.PasswordHashIterations).
--   - 2 nhân viên chi nhánh HN (cùng mật khẩu demo): nhanvien.hn@saihanh.example (STAFF),
--     quanly.hn@saihanh.example (BRANCH_MANAGER), và 1 quản trị toàn quốc quantri@saihanh.example (ADMIN).
--     Chỉ tạo khi chưa có; reset KHÔNG xóa vì audit_logs trỏ tới họ.
--   - 3 mã giảm giá: DEMOGIAM10 (10%, tối đa 300.000 ₫), DEMO500K (giảm 500.000 ₫), DEMOFLASH15 (đã hết hạn).
--   - 14 đơn DEMO-0001…0014:
--       0001 Đà Lạt, đã thanh toán            0002 Phú Quốc, đã thanh toán, dùng DEMOGIAM10
--       0003 Hội An, hủy vì quá hạn giữ chỗ   0004 Hạ Long, đã thanh toán rồi hủy, đã hoàn tiền (trừ phí theo bậc)
--       0005–0007 cùng chuyến Hạ Long – Cát Bà khởi hành NGÀY MAI, đã thanh toán, 6 khách: demo check-in;
--                 khách đầu của 0005 ghi chú "Ăn chay", bé của 0006 ghi chú dị ứng (danh sách đoàn)
--       0008 khách sạn, chờ đối tác xác nhận  0009 vé máy bay (báo giá thường), chờ đối tác xác nhận
--       0010 Đà Lạt khởi hành sau 2 NGÀY, đã thanh toán: email nhắc trước khởi hành (tác vụ nền gửi khi backend chạy)
--       0011 Phú Quốc, lịch "Đảm bảo khởi hành" (+5…+14)  0012 Hạ Long – Cát Bà, lịch "Đang diễn ra" (đi từ hôm qua)
--       0013 Đà Lạt, lịch "Chuyến đi đã hoàn tất" (đi 10 ngày trước): ba lịch này luôn là lịch [DEMO] mới
--       0014 Du thuyền Hạ Long – Lan Hạ (SEA008), đoàn 3 khách của demo04 trên lịch [DEMO] 4 chỗ (+10…+19), nên lịch
--            CÒN ĐÚNG 1 CHỖ; cùng tour có thêm 1 lịch [DEMO] 20 chỗ ngay sau đó (+12…+21). Dùng cho "Khoảnh khắc kỹ
--            thuật" (a) trong kịch bản demo: hai người cùng giành chỗ cuối.
--     Không có đơn đang giữ chỗ: hạn giữ chỗ 10 phút, nên tạo trực tiếp trên web lúc demo.
-- Hạn chót nhận khách (migration 026): mọi lịch giữ mặc định 2 ngày; lịch còn bán trong kịch bản (giành chỗ cuối +10,
-- lịch gần +12, Phú Quốc +30…) đều xa hơn hạn đó. Lịch check-in (+1) và nhắc khởi hành (+2) đã quá hạn nhận khách: chỉ
-- dùng cho đơn có sẵn, đúng như thực tế.
-- Mọi ngày tính tương đối theo ngày Việt Nam lúc chạy (@today, không dùng CURDATE() vì đồng hồ MySQL chạy UTC: trước
-- 7 giờ sáng giờ VN, CURDATE() vẫn là hôm qua):
--   check-in = @today + 1 · nhắc khởi hành (DEMO-0010) = +2 · Hội An (hủy quá hạn) = +20 · khách sạn = +20…+22 · Đà Lạt, Hạ Long (hoàn tiền) = +25
--   Phú Quốc = +30 · vé máy bay = chuyến báo giá thường đầu tiên từ +14.
-- Lịch tour đúng ngày đó chưa có thì seed TẠO lịch mới (giá, nơi khởi hành, chi nhánh chép từ lịch gần nhất của
-- tour) và ghi cancel_reason = '[DEMO] …' làm dấu để 000_reset_demo.sql xóa; đã có lịch thật đang mở thì dùng lịch
-- đó (reset không xóa lịch thật). Mọi đơn tour dùng tour CÓ ẢNH. Sáng ngày demo: chạy 000_reset_demo.sql rồi file này.
--
-- Cần trước: migrations 001–030, seeds 001–010.
--   docker exec -i saihanh-mysql sh -c 'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysql -uroot saihanh_db' \
--     < database/seeds/demo/001_demo_operations.sql

SET NAMES utf8mb4;

SET @today = DATE(CONVERT_TZ(UTC_TIMESTAMP(), '+00:00', '+07:00'));
-- Marks departures this file creates; 000_reset_demo.sql deletes exactly these.
SET @demo_marker = '[DEMO] Lịch do seed demo tạo, xóa bằng database/seeds/demo/000_reset_demo.sql';
SET @now = UTC_TIMESTAMP(6);
SET @password_hash = 'AQAAAAIAAzRQAAAAELHqwGUJqS4fiMIDbUr/N163Cu5nXQTPKGeHGhjYpJxqBGXfufP6xzhlbL8DQSBNOw==';
-- Same texts as BookingSnapshots on the backend.
SET @tour_terms = 'Chỗ được giữ cho đơn này. Nhân viên SàiHành sẽ liên hệ để xác nhận và hướng dẫn thanh toán.';
SET @supplier_terms =
  'Giá hợp đồng với đối tác. Đơn chưa được xác nhận: SàiHành sẽ báo lại khi đối tác xác nhận còn chỗ.';

-- ---------------------------------------------------------------------------------------------------------------
-- Helpers. Created before the transaction: CREATE/DROP PROCEDURE commits implicitly.
-- ---------------------------------------------------------------------------------------------------------------
DROP PROCEDURE IF EXISTS demo_guard;
DROP PROCEDURE IF EXISTS demo_tour_booking;
DROP PROCEDURE IF EXISTS demo_departure;
DROP PROCEDURE IF EXISTS demo_status_departure;
DELIMITER //
CREATE PROCEDURE demo_guard(IN passed BOOLEAN, IN message VARCHAR(255))
BEGIN
  IF passed IS NULL OR NOT passed THEN
    SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = message;
  END IF;
END//

-- The departure of a photo tour leaving exactly @today + p_offset days: the open real one if it exists, otherwise a
-- new one copied from the tour's nearest departure and marked for 000_reset_demo.sql.
CREATE PROCEDURE demo_departure(IN p_tour_code VARCHAR(30), IN p_offset INT, OUT p_id BIGINT UNSIGNED)
BEGIN
  DECLARE v_tour, v_template BIGINT UNSIGNED;
  DECLARE v_date DATE DEFAULT @today + INTERVAL p_offset DAY;
  SET p_id = NULL;
  SELECT t.id INTO v_tour FROM tours t
  WHERE t.code = p_tour_code AND t.status = 'published' AND EXISTS (SELECT 1 FROM tour_images i WHERE i.tour_id = t.id);
  CALL demo_guard(v_tour IS NOT NULL, CONCAT('Dừng: không có tour có ảnh mã ', p_tour_code));
  SELECT d.id INTO v_template FROM tour_departures d WHERE d.tour_id = v_tour AND d.status <> 'cancelled'
  ORDER BY ABS(DATEDIFF(d.departure_date, v_date)), d.id LIMIT 1;
  CALL demo_guard(v_template IS NOT NULL, CONCAT('Dừng: tour ', p_tour_code, ' chưa có lịch nào để chép giá'));
  SELECT d.id INTO p_id FROM tour_departures d JOIN tour_departures tpl ON tpl.id = v_template
  WHERE d.tour_id = v_tour AND d.departure_location_id = tpl.departure_location_id AND d.departure_date = v_date;
  IF p_id IS NULL THEN
    INSERT INTO tour_departures (tour_id, operating_branch_id, departure_location_id, departure_date, return_date,
      capacity, min_guests, reserved_seats, adult_price, child_price, infant_price, is_non_refundable, status,
      cancel_reason)
    SELECT tpl.tour_id, tpl.operating_branch_id, tpl.departure_location_id, v_date,
      v_date + INTERVAL (t.duration_days - 1) DAY, 20, tpl.min_guests, 0, tpl.adult_price, tpl.child_price,
      tpl.infant_price, 0, 'open', @demo_marker
    FROM tour_departures tpl JOIN tours t ON t.id = tpl.tour_id WHERE tpl.id = v_template;
    SET p_id = LAST_INSERT_ID();
  ELSE
    CALL demo_guard((SELECT status = 'open' AND is_non_refundable = 0 FROM tour_departures WHERE id = p_id),
      CONCAT('Dừng: lịch ', p_tour_code, ' ngày ', v_date, ' đã có nhưng không mở bán hoặc không hoàn tiền'));
  END IF;
END//

-- A NEW departure marked for 000_reset_demo.sql, in the given status, on the first day from @today + p_offset (up
-- to p_span days later) that the tour has no departure from the same place yet. Never touches a real departure, so
-- the statuses shown to customers (Đảm bảo khởi hành, Đang diễn ra, Chuyến đi đã hoàn tất) vanish with the reset.
CREATE PROCEDURE demo_status_departure(IN p_tour_code VARCHAR(30), IN p_offset INT, IN p_span INT,
  IN p_status VARCHAR(20), OUT p_id BIGINT UNSIGNED)
BEGIN
  DECLARE v_tour, v_template, v_location BIGINT UNSIGNED;
  DECLARE v_date DATE;
  DECLARE v_try INT DEFAULT 0;
  SELECT t.id INTO v_tour FROM tours t
  WHERE t.code = p_tour_code AND t.status = 'published' AND EXISTS (SELECT 1 FROM tour_images i WHERE i.tour_id = t.id);
  CALL demo_guard(v_tour IS NOT NULL, CONCAT('Dừng: không có tour có ảnh mã ', p_tour_code));
  SELECT d.id, d.departure_location_id INTO v_template, v_location FROM tour_departures d
  WHERE d.tour_id = v_tour AND d.status <> 'cancelled' ORDER BY d.departure_date DESC, d.id LIMIT 1;
  CALL demo_guard(v_template IS NOT NULL, CONCAT('Dừng: tour ', p_tour_code, ' chưa có lịch nào để chép giá'));
  SET v_date = @today + INTERVAL p_offset DAY;
  WHILE v_try < p_span AND EXISTS (SELECT 1 FROM tour_departures WHERE tour_id = v_tour
      AND departure_location_id = v_location AND departure_date = v_date) DO
    SET v_try = v_try + 1, v_date = v_date + INTERVAL 1 DAY;
  END WHILE;
  CALL demo_guard(v_try < p_span, CONCAT('Dừng: tour ', p_tour_code, ' không còn ngày trống cho lịch demo'));
  INSERT INTO tour_departures (tour_id, operating_branch_id, departure_location_id, departure_date, return_date,
    capacity, min_guests, reserved_seats, adult_price, child_price, infant_price, is_non_refundable, status,
    cancel_reason, meeting_point, meeting_time)
  SELECT tpl.tour_id, tpl.operating_branch_id, tpl.departure_location_id, v_date,
    v_date + INTERVAL (t.duration_days - 1) DAY, 20, tpl.min_guests, 0, tpl.adult_price, tpl.child_price,
    tpl.infant_price, 0, p_status, @demo_marker, tpl.meeting_point, tpl.meeting_time
  FROM tour_departures tpl JOIN tours t ON t.id = tpl.tour_id WHERE tpl.id = v_template;
  SET p_id = LAST_INSERT_ID();
END//

-- One tour order the way BookingService writes it. p_kind: 'paid' (confirmed, seats held), 'expired' (cancelled
-- unpaid hold) or 'refunded' (paid, then cancelled with the default fee tiers of BookingOptions).
CREATE PROCEDURE demo_tour_booking(IN p_code VARCHAR(50), IN p_customer BIGINT UNSIGNED,
  IN p_departure BIGINT UNSIGNED, IN p_adults INT, IN p_children INT, IN p_kind VARCHAR(10), IN p_days_ago INT,
  IN p_promo BIGINT UNSIGNED)
BEGIN
  DECLARE v_title, v_tour_code, v_from VARCHAR(255);
  DECLARE v_branch, v_booking, v_item, v_payment BIGINT UNSIGNED;
  DECLARE v_start, v_end DATE;
  DECLARE v_adult, v_child, v_subtotal, v_discount, v_total, v_fee DECIMAL(15,2);
  DECLARE v_name VARCHAR(160);
  DECLARE v_phone VARCHAR(30);
  DECLARE v_email VARCHAR(254);
  DECLARE v_created DATETIME(6);
  DECLARE v_days, v_fee_percent INT;
  DECLARE v_lines JSON;
  DECLARE v_seats INT DEFAULT p_adults + p_children;
  DECLARE v_n INT DEFAULT 1;

  SELECT t.title, t.code, l.name, d.operating_branch_id, d.departure_date, d.return_date, d.adult_price,
      COALESCE(d.child_price, d.adult_price)
    INTO v_title, v_tour_code, v_from, v_branch, v_start, v_end, v_adult, v_child
  FROM tour_departures d
  JOIN tours t ON t.id = d.tour_id
  JOIN locations l ON l.id = d.departure_location_id
  WHERE d.id = p_departure;
  SELECT full_name, phone, email INTO v_name, v_phone, v_email FROM users WHERE id = p_customer;

  SET v_subtotal = v_adult * p_adults + v_child * p_children;
  SET v_discount = 0;
  IF p_promo IS NOT NULL THEN
    SELECT LEAST(ROUND(v_subtotal * discount_value / 100, 0), COALESCE(max_discount_amount, v_subtotal))
      INTO v_discount FROM promotions WHERE id = p_promo;
  END IF;
  SET v_total = v_subtotal - v_discount;
  SET v_created = @now - INTERVAL p_days_ago DAY;

  SET v_lines = JSON_ARRAY(JSON_OBJECT('label', 'Người lớn', 'quantity', p_adults, 'unitPrice', v_adult,
    'amount', v_adult * p_adults));
  IF p_children > 0 THEN
    SET v_lines = JSON_ARRAY_APPEND(v_lines, '$', JSON_OBJECT('label', 'Trẻ em', 'quantity', p_children,
      'unitPrice', v_child, 'amount', v_child * p_children));
  END IF;

  INSERT INTO bookings (booking_code, customer_id, selling_branch_id, contact_name, contact_phone, contact_email,
    status, currency, subtotal, discount_total, total, hold_expires_at, created_at, updated_at)
  VALUES (p_code, p_customer, v_branch, v_name, v_phone, v_email, IF(p_kind = 'paid', 'confirmed', 'cancelled'),
    'VND', v_subtotal, v_discount, v_total, v_created + INTERVAL 10 MINUTE, v_created, v_created);
  SET v_booking = LAST_INSERT_ID();

  INSERT INTO booking_items (booking_id, service_type, status, quantity, unit_price, total_price, price_snapshot,
    created_at)
  VALUES (v_booking, 'tour', IF(p_kind = 'paid', 'confirmed', 'cancelled'), v_seats, v_adult, v_subtotal,
    JSON_OBJECT('title', v_title, 'subtitle', CONCAT(v_tour_code, ' · Khởi hành từ ', v_from),
      'startDate', DATE_FORMAT(v_start, '%Y-%m-%d'), 'endDate', DATE_FORMAT(v_end, '%Y-%m-%d'),
      'priceLines', v_lines, 'terms', @tour_terms, 'nonRefundable', CAST('false' AS JSON)),
    v_created);
  SET v_item = LAST_INSERT_ID();
  INSERT INTO tour_booking_details (booking_item_id, tour_departure_id, adult_count, child_count, infant_count)
  VALUES (v_item, p_departure, p_adults, p_children, 0);

  -- The customer travels first; companions and children get clearly simulated names.
  WHILE v_n <= v_seats DO
    INSERT INTO booking_passengers (booking_item_id, full_name, passenger_type, birth_date, note)
    VALUES (v_item,
      CASE WHEN v_n = 1 THEN v_name
           WHEN v_n <= p_adults THEN CONCAT('Người đi cùng ', RIGHT(p_code, 2), '-', v_n)
           ELSE CONCAT('Bé Demo ', RIGHT(p_code, 2), '-', v_n) END,
      IF(v_n <= p_adults, 'adult', 'child'),
      IF(v_n <= p_adults, NULL, v_start - INTERVAL 8 YEAR),
      -- Special-need notes for the group list of the check-in trip (migration 025).
      CASE WHEN p_code = 'DEMO-0005' AND v_n = 1 THEN 'Ăn chay'
           WHEN p_code = 'DEMO-0006' AND v_n = 2 THEN 'Dị ứng hải sản, bé có mang thuốc theo' ELSE NULL END);
    SET v_n = v_n + 1;
  END WHILE;

  IF p_kind IN ('paid', 'refunded') THEN
    INSERT INTO payments (booking_id, provider, provider_transaction_id, idempotency_key, amount, currency, status,
      paid_at, created_at)
    VALUES (v_booking, 'simulated', CONCAT('SIM-', REPLACE(p_code, '-', '')), CONCAT(p_code, '-pay'), v_total, 'VND',
      'succeeded', v_created + INTERVAL 5 MINUTE, v_created + INTERVAL 5 MINUTE);
    SET v_payment = LAST_INSERT_ID();
  END IF;

  IF p_kind = 'paid' THEN
    UPDATE tour_departures SET reserved_seats = reserved_seats + v_seats
    WHERE id = p_departure AND reserved_seats + v_seats <= capacity;
    CALL demo_guard(ROW_COUNT() = 1, CONCAT('Dừng: lịch khởi hành không đủ chỗ cho ', p_code));
  END IF;

  IF p_kind = 'refunded' THEN
    SET v_days = DATEDIFF(v_start, @today);
    SET v_fee_percent = CASE WHEN v_days >= 15 THEN 10 WHEN v_days >= 8 THEN 30 WHEN v_days >= 4 THEN 50
                             WHEN v_days >= 1 THEN 75 ELSE 100 END;
    SET v_fee = ROUND(v_total * v_fee_percent / 100, 0);
    INSERT INTO refunds (payment_id, booking_item_id, amount, reason, status, created_at)
    VALUES (v_payment, v_item, v_total - v_fee,
      CONCAT('Khách hủy trước ', v_days, ' ngày, phí ', v_fee_percent, '%'), 'succeeded', @now);
  END IF;

  IF p_promo IS NOT NULL THEN
    INSERT INTO promotion_redemptions (promotion_id, booking_id, customer_id, discount_amount, redeemed_at)
    VALUES (p_promo, v_booking, p_customer, v_discount, v_created);
    UPDATE promotions SET used_count = used_count + 1 WHERE id = p_promo;
  END IF;
END//
DELIMITER ;

-- ---------------------------------------------------------------------------------------------------------------
-- Checks, then pick departures and offers for today (Vietnam date).
-- ---------------------------------------------------------------------------------------------------------------
-- saihanh_public: schema riêng của bản công khai qua tunnel (scripts/demo/init-public-db.sh).
CALL demo_guard(DATABASE() IN ('saihanh_db', 'saihanh_public'),
  'Dừng: chỉ chạy trên DB local saihanh_db hoặc saihanh_public.');
CALL demo_guard(NOT EXISTS (SELECT 1 FROM bookings WHERE booking_code LIKE 'DEMO-%')
  AND NOT EXISTS (SELECT 1 FROM users WHERE email LIKE 'demo%@saihanh.example')
  AND NOT EXISTS (SELECT 1 FROM promotions WHERE code IN ('DEMOGIAM10', 'DEMO500K', 'DEMOFLASH15')),
  'Dừng: đã có dữ liệu demo. Chạy 000_reset_demo.sql trước.');

SET @hotel_offer = NULL, @flight_offer = NULL;

-- Hotel: 2 nights from 20 days ahead. Flight: a plain partner quote (not a deal) at least 14 days ahead.
SELECT o.id INTO @hotel_offer FROM hotel_offers o
WHERE o.status = 'active' AND o.is_non_refundable = 0
  AND o.valid_from <= @today + INTERVAL 20 DAY AND o.valid_to >= @today + INTERVAL 22 DAY
ORDER BY o.id LIMIT 1;
SELECT o.id INTO @flight_offer FROM flight_offers o JOIN flights f ON f.id = o.flight_id
WHERE o.status = 'active' AND o.allotment_seats IS NULL AND o.cabin_class = 'economy'
  AND f.depart_at >= @now + INTERVAL 14 DAY AND (o.expires_at IS NULL OR o.expires_at > @now)
ORDER BY f.depart_at, o.id LIMIT 1;

CALL demo_guard(@hotel_offer IS NOT NULL, 'Dừng: không có báo giá khách sạn còn hiệu lực.');
CALL demo_guard(@flight_offer IS NOT NULL,
  'Dừng: không có báo giá chuyến bay sau 14 ngày; chạy lại seeds 006 và 007.');

START TRANSACTION;

-- ---------------------------------------------------------------------------------------------------------------
-- Customers (active, terms accepted, CUSTOMER role with "self" scope like AuthRepository).
-- ---------------------------------------------------------------------------------------------------------------
INSERT INTO users (email, password_hash, full_name, phone, status, terms_accepted_at)
VALUES ('demo01@saihanh.example', @password_hash, 'Khách Demo 01', '0123 000 001', 'active', @now);
SET @u1 = LAST_INSERT_ID();
INSERT INTO users (email, password_hash, full_name, phone, status, terms_accepted_at)
VALUES ('demo02@saihanh.example', @password_hash, 'Khách Demo 02', '0123 000 002', 'active', @now);
SET @u2 = LAST_INSERT_ID();
INSERT INTO users (email, password_hash, full_name, phone, status, terms_accepted_at)
VALUES ('demo03@saihanh.example', @password_hash, 'Khách Demo 03', '0123 000 003', 'active', @now);
SET @u3 = LAST_INSERT_ID();
INSERT INTO users (email, password_hash, full_name, phone, status, terms_accepted_at)
VALUES ('demo04@saihanh.example', @password_hash, 'Khách Demo 04', '0123 000 004', 'active', @now);
SET @u4 = LAST_INSERT_ID();
INSERT INTO user_role_assignments (user_id, role_id, scope, is_active)
SELECT u.id, r.id, 'self', 1 FROM users u JOIN roles r ON r.code = 'CUSTOMER' WHERE u.id IN (@u1, @u2, @u3, @u4);

-- ---------------------------------------------------------------------------------------------------------------
-- Demo staff: STAFF and BRANCH_MANAGER of branch HN, and a nationwide ADMIN. Created only when missing and kept by
-- 000_reset_demo.sql, because audit_logs (never deleted) points at whoever acted.
-- ---------------------------------------------------------------------------------------------------------------
INSERT INTO users (email, password_hash, full_name, phone, status, terms_accepted_at)
SELECT staff.email, @password_hash, staff.full_name, staff.phone, 'active', @now
FROM (SELECT 'nhanvien.hn@saihanh.example' AS email, 'Nhân viên Demo HN' AS full_name, '0123 000 101' AS phone
      UNION ALL SELECT 'quanly.hn@saihanh.example', 'Quản lý Demo HN', '0123 000 102'
      UNION ALL SELECT 'quantri@saihanh.example', 'Quản trị Demo', '0123 000 103') staff
WHERE NOT EXISTS (SELECT 1 FROM users u WHERE u.email = staff.email);
INSERT INTO user_role_assignments (user_id, role_id, scope, branch_id, is_active)
SELECT u.id, r.id, 'branch', b.id, 1
FROM (SELECT 'nhanvien.hn@saihanh.example' AS email, 'STAFF' AS role
      UNION ALL SELECT 'quanly.hn@saihanh.example', 'BRANCH_MANAGER') staff
JOIN users u ON u.email = staff.email
JOIN roles r ON r.code = staff.role
JOIN branches b ON b.code = 'HN'
WHERE NOT EXISTS (SELECT 1 FROM user_role_assignments a WHERE a.user_id = u.id AND a.role_id = r.id);
INSERT INTO user_role_assignments (user_id, role_id, scope, is_active)
SELECT u.id, r.id, 'global', 1
FROM users u JOIN roles r ON r.code = 'ADMIN'
WHERE u.email = 'quantri@saihanh.example'
  AND NOT EXISTS (SELECT 1 FROM user_role_assignments a WHERE a.user_id = u.id AND a.role_id = r.id);

-- ---------------------------------------------------------------------------------------------------------------
-- Promotions, each valid for every tour (a promotion_targets row with no target_id).
-- ---------------------------------------------------------------------------------------------------------------
INSERT INTO promotions (code, title, promotion_type, discount_type, discount_value, min_order_total,
  max_discount_amount, start_at, end_at, quota, per_customer_limit, used_count, status)
VALUES ('DEMOGIAM10', '[DEMO] Giảm 10% tour, tối đa 300.000 ₫', 'coupon', 'percent', 10, 3000000, 300000,
  @now - INTERVAL 7 DAY, @now + INTERVAL 90 DAY, 100, 1, 0, 'active');
SET @promo10 = LAST_INSERT_ID();
INSERT INTO promotions (code, title, promotion_type, discount_type, discount_value, min_order_total,
  max_discount_amount, start_at, end_at, quota, per_customer_limit, used_count, status)
VALUES ('DEMO500K', '[DEMO] Giảm 500.000 ₫ cho tour từ 5 triệu', 'coupon', 'fixed', 500000, 5000000, NULL,
  @now - INTERVAL 7 DAY, @now + INTERVAL 90 DAY, 50, 1, 0, 'active');
SET @promo500 = LAST_INSERT_ID();
INSERT INTO promotions (code, title, promotion_type, discount_type, discount_value, min_order_total,
  max_discount_amount, start_at, end_at, quota, per_customer_limit, used_count, status)
VALUES ('DEMOFLASH15', '[DEMO] Flash sale 15% (đã kết thúc)', 'flash_sale', 'percent', 15, NULL, 500000,
  @now - INTERVAL 10 DAY, @now - INTERVAL 3 DAY, 20, 1, 0, 'ended');
SET @promoflash = LAST_INSERT_ID();
INSERT INTO promotion_targets (promotion_id, service_type, target_id)
VALUES (@promo10, 'tour', NULL), (@promo500, 'tour', NULL), (@promoflash, 'tour', NULL);

-- ---------------------------------------------------------------------------------------------------------------
-- Tour orders, on departures at fixed offsets from today.
-- ---------------------------------------------------------------------------------------------------------------
CALL demo_departure('SH-MT-016', 25, @dep_dalat);
CALL demo_departure('SH-MN-004', 30, @dep_phuquoc);
CALL demo_departure('SH-MT-002', 20, @dep_hoian);
CALL demo_departure('SH-MB-003', 25, @dep_halong);
CALL demo_departure('SH-MB-013', 1, @dep_checkin);
CALL demo_departure('SH-MT-016', 2, @dep_reminder);
CALL demo_tour_booking('DEMO-0001', @u1, @dep_dalat, 2, 0, 'paid', 3, NULL);
CALL demo_tour_booking('DEMO-0002', @u2, @dep_phuquoc, 2, 1, 'paid', 2, @promo10);
CALL demo_tour_booking('DEMO-0003', @u3, @dep_hoian, 2, 0, 'expired', 4, NULL);
CALL demo_tour_booking('DEMO-0004', @u4, @dep_halong, 2, 0, 'refunded', 5, NULL);
CALL demo_tour_booking('DEMO-0005', @u1, @dep_checkin, 2, 0, 'paid', 6, NULL);
CALL demo_tour_booking('DEMO-0006', @u4, @dep_checkin, 1, 1, 'paid', 5, NULL);
CALL demo_tour_booking('DEMO-0007', @u3, @dep_checkin, 2, 0, 'paid', 4, NULL);
CALL demo_tour_booking('DEMO-0010', @u2, @dep_reminder, 2, 0, 'paid', 1, NULL);
-- Departure statuses the customer sees on "Đơn của tôi" (feat/departure-status-customer).
CALL demo_status_departure('SH-MN-004', 5, 10, 'guaranteed', @dep_guaranteed);
CALL demo_status_departure('SH-MB-013', -1, 2, 'in_progress', @dep_in_progress);
CALL demo_status_departure('SH-MT-016', -10, 5, 'completed', @dep_completed);
CALL demo_tour_booking('DEMO-0011', @u1, @dep_guaranteed, 2, 0, 'paid', 7, NULL);
CALL demo_tour_booking('DEMO-0012', @u3, @dep_in_progress, 2, 0, 'paid', 8, NULL);
CALL demo_tour_booking('DEMO-0013', @u4, @dep_completed, 2, 0, 'paid', 20, NULL);
-- "Giành chỗ cuối cùng": a small cruise with exactly one seat left, and a later departure of the same tour with room,
-- so the browser that loses the race gets "hết chỗ" and the nearby-dates block. Both are new [DEMO] departures.
CALL demo_status_departure('SEA008', 10, 10, 'open', @dep_last_seat);
UPDATE tour_departures SET capacity = 4, min_guests = LEAST(min_guests, 4) WHERE id = @dep_last_seat;
CALL demo_tour_booking('DEMO-0014', @u4, @dep_last_seat, 3, 0, 'paid', 2, NULL);
CALL demo_status_departure('SEA008', 12, 10, 'open', @dep_more_seats);
CALL demo_guard((SELECT capacity - reserved_seats = 1 FROM tour_departures WHERE id = @dep_last_seat),
  'Dừng: lịch "giành chỗ cuối" không còn đúng 1 chỗ');
-- The check-in (+1) and reminder (+2) trips are past the 2-day sales cut-off (migration 026), so their list is
-- closed ("Chốt danh sách / Ngừng bán"); check-in only opens on guaranteed, closed or running departures. Only a
-- [DEMO] departure is moved: a real one keeps its status, and the guard then stops the seed with a message.
UPDATE tour_departures SET status = 'closed'
WHERE id IN (@dep_checkin, @dep_reminder) AND status = 'open' AND cancel_reason LIKE '[DEMO]%';
CALL demo_guard((SELECT status IN ('guaranteed', 'closed') FROM tour_departures WHERE id = @dep_checkin),
  'Dừng: lịch check-in demo chưa ở trạng thái Đảm bảo khởi hành / Chốt danh sách');
-- Meeting point of the check-in and reminder trips (migration 025); other departures keep the "staff will call" text.
UPDATE tour_departures SET meeting_point = 'Sảnh chính Nhà hát Lớn Hà Nội (mô phỏng)', meeting_time = '05:30:00'
WHERE id = @dep_checkin;
UPDATE tour_departures SET meeting_point = 'Cổng chính Công viên 23/9, Quận 1 (mô phỏng)', meeting_time = '06:00:00'
WHERE id = @dep_reminder;

-- ---------------------------------------------------------------------------------------------------------------
-- DEMO-0008: hotel, 1 room × 2 nights, waiting for the partner (awaiting_supplier, nothing promised).
-- ---------------------------------------------------------------------------------------------------------------
SELECT h.name, rt.name, l.name, o.room_type_id, o.nightly_price, o.terms
  INTO @h_name, @h_room, @h_city, @h_room_id, @h_price, @h_terms
FROM hotel_offers o JOIN room_types rt ON rt.id = o.room_type_id JOIN hotels h ON h.id = rt.hotel_id
JOIN locations l ON l.id = h.location_id WHERE o.id = @hotel_offer;
SET @h_in = @today + INTERVAL 20 DAY, @h_out = @today + INTERVAL 22 DAY, @h_total = @h_price * 2;
SET @created = @now - INTERVAL 1 DAY;
INSERT INTO bookings (booking_code, customer_id, selling_branch_id, contact_name, contact_phone, contact_email,
  status, currency, subtotal, discount_total, total, created_at, updated_at)
SELECT 'DEMO-0008', id, NULL, full_name, phone, email, 'pending', 'VND', @h_total, 0, @h_total, @created, @created
FROM users WHERE id = @u2;
SET @b = LAST_INSERT_ID();
INSERT INTO booking_items (booking_id, service_type, status, quantity, unit_price, total_price, price_snapshot,
  created_at)
VALUES (@b, 'hotel', 'awaiting_supplier', 1, @h_price, @h_total,
  JSON_OBJECT('title', @h_name, 'subtitle', CONCAT(@h_room, ' · ', @h_city, ' · 2 khách'),
    'startDate', DATE_FORMAT(@h_in, '%Y-%m-%d'), 'endDate', DATE_FORMAT(@h_out, '%Y-%m-%d'),
    'priceLines', JSON_ARRAY(JSON_OBJECT('label', '1 phòng × 2 đêm', 'quantity', 2, 'unitPrice', @h_price,
      'amount', @h_total)),
    'terms', IF(COALESCE(TRIM(@h_terms), '') = '', @supplier_terms, CONCAT(@supplier_terms, ' ', TRIM(@h_terms))),
    'nonRefundable', CAST('false' AS JSON)),
  @created);
SET @i = LAST_INSERT_ID();
INSERT INTO hotel_booking_details (booking_item_id, room_type_id, hotel_offer_id, check_in, check_out, room_count,
  guest_count)
VALUES (@i, @h_room_id, @hotel_offer, @h_in, @h_out, 1, 2);
INSERT INTO booking_passengers (booking_item_id, full_name, passenger_type) VALUES (@i, 'Khách Demo 02', 'adult');

-- ---------------------------------------------------------------------------------------------------------------
-- DEMO-0009: flight, 1 passenger, plain partner quote waiting for confirmation (not a deal: no seat is held).
-- ---------------------------------------------------------------------------------------------------------------
SELECT o.flight_id, o.cabin_class, o.quoted_price, o.change_cancel_terms, a.name, f.flight_number, f.depart_at,
    lo.name, lo.code, ld.name, ld.code
  INTO @f_id, @f_cabin, @f_price, @f_terms, @f_airline, @f_number, @f_depart, @f_from, @f_from_code, @f_to,
    @f_to_code
FROM flight_offers o JOIN flights f ON f.id = o.flight_id JOIN airlines a ON a.id = f.airline_id
JOIN locations lo ON lo.id = f.origin_location_id JOIN locations ld ON ld.id = f.destination_location_id
WHERE o.id = @flight_offer;
SET @created = @now - INTERVAL 2 HOUR;
INSERT INTO bookings (booking_code, customer_id, selling_branch_id, contact_name, contact_phone, contact_email,
  status, currency, subtotal, discount_total, total, created_at, updated_at)
SELECT 'DEMO-0009', id, NULL, full_name, phone, email, 'pending', 'VND', @f_price, 0, @f_price, @created, @created
FROM users WHERE id = @u4;
SET @b = LAST_INSERT_ID();
INSERT INTO booking_items (booking_id, service_type, status, quantity, unit_price, total_price, price_snapshot,
  created_at)
VALUES (@b, 'flight', 'awaiting_supplier', 1, @f_price, @f_price,
  JSON_OBJECT('title', CONCAT(@f_from, ' (', @f_from_code, ') → ', @f_to, ' (', @f_to_code, ')'),
    'subtitle', CONCAT(@f_airline, ' ', @f_number, ' · Phổ thông'),
    'startDate', DATE_FORMAT(CONVERT_TZ(@f_depart, '+00:00', '+07:00'), '%Y-%m-%d'), 'endDate', NULL,
    'priceLines', JSON_ARRAY(JSON_OBJECT('label', 'Hành khách', 'quantity', 1, 'unitPrice', @f_price,
      'amount', @f_price)),
    'terms', IF(COALESCE(TRIM(@f_terms), '') = '', @supplier_terms, CONCAT(@supplier_terms, ' ', TRIM(@f_terms))),
    'nonRefundable', CAST('false' AS JSON)),
  @created);
SET @i = LAST_INSERT_ID();
INSERT INTO flight_booking_details (booking_item_id, flight_id, flight_offer_id, cabin_class)
VALUES (@i, @f_id, @flight_offer, @f_cabin);
INSERT INTO booking_passengers (booking_item_id, full_name, passenger_type) VALUES (@i, 'Khách Demo 04', 'adult');

COMMIT;

DROP PROCEDURE demo_tour_booking;
DROP PROCEDURE demo_status_departure;
DROP PROCEDURE demo_departure;
DROP PROCEDURE demo_guard;

-- What was created, for the person running the seed.
SELECT b.booking_code, b.status, i.service_type, i.status AS item_status, b.total,
  JSON_UNQUOTE(JSON_EXTRACT(i.price_snapshot, '$.title')) AS title,
  JSON_UNQUOTE(JSON_EXTRACT(i.price_snapshot, '$.startDate')) AS start_date, u.email
FROM bookings b JOIN booking_items i ON i.booking_id = b.id JOIN users u ON u.id = b.customer_id
WHERE b.booking_code LIKE 'DEMO-%' ORDER BY b.booking_code;

-- Links for "Khoảnh khắc kỹ thuật" in docs/demo/kich-ban-demo.md: ids change on every reset, so they are printed here.
SELECT 'a: hai người cùng đặt chỗ cuối' AS buoc, CONCAT('http://localhost:3000/dat-tour?tour=', d.tour_id,
  '&departure=', d.id, '&adults=1&children=0&infants=0') AS link,
  CONCAT(DATE_FORMAT(d.departure_date, '%d/%m/%Y'), ' · còn ', d.capacity - d.reserved_seats, ' chỗ') AS ghi_chu
FROM tour_departures d WHERE d.id = @dep_last_seat
UNION ALL
SELECT 'c: nhanvien.hn@ mở đơn của chi nhánh HCM (phải 404)',
  CONCAT('http://localhost:3000/admin/bookings/', b.id), b.booking_code
FROM bookings b WHERE b.booking_code = 'DEMO-0002';
