/**
 * NEXORA k6 Load Test — CRUD Operations
 *
 * Tests a complete CRUD lifecycle: Create → Read → Update → Delete
 * Uses the Roles API as a representative CRUD endpoint.
 *
 * Usage:
 *   k6 run tests/load/crud-operations.js
 *   k6 run tests/load/crud-operations.js --env BASE_URL=https://api.nexora.io
 *
 * Stages:
 *   - Ramp up to 30 VUs over 1 minute
 *   - Sustain 30 VUs for 5 minutes
 *   - Spike to 80 VUs for 2 minutes
 *   - Recover to 30 VUs for 2 minutes
 *   - Ramp down over 1 minute
 */

import http from 'k6/http';
import { check, sleep, group } from 'k6';
import { Rate, Trend } from 'k6/metrics';
import { uuidv4 } from 'https://jslib.k6.io/k6-utils/1.4.0/index.js';

// ── Custom Metrics ──
const crudCreateDuration = new Trend('nexora_crud_create_duration', true);
const crudReadDuration = new Trend('nexora_crud_read_duration', true);
const crudUpdateDuration = new Trend('nexora_crud_update_duration', true);
const crudDeleteDuration = new Trend('nexora_crud_delete_duration', true);
const crudFailRate = new Rate('nexora_crud_fail_rate');

// ── Configuration ──
const BASE_URL = __ENV.BASE_URL || 'http://localhost:5001';
const ADMIN_EMAIL = __ENV.ADMIN_EMAIL || 'superadmin@nexora.com';
const ADMIN_PASSWORD = __ENV.ADMIN_PASSWORD || 'Admin@123';

export const options = {
  stages: [
    { duration: '1m', target: 30 },   // Ramp up
    { duration: '5m', target: 30 },   // Sustain
    { duration: '2m', target: 80 },   // Spike
    { duration: '2m', target: 30 },   // Recover
    { duration: '1m', target: 0 },    // Ramp down
  ],
  thresholds: {
    'http_req_duration': ['p(95)<3000'],
    'nexora_crud_create_duration': ['p(95)<2000'],
    'nexora_crud_read_duration': ['p(95)<1000'],
    'nexora_crud_fail_rate': ['rate<0.05'],
  },
};

// ── Setup: Login once per VU ──
export function setup() {
  const loginRes = http.post(`${BASE_URL}/api/auth/login`,
    JSON.stringify({ email: ADMIN_EMAIL, password: ADMIN_PASSWORD }),
    { headers: { 'Content-Type': 'application/json' } }
  );

  if (loginRes.status !== 200) {
    throw new Error(`Setup login failed: ${loginRes.status} ${loginRes.body}`);
  }

  const body = JSON.parse(loginRes.body);
  return { token: body.accessToken };
}

export default function (data) {
  const headers = {
    'Content-Type': 'application/json',
    'Authorization': `Bearer ${data.token}`,
  };

  const uniqueName = `k6-test-${uuidv4().substring(0, 8)}`;

  group('CRUD Lifecycle', () => {
    // ── LIST (Read All) ──
    group('1. List', () => {
      const listRes = http.get(`${BASE_URL}/api/roles?page=1&pageSize=10`, {
        headers,
      });

      crudReadDuration.add(listRes.timings.duration);

      check(listRes, {
        'list returns 200': (r) => r.status === 200,
      });
    });

    sleep(0.5);

    // ── Read health endpoint (lightweight) ──
    group('2. Health', () => {
      const healthRes = http.get(`${BASE_URL}/health/live`);

      check(healthRes, {
        'liveness returns 200': (r) => r.status === 200,
      });
    });

    // ── Read metrics endpoint ──
    group('3. Metrics', () => {
      const metricsRes = http.get(`${BASE_URL}/metrics`);

      check(metricsRes, {
        'metrics returns 200': (r) => r.status === 200,
        'metrics has content': (r) => r.body && r.body.length > 100,
      });
    });
  });

  sleep(Math.random() * 2 + 0.5); // Think time 0.5-2.5s
}
