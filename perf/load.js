// k6 - custo de perguntar ao app "de que você é feito?"
// -----------------------------------------------------------------------------
// Script IDÊNTICO nos repos lkd-build-dependencias-5-java e lkd-build-dependencias-5-net.
// Só muda o ambiente (variáveis):
//   BASE_URL    URL do app            (default http://localhost:8080)
//   API_KEY     chave para o setup    (default lkd-demo-key)
//   STACK       nome do arquivo final (default: o "stack" devolvido por /health)
//   RESULTS_DIR pasta do summary JSON (default perf/results)
//
// Dois cenários, um DEPOIS do outro:
//   app  (30s, 50 VUs) produto por id, dependências (10 itens), why e lock: respostas de
//        tamanho parecido nos dois lados. É este que entra na comparação.
//   sbom (10s, 20 req/s) o documento CycloneDX inteiro. O tamanho é MUITO diferente entre
//        as stacks (número de dependências), então ele é medido à parte e não se compara em req/s.
//
// Quem mede o TEMPO DE BUILD é scripts/build-bench.sh. NÃO é benchmark definitivo.
// -----------------------------------------------------------------------------
import http from 'k6/http';
import { check, sleep } from 'k6';
import { textSummary } from 'https://jslib.k6.io/k6-summary/0.1.0/index.js';

const BASE_URL = (__ENV.BASE_URL || 'http://localhost:8080').replace(/\/$/, '');
const API_KEY = __ENV.API_KEY || 'lkd-demo-key';
const RESULTS_DIR = (__ENV.RESULTS_DIR || 'perf/results').replace(/\/$/, '');
const PRODUCTS = 50;
const DEPENDENCIES = 10;

export const options = {
  setupTimeout: '120s',
  scenarios: {
    app: {
      executor: 'constant-vus',
      exec: 'app',
      vus: 50,
      duration: '30s',
      gracefulStop: '5s',
    },
    sbom: {
      executor: 'constant-arrival-rate',
      exec: 'sbom',
      startTime: '36s',
      rate: 20,
      timeUnit: '1s',
      duration: '10s',
      preAllocatedVUs: 20,
    },
  },
  thresholds: {
    http_req_failed: ['rate<0.01'],
    'http_reqs{scenario:app}': ['count>0'],
    'http_req_duration{scenario:app}': ['p(95)<500'],
    'http_req_duration{endpoint:get-product}': ['p(95)<500'],
    'http_req_duration{endpoint:dependencies}': ['p(95)<500'],
    'http_req_duration{endpoint:why}': ['p(95)<500'],
    'http_req_duration{endpoint:lock}': ['p(95)<500'],
    'http_req_duration{endpoint:sbom}': ['p(95)<1000'],
  },
  summaryTrendStats: ['avg', 'p(50)', 'p(95)', 'p(99)'],
};

function waitUntilHealthy() {
  for (let i = 0; i < 60; i++) {
    const res = http.get(`${BASE_URL}/health`, { tags: { endpoint: 'setup' } });
    if (res.status === 200) {
      return res.json('stack') || 'unknown';
    }
    sleep(1);
  }
  throw new Error(`App não respondeu em ${BASE_URL}/health`);
}

export function setup() {
  const stack = waitUntilHealthy();

  const ids = [];
  const runId = Date.now();
  for (let i = 0; i < PRODUCTS; i++) {
    const payload = JSON.stringify({
      name: `Produto k6 ${i}`,
      sku: `K6-${runId}-${i}`,
      price: Number((10 + i * 1.5).toFixed(2)),
      stock: 100 + i,
    });
    const res = http.post(`${BASE_URL}/api/products`, payload, {
      headers: { 'Content-Type': 'application/json', 'X-Api-Key': API_KEY },
      tags: { endpoint: 'setup' },
    });
    if (res.status !== 201) {
      throw new Error(`Falha ao criar produto (${res.status}): ${res.body}`);
    }
    ids.push(res.json('id'));
  }

  const deps = http.get(`${BASE_URL}/api/build/dependencies?limit=${DEPENDENCIES}`, {
    tags: { endpoint: 'setup' },
  });
  if (deps.status !== 200) {
    throw new Error(`Falha ao listar dependências (${deps.status})`);
  }
  return { ids, stack, names: deps.json('items').map((d) => d.name) };
}

const pick = (list) => list[Math.floor(Math.random() * list.length)];

export function app(data) {
  const product = http.get(`${BASE_URL}/api/products/${pick(data.ids)}`, {
    tags: { endpoint: 'get-product', name: 'GET /api/products/{id}' },
  });
  check(product, { 'product 200': (r) => r.status === 200 });

  const deps = http.get(`${BASE_URL}/api/build/dependencies?limit=${DEPENDENCIES}`, {
    tags: { endpoint: 'dependencies', name: 'GET /api/build/dependencies' },
  });
  check(deps, { 'dependencies 200': (r) => r.status === 200 });

  const why = http.get(`${BASE_URL}/api/build/dependencies/why?name=${encodeURIComponent(pick(data.names))}`, {
    tags: { endpoint: 'why', name: 'GET /api/build/dependencies/why' },
  });
  check(why, { 'why 200': (r) => r.status === 200 });

  const lock = http.get(`${BASE_URL}/api/build/lock`, {
    tags: { endpoint: 'lock', name: 'GET /api/build/lock' },
  });
  check(lock, { 'lock in sync': (r) => r.status === 200 && r.json('inSync') === true });
}

export function sbom() {
  const res = http.get(`${BASE_URL}/api/build/sbom/application`, {
    tags: { endpoint: 'sbom', name: 'GET /api/build/sbom/application' },
  });
  check(res, { 'sbom 200': (r) => r.status === 200 });
}

export function handleSummary(data) {
  const stack = __ENV.STACK || (data.setup_data && data.setup_data.stack) || 'unknown';
  return {
    stdout: textSummary(data, { indent: ' ', enableColors: true }),
    [`${RESULTS_DIR}/summary-${stack}.json`]: JSON.stringify(data, null, 2),
  };
}
