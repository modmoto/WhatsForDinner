#!/bin/sh
# Takes the newest code and image and restarts what changed. Run by cron.
set -e
cd "$(dirname "$0")"
git pull -q --ff-only
for stage in prod test; do
    docker compose --env-file "$stage.env" up -d --quiet-pull
done
