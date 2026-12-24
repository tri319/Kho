import { state } from '../../core/state.js';
import { api } from '../../core/api.js';
import { formatCurrency, formatDate, escapeHtml, downloadCsvFile } from '../../core/utils.js';
import { showToast, renderPaginationBar } from '../../core/ui.js';
import { buildOrdersPagedQuery, computeOrderDebtMetrics } from './orders_helpers.js';

let currentFilteredOrders = [];
let orderPageState = {
  page: 1,
  pageSize: 20,
  totalCount: 0,
  totalPages: 1,
  hasPreviousPage: false,
  hasNextPage: false,
  summary: null
};

export function getCurrentFilteredOrders() {
  return currentFilteredOrders;
}

export function getOrderPageState() {
  return orderPageState;
}

function readDomOrderFilterParams(page) {
  return buildOrdersPagedQuery({
    page,
    pageSize: orderPageState.pageSize || 20,
    status: document.getElementById('filter-order-status')?.value || 'ALL',
    debtFilter: document.getElementById('filter-order-debt')?.value || 'ALL',
    search: document.getElementById('search-orders')?.value || '',
    dateFrom: document.getElementById('ord-date-from')?.value || '',
    dateTo: document.getElementById('ord-date-to')?.value || ''
  });
}

export async function resolveOrderById(orderId) {
  const cached = currentFilteredOrders.find(o => o.id === orderId) || (state.orders || []).find(o => o.id === orderId);
  if (cached) return cached;
  try {
    return await api(`/api/Orders/${orderId}`);
  } catch {
    return null;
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

  const { queryString, debtFilter, status } = readDomOrderFilterParams(targetPage);

  try {
    const res = await api(`/api/Orders/paged?${queryString}`);
    let items = Array.isArray(res?.items) ? res.items : [];

    if (debtFilter !== 'ALL' && !(status === 'ALL' && debtFilter === 'DEBT')) {
      items = items.filter(o => {
        const { paid, debt } = computeOrderDebtMetrics(o);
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
    const { paid, debt } = computeOrderDebtMetrics(o);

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

export async function exportOrdersCsvWeb() {
  try {
    const allOrders = [];
    for (let page = 1; page <= 100; page++) {
      const res = await api(`/api/Orders/paged?page=${page}&pageSize=100&status=ALL`);
      const items = Array.isArray(res?.items) ? res.items : [];
      allOrders.push(...items);
      if (!res?.hasNextPage || items.length === 0) break;
    }
    if (!allOrders.length) {
      showToast('Chưa có đơn hàng nào để xuất CSV!', 'warning');
      return;
    }
    const rows = [['Mã đơn', 'Khách hàng', 'Ngày đặt', 'Nhân viên', 'Trạng thái', 'Tổng tiền', 'Đã trả hàng', 'Đã thanh toán', 'Còn nợ']];
    allOrders.forEach(o => {
      const { returnedSum, paid, debt } = computeOrderDebtMetrics(o);
      rows.push([
        `#${o.id}`,
        o.customer ? o.customer.name : `Khách #${o.customerId}`,
        formatDate(o.orderDate),
        o.createdByName || 'Hệ thống',
        o.status,
        o.totalAmount || 0,
        returnedSum,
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
