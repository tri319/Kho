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

export function registerViewLoaders(loaders) {
  Object.assign(viewLoaders, loaders);
}

export function switchView(viewName) {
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
