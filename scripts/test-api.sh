#!/usr/bin/env bash
# =============================================================================
# Test delle API con Newman (Postman da riga di comando), eseguito in Docker:
# non serve installare Node né Postman.
#
# Prerequisito: il progetto avviato  →  docker compose up -d
#
# Uso:
#   scripts/test-api.sh                 cartelle 1-5 (senza login)
#   scripts/test-api.sh --logged-in     anche la 6 (preferiti): chiede il cookie di sessione
#   scripts/test-api.sh --rate-limit    solo la 7: raffica fino al 429 (poi IP bloccato ~1 minuto)
#   scripts/test-api.sh --base-url http://localhost:9090
#   scripts/test-api.sh --report        salva anche il report JUnit in tests/api/results/
# =============================================================================
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
API_DIR="$ROOT/tests/api"
COLLECTION="MidnightCommit.postman_collection.json"
ENVIRONMENT="local.postman_environment.json"
IMAGE="${NEWMAN_IMAGE:-postman/newman:6-alpine}"

BASE_URL="http://localhost:8080"
LOGGED_IN=false
RATE_LIMIT=false
REPORT=false

usage() { sed -n '2,16p' "$0" | sed 's/^# \{0,1\}//'; }

while [[ $# -gt 0 ]]; do
  case "$1" in
    --base-url)   BASE_URL="${2:?--base-url vuole un indirizzo}"; shift 2 ;;
    --logged-in)  LOGGED_IN=true; shift ;;
    --rate-limit) RATE_LIMIT=true; shift ;;
    --report)     REPORT=true; shift ;;
    -h|--help)    usage; exit 0 ;;
    *) echo "Opzione sconosciuta: $1" >&2; usage >&2; exit 2 ;;
  esac
done
BASE_URL="${BASE_URL%/}"

# --- Docker: senza sudo se l'utente è nel gruppo docker, altrimenti con sudo ---
if docker info >/dev/null 2>&1; then
  DOCKER=(docker)
elif sudo -n true 2>/dev/null || [[ -t 0 ]]; then
  DOCKER=(sudo docker)
else
  echo "Docker non raggiungibile: avvialo con 'sudo systemctl start docker'." >&2; exit 1
fi

# --- Il sito risponde? (meglio un messaggio chiaro che 40 test falliti) ---
if ! curl -fsS -o /dev/null --max-time 5 "$BASE_URL/api/v1/auth/logout" -X POST; then
  echo "Nessuna risposta da $BASE_URL. Avvia il progetto con 'docker compose up -d' e riprova." >&2
  exit 1
fi

# --- Quali cartelle della collection eseguire ---
FOLDERS=()
if $RATE_LIMIT; then
  FOLDERS=("7. Rate limit (eseguire per ultima)")
else
  FOLDERS=("1. Catalogo" "2. Liste e filtri" "3. Scheda gioco" "4. Errori e validazione" "5. Auth senza login")
fi

ENV_VARS=(--env-var "baseUrl=$BASE_URL")

if $LOGGED_IN && ! $RATE_LIMIT; then
  echo "Valore del cookie .MidnightCommit.Auth (dal browser, dopo il login su $BASE_URL)."
  echo "Strumenti per sviluppatori → Application/Archiviazione → Cookie → $BASE_URL"
  # -s: non viene mostrato a schermo né salvato nella cronologia della shell
  read -rsp "Cookie: " AUTH_COOKIE; echo
  [[ -n "$AUTH_COOKIE" ]] || { echo "Cookie vuoto: annullato." >&2; exit 2; }
  FOLDERS+=("6. Preferiti (con login)")
  ENV_VARS+=(--env-var "authCookie=$AUTH_COOKIE")
fi

FOLDER_ARGS=()
for f in "${FOLDERS[@]}"; do FOLDER_ARGS+=(--folder "$f"); done

REPORT_ARGS=(--reporters cli)
MOUNT_MODE=ro
if $REPORT; then
  mkdir -p "$API_DIR/results"
  REPORT_ARGS=(--reporters cli,junit --reporter-junit-export "results/newman-$(date +%Y%m%d-%H%M%S).xml")
  MOUNT_MODE=rw
fi

echo "Newman → $BASE_URL"
printf '  • %s\n' "${FOLDERS[@]}"

# -t solo se c'è un terminale (colori); --network host: dal container, "localhost:8080"
# è la porta pubblicata da nginx sul computer.
TTY_ARGS=()
[[ -t 1 ]] && TTY_ARGS=(-t)

exec "${DOCKER[@]}" run --rm "${TTY_ARGS[@]}" --network host \
  -v "$API_DIR:/etc/newman:$MOUNT_MODE" \
  "$IMAGE" run "$COLLECTION" \
  --environment "$ENVIRONMENT" \
  "${ENV_VARS[@]}" \
  "${FOLDER_ARGS[@]}" \
  "${REPORT_ARGS[@]}"
