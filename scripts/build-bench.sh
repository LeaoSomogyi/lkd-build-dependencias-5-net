#!/usr/bin/env bash
# Tempo e tamanho do BUILD — IDÊNTICO nos repos -java e -net.
# O que muda entre as stacks (imagem, comandos) está em scripts/build-bench.env.
#
# Uso: ./scripts/build-bench.sh            (3 rodadas; RUNS=1 para uma passada rápida)
# Só precisa de Docker. Tudo roda DENTRO do container do SDK, com o cache de pacotes vazio
# no começo de cada rodada. O download da imagem do SDK não entra na conta.
#
# Fases medidas, em segundos:
#   cold         cache vazio: baixa as dependências e compila
#   clean        apaga os artefatos e recompila (cache de pacotes cheio)
#   noop         roda de novo sem mudar nada
#   incremental  muda UM arquivo-fonte e roda de novo
set -euo pipefail
cd "$(dirname "$0")/.."
# shellcheck disable=SC1091
. scripts/build-bench.env
RUNS="${RUNS:-3}"
CPUS="${CPUS:-2}"
MEMORY="${MEMORY:-3g}"
OUT="perf/results/build-${BENCH_STACK}.json"
mkdir -p perf/results

# Roda dentro do container. O fonte entra somente leitura e é copiado sem os artefatos locais.
inner='
set -euo pipefail
mkdir -p /work && cd /src
tar --exclude=.git --exclude=target --exclude=bin --exclude=obj -cf - . | tar -xf - -C /work
cd /work
now() { date +%s%N; }
run() { # run <comando>: devolve segundos com 2 casas
  local start end
  start=$(now)
  bash -c "$1" >/tmp/build.log 2>&1 || { tail -60 /tmp/build.log >&2; exit 1; }
  end=$(now)
  awk -v ns=$((end - start)) "BEGIN { printf \"%.2f\", ns / 1e9 }"
}
cold=$(run "$BENCH_BUILD")
bash -c "$BENCH_CLEAN" >/dev/null 2>&1
clean=$(run "$BENCH_BUILD")
noop=$(run "$BENCH_BUILD")
printf "\n// build-bench\n" >> "$BENCH_TOUCH"
incremental=$(run "$BENCH_BUILD")
cache_kb=$(du -sk "$BENCH_CACHE" | cut -f1)
artifact_kb=$(du -sk "$BENCH_ARTIFACT" | cut -f1)
libraries=$(bash -c "$BENCH_LIBRARIES")
printf "{\"cold\":%s,\"clean\":%s,\"noop\":%s,\"incremental\":%s,\"packageCacheKb\":%s,\"artifactKb\":%s,\"libraries\":%s}\n" \
  "$cold" "$clean" "$noop" "$incremental" "$cache_kb" "$artifact_kb" "$libraries"
'

docker pull -q "$BENCH_IMAGE" >/dev/null
results=$(mktemp)
for i in $(seq 1 "$RUNS"); do
  echo "Rodada $i/$RUNS ($BENCH_STACK, $BENCH_IMAGE, $CPUS CPUs, $MEMORY) ..." >&2
  docker run --rm --cpus "$CPUS" --memory "$MEMORY" -v "$PWD":/src:ro \
    -e BENCH_BUILD="$BENCH_BUILD" -e BENCH_CLEAN="$BENCH_CLEAN" -e BENCH_TOUCH="$BENCH_TOUCH" \
    -e BENCH_CACHE="$BENCH_CACHE" -e BENCH_ARTIFACT="$BENCH_ARTIFACT" -e BENCH_LIBRARIES="$BENCH_LIBRARIES" \
    --entrypoint bash "$BENCH_IMAGE" -c "$inner" | tee -a "$results"
done

# Mediana por campo. A imagem final só entra se já existir (docker compose build).
image_bytes=$(docker image inspect -f '{{.Size}}' "$BENCH_RUNTIME_IMAGE" 2>/dev/null || echo null)
jq -s --arg stack "$BENCH_STACK" --arg image "$BENCH_IMAGE" --argjson cpus "$CPUS" --arg memory "$MEMORY" \
  --argjson runtimeImageBytes "$image_bytes" '
  def median: sort | if length % 2 == 1 then .[(length - 1) / 2] else (.[length / 2 - 1] + .[length / 2]) / 2 end;
  . as $runs
  | { stack: $stack, sdkImage: $image, cpus: $cpus, memory: $memory, runs: $runs,
      median: ($runs[0] | keys_unsorted | map(. as $k | { key: $k, value: ($runs | map(.[$k]) | median) }) | from_entries),
      runtimeImageBytes: $runtimeImageBytes }' "$results" > "$OUT"
echo "Resultado em $OUT" >&2
jq -c '{stack, median, runtimeImageBytes}' "$OUT"
