import { state } from '../core/state.js';
import { api, createIdempotencyKey } from '../core/api.js';
import { formatCurrency, formatDate, escapeHtml, getProductImageUrl, downloadCsvFile, debounce } from '../core/utils.js';
import { showToast, openModal, closeModal, renderPaginationBar } from '../core/ui.js';
import { mountCopilotBar } from '../core/ai_copilot.js?v=20261203_v27';
import { loadProducts } from './products.js?v=20261203_v27';
import { loadTransactions } from './inventory.js?v=20261203_v27';
import { loadCustomers } from './partners.js?v=20261203_v27';
import { loadDashboard } from './dashboard.js?v=20261203_v27';
import { loadReports } from './reports.js?v=20261203_v27';

let currentFilteredOrders = [];
let ordersCopilotMounted = false;
let orderDropdownCustomers = [];
let orderDropdownProducts = [];
let orderPageState = {
  page: 1,
  pageSize: 20,
  totalCount: 0,
  totalPages: 1,
  hasPreviousPage: false,
  hasNextPage: false,
  summary: null
};

function readOrderFilterParams(page) {
  const status = document.getElementById('filter-order-status')?.value || 'ALL';
  const debtFilter = document.getElementById('filter-order-debt')?.value || 'ALL';
  const q = (document.getElementById('search-orders')?.value || '').trim();
  const dfStr = document.getElementById('ord-date-from')?.value || '';
  const dtStr = document.getElementById('ord-date-to')?.value || '';

  const effectiveStatus = status === 'ALL' && debtFilter === 'DEBT' ? 'DEBT' : status;
  const params = new URLSearchParams({
    page: String(Math.max(1, page || 1)),
    pageSize: String(orderPageState.pageSize || 20),
    status: effectiveStatus
  });
  if (q) params.set('search', q);
  if (dfStr) params.set('fromDate', `${dfStr}T00:00:00`);
  if (dtStr) params.set('toDate', `${dtStr}T23:59:59`);

  return {
    queryString: params.toString(),
    debtFilter,
    status
  };
}

async function resolveOrderById(orderId) {
  const cached = currentFilteredOrders.find(o => o.id === orderId) || (state.orders || []).find(o => o.id === orderId);
  if (cached) return cached;
  try {
    return await api(`/api/Orders/${orderId}`);
  } catch {
    return null;
  }
}

async function ensureOrderModalOptions() {
  try {
    const [custRes, prodRes] = await Promise.all([
      api('/api/Customers/paged?page=1&pageSize=100'),
      api('/api/Products/paged?page=1&pageSize=100')
    ]);
    orderDropdownCustomers = Array.isArray(custRes?.items) ? custRes.items : (state.customers || []);
    orderDropdownProducts = Array.isArray(prodRes?.items) ? prodRes.items : (state.products || []);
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

export async function loadOrders(force = false, pageOverride = null) {
  const targetPage = pageOverride != null ? pageOverride : orderPageState.page;
  if (pageOverride != null) orderPageState.page = pageOverride;

  if (!force && pageOverride == null && currentFilteredOrders.length > 0 && orderPageState.totalCount > 0) {
    renderOrdersTable(currentFilteredOrders);
    renderOrdersPagination();
    return;
  }

  const { queryString, debtFilter, status } = readOrderFilterParams(targetPage);

  try {
    const res = await api(`/api/Orders/paged?${queryString}`);
    let items = Array.isArray(res?.items) ? res.items : [];

    // Preserve extra local debt filter combinations (PAID / UNPAID / status + DEBT) within the returned page
    if (debtFilter !== 'ALL' && !(status === 'ALL' && debtFilter === 'DEBT')) {
      items = items.filter(o => {
        const paid = o.paidAmount != null ? o.paidAmount : (o.status === 'COMPLETED' ? o.totalAmount : 0);
        const debt = Math.max(0, (o.totalAmount || 0) - paid);
        if (debtFilter === 'DEBT') return debt > 0.01;
        if (debtFilter === 'PAID') return debt <= 0.01;
        if (debtFilter === 'UNPAID') return paid <= 0.01;
        return true;
      });
    }

    currentFilteredOrders = items;
    state.orders = items;
    orderPageState = {
      ...orderPageState,
      page: res.page || targetPage,
      pageSize: res.pageSize || orderPageState.pageSize,
      totalCount: res.totalCount ?? items.length,
      totalPages: res.totalPages || 1,
      hasPreviousPage: Boolean(res.hasPreviousPage),
      hasNextPage: Boolean(res.hasNextPage),
      summary: res.summary || null
    };

    renderOrdersTable(items);
    renderOrdersPagination();
  } catch (err) {
    showToast(`Lỗi tải danh sách đơn hàng: ${err.message}`, 'error');
  }
}

function renderOrdersPagination() {
  renderPaginationBar(
    'orders-pagination',
    orderPageState,
    (nextPage) => loadOrders(true, nextPage),
    (nextSize) => {
      orderPageState.pageSize = nextSize;
      loadOrders(true, 1);
    },
    { pageSizeOptions: [20, 50, 100], unitLabel: 'đơn hàng' }
  );
}

export function renderOrdersTable(orders) {
  const tbody = document.getElementById('table-orders-body');
  if (!tbody) return;
  if (!orders.length) {
    tbody.innerHTML = `<tr><td colspan="9" class="text-center" style="padding: 32px; color: var(--text-muted);">Chưa có đơn hàng nào phù hợp với bộ lọc.</td></tr>`;
    return;
  }

  tbody.innerHTML = orders.map(o => {
    let statusBadge = '';
    if (o.status === 'COMPLETED') {
      statusBadge = `<span class="badge badge-success"><span class="status-dot-sm"></span> Hoàn Thành</span>`;
    } else if (o.status === 'SHIPPED') {
      statusBadge = `<span class="badge badge-primary"><span class="status-dot-sm"></span> Đang Giao</span>`;
    } else if (o.status === 'PROCESSING') {
      statusBadge = `<span class="badge badge-info"><span class="status-dot-sm"></span> Chuẩn Bị</span>`;
    } else if (o.status === 'PENDING') {
      statusBadge = `<span class="badge badge-warning"><span class="status-dot-sm"></span> Chờ Xử Lý</span>`;
    } else {
      statusBadge = `<span class="badge badge-danger"><span class="status-dot-sm"></span> Đã Hủy</span>`;
    }

    const custName = o.customer ? o.customer.name : `Khách #${o.customerId}`;
    const itemCount = o.orderItems ? o.orderItems.length : 0;
    const paid = o.paidAmount != null ? o.paidAmount : (o.status === 'COMPLETED' ? o.totalAmount : 0);
    const debt = Math.max(0, o.totalAmount - paid);

    let debtBadge = '';
    if (debt <= 0.01) {
      debtBadge = `<span class="badge-paid"><i class="fa-solid fa-circle-check"></i> Đã trả 100%</span>`;
    } else if (paid <= 0.01) {
      debtBadge = `<span class="badge-debt"><i class="fa-solid fa-circle-exclamation"></i> Nợ 100% (${formatCurrency(debt)})</span>`;
    } else {
      debtBadge = `<span class="badge-debt"><i class="fa-solid fa-clock"></i> Nợ: ${formatCurrency(debt)}</span>`;
    }

    const hasPod = !!(o.deliveryProofImageUrl || (o.deliveryLatitude != null && o.deliveryLongitude != null));
    const podBadge = hasPod
      ? ` <span class="badge badge-success" title="Có ảnh & GPS xác nhận giao hàng"><i class="fa-solid fa-location-dot"></i> POD</span>`
      : '';

    return `
      <tr>
        <td><span class="mono-tag">#${o.id}</span></td>
        <td style="font-weight: 600;">${escapeHtml(custName)}</td>
        <td style="font-size: 13px; color: var(--text-muted);">${formatDate(o.orderDate)}</td>
        <td style="font-size: 13px; color: var(--text-secondary);">
          <i class="fa-solid fa-user-tie" style="margin-right: 4px;"></i>${escapeHtml(o.createdByName || 'Hệ thống')}
        </td>
        <td><span class="badge badge-secondary">${itemCount} sản phẩm</span></td>
        <td class="num-col" style="font-weight: 700; color: var(--obsidian); font-size: 14.5px;">${formatCurrency(o.totalAmount)}</td>
        <td>${debtBadge}</td>
        <td>${statusBadge}${podBadge}</td>
        <td>
          <button class="btn btn-secondary btn-sm" onclick="viewOrderDetail(${o.id})" title="Xem Hóa Đơn Chi Tiết">
            <i class="fa-solid fa-eye"></i> Chi Tiết
          </button>
        </td>
      </tr>
    `;
  }).join('');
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

const ORDER_STATUS_LABELS = {
  PENDING: 'Chờ Xử Lý (PENDING)',
  PROCESSING: 'Đang Chuẩn Bị (PROCESSING)',
  SHIPPED: 'Đang Giao Hàng (SHIPPED)',
  COMPLETED: 'Hoàn Thành (COMPLETED)',
  CANCELLED: 'Đã Hủy (CANCELLED)'
};

const PAYMENT_METHOD_LABELS = {
  Cash: 'Tiền mặt',
  BankTransfer: 'Chuyển khoản',
  Card: 'Thẻ',
  Refund: 'Hoàn tiền',
  Other: 'Khác'
};

function getAllowedOrderTransitions(currentStatus, actorRole) {
  const from = (currentStatus || 'PENDING').toUpperCase();
  const isPrivileged = actorRole === 'Admin' || actorRole === 'Manager';
  if (from === 'PENDING') return ['PENDING', 'PROCESSING', 'SHIPPED', 'COMPLETED', 'CANCELLED'];
  if (from === 'PROCESSING') return ['PROCESSING', 'SHIPPED', 'COMPLETED', 'CANCELLED'];
  if (from === 'SHIPPED') return isPrivileged ? ['SHIPPED', 'COMPLETED', 'CANCELLED'] : ['SHIPPED', 'COMPLETED'];
  if (from === 'COMPLETED') return ['COMPLETED'];
  if (from === 'CANCELLED') return ['CANCELLED'];
  return [from];
}

export async function viewOrderDetail(orderId) {
  let order = null;
  let payments = [];
  let returns = [];
  try {
    const [freshOrder, ledger, returnList] = await Promise.all([
      api(`/api/Orders/${orderId}`),
      api(`/api/Orders/${orderId}/payments`).catch(() => []),
      api(`/api/Orders/${orderId}/returns`).catch(() => [])
    ]);
    order = freshOrder;
    payments = Array.isArray(ledger) ? ledger : [];
    returns = Array.isArray(returnList) ? returnList : [];
  } catch {
    order = await resolveOrderById(orderId);
  }
  if (!order) return;

  document.getElementById('order-detail-title').textContent = `Chi Tiết Đơn Hàng #${order.id}`;

  const custName = order.customer ? order.customer.name : `Khách #${order.customerId}`;
  const custPhone = order.customer ? order.customer.phone : '--';
  const custEmail = order.customer ? order.customer.email : '--';
  const returnedSum = returns.reduce((sum, r) => sum + Number(r.totalRefundAmount || 0), 0);
  const netTotal = Math.max(0, Number(order.totalAmount || 0) - returnedSum);
  const paid = order.paidAmount != null ? order.paidAmount : (order.status === 'COMPLETED' ? netTotal : 0);
  const debt = order.status === 'CANCELLED' ? 0 : Math.max(0, netTotal - paid);

  const normalizedStatus = (order.status || 'PENDING').toUpperCase();
  const isTerminal = normalizedStatus === 'COMPLETED' || normalizedStatus === 'CANCELLED';
  const isCancelled = normalizedStatus === 'CANCELLED';
  const canReturn = normalizedStatus === 'COMPLETED' || normalizedStatus === 'SHIPPED';

  const returnedQtyByProduct = {};
  returns.forEach(r => {
    (r.items || []).forEach(it => {
      returnedQtyByProduct[it.productId] = (returnedQtyByProduct[it.productId] || 0) + Number(it.quantity || 0);
    });
  });

  const orderedQtyByProduct = {};
  const itemMetaByProduct = {};
  (order.orderItems || []).forEach(oi => {
    orderedQtyByProduct[oi.productId] = (orderedQtyByProduct[oi.productId] || 0) + Number(oi.quantity || 0);
    if (!itemMetaByProduct[oi.productId]) {
      itemMetaByProduct[oi.productId] = {
        name: oi.product ? oi.product.name : `Sản phẩm #${oi.productId}`,
        sku: oi.product ? oi.product.sku : '',
        price: oi.price
      };
    }
  });

  const returnableRowsHtml = Object.keys(orderedQtyByProduct).map(pidStr => {
    const pid = parseInt(pidStr, 10);
    const maxRet = Math.max(0, orderedQtyByProduct[pid] - (returnedQtyByProduct[pid] || 0));
    const meta = itemMetaByProduct[pid];
    return `
      <tr class="return-draft-row" data-product-id="${pid}">
        <td>
          <strong>${escapeHtml(meta.name)}</strong><br>
          <small class="mono-tag">${escapeHtml(meta.sku)}</small>
        </td>
        <td style="text-align:center; font-variant-numeric: tabular-nums;">${orderedQtyByProduct[pid]} (Còn trả: ${maxRet})</td>
        <td>
          <input type="number" class="form-control ret-qty-input" value="0" min="0" max="${maxRet}" ${maxRet === 0 ? 'disabled' : ''} style="width: 82px; font-weight: 700;">
        </td>
        <td style="text-align:center;">
          <input type="checkbox" class="ret-restock-chk" checked ${maxRet === 0 ? 'disabled' : ''}>
        </td>
      </tr>
    `;
  }).join('');

  const returnsHistoryHtml = returns.length
    ? returns.map(r => {
        const itemsText = (r.items || []).map(i => `${escapeHtml(i.productName)} x${i.quantity}${i.restockToInventory ? '' : ' (Hư hỏng)'}`).join(', ');
        return `
          <tr>
            <td style="font-size: 12px; white-space: nowrap;"><span class="mono-tag">${escapeHtml(r.returnCode)}</span><br><small style="color: var(--text-muted);">${formatDate(r.createdAt)}</small></td>
            <td style="font-size: 12.5px;">${itemsText}<br><small style="color: var(--text-muted);">Lý do: ${escapeHtml(r.reason)}</small></td>
            <td style="font-weight: 700; font-variant-numeric: tabular-nums; color: var(--danger); white-space: nowrap;">-${formatCurrency(r.totalRefundAmount)}${r.refundedCashAmount > 0 ? `<br><small style="color: var(--warning);">Hoàn ví/tiền: ${formatCurrency(r.refundedCashAmount)}</small>` : ''}</td>
            <td style="font-size: 12px;">${escapeHtml(r.processedByUsername || '--')}</td>
          </tr>
        `;
      }).join('')
    : `<tr><td colspan="4" class="text-center" style="padding: 10px; color: var(--text-muted); font-size: 12px;">Chưa có phiếu hoàn trả nào cho đơn hàng này.</td></tr>`;
  const allowedStatuses = getAllowedOrderTransitions(normalizedStatus, state.user?.role);
  const statusOptionsHtml = allowedStatuses.map(st =>
    `<option value="${st}" ${st === normalizedStatus ? 'selected' : ''}>${escapeHtml(ORDER_STATUS_LABELS[st] || st)}</option>`
  ).join('');

  let holdBadgeHtml = '';
  if (normalizedStatus === 'PENDING' && order.holdExpiresAt) {
    const expired = new Date(order.holdExpiresAt) < new Date();
    holdBadgeHtml = `
      <div style="margin-top: 6px;">
        <span class="badge ${expired ? 'badge-danger' : 'badge-warning'}" style="font-size: 11px;">
          <i class="fa-regular fa-clock"></i> ${expired ? 'Quá hạn giữ hàng:' : 'Giữ tồn đến:'} ${formatDate(order.holdExpiresAt)}
        </span>
      </div>
    `;
  }

  const paymentsRowsHtml = payments.length
    ? payments.map(p => {
        const isRefund = Number(p.amount) < 0;
        const methodText = PAYMENT_METHOD_LABELS[p.paymentMethod] || p.paymentMethod || '--';
        const refNote = [p.referenceCode ? `Mã: ${p.referenceCode}` : '', p.note || ''].filter(Boolean).join(' • ') || '--';
        return `
          <tr>
            <td style="font-size: 12px; color: var(--text-muted); white-space: nowrap;">${formatDate(p.createdAt)}</td>
            <td style="font-weight: 700; font-variant-numeric: tabular-nums; color: ${isRefund ? 'var(--danger)' : 'var(--success)'}; white-space: nowrap;">${isRefund ? '' : '+'}${formatCurrency(p.amount)}</td>
            <td style="font-size: 12.5px;"><span class="badge badge-info">${escapeHtml(methodText)}</span></td>
            <td style="font-size: 12.5px;">${escapeHtml(refNote)}</td>
            <td style="font-size: 12.5px; font-weight: 600;">${escapeHtml(p.collectedByUsername || '--')}</td>
          </tr>
        `;
      }).join('')
    : `<tr><td colspan="5" class="text-center" style="padding: 14px; color: var(--text-muted); font-size: 12.5px;">Chưa có bút toán thu tiền nào trong sổ cái.</td></tr>`;

  const itemsHtml = (order.orderItems || []).map((it, idx) => {
    const pName = it.product ? it.product.name : `Sản phẩm #${it.productId}`;
    const pSku = it.product ? it.product.sku : '';
    const lineTotal = it.price * it.quantity;

    return `
      <tr>
        <td>${idx + 1}</td>
        <td>
          <strong>${escapeHtml(pName)}</strong><br>
          <small style="color: var(--text-light); font-family: monospace;">${escapeHtml(pSku)}</small>
        </td>
        <td>${it.quantity}</td>
        <td>${formatCurrency(it.price)}</td>
        <td style="font-weight: 700;">${formatCurrency(lineTotal)}</td>
      </tr>
    `;
  }).join('');

  document.getElementById('order-detail-content').innerHTML = `
    <div class="invoice-box">
      <div style="display: flex; justify-content: space-between; margin-bottom: 20px;">
        <div>
          <h2 style="font-family: var(--font-heading); color: var(--obsidian); margin: 0 0 4px 0;">KHO VẬT TƯ PRO</h2>
          <p style="font-size: 12px; color: var(--text-muted); margin: 0;">Hệ thống Quản lý Kho Vận & Phân phối Bán hàng</p>
        </div>
        <div style="text-align: right;">
          <h3 style="font-size: 16px; margin: 0 0 4px 0;">ĐƠN HÀNG #${order.id}</h3>
          <p style="font-size: 12px; color: var(--text-muted); margin: 0 0 6px 0;">${formatDate(order.orderDate)}</p>
          <span class="badge ${order.status === 'COMPLETED' ? 'badge-success' : (order.status === 'CANCELLED' ? 'badge-danger' : 'badge-warning')}">${escapeHtml(order.status)}</span>
          ${holdBadgeHtml}
        </div>
      </div>

      <div style="display: grid; grid-template-columns: 1fr 1fr; gap: 16px; margin-bottom: 20px; padding: 12px; background: #F8FAFC; border-radius: 8px;">
        <div>
          <span style="font-size: 11px; font-weight: 700; color: var(--text-muted); text-transform: uppercase;">Khách Hàng:</span>
          <div style="font-weight: 700;">${escapeHtml(custName)}</div>
          <div style="font-size: 13px;">${escapeHtml(custPhone)} • ${escapeHtml(custEmail)}</div>
        </div>
        <div>
          <span style="font-size: 11px; font-weight: 700; color: var(--text-muted); text-transform: uppercase;">Địa Chỉ & Người Lập:</span>
          <div style="font-size: 13px;"><strong>Giao hàng:</strong> ${escapeHtml(order.shippingAddress || 'Nhận tại kho')}</div>
          <div style="font-size: 13px;"><strong>Người lập đơn:</strong> ${escapeHtml(order.createdByName || 'Quản trị viên')}</div>
        </div>
      </div>

      <table class="data-table" style="margin-bottom: 16px;">
        <thead>
          <tr>
            <th>STT</th>
            <th>Mặt Hàng</th>
            <th>SL</th>
            <th>Đơn Giá</th>
            <th>Thành Tiền</th>
          </tr>
        </thead>
        <tbody>
          ${itemsHtml}
        </tbody>
      </table>

      <div style="display: grid; grid-template-columns: repeat(${returnedSum > 0 ? 4 : 3}, 1fr); gap: 12px; padding: 12px; background: #FAF7F2; border-radius: 8px; margin-bottom: 16px; border: 1px solid var(--warm-divider);">
        <div>
          <span style="font-size: 11px; font-weight: 700; color: var(--text-secondary); text-transform: uppercase;">Tổng Tiền Đơn:</span>
          <div style="font-size: 16px; font-weight: 800; color: var(--obsidian); font-variant-numeric: tabular-nums; margin-top: 2px;">${formatCurrency(order.totalAmount)}</div>
        </div>
        ${returnedSum > 0 ? `
        <div>
          <span style="font-size: 11px; font-weight: 700; color: var(--danger); text-transform: uppercase;">Đã Hoàn Trả:</span>
          <div style="font-size: 16px; font-weight: 800; color: var(--danger); font-variant-numeric: tabular-nums; margin-top: 2px;">-${formatCurrency(returnedSum)}</div>
        </div>` : ''}
        <div>
          <span style="font-size: 11px; font-weight: 700; color: var(--success); text-transform: uppercase;">Đã Thu (Sổ cái):</span>
          <div style="font-size: 16px; font-weight: 800; color: var(--success); font-variant-numeric: tabular-nums; margin-top: 2px;">${formatCurrency(paid)}</div>
        </div>
        <div>
          <span style="font-size: 11px; font-weight: 700; color: var(--warning); text-transform: uppercase;">Công Nợ Còn Lại:</span>
          <div style="font-size: 16px; font-weight: 800; font-variant-numeric: tabular-nums; color: ${debt > 0 ? 'var(--danger)' : 'var(--success)'}; margin-top: 2px;">${formatCurrency(debt)}</div>
        </div>
      </div>

      <div style="padding: 14px; background: rgba(255, 255, 255, 0.72); border: 1px solid var(--warm-divider); border-radius: 12px; margin-bottom: 16px;">
        <div style="display: flex; justify-content: space-between; align-items: center; margin-bottom: 10px; gap: 8px; flex-wrap: wrap;">
          <div style="font-size: 13px; font-weight: 800; color: var(--obsidian); display: flex; align-items: center; gap: 7px;">
            <i class="fa-solid fa-rotate-left" style="color: var(--danger);"></i>
            Hoàn Trả Hàng Một Phần (OrderReturns)
          </div>
          ${canReturn ? `
            <button type="button" class="btn btn-secondary btn-sm" onclick="toggleOrderReturnForm()">
              ↩ Hoàn trả một phần
            </button>
          ` : ''}
        </div>
        <div style="overflow-x: auto;">
          <table class="data-table" style="margin-bottom: 0; font-size: 12.5px;">
            <thead>
              <tr>
                <th>Mã / Ngày</th>
                <th>Mặt Hàng & Lý Do</th>
                <th>Giảm Trừ / Hoàn Tiền</th>
                <th>Người Xử Lý</th>
              </tr>
            </thead>
            <tbody>
              ${returnsHistoryHtml}
            </tbody>
          </table>
        </div>
        ${canReturn ? `
          <div id="order-return-form-box" style="display: none; margin-top: 12px; padding-top: 12px; border-top: 1px dashed var(--warm-divider);">
            <div style="font-size: 12.5px; font-weight: 700; margin-bottom: 8px; color: var(--obsidian);">Chọn sản phẩm & số lượng khách hoàn trả:</div>
            <div style="overflow-x: auto; margin-bottom: 8px;">
              <table class="data-table" style="font-size: 12px; margin-bottom: 0;">
                <thead>
                  <tr>
                    <th>Sản Phẩm</th>
                    <th style="text-align:center;">Đã Mua</th>
                    <th>SL Trả</th>
                    <th style="text-align:center;">Nhập Lại Kho</th>
                  </tr>
                </thead>
                <tbody>${returnableRowsHtml}</tbody>
              </table>
            </div>
            <div style="display: flex; gap: 8px; align-items: center;">
              <input type="text" id="detail-return-reason" class="form-control" placeholder="Nhập lý do hoàn trả (bắt buộc)..." style="flex: 1;">
              <button type="button" id="btn-submit-order-return" class="btn btn-primary" onclick="submitOrderReturn(${order.id})" style="white-space: nowrap;">
                Xác nhận Hoàn trả
              </button>
            </div>
          </div>
        ` : ''}
      </div>

      <div style="padding: 14px; background: rgba(255, 255, 255, 0.72); border: 1px solid var(--warm-divider); border-radius: 12px; margin-bottom: 16px;">
        <div style="display: flex; justify-content: space-between; align-items: center; margin-bottom: 10px; gap: 8px; flex-wrap: wrap;">
          <div style="font-size: 13px; font-weight: 800; color: var(--obsidian); display: flex; align-items: center; gap: 7px;">
            <i class="fa-solid fa-receipt" style="color: var(--solar-gold-deep);"></i>
            Lịch Sử Thu Tiền (OrderPayments • Bất Biến)
          </div>
          <span class="mono-tag" style="font-size: 11px;">${payments.length} bút toán</span>
        </div>
        <div style="overflow-x: auto;">
          <table class="data-table" style="margin-bottom: 0; font-size: 12.5px;">
            <thead>
              <tr>
                <th>Thời Gian</th>
                <th>Số Tiền</th>
                <th>Phương Thức</th>
                <th>Mã Tham Chiếu / Ghi Chú</th>
                <th>Người Thu</th>
              </tr>
            </thead>
            <tbody>
              ${paymentsRowsHtml}
            </tbody>
          </table>
        </div>

        ${isCancelled ? `
          <div style="margin-top: 10px; font-size: 12px; color: var(--danger); font-weight: 600;">
            <i class="fa-solid fa-ban"></i> Đơn hàng đã hủy — không thể ghi nhận thu tiền mới.
          </div>
        ` : (debt > 0.01 ? `
          <div style="margin-top: 14px; padding-top: 12px; border-top: 1px dashed var(--warm-divider);">
            <div style="font-size: 12.5px; font-weight: 700; color: var(--obsidian); margin-bottom: 8px;">
              <i class="fa-solid fa-plus-circle" style="color: var(--success);"></i> + Ghi nhận Thu tiền mới (Còn nợ ${formatCurrency(debt)})
            </div>
            <div style="display: grid; grid-template-columns: 1.2fr 1fr 1fr; gap: 8px; margin-bottom: 8px;">
              <div>
                <label style="font-size: 11px; font-weight: 600; color: var(--text-secondary); display: block; margin-bottom: 3px;">Số tiền thu (VNĐ) *</label>
                <input type="number" id="detail-new-payment-amount" class="form-control" value="${Math.round(debt)}" min="1" max="${Math.round(debt)}" style="font-weight: 700; font-variant-numeric: tabular-nums;">
              </div>
              <div>
                <label style="font-size: 11px; font-weight: 600; color: var(--text-secondary); display: block; margin-bottom: 3px;">Phương thức *</label>
                <select id="detail-new-payment-method" class="form-control">
                  <option value="Cash">Tiền mặt</option>
                  <option value="BankTransfer">Chuyển khoản</option>
                  <option value="Card">Thẻ</option>
                  <option value="Other">Khác</option>
                </select>
              </div>
              <div>
                <label style="font-size: 11px; font-weight: 600; color: var(--text-secondary); display: block; margin-bottom: 3px;">Mã tham chiếu NH</label>
                <input type="text" id="detail-new-payment-ref" class="form-control" placeholder="VD: FT26337...">
              </div>
            </div>
            <div style="display: flex; gap: 8px; align-items: center;">
              <input type="text" id="detail-new-payment-note" class="form-control" placeholder="Ghi chú phiếu thu (tùy chọn)..." style="flex: 1;">
              <button type="button" id="btn-submit-order-payment" class="btn btn-primary" onclick="submitNewOrderPayment(${order.id})" style="white-space: nowrap;">
                <i class="fa-solid fa-plus"></i> Ghi nhận Thu tiền
              </button>
            </div>
          </div>
        ` : `
          <div style="margin-top: 10px; font-size: 12px; color: var(--success); font-weight: 700;">
            <i class="fa-solid fa-circle-check"></i> Đơn hàng đã được thu đủ 100% theo Sổ cái Thanh toán.
          </div>
        `)}
      </div>

      ${(() => {
        const hasGps = order.deliveryLatitude != null && order.deliveryLongitude != null;
        const hasImg = !!order.deliveryProofImageUrl;
        if (!hasGps && !hasImg && !order.deliveredAt) return '';
        const imgSrc = hasImg ? getProductImageUrl(order.deliveryProofImageUrl) : '';
        const mapsUrl = hasGps ? `https://www.google.com/maps?q=${order.deliveryLatitude},${order.deliveryLongitude}` : '';
        return `
          <div style="padding: 14px; background: rgba(31, 157, 99, 0.08); border: 1px solid rgba(31, 157, 99, 0.25); border-radius: 12px; margin-bottom: 16px;">
            <div style="display: flex; justify-content: space-between; align-items: center; margin-bottom: 10px; gap: 8px; flex-wrap: wrap;">
              <div style="font-size: 13px; font-weight: 800; color: var(--success); display: flex; align-items: center; gap: 7px;">
                <i class="fa-solid fa-location-dot"></i>
                Xác Thực Giao Hàng (Proof of Delivery)
              </div>
              ${hasGps ? `<a href="${mapsUrl}" target="_blank" rel="noopener" class="btn btn-secondary btn-sm"><i class="fa-solid fa-map-location-dot"></i> Xem trên Google Maps</a>` : ''}
            </div>
            <div style="display: flex; gap: 14px; align-items: flex-start; flex-wrap: wrap;">
              ${hasImg ? `<a href="${imgSrc}" target="_blank" rel="noopener" title="Bấm xem ảnh kích thước đầy đủ"><img src="${imgSrc}" alt="Ảnh bàn giao" style="width: 130px; height: 96px; object-fit: cover; border-radius: 10px; border: 1px solid rgba(0,0,0,0.12);"></a>` : ''}
              <div style="flex: 1; min-width: 200px; font-size: 12.5px; line-height: 1.6;">
                <div><strong>Người giao:</strong> ${escapeHtml(order.deliveredByName || order.createdByName || '--')}</div>
                <div><strong>Thời gian giao:</strong> ${order.deliveredAt ? formatDate(order.deliveredAt) : '--'}</div>
                ${hasGps ? `<div><strong>Tọa độ GPS:</strong> <code>${Number(order.deliveryLatitude).toFixed(6)}, ${Number(order.deliveryLongitude).toFixed(6)}</code> ${order.deliveryAccuracyMeters != null ? `(±${Math.round(order.deliveryAccuracyMeters)}m)` : ''}</div>` : ''}
                ${order.deliveryAddressNote ? `<div><strong>Ghi chú giao hàng:</strong> ${escapeHtml(order.deliveryAddressNote)}</div>` : ''}
              </div>
            </div>
          </div>
        `;
      })()}

      <div style="padding: 16px; background: rgba(42, 32, 21, 0.04); border: 1px solid var(--warm-divider); border-radius: 12px;">
        <div style="font-size: 13px; font-weight: 700; color: var(--obsidian); margin-bottom: 10px; display: flex; align-items: center; justify-content: space-between; gap: 8px; flex-wrap: wrap;">
          <span><i class="fa-solid fa-route" style="color: var(--solar-gold-deep);"></i> Cập Nhật Trạng Thái Đơn Hàng</span>
          ${isTerminal ? `<span class="badge badge-danger" style="font-size: 11px;"><i class="fa-solid fa-lock"></i> Trạng thái kết thúc (Khóa chuyển lùi)</span>` : ''}
        </div>
        <div style="display: grid; grid-template-columns: 1fr auto; gap: 12px; align-items: flex-end;">
          <div>
            <label style="font-size: 12px; font-weight: 600; color: var(--text-secondary); display: block; margin-bottom: 4px;">Trạng Thái Tiếp Theo Hợp Lệ:</label>
            <select id="detail-order-status" class="form-control" style="font-weight: 600;" ${isTerminal ? 'disabled' : ''}>
              ${statusOptionsHtml}
            </select>
          </div>
          ${isTerminal ? '' : `
            <button type="button" class="btn btn-primary" onclick="updateOrderPayment(${order.id})" style="height: 40px;">
              <i class="fa-solid fa-floppy-disk"></i> Lưu Trạng Thái
            </button>
          `}
        </div>
      </div>
    </div>
  `;

  const printBtn = document.querySelector('#modal-order-detail .modal-footer .btn-secondary');
  if (printBtn) {
    printBtn.onclick = () => printOrderInvoice(order.id);
  }

  openModal('modal-order-detail');
}

export function toggleOrderReturnForm() {
  const box = document.getElementById('order-return-form-box');
  if (!box) return;
  box.style.display = box.style.display === 'none' ? 'block' : 'none';
}

export async function submitOrderReturn(orderId) {
  const reason = (document.getElementById('detail-return-reason')?.value || '').trim();
  if (!reason) {
    showToast('Vui lòng nhập lý do hoàn trả hàng.', 'error');
    return;
  }

  const items = [];
  document.querySelectorAll('#order-return-form-box .return-draft-row').forEach(row => {
    const productId = parseInt(row.getAttribute('data-product-id') || '0', 10);
    const qty = parseInt(row.querySelector('.ret-qty-input')?.value || '0', 10);
    const restockToInventory = Boolean(row.querySelector('.ret-restock-chk')?.checked);
    if (productId > 0 && qty > 0) {
      items.push({ productId, quantity: qty, restockToInventory });
    }
  });

  if (!items.length) {
    showToast('Vui lòng chọn ít nhất 1 mặt hàng có số lượng trả > 0.', 'error');
    return;
  }

  const btn = document.getElementById('btn-submit-order-return');
  if (btn) btn.disabled = true;
  const idempotencyKey = createIdempotencyKey();
  try {
    const created = await api(`/api/Orders/${orderId}/returns`, 'POST', { reason, items }, {
      'Idempotency-Key': idempotencyKey
    });
    showToast(`Đã tạo phiếu hoàn trả ${created.returnCode}!`, 'success');
    await viewOrderDetail(orderId);
    await loadOrders(true);
    loadProducts(true);
    loadTransactions(true);
    loadCustomers(true);
    if (state.currentView === 'reports') loadReports(true);
    if (state.currentView === 'dashboard') loadDashboard(true);
  } catch (err) {
    showToast(`Lỗi hoàn trả hàng: ${err.message}`, 'error');
    if (btn) btn.disabled = false;
  }
}

export async function submitNewOrderPayment(orderId) {
  const amountEl = document.getElementById('detail-new-payment-amount');
  const methodEl = document.getElementById('detail-new-payment-method');
  const refEl = document.getElementById('detail-new-payment-ref');
  const noteEl = document.getElementById('detail-new-payment-note');
  const btn = document.getElementById('btn-submit-order-payment');

  const amount = parseFloat(amountEl?.value);
  const paymentMethod = methodEl?.value || 'Cash';
  const referenceCode = (refEl?.value || '').trim();
  const note = (noteEl?.value || '').trim();

  if (!Number.isFinite(amount) || amount === 0) {
    showToast('Vui lòng nhập số tiền thu hợp lệ khác 0.', 'error');
    return;
  }

  if (btn) btn.disabled = true;
  const idempotencyKey = createIdempotencyKey();
  try {
    await api(`/api/Orders/${orderId}/payments`, 'POST', {
      amount,
      paymentMethod,
      referenceCode: referenceCode || null,
      note: note || null
    }, {
      'Idempotency-Key': idempotencyKey
    });
    showToast('Đã ghi nhận phiếu thu tiền vào sổ cái!', 'success');
    await viewOrderDetail(orderId);
    await loadOrders(true);
    loadCustomers(true);
    if (state.currentView === 'reports') loadReports(true);
    if (state.currentView === 'dashboard') loadDashboard(true);
  } catch (err) {
    showToast(`Lỗi ghi nhận thu tiền: ${err.message}`, 'error');
    if (btn) btn.disabled = false;
  }
}

export async function updateOrderPayment(orderId) {
  const statusVal = document.getElementById('detail-order-status')?.value;
  if (!statusVal) return;
  try {
    await api(`/api/Orders/${orderId}/Payment`, 'PUT', {
      status: statusVal
    });
    showToast('Cập nhật trạng thái đơn hàng thành công!', 'success');
    closeModal('modal-order-detail');
    await loadOrders(true);
    loadProducts(true);
    loadTransactions(true);
    loadCustomers(true);
    if (state.currentView === 'reports') loadReports(true);
    if (state.currentView === 'dashboard') loadDashboard(true);
  } catch (err) {
    showToast(`Lỗi cập nhật: ${err.message}`, 'error');
  }
}

async function printOrderInvoice(orderId) {
  const order = await resolveOrderById(orderId);
  if (!order) return;

  const custName = order.customer ? order.customer.name : `Khách #${order.customerId}`;
  const custPhone = order.customer ? order.customer.phone : '--';
  const custAddress = order.shippingAddress || (order.customer ? order.customer.address : 'Nhận tại kho');
  const paid = order.paidAmount != null ? order.paidAmount : (order.status === 'COMPLETED' ? order.totalAmount : 0);
  const debt = Math.max(0, order.totalAmount - paid);

  const itemsRows = (order.orderItems || []).map((it, idx) => {
    const pName = it.product ? it.product.name : `Sản phẩm #${it.productId}`;
    const pSku = it.product ? it.product.sku : '';
    const lineTotal = it.price * it.quantity;
    return `
      <tr>
        <td style="text-align: center; border: 1px solid #CCC; padding: 8px;">${idx + 1}</td>
        <td style="border: 1px solid #CCC; padding: 8px;">
          <div style="font-weight: 700;">${pName}</div>
          <small style="font-family: monospace; color: #666;">Mã SKU: ${pSku}</small>
        </td>
        <td style="text-align: center; border: 1px solid #CCC; padding: 8px;">Đơn vị</td>
        <td style="text-align: center; font-weight: 700; border: 1px solid #CCC; padding: 8px;">${it.quantity}</td>
        <td style="text-align: right; border: 1px solid #CCC; padding: 8px;">${formatCurrency(it.price)}</td>
        <td style="text-align: right; font-weight: 700; border: 1px solid #CCC; padding: 8px;">${formatCurrency(lineTotal)}</td>
      </tr>
    `;
  }).join('');

  const invoiceHtml = `
    <div class="invoice-print-sheet" style="font-family: 'Inter', -apple-system, sans-serif; color: #111; padding: 24px; max-width: 800px; margin: 0 auto; background: white;">
      <div style="display: flex; justify-content: space-between; border-bottom: 2px solid #1E1D1B; padding-bottom: 16px; margin-bottom: 20px;">
        <div>
          <h1 style="font-size: 22px; font-weight: 900; margin: 0; color: #1E1D1B; letter-spacing: -0.5px;">KHO VẬT TƯ & PHÂN PHỐI PRO</h1>
          <div style="font-size: 12px; color: #555; margin-top: 4px;">Địa chỉ: 123 Đại Lộ Doanh Nghiệp, Quận 1, TP. Hồ Chí Minh</div>
          <div style="font-size: 12px; color: #555;">Hotline: 0987.654.321 • Email: contact@khohangpro.vn</div>
          <div style="font-size: 12px; color: #555;">Mã số thuế: 0314988721</div>
        </div>
        <div style="text-align: right;">
          <h2 style="font-size: 20px; font-weight: 800; color: #111; margin: 0;">HÓA ĐƠN BÁN HÀNG</h2>
          <div style="font-size: 14px; font-weight: 700; margin-top: 4px;">Mã số: #HD-${order.id}</div>
          <div style="font-size: 12px; color: #555; margin-top: 2px;">Ngày: ${formatDate(order.orderDate)}</div>
          <div style="font-size: 12px; margin-top: 4px;"><span style="display: inline-block; padding: 2px 8px; border-radius: 4px; background: #EEE; font-weight: 700;">${order.status}</span></div>
        </div>
      </div>

      <div style="display: grid; grid-template-columns: 1fr 1fr; gap: 20px; margin-bottom: 24px; padding: 14px; border: 1px solid #DDD; border-radius: 8px; background: #FAFAFA;">
        <div>
          <div style="font-size: 11px; text-transform: uppercase; font-weight: 700; color: #777;">Thông tin khách hàng:</div>
          <div style="font-size: 15px; font-weight: 800; color: #111; margin-top: 4px;">${custName}</div>
          <div style="font-size: 13px; color: #444; margin-top: 2px;">Điện thoại: ${custPhone}</div>
          <div style="font-size: 13px; color: #444;">Địa chỉ: ${custAddress}</div>
        </div>
        <div>
          <div style="font-size: 11px; text-transform: uppercase; font-weight: 700; color: #777;">Chi tiết lập phiếu:</div>
          <div style="font-size: 13px; color: #444; margin-top: 4px;">Người lập đơn: <strong>${order.createdByName || 'Quản trị viên'}</strong></div>
          <div style="font-size: 13px; color: #444;">Phương thức: Bán lẻ / Xuất kho trực tiếp</div>
          <div style="font-size: 13px; color: #444;">Thời gian in: ${new Date().toLocaleString('vi-VN')}</div>
        </div>
      </div>

      <table style="width: 100%; border-collapse: collapse; margin-bottom: 20px; font-size: 13px;">
        <thead>
          <tr style="background: #2A2015; color: white;">
            <th style="padding: 10px 8px; text-align: center; border: 1px solid #2A2015; width: 40px;">STT</th>
            <th style="padding: 10px 8px; text-align: left; border: 1px solid #2A2015;">Tên Hàng Hóa / Quy Cách</th>
            <th style="padding: 10px 8px; text-align: center; border: 1px solid #2A2015; width: 90px;">ĐVT</th>
            <th style="padding: 10px 8px; text-align: center; border: 1px solid #2A2015; width: 70px;">SL</th>
            <th style="padding: 10px 8px; text-align: right; border: 1px solid #2A2015; width: 120px;">Đơn Giá</th>
            <th style="padding: 10px 8px; text-align: right; border: 1px solid #2A2015; width: 130px;">Thành Tiền</th>
          </tr>
        </thead>
        <tbody>
          ${itemsRows}
        </tbody>
      </table>

      <div style="display: flex; justify-content: flex-end; margin-bottom: 30px;">
        <div style="width: 320px; border: 1px solid #DDD; border-radius: 8px; padding: 14px; background: #FAFAFA;">
          <div style="display: flex; justify-content: space-between; font-size: 14px; margin-bottom: 8px;">
            <span>Tổng cộng tiền hàng:</span>
            <strong style="font-size: 16px;">${formatCurrency(order.totalAmount)}</strong>
          </div>
          <div style="display: flex; justify-content: space-between; font-size: 13px; color: #111; margin-bottom: 8px;">
            <span>Tiền đã thanh toán:</span>
            <strong style="font-size: 15px;">${formatCurrency(paid)}</strong>
          </div>
          <div style="display: flex; justify-content: space-between; font-size: 14px; color: #111; border-top: 1px dashed #CCC; padding-top: 8px;">
            <span>Còn nợ lại:</span>
            <strong style="font-size: 16px;">${formatCurrency(debt)}</strong>
          </div>
        </div>
      </div>

      <div style="display: grid; grid-template-columns: repeat(3, 1fr); text-align: center; margin-top: 40px; page-break-inside: avoid;">
        <div>
          <div style="font-weight: 700; font-size: 13px;">NGƯỜI MUA HÀNG</div>
          <div style="font-size: 11px; color: #777; font-style: italic;">(Ký & ghi rõ họ tên)</div>
        </div>
        <div>
          <div style="font-weight: 700; font-size: 13px;">THỦ KHO XUẤT</div>
          <div style="font-size: 11px; color: #777; font-style: italic;">(Ký & ghi rõ họ tên)</div>
        </div>
        <div>
          <div style="font-weight: 700; font-size: 13px;">NGƯỜI LẬP PHIẾU</div>
          <div style="font-size: 11px; color: #777; font-style: italic;">(Ký & ghi rõ họ tên)</div>
          <div style="margin-top: 45px; font-weight: 700; font-size: 13px;">${order.createdByName || 'Quản trị viên'}</div>
        </div>
      </div>
    </div>
  `;

  const printArea = document.getElementById('print-invoice-area');
  printArea.innerHTML = invoiceHtml;
  document.body.classList.add('printing-invoice');
  window.print();
  setTimeout(() => {
    document.body.classList.remove('printing-invoice');
  }, 1000);
}

export async function exportOrdersCsvWeb() {
  try {
    const allOrders = await api('/api/Orders');
    if (!allOrders || !allOrders.length) {
      showToast('Chưa có đơn hàng nào để xuất CSV!', 'warning');
      return;
    }
    const rows = [['Mã đơn', 'Khách hàng', 'Ngày đặt', 'Nhân viên', 'Trạng thái', 'Tổng tiền', 'Đã thanh toán', 'Còn nợ']];
    allOrders.forEach(o => {
      const paid = o.paidAmount != null ? o.paidAmount : (o.status === 'COMPLETED' ? o.totalAmount : 0);
      const debt = Math.max(0, (o.totalAmount || 0) - paid);
      rows.push([
        `#${o.id}`,
        o.customer ? o.customer.name : `Khách #${o.customerId}`,
        formatDate(o.orderDate),
        o.createdByName || 'Hệ thống',
        o.status,
        o.totalAmount || 0,
        paid,
        debt
      ]);
    });
    downloadCsvFile(`KhoXR_DonHang_${Date.now()}.csv`, rows);
    showToast(`Đã xuất ${allOrders.length} đơn hàng ra file CSV.`, 'success');
  } catch (err) {
    showToast(`Lỗi xuất CSV đơn hàng: ${err.message}`, 'error');
  }
}

export function setupOrderEvents() {
  document.getElementById('form-create-order')?.addEventListener('submit', async (e) => {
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
  });

  function applyOrderFilters() {
    return loadOrders(true, 1);
  }

  document.getElementById('search-orders')?.addEventListener('input', debounce(applyOrderFilters, 300));
  document.getElementById('filter-order-status')?.addEventListener('change', applyOrderFilters);
  document.getElementById('filter-order-debt')?.addEventListener('change', applyOrderFilters);
  document.getElementById('ord-date-from')?.addEventListener('change', applyOrderFilters);
  document.getElementById('ord-date-to')?.addEventListener('change', applyOrderFilters);
  document.getElementById('btn-refresh-order-upsell')?.addEventListener('click', refreshOrderUpsell);

  document.getElementById('btn-create-order')?.addEventListener('click', openCreateOrderModal);
  document.getElementById('btn-quick-new-order')?.addEventListener('click', openCreateOrderModal);
  document.getElementById('btn-export-orders-csv')?.addEventListener('click', exportOrdersCsvWeb);

  if (!ordersCopilotMounted && document.getElementById('orders-copilot-mount')) {
    ordersCopilotMounted = true;
    mountCopilotBar('orders-copilot-mount', {
      module: 'orders',
      title: 'Cố vấn Đơn hàng & CSKH',
      placeholder: 'Hỏi AI về ưu tiên giao vận, soạn tin nhắn CSKH hoặc phân tích đơn hủy...',
      chips: [
        { id: 'fulfillment_priority', label: '🚚 Ưu tiên soạn & giao đơn' },
        { id: 'customer_message', label: '💬 Soạn tin nhắn CSKH' },
        { id: 'cancellation_insight', label: '📉 Phân tích đơn hủy/treo' },
        { id: 'promotion_bundle', label: '📈 Chiến lược tăng giá trị đơn' }
      ],
      getContext: () => {
        const status = document.getElementById('filter-order-status')?.value || 'ALL';
        const df = document.getElementById('ord-date-from')?.value || null;
        const dt = document.getElementById('ord-date-to')?.value || null;
        const list = currentFilteredOrders.length ? currentFilteredOrders : (state.orders || []);
        const totalMatched = orderPageState.totalCount || list.length;
        return {
          entityIds: list.map(o => o.id),
          metricsBadgeText: `${totalMatched} đơn • Trang ${orderPageState.page}/${orderPageState.totalPages}`,
          dateFrom: df ? `${df}T00:00:00` : null,
          dateTo: dt ? `${dt}T23:59:59` : null,
          filterSummary: `Trạng thái: ${status}${(df || dt) ? ` • ${df || '...'} → ${dt || '...'}` : ''} (${totalMatched} đơn)`
        };
      },
      onQuickAction: (qa) => {
        if (qa.actionType === 'filter_pending_orders') {
          const sel = document.getElementById('filter-order-status');
          if (sel) {
            sel.value = 'PENDING';
            applyOrderFilters();
          }
        } else if (qa.actionType === 'filter_debt_orders') {
          const sel = document.getElementById('filter-order-debt');
          if (sel) {
            sel.value = 'DEBT';
            applyOrderFilters();
          }
        }
      }
    });
  }

  document.getElementById('order-pay-full')?.addEventListener('change', (e) => {
    const paidInput = document.getElementById('order-paid-amount');
    if (!paidInput) return;
    paidInput.readOnly = e.target.checked;
    if (e.target.checked) {
      recalculateOrderTotal();
    }
  });
}
