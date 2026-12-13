-- 024_stats_indexes.sql
-- Index cho trang thống kê admin (/admin/thong-ke): mọi số liệu được cộng trong MySQL theo khoảng thời gian, nên
-- các cột lọc theo kỳ cần index. Chỉ thêm index, không đổi dữ liệu hay cột.
--   payments (status, paid_at):  doanh thu đã thu trong kỳ (status = 'succeeded' AND paid_at trong kỳ).
--   refunds  (status, created_at): tiền đã hoàn trong kỳ (ngày hoàn = ngày tạo yêu cầu hoàn, xem docs/architecture/api.md).
--   bookings (created_at): số đơn trong kỳ khi xem toàn quốc; idx_bookings_branch_created (selling_branch_id,
--     created_at) chỉ dùng được khi đã lọc theo chi nhánh.
-- Chạy trên DB đã có (máy đã cài từ trước):
--   docker exec -i saihanh-mysql sh -c 'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysql -uroot saihanh_db' \
--     < database/migrations/024_stats_indexes.sql
-- Máy mới: database/local/init-db.sh tự chạy cùng các migration khác.
ALTER TABLE payments ADD INDEX idx_payments_status_paid (status, paid_at);
ALTER TABLE refunds ADD INDEX idx_refunds_status_created (status, created_at);
ALTER TABLE bookings ADD INDEX idx_bookings_created (created_at);
