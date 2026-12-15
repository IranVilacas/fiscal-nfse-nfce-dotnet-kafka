#!/usr/bin/env bash
# Smoke test manual contra a API rodando (local ou docker compose).
# Uso: ./scripts/smoke-test.sh [base_url]
set -euo pipefail
BASE="${1:-http://localhost:8080}"

echo "== health =="
curl -s "$BASE/health"; echo

# dataEmissao precisa não estar no futuro: gera payload com a data atual.
python3 - <<'PY' > /tmp/nfse-smoke.json
import json, datetime
payload = json.load(open("examples/nfse.json"))
payload["dataEmissao"] = datetime.datetime.now(datetime.timezone.utc).isoformat()
payload["idempotencyKey"] = "smoke-" + datetime.datetime.now().strftime("%Y%m%d%H%M%S")
print(json.dumps(payload))
PY

echo "== emitir NFSe simulada =="
curl -s -X POST "$BASE/api/documentos/nfse" \
  -H "Content-Type: application/json" \
  -d @/tmp/nfse-smoke.json; echo

echo "== outbox pendentes =="
curl -s "$BASE/api/outbox/pendentes"; echo
