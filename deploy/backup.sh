#!/usr/bin/env bash
# Nightly database backup. Cron example: 15 3 * * * /opt/homeenergymonitor/deploy/backup.sh
set -euo pipefail
cd "$(dirname "$0")/.."
mkdir -p backups
docker compose exec -T db pg_dump -U energy energy | gzip > "backups/energy-$(date +%F).sql.gz"
find backups -name 'energy-*.sql.gz' -mtime +30 -delete
