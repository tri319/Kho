import test from 'node:test';
import assert from 'node:assert/strict';

globalThis.window = { location: { origin: 'http://localhost:5187' } };
const store = new Map();
globalThis.localStorage = {
  getItem: (k) => (store.has(k) ? store.get(k) : null),
  setItem: (k, v) => store.set(k, String(v)),
  removeItem: (k) => store.delete(k)
};

const { api, setUnauthorizedHandler } = await import('../KhoBackend/wwwroot/js/modules/core/api.js');
const { state } = await import('../KhoBackend/wwwroot/js/modules/core/state.js');

test('Single-flight 401 auto-refresh refreshes once across concurrent requests and retries cleanly', async () => {
  let refreshCount = 0;
  let productsCallCount = 0;
  let ordersCallCount = 0;
  let refreshedSession = false;

  globalThis.fetch = async (url) => {
    const strUrl = String(url);
    if (strUrl.endsWith('/api/Auth/refresh')) {
      refreshCount++;
      await new Promise(r => setTimeout(r, 15));
      refreshedSession = true;
      return new Response(JSON.stringify({ user: { id: 1, email: 'admin@kho.test', role: 'Admin' } }), { status: 200 });
    }
    if (strUrl.endsWith('/api/Products')) {
      productsCallCount++;
      if (!refreshedSession) return new Response('{}', { status: 401 });
      return new Response(JSON.stringify([{ id: 10, sku: 'SKU-1' }]), { status: 200 });
    }
    if (strUrl.endsWith('/api/Orders')) {
      ordersCallCount++;
      if (!refreshedSession) return new Response('{}', { status: 401 });
      return new Response(JSON.stringify([{ id: 20 }]), { status: 200 });
    }
    return new Response('{}', { status: 404 });
  };

  setUnauthorizedHandler(() => {
    throw new Error('onUnauthorized should not fire when refresh succeeds');
  });

  const [products, orders] = await Promise.all([
    api('/api/Products'),
    api('/api/Orders')
  ]);

  assert.equal(refreshCount, 1);
  assert.equal(productsCallCount, 2);
  assert.equal(ordersCallCount, 2);
  assert.equal(products[0].sku, 'SKU-1');
  assert.equal(orders[0].id, 20);
  assert.equal(state.user?.email, 'admin@kho.test');
});

test('Failed /api/Auth/refresh invokes unauthorized handler once and auth endpoints bypass refresh', async () => {
  let refreshCount = 0;
  let unauthCalls = 0;

  globalThis.fetch = async (url) => {
    const strUrl = String(url);
    if (strUrl.endsWith('/api/Auth/refresh')) {
      refreshCount++;
      return new Response('{}', { status: 401 });
    }
    return new Response(JSON.stringify({ message: 'Unauthorized' }), { status: 401 });
  };

  setUnauthorizedHandler(() => { unauthCalls++; });

  await assert.rejects(() => api('/api/Customers'), /Phiên đăng nhập đã hết hạn/);
  assert.equal(refreshCount, 1);
  assert.equal(unauthCalls, 1);

  // Login endpoint 401 must NOT trigger /api/Auth/refresh loop
  refreshCount = 0;
  unauthCalls = 0;
  await assert.rejects(() => api('/api/Auth/login', 'POST', { email: 'a@b.c', password: 'x' }), /Phiên đăng nhập đã hết hạn/);
  assert.equal(refreshCount, 0);
  assert.equal(unauthCalls, 1);
});
