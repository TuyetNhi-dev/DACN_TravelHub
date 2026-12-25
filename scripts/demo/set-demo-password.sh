#!/usr/bin/env bash
# Sets DEMO_PASSWORD on the 7 demo accounts (@saihanh.example) of the LOCAL Docker database (saihanh-mysql).
# DB_NAME picks the schema: saihanh_db (default) or saihanh_public (public demo, scripts/demo/init-public-db.sh).
# Backs the database up to .local/ first. Prints neither the password nor any hash.
# Usage (password taken from the clipboard, clipboard cleared after):
#   macOS:   DEMO_PASSWORD="$(pbpaste)" scripts/demo/set-demo-password.sh; pbcopy < /dev/null
#   Windows (Git Bash): DEMO_PASSWORD="$(cat /dev/clipboard)" scripts/demo/set-demo-password.sh
set -euo pipefail
: "${DEMO_PASSWORD:?Thiếu DEMO_PASSWORD}"
DB_NAME="${DB_NAME:-saihanh_db}"
case "$DB_NAME" in
  saihanh_db | saihanh_public) ;;
  *) echo "DB_NAME chỉ nhận saihanh_db hoặc saihanh_public." >&2; exit 1 ;;
esac
cd "$(dirname "$0")/../.."
mkdir -p .local

backup=".local/${DB_NAME}_before_demo_password_$(date +%Y%m%d-%H%M%S).sql"
docker exec saihanh-mysql sh -c \
  'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysqldump -uroot --single-transaction --routines "$1"' sh "$DB_NAME" > "$backup"
echo "Đã sao lưu DB: $backup"

DEMO_PASSWORD="$DEMO_PASSWORD" python3 -I scripts/demo/demo_password_sql.py \
  | docker exec -i saihanh-mysql sh -c 'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysql -uroot -N "$1"' sh "$DB_NAME"
