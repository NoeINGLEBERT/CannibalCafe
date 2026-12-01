#!/usr/bin/env bash
# Installe le service privé et, si fourni, une clé réservée au tunnel de développement.
set -euo pipefail
cd "$(dirname "$0")"
test "$(id -u)" -eq 0
if ! /usr/bin/python3 -c 'import aiohttp' 2>/dev/null; then
    apt-get update -qq
    DEBIAN_FRONTEND=noninteractive apt-get install -y --no-install-recommends python3-aiohttp
fi
install -d -m 0755 /opt/cannibalcafe /etc/cannibalcafe
install -m 0644 game.py server.py /opt/cannibalcafe/
install -m 0644 cannibalcafe-ai.service /etc/systemd/system/
if [[ -f dev.pub ]]; then
    ssh-keygen -l -f dev.pub >/dev/null
    if ! id cannibalcafe-dev >/dev/null 2>&1; then
        useradd --system --no-create-home --shell /usr/sbin/nologin cannibalcafe-dev
    fi
    install -m 0644 dev.pub /etc/cannibalcafe/dev.pub
    install -m 0644 ssh-dev.conf /etc/ssh/sshd_config.d/72-cannibalcafe-dev.conf
    /usr/sbin/sshd -t
    systemctl reload ssh
fi
systemctl daemon-reload
systemctl enable --now cannibalcafe-ai
systemctl restart cannibalcafe-ai
