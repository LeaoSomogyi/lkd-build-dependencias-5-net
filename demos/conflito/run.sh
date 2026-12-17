#!/usr/bin/env bash
# Peça 6: o que o NuGet faz quando o projeto pede uma versão mais ANTIGA do que uma dependência exige?
# Roda os dois modos e FALHA se o comportamento não for o descrito. Precisa do .NET 10 SDK (ou rode no container, ver README).
set -euo pipefail
cd "$(dirname "$0")"
export DOTNET_CLI_UI_LANGUAGE=en DOTNET_NOLOGO=1

log=$(mktemp)
trap 'rm -rf "$log" obj bin' EXIT
rm -rf obj bin

echo "== 1) Padrão: o projeto pede MongoDB.Bson 3.13.0, o MongoDB.Driver 3.14.1 exige >= 3.14.1"
if dotnet restore Conflito.csproj >"$log" 2>&1; then
  cat "$log"
  echo "❌ o restore deveria ter falhado com NU1605"
  exit 1
fi
if ! grep -q 'error NU1605' "$log"; then
  cat "$log"
  echo "❌ o restore falhou, mas não por NU1605"
  exit 1
fi
grep -m1 -A3 'error NU1605' "$log"
echo "✅ restore barrado: downgrade é erro por padrão"

echo
echo "== 2) Com o NU1605 silenciado (-p:Estrito=false): o comportamento padrão do Maven"
rm -rf obj
if ! dotnet restore Conflito.csproj -p:Estrito=false >"$log" 2>&1; then
  cat "$log"
  echo "❌ o restore deveria ter passado"
  exit 1
fi
resolved=$(grep -o '"MongoDB.Bson/[^"]*"' obj/project.assets.json | sort -u || true)
echo "versão resolvida: $resolved"
if [ "$resolved" != '"MongoDB.Bson/3.13.0"' ]; then
  echo "❌ esperado MongoDB.Bson/3.13.0"
  exit 1
fi
echo "✅ resolveu a 3.13.0: o driver 3.14.1 vai rodar com um Bson mais antigo do que o testado com ele"
