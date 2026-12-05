#!/bin/bash
# Runs once, when the docker-compose MySQL starts with an empty data volume (docker-entrypoint-initdb.d):
# every migration in number order, then every seed, into $MYSQL_DATABASE. Stops at the first failing file.
set -eo pipefail

for file in /saihanh/migrations/*.sql /saihanh/seeds/*.sql; do
  echo "SàiHành: chạy $(basename "$(dirname "$file")")/$(basename "$file")"
  mysql --default-character-set=utf8mb4 -uroot -p"$MYSQL_ROOT_PASSWORD" "$MYSQL_DATABASE" < "$file"
done
