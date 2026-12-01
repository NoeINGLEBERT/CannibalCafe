#!/usr/bin/env bash
# Adds the game route to an existing Caddy HTTPS site.
set -euo pipefail
cd "$(dirname "$0")"
host=${1:-}
[[ $(id -u) == 0 && "$host" =~ ^[a-z0-9-]+(\.[a-z0-9-]+)+$ ]] || {
    echo "Usage : sudo bash connect-jury.sh sylvian.ddns.net" >&2
    exit 2
}
getent passwd caddy >/dev/null
systemctl is-active --quiet caddy
systemctl is-active --quiet cannibalcafe-ai
config=/etc/caddy/Caddyfile
snippet=/etc/cannibalcafe/jury.caddy
install -d -m 0755 /etc/cannibalcafe /opt/cannibalcafe
exec 9>/run/cannibalcafe-config.lock
flock -x 9
backup=$(mktemp -d /etc/caddy/.cannibalcafe-XXXXXXXX)
cp -p "$config" "$backup/original"
if [[ -f "$snippet" ]]; then
    cp -p "$snippet" "$backup/previous-snippet"
fi

# Preserve every other site and refuse to guess if the host block is ambiguous.
python3 - "$host" "$config" "$backup/candidate" "$snippet" <<'PY'
import pathlib, re, sys
host, config, candidate, snippet = sys.argv[1:]
lines = pathlib.Path(config).read_text().splitlines(keepends=True)
pattern = re.compile(r'^\s*(?:https://)?' + re.escape(host) + r'\s*\{\s*(?:#.*)?$')
headers = [i for i, line in enumerate(lines) if pattern.fullmatch(line.rstrip())]
if len(headers) != 1:
    sys.exit("Le Caddyfile doit contenir exactement un bloc pour ce nom HTTPS.")
directive = "import " + snippet
position = headers[0] + 1
if not any(line.strip() == directive for line in lines):
    lines.insert(position, "\t" + directive + "\n")
elif position >= len(lines) or lines[position].strip() != directive:
    sys.exit("Un import existant du jeu doit être vérifié avant de le déplacer.")
pathlib.Path(candidate).write_text("".join(lines))
PY

install -m 0644 jury.caddy "$snippet.new"
mv -f "$snippet.new" "$snippet"
restore_snippet() {
    if [[ -f "$backup/previous-snippet" ]]; then
        cp -p "$backup/previous-snippet" "$snippet"
    else
        rm -f -- "$snippet"
    fi
}
if ! caddy validate --config "$backup/candidate" --adapter caddyfile >"$backup/validation.log" 2>&1; then
    restore_snippet
    echo "Configuration Caddy refusée. Diagnostic privé : $backup/validation.log" >&2
    exit 1
fi

if [[ ! -s /etc/cannibalcafe/ip-digest-key ]]; then
    (umask 077; openssl rand -hex 32 > /etc/cannibalcafe/ip-digest-key)
fi
install -m 0644 direct.py jury-acl.conf /opt/cannibalcafe/
install -m 0644 cannibalcafe-jury.service /etc/systemd/system/
systemctl daemon-reload
if ! cmp -s "$backup/original" "$config"; then
    restore_snippet
    echo "Le site Caddy a été modifié pendant la préparation. Relance la commande." >&2
    exit 1
fi
chmod --reference="$config" "$backup/candidate"
chown --reference="$config" "$backup/candidate"
mv -f "$backup/candidate" "$config"
site_changed=true
if cmp -s "$backup/original" "$config" && [[ -f "$backup/previous-snippet" ]] && cmp -s "$backup/previous-snippet" "$snippet"; then
    site_changed=false
fi
if "$site_changed" && ! systemctl reload caddy; then
    cp -p "$backup/original" "$config"
    restore_snippet
    systemctl reload caddy
    exit 1
fi
systemctl enable cannibalcafe-jury
systemctl restart cannibalcafe-jury
printf 'API du jury : https://%s/cannibalcafe\n' "$host"
