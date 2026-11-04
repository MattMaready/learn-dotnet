// Exercises 2 and 3: a k6 load test. Install k6 (https://k6.io/docs/get-started/installation/), then:
//   k6 run load-test.js                                      -> the cached products endpoint
//   k6 run -e PATH=/starve/blocking -e VUS=200 load-test.js  -> watch thread pool starvation
//   k6 run -e PATH=/starve/async    -e VUS=200 load-test.js  -> the fix
// Run "dotnet-counters monitor -n L24.FastApi" in another terminal to watch the thread pool.
import http from 'k6/http';
import { check } from 'k6';

const base = __ENV.BASE || 'http://localhost:5024';
const path = __ENV.PATH || '/api/products?category=camping';

export const options = {
  vus: Number(__ENV.VUS || 50),
  duration: __ENV.DURATION || '30s',
  thresholds: {
    http_req_duration: ['p(95)<150'],   // the performance goal, written down
    http_req_failed: ['rate<0.01'],
  },
};

export default function () {
  // A different user per virtual user, so the per-user rate limit doesn't kick in.
  const res = http.get(`${base}${path}`, { headers: { 'X-User-Id': `user-${__VU}` } });
  check(res, { 'status is 200': (r) => r.status === 200 });
}
