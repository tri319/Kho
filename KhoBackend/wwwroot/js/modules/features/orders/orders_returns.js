import { state } from '../../core/state.js';
import { api, createIdempotencyKey } from '../../core/api.js';
import { escapeHtml } from '../../core/utils.js';
import { showToast } from '../../core/ui.js';
import { loadProducts } from '../products.js?v=20261203_v27';
import { loadTransactions } from '../inventory.js?v=20261203_v27';
import { loadCustomers } from '../partners.js?v=20261203_v27';
import { loadDashboard } from '../dashboard.js?v=20261203_v27';
import { loadReports } from '../reports.js?v=20261203_v27';
import { canReturnOrderStatus, buildOrderReturnRowHtml } from './orders_helpers.js';
import { loadOrders } from './orders_list.js';
import { viewOrderDetail } from './orders_detail_ledger.js';

export function buildReturnsSectionHtml(order, returns) {
  const canReturn = canReturnOrderStatus(order.status);

  const returnedQtyByProduct = {};
  (returns || []).forEach(r => {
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

  const returnsHistoryHtml = (returns && returns.length)
    ? returns.map(buildOrderReturnRowHtml).join('')
    : `<tr><td colspan="4" class="text-center" style="padding: 10px; color: var(--text-muted); font-size: 12px;">Chưa có phiếu hoàn trả nào cho đơn hàng này.</td></tr>`;

  return `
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
          <tbody>${returnsHistoryHtml}</tbody>
        </table>
      </div>
      ${canReturn ? `
        <div id="order-return-form-box" style="display: none; margin-top: 12px; padding-top: 12px; border-top: 1px dashed var(--warm-divider);">
          <div style="font-size: 12.5px; font-weight: 700; margin-bottom: 8px; color: var(--obsidian);">Chọn sản phẩm & số lượng khách hoàn trả:</div>
          <div style="overflow-x: auto; margin-bottom: 8px;">
            <table class="data-table" style="font-size: 12px; margin-bottom: 0;">
              <thead>
                <tr><th>Sản Phẩm</th><th style="text-align:center;">Đã Mua</th><th>SL Trả</th><th style="text-align:center;">Nhập Lại Kho</th></tr>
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
  `;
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
