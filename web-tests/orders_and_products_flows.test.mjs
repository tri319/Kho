import test from 'node:test';
import assert from 'node:assert/strict';

globalThis.window = globalThis.window || { location: { origin: 'http://localhost:5187' } };
globalThis.localStorage = globalThis.localStorage || {
  _data: new Map(),
  getItem(k) { return this._data.has(k) ? this._data.get(k) : null; },
  setItem(k, v) { this._data.set(k, String(v)); },
  removeItem(k) { this._data.delete(k); }
};

const {
  getAllowedOrderTransitions,
  isOrderTerminalStatus,
  canReturnOrderStatus,
  computeOrderDebtMetrics,
  validateNewOrderPaymentAmount,
  buildOrdersPagedQuery
} = await import('../KhoBackend/wwwroot/js/modules/features/orders/orders_helpers.js');

const {
  buildProductsPagedQuery,
  getProductExpiryOrAgeBadge,
  generateBarcodeSvg
} = await import('../KhoBackend/wwwroot/js/modules/features/products/products_helpers.js');

const {
  buildInventoryPagedQuery,
  normalizeAndValidateVoucherPayload
} = await import('../KhoBackend/wwwroot/js/modules/features/inventory/inventory_helpers.js');

const { createIdempotencyKey } = await import('../KhoBackend/wwwroot/js/modules/core/api.js');

test('Order State Machine locks terminal states and checks privileged cancel on SHIPPED', () => {
  assert.deepEqual(getAllowedOrderTransitions('COMPLETED', 'Admin'), ['COMPLETED']);
  assert.deepEqual(getAllowedOrderTransitions('CANCELLED', 'Manager'), ['CANCELLED']);
  assert.equal(isOrderTerminalStatus('Completed'), true);
  assert.equal(canReturnOrderStatus('SHIPPED'), true);
  assert.equal(canReturnOrderStatus('PENDING'), false);

  assert.deepEqual(getAllowedOrderTransitions('SHIPPED', 'Employee'), ['SHIPPED', 'COMPLETED']);
  assert.deepEqual(getAllowedOrderTransitions('SHIPPED', 'Manager'), ['SHIPPED', 'COMPLETED', 'CANCELLED']);
});

test('Order debt metrics & payment validation reject overpay and zero/negative amounts', () => {
  const order = { totalAmount: 500000, paidAmount: 200000, status: 'SHIPPED' };
  const returns = [{ totalRefundAmount: 100000 }];
  const metrics = computeOrderDebtMetrics(order, returns);

  assert.equal(metrics.netTotal, 400000);
  assert.equal(metrics.debt, 200000);

  assert.equal(validateNewOrderPaymentAmount(0, metrics.debt).ok, false);
  assert.equal(validateNewOrderPaymentAmount(-5000, metrics.debt).ok, false);
  assert.equal(validateNewOrderPaymentAmount(250000, metrics.debt).ok, false);
  assert.equal(validateNewOrderPaymentAmount(200000, metrics.debt).ok, true);

  const built = buildOrdersPagedQuery({
    page: 2,
    pageSize: 20,
    status: 'ALL',
    debtFilter: 'DEBT',
    search: 'Nguyen',
    dateFrom: '2026-12-01',
    dateTo: '2026-12-07',
    afterId: 99
  });
  assert.ok(built.queryString.includes('status=DEBT'));
  assert.ok(built.queryString.includes('afterId=99'));
  assert.ok(built.queryString.includes('fromDate=2026-12-01T00%3A00%3A00'));
});

test('Idempotency key generator returns unique non-empty identifiers', () => {
  const keys = new Set(Array.from({ length: 50 }, () => createIdempotencyKey()));
  assert.equal(keys.size, 50);
  for (const k of keys) {
    assert.ok(typeof k === 'string' && k.length >= 16);
  }
});

test('Products query builder, shelf-life badges and Code128 SVG work cleanly', () => {
  const built = buildProductsPagedQuery({
    page: 1,
    pageSize: 24,
    shelf: 'EXPIRING',
    customDaysRaw: '15',
    dateField: 'created',
    dateFrom: '2026-11-01',
    sortBy: 'fefo_asc'
  });
  assert.ok(built.queryString.includes('stockStatus=expiring'));
  assert.ok(built.queryString.includes('expiryWithinDays=15'));
  assert.ok(built.queryString.includes('createdFrom=2026-11-01T00%3A00%3A00'));
  assert.ok(built.filterSummary.includes('15 ngày'));

  const refNow = new Date('2026-12-07T00:00:00Z');
  const expiredBadge = getProductExpiryOrAgeBadge({ expiryDate: '2026-12-01T00:00:00Z' }, refNow);
  assert.ok(expiredBadge.includes('ĐÃ HẾT HẠN'));

  const svg = generateBarcodeSvg('SKU-001');
  assert.ok(svg.startsWith('<svg ') && svg.includes('<rect ') && svg.endsWith('</svg>'));
});

test('Inventory helper validates voucher items and query params', () => {
  const invalidNegIn = normalizeAndValidateVoucherPayload({
    type: 'IN',
    items: [{ productId: 1, quantity: -2, unitPrice: 1000 }]
  });
  assert.equal(invalidNegIn.ok, false);

  const validAdjust = normalizeAndValidateVoucherPayload({
    type: 'ADJUST',
    supplierId: 5,
    items: [{ productId: 1, quantity: -2, unitPrice: 1000, batchNumber: 'LOT-01' }]
  });
  assert.equal(validAdjust.ok, true);
  assert.equal(validAdjust.payload.supplierId, null);
  assert.equal(validAdjust.payload.items[0].batchNumber, 'LOT-01');

  const q = buildInventoryPagedQuery({ page: 3, type: 'OUT', dateTo: '2026-12-07' });
  assert.ok(q.includes('type=OUT') && q.includes('toDate=2026-12-07T23%3A59%3A59'));
});
