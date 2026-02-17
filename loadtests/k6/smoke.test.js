import http from 'k6/http';
import { check, sleep } from 'k6';

const BASE_URL = __ENV.BASE_URL || 'http://localhost:8080';
const FROM = __ENV.FROM || '2024-01-02';
const TO = __ENV.TO || '2024-02-10';
const MAX_ORDER_ID = Number(__ENV.MAX_ORDER_ID || 200000);
const MAX_CUSTOMER_ID = Number(__ENV.MAX_CUSTOMER_ID || 50000);

export const options = {
  scenarios: {
    baseline_smoke: {
      executor: 'constant-vus',
      vus: 4,
      duration: '25s',
      exec: 'baselineScenario'
    },
    optimized_smoke: {
      executor: 'constant-vus',
      vus: 4,
      duration: '25s',
      exec: 'optimizedScenario'
    }
  },
  thresholds: {
    'http_req_failed{scenario:baseline_smoke}': ['rate<0.01'],
    'http_req_failed{scenario:optimized_smoke}': ['rate<0.01'],
    'http_req_duration{scenario:baseline_smoke}': ['p(95)<1800', 'p(99)<2600'],
    'http_req_duration{scenario:optimized_smoke}': ['p(95)<900', 'p(99)<1300']
  }
};

function randomOrderId() {
  return 1 + Math.floor(Math.random() * MAX_ORDER_ID);
}

function randomCustomerId() {
  return 1 + Math.floor(Math.random() * MAX_CUSTOMER_ID);
}

function exercise(mode) {
  const orderId = randomOrderId();
  const customerId = randomCustomerId();

  const orderRes = http.get(`${BASE_URL}/api/v1/${mode}/orders/${orderId}`);
  check(orderRes, {
    [`${mode} order status 200`]: (r) => r.status === 200,
    [`${mode} order has correlation header`]: (r) => !!r.headers['X-Correlation-Id'] || !!r.headers['X-Correlation-ID'],
    [`${mode} order has sql metrics header`]: (r) => !!r.headers['X-Sql-Query-Count']
  });

  const searchRes = http.get(
    `${BASE_URL}/api/v1/${mode}/orders/search?status=Paid&region=APAC&from=${FROM}&to=${TO}&minTotal=20&maxTotal=400&q=customer&page=1&pageSize=20`
  );
  check(searchRes, {
    [`${mode} search status 200`]: (r) => r.status === 200,
    [`${mode} search shape`]: (r) => r.body && r.body.includes('"items"') && r.body.includes('"total"')
  });

  const customerRes = http.get(
    `${BASE_URL}/api/v1/${mode}/customers/${customerId}/orders?from=${FROM}&to=${TO}&page=1&pageSize=15`
  );
  check(customerRes, {
    [`${mode} customer orders status 200`]: (r) => r.status === 200,
    [`${mode} customer orders shape`]: (r) => r.body && r.body.includes('"items"')
  });

  if (__ITER % 8 === 0) {
    const patchRes = http.patch(
      `${BASE_URL}/api/v1/${mode}/orders/${orderId}/status`,
      JSON.stringify({ status: 'Processing' }),
      { headers: { 'Content-Type': 'application/json' } }
    );

    check(patchRes, {
      [`${mode} patch status`]: (r) => r.status === 204 || r.status === 404
    });
  }

  sleep(0.4);
}

export function baselineScenario() {
  exercise('baseline');
}

export function optimizedScenario() {
  exercise('optimized');
}
