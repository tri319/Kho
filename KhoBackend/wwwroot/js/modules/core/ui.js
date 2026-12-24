import { state } from './state.js';
import { escapeHtml } from './utils.js';

export function showToast(message, type = 'info') {
  const container = document.getElementById('toast-container');
  if (!container) return;

  const toast = document.createElement('div');
  toast.className = `toast ${type}`;

  let icon = 'fa-circle-info';
  if (type === 'success') icon = 'fa-circle-check';
  if (type === 'error') icon = 'fa-circle-exclamation';
  if (type === 'warning') icon = 'fa-triangle-exclamation';

  toast.innerHTML = `
    <i class="fa-solid ${icon}" style="font-size: 18px;"></i>
    <div style="flex: 1;">${escapeHtml(message)}</div>
    <button style="background:none;border:none;color:var(--text-light);cursor:pointer;" onclick="this.parentElement.remove()">
      <i class="fa-solid fa-xmark"></i>
    </button>
  `;

  container.appendChild(toast);
  setTimeout(() => {
    toast.style.opacity = '0';
    toast.style.transform = 'translateX(100%)';
    setTimeout(() => toast.remove(), 300);
  }, 4000);
}

export function openModal(modalId) {
  const modal = document.getElementById(modalId);
  if (modal) modal.classList.add('active');
}

export function closeModal(modalId) {
  const modal = document.getElementById(modalId);
  if (modal) modal.classList.remove('active');
}

export function setLeftDrawerOpen(isOpen) {
  const drawer = document.getElementById('left-glass-drawer');
  const backdrop = document.getElementById('left-drawer-backdrop');
  const toggleBtn = document.getElementById('btn-toggle-left-drawer');
  const toggleIcon = document.getElementById('left-drawer-toggle-icon');

  if (!drawer || !backdrop) return;

  drawer.classList.toggle('active', isOpen);
  backdrop.classList.toggle('active', isOpen);
  drawer.setAttribute('aria-hidden', String(!isOpen));

  if (toggleBtn) {
    toggleBtn.classList.toggle('is-open', isOpen);
    toggleBtn.setAttribute('aria-expanded', String(isOpen));
  }
  if (toggleIcon) {
    toggleIcon.className = isOpen ? 'fa-solid fa-xmark' : 'fa-solid fa-bars';
  }
}

export function toggleLeftDrawer() {
  const drawer = document.getElementById('left-glass-drawer');
  const isCurrentlyOpen = drawer?.classList.contains('active');
  setLeftDrawerOpen(!isCurrentlyOpen);
}

export function openLeftDrawer() {
  setLeftDrawerOpen(true);
}

export function closeLeftDrawer() {
  setLeftDrawerOpen(false);
}

export function syncDrawerBadges() {
  const prodCount = document.getElementById('sidebar-products-count')?.textContent;
  const drawerProd = document.getElementById('drawer-products-count');
  if (drawerProd && prodCount != null) drawerProd.textContent = prodCount;

  const pendingOrders = document.getElementById('sidebar-orders-pending')?.textContent;
  const drawerPending = document.getElementById('drawer-orders-pending');
  if (drawerPending && pendingOrders != null) drawerPending.textContent = pendingOrders;
}

const viewLoaders = {};
const PRIVILEGED_VIEWS = new Set(['reports', 'users']);

export function registerViewLoaders(loaders) {
  Object.assign(viewLoaders, loaders);
}

export function switchView(viewName) {
  const role = String(state.user?.role || '').toLowerCase();
  const canManage = role === 'admin' || role === 'manager';
  if (PRIVILEGED_VIEWS.has(viewName) && !canManage) {
    viewName = 'dashboard';
  }

  state.currentView = viewName;

  document.querySelectorAll('.nav-link').forEach(link => {
    link.classList.toggle('active', link.getAttribute('data-view') === viewName);
  });
  document.querySelectorAll('.drawer-nav-item[data-view]').forEach(item => {
    item.classList.toggle('active', item.getAttribute('data-view') === viewName);
  });

  document.querySelectorAll('.view-section').forEach(sec => {
    sec.classList.remove('active');
  });

  const targetSection = document.getElementById(`view-${viewName}`);
  if (targetSection) {
    targetSection.classList.add('active');
  }

  const titleMap = {
    dashboard: 'Tổng Quan Hoạt Động & Báo Cáo Doanh Nghiệp',
    reports: 'Phân Tích Doanh Thu & Báo Cáo Tài Chính Kho',
    products: 'Quản Lý Sản Phẩm & Tồn Kho Chi Tiết',
    inventory: 'Sổ Cái Lịch Sử Giao Dịch Xuất - Nhập - Tồn',
    orders: 'Quản Lý Đơn Hàng & Bán Hàng Trực Tuyến',
    customers: 'Hồ Sơ & Danh Sách Khách Hàng',
    suppliers: 'Mạng Lưới Đối Tác & Nhà Cung Cấp Hàng Hóa',
    categories: 'Danh Mục Ngành Hàng & Phân Loại Sản Phẩm',
    users: 'Quản Trị Người Dùng & Phân Quyền Hệ Thống'
  };
  const pageTitleEl = document.getElementById('page-title');
  if (pageTitleEl) {
    pageTitleEl.textContent = titleMap[viewName] || 'Quản Trị Kho';
  }

  const loader = viewLoaders[viewName];
  if (typeof loader === 'function') {
    loader();
  }
}

function buildPaginationPages(currentPage, totalPages) {
  if (totalPages <= 7) {
    return Array.from({ length: totalPages }, (_, i) => i + 1);
  }
  const pages = [1];
  const left = Math.max(2, currentPage - 1);
  const right = Math.min(totalPages - 1, currentPage + 1);
  if (left > 2) pages.push('...');
  for (let p = left; p <= right; p += 1) pages.push(p);
  if (right < totalPages - 1) pages.push('...');
  pages.push(totalPages);
  return pages;
}

/**
 * Renders a shared Glassmorphism pagination bar into `containerId`.
 */
export function renderPaginationBar(
  containerId,
  pagedMeta,
  onPageChange,
  onPageSizeChange,
  options = {}
) {
  const container = document.getElementById(containerId);
  if (!container) return;

  const page = Math.max(1, Number(pagedMeta?.page) || 1);
  const pageSize = Math.max(1, Number(pagedMeta?.pageSize) || 20);
  const totalCount = Math.max(0, Number(pagedMeta?.totalCount) || 0);
  const totalPages = Math.max(1, Number(pagedMeta?.totalPages) || 1);
  const hasPrev = Boolean(pagedMeta?.hasPreviousPage ?? (page > 1));
  const hasNext = Boolean(pagedMeta?.hasNextPage ?? (page < totalPages && totalCount > 0));
  const sizeOptions = Array.isArray(options.pageSizeOptions) && options.pageSizeOptions.length
    ? options.pageSizeOptions
    : [12, 24, 48];
  const unitLabel = escapeHtml(options.unitLabel || 'mục');

  if (totalCount === 0) {
    container.innerHTML = '';
    return;
  }

  const start = (page - 1) * pageSize + 1;
  const end = Math.min(page * pageSize, totalCount);
  const tokens = buildPaginationPages(page, totalPages);

  const pageButtonsHtml = tokens.map(token => {
    if (token === '...') {
      return '<span class="khoxr-pg-ellipsis" aria-hidden="true">…</span>';
    }
    const activeClass = token === page ? ' active' : '';
    const ariaCurrent = token === page ? ' aria-current="page"' : '';
    return `<button type="button" class="khoxr-pg-btn${activeClass}" data-pg="${token}"${ariaCurrent}>${token}</button>`;
  }).join('');

  const selectHtml = typeof onPageSizeChange === 'function'
    ? `
      <label class="khoxr-pg-size-wrap">
        <span>Hiển thị</span>
        <select class="khoxr-pg-size-select" aria-label="Số mục mỗi trang">
          ${sizeOptions.map(size => `<option value="${Number(size)}"${Number(size) === pageSize ? ' selected' : ''}>${Number(size)} / trang</option>`).join('')}
        </select>
      </label>
    `
    : '';

  container.innerHTML = `
    <div class="khoxr-pagination-bar" role="navigation" aria-label="Phân trang dữ liệu">
      <div class="khoxr-pg-info">
        Hiển thị <strong>${start}–${end}</strong> trong tổng số <strong>${totalCount}</strong> ${unitLabel}
      </div>
      <div class="khoxr-pg-controls">
        ${selectHtml}
        <div class="khoxr-pg-buttons">
          <button type="button" class="khoxr-pg-btn khoxr-pg-nav" data-pg="${page - 1}" ${hasPrev ? '' : 'disabled'}>‹ Trước</button>
          ${pageButtonsHtml}
          <button type="button" class="khoxr-pg-btn khoxr-pg-nav" data-pg="${page + 1}" ${hasNext ? '' : 'disabled'}>Sau ›</button>
        </div>
      </div>
    </div>
  `;

  container.querySelectorAll('.khoxr-pg-btn[data-pg]').forEach(btn => {
    btn.addEventListener('click', () => {
      if (btn.disabled) return;
      const targetPage = Number(btn.getAttribute('data-pg'));
      if (Number.isFinite(targetPage) && targetPage >= 1 && targetPage <= totalPages && targetPage !== page) {
        onPageChange?.(targetPage);
      }
    });
  });

  const sizeSelect = container.querySelector('.khoxr-pg-size-select');
  if (sizeSelect && typeof onPageSizeChange === 'function') {
    sizeSelect.addEventListener('change', (e) => {
      const nextSize = Number(e.target.value);
      if (Number.isFinite(nextSize) && nextSize >= 1) {
        onPageSizeChange(nextSize);
      }
    });
  }
}
