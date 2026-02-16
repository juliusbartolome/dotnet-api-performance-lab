#!/usr/bin/env bash
set -euo pipefail

BASE_URL="${BASE_URL:-http://localhost:8080}"

k6 run \
  --summary-trend-stats="avg,med,p(90),p(95),p(99),min,max" \
  -e BASE_URL="$BASE_URL" \
  loadtests/k6/smoke.test.js
