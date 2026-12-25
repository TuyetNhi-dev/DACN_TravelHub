#!/usr/bin/env bash
# Creates saihanh_public, the database of the public demo (scripts/demo/public-demo.sh, docs/setup/deploy.md), in the
# LOCAL Docker MySQL (saihanh-mysql): every migration, every catalog seed, then the demo seeds 000 -> 001 -> 002.
# Only SQL files from this repository; never a dump of saihanh_db, which may hold real people's accounts.
# saihanh_db is backed up to .local/ first and otherwise not touched.
#   scripts/demo/init-public-db.sh                 create saihanh_public (stops if it already exists)
#   RESEED_DEMO=1 scripts/demo/init-public-db.sh   run only the demo seeds again (demo dates follow today)
# Then set the demo password: DB_NAME=saihanh_public scripts/demo/set-demo-password.sh
set -euo pipefail
cd "$(dirname "$0")/../.."

readonly CONTAINER=saihanh-mysql
readonly PUBLIC_DB=saihanh_public
readonly DEMO_SEEDS=(000_reset_demo 001_demo_operations 002_demo_stats)

root_sql() {
  docker exec -i "$CONTAINER" sh -c \
    'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysql -uroot --default-character-set=utf8mb4 "$@"' sh "$@"
}

run_file() {
  echo "SàiHành: chạy $1"
  root_sql "$PUBLIC_DB" < "$1"
}

if ! docker exec "$CONTAINER" true 2>/dev/null; then
  echo "Không thấy container $CONTAINER đang chạy (docker compose up -d)." >&2
  exit 1
fi
exists=$(root_sql -N -e "SELECT COUNT(*) FROM information_schema.schemata WHERE schema_name = '$PUBLIC_DB'")

if [[ "${RESEED_DEMO:-}" == 1 ]]; then
  if [[ "$exists" != 1 ]]; then
    echo "Chưa có $PUBLIC_DB: chạy script này không kèm RESEED_DEMO trước." >&2
    exit 1
  fi
  for seed in "${DEMO_SEEDS[@]}"; do run_file "database/seeds/demo/$seed.sql"; done
  echo "Đã chạy lại seed demo trên $PUBLIC_DB."
  exit 0
fi

if [[ "$exists" == 1 ]]; then
  echo "$PUBLIC_DB đã có. Chỉ chạy lại seed demo: RESEED_DEMO=1 $0" >&2
  exit 1
fi

mkdir -p .local
backup=".local/saihanh_db_before_public_db_$(date +%Y%m%d-%H%M%S).sql"
docker exec "$CONTAINER" sh -c \
  'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysqldump -uroot --single-transaction --routines "$MYSQL_DATABASE"' > "$backup"
echo "Đã sao lưu saihanh_db: $backup"

root_sql -e "CREATE DATABASE $PUBLIC_DB CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci"
# The API only reads and writes rows; schema changes stay with root and these files.
docker exec "$CONTAINER" sh -c 'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysql -uroot -e \
  "GRANT SELECT, INSERT, UPDATE, DELETE ON '"$PUBLIC_DB"'.* TO \`$MYSQL_USER\`@\`%\`"'

for file in database/migrations/*.sql database/seeds/*.sql; do run_file "$file"; done
for seed in "${DEMO_SEEDS[@]}"; do run_file "database/seeds/demo/$seed.sql"; done
echo "Xong: $PUBLIC_DB. Đặt mật khẩu demo MỚI: DB_NAME=$PUBLIC_DB scripts/demo/set-demo-password.sh"
