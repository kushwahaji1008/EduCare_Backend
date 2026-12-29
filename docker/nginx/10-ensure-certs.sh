#!/bin/sh
# Generates self-signed TLS cert for local/staging smoke if real cert not mounted (SEC-DATA-001)
set -eu
CERT_DIR="/etc/nginx/certs"
mkdir -p "$CERT_DIR"
if [ ! -f "$CERT_DIR/fullchain.pem" ] || [ ! -f "$CERT_DIR/privkey.pem" ]; then
  echo "[tls] No mounted cert found; refusing silent plaintext fallback — generating ephemeral dev cert via openssl."
  if command -v openssl >/dev/null 2>&1; then
    openssl req -x509 -nodes -newkey rsa:2048 -days 30 \
      -subj "/CN=localhost" \
      -keyout "$CERT_DIR/privkey.pem" \
      -out "$CERT_DIR/fullchain.pem" >/dev/null 2>&1
  else
    echo "[tls] ERROR: openssl unavailable and no certificate mounted in $CERT_DIR." >&2
    exit 1
  fi
fi
