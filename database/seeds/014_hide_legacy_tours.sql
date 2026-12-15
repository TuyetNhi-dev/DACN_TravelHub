-- 014_hide_legacy_tours.sql
-- Ẩn 50 tour TOUR001–TOUR050 (seed 002): lịch trình sinh theo mẫu (cặp "Khám phá X"/"Trải nghiệm X" trùng nội dung,
-- tour 5 ngày thiếu ngày 4, tuyến xe vô lý như Cần Thơ → Sa Pa 3 ngày), không đạt chất lượng của 80 tour seed 005
-- và 010. Chuyển sang 'paused' (nút "Ẩn" trong admin, mở lại được), KHÔNG xóa: đơn cũ trên các tour này vẫn mở
-- được, thống kê giữ nguyên. Kiểm 15/12/2026 trên DB local: không điểm đến nào mất hết tour, mỗi bộ sưu tập còn
-- ít nhất 1 tour, seed demo 001/002 không dùng các tour này (002 chọn lịch của tour published, mỗi chi nhánh còn
-- ≥ 72 lịch, cần tối đa 10).
-- Chạy lại được: chỉ đổi tour còn 'published'.
SET NAMES utf8mb4;
START TRANSACTION;

UPDATE tours
SET status = 'paused'
WHERE code REGEXP '^TOUR0[0-9]{2}$' AND status = 'published';

SELECT ROW_COUNT() AS hidden_tours;
COMMIT;

SELECT status, COUNT(*) AS tours FROM tours GROUP BY status ORDER BY status;
