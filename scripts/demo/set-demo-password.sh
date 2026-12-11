#!/usr/bin/env bash
# Sets DEMO_PASSWORD on the 7 demo accounts (@saihanh.example) of the LOCAL Docker database (saihanh-mysql).
# Backs the database up to .local/ first. Prints neither the password nor any hash.
# Usage (password taken from the clipboard, clipboard cleared after):
#   macOS:   DEMO_PASSWORD="$(pbpaste)" scripts/demo/set-demo-password.sh; pbcopy < /dev/null
#   Windows (Git Bash): DEMO_PASSWORD="$(cat /dev/clipboard)" scripts/demo/set-demo-password.sh
set -euo pipefail
: "${DEMO_PASSWORD:?Thiếu DEMO_PASSWORD}"
cd "$(dirname "$0")/../.."
mkdir -p .local

backup=".local/saihanh_db_before_demo_password_$(date +%Y%m%d-%H%M%S).sql"
docker exec saihanh-mysql sh -c \
  'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysqldump -uroot --single-transaction --routines "$MYSQL_DATABASE"' > "$backup"
echo "Đã sao lưu DB: $backup"

DEMO_PASSWORD="$DEMO_PASSWORD" python3 -I scripts/demo/demo_password_sql.py \
  | docker exec -i saihanh-mysql sh -c 'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysql -uroot -N "$MYSQL_DATABASE"'
