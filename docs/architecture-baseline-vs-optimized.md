# Architecture and Approach: Baseline vs Optimized

This document explains how this lab is structured and why the `baseline` and `optimized` paths behave differently under load.

## 1) What this system is

The API exposes two parallel route groups with equivalent contracts:

- `api/v1/baseline/*`
- `api/v1/optimized/*`

Both hit the same SQL schema and return the same DTO shapes. That makes performance comparisons meaningful because behavior is held constant while implementation changes.

## 2) High-level architecture

```text
Client (k6, curl, browser)
        |
        v
ASP.NET Core pipeline
  - CorrelationIdMiddleware
  - RequestMetricsMiddleware (adds SQL headers)
  - Rate limiter + compression
        |
        v
Controllers
  - BaselineController
  - OptimizedController
        |
        v
Services
  - BaselineOrderQueryService
  - OptimizedOrderQueryService (+ OrderCacheService)
        |
        v
Data layer
  - EF Core AppDbContext
  - SQL Server
  - Redis (optimized path cache)
```

Related files:

- `src/Api/Program.cs`
- `src/Api/Controllers/BaselineController.cs`
- `src/Api/Controllers/OptimizedController.cs`
- `src/Api/Services/Baseline/BaselineOrderQueryService.cs`
- `src/Api/Services/Optimized/OptimizedOrderQueryService.cs`
- `src/Api/Services/Optimized/OrderCacheService.cs`

## 3) Request lifecycle (what happens per request)

1. Request enters middleware.
2. Correlation ID is read/generated and attached.
3. DB metrics state is reset for this request.
4. Controller dispatches to baseline or optimized service.
5. EF Core executes SQL. `QueryMetricsInterceptor` records query count + DB time.
6. Response headers include:
   - `X-Sql-Query-Count`
   - `X-Sql-Db-Time-Ms`

Related files:

- `src/Api/Common/Middleware/CorrelationIdMiddleware.cs`
- `src/Api/Common/Middleware/RequestMetricsMiddleware.cs`
- `src/Api/Common/Metrics/QueryMetricsInterceptor.cs`
- `src/Api/Common/Metrics/RequestDbMetrics.cs`

## 4) Baseline vs optimized design intent

The baseline path intentionally contains common inefficiencies that appear in real APIs.  
The optimized path applies standard production fixes and cache strategy.

### Endpoint parity

Both modes implement:

- `GET /orders/{id}`
- `GET /orders/search`
- `GET /customers/{id}/orders`
- `PATCH /orders/{id}/status`

Controllers are intentionally thin; service implementation is where behavior diverges.

## 5) Side-by-side approach

### A) Read strategy and object materialization

Baseline:

- Uses broad `Include` chains.
- Performs extra per-row lookups in loops.
- Tracks entities on reads.

Optimized:

- Uses `AsNoTracking()` for read queries.
- Projects directly to DTOs with `Select(...)`.
- Avoids extra round-trips by shaping data in one query.

Impact:

- Lower memory and CPU per request.
- Fewer SQL commands.
- More predictable latency under concurrency.

### B) Query filter quality (sargability)

Baseline:

- Uses `ToLower()` and `CreatedAt.Date` in predicates.
- Uses broad wildcard search patterns.

Optimized:

- Uses direct comparisons (`Status ==`, `Region ==`).
- Uses range-friendly date bounds (`>= from`, `< exclusiveTo`).
- Uses prefix search (`StartsWith`) and exact id check when `q` is numeric.

Impact:

- Better index usage.
- Reduced scans and DB time.

### C) Pagination and ordering

Baseline:

- Sorts by customer name then date.
- Uses offset pagination on a less workload-aligned ordering.

Optimized:

- Orders by `CreatedAt desc, Id desc`.
- Uses ordering aligned to composite indexes.

Impact:

- Better stability for deeper pages.
- Lower tail latency (p95/p99).

### D) Caching model

Baseline:

- No Redis read cache.

Optimized:

- Caches `GET /orders/{id}` and `GET /orders/search` responses (TTL 90s).
- Uses hashed search-key generation from request params.
- Uses search version key for coarse invalidation.
- On `PATCH`, invalidates order-by-id cache and bumps search version.

Related files:

- `src/Api/Common/Caching/CacheKeys.cs`
- `src/Api/Services/Optimized/OrderCacheService.cs`

Impact:

- Significant DB offload on repeated reads.
- Faster steady-state latency for hot keys and repeated search patterns.

### E) Write-path behavior

Both modes update order status in SQL, but optimized mode additionally invalidates/busts relevant cache keys to keep reads consistent.

## 6) Data and index alignment

The data model is intentionally simple:

- `Customers`
- `Orders`
- `OrderItems`

Indexes are designed around optimized access patterns:

- `Orders(Status, CreatedAt, Id)`
- `Orders(CustomerId, CreatedAt, Id)`
- `Orders(TotalAmount)`
- `OrderItems(OrderId)`

Related files:

- `src/Api/Data/AppDbContext.cs`
- `src/Api/Data/Migrations/202602140001_InitialSchema.cs`

## 7) How to reason about k6 output in this architecture

When `optimized` is faster, the expected causes are:

1. Fewer SQL commands per request (`X-Sql-Query-Count` drops).
2. Less DB work per request (`X-Sql-Db-Time-Ms` drops).
3. Cache hits for repeated IDs/searches.
4. Better tail behavior due to improved predicates + ordering.

Use these together:

- k6 thresholds/p95/p99
- response SQL headers
- structured logs

This gives you both symptom (`latency`) and mechanism (`query count/time`).

## 8) Practical code-reading path

If you want to study the repo quickly:

1. `src/Api/Program.cs` (wiring/middleware/DI)
2. `src/Api/Controllers/BaselineController.cs`
3. `src/Api/Controllers/OptimizedController.cs`
4. `src/Api/Services/Baseline/BaselineOrderQueryService.cs`
5. `src/Api/Services/Optimized/OptimizedOrderQueryService.cs`
6. `src/Api/Services/Optimized/OrderCacheService.cs`
7. `src/Api/Common/Metrics/*`
8. `loadtests/k6/smoke.test.js`

That sequence shows architecture first, then bottlenecks, then fixes, then validation.
