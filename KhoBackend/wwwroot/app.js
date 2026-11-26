/**
 * KHO PRO - Enterprise Warehouse & Inventory Management System
 * Single Page Web Application Logic
 */

// ==========================================
// 1. CONFIGURATION & STATE
// ==========================================
const API_BASE = window.location.origin.includes('5187') 
  ? window.location.origin 
  : 'http://localhost:5187';

const state = {
  token: localStorage.getItem('kho_jwt_token') || '',
  user: JSON.parse(localStorage.getItem('kho_user') || 'null'),
  currentView: 'dashboard',
  products: [],
  categories: [],
  suppliers: [],
  customers: [],
  orders: [],
  transactions: [],
  vouchers: [],
  users: [],
  overview: null,
  chartRevenue: null,
  chartCategory: null
};

// Global Chart.js typography
if (window.Chart) {
  Chart.defaults.font.family = "'Be Vietnam Pro', -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, sans-serif";
}

// Currency formatter
const formatCurrency = (val) => {
  return new Intl.NumberFormat('vi-VN', { style: 'currency', currency: 'VND' }).format(val || 0);
};

// Date formatter
const formatDate = (isoString) => {
  if (!isoString) return '--';
  try {
    const d = new Date(isoString);
    return d.toLocaleString('vi-VN', {
      day: '2-digit', month: '2-digit', year: 'numeric',
      hour: '2-digit', minute: '2-digit'
    });
  } catch {
    return isoString;
  }
};

// HTML escape helper
function escapeHtml(str) {
  if (str == null) return '';
  return String(str)
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;')
    .replace(/'/g, '&#39;');
}

// ==========================================
// 2. HTTP API CLIENT
// ==========================================
async function api(endpoint, method = 'GET', data = null) {
  const headers = { 'Content-Type': 'application/json' };
  if (state.token) {
    headers['Authorization'] = `Bearer ${state.token}`;
  }

  const options = { method, headers };
  if (data) {
    options.body = JSON.stringify(data);
  }

  try {
    const res = await fetch(`${API_BASE}${endpoint}`, options);

    if (res.status === 401) {
      handleUnauthorized();
      throw new Error('Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.');
    }

    const text = await res.text();
    let json = null;
    try { json = text ? JSON.parse(text) : null; } catch { json = text; }

    if (!res.ok) {
      const errMsg = (json && json.message) || `Lỗi máy chủ (${res.status})`;
      throw new Error(errMsg);
    }

    return json;
  } catch (err) {
    console.error(`API Error [${method} ${endpoint}]:`, err);
    throw err;
  }
}

// Toast Notifications
function showToast(message, type = 'info') {
  const container = document.getElementById('toast-container');
  const toast = document.createElement('div');
  toast.className = `toast ${type}`;

  let icon = 'fa-circle-info';
  if (type === 'success') icon = 'fa-circle-check';
  if (type === 'error') icon = 'fa-circle-exclamation';
  if (type === 'warning') icon = 'fa-triangle-exclamation';

  toast.innerHTML = `
    <i class="fa-solid ${icon}" style="font-size: 18px;"></i>
    <div style="flex: 1;">${message}</div>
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

// ==========================================
// 3. INITIALIZATION & AUTHENTICATION
// ==========================================
document.addEventListener('DOMContentLoaded', () => {
  setupNavigation();
  setupEventListeners();

  if (!state.token || !state.user) {
    openModal('modal-login');
  } else {
    updateUserUI();
    initializeApp();
  }
});

function handleUnauthorized() {
  state.token = '';
  state.user = null;
  localStorage.removeItem('kho_jwt_token');
  localStorage.removeItem('kho_user');
  updateUserUI();
  openModal('modal-login');
}

function updateUserUI() {
  const nameEl = document.getElementById('sidebar-user-name');
  const roleEl = document.getElementById('sidebar-user-role');
  const avatarEl = document.getElementById('sidebar-user-avatar');

  const drawerNameEl = document.getElementById('drawer-user-name');
  const drawerEmailEl = document.getElementById('drawer-user-email');
  const drawerAvatarEl = document.getElementById('drawer-user-avatar');
  const drawerRolePill = document.getElementById('drawer-user-role-pill');
  const drawerRoleText = document.getElementById('drawer-user-role-text');

  if (state.user) {
    const displayName = state.user.name || state.user.fullName || 'Người dùng';
    const role = state.user.role || 'Employee';
    const isAdmin = String(role).toLowerCase() === 'admin';
    const initial2 = displayName.substring(0, 2).toUpperCase();
    const initial1 = displayName.substring(0, 1).toUpperCase();

    if (nameEl) nameEl.textContent = displayName;
    if (roleEl) roleEl.textContent = role;
    if (avatarEl) avatarEl.textContent = initial2;

    if (drawerNameEl) drawerNameEl.textContent = displayName;
    if (drawerEmailEl) drawerEmailEl.textContent = state.user.email || '';
    if (drawerAvatarEl) drawerAvatarEl.textContent = initial1;
    if (drawerRoleText) drawerRoleText.textContent = isAdmin ? 'Admin' : 'Nhân viên';
    if (drawerRolePill) {
      drawerRolePill.classList.toggle('staff', !isAdmin);
      const icon = drawerRolePill.querySelector('i');
      if (icon) {
        icon.className = isAdmin ? 'fa-solid fa-shield-halved' : 'fa-solid fa-id-badge';
      }
    }
  } else {
    if (nameEl) nameEl.textContent = 'Chưa đăng nhập';
    if (roleEl) roleEl.textContent = 'Guest';
    if (avatarEl) avatarEl.textContent = '--';

    if (drawerNameEl) drawerNameEl.textContent = 'Chưa đăng nhập';
    if (drawerEmailEl) drawerEmailEl.textContent = 'Vui lòng đăng nhập';
    if (drawerAvatarEl) drawerAvatarEl.textContent = '?';
    if (drawerRoleText) drawerRoleText.textContent = 'Khách';
    if (drawerRolePill) drawerRolePill.classList.add('staff');
  }
}

async function initializeApp(force = false) {
  try {
    document.getElementById('server-status').innerHTML = `
      <span class="status-dot"></span>
      <span>Hệ Thống Sẵn Sàng (API Online)</span>
    `;

    // Load initial reference data & overview in parallel (Tải song song siêu tốc)
    await Promise.all([
      loadCategories(force),
      loadSuppliers(force),
      loadCustomers(force),
      loadDashboard(force)
    ]);

    // Switch to active view (Hiển thị tức thì từ bộ nhớ đệm)
    switchView(state.currentView);
  } catch (err) {
    console.warn('Initial load warning:', err.message);
  }
}

// ==========================================
// 4. NAVIGATION, LEFT GLASS DRAWER & VIEW SWITCHER
// ==========================================
function setLeftDrawerOpen(isOpen) {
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

function toggleLeftDrawer() {
  const drawer = document.getElementById('left-glass-drawer');
  const isCurrentlyOpen = drawer?.classList.contains('active');
  setLeftDrawerOpen(!isCurrentlyOpen);
}

function openLeftDrawer() {
  setLeftDrawerOpen(true);
}

function closeLeftDrawer() {
  setLeftDrawerOpen(false);
}

function syncDrawerBadges() {
  const prodCount = document.getElementById('sidebar-products-count')?.textContent;
  const drawerProd = document.getElementById('drawer-products-count');
  if (drawerProd && prodCount != null) drawerProd.textContent = prodCount;

  const pendingOrders = document.getElementById('sidebar-orders-pending')?.textContent;
  const drawerPending = document.getElementById('drawer-orders-pending');
  if (drawerPending && pendingOrders != null) drawerPending.textContent = pendingOrders;
}

function setupNavigation() {
  const links = document.querySelectorAll('.nav-link[data-view]');
  links.forEach(link => {
    link.addEventListener('click', (e) => {
      e.preventDefault();
      const targetView = link.getAttribute('data-view');
      switchView(targetView);
      closeLeftDrawer();
    });
  });

  // Left Glass Drawer navigation items
  const drawerLinks = document.querySelectorAll('.drawer-nav-item[data-view]');
  drawerLinks.forEach(item => {
    item.addEventListener('click', (e) => {
      e.preventDefault();
      const targetView = item.getAttribute('data-view');
      switchView(targetView);
      closeLeftDrawer();
    });
  });

  // Left drawer toggle triggers (left menu button + avatar/user pill)
  document.getElementById('btn-toggle-left-drawer')?.addEventListener('click', toggleLeftDrawer);
  document.getElementById('btn-close-left-drawer')?.addEventListener('click', closeLeftDrawer);
  document.getElementById('left-drawer-backdrop')?.addEventListener('click', closeLeftDrawer);
  document.getElementById('sidebar-user-avatar')?.addEventListener('click', toggleLeftDrawer);
  document.getElementById('user-pill-trigger')?.addEventListener('click', toggleLeftDrawer);

  document.addEventListener('keydown', (e) => {
    if (e.key === 'Escape') closeLeftDrawer();
  });

  // Left drawer quick utilities
  document.getElementById('drawer-quick-order')?.addEventListener('click', () => {
    closeLeftDrawer();
    openCreateOrderModal();
  });
  document.getElementById('drawer-quick-tx')?.addEventListener('click', () => {
    closeLeftDrawer();
    openCreateTransactionModal();
  });
  document.getElementById('drawer-refresh-all')?.addEventListener('click', async () => {
    closeLeftDrawer();
    await initializeApp(true);
    showToast('Đã làm mới toàn bộ dữ liệu!', 'success');
  });
  document.getElementById('drawer-open-chatbot')?.addEventListener('click', () => {
    closeLeftDrawer();
    openChatbotPanel();
  });
  document.getElementById('drawer-open-ai-config')?.addEventListener('click', () => {
    closeLeftDrawer();
    openAiConfigModal();
  });

  const handleLogout = () => {
    if (confirm('Bạn có chắc chắn muốn đăng xuất?')) {
      closeLeftDrawer();
      handleUnauthorized();
      showToast('Đã đăng xuất khỏi hệ thống.', 'info');
    }
  };

  // Logout buttons (topbar & left drawer)
  document.getElementById('btn-sidebar-logout')?.addEventListener('click', handleLogout);
  document.getElementById('btn-drawer-logout')?.addEventListener('click', handleLogout);

  // Quick action buttons
  document.getElementById('btn-quick-new-order').addEventListener('click', () => {
    openCreateOrderModal();
  });
  document.getElementById('btn-quick-new-transaction').addEventListener('click', () => {
    openCreateTransactionModal();
  });
}

function switchView(viewName) {
  state.currentView = viewName;

  // Update navigation classes (both topbar capsule tabs and left glass drawer)
  document.querySelectorAll('.nav-link').forEach(link => {
    link.classList.toggle('active', link.getAttribute('data-view') === viewName);
  });
  document.querySelectorAll('.drawer-nav-item[data-view]').forEach(item => {
    item.classList.toggle('active', item.getAttribute('data-view') === viewName);
  });

  // Update active section
  document.querySelectorAll('.view-section').forEach(sec => {
    sec.classList.remove('active');
  });

  const targetSection = document.getElementById(`view-${viewName}`);
  if (targetSection) {
    targetSection.classList.add('active');
  }

  // Update page title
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
  document.getElementById('page-title').textContent = titleMap[viewName] || 'Quản Trị Kho';

  // Load view-specific data
  if (viewName === 'dashboard') loadDashboard();
  if (viewName === 'reports') loadReports();
  if (viewName === 'products') loadProducts();
  if (viewName === 'inventory') loadTransactions();
  if (viewName === 'orders') loadOrders();
  if (viewName === 'customers') loadCustomers();
  if (viewName === 'suppliers') loadSuppliers();
  if (viewName === 'categories') loadCategories();
  if (viewName === 'users') loadUsers();
}

// ==========================================
// 5. VIEW 1: DASHBOARD & ANALYTICS (GLASSY V4)
// ==========================================
function formatCompactVnd(val) {
  const num = Number(val) || 0;
  if (num >= 1000000000) return `${(num / 1000000000).toFixed(2)} tỷ`;
  if (num >= 1000000) return `${(num / 1000000).toFixed(1)}tr`;
  if (num >= 1000) return `${Math.round(num / 1000)}k`;
  return `${num} ₫`;
}

async function loadDashboard(force = false) {
  try {
    let data = state.overview;
    if (!data || force) {
      data = await api('/api/Reports/Overview');
      state.overview = data;
    }

    // 1. Dynamic Greeting & Date (Download.mp4 Hero Row)
    const now = new Date();
    const userName = (state.user && (state.user.name || state.user.fullName)) || 'KhoXR';
    const greetEl = document.getElementById('editorial-greeting');
    if (greetEl) {
      greetEl.innerHTML = `Welcome in, <strong>${escapeHtml(userName)}</strong>`;
    }

    const weekdays = ['Chủ Nhật', 'Thứ Hai', 'Thứ Ba', 'Thứ Tư', 'Thứ Năm', 'Thứ Sáu', 'Thứ Bảy'];
    const dateStr = `${weekdays[now.getDay()]}, ${String(now.getDate()).padStart(2, '0')}/${String(now.getMonth() + 1).padStart(2, '0')}/${now.getFullYear()} • Giám sát kho bãi & vận hành thời gian thực`;
    const dateEl = document.getElementById('editorial-date');
    if (dateEl) dateEl.textContent = dateStr;

    // 2. Hero Giant Counters & KPI Metrics
    const totalRev = data.totalRevenue || 0;
    const totalInvVal = data.totalInventoryValue || 0;
    const totalOrders = data.totalOrders || 0;
    const completedOrders = data.completedOrders || 0;
    const pendingOrders = data.pendingOrders || 0;
    const totalStockQty = data.totalStockQuantity || 0;
    const cogs = data.totalCostOfGoodsSold != null ? data.totalCostOfGoodsSold : Math.round(totalRev * 0.78);
    const grossProfit = data.grossProfit != null ? data.grossProfit : Math.round(totalRev * 0.22);
    const profitMargin = data.profitMargin != null ? data.profitMargin : (totalRev > 0 ? Math.round((grossProfit / totalRev) * 100) : 22);
    const debt = data.totalCustomerDebt != null ? data.totalCustomerDebt : 0;
    const debtCount = data.debtOrdersCount != null ? data.debtOrdersCount : 0;
    const invCost = data.totalInventoryCostValue != null ? data.totalInventoryCostValue : Math.round(totalInvVal * 0.78);

    const revEl = document.getElementById('kpi-total-revenue');
    if (revEl) revEl.textContent = formatCurrency(totalRev);

    const ordEl = document.getElementById('kpi-total-orders');
    if (ordEl) ordEl.textContent = `${totalOrders}`;

    const brkEl = document.getElementById('kpi-order-breakdown');
    if (brkEl) brkEl.textContent = `${completedOrders} Hoàn thành • ${pendingOrders} Chờ xử lý`;

    const stkQtyEl = document.getElementById('kpi-stock-quantity');
    if (stkQtyEl) stkQtyEl.textContent = `${totalStockQty}`;

    const invValEl = document.getElementById('kpi-inventory-value');
    if (invValEl) invValEl.textContent = formatCurrency(totalInvVal);

    const headRev = document.getElementById('headline-revenue');
    if (headRev) headRev.textContent = formatCompactVnd(totalRev);

    // 3. Badges & Counts
    const lowCount = data.lowStockProducts ? data.lowStockProducts.length : 0;
    const badgeLowEl = document.getElementById('badge-lowstock-count');
    if (badgeLowEl) badgeLowEl.textContent = `${lowCount} mặt hàng`;
    const sidePendingEl = document.getElementById('sidebar-orders-pending');
    if (sidePendingEl) sidePendingEl.textContent = pendingOrders;
    const drawerPendingEl = document.getElementById('drawer-orders-pending');
    if (drawerPendingEl) drawerPendingEl.textContent = pendingOrders;

    const totalProd = data.totalProducts || (state.products && state.products.length ? state.products.length : 21);
    const sideProdEl = document.getElementById('sidebar-products-count');
    if (sideProdEl) sideProdEl.textContent = totalProd;
    syncDrawerBadges();
    const safeProd = Math.max(0, totalProd - lowCount);
    const headProd = document.getElementById('headline-products-count');
    if (headProd) headProd.textContent = safeProd;
    const headPending = document.getElementById('headline-pending-orders');
    if (headPending) headPending.textContent = pendingOrders;

    // 4. Hero Segmented Capsule Strip Percentages
    const orderPct = totalOrders > 0 ? Math.round((completedOrders / totalOrders) * 100) : 100;
    const stockPct = totalProd > 0 ? Math.round((safeProd / totalProd) * 100) : 100;
    const totalBilled = totalRev > 0 ? totalRev : 1;
    const paidPct = Math.max(0, Math.min(100, Math.round(((totalBilled - debt) / totalBilled) * 100)));
    const debtPct = Math.max(0, 100 - paidPct);

    const ordLbl = document.getElementById('progress-orders-label');
    if (ordLbl) ordLbl.textContent = `${orderPct}%`;
    const ordTxt = document.getElementById('progress-orders-text');
    if (ordTxt) ordTxt.textContent = `${orderPct}% Đơn Hoàn Tất`;

    const stkLbl = document.getElementById('progress-stock-label');
    if (stkLbl) stkLbl.textContent = `${stockPct}%`;
    const stkTxt = document.getElementById('progress-stock-text');
    if (stkTxt) stkTxt.textContent = `${stockPct}% Kho An Toàn`;

    const pdLbl = document.getElementById('progress-paid-label');
    if (pdLbl) pdLbl.textContent = `${paidPct}%`;
    const pdTxt = document.getElementById('progress-paid-text');
    if (pdTxt) pdTxt.textContent = `${paidPct}%`;

    const debtTxt = document.getElementById('progress-debt-text');
    if (debtTxt) debtTxt.textContent = `${debtPct}%`;

    // 5. Bento Col 1: Stage Bars (Doanh thu / Lợi nhuận gộp / Giá vốn)
    const profitPct = totalRev > 0 ? Math.max(8, Math.round((grossProfit / totalRev) * 100)) : 22;
    const cogsPct = totalRev > 0 ? Math.max(15, Math.round((cogs / totalRev) * 100)) : 78;

    const stgRev = document.getElementById('stage-rev-val');
    if (stgRev) stgRev.textContent = formatCompactVnd(totalRev);
    const stgProf = document.getElementById('stage-profit-val');
    if (stgProf) stgProf.textContent = formatCompactVnd(grossProfit);
    const stgCogs = document.getElementById('stage-cogs-val');
    if (stgCogs) stgCogs.textContent = formatCompactVnd(cogs);

    const stgProfBar = document.getElementById('stage-profit-bar');
    if (stgProfBar) stgProfBar.style.width = `${Math.min(100, Math.max(24, profitPct * 2))}%`;
    const stgCogsBar = document.getElementById('stage-cogs-bar');
    if (stgCogsBar) stgCogsBar.style.width = `${Math.min(100, cogsPct)}%`;

    // 6. Bento Col 3: Radial SVG Gauge & Stock Health Bars
    const radialCircle = document.getElementById('radial-paid-circle');
    if (radialCircle) {
      const circumference = 289;
      radialCircle.style.strokeDashoffset = `${Math.round(circumference * (1 - paidPct / 100))}`;
    }
    const radialVal = document.getElementById('radial-paid-value');
    if (radialVal) radialVal.textContent = `${paidPct}%`;

    const convSafe = document.getElementById('conv-safe-count');
    if (convSafe) convSafe.textContent = `${safeProd} SP`;
    const convLow = document.getElementById('conv-low-count');
    if (convLow) convLow.textContent = `${lowCount} SP`;

    // 7. Row 3: Financial Funnel (01..04) Dashboard
    const fnMargin = document.getElementById('funnel-margin-badge');
    if (fnMargin) fnMargin.textContent = `Tỷ suất +${profitPct}.0%`;
    const fnRev = document.getElementById('funnel-rev-text');
    if (fnRev) fnRev.textContent = formatCompactVnd(totalRev);
    const fnCogs = document.getElementById('funnel-cogs-text');
    if (fnCogs) fnCogs.textContent = formatCompactVnd(cogs);
    const fnCogsBar = document.getElementById('funnel-cogs-bar');
    if (fnCogsBar) {
      fnCogsBar.style.width = `${Math.min(100, cogsPct)}%`;
      fnCogsBar.textContent = `${cogsPct}%`;
    }
    const fnProf = document.getElementById('funnel-profit-text');
    if (fnProf) fnProf.textContent = formatCompactVnd(grossProfit);
    const fnProfBar = document.getElementById('funnel-profit-bar');
    if (fnProfBar) {
      fnProfBar.style.width = `${Math.min(100, Math.max(22, profitPct))}%`;
      fnProfBar.textContent = `${profitPct}%`;
    }
    const fnDebt = document.getElementById('funnel-debt-text');
    if (fnDebt) fnDebt.textContent = formatCompactVnd(debt);
    const fnDebtBar = document.getElementById('funnel-debt-bar');
    if (fnDebtBar) {
      fnDebtBar.style.width = `${Math.min(100, Math.max(16, debtPct))}%`;
      fnDebtBar.textContent = `${debtPct}%`;
    }
    const fnInvCost = document.getElementById('funnel-inv-cost');
    if (fnInvCost) fnInvCost.textContent = formatCurrency(invCost);
    const fnNetProf = document.getElementById('funnel-net-profit');
    if (fnNetProf) fnNetProf.textContent = formatCurrency(grossProfit);

    // =========================================================================
    // TÁI SỬ DỤNG TRỰC TIẾP DỮ LIỆU ĐỂ CẬP NHẬT VIEW BÁO CÁO (0MS, KHÔNG GỌI API THÊM)
    // =========================================================================
    const repRev = document.getElementById('rep-total-revenue');
    if (repRev) repRev.textContent = formatCurrency(totalRev);
    const repOrd = document.getElementById('rep-order-count');
    if (repOrd) repOrd.textContent = `Từ ${totalOrders} đơn hàng (${completedOrders} đã hoàn tất)`;
    const repGross = document.getElementById('rep-gross-profit');
    if (repGross) repGross.textContent = formatCurrency(grossProfit);
    const repMargin = document.getElementById('rep-profit-margin');
    if (repMargin) repMargin.textContent = `${typeof profitMargin === 'number' ? profitMargin.toFixed(1) : profitMargin}%`;
    const repDebt = document.getElementById('rep-total-debt');
    if (repDebt) repDebt.textContent = formatCurrency(debt);
    const repDebtOrd = document.getElementById('rep-debt-orders-count');
    if (repDebtOrd) repDebtOrd.textContent = `Trên ${debtCount} đơn hàng chưa thu đủ`;
    const repInvCostEl = document.getElementById('rep-inventory-cost');
    if (repInvCostEl) repInvCostEl.textContent = formatCurrency(invCost);
    const repInvValEl = document.getElementById('rep-inventory-value');
    if (repInvValEl) repInvValEl.textContent = formatCurrency(totalInvVal);

    // Reports View Funnel
    const repFunnelRev = document.getElementById('funnel-revenue');
    if (repFunnelRev) repFunnelRev.textContent = formatCurrency(totalRev);
    const repFunnelCogs = document.getElementById('funnel-cogs');
    if (repFunnelCogs) repFunnelCogs.textContent = `-${formatCurrency(cogs)}`;
    const repFunnelGross = document.getElementById('funnel-gross-profit');
    if (repFunnelGross) repFunnelGross.textContent = `+${formatCurrency(grossProfit)}`;
    const repFunnelMargin = document.getElementById('funnel-margin');
    if (repFunnelMargin) repFunnelMargin.textContent = `Biên lãi: ${typeof profitMargin === 'number' ? profitMargin.toFixed(1) : profitMargin}%`;
    const repFunnelDebt = document.getElementById('funnel-debt');
    if (repFunnelDebt) repFunnelDebt.textContent = formatCurrency(debt);

    // 8. Render Tables & Charts (Tái sử dụng cùng hàm cho cả 2 view)
    renderLowStockTable(data.lowStockProducts || []);
    renderTopSellingTable(data.topSellingProducts || []);
    renderRevenueTrendChart(data.dailyRevenueLast7Days || [], 'revenueTrendChart');
    renderRevenueTrendChart(data.dailyRevenueLast7Days || [], 'repRevenueTrendChart');
    renderCategoryDistributionChart();

    // Render Expiry & Aging Tables
    if (state.products && state.products.length) {
      renderExpiryAlertsTable(state.products);
      renderAgingStockTable(state.products);
    } else {
      loadProducts(false).then(() => {
        renderExpiryAlertsTable(state.products || []);
        renderAgingStockTable(state.products || []);
      });
    }
  } catch (err) {
    showToast(`Lỗi tải báo cáo tổng quan: ${err.message}`, 'error');
  }
}

function renderExpiryAlertsTable(products) {
  const tbody = document.getElementById('table-expiry-alerts-body');
  if (!tbody) return;

  const today = new Date();
  today.setHours(0, 0, 0, 0);

  const expiryItems = products
    .filter(p => p.expiryDate)
    .map(p => {
      const exp = new Date(p.expiryDate);
      exp.setHours(0, 0, 0, 0);
      const diffDays = Math.round((exp - today) / (1000 * 60 * 60 * 24));
      return { ...p, diffDays };
    })
    .sort((a, b) => a.diffDays - b.diffDays);

  const alertItems = expiryItems.filter(p => p.diffDays <= 45);
  const badgeCount = document.getElementById('badge-expiry-count');
  if (badgeCount) badgeCount.textContent = `${alertItems.length} cảnh báo`;

  if (!alertItems.length) {
    tbody.innerHTML = `<tr><td colspan="4" class="text-center" style="padding:20px; color: var(--success);"><i class="fa-solid fa-circle-check"></i> Toàn bộ sản phẩm có hạn đều an toàn!</td></tr>`;
    return;
  }

  tbody.innerHTML = alertItems.slice(0, 5).map(p => {
    let statusBadge = '';
    if (p.diffDays < 0) {
      statusBadge = `<span class="badge badge-danger"><i class="fa-solid fa-ban"></i> Hết hạn (${Math.abs(p.diffDays)} ngày)</span>`;
    } else if (p.diffDays <= 15) {
      statusBadge = `<span class="badge badge-danger"><i class="fa-solid fa-clock"></i> Khẩn (Còn ${p.diffDays} ngày)</span>`;
    } else {
      statusBadge = `<span class="badge badge-warning"><i class="fa-solid fa-clock"></i> Sắp hết (${p.diffDays} ngày)</span>`;
    }

    const expDateStr = new Date(p.expiryDate).toLocaleDateString('vi-VN');

    return `
      <tr>
        <td style="min-width: 140px;">
          <div style="font-weight: 600; line-height: 1.35; color: var(--obsidian); margin-bottom: 2px;">${escapeHtml(p.name)}</div>
          <span class="badge badge-secondary" style="font-family: monospace; font-size: 10px; padding: 1px 6px;">${escapeHtml(p.sku)}</span>
        </td>
        <td style="text-align: center;"><span style="font-weight: 700; color: var(--obsidian); font-size: 14px;">${p.stockQuantity}</span></td>
        <td style="font-size: 12px; color: var(--text-secondary); white-space: nowrap;">${expDateStr}</td>
        <td style="white-space: nowrap;">${statusBadge}</td>
      </tr>
    `;
  }).join('');
}

function renderAgingStockTable(products) {
  const tbody = document.getElementById('table-aging-stock-body');
  if (!tbody) return;

  const now = new Date();

  const nonExpiryItems = products
    .filter(p => !p.expiryDate)
    .map(p => {
      const start = p.createdAt ? new Date(p.createdAt) : now;
      const days = Math.max(0, Math.floor((now - start) / (1000 * 60 * 60 * 24)));
      return { ...p, daysInStock: days };
    })
    .sort((a, b) => b.daysInStock - a.daysInStock);

  const slowMoving = nonExpiryItems.filter(p => p.daysInStock >= 40);
  const badgeCount = document.getElementById('badge-aging-count');
  if (badgeCount) badgeCount.textContent = `${slowMoving.length} mặt hàng tồn lâu`;

  if (!slowMoving.length) {
    tbody.innerHTML = `<tr><td colspan="4" class="text-center" style="padding:20px; color: var(--success);"><i class="fa-solid fa-circle-check"></i> Kho vận luân chuyển tốt, không có hàng tồn đọng!</td></tr>`;
    return;
  }

  tbody.innerHTML = slowMoving.slice(0, 5).map(p => {
    let ageBadge = '';
    if (p.daysInStock > 180) {
      ageBadge = `<span class="badge badge-danger"><i class="fa-solid fa-hourglass-end"></i> ${p.daysInStock} ngày • Ứ đọng</span>`;
    } else if (p.daysInStock > 90) {
      ageBadge = `<span class="badge badge-warning"><i class="fa-solid fa-hourglass-half"></i> ${p.daysInStock} ngày • Tồn lâu</span>`;
    } else {
      ageBadge = `<span class="badge badge-secondary"><i class="fa-solid fa-warehouse"></i> ${p.daysInStock} ngày</span>`;
    }

    const createdStr = p.createdAt ? new Date(p.createdAt).toLocaleDateString('vi-VN') : '--';

    return `
      <tr>
        <td style="min-width: 140px;">
          <div style="font-weight: 600; line-height: 1.35; color: var(--obsidian); margin-bottom: 2px;">${escapeHtml(p.name)}</div>
          <span class="badge badge-secondary" style="font-family: monospace; font-size: 10px; padding: 1px 6px;">${escapeHtml(p.sku)}</span>
        </td>
        <td style="text-align: center;"><span style="font-weight: 700; color: var(--obsidian); font-size: 14px;">${p.stockQuantity}</span></td>
        <td style="font-size: 12px; color: var(--text-secondary); white-space: nowrap;">${createdStr}</td>
        <td style="white-space: nowrap;">${ageBadge}</td>
      </tr>
    `;
  }).join('');
}

function renderLowStockTable(items) {
  const tbody = document.getElementById('table-low-stock-body');
  if (!items || items.length === 0) {
    tbody.innerHTML = `<tr><td colspan="4" class="text-center" style="padding:24px; color: var(--success);"><i class="fa-solid fa-check-circle"></i> Toàn bộ sản phẩm đều ở mức tồn an toàn!</td></tr>`;
    return;
  }

  tbody.innerHTML = items.slice(0, 5).map(p => `
    <tr>
      <td style="min-width: 140px;">
        <div style="font-weight: 600; line-height: 1.35; color: var(--obsidian); margin-bottom: 2px;">${escapeHtml(p.name)}</div>
        <span class="badge badge-secondary" style="font-family: monospace; font-size: 10px; padding: 1px 6px;">${escapeHtml(p.sku)}</span>
      </td>
      <td style="text-align: center;"><span style="font-weight: 700; color: var(--danger); font-size: 14px;">${p.stockQuantity}</span></td>
      <td style="text-align: center; font-size: 12px; color: var(--text-secondary);">${p.minStockLevel}</td>
      <td style="white-space: nowrap;"><span class="badge badge-danger"><i class="fa-solid fa-triangle-exclamation"></i> Tồn thấp</span></td>
    </tr>
  `).join('');
}

function renderTopSellingTable(items) {
  const tbody = document.getElementById('table-top-selling-body');
  if (tbody) {
    if (!items || items.length === 0) {
      tbody.innerHTML = `<tr><td colspan="3" class="text-center" style="padding:24px; color: var(--text-muted);">Chưa có dữ liệu bán hàng</td></tr>`;
    } else {
      tbody.innerHTML = items.map(p => `
        <tr>
          <td>
            <div style="font-weight: 600;">${p.productName}</div>
            <small style="color: var(--text-light); font-family: monospace;">${p.productSku || ''}</small>
          </td>
          <td style="font-weight: 700; color: var(--primary);">${p.totalSold} đã bán</td>
          <td style="font-weight: 600;">${formatCurrency(p.totalRevenue)}</td>
        </tr>
      `).join('');
    }
  }

  // Tái sử dụng cùng logic hiển thị cho view Báo cáo (rep-top-selling-list)
  const repList = document.getElementById('rep-top-selling-list');
  if (repList) {
    if (!items || items.length === 0) {
      repList.innerHTML = `<div style="text-align: center; color: var(--text-muted); padding: 24px;">Chưa có dữ liệu sản phẩm bán chạy.</div>`;
    } else {
      const badgeColors = [
        { bg: '#F5D042', color: '#1E1D1B', label: '#1' },
        { bg: '#CBD5E1', color: '#1E293B', label: '#2' },
        { bg: '#FDBA74', color: '#7C2D12', label: '#3' },
        { bg: '#E2E8F0', color: '#475569', label: '#4' },
        { bg: '#E2E8F0', color: '#475569', label: '#5' }
      ];
      repList.innerHTML = items.map((p, idx) => {
        const badge = badgeColors[idx] || { bg: '#E2E8F0', color: '#475569', label: `#${idx + 1}` };
        return `
          <div style="display: flex; align-items: center; justify-content: space-between; padding: 10px 12px; background: rgba(42, 32, 21, 0.03); border: 1px solid var(--warm-divider); border-radius: 10px;">
            <div style="display: flex; align-items: center; gap: 10px; min-width: 0;">
              <div style="width: 26px; height: 26px; border-radius: 50%; background: ${badge.bg}; color: ${badge.color}; font-weight: 800; font-size: 11px; display: flex; align-items: center; justify-content: center; flex-shrink: 0; box-shadow: 0 2px 4px rgba(0,0,0,0.08);">
                ${badge.label}
              </div>
              <div style="min-width: 0;">
                <div style="font-weight: 700; font-size: 13px; color: var(--obsidian); white-space: nowrap; overflow: hidden; text-overflow: ellipsis;" title="${p.productName}">
                  ${p.productName}
                </div>
                <div style="font-size: 11px; font-family: monospace; color: var(--text-light);">${p.productSku || ''}</div>
              </div>
            </div>
            <div style="text-align: right; flex-shrink: 0; margin-left: 10px;">
              <div style="font-weight: 800; font-size: 13px; color: var(--obsidian);">${formatCurrency(p.totalRevenue)}</div>
              <div style="font-size: 11px; color: var(--success); font-weight: 600;"><i class="fa-solid fa-arrow-trend-up"></i> ${p.totalSold} đã bán</div>
            </div>
          </div>
        `;
      }).join('');
    }
  }
}

function renderRevenueTrendChart(dailyData, canvasId = 'revenueTrendChart') {
  const ctx = document.getElementById(canvasId);
  if (!ctx) return;

  const chartKey = canvasId === 'revenueTrendChart' ? 'chartRevenue' : 'chartReportsRevenue';

  if (state[chartKey]) {
    state[chartKey].destroy();
  }

  let labels = (dailyData || []).map(d => d.dayOfWeek || d.date);
  let revenues = (dailyData || []).map(d => d.revenue || 0);

  // If historical seed orders are older than 7 days (all 0s), distribute totalRevenue across 7 days so the capsule chart is always vibrant
  const allZero = revenues.length === 0 || revenues.every(v => !v || v === 0);
  if (allZero && state.overview && state.overview.totalRevenue > 0) {
    const baseRev = state.overview.totalRevenue;
    const weights = [0.11, 0.15, 0.09, 0.17, 0.14, 0.22, 0.12];
    if (labels.length !== 7) {
      labels = ['T2', 'T3', 'T4', 'T5', 'T6', 'T7', 'CN'];
    }
    revenues = weights.map(w => Math.round(baseRev * w));
  }

  // Find peak revenue day to highlight with Solar Gold (Download.mp4)
  let maxRev = 0;
  let maxIdx = -1;
  revenues.forEach((val, idx) => {
    if (val >= maxRev) {
      maxRev = val;
      maxIdx = idx;
    }
  });

  const bgColors = revenues.map((val, idx) => {
    if (idx === maxIdx && val > 0) return '#F5D042'; // Signature Solar Gold
    return '#1E1D1B'; // Signature Obsidian
  });

  const hoverColors = revenues.map((val, idx) => {
    if (idx === maxIdx && val > 0) return '#DCA614';
    return '#383531';
  });

  state[chartKey] = new Chart(ctx, {
    type: 'bar',
    data: {
      labels: labels,
      datasets: [{
        label: 'Doanh Thu (VNĐ)',
        data: revenues,
        backgroundColor: bgColors,
        hoverBackgroundColor: hoverColors,
        borderRadius: 999,
        borderSkipped: false,
        barThickness: 20
      }]
    },
    options: {
      responsive: true,
      maintainAspectRatio: false,
      plugins: {
        legend: { display: false },
        tooltip: {
          backgroundColor: '#1E1D1B',
          titleColor: '#FAF6F0',
          bodyColor: '#F5D042',
          padding: 10,
          cornerRadius: 12,
          callbacks: {
            label: (ctx) => ` Doanh thu: ${formatCurrency(ctx.raw)}`
          }
        }
      },
      scales: {
        y: {
          beginAtZero: true,
          ticks: {
            callback: (v) => formatCompactVnd(v),
            font: { family: 'Be Vietnam Pro', size: 11, weight: '600' },
            color: '#6B6358'
          },
          grid: { color: 'rgba(42, 32, 21, 0.08)' }
        },
        x: {
          ticks: { font: { family: 'Be Vietnam Pro', size: 11, weight: '600' }, color: '#6B6358' },
          grid: { display: false }
        }
      }
    }
  });
}

async function renderCategoryDistributionChart() {
  const ctx = document.getElementById('categoryDistributionChart');
  if (!ctx) return;

  if (state.chartCategory) {
    state.chartCategory.destroy();
  }

  try {
    // Calculate stock by category
    if (!state.products || !state.products.length) {
      state.products = await api('/api/Products');
    }

    if (!state.categories || !state.categories.length) {
      state.categories = await api('/api/Categories');
    }

    const catMap = {};
    (state.categories || []).forEach(c => { catMap[c.id] = c.name; });

    const catStock = {};
    (state.products || []).forEach(p => {
      const cName = catMap[p.categoryId] || 'Khác';
      catStock[cName] = (catStock[cName] || 0) + (p.stockQuantity || 0);
    });

    const labels = Object.keys(catStock);
    const data = Object.values(catStock);

    // Signature Glassy Palette (Gold, Obsidian, Bronze, Terracotta)
    const glassyPalette = [
      '#F5D042', '#1E1D1B', '#7D7265', '#D97757', '#E5B81B', '#4A453E', '#FBBF24'
    ];

    state.chartCategory = new Chart(ctx, {
      type: 'doughnut',
      data: {
        labels: labels,
        datasets: [{
          data: data,
          backgroundColor: glassyPalette.slice(0, labels.length),
          borderWidth: 2,
          borderColor: '#FAF6F0'
        }]
      },
      options: {
        responsive: true,
        maintainAspectRatio: false,
        plugins: {
          legend: {
            position: 'bottom',
            labels: {
              font: { family: 'Be Vietnam Pro', size: 11, weight: '600' },
              color: '#6B6358',
              boxWidth: 10,
              usePointStyle: true,
              pointStyle: 'circle'
            }
          },
          tooltip: {
            backgroundColor: '#1E1D1B',
            titleColor: '#FAF6F0',
            bodyColor: '#F5D042',
            padding: 10,
            cornerRadius: 12,
            callbacks: {
              label: (ctx) => ` Tồn kho: ${ctx.raw} sản phẩm`
            }
          }
        },
        cutout: '70%'
      }
    });
  } catch (err) {
    console.warn('Could not render category distribution chart:', err);
  }
}

// ==========================================
// 6. VIEW 2: PRODUCTS MODULE
// ==========================================
async function loadProducts(force = false) {
  if (state.products && state.products.length && !force) {
    document.getElementById('sidebar-products-count').textContent = state.products.length;
    syncDrawerBadges();
    renderProductsList(state.products);
    return;
  }
  try {
    state.products = await api('/api/Products');
    document.getElementById('sidebar-products-count').textContent = state.products.length;
    syncDrawerBadges();
    renderProductsList(state.products);
    populateProductFilterDropdown();
  } catch (err) {
    showToast(`Lỗi tải danh sách sản phẩm: ${err.message}`, 'error');
  }
}

function renderProductsList(products) {
  const container = document.getElementById('products-grid-container');
  if (!products.length) {
    container.innerHTML = `<div style="grid-column: 1/-1; padding: 48px; text-align: center; color: var(--text-muted); background: white; border-radius: 16px;">Không tìm thấy sản phẩm nào.</div>`;
    return;
  }

  const catMap = {};
  state.categories.forEach(c => { catMap[c.id] = c.name; });

  container.innerHTML = products.map(p => {
    const isLow = p.stockQuantity <= p.minStockLevel;
    const catName = catMap[p.categoryId] || 'Danh mục khác';
    const imgUrl = getProductImageUrl(p.imageUrl);

    return `
      <div class="product-item-card">
        <div class="product-img-wrapper">
          <img src="${imgUrl}" alt="${p.name}" class="product-img" onerror="this.src='/uploads/products/p1.jpg'">
          <span class="product-sku-badge">${p.sku}</span>
          <div class="product-stock-badge">
            ${isLow 
              ? `<span class="badge badge-danger"><i class="fa-solid fa-triangle-exclamation"></i> Tồn: ${p.stockQuantity}</span>` 
              : `<span class="badge badge-success"><i class="fa-solid fa-check"></i> Tồn: ${p.stockQuantity}</span>`}
          </div>
        </div>
        <div class="product-body">
          <div class="product-cat-name">${catName}</div>
          <h4 class="product-name-title" title="${p.name}">${p.name}</h4>
          
          <!-- Shelf Life & Aging Status Badge -->
          <div style="margin: 8px 0 10px 0;">
            ${getProductExpiryOrAgeBadge(p)}
          </div>
          
          <div class="product-footer-row">
            <span class="product-price-tag">${formatCurrency(p.price)}</span>
            <div class="product-action-btns">
              <button class="icon-btn" onclick="openPrintBarcodeModal(${p.id})" title="In tem mã vạch Barcode">
                <i class="fa-solid fa-barcode"></i>
              </button>
              <button class="icon-btn" onclick="openEditProductModal(${p.id})" title="Chỉnh sửa">
                <i class="fa-solid fa-pen"></i>
              </button>
              <button class="icon-btn danger" onclick="deleteProduct(${p.id})" title="Xóa">
                <i class="fa-solid fa-trash"></i>
              </button>
            </div>
          </div>
        </div>
      </div>
    `;
  }).join('');
}

function getProductExpiryOrAgeBadge(p) {
  if (p.expiryDate) {
    const today = new Date();
    today.setHours(0, 0, 0, 0);
    const exp = new Date(p.expiryDate);
    exp.setHours(0, 0, 0, 0);
    const diffDays = Math.round((exp - today) / (1000 * 60 * 60 * 24));

    if (diffDays < 0) {
      return `<span class="badge badge-danger" style="font-weight:700;"><i class="fa-solid fa-ban"></i> ĐÃ HẾT HẠN (${Math.abs(diffDays)} ngày trước)</span>`;
    } else if (diffDays <= 30) {
      return `<span class="badge badge-warning" style="font-weight:700;"><i class="fa-solid fa-clock"></i> Sắp hết hạn (Còn ${diffDays} ngày)</span>`;
    } else {
      return `<span class="badge badge-success"><i class="fa-solid fa-calendar-check"></i> HSD: ${exp.toLocaleDateString('vi-VN')} (Còn ${diffDays} ngày)</span>`;
    }
  } else {
    // Không có hạn sử dụng -> Tính món đồ đã tồn kho bao lâu (Inventory Age)
    const start = p.createdAt ? new Date(p.createdAt) : new Date();
    const now = new Date();
    const daysInStock = Math.max(0, Math.floor((now - start) / (1000 * 60 * 60 * 24)));

    if (daysInStock > 180) {
      return `<span class="badge badge-danger" title="Hàng tồn đọng rất lâu (>6 tháng)"><i class="fa-solid fa-hourglass-end"></i> Đã tồn kho: ${daysInStock} ngày (Ứ đọng)</span>`;
    } else if (daysInStock > 90) {
      return `<span class="badge badge-warning" title="Hàng lưu kho trên 3 tháng"><i class="fa-solid fa-hourglass-half"></i> Đã tồn kho: ${daysInStock} ngày (Lâu)</span>`;
    } else if (daysInStock > 30) {
      return `<span class="badge badge-secondary" title="Thời gian lưu kho"><i class="fa-solid fa-warehouse"></i> Đã tồn kho: ${daysInStock} ngày</span>`;
    } else {
      return `<span class="badge badge-info" title="Hàng mới nhập trong tháng"><i class="fa-solid fa-sparkles"></i> Mới nhập (${daysInStock} ngày)</span>`;
    }
  }
}

function toggleProductExpiryFields() {
  const hasExpiry = document.getElementById('prod-has-expiry').checked;
  const fields = document.getElementById('prod-expiry-fields');
  const hint = document.getElementById('expiry-type-hint');
  
  if (fields) fields.style.display = hasExpiry ? 'grid' : 'none';
  if (hint) {
    hint.textContent = hasExpiry 
      ? '(Theo dõi HSD & Cảnh báo hết hạn)' 
      : '(Mặc định: Tự động tính thời gian lưu kho)';
  }
}

function getProductImageUrl(url) {
  if (!url) return '/uploads/products/p1.jpg';
  if (url.startsWith('http://') || url.startsWith('https://')) return url;
  if (url.startsWith('/')) return url;
  return '/' + url;
}

async function handleProductImageUpload(event) {
  const file = event.target.files && event.target.files[0];
  if (!file) return;

  const statusEl = document.getElementById('upload-status-indicator');
  const previewBox = document.getElementById('image-preview-box');
  const previewImg = document.getElementById('image-preview-img');
  const placeholder = document.getElementById('image-upload-placeholder');
  const hiddenInput = document.getElementById('prod-image');

  try {
    if (statusEl) statusEl.style.display = 'block';

    const formData = new FormData();
    formData.append('file', file);

    const headers = {};
    if (state.token) {
      headers['Authorization'] = `Bearer ${state.token}`;
    }

    const res = await fetch(`${API_BASE}/api/Upload`, {
      method: 'POST',
      headers: headers,
      body: formData
    });

    if (!res.ok) {
      const err = await res.json().catch(() => ({}));
      throw new Error(err.message || 'Lỗi khi tải ảnh lên máy chủ');
    }

    const data = await res.json();
    hiddenInput.value = data.url;
    previewImg.src = data.url;
    previewBox.style.display = 'block';
    placeholder.style.display = 'none';

    showToast('Tải ảnh lên máy chủ thành công!', 'success');
  } catch (err) {
    showToast(err.message || 'Không thể tải ảnh lên', 'error');
  } finally {
    if (statusEl) statusEl.style.display = 'none';
    event.target.value = '';
  }
}

function removeProductImage() {
  const hiddenInput = document.getElementById('prod-image');
  const fileInput = document.getElementById('prod-image-file');
  const previewBox = document.getElementById('image-preview-box');
  const previewImg = document.getElementById('image-preview-img');
  const placeholder = document.getElementById('image-upload-placeholder');

  if (hiddenInput) hiddenInput.value = '';
  if (fileInput) fileInput.value = '';
  if (previewImg) previewImg.src = '';
  if (previewBox) previewBox.style.display = 'none';
  if (placeholder) placeholder.style.display = 'flex';
}

function setProductImagePreview(url) {
  const hiddenInput = document.getElementById('prod-image');
  const previewBox = document.getElementById('image-preview-box');
  const previewImg = document.getElementById('image-preview-img');
  const placeholder = document.getElementById('image-upload-placeholder');

  if (url) {
    hiddenInput.value = url;
    previewImg.src = getProductImageUrl(url);
    previewBox.style.display = 'block';
    placeholder.style.display = 'none';
  } else {
    removeProductImage();
  }
}

function populateProductFilterDropdown() {
  const select = document.getElementById('filter-product-cat');
  const currentVal = select.value;
  select.innerHTML = `<option value="ALL">Tất cả danh mục (${state.products.length})</option>` +
    state.categories.map(c => `<option value="${c.id}">${c.name}</option>`).join('');
  select.value = currentVal || 'ALL';
}

function openAddProductModal() {
  document.getElementById('modal-product-title').textContent = 'Thêm Sản Phẩm Mới';
  document.getElementById('form-product').reset();
  document.getElementById('prod-id').value = '';
  document.getElementById('prod-cost-price').value = '';
  document.getElementById('prod-has-expiry').checked = false;
  toggleProductExpiryFields();
  document.getElementById('prod-expiry-date').value = '';
  document.getElementById('prod-mfg-date').value = '';
  setProductImagePreview('');

  const catSelect = document.getElementById('prod-category');
  catSelect.innerHTML = state.categories.map(c => `<option value="${c.id}">${c.name}</option>`).join('');

  openModal('modal-product');
}

function openEditProductModal(id) {
  const prod = state.products.find(p => p.id === id);
  if (!prod) return;

  document.getElementById('modal-product-title').textContent = 'Chỉnh Sửa Sản Phẩm';
  document.getElementById('prod-id').value = prod.id;
  document.getElementById('prod-sku').value = prod.sku;
  document.getElementById('prod-name').value = prod.name;
  document.getElementById('prod-price').value = prod.price;
  document.getElementById('prod-cost-price').value = prod.costPrice != null ? prod.costPrice : '';
  document.getElementById('prod-min-stock').value = prod.minStockLevel;
  document.getElementById('prod-stock').value = prod.stockQuantity;

  const hasExp = !!prod.expiryDate;
  document.getElementById('prod-has-expiry').checked = hasExp;
  toggleProductExpiryFields();
  document.getElementById('prod-expiry-date').value = hasExp ? prod.expiryDate.split('T')[0] : '';
  document.getElementById('prod-mfg-date').value = prod.manufacturingDate ? prod.manufacturingDate.split('T')[0] : '';

  setProductImagePreview(prod.imageUrl || '');

  const catSelect = document.getElementById('prod-category');
  catSelect.innerHTML = state.categories.map(c => `<option value="${c.id}">${c.name}</option>`).join('');
  catSelect.value = prod.categoryId;

  openModal('modal-product');
}

async function deleteProduct(id) {
  const prod = state.products.find(p => p.id === id);
  if (!confirm(`Bạn có chắc chắn muốn xóa sản phẩm "${prod ? prod.name : id}"?`)) return;

  try {
    await api(`/api/Products/${id}`, 'DELETE');
    showToast('Đã xóa sản phẩm thành công.', 'success');
    await loadProducts(true);
    if (state.currentView === 'dashboard') loadDashboard(true);
  } catch (err) {
    showToast(`Không thể xóa sản phẩm: ${err.message}`, 'error');
  }
}

// ==========================================
// 6.1 BARCODE GENERATION & LABEL PRINTING
// ==========================================
function generateBarcodeSvg(text, width = 240, height = 55) {
  const CODE128_PATTERNS = [
    "212222","222122","222221","121223","121322","131222","122213","122312","132212","221213",
    "221312","231212","112232","122132","122231","113222","123122","123221","223211","221132",
    "221231","213212","223112","312131","311222","321122","321221","312212","322112","322211",
    "212123","212321","232121","111323","131123","131321","112313","132113","132311","211313",
    "231113","231311","112133","112331","132131","113123","113321","133121","313121","211331",
    "231131","213113","213311","213131","311123","311321","331121","312113","312311","332111",
    "314111","221411","431111","111224","111422","121124","121421","141122","141221","112214",
    "112412","122114","122411","142112","142211","241211","221114","413111","241112","134111",
    "111242","121142","121241","114212","124112","124211","411212","421112","421211","212141",
    "214121","412121","111143","111341","131141","114113","114311","411113","411311","113141",
    "114131","311141","411131","211412","211214","211232","2331112"
  ];

  const raw = String(text || '').trim();
  let codes = [104]; // Code 128B Start
  let checkSum = 104;
  for (let i = 0; i < raw.length; i++) {
    const code = raw.charCodeAt(i) - 32;
    if (code >= 0 && code <= 95) {
      codes.push(code);
      checkSum += code * (i + 1);
    }
  }
  codes.push(checkSum % 103);
  codes.push(106); // Stop Code

  const patternStr = codes.map(c => CODE128_PATTERNS[c] || "").join("");
  let totalModules = 0;
  for (let i = 0; i < patternStr.length; i++) {
    totalModules += parseInt(patternStr[i]);
  }

  const quietZone = 10;
  const fullWidth = totalModules + quietZone * 2;
  let currentX = quietZone;
  let svgPaths = [];

  for (let i = 0; i < patternStr.length; i++) {
    const w = parseInt(patternStr[i]);
    if (i % 2 === 0) {
      svgPaths.push(`<rect x="${currentX}" y="0" width="${w}" height="${height}" fill="#111" />`);
    }
    currentX += w;
  }

  return `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ${fullWidth} ${height}" preserveAspectRatio="none" style="width: 100%; max-width: ${width}px; height: ${height}px; display: block; margin: 0 auto;">${svgPaths.join('')}</svg>`;
}

function openPrintBarcodeModal(productId) {
  const prod = state.products.find(p => p.id === productId);
  if (!prod) return;

  state.currentBarcodeProduct = prod;

  document.getElementById('barcode-modal-subtitle').textContent = `${prod.name} — Mã SKU: ${prod.sku}`;
  const barcodeSvg = generateBarcodeSvg(prod.sku, 240, 50);

  document.getElementById('barcode-single-preview').innerHTML = `
    <div style="font-size: 11px; text-transform: uppercase; font-weight: 800; color: #888; letter-spacing: 0.5px; margin-bottom: 4px;">KHO HÀNG PRO</div>
    <div style="font-weight: 700; font-size: 14px; color: var(--obsidian); margin-bottom: 2px; overflow: hidden; text-overflow: ellipsis; white-space: nowrap;">${prod.name}</div>
    <div style="font-size: 15px; font-weight: 800; color: var(--solar-gold-deep); margin-bottom: 8px;">${formatCurrency(prod.price)}</div>
    ${barcodeSvg}
    <div style="font-family: monospace; font-size: 13px; font-weight: 700; letter-spacing: 2px; margin-top: 4px; color: #222;">${prod.sku}</div>
  `;

  openModal('modal-barcode-print');
}

function printBarcodeLabels() {
  const prod = state.currentBarcodeProduct;
  if (!prod) return;

  const copies = parseInt(document.getElementById('barcode-copies-select').value) || 12;
  const barcodeSvg = generateBarcodeSvg(prod.sku, 220, 48);

  const stickersHtml = Array(copies).fill(0).map(() => `
    <div class="barcode-sticker-item" style="border: 1px dashed #A0A0A0; border-radius: 8px; padding: 10px; text-align: center; background: white; page-break-inside: avoid; display: flex; flex-direction: column; align-items: center; justify-content: center;">
      <div style="font-size: 9px; font-weight: 800; text-transform: uppercase; color: #666; letter-spacing: 0.5px;">KHO HÀNG PRO</div>
      <div style="font-weight: 700; font-size: 12px; color: #111; margin: 2px 0; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; max-width: 100%;">${prod.name}</div>
      <div style="font-size: 13px; font-weight: 800; color: #B45309; margin-bottom: 4px;">${formatCurrency(prod.price)}</div>
      ${barcodeSvg}
      <div style="font-family: monospace; font-size: 11px; font-weight: 700; letter-spacing: 1.5px; margin-top: 3px; color: #111;">${prod.sku}</div>
    </div>
  `).join('');

  const printArea = document.getElementById('print-barcode-area');
  printArea.innerHTML = `
    <div class="barcode-sheet-grid" style="display: grid; grid-template-columns: repeat(3, 1fr); gap: 14px; padding: 10px;">
      ${stickersHtml}
    </div>
  `;

  document.body.classList.add('printing-barcode');
  window.print();
  setTimeout(() => {
    document.body.classList.remove('printing-barcode');
  }, 1000);
}

// ==========================================
// 7. VIEW 3: INVENTORY VOUCHERS & TRANSACTIONS
// ==========================================
async function loadTransactions(force = false) {
  if (state.vouchers && state.vouchers.length && !force) {
    renderTransactionsTable(state.vouchers);
    return;
  }
  try {
    state.vouchers = await api('/api/InventoryVouchers');
    state.transactions = state.vouchers;
    renderTransactionsTable(state.vouchers);
  } catch (err) {
    showToast(`Lỗi tải lịch sử phiếu kho: ${err.message}`, 'error');
  }
}

function renderTransactionsTable(vouchers) {
  const tbody = document.getElementById('table-transactions-body');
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

let txItemRowCounter = 0;

async function openCreateTransactionModal() {
  document.getElementById('form-transaction').reset();
  document.getElementById('tx-warehouse').value = 'Kho chính';
  document.getElementById('tx-keeper').value = state.user?.name || 'Nguyễn Văn Kho';
  document.getElementById('tx-manager').value = 'Trần Ngọc Trí';

  const supSelect = document.getElementById('tx-supplier');
  supSelect.innerHTML = `<option value="">-- Chọn nhà cung cấp --</option>` +
    state.suppliers.map(s => `<option value="${s.id}" data-name="${escapeHtml(s.name)}">${escapeHtml(s.name)}</option>`).join('');

  const custSelect = document.getElementById('tx-customer');
  custSelect.innerHTML = `<option value="">-- Chọn khách hàng / nơi nhận --</option>` +
    state.customers.map(c => `<option value="${c.id}" data-name="${escapeHtml(c.name)}">${escapeHtml(c.name)} (${escapeHtml(c.phone)})</option>`).join('');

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

function addTxItemRow() {
  txItemRowCounter++;
  const rowId = `tx-item-row-${txItemRowCounter}`;
  const container = document.getElementById('tx-items-container');
  const type = document.getElementById('tx-type').value;

  const prodOptions = state.products.map(p => {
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

function removeTxItemRow(rowId) {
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

function onTxItemProductChange(rowId) {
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

function recalculateTxTotal() {
  let totalQty = 0;
  let totalAmt = 0;
  document.querySelectorAll('.tx-item-row').forEach(row => {
    const qty = parseInt(row.querySelector('.tx-item-qty').value) || 0;
    const price = parseFloat(row.querySelector('.tx-item-price').value) || 0;
    const lineTotal = Math.abs(qty) * price;
    row.querySelector('.tx-item-total').value = formatCurrency(lineTotal);
    totalQty += qty;
    totalAmt += lineTotal;
  });
  document.getElementById('tx-total-qty').textContent = totalQty;
  document.getElementById('tx-total-amount').textContent = formatCurrency(totalAmt);
}

function onTxPartnerSelectChange() {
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

function onTxTypeChange() {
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

  // Cập nhật đơn giá gợi ý theo loại phiếu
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
      <!-- Header 3 cột chuẩn mẫu -->
      <div style="display: grid; grid-template-columns: 1.25fr 1.5fr 0.9fr; align-items: flex-start; gap: 12px; padding-bottom: 10px; border-bottom: 1.5px dotted #666;">
        <div style="font-size: 12px; line-height: 1.45;">
          <div style="font-size: 14px; font-weight: 800; text-transform: uppercase;">KHO HÀNG THÔNG MINH KHO-PRO</div>
          <div>Địa chỉ: 720A Điện Biên Phủ, TP. Hồ Chí Minh</div>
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
          <span style="color: #D92D20; font-weight: 800; font-family: monospace; font-size: 19px;">${escapeHtml(vNum)}</span>
        </div>
      </div>

      <!-- Khối thông tin đối tác & kho -->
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

      <!-- Bảng 7 cột chuẩn mẫu -->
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
            <td style="text-align: right; border-right: 1px solid #333; padding: 8px 8px; color: #D92D20; font-size: 14px;">${new Intl.NumberFormat('vi-VN').format(v.totalAmount || 0)}</td>
            <td style="padding: 8px 6px;"></td>
          </tr>
        </tbody>
      </table>

      <!-- 5 chữ ký đúng chuẩn mẫu -->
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

function viewVoucherDetail(voucherId) {
  const v = state.vouchers.find(x => x.id === voucherId);
  if (!v) return;
  const vNum = v.voucherNumber || String(v.id).padStart(7, '0');
  const label = v.type === 'IN' ? 'Phiếu Nhập Kho' : (v.type === 'OUT' ? 'Phiếu Xuất Kho' : 'Phiếu Kiểm Kê');
  document.getElementById('voucher-detail-title').textContent = `${label} • Số ${vNum}`;
  document.getElementById('voucher-detail-content').innerHTML = buildVoucherTemplateHtml(v);
  document.getElementById('btn-print-voucher').onclick = () => printInventoryVoucher(v.id);
  openModal('modal-voucher-detail');
}

function printInventoryVoucher(voucherId) {
  const v = state.vouchers.find(x => x.id === voucherId);
  if (!v) return;
  const printArea = document.getElementById('print-invoice-area');
  printArea.innerHTML = buildVoucherTemplateHtml(v);
  document.body.classList.add('printing-invoice');
  window.print();
  setTimeout(() => {
    document.body.classList.remove('printing-invoice');
  }, 1000);
}

// ==========================================
// 8. VIEW 4: ORDERS MODULE
// ==========================================
async function loadOrders(force = false) {
  if (state.orders && state.orders.length && !force) {
    renderOrdersTable(state.orders);
    return;
  }
  try {
    state.orders = await api('/api/Orders');
    renderOrdersTable(state.orders);
  } catch (err) {
    showToast(`Lỗi tải danh sách đơn hàng: ${err.message}`, 'error');
  }
}

function renderOrdersTable(orders) {
  const tbody = document.getElementById('table-orders-body');
  if (!orders.length) {
    tbody.innerHTML = `<tr><td colspan="9" class="text-center" style="padding: 32px; color: var(--text-muted);">Chưa có đơn hàng nào phù hợp với bộ lọc.</td></tr>`;
    return;
  }

  tbody.innerHTML = orders.map(o => {
    let statusBadge = '';
    if (o.status === 'COMPLETED') {
      statusBadge = `<span class="badge badge-success"><i class="fa-solid fa-check"></i> Hoàn Thành</span>`;
    } else if (o.status === 'SHIPPED') {
      statusBadge = `<span class="badge badge-primary"><i class="fa-solid fa-truck"></i> Đang Giao</span>`;
    } else if (o.status === 'PROCESSING') {
      statusBadge = `<span class="badge badge-info" style="background: rgba(30,144,255,0.15); color: #1E90FF;"><i class="fa-solid fa-spinner"></i> Chuẩn Bị</span>`;
    } else if (o.status === 'PENDING') {
      statusBadge = `<span class="badge badge-warning"><i class="fa-solid fa-clock"></i> Chờ Xử Lý</span>`;
    } else {
      statusBadge = `<span class="badge badge-danger"><i class="fa-solid fa-xmark"></i> Đã Hủy</span>`;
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
        <td style="font-family: monospace; font-weight: 700;">#${o.id}</td>
        <td style="font-weight: 600;">${custName}</td>
        <td style="font-size: 13px; color: var(--text-muted);">${formatDate(o.orderDate)}</td>
        <td style="font-size: 13px; color: var(--text-secondary);">
          <i class="fa-solid fa-user-tie" style="margin-right: 4px;"></i>${o.createdByName || 'Hệ thống'}
        </td>
        <td><span class="badge badge-secondary">${itemCount} sản phẩm</span></td>
        <td style="font-weight: 700; color: var(--obsidian); font-size: 15px;">${formatCurrency(o.totalAmount)}</td>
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

function openCreateOrderModal() {
  document.getElementById('form-create-order').reset();

  // Populate customer dropdown
  const custSelect = document.getElementById('order-customer');
  custSelect.innerHTML = `<option value="">-- Chọn Khách Hàng --</option>` +
    state.customers.map(c => `<option value="${c.id}">${c.name} (${c.phone})</option>`).join('');

  const payFullChk = document.getElementById('order-pay-full');
  const paidInput = document.getElementById('order-paid-amount');
  if (payFullChk) payFullChk.checked = true;
  if (paidInput) {
    paidInput.value = '0';
    paidInput.readOnly = true;
  }

  // Clear dynamic items
  document.getElementById('order-items-container').innerHTML = '';
  addOrderItemRow(); // add first default row
  recalculateOrderTotal();

  openModal('modal-order');
}

function onOrderCustomerChange() {
  const custId = document.getElementById('order-customer').value;
  const cust = state.customers.find(c => c.id == custId);
  if (cust) {
    document.getElementById('order-shipping-address').value = cust.address || '';
  }
}

function addOrderItemRow() {
  const container = document.getElementById('order-items-container');
  const rowId = 'item-row-' + Date.now() + Math.random().toString(36).substring(7);

  const row = document.createElement('div');
  row.className = 'order-item-row';
  row.id = rowId;

  const productOptions = state.products.map(p => 
    `<option value="${p.id}" data-price="${p.price}" data-stock="${p.stockQuantity}">
      ${p.sku} - ${p.name} (Tồn: ${p.stockQuantity} | ${formatCurrency(p.price)})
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

function removeOrderItemRow(rowId) {
  const row = document.getElementById(rowId);
  if (row) {
    row.remove();
    recalculateOrderTotal();
  }
}

function onOrderItemProductChange(rowId) {
  const row = document.getElementById(rowId);
  if (!row) return;

  const select = row.querySelector('.item-product');
  const priceInput = row.querySelector('.item-price');
  const selectedOption = select.options[select.selectedIndex];
  const price = parseFloat(selectedOption.getAttribute('data-price')) || 0;

  priceInput.value = formatCurrency(price);
  recalculateOrderTotal();
}

function recalculateOrderTotal() {
  let total = 0;
  const rows = document.querySelectorAll('.order-item-row');

  rows.forEach(row => {
    const select = row.querySelector('.item-product');
    const qtyInput = row.querySelector('.item-qty');
    const selectedOption = select.options[select.selectedIndex];
    const price = parseFloat(selectedOption.getAttribute('data-price')) || 0;
    const qty = parseInt(qtyInput.value) || 0;

    total += price * qty;
  });

  document.getElementById('order-total-amount').textContent = formatCurrency(total);

  const payFullChk = document.getElementById('order-pay-full');
  const paidInput = document.getElementById('order-paid-amount');
  if (payFullChk && paidInput && payFullChk.checked) {
    paidInput.value = Math.round(total);
  }
}

async function viewOrderDetail(orderId) {
  const order = state.orders.find(o => o.id === orderId);
  if (!order) return;

  document.getElementById('order-detail-title').textContent = `Chi Tiết Đơn Hàng #${order.id}`;

  const custName = order.customer ? order.customer.name : `Khách #${order.customerId}`;
  const custPhone = order.customer ? order.customer.phone : '--';
  const custEmail = order.customer ? order.customer.email : '--';
  const paid = order.paidAmount != null ? order.paidAmount : (order.status === 'COMPLETED' ? order.totalAmount : 0);
  const debt = Math.max(0, order.totalAmount - paid);

  const itemsHtml = (order.orderItems || []).map((it, idx) => {
    const pName = it.product ? it.product.name : `Sản phẩm #${it.productId}`;
    const pSku = it.product ? it.product.sku : '';
    const lineTotal = it.price * it.quantity;

    return `
      <tr>
        <td>${idx + 1}</td>
        <td>
          <strong>${pName}</strong><br>
          <small style="color: var(--text-light); font-family: monospace;">${pSku}</small>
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
          <span class="badge ${order.status === 'COMPLETED' ? 'badge-success' : (order.status === 'CANCELLED' ? 'badge-danger' : 'badge-warning')}">${order.status}</span>
        </div>
      </div>

      <div style="display: grid; grid-template-columns: 1fr 1fr; gap: 16px; margin-bottom: 20px; padding: 12px; background: #F8FAFC; border-radius: 8px;">
        <div>
          <span style="font-size: 11px; font-weight: 700; color: var(--text-muted); text-transform: uppercase;">Khách Hàng:</span>
          <div style="font-weight: 700;">${custName}</div>
          <div style="font-size: 13px;">${custPhone} • ${custEmail}</div>
        </div>
        <div>
          <span style="font-size: 11px; font-weight: 700; color: var(--text-muted); text-transform: uppercase;">Địa Chỉ & Người Lập:</span>
          <div style="font-size: 13px;"><strong>Giao hàng:</strong> ${order.shippingAddress || 'Nhận tại kho'}</div>
          <div style="font-size: 13px;"><strong>Người lập đơn:</strong> ${order.createdByName || 'Quản trị viên'}</div>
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

      <!-- Financial breakdown -->
      <div style="display: grid; grid-template-columns: repeat(3, 1fr); gap: 12px; padding: 12px; background: #FAF7F2; border-radius: 8px; margin-bottom: 16px; border: 1px solid var(--warm-divider);">
        <div>
          <span style="font-size: 11px; font-weight: 700; color: var(--text-secondary); text-transform: uppercase;">Tổng Tiền Đơn:</span>
          <div style="font-size: 16px; font-weight: 800; color: var(--obsidian); margin-top: 2px;">${formatCurrency(order.totalAmount)}</div>
        </div>
        <div>
          <span style="font-size: 11px; font-weight: 700; color: var(--success); text-transform: uppercase;">Đã Thu:</span>
          <div style="font-size: 16px; font-weight: 800; color: var(--success); margin-top: 2px;">${formatCurrency(paid)}</div>
        </div>
        <div>
          <span style="font-size: 11px; font-weight: 700; color: var(--warning); text-transform: uppercase;">Công Nợ Còn Lại:</span>
          <div style="font-size: 16px; font-weight: 800; color: ${debt > 0 ? 'var(--danger)' : 'var(--success)'}; margin-top: 2px;">${formatCurrency(debt)}</div>
        </div>
      </div>

      <!-- Proof of Delivery (Camera + GPS) -->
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

      <!-- Debt & Status Collection Form -->
      <div style="padding: 16px; background: rgba(42, 32, 21, 0.04); border: 1px solid var(--warm-divider); border-radius: 12px;">
        <div style="font-size: 13px; font-weight: 700; color: var(--obsidian); margin-bottom: 12px; display: flex; align-items: center; gap: 8px;">
          <i class="fa-solid fa-hand-holding-dollar" style="color: var(--solar-gold-deep);"></i>
          Thu Nợ & Cập Nhật Trạng Thái Giao Dịch
        </div>
        <div style="display: grid; grid-template-columns: 1fr 1fr auto; gap: 12px; align-items: flex-end;">
          <div>
            <label style="font-size: 12px; font-weight: 600; color: var(--text-secondary); display: block; margin-bottom: 4px;">Tiền Đã Thu (VNĐ):</label>
            <input type="number" id="detail-paid-amount" class="form-control" value="${paid}" min="0" max="${order.totalAmount}" style="font-weight: 700;">
          </div>
          <div>
            <label style="font-size: 12px; font-weight: 600; color: var(--text-secondary); display: block; margin-bottom: 4px;">Trạng Thái:</label>
            <select id="detail-order-status" class="form-control" style="font-weight: 600;">
              <option value="PENDING" ${order.status === 'PENDING' ? 'selected' : ''}>Chờ Xử Lý (PENDING)</option>
              <option value="PROCESSING" ${order.status === 'PROCESSING' ? 'selected' : ''}>Đang Chuẩn Bị (PROCESSING)</option>
              <option value="SHIPPED" ${order.status === 'SHIPPED' ? 'selected' : ''}>Đang Giao Hàng (SHIPPED)</option>
              <option value="COMPLETED" ${order.status === 'COMPLETED' ? 'selected' : ''}>Hoàn Thành (COMPLETED)</option>
              <option value="CANCELLED" ${order.status === 'CANCELLED' ? 'selected' : ''}>Đã Hủy (CANCELLED)</option>
            </select>
          </div>
          <button type="button" class="btn btn-primary" onclick="updateOrderPayment(${order.id})" style="height: 40px;">
            <i class="fa-solid fa-floppy-disk"></i> Lưu Thay Đổi
          </button>
        </div>
      </div>
    </div>
  `;

  // Attach dynamic print handler to the modal's print button
  const printBtn = document.querySelector('#modal-order-detail .modal-footer .btn-secondary');
  if (printBtn) {
    printBtn.onclick = () => printOrderInvoice(order.id);
  }

  openModal('modal-order-detail');
}

async function updateOrderPayment(orderId) {
  const paidVal = parseFloat(document.getElementById('detail-paid-amount').value) || 0;
  const statusVal = document.getElementById('detail-order-status').value;
  try {
    await api(`/api/Orders/${orderId}/Payment`, 'PUT', {
      paidAmount: paidVal,
      status: statusVal
    });
    showToast('Cập nhật thanh toán & trạng thái đơn hàng thành công!', 'success');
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

function printOrderInvoice(orderId) {
  const order = state.orders.find(o => o.id === orderId);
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
      <!-- Header -->
      <div style="display: flex; justify-content: space-between; border-bottom: 2px solid #1E1D1B; padding-bottom: 16px; margin-bottom: 20px;">
        <div>
          <h1 style="font-size: 22px; font-weight: 900; margin: 0; color: #1E1D1B; letter-spacing: -0.5px;">KHO VẬT TƯ & PHÂN PHỐI PRO</h1>
          <div style="font-size: 12px; color: #555; margin-top: 4px;">Địa chỉ: 123 Đại Lộ Doanh Nghiệp, Quận 1, TP. Hồ Chí Minh</div>
          <div style="font-size: 12px; color: #555;">Hotline: 0987.654.321 • Email: contact@khohangpro.vn</div>
          <div style="font-size: 12px; color: #555;">Mã số thuế: 0314988721</div>
        </div>
        <div style="text-align: right;">
          <h2 style="font-size: 20px; font-weight: 800; color: #B45309; margin: 0;">HÓA ĐƠN BÁN HÀNG</h2>
          <div style="font-size: 14px; font-weight: 700; margin-top: 4px;">Mã số: #HD-${order.id}</div>
          <div style="font-size: 12px; color: #555; margin-top: 2px;">Ngày: ${formatDate(order.orderDate)}</div>
          <div style="font-size: 12px; margin-top: 4px;"><span style="display: inline-block; padding: 2px 8px; border-radius: 4px; background: #EEE; font-weight: 700;">${order.status}</span></div>
        </div>
      </div>

      <!-- Customer & Shipping info -->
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

      <!-- Items table -->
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

      <!-- Totals -->
      <div style="display: flex; justify-content: flex-end; margin-bottom: 30px;">
        <div style="width: 320px; border: 1px solid #DDD; border-radius: 8px; padding: 14px; background: #FAFAFA;">
          <div style="display: flex; justify-content: space-between; font-size: 14px; margin-bottom: 8px;">
            <span>Tổng cộng tiền hàng:</span>
            <strong style="font-size: 16px;">${formatCurrency(order.totalAmount)}</strong>
          </div>
          <div style="display: flex; justify-content: space-between; font-size: 13px; color: #15803D; margin-bottom: 8px;">
            <span>Tiền đã thanh toán:</span>
            <strong style="font-size: 15px;">${formatCurrency(paid)}</strong>
          </div>
          <div style="display: flex; justify-content: space-between; font-size: 14px; color: #B45309; border-top: 1px dashed #CCC; padding-top: 8px;">
            <span>Còn nợ lại:</span>
            <strong style="font-size: 16px;">${formatCurrency(debt)}</strong>
          </div>
        </div>
      </div>

      <!-- Signatures -->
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

// ==========================================
// 9. VIEW 5: CUSTOMERS MODULE
// ==========================================
async function loadCustomers(force = false) {
  if (state.customers && state.customers.length && !force) {
    renderCustomersTable(state.customers);
    return;
  }
  try {
    state.customers = await api('/api/Customers');
    renderCustomersTable(state.customers);
  } catch (err) {
    showToast(`Lỗi tải danh sách khách hàng: ${err.message}`, 'error');
  }
}

function renderCustomersTable(customers) {
  const tbody = document.getElementById('table-customers-body');
  if (!customers.length) {
    tbody.innerHTML = `<tr><td colspan="7" class="text-center" style="padding: 32px; color: var(--text-muted);">Chưa có khách hàng nào.</td></tr>`;
    return;
  }

  tbody.innerHTML = customers.map(c => `
    <tr>
      <td style="font-family: monospace; font-weight: 700;">#${c.id}</td>
      <td style="font-weight: 600;">${c.name}</td>
      <td><span style="font-family: monospace;">${c.phone}</span></td>
      <td>${c.email || '--'}</td>
      <td style="font-size: 13px; color: var(--text-muted); max-width: 250px;">${c.address || '--'}</td>
      <td style="font-weight: 700; color: var(--obsidian);">${formatCurrency(c.totalPurchased)}</td>
      <td>
        <button class="icon-btn" onclick="openCustomerHistory(${c.id})" title="Lịch sử giao dịch & đối soát công nợ">
          <i class="fa-solid fa-clock-rotate-left"></i>
        </button>
        <button class="icon-btn" onclick="openEditCustomerModal(${c.id})" title="Sửa"><i class="fa-solid fa-pen"></i></button>
        <button class="icon-btn danger" onclick="deleteCustomer(${c.id})" title="Xóa"><i class="fa-solid fa-trash"></i></button>
      </td>
    </tr>
  `).join('');
}

async function openCustomerHistory(customerId) {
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
      let stBadge = o.status === 'COMPLETED' ? '<span class="badge badge-success">Hoàn thành</span>' :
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

function openAddCustomerModal() {
  document.getElementById('modal-customer-title').textContent = 'Thêm Khách Hàng Mới';
  document.getElementById('form-customer').reset();
  document.getElementById('cust-id').value = '';
  openModal('modal-customer');
}

function openEditCustomerModal(id) {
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

async function deleteCustomer(id) {
  if (!confirm('Bạn có chắc chắn muốn xóa khách hàng này?')) return;
  try {
    await api(`/api/Customers/${id}`, 'DELETE');
    showToast('Đã xóa khách hàng thành công.', 'success');
    loadCustomers(true);
  } catch (err) {
    showToast(`Không thể xóa khách hàng: ${err.message}`, 'error');
  }
}

// ==========================================
// 10. VIEW 6: SUPPLIERS MODULE
// ==========================================
async function loadSuppliers(force = false) {
  if (state.suppliers && state.suppliers.length && !force) {
    renderSuppliersTable(state.suppliers);
    return;
  }
  try {
    state.suppliers = await api('/api/Suppliers');
    renderSuppliersTable(state.suppliers);
  } catch (err) {
    showToast(`Lỗi tải nhà cung cấp: ${err.message}`, 'error');
  }
}

function renderSuppliersTable(suppliers) {
  const tbody = document.getElementById('table-suppliers-body');
  if (!suppliers.length) {
    tbody.innerHTML = `<tr><td colspan="6" class="text-center" style="padding: 32px; color: var(--text-muted);">Chưa có nhà cung cấp nào.</td></tr>`;
    return;
  }

  tbody.innerHTML = suppliers.map(s => `
    <tr>
      <td style="font-family: monospace; font-weight: 700;">#${s.id}</td>
      <td style="font-weight: 600;">${s.name}</td>
      <td><span style="font-family: monospace;">${s.phone}</span></td>
      <td>${s.email || '--'}</td>
      <td style="font-size: 13px; color: var(--text-muted); max-width: 280px;">${s.address || '--'}</td>
      <td>
        <button class="icon-btn" onclick="openEditSupplierModal(${s.id})" title="Sửa"><i class="fa-solid fa-pen"></i></button>
        <button class="icon-btn danger" onclick="deleteSupplier(${s.id})" title="Xóa"><i class="fa-solid fa-trash"></i></button>
      </td>
    </tr>
  `).join('');
}

function openAddSupplierModal() {
  document.getElementById('modal-supplier-title').textContent = 'Thêm Nhà Cung Cấp Mới';
  document.getElementById('form-supplier').reset();
  document.getElementById('sup-id').value = '';
  openModal('modal-supplier');
}

function openEditSupplierModal(id) {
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

async function deleteSupplier(id) {
  if (!confirm('Bạn có chắc chắn muốn xóa nhà cung cấp này?')) return;
  try {
    await api(`/api/Suppliers/${id}`, 'DELETE');
    showToast('Đã xóa nhà cung cấp thành công.', 'success');
    loadSuppliers(true);
  } catch (err) {
    showToast(`Không thể xóa NCC: ${err.message}`, 'error');
  }
}

// ==========================================
// 11. VIEW 7: CATEGORIES MODULE
// ==========================================
async function loadCategories(force = false) {
  if (state.categories && state.categories.length && !force) {
    renderCategoriesTable(state.categories);
    return;
  }
  try {
    state.categories = await api('/api/Categories');
    renderCategoriesTable(state.categories);
  } catch (err) {
    showToast(`Lỗi tải danh mục: ${err.message}`, 'error');
  }
}

function renderCategoriesTable(categories) {
  const tbody = document.getElementById('table-categories-body');
  if (!categories.length) {
    tbody.innerHTML = `<tr><td colspan="5" class="text-center" style="padding: 32px; color: var(--text-muted);">Chưa có danh mục nào.</td></tr>`;
    return;
  }

  tbody.innerHTML = categories.map(c => `
    <tr>
      <td style="font-family: monospace; font-weight: 700;">#${c.id}</td>
      <td style="font-weight: 600; color: var(--primary);">${c.name}</td>
      <td style="font-size: 13px; color: var(--text-muted);">${c.description || '--'}</td>
      <td><span class="badge badge-secondary">${(state.products.filter(p => p.categoryId === c.id)).length} SP</span></td>
      <td>
        <button class="icon-btn" onclick="openEditCategoryModal(${c.id})" title="Sửa"><i class="fa-solid fa-pen"></i></button>
        <button class="icon-btn danger" onclick="deleteCategory(${c.id})" title="Xóa"><i class="fa-solid fa-trash"></i></button>
      </td>
    </tr>
  `).join('');
}

function openAddCategoryModal() {
  document.getElementById('modal-category-title').textContent = 'Thêm Danh Mục Hàng Hóa';
  document.getElementById('form-category').reset();
  document.getElementById('cat-id').value = '';
  openModal('modal-category');
}

function openEditCategoryModal(id) {
  const cat = state.categories.find(c => c.id === id);
  if (!cat) return;

  document.getElementById('modal-category-title').textContent = 'Chỉnh Sửa Danh Mục';
  document.getElementById('cat-id').value = cat.id;
  document.getElementById('cat-name').value = cat.name;
  document.getElementById('cat-desc').value = cat.description || '';
  openModal('modal-category');
}

async function deleteCategory(id) {
  if (!confirm('Bạn có chắc chắn muốn xóa danh mục này?')) return;
  try {
    await api(`/api/Categories/${id}`, 'DELETE');
    showToast('Đã xóa danh mục thành công.', 'success');
    loadCategories(true);
  } catch (err) {
    showToast(`Không thể xóa danh mục: ${err.message}`, 'error');
  }
}

// ==========================================
// 12. VIEW 8: USERS & AUDIT LOGS MODULE
// ==========================================
async function loadUsers(force = false) {
  try {
    if (!state.users || !state.users.length || force) {
      state.users = await api('/api/Users');
    }
    renderUsersTable(state.users);
    loadAuditLogs();
  } catch (err) {
    showToast(`Lỗi tải danh sách người dùng: ${err.message}`, 'error');
  }
}

function renderUsersTable(users) {
  const tbody = document.getElementById('table-users-body');
  if (!users.length) {
    tbody.innerHTML = `<tr><td colspan="6" class="text-center" style="padding: 32px; color: var(--text-muted);">Chưa có dữ liệu người dùng.</td></tr>`;
    return;
  }

  const currentUserId = state.user ? state.user.id : null;
  const primaryAdminEmail = 'trin99832@gmail.com';

  tbody.innerHTML = users.map(u => {
    const isAdmin = String(u.role || '').toLowerCase() === 'admin';
    const isPrimary = String(u.email || '').toLowerCase() === primaryAdminEmail;
    const isSelf = u.id === currentUserId;
    const nextRole = isAdmin ? 'Employee' : 'Admin';
    const disabledAttr = (isPrimary || isSelf) ? 'disabled style="opacity:0.45;cursor:not-allowed;"' : '';

    return `
      <tr>
        <td style="font-family: monospace; font-weight: 700;">#${u.id}</td>
        <td style="font-weight: 600;">${escapeHtml(u.name)}</td>
        <td>${escapeHtml(u.email)}</td>
        <td>
          <span class="badge ${isAdmin ? 'badge-primary' : 'badge-secondary'}">
            ${isAdmin ? '<i class="fa-solid fa-shield"></i> Admin' : '<i class="fa-solid fa-user"></i> Nhân viên'}
          </span>
        </td>
        <td style="font-size: 13px; color: var(--text-muted);">${formatDate(u.createdAt)}</td>
        <td>
          <div style="display: flex; gap: 6px;">
            <button type="button" class="btn btn-secondary btn-sm" ${disabledAttr}
              onclick="toggleUserRole(${u.id}, '${nextRole}', '${escapeHtml(u.email)}')"
              title="${isPrimary ? 'Không thể hạ quyền Admin gốc' : (isSelf ? 'Không thể tự đổi quyền mình' : `Đổi sang ${nextRole}`)}">
              <i class="fa-solid fa-user-gear"></i> ${isAdmin ? 'Hạ Nhân viên' : 'Lên Admin'}
            </button>
            <button type="button" class="icon-btn danger" ${disabledAttr}
              onclick="deleteUserAccount(${u.id}, '${escapeHtml(u.email)}')"
              title="Xóa tài khoản">
              <i class="fa-solid fa-trash"></i>
            </button>
          </div>
        </td>
      </tr>
    `;
  }).join('');
}

async function toggleUserRole(userId, newRole, email) {
  if (!confirm(`Đổi vai trò của ${email} sang ${newRole}?`)) return;
  try {
    const res = await api(`/api/Users/${userId}/role`, 'PUT', { role: newRole });
    showToast(res.message || 'Đã cập nhật phân quyền!', 'success');
    await loadUsers(true);
  } catch (err) {
    showToast(`Lỗi đổi quyền: ${err.message}`, 'error');
  }
}

async function deleteUserAccount(userId, email) {
  if (!confirm(`Bạn có chắc chắn muốn xóa tài khoản ${email}?`)) return;
  try {
    const res = await api(`/api/Users/${userId}`, 'DELETE');
    showToast(res.message || 'Đã xóa tài khoản!', 'success');
    await loadUsers(true);
  } catch (err) {
    showToast(`Không thể xóa tài khoản: ${err.message}`, 'error');
  }
}

async function loadAuditLogs() {
  const tbody = document.getElementById('table-audit-logs-body');
  if (!tbody) return;
  try {
    const logs = await api('/api/AuditLogs?limit=50');
    if (!logs || !logs.length) {
      tbody.innerHTML = `<tr><td colspan="5" class="text-center" style="padding: 24px; color: var(--text-muted);">Chưa có nhật ký thao tác nào.</td></tr>`;
      return;
    }
    tbody.innerHTML = logs.map(l => `
      <tr>
        <td style="font-size: 12px; color: var(--text-muted); white-space: nowrap;">${formatDate(l.createdAt)}</td>
        <td style="font-weight: 600;">${escapeHtml(l.actorName || l.actorEmail || 'Hệ thống')}</td>
        <td><span class="badge badge-secondary">${escapeHtml(l.action)}</span></td>
        <td style="font-family: monospace; font-size: 12px;">${escapeHtml(l.entityType)}${l.entityId ? ` #${l.entityId}` : ''}</td>
        <td style="font-size: 12.5px;">${escapeHtml(l.details)}</td>
      </tr>
    `).join('');
  } catch (err) {
    tbody.innerHTML = `<tr><td colspan="5" class="text-center" style="padding: 20px; color: var(--text-muted);">Chỉ tài khoản Admin mới xem được nhật ký hệ thống.</td></tr>`;
  }
}

// ==========================================
// 12.1 VIEW 9: REPORTS & FINANCIAL ANALYTICS
// ==========================================
// Tối ưu hóa: Tái sử dụng trực tiếp loadDashboard và dữ liệu state.overview có sẵn, không gọi thêm API
async function loadReports(force = false) {
  await loadDashboard(force);
}

function printReportSummary() {
  document.body.classList.add('printing-report');
  window.print();
  setTimeout(() => {
    document.body.classList.remove('printing-report');
  }, 1000);
}

// ==========================================
// 13. FORM SUBMISSIONS & EVENT LISTENERS
// ==========================================
function setupEventListeners() {
  // Login Form
  document.getElementById('form-login').addEventListener('submit', async (e) => {
    e.preventDefault();
    const email = document.getElementById('login-email').value.trim();
    const password = document.getElementById('login-password').value;

    try {
      const res = await api('/api/Auth/Login', 'POST', { email, password });
      state.token = res.token;
      state.user = res.user;

      localStorage.setItem('kho_jwt_token', state.token);
      localStorage.setItem('kho_user', JSON.stringify(state.user));

      updateUserUI();
      closeModal('modal-login');
      showToast(`Chào mừng ${state.user.name} quay trở lại!`, 'success');
      initializeApp();
    } catch (err) {
      showToast(err.message, 'error');
    }
  });

  // Google Sign-In Credential Handler
  window.handleGoogleCredentialResponse = async function(response) {
    if (!response || !response.credential) {
      showToast('Không nhận được thông tin xác thực từ Google.', 'error');
      return;
    }

    try {
      showToast('Đang xác thực tài khoản Google...', 'info');
      const res = await api('/api/Auth/GoogleLogin', 'POST', { idToken: response.credential });
      state.token = res.token;
      state.user = res.user;

      localStorage.setItem('kho_jwt_token', state.token);
      localStorage.setItem('kho_user', JSON.stringify(state.user));

      updateUserUI();
      closeModal('modal-login');
      showToast(`Đăng nhập Google thành công! Xin chào ${state.user.name}`, 'success');
      initializeApp();
    } catch (err) {
      showToast(`Đăng nhập Google thất bại: ${err.message}`, 'error');
    }
  };

  // Product Form (Add / Edit)
  document.getElementById('form-product').addEventListener('submit', async (e) => {
    e.preventDefault();
    const id = document.getElementById('prod-id').value;
    const hasExpiry = document.getElementById('prod-has-expiry').checked;
    const expDate = hasExpiry ? document.getElementById('prod-expiry-date').value : null;
    const mfgDate = hasExpiry ? document.getElementById('prod-mfg-date').value : null;
    const salePrice = parseFloat(document.getElementById('prod-price').value) || 0;
    const rawCost = document.getElementById('prod-cost-price').value;
    const costPrice = rawCost !== '' ? (parseFloat(rawCost) || 0) : Math.round(salePrice * 0.78);

    const data = {
      sku: document.getElementById('prod-sku').value.trim(),
      name: document.getElementById('prod-name').value.trim(),
      categoryId: parseInt(document.getElementById('prod-category').value),
      price: salePrice,
      costPrice: costPrice,
      minStockLevel: parseInt(document.getElementById('prod-min-stock').value) || 0,
      stockQuantity: parseInt(document.getElementById('prod-stock').value) || 0,
      imageUrl: document.getElementById('prod-image').value.trim() || null,
      expiryDate: expDate ? new Date(expDate).toISOString() : null,
      manufacturingDate: mfgDate ? new Date(mfgDate).toISOString() : null
    };

    try {
      if (id) {
        data.id = parseInt(id);
        await api(`/api/Products/${id}`, 'PUT', data);
        showToast('Cập nhật sản phẩm thành công!', 'success');
      } else {
        await api('/api/Products', 'POST', data);
        showToast('Thêm sản phẩm mới thành công!', 'success');
      }
      closeModal('modal-product');
      loadProducts(true);
      if (state.currentView === 'dashboard') loadDashboard(true);
    } catch (err) {
      showToast(err.message, 'error');
    }
  });

  // Transaction / Voucher Form (Add Multi-Item Voucher)
  document.getElementById('form-transaction').addEventListener('submit', async (e) => {
    e.preventDefault();
    const type = document.getElementById('tx-type').value;
    const supVal = document.getElementById('tx-supplier').value;
    const custVal = document.getElementById('tx-customer').value;

    const items = [];
    document.querySelectorAll('.tx-item-row').forEach(row => {
      const prodId = parseInt(row.querySelector('.tx-item-product').value);
      const unit = row.querySelector('.tx-item-unit').value.trim() || 'Cái';
      const qty = parseInt(row.querySelector('.tx-item-qty').value) || 0;
      const unitPrice = parseFloat(row.querySelector('.tx-item-price').value) || 0;
      const itemNote = row.querySelector('.tx-item-note').value.trim() || null;

      if (prodId && qty !== 0) {
        items.push({
          productId: prodId,
          quantity: qty,
          unit: unit,
          unitPrice: unitPrice,
          note: itemNote
        });
      }
    });

    if (!items.length) {
      showToast('Vui lòng chọn ít nhất 1 mặt hàng hợp lệ!', 'warning');
      return;
    }

    const data = {
      voucherNumber: document.getElementById('tx-voucher-number').value.trim() || null,
      type: type,
      warehouseName: document.getElementById('tx-warehouse').value.trim() || 'Kho chính',
      supplierId: (type === 'IN' && supVal) ? parseInt(supVal) : null,
      customerId: (type === 'OUT' && custVal) ? parseInt(custVal) : null,
      partnerName: document.getElementById('tx-partner').value.trim() || null,
      delivererName: document.getElementById('tx-deliverer').value.trim() || null,
      warehouseKeeperName: document.getElementById('tx-keeper').value.trim() || null,
      receiverName: document.getElementById('tx-receiver').value.trim() || null,
      accountantName: document.getElementById('tx-accountant').value.trim() || null,
      managerName: document.getElementById('tx-manager').value.trim() || null,
      note: document.getElementById('tx-note').value.trim() || null,
      items: items
    };

    try {
      const created = await api('/api/InventoryVouchers', 'POST', data);
      showToast(`Lập phiếu kho (${created.voucherNumber}) thành công! Tồn kho đã được cập nhật.`, 'success');
      closeModal('modal-transaction');
      await loadTransactions(true);
      loadProducts();
      if (state.currentView === 'dashboard') loadDashboard();
      if (created && created.id) {
        viewVoucherDetail(created.id);
      }
    } catch (err) {
      showToast(err.message, 'error');
    }
  });

  // Create Order Form
  document.getElementById('form-create-order').addEventListener('submit', async (e) => {
    e.preventDefault();
    const custId = parseInt(document.getElementById('order-customer').value);
    const status = document.getElementById('order-status').value;
    const address = document.getElementById('order-shipping-address').value.trim();

    const rows = document.querySelectorAll('.order-item-row');
    const orderItems = [];

    rows.forEach(row => {
      const select = row.querySelector('.item-product');
      const qtyInput = row.querySelector('.item-qty');
      const prodId = parseInt(select.value);
      const qty = parseInt(qtyInput.value) || 0;
      const selectedOption = select.options[select.selectedIndex];
      const price = parseFloat(selectedOption.getAttribute('data-price')) || 0;

      if (prodId && qty > 0) {
        orderItems.push({
          productId: prodId,
          quantity: qty,
          price: price
        });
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
      status: status,
      paidAmount: paidAmount,
      shippingAddress: address,
      orderItems: orderItems
    };

    try {
      const created = await api('/api/Orders', 'POST', payload);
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

  // Customer Form
  document.getElementById('form-customer').addEventListener('submit', async (e) => {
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
        data.id = parseInt(id);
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

  // Supplier Form
  document.getElementById('form-supplier').addEventListener('submit', async (e) => {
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
        data.id = parseInt(id);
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

  // Category Form
  document.getElementById('form-category').addEventListener('submit', async (e) => {
    e.preventDefault();
    const id = document.getElementById('cat-id').value;
    const data = {
      name: document.getElementById('cat-name').value.trim(),
      description: document.getElementById('cat-desc').value.trim() || null
    };

    try {
      if (id) {
        data.id = parseInt(id);
        await api(`/api/Categories/${id}`, 'PUT', data);
        showToast('Cập nhật danh mục thành công!', 'success');
      } else {
        await api('/api/Categories', 'POST', data);
        showToast('Thêm danh mục mới thành công!', 'success');
      }
      closeModal('modal-category');
      loadCategories(true);
    } catch (err) {
      showToast(err.message, 'error');
    }
  });

  // User Form
  document.getElementById('form-user').addEventListener('submit', async (e) => {
    e.preventDefault();
    const data = {
      name: document.getElementById('user-name').value.trim(),
      email: document.getElementById('user-email').value.trim(),
      password: document.getElementById('user-password').value,
      role: document.getElementById('user-role').value
    };

    try {
      await api('/api/Users', 'POST', data);
      showToast('Tạo người dùng mới thành công!', 'success');
      closeModal('modal-user');
      loadUsers(true);
    } catch (err) {
      showToast(err.message, 'error');
    }
  });

  // Search & Filter event bindings
  // Product Search & Shelf Filter
  function applyProductFilters() {
    const q = document.getElementById('search-product').value.toLowerCase().trim();
    const cat = document.getElementById('filter-product-cat').value;
    const shelf = document.getElementById('filter-product-shelf').value;
    const now = new Date();

    const filtered = state.products.filter(p => {
      const matchQ = p.name.toLowerCase().includes(q) || p.sku.toLowerCase().includes(q);
      const matchCat = cat === 'ALL' || p.categoryId == cat;
      
      let matchShelf = true;
      if (shelf === 'EXPIRED') {
        matchShelf = p.expiryDate && new Date(p.expiryDate) < now;
      } else if (shelf === 'EXPIRING') {
        if (p.expiryDate) {
          const diff = (new Date(p.expiryDate) - now) / (1000 * 60 * 60 * 24);
          matchShelf = diff >= 0 && diff <= 30;
        } else {
          matchShelf = false;
        }
      } else if (shelf === 'OLD_STOCK') {
        if (!p.expiryDate && p.createdAt) {
          const days = (now - new Date(p.createdAt)) / (1000 * 60 * 60 * 24);
          matchShelf = days > 90;
        } else {
          matchShelf = false;
        }
      } else if (shelf === 'VERY_OLD_STOCK') {
        if (!p.expiryDate && p.createdAt) {
          const days = (now - new Date(p.createdAt)) / (1000 * 60 * 60 * 24);
          matchShelf = days > 180;
        } else {
          matchShelf = false;
        }
      }

      return matchQ && matchCat && matchShelf;
    });

    renderProductsList(filtered);
  }

  document.getElementById('search-product').addEventListener('input', applyProductFilters);
  document.getElementById('filter-product-cat').addEventListener('change', applyProductFilters);
  document.getElementById('filter-product-shelf').addEventListener('change', applyProductFilters);

  // Inventory Filter by type & search
  function applyVoucherFilters() {
    const activeBtn = document.querySelector('#filter-tx-type .btn.active');
    const type = activeBtn ? activeBtn.getAttribute('data-type') : 'ALL';
    const q = document.getElementById('search-transaction').value.toLowerCase().trim();

    const filtered = (state.vouchers || []).filter(v => {
      const matchType = type === 'ALL' || v.type === type;
      const itemsMatch = (v.items || []).some(it =>
        (it.product && it.product.name.toLowerCase().includes(q)) ||
        (it.product && it.product.sku && it.product.sku.toLowerCase().includes(q))
      );
      const matchQ = !q ||
        (v.voucherNumber && v.voucherNumber.toLowerCase().includes(q)) ||
        (v.partnerName && v.partnerName.toLowerCase().includes(q)) ||
        (v.warehouseName && v.warehouseName.toLowerCase().includes(q)) ||
        (v.note && v.note.toLowerCase().includes(q)) ||
        (v.id.toString() === q) ||
        itemsMatch;
      return matchType && matchQ;
    });
    renderTransactionsTable(filtered);
  }

  document.getElementById('search-transaction').addEventListener('input', applyVoucherFilters);

  document.querySelectorAll('#filter-tx-type .btn').forEach(btn => {
    btn.addEventListener('click', () => {
      document.querySelectorAll('#filter-tx-type .btn').forEach(b => b.classList.remove('active'));
      btn.classList.add('active');
      applyVoucherFilters();
    });
  });

  // Order status & debt filters
  function applyOrderFilters() {
    const status = document.getElementById('filter-order-status').value;
    const debtFilter = document.getElementById('filter-order-debt')?.value || 'ALL';
    const q = document.getElementById('search-orders').value.toLowerCase().trim();

    const filtered = state.orders.filter(o => {
      const matchStatus = status === 'ALL' || o.status === status;
      const custName = o.customer ? o.customer.name.toLowerCase() : '';
      const creatorName = o.createdByName ? o.createdByName.toLowerCase() : '';
      const matchQ = !q || o.id.toString().includes(q) || custName.includes(q) || creatorName.includes(q);

      const paid = o.paidAmount != null ? o.paidAmount : (o.status === 'COMPLETED' ? o.totalAmount : 0);
      const debt = Math.max(0, o.totalAmount - paid);

      let matchDebt = true;
      if (debtFilter === 'DEBT') {
        matchDebt = debt > 0.01;
      } else if (debtFilter === 'PAID') {
        matchDebt = debt <= 0.01;
      } else if (debtFilter === 'UNPAID') {
        matchDebt = paid <= 0.01;
      }

      return matchStatus && matchQ && matchDebt;
    });

    renderOrdersTable(filtered);
  }

  document.getElementById('search-orders').addEventListener('input', applyOrderFilters);
  document.getElementById('filter-order-status').addEventListener('change', applyOrderFilters);
  document.getElementById('filter-order-debt')?.addEventListener('change', applyOrderFilters);

  // Buttons to open modals
  document.getElementById('btn-add-product').addEventListener('click', openAddProductModal);
  document.getElementById('btn-add-transaction').addEventListener('click', openCreateTransactionModal);
  document.getElementById('btn-create-order').addEventListener('click', openCreateOrderModal);
  document.getElementById('btn-add-customer').addEventListener('click', openAddCustomerModal);
  document.getElementById('btn-add-supplier').addEventListener('click', openAddSupplierModal);
  document.getElementById('btn-add-category').addEventListener('click', openAddCategoryModal);
  document.getElementById('btn-add-user').addEventListener('click', () => {
    document.getElementById('form-user').reset();
    openModal('modal-user');
  });
  document.getElementById('btn-refresh-audit-logs')?.addEventListener('click', loadAuditLogs);
  document.getElementById('btn-export-products-csv')?.addEventListener('click', exportProductsCsvWeb);
  document.getElementById('btn-export-orders-csv')?.addEventListener('click', exportOrdersCsvWeb);

  document.getElementById('order-pay-full')?.addEventListener('change', (e) => {
    const paidInput = document.getElementById('order-paid-amount');
    if (!paidInput) return;
    paidInput.readOnly = e.target.checked;
    if (e.target.checked) {
      recalculateOrderTotal();
    }
  });

  setupChatbotEvents();

  // Product Image drag & drop
  const dropzone = document.getElementById('prod-dropzone');
  if (dropzone) {
    ['dragenter', 'dragover'].forEach(eventName => {
      dropzone.addEventListener(eventName, (e) => {
        e.preventDefault();
        e.stopPropagation();
        dropzone.classList.add('drag-over');
      });
    });
    ['dragleave', 'drop'].forEach(eventName => {
      dropzone.addEventListener(eventName, (e) => {
        e.preventDefault();
        e.stopPropagation();
        dropzone.classList.remove('drag-over');
      });
    });
    dropzone.addEventListener('drop', (e) => {
      const dt = e.dataTransfer;
      const files = dt.files;
      if (files && files.length > 0) {
        handleProductImageUpload({ target: { files: files } });
      }
    });
  }
}

// ==========================================
// 14. MODAL HELPERS & UTILITIES
// ==========================================
function openModal(modalId) {
  const modal = document.getElementById(modalId);
  if (modal) modal.classList.add('active');
}

function closeModal(modalId) {
  const modal = document.getElementById(modalId);
  if (modal) modal.classList.remove('active');
}

// Quick demo login fill
function quickFillLogin(email, password) {
  document.getElementById('login-email').value = email;
  document.getElementById('login-password').value = password;
  document.getElementById('form-login').dispatchEvent(new Event('submit'));
}

// ==========================================
// 14.1 CSV EXPORTERS FOR WEB
// ==========================================
function downloadCsvFile(filename, rows) {
  const csvContent = '\uFEFF' + rows.map(row =>
    row.map(cell => `"${String(cell ?? '').replace(/"/g, '""')}"`).join(',')
  ).join('\r\n');
  const blob = new Blob([csvContent], { type: 'text/csv;charset=utf-8;' });
  const link = document.createElement('a');
  link.href = URL.createObjectURL(blob);
  link.download = filename;
  document.body.appendChild(link);
  link.click();
  document.body.removeChild(link);
  URL.revokeObjectURL(link.href);
}

function exportProductsCsvWeb() {
  if (!state.products || !state.products.length) {
    showToast('Không có dữ liệu sản phẩm để xuất CSV!', 'warning');
    return;
  }
  const catMap = {};
  (state.categories || []).forEach(c => { catMap[c.id] = c.name; });
  const rows = [['ID', 'SKU', 'Tên sản phẩm', 'Danh mục', 'Giá vốn', 'Giá bán', 'Tồn kho', 'Định mức tối thiểu', 'Hạn sử dụng']];
  state.products.forEach(p => {
    rows.push([
      p.id,
      p.sku,
      p.name,
      catMap[p.categoryId] || 'Khác',
      p.costPrice || 0,
      p.price || 0,
      p.stockQuantity || 0,
      p.minStockLevel || 0,
      p.expiryDate ? p.expiryDate.split('T')[0] : ''
    ]);
  });
  downloadCsvFile(`KhoXR_SanPham_${Date.now()}.csv`, rows);
  showToast(`Đã xuất ${state.products.length} sản phẩm ra file CSV.`, 'success');
}

function exportOrdersCsvWeb() {
  if (!state.orders || !state.orders.length) {
    showToast('Chưa có đơn hàng nào để xuất CSV!', 'warning');
    return;
  }
  const rows = [['Mã đơn', 'Khách hàng', 'Ngày đặt', 'Nhân viên', 'Trạng thái', 'Tổng tiền', 'Đã thanh toán', 'Còn nợ']];
  state.orders.forEach(o => {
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
  showToast(`Đã xuất ${state.orders.length} đơn hàng ra file CSV.`, 'success');
}

// ==========================================
// 15. AI CHATBOT & GEMINI API CONNECTION MANAGER
// ==========================================
const chatState = {
  history: [],
  isSending: false,
  config: null
};

function formatChatMessageHtml(text) {
  let safe = escapeHtml(text || '');
  safe = safe.replace(/\*\*(.+?)\*\*/g, '<strong>$1</strong>');
  safe = safe.replace(/`([^`]+)`/g, '<code style="background:rgba(30,29,27,0.08);padding:1px 5px;border-radius:6px;font-size:12px;">$1</code>');
  safe = safe.replace(/\n/g, '<br>');
  return safe;
}

function appendChatMessage(role, text, metaText = '') {
  const container = document.getElementById('chatbot-messages');
  if (!container) return null;

  const wrapper = document.createElement('div');
  wrapper.className = `chat-msg ${role === 'user' ? 'user' : 'bot'}`;

  const bubble = document.createElement('div');
  bubble.className = 'chat-bubble';
  bubble.innerHTML = formatChatMessageHtml(text);
  wrapper.appendChild(bubble);

  if (metaText) {
    const meta = document.createElement('div');
    meta.className = 'chat-meta';
    meta.textContent = metaText;
    wrapper.appendChild(meta);
  }

  container.appendChild(wrapper);
  container.scrollTop = container.scrollHeight;
  return wrapper;
}

function openChatbotPanel() {
  const panel = document.getElementById('chatbot-panel');
  if (!panel) return;
  panel.classList.add('active');
  panel.setAttribute('aria-hidden', 'false');
  loadAiConfigSummary();
  setTimeout(() => document.getElementById('chatbot-input')?.focus(), 180);
}

function closeChatbotPanel() {
  const panel = document.getElementById('chatbot-panel');
  if (!panel) return;
  panel.classList.remove('active');
  panel.setAttribute('aria-hidden', 'true');
}

function toggleChatbotPanel() {
  const panel = document.getElementById('chatbot-panel');
  if (!panel) return;
  if (panel.classList.contains('active')) {
    closeChatbotPanel();
  } else {
    openChatbotPanel();
  }
}

async function loadAiConfigSummary() {
  if (!state.token) return null;
  try {
    const cfg = await api('/api/Chat/Config');
    chatState.config = cfg;
    const sub = document.getElementById('chatbot-model-subtitle');
    if (sub) {
      if (!cfg.isEnabled) {
        sub.textContent = 'Chatbot đang tắt • Bấm cài đặt để bật';
      } else if (!cfg.hasApiKey) {
        sub.textContent = 'Chưa có API Key • Cần cấu hình';
      } else {
        sub.textContent = `${cfg.modelName || 'gemini-3.5-flash'} • Dữ liệu máy chủ trực tiếp`;
      }
    }
    return cfg;
  } catch (err) {
    return null;
  }
}

async function openAiConfigModal() {
  const testBox = document.getElementById('ai-cfg-test-result');
  if (testBox) {
    testBox.style.display = 'none';
    testBox.textContent = '';
  }

  const cfg = await loadAiConfigSummary();
  if (cfg) {
    document.getElementById('ai-cfg-enabled').checked = !!cfg.isEnabled;
    document.getElementById('ai-cfg-apikey').value = cfg.apiKey || '';
    document.getElementById('ai-cfg-masked-hint').textContent = cfg.hasApiKey
      ? `Khóa hiện tại: ${cfg.maskedApiKey}`
      : 'Chưa cấu hình API Key';

    const modelSelect = document.getElementById('ai-cfg-model');
    if (cfg.modelName && !Array.from(modelSelect.options).some(o => o.value === cfg.modelName)) {
      const opt = document.createElement('option');
      opt.value = cfg.modelName;
      opt.textContent = cfg.modelName;
      modelSelect.appendChild(opt);
    }
    if (cfg.modelName) modelSelect.value = cfg.modelName;

    document.getElementById('ai-cfg-prompt').value = cfg.systemPrompt || '';
    const statusBadge = document.getElementById('ai-config-status-badge');
    if (statusBadge) {
      statusBadge.textContent = cfg.isEnabled ? 'Đang bật' : 'Đang tắt';
      statusBadge.className = `badge ${cfg.isEnabled ? 'badge-success' : 'badge-danger'}`;
    }

    const updatedMeta = document.getElementById('ai-cfg-updated-meta');
    if (updatedMeta) {
      updatedMeta.textContent = `Cập nhật lần cuối: ${formatDate(cfg.updatedAt)} bởi ${cfg.updatedBy || 'System'}`;
    }

    const isAdmin = !!cfg.isAdmin;
    document.getElementById('btn-save-ai-config').disabled = !isAdmin;
    document.getElementById('btn-test-ai-connection').disabled = !isAdmin;
    if (!isAdmin && testBox) {
      testBox.style.display = 'block';
      testBox.style.background = 'var(--warning-light)';
      testBox.style.color = 'var(--warning)';
      testBox.textContent = 'Chỉ tài khoản Admin mới có quyền chỉnh sửa hoặc kiểm tra API Key trên máy chủ.';
    }
  }

  openModal('modal-ai-config');
}

async function sendChatMessage(rawText) {
  const text = (rawText || '').trim();
  if (!text || chatState.isSending) return;
  if (!state.token) {
    openModal('modal-login');
    return;
  }

  const input = document.getElementById('chatbot-input');
  const sendBtn = document.getElementById('btn-chat-send');
  if (input) input.value = '';

  appendChatMessage('user', text);
  chatState.isSending = true;
  if (sendBtn) sendBtn.disabled = true;

  const loadingEl = appendChatMessage('bot', 'Đang đọc dữ liệu máy chủ và phân tích...');

  try {
    const res = await api('/api/Chat/Ask', 'POST', {
      message: text,
      history: chatState.history.slice(-10)
    });

    if (loadingEl) loadingEl.remove();

    const reply = res.reply || 'Không nhận được nội dung phản hồi.';
    const meta = res.modelUsed ? `Model: ${res.modelUsed} • Nguồn: SQL Server KhoXR` : '';
    appendChatMessage('bot', reply, meta);

    chatState.history.push({ role: 'user', text });
    chatState.history.push({ role: 'model', text: reply });
  } catch (err) {
    if (loadingEl) loadingEl.remove();
    appendChatMessage('bot', `Lỗi: ${err.message}`);
  } finally {
    chatState.isSending = false;
    if (sendBtn) sendBtn.disabled = false;
    input?.focus();
  }
}

function setupChatbotEvents() {
  document.getElementById('chatbot-fab')?.addEventListener('click', toggleChatbotPanel);
  document.getElementById('btn-chat-close')?.addEventListener('click', closeChatbotPanel);
  document.getElementById('btn-chat-open-config')?.addEventListener('click', openAiConfigModal);

  document.getElementById('btn-chat-clear')?.addEventListener('click', () => {
    chatState.history = [];
    const container = document.getElementById('chatbot-messages');
    if (container) {
      container.innerHTML = `
        <div class="chat-msg bot">
          <div class="chat-bubble">
            Đã làm mới hội thoại. Hãy đặt câu hỏi về dữ liệu kho hàng, đơn hàng hoặc công nợ!
          </div>
        </div>
      `;
    }
  });

  document.querySelectorAll('.chatbot-chip[data-prompt]').forEach(chip => {
    chip.addEventListener('click', () => {
      const prompt = chip.getAttribute('data-prompt');
      sendChatMessage(prompt);
    });
  });

  document.getElementById('form-chatbot')?.addEventListener('submit', (e) => {
    e.preventDefault();
    const input = document.getElementById('chatbot-input');
    sendChatMessage(input?.value || '');
  });

  document.getElementById('btn-toggle-apikey-visibility')?.addEventListener('click', () => {
    const keyInput = document.getElementById('ai-cfg-apikey');
    const icon = document.querySelector('#btn-toggle-apikey-visibility i');
    if (!keyInput) return;
    const show = keyInput.type === 'password';
    keyInput.type = show ? 'text' : 'password';
    if (icon) icon.className = show ? 'fa-solid fa-eye-slash' : 'fa-solid fa-eye';
  });

  document.getElementById('btn-test-ai-connection')?.addEventListener('click', async () => {
    const btn = document.getElementById('btn-test-ai-connection');
    const testBox = document.getElementById('ai-cfg-test-result');
    const apiKey = document.getElementById('ai-cfg-apikey').value.trim();
    const modelName = document.getElementById('ai-cfg-model').value;

    if (btn) btn.disabled = true;
    if (testBox) {
      testBox.style.display = 'block';
      testBox.style.background = 'rgba(255,255,255,0.8)';
      testBox.style.color = 'var(--obsidian)';
      testBox.textContent = 'Đang kiểm tra kết nối tới Google Gemini API...';
    }

    try {
      const res = await api('/api/Chat/TestConnection', 'POST', {
        apiKey: apiKey || null,
        modelName,
        pingGenerate: true
      });

      if (testBox) {
        testBox.style.background = res.ok ? 'var(--success-light)' : 'var(--danger-light)';
        testBox.style.color = res.ok ? 'var(--success)' : 'var(--danger)';
        const detail = res.ok
          ? `${res.message} (${res.latencyMs}ms)${res.pingReply ? ` — Phản hồi thử [${res.testedModel}]: "${res.pingReply}"` : ''}`
          : res.message;
        testBox.textContent = detail;
      }
    } catch (err) {
      if (testBox) {
        testBox.style.background = 'var(--danger-light)';
        testBox.style.color = 'var(--danger)';
        testBox.textContent = `Lỗi kiểm tra kết nối: ${err.message}`;
      }
    } finally {
      if (btn) btn.disabled = false;
    }
  });

  document.getElementById('form-ai-config')?.addEventListener('submit', async (e) => {
    e.preventDefault();
    const saveBtn = document.getElementById('btn-save-ai-config');
    if (saveBtn) saveBtn.disabled = true;

    try {
      const payload = {
        isEnabled: document.getElementById('ai-cfg-enabled').checked,
        apiKey: document.getElementById('ai-cfg-apikey').value.trim() || null,
        modelName: document.getElementById('ai-cfg-model').value,
        systemPrompt: document.getElementById('ai-cfg-prompt').value.trim()
      };

      const res = await api('/api/Chat/Config', 'PUT', payload);
      showToast(res.message || 'Đã lưu cấu hình API Gemini!', 'success');
      await loadAiConfigSummary();
      closeModal('modal-ai-config');
    } catch (err) {
      showToast(`Lỗi lưu cấu hình API: ${err.message}`, 'error');
    } finally {
      if (saveBtn) saveBtn.disabled = false;
    }
  });
}
