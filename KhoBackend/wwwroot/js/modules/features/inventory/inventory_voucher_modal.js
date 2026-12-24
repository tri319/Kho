import { state } from '../../core/state.js';
import { api, createIdempotencyKey } from '../../core/api.js';
import { formatCurrency, escapeHtml } from '../../core/utils.js';
import { showToast, openModal, closeModal } from '../../core/ui.js';
import { loadProducts } from '../products.js?v=20261225_v33';
import { loadDashboard } from '../dashboard.js?v=20261225_v33';
import { normalizeAndValidateVoucherPayload } from './inventory_helpers.js';
import { loadTransactions, viewVoucherDetail } from './inventory_list.js';

let txItemRowCounter = 0;
let voucherDropdownSuppliers = [];
let voucherDropdownCustomers = [];
let voucherDropdownProducts = [];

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

async function ensureInventoryModalOptions() {
  try {
    const [suppliers, customers, products] = await Promise.all([
      fetchAllPagedOptions('/api/Suppliers/paged'),
      fetchAllPagedOptions('/api/Customers/paged'),
      fetchAllPagedOptions('/api/Products/paged')
    ]);
    voucherDropdownSuppliers = suppliers.length ? suppliers : (state.suppliers || []);
    voucherDropdownCustomers = customers.length ? customers : (state.customers || []);
    voucherDropdownProducts = products.length ? products : (state.products || []);
  } catch {
    voucherDropdownSuppliers = state.suppliers || [];
    voucherDropdownCustomers = state.customers || [];
    voucherDropdownProducts = state.products || [];
  }
}

export async function openCreateTransactionModal() {
  document.getElementById('form-transaction').reset();
  document.getElementById('tx-warehouse').value = 'Kho chính';
  document.getElementById('tx-keeper').value = state.user?.name || 'Nguyễn Văn Kho';
  document.getElementById('tx-manager').value = '';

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

export async function handleCreateVoucherSubmit(e) {
  e.preventDefault();

  const rawItems = [];
  document.querySelectorAll('.tx-item-row').forEach(row => {
    rawItems.push({
      productId: row.querySelector('.tx-item-product').value,
      unit: row.querySelector('.tx-item-unit').value,
      quantity: row.querySelector('.tx-item-qty').value,
      unitPrice: row.querySelector('.tx-item-price').value,
      note: row.querySelector('.tx-item-note').value
    });
  });

  const validation = normalizeAndValidateVoucherPayload({
    type: document.getElementById('tx-type').value,
    voucherNumber: document.getElementById('tx-voucher-number').value,
    warehouseName: document.getElementById('tx-warehouse').value,
    supplierId: document.getElementById('tx-supplier').value,
    customerId: document.getElementById('tx-customer').value,
    partnerName: document.getElementById('tx-partner').value,
    delivererName: document.getElementById('tx-deliverer').value,
    warehouseKeeperName: document.getElementById('tx-keeper').value,
    receiverName: document.getElementById('tx-receiver').value,
    accountantName: document.getElementById('tx-accountant').value,
    managerName: document.getElementById('tx-manager').value,
    note: document.getElementById('tx-note').value,
    items: rawItems
  });

  if (!validation.ok) {
    showToast(validation.error, 'warning');
    return;
  }

  const idempotencyKey = createIdempotencyKey();
  try {
    const created = await api('/api/InventoryVouchers', 'POST', validation.payload, {
      'Idempotency-Key': idempotencyKey
    });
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
}
