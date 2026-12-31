import http from 'k6/http';
import { check } from 'k6';

const baseUrl = __ENV.BASE_URL || 'http://localhost:5011';

export const options = {
  vus: 50,
  duration: '60s',
  summaryTrendStats: ['avg', 'med', 'p(95)', 'p(99)', 'max'],
};

export default function () {
  const page = Math.random() < 0.8 ? 1 : 2 + Math.floor(Math.random() * 9);
  const res = http.get(`${baseUrl}/api/quotes?page=${page}&size=12`, { tags: { name: 'quotes-list' } });
  check(res, { 'status is 200': (r) => r.status === 200 });
}
