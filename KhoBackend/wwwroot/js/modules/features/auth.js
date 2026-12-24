import { state, chatState, API_BASE } from '../core/state.js';
import { api, setUnauthorizedHandler } from '../core/api.js';
import { openModal, closeModal, showToast } from '../core/ui.js';

const DEFAULT_GOOGLE_CLIENT_ID = '859134073878-kr4krund30dmhbv4q5oaepjegvt3fgu7.apps.googleusercontent.com';
const GIS_MAX_POLL_ATTEMPTS = 60;
let onAuthenticatedCallback = null;
let googleInitialized = false;
let googlePollTimer = null;
let googlePollAttempts = 0;

export function setOnAuthenticatedHandler(fn) {
  onAuthenticatedCallback = fn;
}

function resetInMemorySessionState() {
  state.token = '';
  state.user = null;
  state.products = [];
  state.categories = [];
  state.suppliers = [];
  state.customers = [];
  state.orders = [];
  state.transactions = [];
  state.vouchers = [];
  state.users = [];
  state.overview = null;
  state.currentBarcodeProduct = null;
  state.pendingAutomationHubTab = null;
  state.scrollToAutomationHub = false;
  chatState.history = [];
  chatState.isSending = false;
  chatState.config = null;
}

export function handleUnauthorized() {
  resetInMemorySessionState();
  localStorage.removeItem('kho_jwt_token');
  localStorage.removeItem('kho_user');
  fetch(`${API_BASE}/api/Auth/Logout`, { method: 'POST', credentials: 'same-origin' }).catch(() => {});
  updateUserUI();
  openModal('modal-login');
  initGoogleSignInButton();
}

setUnauthorizedHandler(handleUnauthorized);

export function applyRoleVisibility() {
  const role = String(state.user?.role || '').toLowerCase();
  const isAdmin = role === 'admin';
  const canManage = isAdmin || role === 'manager';

  const navReports = document.getElementById('nav-reports');
  if (navReports) navReports.style.display = canManage ? '' : 'none';

  const navUsers = document.getElementById('nav-users');
  if (navUsers) navUsers.style.display = canManage ? '' : 'none';

  document.querySelectorAll('.drawer-nav-item[data-view="reports"]').forEach(el => {
    el.style.display = canManage ? '' : 'none';
  });

  const drawerUsers = document.getElementById('drawer-nav-users');
  if (drawerUsers) drawerUsers.style.display = isAdmin ? '' : 'none';

  const drawerDividerUsers = document.getElementById('drawer-divider-users');
  if (drawerDividerUsers) drawerDividerUsers.style.display = isAdmin ? '' : 'none';

  const drawerAiConfig = document.getElementById('drawer-open-ai-config');
  if (drawerAiConfig) drawerAiConfig.style.display = canManage ? '' : 'none';

  const chatOpenConfig = document.getElementById('btn-chat-open-config');
  if (chatOpenConfig) chatOpenConfig.style.display = canManage ? '' : 'none';

  const ufOpenConfig = document.getElementById('btn-uf-open-ai-config');
  if (ufOpenConfig) ufOpenConfig.style.display = canManage ? '' : 'none';

  const repHubBtn = document.getElementById('btn-rep-open-automation-hub');
  if (repHubBtn) repHubBtn.style.display = canManage ? '' : 'none';

  document.querySelectorAll('[data-cp-api]').forEach(el => {
    el.style.display = canManage ? '' : 'none';
  });

  const adminUsersSection = document.getElementById('admin-only-users-section');
  if (adminUsersSection) adminUsersSection.style.display = isAdmin ? '' : 'none';

  if (!canManage) {
    document.getElementById('view-reports')?.classList.remove('active');
    document.getElementById('view-users')?.classList.remove('active');
  }
}

export function updateUserUI() {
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
    const roleLower = String(role).toLowerCase();
    const isAdmin = roleLower === 'admin';
    const roleLabels = {
      admin: 'Admin',
      manager: 'Quản lý',
      warehousestaff: 'Thủ kho',
      salesstaff: 'Bán hàng',
      employee: 'Nhân viên'
    };
    const initial2 = displayName.substring(0, 2).toUpperCase();
    const initial1 = displayName.substring(0, 1).toUpperCase();

    if (nameEl) nameEl.textContent = displayName;
    if (roleEl) roleEl.textContent = role;
    if (avatarEl) avatarEl.textContent = initial2;

    if (drawerNameEl) drawerNameEl.textContent = displayName;
    if (drawerEmailEl) drawerEmailEl.textContent = state.user.email || '';
    if (drawerAvatarEl) drawerAvatarEl.textContent = initial1;
    if (drawerRoleText) drawerRoleText.textContent = roleLabels[roleLower] || role;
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

  applyRoleVisibility();
}

export function initGoogleSignInButton() {
  const container = document.getElementById('google-signin-button');
  if (!container) return;

  const hintEl = document.getElementById('google-signin-hint');
  if (hintEl && window.location.hostname === '127.0.0.1') {
    const port = window.location.port ? `:${window.location.port}` : '';
    hintEl.textContent = `Lưu ý: Nếu Google báo lỗi origin_mismatch, hãy mở trang tại http://localhost${port}.`;
    hintEl.style.display = 'block';
  }

  const gis = window.google?.accounts?.id;
  if (!gis) {
    if (googlePollTimer || googlePollAttempts >= GIS_MAX_POLL_ATTEMPTS) return;
    googlePollTimer = setTimeout(() => {
      googlePollTimer = null;
      googlePollAttempts += 1;
      if (window.google?.accounts?.id) {
        initGoogleSignInButton();
      } else if (googlePollAttempts < GIS_MAX_POLL_ATTEMPTS) {
        initGoogleSignInButton();
      } else if (hintEl) {
        hintEl.textContent = 'Không thể tải thư viện Google Sign-In. Vui lòng kiểm tra mạng hoặc trình chặn quảng cáo.';
        hintEl.style.display = 'block';
      }
    }, 150);
    return;
  }

  if (googlePollTimer) {
    clearTimeout(googlePollTimer);
    googlePollTimer = null;
  }
  googlePollAttempts = 0;

  if (!googleInitialized) {
    const clientId = container.getAttribute('data-client-id') || DEFAULT_GOOGLE_CLIENT_ID;
    gis.initialize({
      client_id: clientId,
      callback: handleGoogleCredentialResponse,
      auto_select: false,
      cancel_on_tap_outside: true,
      context: 'signin'
    });
    googleInitialized = true;
  }

  if (container.childElementCount === 0) {
    gis.renderButton(container, {
      type: 'standard',
      shape: 'rectangular',
      theme: 'outline',
      text: 'signin_with',
      size: 'large',
      logo_alignment: 'left',
      width: 360
    });
  }
}

export async function handleGoogleCredentialResponse(response) {
  if (!response || !response.credential) {
    showToast('Không nhận được thông tin xác thực từ Google.', 'error');
    return;
  }

  try {
    showToast('Đang xác thực tài khoản Google...', 'info');
    const res = await api('/api/Auth/GoogleLogin', 'POST', { idToken: response.credential });
    state.token = '';
    state.user = res.user;

    localStorage.removeItem('kho_jwt_token');
    localStorage.setItem('kho_user', JSON.stringify(state.user));

    updateUserUI();
    closeModal('modal-login');
    showToast(`Đăng nhập Google thành công! Xin chào ${state.user.name}`, 'success');
    if (onAuthenticatedCallback) onAuthenticatedCallback();
  } catch (err) {
    showToast(`Đăng nhập Google thất bại: ${err.message}`, 'error');
  }
}

export function setupAuthEvents() {
  document.getElementById('form-login')?.addEventListener('submit', async (e) => {
    e.preventDefault();
    const email = document.getElementById('login-email').value.trim();
    const password = document.getElementById('login-password').value;

    try {
      const res = await api('/api/Auth/Login', 'POST', { email, password });
      state.token = '';
      state.user = res.user;

      localStorage.removeItem('kho_jwt_token');
      localStorage.setItem('kho_user', JSON.stringify(state.user));

      updateUserUI();
      closeModal('modal-login');
      showToast(`Chào mừng ${state.user.name} quay trở lại!`, 'success');
      if (onAuthenticatedCallback) onAuthenticatedCallback();
    } catch (err) {
      showToast(err.message, 'error');
    }
  });
}
