import http from 'k6/http';
import { check } from 'k6';

const base = __ENV.BASE_URL || 'http://localhost:5080';

export const options = { vus: 10, duration: '30s' };

export default function () {
  const res = http.get(`${base}/api/perf/authors-slow?take=100`);
  check(res, { 'status is 200': (r) => r.status === 200 });
}