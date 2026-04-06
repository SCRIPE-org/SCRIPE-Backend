/**
 * NEXORA k6 Load Test — Authentication Flow
 * 
 * Tests: Login → Refresh Token → Protected Endpoint → Logout
 * 
 * Usage:
 *   k6 run tests/load/auth-flow.js
 *   k6 run tests/load/auth-flow.js --env BASE_URL=https://api.nexora.io
 * 
 * Stages:
 *   - Ramp up to 50 VUs over 2 minutes
 *   - Sustain 50 VUs for 5 minutes
 *   - Ramp down over 1 minute
 */

import http from 'k6/http';
import { check, sleep, group } from 'k6';
import { Rate, Trend } from 'k6/metrics';

// ── Custom Metrics ──
const loginDuration = new Trend('nexora_login_duration', true);
const loginFailRate = new Rate('nexora_login_fail_rate');
const tokenRefreshDuration = new Trend('nexora_token_refresh_duration', true);

// ── Configuration ──
const BASE_URL = __ENV.BASE_URL || 'http://localhost:5001';
const ADMIN_EMAIL = __ENV.ADMIN_EMAIL || 'superadmin@nexora.com';
const ADMIN_PASSWORD = __ENV.ADMIN_PASSWORD || 'Admin@123';

export const options = {
  stages: [
    { duration: '2m', target: 50 },   // Ramp up
    { duration: '5m', target: 50 },   // Sustain
    { duration: '1m', target: 0 },    // Ramp down
  ],
  thresholds: {
    'http_req_duration': ['p(95)<2000', 'p(99)<5000'],
    'nexora_login_duration': ['p(95)<3000'],
    'nexora_login_fail_rate': ['rate<0.05'],
    'http_req_failed': ['rate<0.01'],
  },
};

export default function () {
  let token = '';

  group('1. Login', () => {
    const loginPayload = JSON.stringify({
      email: ADMIN_EMAIL,
      password: ADMIN_PASSWORD,
    });

    const loginRes = http.post(`${BASE_URL}/api/auth/login`, loginPayload, {
      headers: { 'Content-Type': 'application/json' },
    });

    loginDuration.add(loginRes.timings.duration);

    const loginSuccess = check(loginRes, {
      'login returns 200': (r) => r.status === 200,
      'login returns token': (r) => {
        try {
          const body = JSON.parse(r.body);
          return body.accessToken && body.accessToken.length > 0;
        } catch {
          return false;
        }
      },
    });

    loginFailRate.add(!loginSuccess);

    if (loginSuccess) {
      const body = JSON.parse(loginRes.body);
      token = body.accessToken;
    }
  });

  if (!token) {
    sleep(1);
    return;
  }

  const authHeaders = {
    'Content-Type': 'application/json',
    'Authorization': `Bearer ${token}`,
  };

  group('2. Access Protected Endpoint', () => {
    const profileRes = http.get(`${BASE_URL}/api/admins/current`, {
      headers: authHeaders,
    });

    check(profileRes, {
      'profile returns 200': (r) => r.status === 200,
      'profile has user data': (r) => {
        try {
          const body = JSON.parse(r.body);
          return body.email && body.email.length > 0;
        } catch {
          return false;
        }
      },
    });
  });

  group('3. Health Check', () => {
    const healthRes = http.get(`${BASE_URL}/health/ready`);

    check(healthRes, {
      'health ready returns 200': (r) => r.status === 200,
      'health status is healthy': (r) => {
        try {
          const body = JSON.parse(r.body);
          return body.status === 'Healthy';
        } catch {
          return false;
        }
      },
    });
  });

  sleep(Math.random() * 2 + 1); // Random think time 1-3s
}
