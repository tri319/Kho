#!/usr/bin/env bash
set -euo pipefail

# Turnkey production deployment script for Ubuntu 22.04/24.04 VPS
# Runs: sqlserver + khobackend + nginx + certbot (Let's Encrypt auto-renewal)

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "${SCRIPT_DIR}/.." && pwd)"
cd "${REPO_ROOT}"

ENV_FILE="${REPO_ROOT}/.env"
COMPOSE_FILES=(-f "${REPO_ROOT}/docker-compose.yml" -f "${REPO_ROOT}/docker-compose.prod.yml")
BOOTSTRAP_TMPL="${REPO_ROOT}/deploy/nginx.bootstrap.conf.template"
HTTPS_TMPL="${REPO_ROOT}/deploy/nginx.https.conf.template"
ACTIVE_CONF="${REPO_ROOT}/deploy/nginx.active.conf"

if [[ ! -f "${ENV_FILE}" ]]; then
  echo "[ERROR] Khong tim thay file .env. Chay: cp .env.example .env && nano .env"
  exit 1
fi

if ! command -v docker >/dev/null 2>&1; then
  echo "[ERROR] Chua cai Docker. Chay tren Ubuntu:"
  echo "  curl -fsSL https://get.docker.com | sh"
  exit 1
fi

if ! docker compose version >/dev/null 2>&1; then
  echo "[ERROR] Chua co Docker Compose plugin (docker compose v2)."
  exit 1
fi

# Safely load key=value pairs from .env without shell eval
set -a
# shellcheck disable=SC1090
source "${ENV_FILE}"
set +a

require_var() {
  local name="$1"
  local val="${!name:-}"
  if [[ -z "${val}" || "${val}" == *"<CHANGE_ME"* ]]; then
    echo "[ERROR] Bien '${name}' trong .env chua duoc cau hinh hop le."
    exit 1
  fi
}

require_var "DOMAIN"
require_var "CERTBOT_EMAIL"
require_var "SA_PASSWORD"
require_var "JWT_SECRET_KEY"
require_var "KHO_BOOTSTRAP_ADMIN_USER"
require_var "KHO_BOOTSTRAP_ADMIN_PASSWORD"

if [[ "${#JWT_SECRET_KEY}" -lt 32 ]]; then
  echo "[ERROR] JWT_SECRET_KEY phai co it nhat 32 ky tu."
  exit 1
fi

if [[ ! "${DOMAIN}" =~ ^[A-Za-z0-9.-]+\.[A-Za-z]{2,}$ ]]; then
  echo "[ERROR] DOMAIN '${DOMAIN}' khong hop le (chi nhap hostname, khong co https://)."
  exit 1
fi

render_template() {
  local template_file="$1"
  local output_file="$2"
  sed "s/__DOMAIN__/${DOMAIN}/g" "${template_file}" > "${output_file}"
}

echo "[1/5] Kiem tra DNS cho ${DOMAIN}..."
if command -v getent >/dev/null 2>&1; then
  if ! getent hosts "${DOMAIN}" >/dev/null 2>&1; then
    echo "[WARNING] Chua phan giai duoc DNS cho '${DOMAIN}'. Dam bao ban ghi A da tro ve IP VPS va cho DNS cap nhat."
  fi
fi

# Ensure active nginx config exists before compose mounts it
PROJECT_NAME="${COMPOSE_PROJECT_NAME:-$(basename "${REPO_ROOT}" | tr '[:upper:]' '[:lower:]' | sed 's/[^a-z0-9_-]//g')}"
CERT_EXISTS=0
if docker run --rm -v "${PROJECT_NAME}_letsencrypt_certs:/etc/letsencrypt:ro" alpine test -f "/etc/letsencrypt/live/${DOMAIN}/fullchain.pem" >/dev/null 2>&1; then
  CERT_EXISTS=1
fi

if [[ "${CERT_EXISTS}" -eq 0 ]]; then
  echo "[2/5] Chua co chung chi SSL -> khoi dong che do HTTP bootstrap de xin Let's Encrypt..."
  render_template "${BOOTSTRAP_TMPL}" "${ACTIVE_CONF}"
else
  echo "[2/5] Da tim thay chung chi SSL cho ${DOMAIN}."
  render_template "${HTTPS_TMPL}" "${ACTIVE_CONF}"
fi

echo "[3/5] Build & khoi dong sqlserver, khobackend, nginx..."
docker compose "${COMPOSE_FILES[@]}" up -d --build sqlserver khobackend nginx

echo "[4/5] Cho backend san sang (health/ready)..."
READY=0
for i in $(seq 1 30); do
  if curl -sf -H "Host: ${DOMAIN}" "http://127.0.0.1/health" >/dev/null 2>&1 || \
     curl -sfk --resolve "${DOMAIN}:443:127.0.0.1" "https://${DOMAIN}/health/ready" >/dev/null 2>&1; then
    READY=1
    break
  fi
  sleep 2
done

if [[ "${READY}" -eq 0 ]]; then
  echo "[WARNING] Khong kiem tra duoc /health/ready trong 60s. Xem log: docker compose -f docker-compose.yml -f docker-compose.prod.yml logs --tail=80 khobackend"
fi

if [[ "${CERT_EXISTS}" -eq 0 ]]; then
  echo "[4b/5] Dang yeu cau chung chi SSL Let's Encrypt cho ${DOMAIN}..."
  docker compose "${COMPOSE_FILES[@]}" run --rm --entrypoint certbot certbot certonly \
    --webroot -w /var/www/certbot \
    -d "${DOMAIN}" \
    --email "${CERTBOT_EMAIL}" \
    --agree-tos \
    --no-eff-email \
    --non-interactive

  render_template "${HTTPS_TMPL}" "${ACTIVE_CONF}"
  docker compose "${COMPOSE_FILES[@]}" restart nginx
fi

echo "[5/5] Khoi dong dich vu tu gia han certbot & kiem tra HTTPS..."
docker compose "${COMPOSE_FILES[@]}" up -d certbot

sleep 3
echo "--- KET QUA KIEM TRA ---"
curl -sS -o /dev/null -w "GET https://${DOMAIN}/health => HTTP %{http_code}\n" "https://${DOMAIN}/health" || true
curl -sS -o /dev/null -w "GET https://${DOMAIN}/health/ready => HTTP %{http_code}\n" "https://${DOMAIN}/health/ready" || true
curl -sS -o /dev/null -w "GET https://${DOMAIN}/ => HTTP %{http_code}\n" "https://${DOMAIN}/" || true
curl -sS -o /dev/null -w "GET https://${DOMAIN}/swagger/index.html => HTTP %{http_code} (ky vong 404)\n" "https://${DOMAIN}/swagger/index.html" || true
curl -sS -o /dev/null -w "GET https://${DOMAIN}/metrics => HTTP %{http_code} (ky vong 403)\n" "https://${DOMAIN}/metrics" || true

echo ""
echo "[HOAN TAT] KhoXR da chay 24/7 tai: https://${DOMAIN}"
echo "  - Xem trang thai: docker compose -f docker-compose.yml -f docker-compose.prod.yml ps"
echo "  - Xem log:        docker compose -f docker-compose.yml -f docker-compose.prod.yml logs -f khobackend"
