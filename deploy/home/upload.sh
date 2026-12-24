#!/bin/sh
ssh="ssh -i /ssh/key -o UserKnownHostsFile=/ssh/known_hosts -o StrictHostKeyChecking=yes"
while true; do
    if [ -d /data/files/recipes ]; then
        # keeps the owner, so the app on the server can read and delete the files; unfinished ones start with a dot
        rsync -a --numeric-ids --exclude='.*' -e "$ssh" /data/files/recipes/ "$SERVER:$SERVER_FILES/recipes/" \
            || echo "upload failed, next try in a minute"
    fi
    sleep 60
done
