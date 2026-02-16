import http from 'k6/http';
import { check, sleep } from 'k6';

const BASE_URL = __ENV.BASE_URL || 'http://localhost:8080';
const FROM = __ENV.FROM || '2024-01-02';
const TO = __ENV.TO || '2024-02-10';

export const options = {
  scenarios: {
    baseline_load: {
      executor: 'ramping-vus',
      exec: 'baselineScenario',
      startVUs: 4,
      stages: [
        { duration: '30s', target: 20 },
        { duration: '60s', target: 40 },
        { duration: '30s', target: 0 }
      ],
      gracefulRampDown: '20s'
    },
    optimized_load: {
      executor: 'ramping-vus',
      exec: 'optimizedScenario',
      startVUs: 4,
      stages: [
        { duration: '30s', target: 20 },
        { duration: '60s', target: 40 },
        { duration: '30s', target: 0 }
      ],
      gracefulRampDown: '20s'
    }
  },
  thresholds: {
    'http_req_failed{scenario:baseline_load}': ['rate<0.01'],
    'http_req_failed{scenario:optimized_load}': ['rate<0.01'],
    'http_req_duration{scenario:baseline_load}': ['p(95)<2600', 'p(99)<3500'],
    'http_req_duration{scenario:optimized_load}': ['p(95)<1200', 'p(99)<1700']
  },
  summaryTrendStats: ['avg', 'med', 'p(90)', 'p(95)', 'p(99)', 'min', 'max']
};

function randomOrderId() {
  return 1 + Math.floor(Math.random() * 200000);
}

function randomCustomerId() {
  return 1 + Math.floor(Math.random() * 50000);
}

function runFlow(mode) {
  const orderId = randomOrderId();
  const customerId = randomCustomerId();

  const first = http.get(`${BASE_URL}/api/v1/${mode}/orders/${orderId}`);
  check(first, {
    [`${mode} details OK`]: (r) => r.status === 200,
    [`${mode} has DB metric header`]: (r) => !!r.headers['X-Sql-Query-Count']
  });

  const second = http.get(
    `${BASE_URL}/api/v1/${mode}/orders/search?status=Shipped&region=LATAM&from=${FROM}&to=${TO}&minTotal=15&maxTotal=500&q=customer&page=2&pageSize=25`
  );
  check(second, {
    [`${mode} search OK`]: (r) => r.status === 200,
    [`${mode} search has total`]: (r) => r.body && r.body.includes('"total"')
  });

  const third = http.get(
    `${BASE_URL}/api/v1/${mode}/customers/${customerId}/orders?from=${FROM}&to=${TO}&page=2&pageSize=25`
  );
  check(third, {
    [`${mode} customer list OK`]: (r) => r.status === 200,
    [`${mode} customer list has items`]: (r) => r.body && r.body.includes('"items"')
  });

  if (__ITER % 12 === 0) {
    const patch = http.patch(
      `${BASE_URL}/api/v1/${mode}/orders/${orderId}/status`,
      JSON.stringify({ status: 'Paid' }),
      { headers: { 'Content-Type': 'application/json' } }
    );

    check(patch, {
      [`${mode} patch accepted`]: (r) => r.status === 204 || r.status === 404
    });
  }

  sleep(0.25);
}

export function baselineScenario() {
  runFlow('baseline');
}

export function optimizedScenario() {
  runFlow('optimized');
}
