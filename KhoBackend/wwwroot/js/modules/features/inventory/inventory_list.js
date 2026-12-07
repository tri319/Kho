import { state } from '../../core/state.js';
import { api } from '../../core/api.js';
import { formatCurrency, formatDate, escapeHtml } from '../../core/utils.js';
import { showToast, openModal, renderPaginationBar } from '../../core/ui.js';
import { buildInventoryPagedQuery } from './inventory_helpers.js';

let currentFilteredVouchers = [];
let inventoryPageState = {
  page: 1,
  pageSize: 20,
  totalCount: 0,
  totalPages: 1,
  hasPreviousPage: false,
  hasNextPage: false,
  summary: null
};

export function getCurrentFilteredVouchers() {
  return currentFilteredVouchers;
}

export function getInventoryPageState() {
  return inventoryPageState;
}

function readDomInventoryFilterParams(page) {
  const activeBtn = document.querySelector('#filter-tx-type .btn.active');
  return buildInventoryPagedQuery({
    page,
    pageSize: inventoryPageState.pageSize || 20,
    type: activeBtn ? activeBtn.getAttribute('data-type') : 'ALL',
    search: document.getElementById('search-transaction')?.value || '',
    dateFrom: document.getElementById('inv-date-from')?.value || '',
    dateTo: document.getElementById('inv-date-to')?.value || ''
  });
}

async function resolveVoucherById(voucherId) {
  const cached = currentFilteredVouchers.find(x => x.id === voucherId) || (state.vouchers || []).find(x => x.id === voucherId);
  if (cached) return cached;
  try {
    return await api(`/api/InventoryVouchers/${voucherId}`);
  } catch {
    return null;
  }
}

export async function loadTransactions(force = false, pageOverride = null) {
  const targetPage = pageOverride != null ? pageOverride : inventoryPageState.page;
  if (pageOverride != null) inventoryPageState.page = pageOverride;

  if (!force && pageOverride == null && currentFilteredVouchers.length > 0 && inventoryPageState.totalCount > 0) {
    renderTransactionsTable(currentFilteredVouchers);
    renderInventoryPagination();
    return;
  }

  try {
    const queryString = readDomInventoryFilterParams(targetPage);
    const res = await api(`/api/InventoryVouchers/paged?${queryString}`);
    const items = Array.isArray(res?.items) ? res.items : [];
    currentFilteredVouchers = items;
    state.vouchers = items;
    state.transactions = items;

    inventoryPageState = {
      ...inventoryPageState,
      page: res.page || targetPage,
      pageSize: res.pageSize || inventoryPageState.pageSize,
      totalCount: res.totalCount ?? items.length,
      totalPages: res.totalPages || 1,
      hasPreviousPage: Boolean(res.hasPreviousPage),
      hasNextPage: Boolean(res.hasNextPage),
      summary: res.summary || null
    };

    renderTransactionsTable(items);
    renderInventoryPagination();
  } catch (err) {
    showToast(`Lỗi tải lịch sử phiếu kho: ${err.message}`, 'error');
  }
}

function renderInventoryPagination() {
  renderPaginationBar(
    'inventory-pagination',
    inventoryPageState,
    (nextPage) => loadTransactions(true, nextPage),
    (nextSize) => {
      inventoryPageState.pageSize = nextSize;
      loadTransactions(true, 1);
    },
    { pageSizeOptions: [20, 50, 100], unitLabel: 'phiếu kho' }
  );
}

export function renderTransactionsTable(vouchers) {
  const tbody = document.getElementById('table-transactions-body');
  if (!tbody) return;
  if (!vouchers || !vouchers.length) {
    tbody.innerHTML = `<tr><td colspan="7" class="text-center" style="padding: 32px; color: var(--text-muted);">Chưa có phiếu nhập / xuất kho nào.</td></tr>`;
    return;
  }

  tbody.innerHTML = vouchers.map(v => {
    let typeBadge = '';
    let prefix = '';
    if (v.type === 'IN') {
      typeBadge = `<span class="badge badge-success"><span class="status-dot-sm"></span> Phiếu Nhập</span>`;
      prefix = '+';
    } else if (v.type === 'OUT') {
      typeBadge = `<span class="badge badge-warning"><span class="status-dot-sm"></span> Phiếu Xuất</span>`;
      prefix = '-';
    } else {
      typeBadge = `<span class="badge badge-primary"><span class="status-dot-sm"></span> Kiểm Kê</span>`;
      prefix = v.totalQuantity > 0 ? '+' : '';
    }

    const items = v.items || [];
    const firstProdName = items.length > 0 && items[0].product
      ? items[0].product.name
      : (items.length > 0 ? `Sản phẩm #${items[0].productId}` : 'Chưa có mặt hàng');
    const itemsSummary = items.length > 1
      ? `${escapeHtml(firstProdName)} <span class="badge badge-secondary">+${items.length - 1} món</span>`
      : escapeHtml(firstProdName);

    const partnerText = v.partnerName || (v.supplier ? v.supplier.name : (v.customer ? v.customer.name : '--'));
    const warehouseText = v.warehouseName || 'Kho chính';
    const vNum = v.voucherNumber || String(v.id).padStart(7, '0');

    return `
      <tr>
        <td><span class="mono-tag">${escapeHtml(vNum)}</span></td>
        <td>${typeBadge}</td>
        <td>
          <div style="font-weight: 700; font-size: 13px; color: var(--obsidian);">${escapeHtml(warehouseText)}</div>
          <div style="font-size: 12px; color: var(--text-muted);">${escapeHtml(partnerText)}</div>
        </td>
        <td>
          <div style="font-weight: 600;">${itemsSummary}</div>
          <div style="font-size: 12px; font-weight: 700; color: ${v.type === 'IN' ? 'var(--success)' : (v.type === 'OUT' ? 'var(--warning)' : 'var(--primary)')};">
            SL: ${prefix}${v.totalQuantity} (${items.length} dòng)
          </div>
        </td>
        <td class="num-col" style="font-weight: 800; color: var(--obsidian); font-size: 14px;">${formatCurrency(v.totalAmount)}</td>
        <td style="font-size: 12px; color: var(--text-muted);">
          <div>${formatDate(v.voucherDate)}</div>
          <div style="font-size: 11px; color: var(--text-light); margin-top: 2px;">
            <i class="fa-solid fa-user-check" style="margin-right: 3px;"></i>Thủ kho: ${escapeHtml(v.warehouseKeeperName || v.createdByName || 'Hệ thống')}
          </div>
        </td>
        <td>
          <div style="display: flex; gap: 6px;">
            <button class="btn btn-secondary btn-sm" onclick="viewVoucherDetail(${v.id})" title="Xem chi tiết phiếu"><i class="fa-solid fa-eye"></i> Xem</button>
            <button class="btn btn-primary btn-sm" onclick="printInventoryVoucher(${v.id})" title="In phiếu theo mẫu"><i class="fa-solid fa-print"></i> In</button>
          </div>
        </td>
      </tr>
    `;
  }).join('');
}

function buildVoucherTemplateHtml(v) {
  const d = v.voucherDate ? new Date(v.voucherDate) : new Date();
  const day = String(d.getDate()).padStart(2, '0');
  const month = String(d.getMonth() + 1).padStart(2, '0');
  const year = d.getFullYear();
  const vNum = v.voucherNumber || String(v.id || 1).padStart(7, '0');

  let title = 'PHIẾU NHẬP KHO';
  let partnerLabel = 'Nhà cung cấp';
  let warehouseLabel = 'Nhập tại kho';
  if (v.type === 'OUT') {
    title = 'PHIẾU XUẤT KHO';
    partnerLabel = 'Khách hàng / Nơi nhận';
    warehouseLabel = 'Xuất tại kho';
  } else if (v.type === 'ADJUST') {
    title = 'PHIẾU KIỂM KÊ KHO';
    partnerLabel = 'Bộ phận / Đối tượng';
    warehouseLabel = 'Kiểm kê tại kho';
  }

  const partnerName = v.partnerName || (v.supplier ? v.supplier.name : (v.customer ? v.customer.name : '............................................'));
  const warehouseName = v.warehouseName || 'Kho chính';
  const receiverInfo = v.receiverName || (v.type === 'IN' ? (v.warehouseKeeperName || v.createdByName || '') : partnerName);
  const items = v.items || [];
  const totalRowsCount = Math.max(items.length, 6);
  let rowsHtml = '';

  for (let i = 0; i < totalRowsCount; i++) {
    const it = items[i];
    if (it) {
      const itDate = it.transactionDate ? new Date(it.transactionDate) : d;
      const timeStr = itDate.toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' });
      const pName = it.product ? it.product.name : `Sản phẩm #${it.productId}`;
      const pSku = it.product && it.product.sku ? ` (${it.product.sku})` : '';
      const unit = it.unit || 'Cái';
      const qty = it.quantity;
      const unitPrice = it.unitPrice || 0;
      const lineTotal = it.lineTotal || (Math.abs(qty) * unitPrice);

      rowsHtml += `
        <tr>
          <td style="text-align: center; border-right: 1px solid #333; border-bottom: 1px dotted #888; padding: 7px 6px;">${timeStr}</td>
          <td style="border-right: 1px solid #333; border-bottom: 1px dotted #888; padding: 7px 8px; font-weight: 600;">${escapeHtml(pName)}<span style="font-weight: 400; color: #555; font-size: 11px;">${escapeHtml(pSku)}</span></td>
          <td style="text-align: center; border-right: 1px solid #333; border-bottom: 1px dotted #888; padding: 7px 6px;">${escapeHtml(unit)}</td>
          <td style="text-align: center; border-right: 1px solid #333; border-bottom: 1px dotted #888; padding: 7px 6px; font-weight: 700;">${qty}</td>
          <td style="text-align: right; border-right: 1px solid #333; border-bottom: 1px dotted #888; padding: 7px 8px;">${new Intl.NumberFormat('vi-VN').format(unitPrice)}</td>
          <td style="text-align: right; border-right: 1px solid #333; border-bottom: 1px dotted #888; padding: 7px 8px; font-weight: 700;">${new Intl.NumberFormat('vi-VN').format(lineTotal)}</td>
          <td style="border-bottom: 1px dotted #888; padding: 7px 8px; font-size: 12px;">${escapeHtml(it.note || '')}</td>
        </tr>
      `;
    } else {
      rowsHtml += `<tr style="height: 30px;"><td style="border-right: 1px solid #333; border-bottom: 1px dotted #888; padding: 6px;">&nbsp;</td><td style="border-right: 1px solid #333; border-bottom: 1px dotted #888; padding: 6px;">&nbsp;</td><td style="border-right: 1px solid #333; border-bottom: 1px dotted #888; padding: 6px;">&nbsp;</td><td style="border-right: 1px solid #333; border-bottom: 1px dotted #888; padding: 6px;">&nbsp;</td><td style="border-right: 1px solid #333; border-bottom: 1px dotted #888; padding: 6px;">&nbsp;</td><td style="border-right: 1px solid #333; border-bottom: 1px dotted #888; padding: 6px;">&nbsp;</td><td style="border-bottom: 1px dotted #888; padding: 6px;">&nbsp;</td></tr>`;
    }
  }

  return `
    <div style="font-family: 'Times New Roman', 'Be Vietnam Pro', serif; color: #111; background: #FFF; padding: 24px 28px; max-width: 840px; margin: 0 auto; border: 1px solid #E5E7EB;">
      <div style="display: grid; grid-template-columns: 1.45fr 1.35fr 0.85fr; align-items: flex-start; gap: 12px; padding-bottom: 10px; border-bottom: 1.5px dotted #666;">
        <div style="font-size: 12px; line-height: 1.45;">
          <div style="font-size: 14px; font-weight: 800; text-transform: uppercase;">KHO HÀNG THÔNG MINH KHO-PRO</div>
          <div style="white-space: nowrap;">Địa chỉ: 720A Điện Biên Phủ, TP. Hồ Chí Minh</div>
          <div>Điện thoại: 028.3899.6831</div>
          <div style="font-weight: 700;">Hotline: 0909 123 456</div>
        </div>
        <div style="text-align: center;">
          <div style="font-size: 22px; font-weight: 900; letter-spacing: 0.5px; text-transform: uppercase;">${title}</div>
          <div style="font-size: 13px; font-style: italic; margin-top: 6px;">Ngày ${day} tháng ${month} năm ${year}</div>
        </div>
        <div style="text-align: right; padding-top: 6px; font-size: 15px;">
          <span style="font-weight: 700;">Số: </span>
          <span style="color: #111; font-weight: 800; font-family: monospace; font-size: 19px;">${escapeHtml(vNum)}</span>
        </div>
      </div>
      <div style="margin: 12px 0; font-size: 13.5px; line-height: 1.8;">
        <div style="border-bottom: 1px dotted #999;"><strong>${partnerLabel}:</strong> ${escapeHtml(partnerName)}</div>
        <div style="display: grid; grid-template-columns: 1fr 1fr; gap: 16px; border-bottom: 1px dotted #999;">
          <div><strong>${warehouseLabel}:</strong> ${escapeHtml(warehouseName)}</div>
          <div><strong>Người nhận:</strong> ${escapeHtml(receiverInfo || '....................................')}</div>
        </div>
        ${v.note ? `<div style="border-bottom: 1px dotted #999;"><strong>Diễn giải / Ghi chú:</strong> ${escapeHtml(v.note)}</div>` : ''}
      </div>
      <table style="width: 100%; border-collapse: collapse; border: 1.5px solid #222; font-size: 13px; margin-top: 8px;">
        <thead>
          <tr style="border-bottom: 1.5px solid #222; background: #F9FAFB;">
            <th style="width: 56px; text-align: center; border-right: 1px solid #333; padding: 8px 4px; font-weight: 800;">GIỜ</th>
            <th style="text-align: center; border-right: 1px solid #333; padding: 8px 6px; font-weight: 800;">TÊN HÀNG</th>
            <th style="width: 55px; text-align: center; border-right: 1px solid #333; padding: 8px 4px; font-weight: 800;">ĐVT</th>
            <th style="width: 48px; text-align: center; border-right: 1px solid #333; padding: 8px 4px; font-weight: 800;">SL</th>
            <th style="width: 95px; text-align: center; border-right: 1px solid #333; padding: 8px 6px; font-weight: 800;">ĐƠN GIÁ</th>
            <th style="width: 110px; text-align: center; border-right: 1px solid #333; padding: 8px 6px; font-weight: 800;">THÀNH TIỀN</th>
            <th style="width: 110px; text-align: center; padding: 8px 6px; font-weight: 800;">GHI CHÚ</th>
          </tr>
        </thead>
        <tbody>
          ${rowsHtml}
          <tr style="border-top: 1.5px solid #222; font-weight: 800; background: #F9FAFB;">
            <td style="text-align: center; border-right: 1px solid #333; padding: 8px 4px;">TỔNG:</td>
            <td style="border-right: 1px solid #333; padding: 8px 8px; font-style: italic; font-weight: 400; font-size: 12px;">(${items.length} mặt hàng)</td>
            <td style="border-right: 1px solid #333; padding: 8px 4px;"></td>
            <td style="text-align: center; border-right: 1px solid #333; padding: 8px 4px; font-size: 14px;">${v.totalQuantity}</td>
            <td style="border-right: 1px solid #333; padding: 8px 6px;"></td>
            <td style="text-align: right; border-right: 1px solid #333; padding: 8px 8px; color: #111; font-size: 14px;">${new Intl.NumberFormat('vi-VN').format(v.totalAmount || 0)}</td>
            <td style="padding: 8px 6px;"></td>
          </tr>
        </tbody>
      </table>
      <div style="display: grid; grid-template-columns: repeat(5, 1fr); text-align: center; margin-top: 22px; gap: 8px; page-break-inside: avoid;">
        <div><div style="font-weight: 800; font-size: 13px;">Người giao</div><div style="font-style: italic; font-size: 11.5px; color: #444;">(Ký, họ tên)</div><div style="margin-top: 48px; font-weight: 700; font-size: 12.5px;">${escapeHtml(v.delivererName || '')}</div></div>
        <div><div style="font-weight: 800; font-size: 13px;">Thủ kho</div><div style="font-style: italic; font-size: 11.5px; color: #444;">(Ký, họ tên)</div><div style="margin-top: 48px; font-weight: 700; font-size: 12.5px;">${escapeHtml(v.warehouseKeeperName || v.createdByName || '')}</div></div>
        <div><div style="font-weight: 800; font-size: 13px;">Người nhận</div><div style="font-style: italic; font-size: 11.5px; color: #444;">(Ký, họ tên)</div><div style="margin-top: 48px; font-weight: 700; font-size: 12.5px;">${escapeHtml(v.receiverName || '')}</div></div>
        <div><div style="font-weight: 800; font-size: 13px;">Kế toán</div><div style="font-style: italic; font-size: 11.5px; color: #444;">(Ký, họ tên)</div><div style="margin-top: 48px; font-weight: 700; font-size: 12.5px;">${escapeHtml(v.accountantName || '')}</div></div>
        <div><div style="font-weight: 800; font-size: 13px;">Quản lý kho</div><div style="font-style: italic; font-size: 11.5px; color: #444;">(Ký, họ tên)</div><div style="margin-top: 48px; font-weight: 700; font-size: 12.5px;">${escapeHtml(v.managerName || '')}</div></div>
      </div>
    </div>
  `;
}

export async function viewVoucherDetail(voucherId) {
  const v = await resolveVoucherById(voucherId);
  if (!v) return;
  const vNum = v.voucherNumber || String(v.id).padStart(7, '0');
  const label = v.type === 'IN' ? 'Phiếu Nhập Kho' : (v.type === 'OUT' ? 'Phiếu Xuất Kho' : 'Phiếu Kiểm Kê');
  document.getElementById('voucher-detail-title').textContent = `${label} • Số ${vNum}`;
  document.getElementById('voucher-detail-content').innerHTML = buildVoucherTemplateHtml(v);
  document.getElementById('btn-print-voucher').onclick = () => printInventoryVoucher(v.id);
  openModal('modal-voucher-detail');
}

export async function printInventoryVoucher(voucherId) {
  const v = await resolveVoucherById(voucherId);
  if (!v) return;
  const printArea = document.getElementById('print-invoice-area');
  printArea.innerHTML = buildVoucherTemplateHtml(v);
  document.body.classList.add('printing-invoice');
  window.print();
  setTimeout(() => {
    document.body.classList.remove('printing-invoice');
  }, 1000);
}
