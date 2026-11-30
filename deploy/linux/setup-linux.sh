#!/usr/bin/env bash
set -euo pipefail

# Provision CA-PMS directories & permissions on Ubuntu/Debian VPS
sudo useradd --system --home /opt/capms --shell /usr/sbin/nologin capms || true
sudo mkdir -p /opt/capms /var/www/capms /var/lib/capms/vault /var/log/capms /etc/capms /var/backups/capms
sudo chown -R capms:capms /opt/capms /var/lib/capms /var/log/capms /var/backups/capms
sudo chmod 700 /var/lib/capms/vault /etc/capms

if [ ! -f /etc/capms/capms.env ]; then
  cat <<'EOF' | sudo tee /etc/capms/capms.env >/dev/null
ConnectionStrings__DefaultConnection="Host=127.0.0.1;Port=5432;Database=capms_prod;Username=capms_app;Password=REPLACE_WITH_STRONG_PASSWORD"
Cors__AllowedOrigins__0="https://pms.example.com"
EOF
  sudo chmod 600 /etc/capms/capms.env
  sudo chown capms:capms /etc/capms/capms.env
fi

sudo cp "$(dirname "$0")/capms-api.service" /etc/systemd/system/capms-api.service
sudo cp "$(dirname "$0")/nginx.conf" /etc/nginx/sites-available/capms
sudo ln -sf /etc/nginx/sites-available/capms /etc/nginx/sites-enabled/capms
sudo systemctl daemon-reload
sudo systemctl enable capms-api

echo "Setup complete. Deploy backend to /opt/capms, frontend dist/ to /var/www/capms, configure TLS with certbot, then start capms-api & reload nginx."
