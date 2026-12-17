#!/usr/bin/env bash
# Smoke test do contrato HTTP — IDÊNTICO nos repos -java e -net.
# Uso: BASE_URL=http://localhost:8081 ./scripts/smoke.sh
set -euo pipefail
BASE_URL="${BASE_URL:-http://localhost:8080}"
API_KEY="${API_KEY:-lkd-demo-key}"
fail() { echo "❌ $1"; exit 1; }
ok()   { echo "✅ $1"; }

echo "Aguardando $BASE_URL/health ..."
for i in $(seq 1 60); do
  if curl -fsS "$BASE_URL/health" >/dev/null 2>&1; then break; fi
  sleep 2
  [ "$i" = 60 ] && fail "app não respondeu /health em 120s"
done
ok "/health ($(curl -fsS "$BASE_URL/health" | jq -r .stack))"

hdr=$(mktemp); body=$(mktemp); sbom=$(mktemp); deps=$(mktemp)
ct='Content-Type: application/json'
get() { curl -s -o "$body" -D "$hdr" -w '%{http_code}' "$BASE_URL$1"; }

# --- Peça 1: identidade do build -------------------------------------------------------
code=$(curl -s -o "$body" -D "$hdr" -w '%{http_code}' -H 'X-Correlation-Id: smoke-123' "$BASE_URL/api/build/info")
[ "$code" = 200 ] || fail "info devolveu $code: $(cat "$body")"
grep -qi '^x-correlation-id: smoke-123' "$hdr" || fail "correlation id não voltou no header"
jq -e 'keys == ["buildTool","commit","name","runtime","stack","version"] and .version == "1.0.0" and (.commit | length > 0)' "$body" >/dev/null || fail "info inesperado: $(cat "$body")"
name=$(jq -r .name "$body")
if [ -n "${EXPECTED_COMMIT:-}" ]; then
  [ "$(jq -r .commit "$body")" = "$EXPECTED_COMMIT" ] || fail "commit diferente do build (esperado $EXPECTED_COMMIT): $(cat "$body")"
fi
ok "info -> $(jq -c . "$body")"

# --- Peça 2: dependências que estão REALMENTE em execução --------------------------------
code=$(get "/api/build/dependencies")
[ "$code" = 200 ] || fail "dependencies devolveu $code: $(cat "$body")"
cp "$body" "$deps"
jq -e '.total > 0 and .direct > 0 and .direct < .total and (.items | length) == .total' "$deps" >/dev/null || fail "dependencies com totais inesperados: $(head -c 600 "$deps")"
jq -e 'all(.items[]; keys == ["direct","name","version"])' "$deps" >/dev/null || fail "dependencies com formato inesperado: $(head -c 600 "$deps")"
jq -e '([.items[] | select(.direct)] | length) == .direct' "$deps" >/dev/null || fail "contagem de diretas não bate: $(head -c 600 "$deps")"
ok "dependencies -> $(jq -c '{total, direct}' "$deps")"

code=$(get "/api/build/dependencies?limit=3")
[ "$code" = 200 ] || fail "dependencies?limit=3 devolveu $code"
jq -e --slurpfile all "$deps" '(.items | length) == 3 and .total == $all[0].total' "$body" >/dev/null || fail "limit ignorado: $(cat "$body")"
ok "dependencies?limit=3 -> 3 itens, total preservado"

# --- Peça 3: "por que este pacote está aqui?" -------------------------------------------
direct=$(jq -r 'first(.items[] | select(.direct)) | .name' "$deps")
transitive=$(jq -r 'first(.items[] | select(.direct | not)) | .name' "$deps")
code=$(curl -s -G -o "$body" -w '%{http_code}' --data-urlencode "name=$direct" "$BASE_URL/api/build/dependencies/why")
[ "$code" = 200 ] || fail "why (direta) devolveu $code: $(cat "$body")"
jq -e --arg root "$name" --arg n "$direct" '.name == $n and .path == [$root, $n]' "$body" >/dev/null || fail "why de dependência direta inesperado: $(cat "$body")"
ok "why direta -> $(jq -c .path "$body")"
code=$(curl -s -G -o "$body" -w '%{http_code}' --data-urlencode "name=$transitive" "$BASE_URL/api/build/dependencies/why")
[ "$code" = 200 ] || fail "why (transitiva) devolveu $code: $(cat "$body")"
jq -e --arg root "$name" --arg n "$transitive" '.path[0] == $root and .path[-1] == $n and (.path | length) >= 3' "$body" >/dev/null || fail "why de transitiva inesperado: $(cat "$body")"
ok "why transitiva -> $(jq -c .path "$body")"

code=$(get "/api/build/dependencies/why?name=nao-existe")
[ "$code" = 404 ] || fail "why inexistente devolveu $code (esperado 404)"
jq -e '.title == "Dependency not found" and (.correlationId | length > 0)' "$body" >/dev/null || fail "404 do why inesperado: $(cat "$body")"
code=$(get "/api/build/dependencies/why")
[ "$code" = 400 ] || fail "why sem name devolveu $code (esperado 400)"
jq -e '.title == "Missing parameter"' "$body" >/dev/null || fail "400 do why inesperado: $(cat "$body")"
ok "why -> 404 para desconhecida, 400 sem name"

# --- Peça 4: SBOM CycloneDX (pronto no Spring, à mão no .NET) ------------------------------
code=$(curl -s -o "$sbom" -D "$hdr" -w '%{http_code}' "$BASE_URL/api/build/sbom/application")
[ "$code" = 200 ] || fail "sbom devolveu $code"
grep -qi '^content-type: application/vnd.cyclonedx+json' "$hdr" || fail "sbom com Content-Type errado: $(grep -i '^content-type' "$hdr")"
jq -e '.bomFormat == "CycloneDX" and (.specVersion | startswith("1.")) and (.dependencies | length) > 0' "$sbom" >/dev/null || fail "sbom não é CycloneDX: $(head -c 400 "$sbom")"
jq -e 'all(.components[]; (.purl | startswith("pkg:")) and (.version | length > 0))' "$sbom" >/dev/null || fail "componente sem purl/version no sbom"
jq -e --slurpfile d "$deps" '[.components[] | (if .group then .group + ":" + .name else .name end) + "@" + .version] as $c | all($d[0].items[]; (.name + "@" + .version) as $i | $c | index($i) != null)' "$sbom" >/dev/null || fail "há dependência em execução fora do sbom"
ok "sbom -> CycloneDX $(jq -r .specVersion "$sbom"), $(jq '.components | length' "$sbom") componentes, $(wc -c < "$sbom" | tr -d ' ') bytes"
code=$(get "/api/build/sbom/outro")
[ "$code" = 404 ] || fail "sbom desconhecido devolveu $code (esperado 404)"
ok "sbom desconhecido -> 404"

# --- Peça 5: lock file (pronto no .NET, à mão no Maven) --------------------------------------
code=$(get "/api/build/lock")
[ "$code" = 200 ] || fail "lock devolveu $code: $(cat "$body")"
jq -e --slurpfile d "$deps" '.inSync == true and .drift == [] and .resolved == $d[0].total and .locked >= .resolved' "$body" >/dev/null || fail "o que está rodando difere do lock: $(cat "$body")"
ok "lock -> $(jq -c . "$body")"

# --- CRUD + API key + validação ------------------------------------------------------
payload='{"name":"Teclado","sku":"KB-001","price":199.90,"stock":10}'
post() { curl -s -o "$body" -D "$hdr" -w '%{http_code}' -X POST -H "$ct" -H "X-Api-Key: $API_KEY" -d "$1" "$BASE_URL/api/products"; }
code=$(curl -s -o "$body" -w '%{http_code}' -X POST -H "$ct" -d "$payload" "$BASE_URL/api/products")
[ "$code" = 401 ] || fail "POST sem api key devolveu $code (esperado 401)"
ok "POST sem api key -> 401"

code=$(post '{"name":"","sku":"","price":0,"stock":-1}')
[ "$code" = 400 ] || fail "POST inválido devolveu $code (esperado 400)"
jq -e '.errors.name and .errors.price and .errors.stock' "$body" >/dev/null || fail "400 sem errors camelCase: $(cat "$body")"
ok "POST inválido -> 400 com errors"

code=$(post "$payload")
[ "$code" = 201 ] || fail "POST válido devolveu $code: $(cat "$body")"
grep -qi '^location:' "$hdr" || fail "201 sem header Location"
id=$(jq -r .id "$body")
ok "POST -> 201 (id $id)"

code=$(get "/api/products/$id")
[ "$code" = 200 ] || fail "GET por id devolveu $code"
jq -e '.name == "Teclado" and .stock == 10 and (.createdAt | endswith("Z"))' "$body" >/dev/null || fail "GET com formato inesperado: $(cat "$body")"
grep -q '"price":199.90' "$body" || fail "escala do decimal perdida (esperado 199.90): $(cat "$body")"
ok "GET por id -> 200"

code=$(curl -s -o "$body" -w '%{http_code}' -X PUT -H "$ct" -H "X-Api-Key: $API_KEY" -d '{"name":"Teclado 2","sku":"KB-001","price":149.90,"stock":5}' "$BASE_URL/api/products/$id")
[ "$code" = 200 ] || fail "PUT devolveu $code: $(cat "$body")"
jq -e '.name == "Teclado 2" and .stock == 5' "$body" >/dev/null || fail "PUT inesperado: $(cat "$body")"
ok "PUT -> 200"

code=$(get "/api/products/000000000000000000000000")
[ "$code" = 404 ] || fail "GET inexistente devolveu $code"
jq -e '.status == 404 and .title == "Product not found" and (.correlationId | length > 0)' "$body" >/dev/null || fail "404 não é ProblemDetails: $(cat "$body")"
ok "GET inexistente -> 404"

code=$(curl -s -o /dev/null -w '%{http_code}' -X DELETE -H "X-Api-Key: $API_KEY" "$BASE_URL/api/products/$id")
[ "$code" = 204 ] || fail "DELETE devolveu $code"
ok "DELETE -> 204"

# Deixa um produto gravado para o CI mostrar o documento real no Mongo
code=$(post '{"name":"Teclado mecânico","sku":"KB-KEEP","price":199.90,"stock":10}')
[ "$code" = 201 ] || fail "POST do produto mantido devolveu $code: $(cat "$body")"
ok "produto KB-KEEP mantido para inspeção"

# --- Swagger ----------------------------------------------------------------------------
code=$(get "/openapi/v1.json")
[ "$code" = 200 ] || fail "openapi devolveu $code"
jq -e '.paths["/api/products"] and .paths["/api/build/info"] and .paths["/api/build/dependencies"] and .paths["/api/build/dependencies/why"] and .paths["/api/build/lock"] and .components.securitySchemes.ApiKey' "$body" >/dev/null || fail "openapi sem as rotas ou sem esquema ApiKey"
ok "openapi"

code=$(curl -s -L -o /dev/null -w '%{http_code}' "$BASE_URL/swagger")
[ "$code" = 200 ] || fail "swagger ui devolveu $code"
ok "swagger ui"

echo "🎉 smoke test OK em $BASE_URL"
