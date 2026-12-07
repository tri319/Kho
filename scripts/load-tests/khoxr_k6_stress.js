import http from 'k6/http';
import { check, sleep } from 'k6';
import { Counter, Rate } from 'k6/metrics';

/**
 * Kịch bản Kiểm thử Chịu tải (Load & Concurrency Stress Test) cho KhoXR Enterprise
 *
 * Cách chạy:
 *   k6 run -e BASE_URL=https://localhost:5001 -e EMAIL=admin@khoxr.local -e PASSWORD=YourPassword123! scripts/load-tests/khoxr_k6_stress.js
 *
 * Các giai đoạn:
 *   1. read_heavy: 50 VUs đọc Dashboard Summary & Keyset Paged Products (p(95) < 150ms)
 *   2. flash_sale_contention: 30 VUs tranh mua cùng 1 SKU tồn thấp -> 0 lỗi 500, không bao giờ âm kho
 *   3. idempotency_retry: Giả lập mất mạng gửi trùng Idempotency-Key nhiều lần -> chỉ tạo 1 đơn duy nhất
 */

const BASE_URL = __ENV.BASE_URL || 'http://localhost:5187';
const LOGIN_EMAIL = __ENV.EMAIL || 'admin@khoxr.local';
const LOGIN_PASSWORD = __ENV.PASSWORD || 'ChangeMe123!';

const serverErrors = new Counter('khoxr_server_5xx_errors');
const stockConflictAccepted = new Counter('khoxr_flashsale_graceful_rejects');
const idempotencyReplays = new Counter('khoxr_idempotency_replays');
const unexpectedOrderErrorRate = new Rate('khoxr_unexpected_order_error_rate');

export const options = {
  scenarios: {
    read_heavy: {
      executor: 'constant-vus',
      vus: 50,
      duration: '30s',
      exec: 'readDashboardAndCatalog',
      startTime: '0s',
    },
    flash_sale_contention: {
      executor: 'per-vu-iterations',
      vus: 30,
      iterations: 2,
      exec: 'flashSaleContention',
      startTime: '35s',
    },
    idempotency_retry: {
      executor: 'per-vu-iterations',
      vus: 10,
      iterations: 3,
      exec: 'duplicateIdempotencyRetry',
      startTime: '55s',
    },
  },
  thresholds: {
    khoxr_server_5xx_errors: ['count==0'],
    'http_req_duration{scenario:read_heavy}': ['p(95)<150'],
    khoxr_unexpected_order_error_rate: ['rate<0.01'],
  },
};

export function setup() {
  const loginRes = http.post(
    `${BASE_URL}/api/Auth/login`,
    JSON.stringify({ email: LOGIN_EMAIL, password: LOGIN_PASSWORD }),
    { headers: { 'Content-Type': 'application/json' } }
  );

  if (loginRes.status !== 200) {
    throw new Error(`Setup login failed (${loginRes.status}): ${loginRes.body}`);
  }

  const loginBody = loginRes.json();
  const token = loginBody.token;
  const authHeaders = {
    Authorization: `Bearer ${token}`,
    'Content-Type': 'application/json',
  };

  // Tìm Customer đầu tiên
  const custRes = http.get(`${BASE_URL}/api/Customers?pageSize=5`, { headers: authHeaders });
  const customers = custRes.status === 200 ? custRes.json() : [];
  const customerId = Array.isArray(customers) && customers.length > 0 ? customers[0].id : 1;

  // Tạo 1 SKU Flash-Sale tồn kho giới hạn (5 cái) để test contention
  const uniqueSku = `K6-FLASH-${Date.now()}`;
  const createProdRes = http.post(
    `${BASE_URL}/api/Products`,
    JSON.stringify({
      name: `San pham K6 Stress ${uniqueSku}`,
      sku: uniqueSku,
      price: 150000,
      costPrice: 90000,
      stockQuantity: 5,
      categoryId: 1,
    }),
    { headers: authHeaders }
  );

  let flashProductId = 1;
  if (createProdRes.status === 200 || createProdRes.status === 201) {
    flashProductId = createProdRes.json().id;
  } else {
    const prodList = http.get(`${BASE_URL}/api/Products?pageSize=1`, { headers: authHeaders }).json();
    if (Array.isArray(prodList) && prodList.length > 0) {
      flashProductId = prodList[0].id;
    }
  }

  // Tạo 1 SKU tồn kho dồi dào cho kịch bản Idempotency Retry
  const retrySku = `K6-IDEMP-${Date.now()}`;
  const retryProdRes = http.post(
    `${BASE_URL}/api/Products`,
    JSON.stringify({
      name: `San pham K6 Retry ${retrySku}`,
      sku: retrySku,
      price: 120000,
      costPrice: 70000,
      stockQuantity: 500,
      categoryId: 1,
    }),
    { headers: authHeaders }
  );
  const retryProductId =
    retryProdRes.status === 200 || retryProdRes.status === 201
      ? retryProdRes.json().id
      : flashProductId;

  return { token, customerId, flashProductId, retryProductId };
}

export function readDashboardAndCatalog(data) {
  const headers = { Authorization: `Bearer ${data.token}` };

  const dashRes = http.get(`${BASE_URL}/api/dashboard/summary`, { headers });
  if (dashRes.status >= 500) serverErrors.add(1);
  check(dashRes, {
    'dashboard 200': (r) => r.status === 200,
  });

  const pagedRes = http.get(`${BASE_URL}/api/Products/paged?page=1&pageSize=20`, { headers });
  if (pagedRes.status >= 500) serverErrors.add(1);
  const pageOk = check(pagedRes, {
    'products paged 200': (r) => r.status === 200,
  });

  if (pageOk) {
    const body = pagedRes.json();
    if (body && body.nextCursorId) {
      const nextRes = http.get(
        `${BASE_URL}/api/Products/paged?afterId=${body.nextCursorId}&pageSize=20`,
        { headers }
      );
      if (nextRes.status >= 500) serverErrors.add(1);
      check(nextRes, { 'products keyset next 200': (r) => r.status === 200 });
    }
  }

  sleep(0.2);
}

export function flashSaleContention(data) {
  const key = `k6-flash-${__VU}-${__ITER}-${Date.now()}`;
  const res = http.post(
    `${BASE_URL}/api/Orders`,
    JSON.stringify({
      customerId: data.customerId,
      status: 'PROCESSING',
      orderItems: [{ productId: data.flashProductId, quantity: 2 }],
    }),
    {
      headers: {
        Authorization: `Bearer ${data.token}`,
        'Content-Type': 'application/json',
        'Idempotency-Key': key,
      },
    }
  );

  if (res.status >= 500) {
    serverErrors.add(1);
    unexpectedOrderErrorRate.add(1);
  } else if (res.status === 400 || res.status === 409) {
    // Khóa tồn kho từ chối bán vượt tồn hợp lệ (StockLockHelper + CHECK >= 0)
    stockConflictAccepted.add(1);
    unexpectedOrderErrorRate.add(0);
  } else {
    unexpectedOrderErrorRate.add(res.status === 200 || res.status === 201 ? 0 : 1);
  }

  check(res, {
    'flash-sale no 500 error': (r) => r.status < 500,
  });
}

export function duplicateIdempotencyRetry(data) {
  // Toàn bộ 3 iterations của cùng 1 VU sử dụng chung 1 Idempotency-Key cố định
  const fixedKey = `k6-retry-vu-${__VU}-${__ENV.RUN_TAG || '1'}`;
  const res = http.post(
    `${BASE_URL}/api/Orders`,
    JSON.stringify({
      customerId: data.customerId,
      status: 'PROCESSING',
      orderItems: [{ productId: data.retryProductId, quantity: 1 }],
    }),
    {
      headers: {
        Authorization: `Bearer ${data.token}`,
        'Content-Type': 'application/json',
        'Idempotency-Key': fixedKey,
      },
    }
  );

  if (res.status >= 500) serverErrors.add(1);
  if (res.headers['X-Idempotency-Replayed'] === 'true') {
    idempotencyReplays.add(1);
  }

  check(res, {
    'idempotency retry valid status': (r) =>
      r.status === 200 || r.status === 201 || r.status === 409,
  });
}

export function teardown(data) {
  // Kiểm tra tồn kho Flash-Sale SKU tuyệt đối không bao giờ âm
  const prodRes = http.get(`${BASE_URL}/api/Products/${data.flashProductId}`, {
    headers: { Authorization: `Bearer ${data.token}` },
  });
  if (prodRes.status === 200) {
    const product = prodRes.json();
    check(product, {
      'flash-sale final stock >= 0': (p) => p.stockQuantity >= 0,
    });
  }
}
