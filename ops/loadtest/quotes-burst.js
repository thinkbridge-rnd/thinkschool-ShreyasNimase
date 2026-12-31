import http from 'k6/http';
import { check } from 'k6';

const baseUrl = __ENV.BASE_URL || 'http://localhost:5011';

export const options = {
  scenarios: {
    burst: { executor: 'per-vu-iterations', vus: 100, iterations: 1 },
  },
  summaryTrendStats: ['avg', 'med', 'p(95)', 'p(99)', 'max'],
};

export default function () {
  const res = http.get(`${baseUrl}/api/quotes?page=1&size=12`, { tags: { name: 'quotes-burst' } });
  check(res, { 'status is 200': (r) => r.status === 200 });
}
