import test from 'node:test';
import assert from 'node:assert/strict';

globalThis.window = globalThis.window || { location: { origin: 'http://localhost:5187' } };
globalThis.localStorage = globalThis.localStorage || {
  _data: new Map(),
  getItem(k) { return this._data.has(k) ? this._data.get(k) : null; },
  setItem(k, v) { this._data.set(k, String(v)); },
  removeItem(k) { this._data.delete(k); }
};

const { escapeHtml, formatCurrency, formatCompactVnd, getProductImageUrl } =
  await import('../KhoBackend/wwwroot/js/modules/core/utils.js');
const { renderPaginationBar } =
  await import('../KhoBackend/wwwroot/js/modules/core/ui.js');

test('escapeHtml neutralizes XSS vectors across HTML tags, event handlers and quotes', () => {
  const xssPayload = `"><script>alert('xss')</script><img src=x onerror="fetch('evil')">&test`;
  const escaped = escapeHtml(xssPayload);

  assert.ok(!escaped.includes('<script>'));
  assert.ok(!escaped.includes('<img'));
  assert.ok(escaped.includes('&lt;script&gt;'));
  assert.ok(escaped.includes('&quot;'));
  assert.ok(escaped.includes('&#39;'));
  assert.ok(escaped.includes('&amp;test'));
  assert.equal(escapeHtml(null), '');
  assert.equal(escapeHtml(undefined), '');
});

test('Currency and image URL helpers format VNĐ and fallback paths safely', () => {
  assert.match(formatCurrency(250000), /250\.000/);
  assert.equal(formatCompactVnd(1500000000), '1.50 tỷ');
  assert.equal(formatCompactVnd(2500000), '2.5tr');
  assert.equal(formatCompactVnd(45000), '45k');
  assert.equal(getProductImageUrl(null), '/uploads/products/p1.jpg');
  assert.equal(getProductImageUrl('uploads/products/a.png'), '/uploads/products/a.png');
  assert.equal(getProductImageUrl('https://cdn.example.com/a.png'), 'https://cdn.example.com/a.png');
});

test('renderPaginationBar renders Glassmorphism pagination controls and wires clicks', () => {
  const listeners = new Map();
  let capturedHtml = '';

  const fakeButtons = [];
  const fakeSelect = {
    addEventListener(evt, fn) {
      listeners.set(`select:${evt}`, fn);
    }
  };

  const fakeContainer = {
    get innerHTML() { return capturedHtml; },
    set innerHTML(val) {
      capturedHtml = val;
      fakeButtons.length = 0;
      for (const m of val.matchAll(/data-pg="(\d+)"([^>]*)>/g)) {
        const disabled = m[2].includes('disabled');
        const btn = {
          disabled,
          _pg: m[1],
          _listeners: [],
          getAttribute(name) { return name === 'data-pg' ? this._pg : null; },
          addEventListener(evt, fn) { this._listeners.push({ evt, fn }); },
          click() { this._listeners.forEach(l => l.fn()); }
        };
        fakeButtons.push(btn);
      }
    },
    querySelectorAll() { return fakeButtons; },
    querySelector() { return fakeSelect; }
  };

  globalThis.document = {
    getElementById(id) {
      return id === 'test-pg' ? fakeContainer : null;
    }
  };

  let requestedPage = null;
  let requestedSize = null;
  renderPaginationBar(
    'test-pg',
    { page: 2, pageSize: 20, totalCount: 150, totalPages: 8, hasPreviousPage: true, hasNextPage: true },
    (p) => { requestedPage = p; },
    (s) => { requestedSize = s; },
    { pageSizeOptions: [20, 50], unitLabel: 'đơn hàng' }
  );

  assert.ok(capturedHtml.includes('<strong>21–40</strong>'));
  assert.ok(capturedHtml.includes('<strong>150</strong> đơn hàng'));
  assert.ok(capturedHtml.includes('khoxr-pg-ellipsis'));

  const page3Btn = fakeButtons.find(b => b.getAttribute('data-pg') === '3');
  assert.ok(page3Btn);
  page3Btn.click();
  assert.equal(requestedPage, 3);

  listeners.get('select:change')?.({ target: { value: '50' } });
  assert.equal(requestedSize, 50);
});
