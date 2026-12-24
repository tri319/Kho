import { state } from '../../core/state.js';
import { api, createIdempotencyKey } from '../../core/api.js';
import { formatCurrency, escapeHtml, debounce } from '../../core/utils.js';
import { showToast, openModal, closeModal } from '../../core/ui.js';
import { loadProducts } from '../products.js?v=20261225_v33';
import { loadTransactions } from '../inventory.js?v=20261225_v33';
import { loadCustomers } from '../partners.js?v=20261225_v33';
import { loadDashboard } from '../dashboard.js?v=20261225_v33';
import { loadOrders } from './orders_list.js';

let orderDropdownCustomers = [];
let orderDropdownProducts = [];

async function fetchAllPagedOptions(baseEndpoint, maxPages = 10) {
  const collected = [];
  for (let page = 1; page <= maxPages; page++) {
    const sep = baseEndpoint.includes('?') ? '&' : '?';
    const res = await api(`${baseEndpoint}${sep}page=${page}&pageSize=100`);
    const items = Array.isArray(res?.items) ? res.items : [];
    collected.push(...items);
    if (!res?.hasNextPage || items.length === 0) break;
  }
  return collected;
}

async function ensureOrderModalOptions() {
  try {
    const [customers, products] = await Promise.all([
      fetchAllPagedOptions('/api/Customers/paged'),
      fetchAllPagedOptions('/api/Products/paged')
    ]);
    orderDropdownCustomers = customers.length ? customers : (state.customers || []);
    orderDropdownProducts = products.length ? products : (state.products || []);
  } catch {
    orderDropdownCustomers = state.customers || [];
    orderDropdownProducts = state.products || [];
  }
}

export const triggerOrderUpsellRefresh = debounce(() => refreshOrderUpsell(), 300);

export async function refreshOrderUpsell() {
  const cardsEl = document.getElementById('order-upsell-cards');
  if (!cardsEl) return;

  const custVal = document.getElementById('order-customer')?.value;
  const customerId = custVal ? parseInt(custVal, 10) : null;
  const cartProductIds = [];
  document.querySelectorAll('#order-items-container .item-product').forEach(sel => {
    const pid = parseInt(sel.value, 10);
    if (pid > 0) cartProductIds.push(pid);
  });

  if (!customerId && cartProductIds.length === 0) {
    cardsEl.innerHTML = 'Chọn khách hàng hoặc thêm sản phẩm để AI gợi ý bán kèm...';
    return;
  }

  cardsEl.innerHTML = '<span style="color:#92400E;">Đang tìm sản phẩm mua kèm phù hợp...</span>';
  try {
    const res = await api('/api/chat/suggest-order-upsell', 'POST', {
      customerId: Number.isFinite(customerId) ? customerId : null,
      cartProductIds
    });
    const list = res.suggestions || [];
    if (!list.length) {
      cardsEl.innerHTML = 'Không có thêm gợi ý mua kèm nào khả dụng.';
      return;
    }

    cardsEl.innerHTML = list.map(item => `
      <div style="background: rgba(255,255,255,0.92); border: 1px solid rgba(217,119,6,0.22); border-radius: 10px; padding: 8px 10px; display: flex; flex-direction: column; justify-content: space-between; gap: 6px;">
        <div>
          <div style="font-weight: 700; color: #18181B; font-size: 12.5px;">${escapeHtml(item.productName)}</div>
          <div style="font-size: 11px; color: #57534E;">${escapeHtml(item.shortPitch)}</div>
        </div>
        <div style="display: flex; justify-content: space-between; align-items: center; gap: 6px;">
          <strong style="font-size: 12px; color: #92400E;">${formatCurrency(item.price)} <span style="font-weight:500;color:#78716C;">(Tồn ${item.availableStock})</span></strong>
          <button type="button" class="btn btn-primary btn-sm" onclick="addUpsellProductToOrder(${item.productId})" style="padding: 3px 9px; font-size: 11px;">+ Thêm vào đơn</button>
        </div>
      </div>
    `).join('');
  } catch {
    cardsEl.innerHTML = 'Không thể tải gợi ý bán kèm lúc này.';
  }
}

export function addUpsellProductToOrder(productId) {
  const rows = Array.from(document.querySelectorAll('.order-item-row'));
  let targetRow = rows.find(r => !r.querySelector('.item-product')?.value);
  if (!targetRow) {
    addOrderItemRow();
    const updatedRows = document.querySelectorAll('.order-item-row');
    targetRow = updatedRows[updatedRows.length - 1];
  }
  if (!targetRow) return;
  const sel = targetRow.querySelector('.item-product');
  if (sel) {
    sel.value = String(productId);
    onOrderItemProductChange(targetRow.id);
    showToast('Đã thêm sản phẩm gợi ý vào đơn hàng!', 'success');
  }
}

export async function openCreateOrderModal() {
  document.getElementById('form-create-order').reset();
  await ensureOrderModalOptions();

  const custSelect = document.getElementById('order-customer');
  custSelect.innerHTML = `<option value="">-- Chọn Khách Hàng --</option>` +
    orderDropdownCustomers.map(c => `<option value="${c.id}">${escapeHtml(c.name)} (${escapeHtml(c.phone || '')})</option>`).join('');

  const payFullChk = document.getElementById('order-pay-full');
  const paidInput = document.getElementById('order-paid-amount');
  if (payFullChk) payFullChk.checked = true;
  if (paidInput) {
    paidInput.value = '0';
    paidInput.readOnly = true;
  }

  document.getElementById('order-items-container').innerHTML = '';
  addOrderItemRow();
  recalculateOrderTotal();
  refreshOrderUpsell();

  openModal('modal-order');
}

export function onOrderCustomerChange() {
  const custId = document.getElementById('order-customer').value;
  const cust = orderDropdownCustomers.find(c => String(c.id) === String(custId))
    || (state.customers || []).find(c => String(c.id) === String(custId));
  if (cust) {
    document.getElementById('order-shipping-address').value = cust.address || '';
  }
  triggerOrderUpsellRefresh();
}

export function addOrderItemRow() {
  const container = document.getElementById('order-items-container');
  const rowId = 'item-row-' + Date.now() + Math.random().toString(36).substring(7);

  const row = document.createElement('div');
  row.className = 'order-item-row';
  row.id = rowId;

  const sourceProducts = orderDropdownProducts.length ? orderDropdownProducts : (state.products || []);
  const productOptions = sourceProducts.map(p =>
    `<option value="${p.id}" data-price="${p.price}" data-stock="${p.stockQuantity}">
      ${escapeHtml(p.sku)} - ${escapeHtml(p.name)} (Tồn: ${p.stockQuantity} | ${formatCurrency(p.price)})
    </option>`
  ).join('');

  row.innerHTML = `
    <select class="form-control item-product" required onchange="onOrderItemProductChange('${rowId}')">
      <option value="">-- Chọn sản phẩm --</option>
      ${productOptions}
    </select>
    <input type="number" class="form-control item-qty" value="1" min="1" required oninput="recalculateOrderTotal()">
    <input type="text" class="form-control item-price" readonly placeholder="0 ₫">
    <button type="button" class="icon-btn danger" onclick="removeOrderItemRow('${rowId}')" title="Xóa dòng">
      <i class="fa-solid fa-xmark"></i>
    </button>
  `;

  container.appendChild(row);
}

export function removeOrderItemRow(rowId) {
  const row = document.getElementById(rowId);
  if (row) {
    row.remove();
    recalculateOrderTotal();
  }
}

export function onOrderItemProductChange(rowId) {
  const row = document.getElementById(rowId);
  if (!row) return;

  const select = row.querySelector('.item-product');
  const priceInput = row.querySelector('.item-price');
  const selectedOption = select.options[select.selectedIndex];
  const price = parseFloat(selectedOption.getAttribute('data-price')) || 0;

  priceInput.value = formatCurrency(price);
  recalculateOrderTotal();
  triggerOrderUpsellRefresh();
}

export function recalculateOrderTotal() {
  let total = 0;
  const rows = document.querySelectorAll('.order-item-row');

  rows.forEach(row => {
    const select = row.querySelector('.item-product');
    const qtyInput = row.querySelector('.item-qty');
    const selectedOption = select.options[select.selectedIndex];
    const price = parseFloat(selectedOption.getAttribute('data-price')) || 0;
    const qty = parseInt(qtyInput.value, 10) || 0;
    total += price * qty;
  });

  document.getElementById('order-total-amount').textContent = formatCurrency(total);

  const payFullChk = document.getElementById('order-pay-full');
  const paidInput = document.getElementById('order-paid-amount');
  if (payFullChk && paidInput && payFullChk.checked) {
    paidInput.value = Math.round(total);
  }
}

export async function handleCreateOrderSubmit(e) {
  e.preventDefault();
  const custId = parseInt(document.getElementById('order-customer').value, 10);
  const status = document.getElementById('order-status').value;
  const address = document.getElementById('order-shipping-address').value.trim();

  const rows = document.querySelectorAll('.order-item-row');
  const orderItems = [];

  rows.forEach(row => {
    const select = row.querySelector('.item-product');
    const qtyInput = row.querySelector('.item-qty');
    const prodId = parseInt(select.value, 10);
    const qty = parseInt(qtyInput.value, 10) || 0;
    const selectedOption = select.options[select.selectedIndex];
    const price = parseFloat(selectedOption.getAttribute('data-price')) || 0;

    if (prodId && qty > 0) {
      orderItems.push({ productId: prodId, quantity: qty, price });
    }
  });

  if (!orderItems.length) {
    showToast('Vui lòng chọn ít nhất 1 mặt hàng đặt mua!', 'warning');
    return;
  }

  const payFull = document.getElementById('order-pay-full')?.checked;
  const rawPaid = parseFloat(document.getElementById('order-paid-amount')?.value) || 0;
  const totalCalc = orderItems.reduce((sum, it) => sum + (it.price * it.quantity), 0);
  const paidAmount = payFull ? totalCalc : Math.max(0, Math.min(totalCalc, rawPaid));

  const payload = {
    customerId: custId,
    status,
    paidAmount,
    shippingAddress: address,
    orderItems
  };

  const idempotencyKey = createIdempotencyKey();
  try {
    const created = await api('/api/Orders', 'POST', payload, {
      'Idempotency-Key': idempotencyKey
    });
    showToast(`Tạo đơn hàng #${created.id} thành công!`, 'success');
    closeModal('modal-order');
    loadOrders(true);
    loadProducts(true);
    loadTransactions(true);
    loadCustomers(true);
    if (state.currentView === 'dashboard') loadDashboard(true);
  } catch (err) {
    showToast(`Lỗi tạo đơn hàng: ${err.message}`, 'error');
  }
}
