import { state } from '../../core/state.js';
import { api, createIdempotencyKey } from '../../core/api.js';
import { formatCurrency, formatDate, escapeHtml, getProductImageUrl } from '../../core/utils.js';
import { showToast, openModal, closeModal } from '../../core/ui.js';
import { loadProducts } from '../products.js?v=20261225_v33';
import { loadTransactions } from '../inventory.js?v=20261225_v33';
import { loadCustomers } from '../partners.js?v=20261225_v33';
import { loadDashboard } from '../dashboard.js?v=20261225_v33';
import { loadReports } from '../reports.js?v=20261225_v35';
import {
  ORDER_STATUS_LABELS,
  normalizeOrderStatus,
  isOrderTerminalStatus,
  getAllowedOrderTransitions,
  computeOrderDebtMetrics,
  buildPaymentLedgerRowHtml,
  buildOrderInvoiceHtml
} from './orders_helpers.js';
import { loadOrders, resolveOrderById } from './orders_list.js';
import { buildReturnsSectionHtml } from './orders_returns.js';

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
  const { returnedSum, paid, debt } = computeOrderDebtMetrics(order, returns);

  const normalizedStatus = normalizeOrderStatus(order.status);
  const isTerminal = isOrderTerminalStatus(normalizedStatus);
  const isCancelled = normalizedStatus === 'CANCELLED';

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
    ? payments.map(buildPaymentLedgerRowHtml).join('')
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

  const returnsSectionHtml = buildReturnsSectionHtml(order, returns);

  const podSectionHtml = (() => {
    const lat = Number(order.deliveryLatitude);
    const lng = Number(order.deliveryLongitude);
    const hasGps = order.deliveryLatitude != null && order.deliveryLongitude != null && Number.isFinite(lat) && Number.isFinite(lng);
    const hasImg = !!order.deliveryProofImageUrl;
    if (!hasGps && !hasImg && !order.deliveredAt) return '';
    const rawImgSrc = hasImg ? String(getProductImageUrl(order.deliveryProofImageUrl) || '').trim() : '';
    const isSafeImgUrl = rawImgSrc && (
      (rawImgSrc.startsWith('/') && !rawImgSrc.startsWith('//')) ||
      rawImgSrc.startsWith('https://') ||
      rawImgSrc.startsWith('http://')
    );
    const safeImgSrc = isSafeImgUrl ? escapeHtml(rawImgSrc) : '';
    const mapsUrl = hasGps ? escapeHtml(`https://www.google.com/maps?q=${lat},${lng}`) : '';
    return `
      <div style="padding: 14px; background: rgba(31, 157, 99, 0.08); border: 1px solid rgba(31, 157, 99, 0.25); border-radius: 12px; margin-bottom: 16px;">
        <div style="display: flex; justify-content: space-between; align-items: center; margin-bottom: 10px; gap: 8px; flex-wrap: wrap;">
          <div style="font-size: 13px; font-weight: 800; color: var(--success); display: flex; align-items: center; gap: 7px;">
            <i class="fa-solid fa-location-dot"></i>
            Xác Thực Giao Hàng (Proof of Delivery)
          </div>
          ${hasGps ? `<a href="${mapsUrl}" target="_blank" rel="noopener noreferrer" class="btn btn-secondary btn-sm"><i class="fa-solid fa-map-location-dot"></i> Xem trên Google Maps</a>` : ''}
        </div>
        <div style="display: flex; gap: 14px; align-items: flex-start; flex-wrap: wrap;">
          ${safeImgSrc ? `<a href="${safeImgSrc}" target="_blank" rel="noopener noreferrer" title="Bấm xem ảnh kích thước đầy đủ"><img src="${safeImgSrc}" alt="Ảnh bàn giao" style="width: 130px; height: 96px; object-fit: cover; border-radius: 10px; border: 1px solid rgba(0,0,0,0.12);"></a>` : ''}
          <div style="flex: 1; min-width: 200px; font-size: 12.5px; line-height: 1.6;">
            <div><strong>Người giao:</strong> ${escapeHtml(order.deliveredByName || order.createdByName || '--')}</div>
            <div><strong>Thời gian giao:</strong> ${order.deliveredAt ? formatDate(order.deliveredAt) : '--'}</div>
            ${hasGps ? `<div><strong>Tọa độ GPS:</strong> <code>${lat.toFixed(6)}, ${lng.toFixed(6)}</code> ${order.deliveryAccuracyMeters != null ? `(±${Math.round(order.deliveryAccuracyMeters)}m)` : ''}</div>` : ''}
            ${order.deliveryAddressNote ? `<div><strong>Ghi chú giao hàng:</strong> ${escapeHtml(order.deliveryAddressNote)}</div>` : ''}
          </div>
        </div>
      </div>
    `;
  })();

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
          <tr><th>STT</th><th>Mặt Hàng</th><th>SL</th><th>Đơn Giá</th><th>Thành Tiền</th></tr>
        </thead>
        <tbody>${itemsHtml}</tbody>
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

      ${returnsSectionHtml}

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
              <tr><th>Thời Gian</th><th>Số Tiền</th><th>Phương Thức</th><th>Mã Tham Chiếu / Ghi Chú</th><th>Người Thu</th></tr>
            </thead>
            <tbody>${paymentsRowsHtml}</tbody>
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

      ${podSectionHtml}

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

  const printArea = document.getElementById('print-invoice-area');
  printArea.innerHTML = buildOrderInvoiceHtml(order);
  document.body.classList.add('printing-invoice');
  window.print();
  setTimeout(() => {
    document.body.classList.remove('printing-invoice');
  }, 1000);
}
