// =============================================================================
// EduCare Load Test (k6) — 1,000 Concurrent Active Sessions
// Covers NFR-PERF-001 (read p95 <= 500ms), NFR-PERF-002 (write p95 <= 800ms),
//        NFR-PERF-003 (dashboard p95 <= 1000ms), NFR-SCALE-001 (1,000 VUs).
// Usage:
//   BASE_URL=https://staging.educare.example \
//   SESSION_COOKIE="educare_sid=...; XSRF-TOKEN=..." \
//   CSRF_TOKEN="..." \
//   k6 run scripts/load-test-k6.js
// =============================================================================
import http from 'k6/http';
import { check, sleep } from 'k6';

const BASE_URL = __ENV.BASE_URL || 'http://localhost:8080';
const SESSION_COOKIE = __ENV.SESSION_COOKIE || '';
const CSRF_TOKEN = __ENV.CSRF_TOKEN || '';

export const options = {
  stages: [
    { duration: '1m', target: 200 },
    { duration: '2m', target: 1000 },
    { duration: '3m', target: 1000 },
    { duration: '1m', target: 0 },
  ],
  thresholds: {
    http_req_failed: ['rate<0.01'],
    'http_req_duration{kind:read}': ['p(95)<=500'],
    'http_req_duration{kind:write}': ['p(95)<=800'],
    'http_req_duration{kind:dashboard}': ['p(95)<=1000'],
  },
};

export default function () {
  const headers = SESSION_COOKIE ? { Cookie: SESSION_COOKIE } : {};

  // Public readiness probe
  const health = http.get(`${BASE_URL}/health/ready`, { tags: { kind: 'read' } });
  check(health, { 'health/ready 200': (r) => r.status === 200 });

  if (SESSION_COOKIE) {
    // Ordinary read
    const me = http.get(`${BASE_URL}/api/v1/auth/me`, { headers, tags: { kind: 'read' } });
    check(me, { 'auth/me 200': (r) => r.status === 200 });

    // Role-scoped dashboard summary
    const dash = http.get(`${BASE_URL}/api/v1/reports/dashboard`, { headers, tags: { kind: 'dashboard' } });
    check(dash, { 'dashboard 200': (r) => r.status === 200 });

    // Write probe (idempotent preference upsert when CSRF provided)
    if (CSRF_TOKEN) {
      const prefRes = http.put(
        `${BASE_URL}/api/v1/communications/preferences`,
        JSON.stringify({ channel: 2, category: 'General', isOptedOut: false }),
        {
          headers: { ...headers, 'Content-Type': 'application/json', 'X-CSRF-TOKEN': CSRF_TOKEN },
          tags: { kind: 'write' },
        }
      );
      check(prefRes, { 'write 200': (r) => r.status === 200 });
    }
  }

  sleep(1);
}
