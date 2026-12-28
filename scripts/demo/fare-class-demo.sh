#!/usr/bin/env bash
# DỮ LIỆU DEMO hạng giá (Lượt B) vào saihanh_public: hai lịch nhỏ có nhu cầu vượt số chỗ (fare-class-demo.sql).
# Sao lưu saihanh_public ra .local/ trước khi ghi. Chạy lại được nhiều lần. Không bao giờ chạy vào saihanh_db.
set -euo pipefail
cd "$(dirname "$0")/../.."

readonly DB=saihanh_public
readonly CONTAINER=saihanh-mysql
backup=".local/${DB}_before_fare_demo_$(date +%Y%m%d-%H%M%S).sql"

mysql_in() {
  docker exec -i "$CONTAINER" sh -c \
    'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysql -uroot --default-character-set=utf8mb4 "$@"' sh "$@"
}

docker exec "$CONTAINER" sh -c 'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysql -uroot -N -e "SHOW DATABASES"' \
  | grep -qx "$DB" || { echo "Dừng: chưa có $DB (scripts/demo/init-public-db.sh)." >&2; exit 1; }
mysql_in -N -e "SELECT demand FROM departure_forecasts LIMIT 1" "$DB" >/dev/null \
  || { echo "Dừng: $DB chưa chạy migration 033 và 034 (database/migrations)." >&2; exit 1; }

mkdir -p .local
docker exec "$CONTAINER" sh -c \
  'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysqldump -uroot --single-transaction --routines "$1"' sh "$DB" > "$backup"
echo "Đã sao lưu $DB vào $backup"

mysql_in --table "$DB" < scripts/demo/fare-class-demo.sql
echo "Xong. Bán theo hạng chỉ bật ở backend public-demo (RevenueManagement__FareClassesEnabled=true)."
echo "Hạng giá và mức giữ chỗ có ở lần tính dự báo kế tiếp: bấm \"Tính lại dự báo\" (ADMIN) hoặc chờ job ban đêm."
