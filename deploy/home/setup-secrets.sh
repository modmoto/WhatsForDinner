#!/bin/bash
# Run once on a machine with SSH access to both hosts. Writes prod.env and test.env on the home server and puts
# the new upload key into the clipboard. No secret is printed.
#   ./setup-secrets.sh <server as ssh host> <server ip> <home ssh host>
set -euo pipefail
server=$1 ip=$2 home=$3

key=$(openssl rand -hex 32)
for stage in prod test; do
    if [ $stage = prod ]; then port=6000 url=https://whatsfordinner.modmoto.dev container=prod
    else port=6001 url=https://test.whatsfordinner.modmoto.dev container=dev; fi

    password=$(ssh "$server" "docker exec mongo-db-whats-for-dinner-$container printenv MONGO_INITDB_ROOT_PASSWORD")
    printf 'STAGE=%s\nDB_HOST=%s\nDB_PORT=%s\nDB_SECRET=%s\nUPLOAD_URL=%s\nFILES_UPLOAD_KEY=%s\n' \
        "$stage" "$ip" "$port" "$password" "$url" "$key" |
        ssh "$home" "umask 077; cat > WhatsForDinner/deploy/home/$stage.env"
done

printf '%s' "$key" | pbcopy
echo "Done. Paste the clipboard as secret FILES_UPLOAD_KEY into whats-for-dinner-test and whats-for-dinner-prod."
