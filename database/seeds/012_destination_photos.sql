-- 012_destination_photos.sql
-- Ảnh cho tour đang bán CHƯA có ảnh, chọn theo ĐIỂM ĐẾN. Chỉ dùng ảnh Unsplash trong thư viện đã ghi nguồn
-- frontend/src/data/photo-library.ts (docs/design/image-credits.md). Bộ "mekong" là cảnh sông nước miền Tây nói
-- chung nên chú thích ghi "Miền Tây sông nước", không ghi tên tỉnh. Ảnh tourPlacePhotos lấy qua Unsplash API
-- (08/12/2026), từng ảnh đã mở xem. Đầu file sửa 2 ảnh từng gắn nhầm nhóm (Hang Múa, phố đèn lồng Hội An).
-- Chạy lại được: tour đã có ảnh thì bỏ qua. Cần MySQL 8.0.19+ (VALUES ROW). Sinh bằng
-- scripts/seeds/destination-photos/generate.cjs: sửa ở đó rồi sinh lại, không sửa tay file này.
SET NAMES utf8mb4;
START TRANSACTION;

-- Ảnh 1531737212413-667205e1cda7 không phải Sa Pa: gỡ khỏi các tour còn gắn nhãn sai.
DELETE FROM tour_images WHERE image_url LIKE '%photo-1531737212413-667205e1cda7?%'
  AND alt_text LIKE 'Sa Pa:%';

-- Ảnh 1778809848221-effdbae7037d không phải Hà Nội: gỡ khỏi các tour còn gắn nhãn sai.
DELETE FROM tour_images WHERE image_url LIKE '%photo-1778809848221-effdbae7037d?%'
  AND alt_text LIKE 'Hà Nội:%';

-- SH-MB-017: ảnh Sa Pa đúng địa danh vào vị trí đầu (ảnh bìa).
INSERT INTO tour_images (tour_id, image_url, alt_text, sort_order)
SELECT t.id, v.image_url, v.alt_text, v.sort_order
FROM tours t
CROSS JOIN (VALUES
  ROW(10, 'https://images.unsplash.com/photo-1665905905591-fb66b0496481?auto=format&fit=crop&w=1920&q=80', 'Sa Pa: Ruộng bậc thang trước mùa gặt bên nhà sàn'),
  ROW(20, 'https://images.unsplash.com/photo-1694083151799-6ffb745f62da?auto=format&fit=crop&w=1920&q=80', 'Sa Pa: Đỉnh Fansipan với lá cờ đỏ giữa trời xanh')
) AS v (sort_order, image_url, alt_text)
WHERE t.code = 'SH-MB-017'
  AND NOT EXISTS (SELECT 1 FROM tour_images existing WHERE existing.tour_id = t.id
    AND existing.image_url = v.image_url);

-- mekong: city-can-tho, city-ben-tre, city-vinh-long, city-dong-thap, city-an-giang
INSERT INTO tour_images (tour_id, image_url, alt_text, sort_order)
SELECT t.id, v.image_url, v.alt_text, (MOD(v.idx + 5 - MOD(t.id, 5), 5) + 1) * 10
FROM tours t
JOIN locations l ON l.id = t.destination_id
CROSS JOIN (VALUES
  ROW(0, 'https://images.unsplash.com/photo-1785048242910-f6ce720efb30?auto=format&fit=crop&w=1920&q=80', 'Miền Tây sông nước: Người đội nón lá chèo thuyền dọc rặng dừa nước'),
  ROW(1, 'https://images.unsplash.com/photo-1785047764664-8dee7d68208e?auto=format&fit=crop&w=1920&q=80', 'Miền Tây sông nước: Người phụ nữ chèo thuyền, phía xa là nhà nổi'),
  ROW(2, 'https://images.unsplash.com/photo-1624937195771-358add2e0d9d?auto=format&fit=crop&w=1920&q=80', 'Miền Tây sông nước: Người đàn ông trên chiếc thuyền xanh giữa sông'),
  ROW(3, 'https://images.unsplash.com/photo-1589562337460-9d825d2cd5a2?auto=format&fit=crop&w=1920&q=80', 'Miền Tây sông nước: Du khách đi thuyền trên sông ban ngày'),
  ROW(4, 'https://images.unsplash.com/photo-1580630873708-e0475b1856c4?auto=format&fit=crop&w=1920&q=80', 'Miền Tây sông nước: Cây xanh bên mặt nước ban ngày')
) AS v (idx, image_url, alt_text)
WHERE t.status = 'published' AND l.code IN ('city-can-tho', 'city-ben-tre', 'city-vinh-long', 'city-dong-thap', 'city-an-giang')
  AND NOT EXISTS (SELECT 1 FROM tour_images existing WHERE existing.tour_id = t.id);

-- hagiang: city-ha-giang
INSERT INTO tour_images (tour_id, image_url, alt_text, sort_order)
SELECT t.id, v.image_url, v.alt_text, (MOD(v.idx + 2 - MOD(t.id, 2), 2) + 1) * 10
FROM tours t
JOIN locations l ON l.id = t.destination_id
CROSS JOIN (VALUES
  ROW(0, 'https://images.unsplash.com/photo-1685584280839-a51ba5a1908d?auto=format&fit=crop&w=1920&q=80', 'Hà Giang: Bản làng giữa thung lũng, núi non trùng điệp'),
  ROW(1, 'https://images.unsplash.com/photo-1728613902676-1d8b4e10eee5?auto=format&fit=crop&w=1920&q=80', 'Hà Giang: Dãy núi đá vôi trong sương sớm trên đèo Mã Pì Lèng')
) AS v (idx, image_url, alt_text)
WHERE t.status = 'published' AND l.code IN ('city-ha-giang')
  AND NOT EXISTS (SELECT 1 FROM tour_images existing WHERE existing.tour_id = t.id);

-- caobang: city-cao-bang
INSERT INTO tour_images (tour_id, image_url, alt_text, sort_order)
SELECT t.id, v.image_url, v.alt_text, (MOD(v.idx + 2 - MOD(t.id, 2), 2) + 1) * 10
FROM tours t
JOIN locations l ON l.id = t.destination_id
CROSS JOIN (VALUES
  ROW(0, 'https://images.unsplash.com/photo-1697015556424-756b0f152f0c?auto=format&fit=crop&w=1920&q=80', 'Cao Bằng: Ruộng lúa chín giữa núi đá vôi ở Trùng Khánh nhìn từ trên cao'),
  ROW(1, 'https://images.unsplash.com/photo-1676557060110-ff0a202c33bd?auto=format&fit=crop&w=1920&q=80', 'Cao Bằng: Guồng nước tre bên sông, phía sau là núi đá vôi')
) AS v (idx, image_url, alt_text)
WHERE t.status = 'published' AND l.code IN ('city-cao-bang')
  AND NOT EXISTS (SELECT 1 FROM tour_images existing WHERE existing.tour_id = t.id);

-- condao: city-con-dao
INSERT INTO tour_images (tour_id, image_url, alt_text, sort_order)
SELECT t.id, v.image_url, v.alt_text, (MOD(v.idx + 2 - MOD(t.id, 2), 2) + 1) * 10
FROM tours t
JOIN locations l ON l.id = t.destination_id
CROSS JOIN (VALUES
  ROW(0, 'https://images.unsplash.com/photo-1694748678433-251bff9628b4?auto=format&fit=crop&w=1920&q=80', 'Côn Đảo: Mái cong chùa Vân Sơn, phía xa là núi'),
  ROW(1, 'https://images.unsplash.com/photo-1574417462817-a4e1aa71cc78?auto=format&fit=crop&w=1920&q=80', 'Côn Đảo: Đoàn xe máy trên con đường ven biển')
) AS v (idx, image_url, alt_text)
WHERE t.status = 'published' AND l.code IN ('city-con-dao')
  AND NOT EXISTS (SELECT 1 FROM tour_images existing WHERE existing.tour_id = t.id);

-- muine: city-mui-ne
INSERT INTO tour_images (tour_id, image_url, alt_text, sort_order)
SELECT t.id, v.image_url, v.alt_text, (MOD(v.idx + 2 - MOD(t.id, 2), 2) + 1) * 10
FROM tours t
JOIN locations l ON l.id = t.destination_id
CROSS JOIN (VALUES
  ROW(0, 'https://images.unsplash.com/photo-1777500822241-9d90e64e77f3?auto=format&fit=crop&w=1920&q=80', 'Mũi Né: Đồi cát đỏ dưới bầu trời mây trắng'),
  ROW(1, 'https://images.unsplash.com/photo-1602593046951-15df47929b58?auto=format&fit=crop&w=1920&q=80', 'Mũi Né: Bình minh trên đồi cát')
) AS v (idx, image_url, alt_text)
WHERE t.status = 'published' AND l.code IN ('city-mui-ne')
  AND NOT EXISTS (SELECT 1 FROM tour_images existing WHERE existing.tour_id = t.id);

-- phuyen: city-phu-yen
INSERT INTO tour_images (tour_id, image_url, alt_text, sort_order)
SELECT t.id, v.image_url, v.alt_text, (MOD(v.idx + 1 - MOD(t.id, 1), 1) + 1) * 10
FROM tours t
JOIN locations l ON l.id = t.destination_id
CROSS JOIN (VALUES
  ROW(0, 'https://images.unsplash.com/photo-1684087599987-7ba8b208a35c?auto=format&fit=crop&w=1920&q=80', 'Phú Yên: Mũi đất phủ cây xanh nhô ra biển')
) AS v (idx, image_url, alt_text)
WHERE t.status = 'published' AND l.code IN ('city-phu-yen')
  AND NOT EXISTS (SELECT 1 FROM tour_images existing WHERE existing.tour_id = t.id);

-- quangbinh: city-quang-binh
INSERT INTO tour_images (tour_id, image_url, alt_text, sort_order)
SELECT t.id, v.image_url, v.alt_text, (MOD(v.idx + 2 - MOD(t.id, 2), 2) + 1) * 10
FROM tours t
JOIN locations l ON l.id = t.destination_id
CROSS JOIN (VALUES
  ROW(0, 'https://images.unsplash.com/photo-1698658989153-a60a73549b4a?auto=format&fit=crop&w=1920&q=80', 'Quảng Bình: Thuyền trên sông Son trước cửa động Phong Nha'),
  ROW(1, 'https://images.unsplash.com/photo-1784351469687-b3cb0aca505f?auto=format&fit=crop&w=1920&q=80', 'Quảng Bình: Thuyền neo trong lòng động Phong Nha')
) AS v (idx, image_url, alt_text)
WHERE t.status = 'published' AND l.code IN ('city-quang-binh')
  AND NOT EXISTS (SELECT 1 FROM tour_images existing WHERE existing.tour_id = t.id);

-- quynhon: city-quy-nhon
INSERT INTO tour_images (tour_id, image_url, alt_text, sort_order)
SELECT t.id, v.image_url, v.alt_text, (MOD(v.idx + 1 - MOD(t.id, 1), 1) + 1) * 10
FROM tours t
JOIN locations l ON l.id = t.destination_id
CROSS JOIN (VALUES
  ROW(0, 'https://images.unsplash.com/photo-1745215342972-179b409c6549?auto=format&fit=crop&w=1920&q=80', 'Quy Nhơn: Ghềnh đá ven biển nước xanh ngọc')
) AS v (idx, image_url, alt_text)
WHERE t.status = 'published' AND l.code IN ('city-quy-nhon')
  AND NOT EXISTS (SELECT 1 FROM tour_images existing WHERE existing.tour_id = t.id);

-- tayninh: city-tay-ninh
INSERT INTO tour_images (tour_id, image_url, alt_text, sort_order)
SELECT t.id, v.image_url, v.alt_text, (MOD(v.idx + 2 - MOD(t.id, 2), 2) + 1) * 10
FROM tours t
JOIN locations l ON l.id = t.destination_id
CROSS JOIN (VALUES
  ROW(0, 'https://images.unsplash.com/photo-1770820727782-66b26d347e28?auto=format&fit=crop&w=1920&q=80', 'Tây Ninh: Tượng Phật vàng trên đỉnh núi Bà Đen'),
  ROW(1, 'https://images.unsplash.com/photo-1731052209437-5afd06bc0c9b?auto=format&fit=crop&w=1920&q=80', 'Tây Ninh: Tượng trên đỉnh núi Bà Đen giữa biển mây')
) AS v (idx, image_url, alt_text)
WHERE t.status = 'published' AND l.code IN ('city-tay-ninh')
  AND NOT EXISTS (SELECT 1 FROM tour_images existing WHERE existing.tour_id = t.id);

-- vungtau: city-vung-tau
INSERT INTO tour_images (tour_id, image_url, alt_text, sort_order)
SELECT t.id, v.image_url, v.alt_text, (MOD(v.idx + 1 - MOD(t.id, 1), 1) + 1) * 10
FROM tours t
JOIN locations l ON l.id = t.destination_id
CROSS JOIN (VALUES
  ROW(0, 'https://images.unsplash.com/photo-1669867399180-40275114b8c4?auto=format&fit=crop&w=1920&q=80', 'Vũng Tàu: Con đường ven biển nhìn từ trên cao')
) AS v (idx, image_url, alt_text)
WHERE t.status = 'published' AND l.code IN ('city-vung-tau')
  AND NOT EXISTS (SELECT 1 FROM tour_images existing WHERE existing.tour_id = t.id);

-- camau: city-ca-mau
INSERT INTO tour_images (tour_id, image_url, alt_text, sort_order)
SELECT t.id, v.image_url, v.alt_text, (MOD(v.idx + 1 - MOD(t.id, 1), 1) + 1) * 10
FROM tours t
JOIN locations l ON l.id = t.destination_id
CROSS JOIN (VALUES
  ROW(0, 'https://images.unsplash.com/photo-1601106835242-df0921bad4f3?auto=format&fit=crop&w=1920&q=80', 'Cà Mau: Dòng sông và nhà ven sông ở Thới Bình nhìn từ trên cao')
) AS v (idx, image_url, alt_text)
WHERE t.status = 'published' AND l.code IN ('city-ca-mau')
  AND NOT EXISTS (SELECT 1 FROM tour_images existing WHERE existing.tour_id = t.id);

-- lyson: city-ly-son
INSERT INTO tour_images (tour_id, image_url, alt_text, sort_order)
SELECT t.id, v.image_url, v.alt_text, (MOD(v.idx + 1 - MOD(t.id, 1), 1) + 1) * 10
FROM tours t
JOIN locations l ON l.id = t.destination_id
CROSS JOIN (VALUES
  ROW(0, 'https://images.unsplash.com/photo-1570511298607-cb0653eb919f?auto=format&fit=crop&w=1920&q=80', 'Lý Sơn: Con đường ven vách đá phủ cỏ xanh nhìn ra biển')
) AS v (idx, image_url, alt_text)
WHERE t.status = 'published' AND l.code IN ('city-ly-son')
  AND NOT EXISTS (SELECT 1 FROM tour_images existing WHERE existing.tour_id = t.id);

COMMIT;
