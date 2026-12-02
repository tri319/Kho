import { state } from '../core/state.js';
import { api } from '../core/api.js';
import { formatCurrency, formatDate, escapeHtml, debounce } from '../core/utils.js';
import { showToast, openModal, closeModal, renderPaginationBar } from '../core/ui.js';
import { mountCopilotBar } from '../core/ai_copilot.js?v=20261202_v22';
import { loadProducts } from './products.js?v=20261203_v26';
import { loadDashboard } from './dashboard.js?v=20261202_v22';

let txItemRowCounter = 0;
let currentFilteredVouchers = [];
let inventoryCopilotMounted = false;
let voucherDropdownSuppliers = [];
let voucherDropdownCustomers = [];
let voucherDropdownProducts = [];
let inventoryPageState = {
  page: 1,
  pageSize: 20,
  totalCount: 0,
  totalPages: 1,
  hasPreviousPage: false,
  hasNextPage: false,
  summary: null
};

function readInventoryFilterParams(page) {
  const activeBtn = document.querySelector('#filter-tx-type .btn.active');
  const type = activeBtn ? activeBtn.getAttribute('data-type') : 'ALL';
  const q = (document.getElementById('search-transaction')?.value || '').trim();
  const dfStr = document.getElementById('inv-date-from')?.value || '';
  const dtStr = document.getElementById('inv-date-to')?.value || '';

  const params = new URLSearchParams({
    page: String(Math.max(1, page || 1)),
    pageSize: String(inventoryPageState.pageSize || 20),
    type: type || 'ALL'
  });
  if (q) params.set('search', q);
  if (dfStr) params.set('fromDate', `${dfStr}T00:00:00`);
  if (dtStr) params.set('toDate', `${dtStr}T23:59:59`);

  return params.toString();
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

async function ensureInventoryModalOptions() {
  try {
    const [supRes, custRes, prodRes] = await Promise.all([
      api('/api/Suppliers/paged?page=1&pageSize=100'),
      api('/api/Customers/paged?page=1&pageSize=100'),
      api('/api/Products/paged?page=1&pageSize=100')
    ]);
    voucherDropdownSuppliers = Array.isArray(supRes?.items) ? supRes.items : (state.suppliers || []);
    voucherDropdownCustomers = Array.isArray(custRes?.items) ? custRes.items : (state.customers || []);
    voucherDropdownProducts = Array.isArray(prodRes?.items) ? prodRes.items : (state.products || []);
  } catch {
    voucherDropdownSuppliers = state.suppliers || [];
    voucherDropdownCustomers = state.customers || [];
    voucherDropdownProducts = state.products || [];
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
    const queryString = readInventoryFilterParams(targetPage);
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
      typeBadge = `<span class="badge badge-success"><i class="fa-solid fa-arrow-down-left"></i> Phiếu Nhập</span>`;
      prefix = '+';
    } else if (v.type === 'OUT') {
      typeBadge = `<span class="badge badge-warning"><i class="fa-solid fa-arrow-up-right"></i> Phiếu Xuất</span>`;
      prefix = '-';
    } else {
      typeBadge = `<span class="badge badge-primary"><i class="fa-solid fa-sliders"></i> Kiểm Kê</span>`;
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
        <td>
          <span style="font-family: monospace; font-weight: 800; color: #D92D20; font-size: 13.5px; background: rgba(217,45,32,0.08); padding: 3px 8px; border-radius: 6px;">
            ${escapeHtml(vNum)}
          </span>
        </td>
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
        <td style="font-weight: 800; color: var(--obsidian); font-size: 14px;">
          ${formatCurrency(v.totalAmount)}
        </td>
        <td style="font-size: 12px; color: var(--text-muted);">
          <div>${formatDate(v.voucherDate)}</div>
          <div style="font-size: 11px; color: var(--text-light); margin-top: 2px;">
            <i class="fa-solid fa-user-check" style="margin-right: 3px;"></i>Thủ kho: ${escapeHtml(v.warehouseKeeperName || v.createdByName || 'Hệ thống')}
          </div>
        </td>
        <td>
          <div style="display: flex; gap: 6px;">
            <button class="btn btn-secondary btn-sm" onclick="viewVoucherDetail(${v.id})" title="Xem chi tiết phiếu">
              <i class="fa-solid fa-eye"></i> Xem
            </button>
            <button class="btn btn-primary btn-sm" onclick="printInventoryVoucher(${v.id})" title="In phiếu theo mẫu">
              <i class="fa-solid fa-print"></i> In
            </button>
          </div>
        </td>
      </tr>
    `;
  }).join('');
}

export async function openCreateTransactionModal() {
  document.getElementById('form-transaction').reset();
  document.getElementById('tx-warehouse').value = 'Kho chính';
  document.getElementById('tx-keeper').value = state.user?.name || 'Nguyễn Văn Kho';
  document.getElementById('tx-manager').value = 'Trần Ngọc Trí';

  await ensureInventoryModalOptions();

  const supSelect = document.getElementById('tx-supplier');
  supSelect.innerHTML = `<option value="">-- Chọn nhà cung cấp --</option>` +
    voucherDropdownSuppliers.map(s => `<option value="${s.id}" data-name="${escapeHtml(s.name)}">${escapeHtml(s.name)}</option>`).join('');

  const custSelect = document.getElementById('tx-customer');
  custSelect.innerHTML = `<option value="">-- Chọn khách hàng / nơi nhận --</option>` +
    voucherDropdownCustomers.map(c => `<option value="${c.id}" data-name="${escapeHtml(c.name)}">${escapeHtml(c.name)} (${escapeHtml(c.phone || '')})</option>`).join('');

  document.getElementById('tx-items-container').innerHTML = '';
  addTxItemRow();
  onTxTypeChange();
  recalculateTxTotal();

  try {
    const res = await api('/api/InventoryVouchers/NextNumber');
    if (res && res.voucherNumber) {
      document.getElementById('tx-voucher-number').value = res.voucherNumber;
    }
  } catch (_) {}

  openModal('modal-transaction');
}

export function addTxItemRow() {
  txItemRowCounter++;
  const rowId = `tx-item-row-${txItemRowCounter}`;
  const container = document.getElementById('tx-items-container');
  const type = document.getElementById('tx-type').value;

  const sourceProducts = voucherDropdownProducts.length ? voucherDropdownProducts : (state.products || []);
  const prodOptions = sourceProducts.map(p => {
    const defaultPrice = type === 'IN' ? (p.costPrice > 0 ? p.costPrice : p.price) : p.price;
    return `<option value="${p.id}" data-price="${defaultPrice}" data-cost="${p.costPrice || p.price}" data-sell="${p.price}">${escapeHtml(p.sku)} - ${escapeHtml(p.name)} (Tồn: ${p.stockQuantity})</option>`;
  }).join('');

  const row = document.createElement('div');
  row.id = rowId;
  row.className = 'tx-item-row';
  row.style.cssText = 'display: grid; grid-template-columns: 2.3fr 0.75fr 0.7fr 1.1fr 1.1fr 1.2fr 36px; gap: 6px; align-items: center;';
  row.innerHTML = `
    <select class="form-control tx-item-product" required onchange="onTxItemProductChange('${rowId}')" style="font-size: 12.5px; padding: 6px 8px;">
      ${prodOptions}
    </select>
    <input type="text" class="form-control tx-item-unit" value="Cái" placeholder="ĐVT" style="font-size: 12.5px; padding: 6px 8px;">
    <input type="number" class="form-control tx-item-qty" value="1" required oninput="recalculateTxTotal()" style="font-size: 12.5px; padding: 6px 8px; font-weight: 700;">
    <input type="number" class="form-control tx-item-price" value="0" min="0" step="100" oninput="recalculateTxTotal()" style="font-size: 12.5px; padding: 6px 8px; text-align: right;">
    <input type="text" class="form-control tx-item-total" value="0 ₫" readonly style="font-size: 12.5px; padding: 6px 8px; text-align: right; font-weight: 700; background: #F1F5F9;">
    <input type="text" class="form-control tx-item-note" placeholder="Ghi chú..." style="font-size: 12.5px; padding: 6px 8px;">
    <button type="button" class="btn btn-secondary btn-sm" onclick="removeTxItemRow('${rowId}')" style="padding: 6px 8px; color: var(--danger);" title="Xóa dòng">
      <i class="fa-solid fa-trash"></i>
    </button>
  `;
  container.appendChild(row);
  onTxItemProductChange(rowId);
}

export function removeTxItemRow(rowId) {
  const rows = document.querySelectorAll('.tx-item-row');
  if (rows.length <= 1) {
    showToast('Phiếu phải có ít nhất 1 mặt hàng!', 'warning');
    return;
  }
  const el = document.getElementById(rowId);
  if (el) {
    el.remove();
    recalculateTxTotal();
  }
}

export function onTxItemProductChange(rowId) {
  const row = document.getElementById(rowId);
  if (!row) return;
  const type = document.getElementById('tx-type').value;
  const select = row.querySelector('.tx-item-product');
  const priceInput = row.querySelector('.tx-item-price');
  const selectedOpt = select.options[select.selectedIndex];
  if (selectedOpt) {
    const pCost = parseFloat(selectedOpt.getAttribute('data-cost')) || 0;
    const pSell = parseFloat(selectedOpt.getAttribute('data-sell')) || 0;
    priceInput.value = type === 'IN' ? pCost : pSell;
  }
  recalculateTxTotal();
}

export function recalculateTxTotal() {
  let totalQty = 0;
  let totalAmt = 0;
  document.querySelectorAll('.tx-item-row').forEach(row => {
    const qty = parseInt(row.querySelector('.tx-item-qty').value, 10) || 0;
    const price = parseFloat(row.querySelector('.tx-item-price').value) || 0;
    const lineTotal = Math.abs(qty) * price;
    row.querySelector('.tx-item-total').value = formatCurrency(lineTotal);
    totalQty += qty;
    totalAmt += lineTotal;
  });
  document.getElementById('tx-total-qty').textContent = totalQty;
  document.getElementById('tx-total-amount').textContent = formatCurrency(totalAmt);
}

export function onTxPartnerSelectChange() {
  const type = document.getElementById('tx-type').value;
  const partnerInput = document.getElementById('tx-partner');
  if (type === 'IN') {
    const sel = document.getElementById('tx-supplier');
    const opt = sel.options[sel.selectedIndex];
    if (opt && opt.value) {
      partnerInput.value = opt.getAttribute('data-name') || opt.textContent;
      if (!document.getElementById('tx-deliverer').value) {
        document.getElementById('tx-deliverer').value = partnerInput.value;
      }
    }
  } else if (type === 'OUT') {
    const sel = document.getElementById('tx-customer');
    const opt = sel.options[sel.selectedIndex];
    if (opt && opt.value) {
      partnerInput.value = opt.getAttribute('data-name') || opt.textContent;
      if (!document.getElementById('tx-receiver').value) {
        document.getElementById('tx-receiver').value = partnerInput.value;
      }
    }
  }
}

export function onTxTypeChange() {
  const type = document.getElementById('tx-type').value;
  const supGroup = document.getElementById('group-tx-supplier');
  const custGroup = document.getElementById('group-tx-customer');
  const whLabel = document.getElementById('label-tx-warehouse');
  const partnerLabel = document.getElementById('label-tx-partner');

  if (type === 'IN') {
    supGroup.style.display = 'block';
    custGroup.style.display = 'none';
    whLabel.textContent = 'Nhập Tại Kho *';
    partnerLabel.textContent = 'Nhà Cung Cấp (Hoặc nhập tay)';
    document.getElementById('modal-tx-title').textContent = 'Lập Phiếu Nhập Kho (Đầy Đủ Theo Mẫu)';
  } else if (type === 'OUT') {
    supGroup.style.display = 'none';
    custGroup.style.display = 'block';
    whLabel.textContent = 'Xuất Tại Kho *';
    partnerLabel.textContent = 'Khách Hàng / Nơi Nhận (Hoặc nhập tay)';
    document.getElementById('modal-tx-title').textContent = 'Lập Phiếu Xuất Kho (Đầy Đủ Theo Mẫu)';
  } else {
    supGroup.style.display = 'none';
    custGroup.style.display = 'none';
    whLabel.textContent = 'Kiểm Kê Tại Kho *';
    partnerLabel.textContent = 'Bộ Phận / Đối Tượng Kiểm Kê';
    document.getElementById('modal-tx-title').textContent = 'Lập Phiếu Kiểm Kê & Cân Đối Kho';
  }

  document.querySelectorAll('.tx-item-row').forEach(row => {
    const select = row.querySelector('.tx-item-product');
    const opt = select.options[select.selectedIndex];
    if (opt) {
      const pCost = parseFloat(opt.getAttribute('data-cost')) || 0;
      const pSell = parseFloat(opt.getAttribute('data-sell')) || 0;
      row.querySelector('.tx-item-price').value = type === 'IN' ? pCost : pSell;
    }
  });
  recalculateTxTotal();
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

  const minRows = 6;
  const totalRowsCount = Math.max(items.length, minRows);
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
      const itemNote = it.note || '';

      rowsHtml += `
        <tr>
          <td style="text-align: center; border-right: 1px solid #333; border-bottom: 1px dotted #888; padding: 7px 6px;">${timeStr}</td>
          <td style="border-right: 1px solid #333; border-bottom: 1px dotted #888; padding: 7px 8px; font-weight: 600;">${escapeHtml(pName)}<span style="font-weight: 400; color: #555; font-size: 11px;">${escapeHtml(pSku)}</span></td>
          <td style="text-align: center; border-right: 1px solid #333; border-bottom: 1px dotted #888; padding: 7px 6px;">${escapeHtml(unit)}</td>
          <td style="text-align: center; border-right: 1px solid #333; border-bottom: 1px dotted #888; padding: 7px 6px; font-weight: 700;">${qty}</td>
          <td style="text-align: right; border-right: 1px solid #333; border-bottom: 1px dotted #888; padding: 7px 8px;">${new Intl.NumberFormat('vi-VN').format(unitPrice)}</td>
          <td style="text-align: right; border-right: 1px solid #333; border-bottom: 1px dotted #888; padding: 7px 8px; font-weight: 700;">${new Intl.NumberFormat('vi-VN').format(lineTotal)}</td>
          <td style="border-bottom: 1px dotted #888; padding: 7px 8px; font-size: 12px;">${escapeHtml(itemNote)}</td>
        </tr>
      `;
    } else {
      rowsHtml += `
        <tr style="height: 30px;">
          <td style="border-right: 1px solid #333; border-bottom: 1px dotted #888; padding: 6px;">&nbsp;</td>
          <td style="border-right: 1px solid #333; border-bottom: 1px dotted #888; padding: 6px;">&nbsp;</td>
          <td style="border-right: 1px solid #333; border-bottom: 1px dotted #888; padding: 6px;">&nbsp;</td>
          <td style="border-right: 1px solid #333; border-bottom: 1px dotted #888; padding: 6px;">&nbsp;</td>
          <td style="border-right: 1px solid #333; border-bottom: 1px dotted #888; padding: 6px;">&nbsp;</td>
          <td style="border-right: 1px solid #333; border-bottom: 1px dotted #888; padding: 6px;">&nbsp;</td>
          <td style="border-bottom: 1px dotted #888; padding: 6px;">&nbsp;</td>
        </tr>
      `;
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
          <div style="font-size: 13px; font-style: italic; margin-top: 6px;">
            Ngày ${day} tháng ${month} năm ${year}
          </div>
        </div>
        <div style="text-align: right; padding-top: 6px; font-size: 15px;">
          <span style="font-weight: 700;">Số: </span>
          <span style="color: #111; font-weight: 800; font-family: monospace; font-size: 19px;">${escapeHtml(vNum)}</span>
        </div>
      </div>

      <div style="margin: 12px 0; font-size: 13.5px; line-height: 1.8;">
        <div style="border-bottom: 1px dotted #999;">
          <strong>${partnerLabel}:</strong> ${escapeHtml(partnerName)}
        </div>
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
        <div>
          <div style="font-weight: 800; font-size: 13px;">Người giao</div>
          <div style="font-style: italic; font-size: 11.5px; color: #444;">(Ký, họ tên)</div>
          <div style="margin-top: 48px; font-weight: 700; font-size: 12.5px;">${escapeHtml(v.delivererName || '')}</div>
        </div>
        <div>
          <div style="font-weight: 800; font-size: 13px;">Thủ kho</div>
          <div style="font-style: italic; font-size: 11.5px; color: #444;">(Ký, họ tên)</div>
          <div style="margin-top: 48px; font-weight: 700; font-size: 12.5px;">${escapeHtml(v.warehouseKeeperName || v.createdByName || '')}</div>
        </div>
        <div>
          <div style="font-weight: 800; font-size: 13px;">Người nhận</div>
          <div style="font-style: italic; font-size: 11.5px; color: #444;">(Ký, họ tên)</div>
          <div style="margin-top: 48px; font-weight: 700; font-size: 12.5px;">${escapeHtml(v.receiverName || '')}</div>
        </div>
        <div>
          <div style="font-weight: 800; font-size: 13px;">Kế toán</div>
          <div style="font-style: italic; font-size: 11.5px; color: #444;">(Ký, họ tên)</div>
          <div style="margin-top: 48px; font-weight: 700; font-size: 12.5px;">${escapeHtml(v.accountantName || '')}</div>
        </div>
        <div>
          <div style="font-weight: 800; font-size: 13px;">Quản lý kho</div>
          <div style="font-style: italic; font-size: 11.5px; color: #444;">(Ký, họ tên)</div>
          <div style="margin-top: 48px; font-weight: 700; font-size: 12.5px;">${escapeHtml(v.managerName || '')}</div>
        </div>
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

export async function openAiRestockDraftModal() {
  try {
    showToast('AI đang tính toán tốc độ tiêu thụ và đề xuất nhập kho...', 'info');
    const res = await api('/api/chat/suggest-restock-draft', 'POST', { targetDays: 14, maxItems: 10 });
    const items = res.items || [];

    await openCreateTransactionModal();
    const typeEl = document.getElementById('tx-type');
    if (typeEl) {
      typeEl.value = 'IN';
      onTxTypeChange();
    }

    if (items.length === 0) {
      showToast(res.advice || 'Kho hiện tại chưa có mã nào cần nhập gấp.', 'info');
      return;
    }

    const container = document.getElementById('tx-items-container');
    if (container) container.innerHTML = '';

    let preferredSup = null;
    items.forEach(item => {
      if (!preferredSup && item.preferredSupplierId) preferredSup = item.preferredSupplierId;
      addTxItemRow();
      const rows = document.querySelectorAll('.tx-item-row');
      const row = rows[rows.length - 1];
      if (!row) return;
      const prodSel = row.querySelector('.tx-item-product');
      const qtyInput = row.querySelector('.tx-item-qty');
      const priceInput = row.querySelector('.tx-item-price');
      const noteInput = row.querySelector('.tx-item-note');
      if (prodSel) prodSel.value = String(item.productId);
      if (qtyInput) qtyInput.value = item.suggestedQuantity || 1;
      if (priceInput) priceInput.value = item.suggestedUnitPrice || 0;
      if (noteInput) noteInput.value = item.reason || '';
    });

    if (preferredSup) {
      const supEl = document.getElementById('tx-supplier');
      if (supEl) {
        supEl.value = String(preferredSup);
        onTxPartnerSelectChange();
      }
    }

    const txNoteEl = document.getElementById('tx-note');
    if (txNoteEl && res.advice) {
      txNoteEl.value = `Đề xuất AI: ${res.advice}`;
    }

    recalculateTxTotal();
    showToast(`Đã lập nháp ${items.length} mặt hàng cần nhập (${res.modelUsed || 'AI'})!`, 'success');
  } catch (err) {
    showToast(`Lỗi lập nháp từ AI: ${err.message}`, 'error');
  }
}

export function setupInventoryEvents() {
  document.getElementById('form-transaction')?.addEventListener('submit', async (e) => {
    e.preventDefault();
    const type = document.getElementById('tx-type').value;
    const supVal = document.getElementById('tx-supplier').value;
    const custVal = document.getElementById('tx-customer').value;

    const items = [];
    document.querySelectorAll('.tx-item-row').forEach(row => {
      const prodId = parseInt(row.querySelector('.tx-item-product').value, 10);
      const unit = row.querySelector('.tx-item-unit').value.trim() || 'Cái';
      const qty = parseInt(row.querySelector('.tx-item-qty').value, 10) || 0;
      const unitPrice = parseFloat(row.querySelector('.tx-item-price').value) || 0;
      const itemNote = row.querySelector('.tx-item-note').value.trim() || null;

      if (prodId && qty !== 0) {
        items.push({ productId: prodId, quantity: qty, unit, unitPrice, note: itemNote });
      }
    });

    if (!items.length) {
      showToast('Vui lòng chọn ít nhất 1 mặt hàng hợp lệ!', 'warning');
      return;
    }

    const data = {
      voucherNumber: document.getElementById('tx-voucher-number').value.trim() || null,
      type,
      warehouseName: document.getElementById('tx-warehouse').value.trim() || 'Kho chính',
      supplierId: (type === 'IN' && supVal) ? parseInt(supVal, 10) : null,
      customerId: (type === 'OUT' && custVal) ? parseInt(custVal, 10) : null,
      partnerName: document.getElementById('tx-partner').value.trim() || null,
      delivererName: document.getElementById('tx-deliverer').value.trim() || null,
      warehouseKeeperName: document.getElementById('tx-keeper').value.trim() || null,
      receiverName: document.getElementById('tx-receiver').value.trim() || null,
      accountantName: document.getElementById('tx-accountant').value.trim() || null,
      managerName: document.getElementById('tx-manager').value.trim() || null,
      note: document.getElementById('tx-note').value.trim() || null,
      items
    };

    try {
      const created = await api('/api/InventoryVouchers', 'POST', data);
      showToast(`Lập phiếu kho (${created.voucherNumber}) thành công! Tồn kho đã được cập nhật.`, 'success');
      closeModal('modal-transaction');
      await loadTransactions(true);
      loadProducts(true);
      if (state.currentView === 'dashboard') loadDashboard(true);
      if (created && created.id) {
        viewVoucherDetail(created.id);
      }
    } catch (err) {
      showToast(err.message, 'error');
    }
  });

  function applyVoucherFilters() {
    return loadTransactions(true, 1);
  }

  document.getElementById('search-transaction')?.addEventListener('input', debounce(applyVoucherFilters, 300));
  document.getElementById('inv-date-from')?.addEventListener('change', applyVoucherFilters);
  document.getElementById('inv-date-to')?.addEventListener('change', applyVoucherFilters);

  document.querySelectorAll('#filter-tx-type .btn').forEach(btn => {
    btn.addEventListener('click', () => {
      document.querySelectorAll('#filter-tx-type .btn').forEach(b => b.classList.remove('active'));
      btn.classList.add('active');
      applyVoucherFilters();
    });
  });

  document.getElementById('btn-add-transaction')?.addEventListener('click', openCreateTransactionModal);
  document.getElementById('btn-quick-new-transaction')?.addEventListener('click', openCreateTransactionModal);
  document.getElementById('btn-ai-restock-draft')?.addEventListener('click', openAiRestockDraftModal);

  if (!inventoryCopilotMounted && document.getElementById('inventory-copilot-mount')) {
    inventoryCopilotMounted = true;
    mountCopilotBar('inventory-copilot-mount', {
      module: 'inventory',
      title: 'Cố vấn Xuất - Nhập - Tồn',
      placeholder: 'Hỏi AI về dự báo hết hàng, lịch kiểm kê hoặc phiếu kho...',
      chips: [
        { id: 'restock_forecast', label: '📦 Dự báo đứt hàng & Gợi ý nhập' },
        { id: 'cycle_count_plan', label: '📋 Lịch kiểm kê ưu tiên' },
        { id: 'fefo_dispatch_check', label: '⏳ Nhắc xuất chuẩn FEFO' },
        { id: 'voucher_anomaly', label: '🔍 Soát phiếu bất thường' }
      ],
      getContext: () => {
        const df = document.getElementById('inv-date-from')?.value || null;
        const dt = document.getElementById('inv-date-to')?.value || null;
        const activeType = document.querySelector('#filter-tx-type .btn.active')?.getAttribute('data-type') || 'ALL';
        const list = currentFilteredVouchers.length ? currentFilteredVouchers : (state.vouchers || []);
        const totalMatched = inventoryPageState.totalCount || list.length;
        return {
          entityIds: list.map(v => v.id),
          metricsBadgeText: `${totalMatched} phiếu • Trang ${inventoryPageState.page}/${inventoryPageState.totalPages}`,
          dateFrom: df ? `${df}T00:00:00` : null,
          dateTo: dt ? `${dt}T23:59:59` : null,
          filterSummary: `Loại: ${activeType}${(df || dt) ? ` • ${df || '...'} → ${dt || '...'}` : ''} (${totalMatched} phiếu)`
        };
      },
      onQuickAction: (qa) => {
        if (qa.actionType === 'create_restock_draft') {
          openAiRestockDraftModal();
        } else if (qa.actionType === 'filter_vouchers_in' || qa.actionType === 'filter_vouchers_out') {
          const targetType = qa.actionType === 'filter_vouchers_in' ? 'IN' : 'OUT';
          const btn = document.querySelector(`#filter-tx-type .btn[data-type="${targetType}"]`);
          btn?.click();
        }
      }
    });
  }
}
