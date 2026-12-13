-- 025_tour_operations.sql
-- Điều hành tour (ROADMAP việc 13–16). Chỉ THÊM cột và index, không đổi hay xóa dữ liệu; mọi cột cho phép NULL.
--   booking_passengers.note        Ghi chú đặc biệt của từng khách (ăn chay, dị ứng, sức khỏe…), tùy chọn, tối đa 200
--                                  ký tự. Dữ liệu nhạy cảm: chỉ hiện trên đơn của khách và danh sách đoàn; không vào
--                                  email, thống kê hay trợ lý AI.
--   tour_departures.meeting_point  Điểm tập trung của lịch (admin nhập); thiếu thì email nhắc ghi "Nhân viên sẽ liên
--   tour_departures.meeting_time   hệ báo điểm đón". Giờ tập trung là giờ Việt Nam của ngày khởi hành.
--   booking_items.reminder_sent_at Lúc đã gửi email nhắc trước khởi hành (UTC). Tác vụ nền đặt cột này bằng UPDATE có
--                                  điều kiện (… WHERE reminder_sent_at IS NULL) trước khi gửi, gửi lỗi thì đặt lại NULL:
--                                  mỗi đơn được nhắc đúng một lần.
--   idx_booking_items_reminder     Tác vụ nhắc tìm đơn đã xác nhận chưa được nhắc.
-- Chạy trên DB đã có (sao lưu trước, xem docs/BAN-GIAO.md mục 6.3):
--   docker exec -i saihanh-mysql sh -c 'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysql -uroot saihanh_db' \
--     < database/migrations/025_tour_operations.sql
-- Máy mới: database/local/init-db.sh tự chạy cùng các migration khác.
ALTER TABLE booking_passengers ADD COLUMN note VARCHAR(200) NULL AFTER birth_date;
ALTER TABLE tour_departures
  ADD COLUMN meeting_point VARCHAR(255) NULL AFTER cancelled_at,
  ADD COLUMN meeting_time TIME NULL AFTER meeting_point;
ALTER TABLE booking_items
  ADD COLUMN reminder_sent_at DATETIME(6) NULL COMMENT 'UTC',
  ADD INDEX idx_booking_items_reminder (status, reminder_sent_at);
