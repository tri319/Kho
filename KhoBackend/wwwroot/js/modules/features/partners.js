import { state } from '../core/state.js';
import { api } from '../core/api.js';
import { formatCurrency, formatDate, escapeHtml, debounce } from '../core/utils.js';
import { showToast, openModal, closeModal } from '../core/ui.js';
import { mountCopilotBar } from '../core/ai_copilot.js?v=20261202_v23';

let currentFilteredCustomers = [];
let currentFilteredSuppliers = [];
let customersCopilot = null;
let suppliersCopilot = null;

export async function loadCustomers(force = false) {
  if (state.customers && state.customers.length && !force) {
    applyCustomerFilters();
    return;
  }
  try {
    state.customers = await api('/api/Customers');
    if (!state.orders || !state.orders.length) {
      state.orders = await api('/api/Orders').catch(() => []);
    }
    applyCustomerFilters();
  } catch (err) {
    showToast(`Lỗi tải danh sách khách hàng: ${err.message}`, 'error');
  }
}

export function applyCustomerFilters() {
  const q = (document.getElementById('search-customer')?.value || '').toLowerCase().trim();
  const behavior = document.getElementById('filter-customer-behavior')?.value || 'ALL';
  const dfStr = document.getElementById('cust-date-from')?.value || '';
  const dtStr = document.getElementById('cust-date-to')?.value || '';
  const df = dfStr ? new Date(`${dfStr}T00:00:00`) : null;
  const dt = dtStr ? new Date(`${dtStr}T23:59:59`) : null;
  const now = new Date();

  const orders = state.orders || [];
  const filtered = (state.customers || []).filter(c => {
    const matchQ = !q ||
      (c.name && c.name.toLowerCase().includes(q)) ||
      (c.phone && c.phone.toLowerCase().includes(q)) ||
      (c.email && c.email.toLowerCase().includes(q));
    if (!matchQ) return false;

    const cOrders = orders.filter(o => o.customerId === c.id && o.status !== 'CANCELLED');
    if (behavior === 'NO_ORDERS' && cOrders.length > 0) return false;
    if (behavior === 'ACTIVE_30D' || behavior === 'DORMANT_30D') {
      if (!cOrders.length) return false;
      const latestMs = Math.max(...cOrders.map(o => new Date(o.orderDate).getTime()));
      const daysAgo = (now.getTime() - latestMs) / (1000 * 60 * 60 * 24);
      if (behavior === 'ACTIVE_30D' && daysAgo > 30) return false;
      if (behavior === 'DORMANT_30D' && daysAgo <= 30) return false;
    }

    if (df || dt) {
      const hasInRange = cOrders.some(o => {
        const od = new Date(o.orderDate);
        return (!df || od >= df) && (!dt || od <= dt);
      });
      if (!hasInRange) return false;
    }
    return true;
  });

  currentFilteredCustomers = filtered;
  renderCustomersTable(filtered);
}

export function askCustomerCrmPitch(customerId) {
  const cust = (state.customers || []).find(c => c.id === customerId);
  if (!cust || !customersCopilot) return;
  customersCopilot.runAnalysis({
    taskType: 'single_customer_pitch',
    entityIds: [customerId],
    filterSummary: `Khách hàng: ${cust.name} (${cust.phone || ''})`
  });
}

function renderCustomersTable(customers) {
  const tbody = document.getElementById('table-customers-body');
  if (!tbody) return;
  if (!customers.length) {
    tbody.innerHTML = `<tr><td colspan="7" class="text-center" style="padding: 32px; color: var(--text-muted);">Chưa có khách hàng nào.</td></tr>`;
    return;
  }

  tbody.innerHTML = customers.map(c => `
    <tr>
      <td style="font-family: monospace; font-weight: 700;">#${c.id}</td>
      <td style="font-weight: 600;">${escapeHtml(c.name)}</td>
      <td><span style="font-family: monospace;">${escapeHtml(c.phone)}</span></td>
      <td>${escapeHtml(c.email || '--')}</td>
      <td style="font-size: 13px; color: var(--text-muted); max-width: 250px;">${escapeHtml(c.address || '--')}</td>
      <td style="font-weight: 700; color: var(--obsidian);">${formatCurrency(c.totalPurchased)}</td>
      <td>
        <div style="display: flex; gap: 4px; align-items: center; flex-wrap: nowrap;">
          <button type="button" class="btn btn-secondary btn-sm" onclick="askCustomerCrmPitch(${c.id})" title="AI gợi ý CSKH & tin nhắn chào hàng" style="padding: 4px 8px; font-size: 11.5px; white-space: nowrap;">
            ✨ Gợi ý CSKH
          </button>
          <button class="icon-btn" onclick="openCustomerHistory(${c.id})" title="Lịch sử giao dịch & đối soát công nợ">
            <i class="fa-solid fa-clock-rotate-left"></i>
          </button>
          <button class="icon-btn" onclick="openEditCustomerModal(${c.id})" title="Sửa"><i class="fa-solid fa-pen"></i></button>
          <button class="icon-btn danger" onclick="deleteCustomer(${c.id})" title="Xóa"><i class="fa-solid fa-trash"></i></button>
        </div>
      </td>
    </tr>
  `).join('');
}

export async function openCustomerHistory(customerId) {
  const cust = state.customers.find(c => c.id === customerId);
  if (!cust) return;

  if (!state.orders || state.orders.length === 0) {
    state.orders = await api('/api/Orders');
  }

  const custOrders = state.orders.filter(o => o.customerId === customerId);
  const validOrders = custOrders.filter(o => o.status !== 'CANCELLED');
  const totalPurchased = validOrders.reduce((sum, o) => sum + (o.totalAmount || 0), 0);
  const totalPaid = validOrders.reduce((sum, o) => {
    const paid = o.paidAmount != null ? o.paidAmount : (o.status === 'COMPLETED' ? o.totalAmount : 0);
    return sum + paid;
  }, 0);
  const totalDebt = Math.max(0, totalPurchased - totalPaid);

  document.getElementById('cust-history-name').textContent = `Lịch Sử Giao Dịch: ${cust.name}`;
  document.getElementById('cust-history-phone-email').textContent = `${cust.phone || ''} ${cust.email ? '• ' + cust.email : ''} ${cust.address ? '• ' + cust.address : ''}`;
  document.getElementById('cust-history-total').textContent = formatCurrency(totalPurchased);
  document.getElementById('cust-history-paid').textContent = formatCurrency(totalPaid);
  document.getElementById('cust-history-debt').textContent = formatCurrency(totalDebt);

  const tbody = document.getElementById('table-cust-history-body');
  if (!custOrders.length) {
    tbody.innerHTML = `<tr><td colspan="7" class="text-center" style="padding: 24px; color: var(--text-muted);">Khách hàng chưa phát sinh đơn hàng nào.</td></tr>`;
  } else {
    tbody.innerHTML = custOrders.map(o => {
      const paid = o.paidAmount != null ? o.paidAmount : (o.status === 'COMPLETED' ? o.totalAmount : 0);
      const debt = Math.max(0, o.totalAmount - paid);
      const stBadge = o.status === 'COMPLETED' ? '<span class="badge badge-success">Hoàn thành</span>' :
                    o.status === 'SHIPPED' ? '<span class="badge badge-primary">Đang giao</span>' :
                    o.status === 'PROCESSING' ? '<span class="badge badge-info" style="background: rgba(30,144,255,0.15); color: #1E90FF;">Chuẩn bị</span>' :
                    o.status === 'PENDING' ? '<span class="badge badge-warning">Chờ xử lý</span>' :
                    '<span class="badge badge-danger">Đã hủy</span>';

      return `
        <tr>
          <td style="font-family: monospace; font-weight: 700;">#${o.id}</td>
          <td style="font-size: 13px;">${formatDate(o.orderDate)}</td>
          <td style="font-weight: 700;">${formatCurrency(o.totalAmount)}</td>
          <td style="color: var(--success); font-weight: 600;">${formatCurrency(paid)}</td>
          <td>${debt > 0.01 ? `<span class="badge-debt">${formatCurrency(debt)}</span>` : `<span class="badge-paid">0 ₫</span>`}</td>
          <td>${stBadge}</td>
          <td>
            <button class="btn btn-secondary btn-sm" onclick="closeModal('modal-customer-history'); viewOrderDetail(${o.id});" title="Chi tiết đơn">
              <i class="fa-solid fa-eye"></i> Xem
            </button>
          </td>
        </tr>
      `;
    }).join('');
  }

  openModal('modal-customer-history');
}

export function openAddCustomerModal() {
  document.getElementById('modal-customer-title').textContent = 'Thêm Khách Hàng Mới';
  document.getElementById('form-customer').reset();
  document.getElementById('cust-id').value = '';
  openModal('modal-customer');
}

export function openEditCustomerModal(id) {
  const cust = state.customers.find(c => c.id === id);
  if (!cust) return;

  document.getElementById('modal-customer-title').textContent = 'Chỉnh Sửa Khách Hàng';
  document.getElementById('cust-id').value = cust.id;
  document.getElementById('cust-name').value = cust.name;
  document.getElementById('cust-phone').value = cust.phone;
  document.getElementById('cust-email').value = cust.email || '';
  document.getElementById('cust-address').value = cust.address || '';
  openModal('modal-customer');
}

export async function deleteCustomer(id) {
  if (!confirm('Bạn có chắc chắn muốn xóa khách hàng này?')) return;
  try {
    await api(`/api/Customers/${id}`, 'DELETE');
    showToast('Đã xóa khách hàng thành công.', 'success');
    loadCustomers(true);
  } catch (err) {
    showToast(`Không thể xóa khách hàng: ${err.message}`, 'error');
  }
}

export async function loadSuppliers(force = false) {
  if (state.suppliers && state.suppliers.length && !force) {
    applySupplierFilters();
    return;
  }
  try {
    state.suppliers = await api('/api/Suppliers');
    applySupplierFilters();
  } catch (err) {
    showToast(`Lỗi tải nhà cung cấp: ${err.message}`, 'error');
  }
}

export function applySupplierFilters() {
  const q = (document.getElementById('search-supplier')?.value || '').toLowerCase().trim();
  const dfStr = document.getElementById('sup-date-from')?.value || '';
  const dtStr = document.getElementById('sup-date-to')?.value || '';
  const df = dfStr ? new Date(`${dfStr}T00:00:00`) : null;
  const dt = dtStr ? new Date(`${dtStr}T23:59:59`) : null;

  const vouchers = state.vouchers || [];
  const filtered = (state.suppliers || []).filter(s => {
    const matchQ = !q ||
      (s.name && s.name.toLowerCase().includes(q)) ||
      (s.phone && s.phone.toLowerCase().includes(q)) ||
      (s.email && s.email.toLowerCase().includes(q));
    if (!matchQ) return false;

    if (df || dt) {
      const hasInRange = vouchers.some(v => {
        if (v.type !== 'IN' || v.supplierId !== s.id) return false;
        const vd = new Date(v.voucherDate);
        return (!df || vd >= df) && (!dt || vd <= dt);
      });
      if (!hasInRange) return false;
    }
    return true;
  });

  currentFilteredSuppliers = filtered;
  renderSuppliersTable(filtered);
}

export function draftSupplierPurchaseOrder(supplierId) {
  const sup = (state.suppliers || []).find(s => s.id === supplierId);
  if (!sup || !suppliersCopilot) return;
  suppliersCopilot.runAnalysis({
    taskType: 'draft_purchase_order',
    entityIds: [supplierId],
    filterSummary: `Soạn đơn đặt hàng NCC: ${sup.name}`
  });
}

function renderSuppliersTable(suppliers) {
  const tbody = document.getElementById('table-suppliers-body');
  if (!tbody) return;
  if (!suppliers.length) {
    tbody.innerHTML = `<tr><td colspan="6" class="text-center" style="padding: 32px; color: var(--text-muted);">Chưa có nhà cung cấp nào.</td></tr>`;
    return;
  }

  tbody.innerHTML = suppliers.map(s => `
    <tr>
      <td style="font-family: monospace; font-weight: 700;">#${s.id}</td>
      <td style="font-weight: 600;">${escapeHtml(s.name)}</td>
      <td><span style="font-family: monospace;">${escapeHtml(s.phone)}</span></td>
      <td>${escapeHtml(s.email || '--')}</td>
      <td style="font-size: 13px; color: var(--text-muted); max-width: 280px;">${escapeHtml(s.address || '--')}</td>
      <td>
        <div style="display: flex; gap: 4px; align-items: center; flex-wrap: nowrap;">
          <button type="button" class="btn btn-secondary btn-sm" onclick="draftSupplierPurchaseOrder(${s.id})" title="AI soạn đơn đặt hàng gửi Zalo/Email" style="padding: 4px 8px; font-size: 11.5px; white-space: nowrap;">
            ✨ Soạn đơn đặt
          </button>
          <button class="icon-btn" onclick="openEditSupplierModal(${s.id})" title="Sửa"><i class="fa-solid fa-pen"></i></button>
          <button class="icon-btn danger" onclick="deleteSupplier(${s.id})" title="Xóa"><i class="fa-solid fa-trash"></i></button>
        </div>
      </td>
    </tr>
  `).join('');
}

export function openAddSupplierModal() {
  document.getElementById('modal-supplier-title').textContent = 'Thêm Nhà Cung Cấp Mới';
  document.getElementById('form-supplier').reset();
  document.getElementById('sup-id').value = '';
  openModal('modal-supplier');
}

export function openEditSupplierModal(id) {
  const sup = state.suppliers.find(s => s.id === id);
  if (!sup) return;

  document.getElementById('modal-supplier-title').textContent = 'Chỉnh Sửa Nhà Cung Cấp';
  document.getElementById('sup-id').value = sup.id;
  document.getElementById('sup-name').value = sup.name;
  document.getElementById('sup-phone').value = sup.phone;
  document.getElementById('sup-email').value = sup.email || '';
  document.getElementById('sup-address').value = sup.address || '';
  openModal('modal-supplier');
}

export async function deleteSupplier(id) {
  if (!confirm('Bạn có chắc chắn muốn xóa nhà cung cấp này?')) return;
  try {
    await api(`/api/Suppliers/${id}`, 'DELETE');
    showToast('Đã xóa nhà cung cấp thành công.', 'success');
    loadSuppliers(true);
  } catch (err) {
    showToast(`Không thể xóa NCC: ${err.message}`, 'error');
  }
}

export function setupPartnerEvents() {
  document.getElementById('form-customer')?.addEventListener('submit', async (e) => {
    e.preventDefault();
    const id = document.getElementById('cust-id').value;
    const data = {
      name: document.getElementById('cust-name').value.trim(),
      phone: document.getElementById('cust-phone').value.trim(),
      email: document.getElementById('cust-email').value.trim() || null,
      address: document.getElementById('cust-address').value.trim() || null
    };

    try {
      if (id) {
        data.id = parseInt(id, 10);
        await api(`/api/Customers/${id}`, 'PUT', data);
        showToast('Cập nhật khách hàng thành công!', 'success');
      } else {
        await api('/api/Customers', 'POST', data);
        showToast('Thêm khách hàng mới thành công!', 'success');
      }
      closeModal('modal-customer');
      loadCustomers(true);
    } catch (err) {
      showToast(err.message, 'error');
    }
  });

  document.getElementById('form-supplier')?.addEventListener('submit', async (e) => {
    e.preventDefault();
    const id = document.getElementById('sup-id').value;
    const data = {
      name: document.getElementById('sup-name').value.trim(),
      phone: document.getElementById('sup-phone').value.trim(),
      email: document.getElementById('sup-email').value.trim() || null,
      address: document.getElementById('sup-address').value.trim() || null
    };

    try {
      if (id) {
        data.id = parseInt(id, 10);
        await api(`/api/Suppliers/${id}`, 'PUT', data);
        showToast('Cập nhật nhà cung cấp thành công!', 'success');
      } else {
        await api('/api/Suppliers', 'POST', data);
        showToast('Thêm nhà cung cấp mới thành công!', 'success');
      }
      closeModal('modal-supplier');
      loadSuppliers(true);
    } catch (err) {
      showToast(err.message, 'error');
    }
  });

  document.getElementById('search-customer')?.addEventListener('input', debounce(applyCustomerFilters, 150));
  document.getElementById('filter-customer-behavior')?.addEventListener('change', applyCustomerFilters);
  document.getElementById('cust-date-from')?.addEventListener('change', applyCustomerFilters);
  document.getElementById('cust-date-to')?.addEventListener('change', applyCustomerFilters);

  document.getElementById('search-supplier')?.addEventListener('input', debounce(applySupplierFilters, 150));
  document.getElementById('sup-date-from')?.addEventListener('change', applySupplierFilters);
  document.getElementById('sup-date-to')?.addEventListener('change', applySupplierFilters);

  if (!customersCopilot && document.getElementById('customers-copilot-mount')) {
    customersCopilot = mountCopilotBar('customers-copilot-mount', {
      module: 'customers',
      title: 'Cố vấn CRM & Chăm sóc Khách hàng',
      placeholder: 'Hỏi AI về phân nhóm VIP, khách ngủ đông hoặc tin nhắn CSKH...',
      chips: [
        { id: 'rfm_segmentation', label: '👑 Phân nhóm VIP & Ngủ đông' },
        { id: 'winback_campaign', label: '💌 Kịch bản kéo khách quay lại' },
        { id: 'vip_care', label: '🎁 Chính sách ưu đãi VIP' }
      ],
      getContext: () => {
        const df = document.getElementById('cust-date-from')?.value || null;
        const dt = document.getElementById('cust-date-to')?.value || null;
        const behavior = document.getElementById('filter-customer-behavior')?.value || 'ALL';
        const list = currentFilteredCustomers.length ? currentFilteredCustomers : (state.customers || []);
        return {
          entityIds: list.map(c => c.id),
          dateFrom: df ? `${df}T00:00:00` : null,
          dateTo: dt ? `${dt}T23:59:59` : null,
          filterSummary: `Nhóm: ${behavior}${(df || dt) ? ` • ${df || '...'} → ${dt || '...'}` : ''}`
        };
      }
    });
  }

  if (!suppliersCopilot && document.getElementById('suppliers-copilot-mount')) {
    suppliersCopilot = mountCopilotBar('suppliers-copilot-mount', {
      module: 'suppliers',
      title: 'Cố vấn Thu mua & Nhà cung cấp',
      placeholder: 'Hỏi AI về hiệu quả NCC, đàm phán chiết khấu hoặc soạn đơn đặt hàng...',
      chips: [
        { id: 'supplier_scorecard', label: '🏆 Đánh giá hiệu quả NCC' },
        { id: 'price_negotiation', label: '🤝 Gợi ý đàm phán chiết khấu' },
        { id: 'draft_purchase_order', label: '📝 Soạn đơn đặt hàng (Zalo/Email)' },
        { id: 'diversify_risk', label: '🛡️ Cảnh báo phụ thuộc nguồn cung' }
      ],
      getContext: () => {
        const df = document.getElementById('sup-date-from')?.value || null;
        const dt = document.getElementById('sup-date-to')?.value || null;
        const list = currentFilteredSuppliers.length ? currentFilteredSuppliers : (state.suppliers || []);
        return {
          entityIds: list.map(s => s.id),
          dateFrom: df ? `${df}T00:00:00` : null,
          dateTo: dt ? `${dt}T23:59:59` : null,
          filterSummary: `${list.length} NCC${(df || dt) ? ` • ${df || '...'} → ${dt || '...'}` : ''}`
        };
      }
    });
  }

  document.getElementById('btn-add-customer')?.addEventListener('click', openAddCustomerModal);
  document.getElementById('btn-add-supplier')?.addEventListener('click', openAddSupplierModal);
}
