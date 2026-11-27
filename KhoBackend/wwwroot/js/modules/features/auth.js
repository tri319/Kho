import { state } from '../core/state.js';
import { api, setUnauthorizedHandler } from '../core/api.js';
import { openModal, closeModal, showToast } from '../core/ui.js';

let onAuthenticatedCallback = null;

export function setOnAuthenticatedHandler(fn) {
  onAuthenticatedCallback = fn;
}

export function handleUnauthorized() {
  state.token = '';
  state.user = null;
  localStorage.removeItem('kho_jwt_token');
  localStorage.removeItem('kho_user');
  updateUserUI();
  openModal('modal-login');
}

setUnauthorizedHandler(handleUnauthorized);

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

export function quickFillLogin(email, password) {
  document.getElementById('login-email').value = email;
  document.getElementById('login-password').value = password;
  document.getElementById('form-login').dispatchEvent(new Event('submit'));
}

export async function handleGoogleCredentialResponse(response) {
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
      state.token = res.token;
      state.user = res.user;

      localStorage.setItem('kho_jwt_token', state.token);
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
