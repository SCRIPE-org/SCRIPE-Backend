# NEXORA Load Testing Suite

> Industry-standard load testing using [k6](https://k6.io/) (CNCF graduated project).

## Prerequisites

```bash
# Install k6 (Windows)
winget install k6

# Or via Chocolatey
choco install k6

# Or via Docker
docker pull grafana/k6
```

## Test Scripts

| Script | Purpose | VUs | Duration |
|---|---|---|---|
| `auth-flow.js` | Login → Profile → Health | 50 | ~8 min |
| `crud-operations.js` | CRUD lifecycle + spike test | 30→80→30 | ~11 min |

## Running Tests

### Basic Run
```bash
# Against local development server
k6 run tests/load/auth-flow.js

# Against staging/production
k6 run tests/load/auth-flow.js --env BASE_URL=https://api.staging.nexora.io
```

### With Custom Credentials
```bash
k6 run tests/load/auth-flow.js \
  --env BASE_URL=http://localhost:5001 \
  --env ADMIN_EMAIL=admin@test.com \
  --env ADMIN_PASSWORD=Test@123
```

### With Prometheus Output (connect to Grafana)
```bash
k6 run tests/load/auth-flow.js \
  --out experimental-prometheus-rw \
  --env K6_PROMETHEUS_RW_SERVER_URL=http://localhost:9090/api/v1/write
```

### With JSON Output (for CI/CD)
```bash
k6 run tests/load/auth-flow.js --out json=results.json
```

### Docker Run (no local install needed)
```bash
docker run -i grafana/k6 run - < tests/load/auth-flow.js
```

## SLA Thresholds

All tests enforce these SLA thresholds (fail the test if breached):

| Metric | Threshold | Impact |
|---|---|---|
| HTTP P95 Latency | < 2000ms | User experience |
| HTTP P99 Latency | < 5000ms | Tail latency |
| Login P95 Duration | < 3000ms | Auth performance |
| HTTP Error Rate | < 1% | Reliability |
| CRUD Failure Rate | < 5% | Data operations |

## Interpreting Results

```
✓ login returns 200
✓ login returns token
✓ profile returns 200

http_req_duration..............: avg=142.3ms  min=23ms  med=98ms  max=2.1s  p(90)=312ms  p(95)=456ms
http_reqs......................: 15234  189.17/s
nexora_login_duration..........: avg=245ms   min=89ms  med=198ms max=1.8s  p(95)=534ms
nexora_login_fail_rate.........: 0.00%  ✓ 0  ✗ 5078
```

- **avg**: Average — less useful for SLAs
- **p(95)**: 95th percentile — "95% of requests are faster than this"
- **p(99)**: 99th percentile — tail latency
- **max**: Worst case — often noise, but watch for outliers

## CI/CD Integration

Add to your GitHub Actions workflow:

```yaml
- name: Load Test
  uses: grafana/k6-action@v0.3.1
  with:
    filename: tests/load/auth-flow.js
  env:
    BASE_URL: ${{ secrets.STAGING_API_URL }}
    ADMIN_EMAIL: ${{ secrets.LOAD_TEST_EMAIL }}
    ADMIN_PASSWORD: ${{ secrets.LOAD_TEST_PASSWORD }}
```
