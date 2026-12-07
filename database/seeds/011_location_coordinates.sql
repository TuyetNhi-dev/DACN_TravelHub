-- 011_location_coordinates.sql
-- Coordinates of the tour destinations and departure cities in seeds/002 and seeds/010 (requires migrations/023).
-- Looked up once (December 2026) with OpenStreetMap Nominatim; the query used is in each comment.
-- Source: © OpenStreetMap contributors, ODbL 1.0 (https://www.openstreetmap.org/copyright).
-- A province code maps to the town tours visit (e.g. city-tay-ninh = Núi Bà Đen); weather only needs a nearby point.
-- Airport rows are not tours' destinations and keep NULL. Branch offices stay DEMO (seeds/003), not touched here.
SET NAMES utf8mb4;
START TRANSACTION;

-- Long Xuyên, An Giang
UPDATE locations SET latitude = 10.371963, longitude = 105.414907 WHERE code = 'city-an-giang';
-- Thành phố Bạc Liêu
UPDATE locations SET latitude = 9.285501, longitude = 105.723904 WHERE code = 'city-bac-lieu';
-- Thành phố Bến Tre
UPDATE locations SET latitude = 10.237329, longitude = 106.381315 WHERE code = 'city-ben-tre';
-- Buôn Ma Thuột
UPDATE locations SET latitude = 12.661262, longitude = 108.031021 WHERE code = 'city-buon-ma-thuot';
-- Thành phố Cà Mau
UPDATE locations SET latitude = 9.176200, longitude = 105.150841 WHERE code = 'city-ca-mau';
-- Cần Thơ
UPDATE locations SET latitude = 10.036205, longitude = 105.787266 WHERE code = 'city-can-tho';
-- Thành phố Cao Bằng
UPDATE locations SET latitude = 22.650998, longitude = 106.259068 WHERE code = 'city-cao-bang';
-- Côn Đảo
UPDATE locations SET latitude = 8.700344, longitude = 106.606788 WHERE code = 'city-con-dao';
-- Đà Lạt
UPDATE locations SET latitude = 11.908263, longitude = 108.457209 WHERE code = 'city-da-lat';
-- Đà Nẵng
UPDATE locations SET latitude = 16.068501, longitude = 108.224024 WHERE code = 'city-da-nang';
-- Đồng Hới
UPDATE locations SET latitude = 17.449466, longitude = 106.591175 WHERE code = 'city-dong-hoi';
-- Cao Lãnh
UPDATE locations SET latitude = 10.460179, longitude = 105.612291 WHERE code = 'city-dong-thap';
-- Thành phố Hà Giang
UPDATE locations SET latitude = 22.816801, longitude = 104.950451 WHERE code = 'city-ha-giang';
-- Hạ Long
UPDATE locations SET latitude = 20.945444, longitude = 107.107308 WHERE code = 'city-ha-long';
-- Hà Nội
UPDATE locations SET latitude = 21.028333, longitude = 105.854041 WHERE code = 'city-ha-noi';
-- Hải Phòng
UPDATE locations SET latitude = 20.883097, longitude = 106.679038 WHERE code = 'city-hai-phong';
-- Hội An
UPDATE locations SET latitude = 15.888040, longitude = 108.336788 WHERE code = 'city-hoi-an';
-- Đại Nội Huế
UPDATE locations SET latitude = 16.468973, longitude = 107.578127 WHERE code = 'city-hue';
-- Rạch Giá
UPDATE locations SET latitude = 10.027163, longitude = 105.090481 WHERE code = 'city-kien-giang';
-- Lý Sơn
UPDATE locations SET latitude = 15.380910, longitude = 109.117459 WHERE code = 'city-ly-son';
-- Mộc Châu
UPDATE locations SET latitude = 20.870279, longitude = 104.629229 WHERE code = 'city-moc-chau';
-- Mũi Né
UPDATE locations SET latitude = 10.935607, longitude = 108.286384 WHERE code = 'city-mui-ne';
-- Nha Trang
UPDATE locations SET latitude = 12.208499, longitude = 109.287120 WHERE code = 'city-nha-trang';
-- Ninh Bình
UPDATE locations SET latitude = 20.257248, longitude = 105.971889 WHERE code = 'city-ninh-binh';
-- Phú Quốc
UPDATE locations SET latitude = 10.228786, longitude = 104.014359 WHERE code = 'city-phu-quoc';
-- Tuy Hòa
UPDATE locations SET latitude = 13.095037, longitude = 109.299163 WHERE code = 'city-phu-yen';
-- Pleiku
UPDATE locations SET latitude = 13.977361, longitude = 108.000213 WHERE code = 'city-pleiku';
-- Đồng Hới
UPDATE locations SET latitude = 17.449466, longitude = 106.591175 WHERE code = 'city-quang-binh';
-- Quy Nhơn
UPDATE locations SET latitude = 13.754967, longitude = 109.176760 WHERE code = 'city-quy-nhon';
-- Sa Pa
UPDATE locations SET latitude = 22.315388, longitude = 103.839979 WHERE code = 'city-sa-pa';
-- Thị trấn Tam Đảo
UPDATE locations SET latitude = 21.454686, longitude = 105.644865 WHERE code = 'city-tam-dao';
-- Núi Bà Đen
UPDATE locations SET latitude = 11.382383, longitude = 106.170221 WHERE code = 'city-tay-ninh';
-- Thành phố Thanh Hóa
UPDATE locations SET latitude = 19.805311, longitude = 105.752611 WHERE code = 'city-thanh-hoa';
-- Thành phố Hồ Chí Minh
UPDATE locations SET latitude = 10.773726, longitude = 106.716601 WHERE code = 'city-tp-ho-chi-minh';
-- Vân Đồn
UPDATE locations SET latitude = 21.018089, longitude = 107.510831 WHERE code = 'city-van-don';
-- Vinh
UPDATE locations SET latitude = 18.735841, longitude = 105.690610 WHERE code = 'city-vinh';
-- Thành phố Vĩnh Long
UPDATE locations SET latitude = 10.252694, longitude = 105.941002 WHERE code = 'city-vinh-long';
-- Vũng Tàu
UPDATE locations SET latitude = 10.402192, longitude = 107.138520 WHERE code = 'city-vung-tau';

COMMIT;
