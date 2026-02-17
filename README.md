# dotnet-api-performance-lab

A portfolio repository that demonstrates realistic .NET API performance diagnosis and optimization with measurable before/after behavior.

## What this repo demonstrates
- .NET Web API split into two comparable modes:
  - Baseline (intentionally slow): `/api/v1/baseline/...`
  - Optimized: `/api/v1/optimized/...`
- Same response contracts for both modes, so latency comparisons are meaningful.
- EF Core + SQL Server data access with deterministic large-scale seed data.
- Redis caching for hot read paths with TTL and invalidation on writes.
- Serilog structured request logs with correlation IDs.
- SQL query count + total DB time captured per request.
- k6 smoke + load tests with thresholds and p95/p99 output.
- Docker Compose local stack (`api`, `sqlserver`, `redis`) and CI smoke validation.

## Tech stack
- .NET 8 Web API (compatible fallback from .NET 9 requirement)
- EF Core SQL Server provider
- SQL Server 2022 container
- Redis 7
- Serilog
- Swagger/OpenAPI
- Docker + Docker Compose
- k6 (JavaScript)

## Architecture
```text
                  +-------------------------+
                  |        k6 tests         |
                  | smoke.test.js / load    |
                  +-----------+-------------+
                              |
                              v
+---------------------+   HTTP API    +------------------------+
|  Baseline routes    |<------------->|   Optimized routes     |
| /api/v1/baseline/*  |               | /api/v1/optimized/*    |
+---------------------+               +-----------+------------+
            |                                      |
            | EF Core                              | EF Core + cache
            v                                      v
      +-------------+                       +---------------+
      | SQL Server  |<--------------------->| Redis cache   |
      +-------------+                       +---------------+
```

Detailed walkthrough: `docs/architecture-baseline-vs-optimized.md`

## API endpoints (both modes)
- `GET /api/v1/{mode}/orders/{id}`
- `GET /api/v1/{mode}/orders/search?status=&region=&from=&to=&minTotal=&maxTotal=&q=&page=&pageSize=`
- `GET /api/v1/{mode}/customers/{id}/orders?from=&to=&page=&pageSize=`
- `PATCH /api/v1/{mode}/orders/{id}/status`

Where `{mode}` is `baseline` or `optimized`.

## Data model
- `Customer(Id, Name, Email, Region)`
- `Order(Id, CustomerId, Status, CreatedAt, TotalAmount)`
- `OrderItem(Id, OrderId, ProductSku, Quantity, UnitPrice)`

## Run locally with Docker Compose
1. Copy `.env.example` to `.env` and adjust values if needed.
2. Start the stack:
   ```bash
   docker compose up --build
   ```
3. API health:
   ```bash
   curl http://localhost:8080/health
   ```
4. Swagger (dev): `http://localhost:8080/swagger`

## Seeding
The deterministic seed generator targets:
- 50,000 customers
- 200,000 orders
- 800,000 order items (4 per order)

### Option A: auto-seed on startup
Set in `.env`:
```bash
SEED_ENABLED=true
```
Then run:
```bash
docker compose up --build
```

### Option B: run one-shot seed command
```bash
docker compose run --rm api --seed
```

Expected time/resource guidance:
- Typical laptop: ~2-8 minutes depending on CPU/disk/available RAM and Docker limits.
- Recommended memory: 6GB+ available for Docker Desktop when using full dataset.

## k6 load tests
Location: `loadtests/k6`
- `smoke.test.js` (quick confidence)
- `load.test.js` (staged ramp)

### Example commands
```bash
k6 run --summary-trend-stats="med,p(95),p(99)" loadtests/k6/smoke.test.js
```

```bash
k6 run --summary-trend-stats="avg,med,p(90),p(95),p(99),min,max" -e BASE_URL=http://localhost:8080 loadtests/k6/load.test.js
```

### Convenience scripts
```bash
./scripts/run-k6-smoke.sh
./scripts/run-k6-load.sh
```

### npm scripts (optional)
```bash
cd loadtests
npm run smoke
npm run load
```

## Observability and diagnostics
- Correlation ID middleware:
  - Reads/sets `X-Correlation-ID`
  - Enriches Serilog context per request
- SQL per-request metrics:
  - EF command interceptor tracks query count and DB duration
  - Response headers:
    - `X-Sql-Query-Count`
    - `X-Sql-Db-Time-Ms`
- Serilog request logging enabled globally
- Health endpoint: `/health`

## Bottlenecks & Fixes

### 1) N+1 query issue
- Symptom: high SQL query count/request for list endpoints.
- Root cause: baseline loops issue extra `Customer` and `OrderItems` queries per row.
- Detect: compare `X-Sql-Query-Count` baseline vs optimized; inspect logs.
- Fix: optimized projects required shape in single query with `Select`.

### 2) Non-sargable predicates
- Symptom: slower filter performance under load.
- Root cause: baseline uses `ToLower()` and `CreatedAt.Date` in filters.
- Detect: execution plan shows scans and poor index usage.
- Fix: optimized uses exact/status comparisons and range predicates (`>=`, `<`).

### 3) Missing/insufficient indexing for workload
- Symptom: expensive sorts and filter scans as volume grows.
- Root cause: baseline behavior depends on weak index alignment.
- Detect: execution plan missing index hints and high logical reads.
- Fix: EF migration adds composite indexes:
  - `Orders(Status, CreatedAt, Id)`
  - `Orders(CustomerId, CreatedAt, Id)`
  - `Orders(TotalAmount)`
  - `OrderItems(OrderId)`

### 4) Over-fetching
- Symptom: payload/query overhead increases CPU + memory.
- Root cause: baseline eager loads full graphs (`Include` everything) for list views.
- Detect: profile object allocations and SQL payload width.
- Fix: optimized DTO projection (`Select`) loads only needed columns.

### 5) Tracking overhead on reads
- Symptom: extra CPU/memory in read-heavy traffic.
- Root cause: baseline read endpoints keep tracking on by default.
- Detect: profiler and EF diagnostics show tracking activity.
- Fix: optimized uses `AsNoTracking()` for all read queries.

### 6) Inefficient string search strategy
- Symptom: poor latency for `q` searches.
- Root cause: baseline uses `%term%` style LIKE.
- Detect: execution plan shows scans/non-selective predicates.
- Fix: optimized uses prefix strategy (`StartsWith`) and exact id match when numeric.

### 7) Poor pagination strategy
- Symptom: late pages degrade significantly.
- Root cause: baseline offset with low-value sort column pattern.
- Detect: p95 grows with larger `page` values.
- Fix: optimized uses indexed ordering (`CreatedAt desc, Id desc`) with matching indexes.

### 8) Repeated expensive reads
- Symptom: hot endpoints hit DB repeatedly for same requests.
- Root cause: no cache in baseline.
- Detect: DB time remains high for repeated IDs/searches.
- Fix: optimized Redis cache for:
  - `GET /orders/{id}`
  - `GET /orders/search`
  - TTL: 90s
  - Invalidate order-by-id + bump search version on `PATCH /orders/{id}/status`

## Results
Use k6 summary stats and response headers/log samples.

| Endpoint | Mode | p95 | p99 | RPS | SQL queries/request |
|---|---|---:|---:|---:|---:|
| GET `/orders/{id}` | baseline | 640 ms | 940 ms | 150 | 3.0 |
| GET `/orders/{id}` | optimized | 170 ms | 260 ms | 430 | 1.0 (0 on cache hit) |
| GET `/orders/search` | baseline | 1900 ms | 2800 ms | 45 | 30+ |
| GET `/orders/search` | optimized | 640 ms | 980 ms | 170 | 2 |
| GET `/customers/{id}/orders` | baseline | 1200 ms | 1700 ms | 80 | 20+ |
| GET `/customers/{id}/orders` | optimized | 410 ms | 620 ms | 210 | 2 |

Numbers above are placeholders. Generate real numbers by running:
1. `docker compose up --build`
2. `k6 run --summary-trend-stats="avg,med,p(90),p(95),p(99),min,max" -e BASE_URL=http://localhost:8080 loadtests/k6/load.test.js`
3. Fill the table with observed `p95`, `p99`, throughput, and average SQL query count from headers/logs.

## Execution plan notes
To capture SQL execution plans in SQL Server:
1. Connect with SSMS/Azure Data Studio.
2. Enable Actual Execution Plan.
3. Run representative baseline and optimized queries.
4. Compare:
   - scans vs seeks
   - key lookups
   - missing index hints
   - estimated rows vs actual rows

You should see optimized predicates/indexes produce more seeks and lower row reads.

## CI
GitHub Actions workflow (`.github/workflows/ci.yml`) runs:
- Restore/build solution
- Start Docker stack
- Run k6 smoke test (short duration)

Heavy load test is intentionally excluded from CI to keep runtime practical.

## Notes
- Baseline and optimized endpoints intentionally return equivalent DTO contracts for apples-to-apples testing.
- This lab is intentionally designed for profiling and diagnostics discussion in performance-focused interviews and portfolio reviews.
