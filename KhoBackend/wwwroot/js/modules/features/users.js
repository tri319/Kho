import { state } from '../core/state.js';
import { api } from '../core/api.js';
import { formatDate, escapeHtml } from '../core/utils.js';
import { showToast, openModal, closeModal, renderPaginationBar } from '../core/ui.js';
import { mountCopilotBar } from '../core/ai_copilot.js?v=20261203_v27';
import { loadGeminiConfigPanel } from './chat.js?v=20261203_v27';
import { loadEmailReportSection, initEmailReportEvents } from './reports.js?v=20261203_v27';
import {
  loadFacebookConfigSection,
  initFacebookConfigEvents,
  saveFacebookConfig,
  registerMessengerConfigBridge
} from './facebook_posts.js?v=20261211_v31';
import {
  initMessengerEvents,
  applyMessengerConfigToUi,
  buildMessengerConfigPayloadFromForm,
  loadMessengerConversationsSection,
  registerSaveCombinedFacebookHandler
} from './messenger.js?v=20261211_v32';

let securityCopilot = null;
let activeHubTab = 'gemini';
let auditLogPageState = {
  page: 1,
  pageSize: 20,
  totalCount: 0,
  totalPages: 1,
  hasPreviousPage: false,
  hasNextPage: false
};

function initSecurityAuditCopilot() {
  const isAdmin = String(state.user?.role || '').toLowerCase() === 'admin';
  const mountEl = document.getElementById('security-audit-copilot-mount');
  const dateWrap = document.getElementById('audit-date-filter-wrap');

  if (dateWrap) dateWrap.style.display = isAdmin ? 'flex' : 'none';
  if (!mountEl) return;
  mountEl.style.display = isAdmin ? 'block' : 'none';

  if (isAdmin && !securityCopilot) {
    securityCopilot = mountCopilotBar('security-audit-copilot-mount', {
      module: 'security_audit',
      title: 'AI Giám sát An ninh & Nhật ký Hệ thống (Admin)',
      placeholder: 'Hỏi AI về thao tác bất thường, kiểm tra phân quyền hoặc nhật ký theo nhân sự...',
      chips: [
        { id: 'anomaly_scan', label: '🛡️ Quét thao tác bất thường & Thất thoát' },
        { id: 'rbac_review', label: '🔐 Rà soát an toàn phân quyền' },
        { id: 'audit_summary', label: '📋 Tóm tắt hoạt động nhân sự' }
      ],
      getContext: () => {
        const df = document.getElementById('audit-date-from')?.value || null;
        const dt = document.getElementById('audit-date-to')?.value || null;
        return {
          metricsBadgeText: `${auditLogPageState.totalCount || 0} nhật ký • Trang ${auditLogPageState.page}/${auditLogPageState.totalPages}`,
          dateFrom: df ? `${df}T00:00:00` : null,
          dateTo: dt ? `${dt}T23:59:59` : null,
          filterSummary: (df || dt) ? `Nhật ký kỳ: ${df || '...'} → ${dt || '...'}` : `${auditLogPageState.totalCount || 0} nhật ký hệ thống`
        };
      }
    });
  }
}

export function switchAutomationHubTab(tabName = 'gemini') {
  const role = String(state.user?.role || '').toLowerCase();
  const canAccessPrivilegeTabs = role === 'admin' || role === 'manager';
  const nextTab = ((tabName === 'email' || tabName === 'facebook') && canAccessPrivilegeTabs)
    ? tabName
    : 'gemini';
  activeHubTab = nextTab;

  const geminiBtn = document.getElementById('btn-hub-tab-gemini');
  const emailBtn = document.getElementById('btn-hub-tab-email');
  const facebookBtn = document.getElementById('btn-hub-tab-facebook');
  const geminiPanel = document.getElementById('hub-panel-gemini');
  const emailPanel = document.getElementById('hub-panel-email');
  const facebookPanel = document.getElementById('hub-panel-facebook');

  if (emailBtn) {
    emailBtn.style.display = canAccessPrivilegeTabs ? '' : 'none';
    emailBtn.classList.toggle('active', nextTab === 'email');
    emailBtn.setAttribute('aria-selected', String(nextTab === 'email'));
  }
  if (facebookBtn) {
    facebookBtn.style.display = canAccessPrivilegeTabs ? '' : 'none';
    facebookBtn.classList.toggle('active', nextTab === 'facebook');
    facebookBtn.setAttribute('aria-selected', String(nextTab === 'facebook'));
  }
  if (geminiBtn) {
    geminiBtn.classList.toggle('active', nextTab === 'gemini');
    geminiBtn.setAttribute('aria-selected', String(nextTab === 'gemini'));
  }

  geminiPanel?.classList.toggle('active', nextTab === 'gemini');
  emailPanel?.classList.toggle('active', nextTab === 'email');
  facebookPanel?.classList.toggle('active', nextTab === 'facebook');
}

export async function loadUsers(force = false) {
  initSecurityAuditCopilot();
  initEmailReportEvents();
  initFacebookConfigEvents();
  registerMessengerConfigBridge({
    applyConfig: applyMessengerConfigToUi,
    buildPayload: buildMessengerConfigPayloadFromForm
  });
  registerSaveCombinedFacebookHandler(saveFacebookConfig);
  initMessengerEvents();

  const role = String(state.user?.role || '').toLowerCase();
  const isAdmin = role === 'admin';
  const isManager = role === 'manager';
  const canAccessEmail = isAdmin || isManager;

  const requestedTab = state.pendingAutomationHubTab || activeHubTab;
  state.pendingAutomationHubTab = null;
  switchAutomationHubTab(requestedTab);

  const shouldScroll = Boolean(state.scrollToAutomationHub);
  state.scrollToAutomationHub = false;
  if (shouldScroll) {
    requestAnimationFrame(() => {
      const target = document.getElementById('automation-hub-card');
      target?.scrollIntoView({ behavior: 'smooth', block: 'start' });
    });
  }

  // Load Gemini, Email Report, Facebook Fanpage, and Messenger AI configurations simultaneously in the unified hub
  await Promise.all([
    loadGeminiConfigPanel(),
    canAccessEmail ? loadEmailReportSection() : Promise.resolve(),
    canAccessEmail ? loadFacebookConfigSection() : Promise.resolve(),
    canAccessEmail ? loadMessengerConversationsSection() : Promise.resolve()
  ]);

  if (!isAdmin) {
    const usersBody = document.getElementById('table-users-body');
    if (usersBody) {
      usersBody.innerHTML = `<tr><td colspan="6" class="text-center" style="padding: 20px; color: var(--text-muted);">Chỉ tài khoản Quản trị viên (Admin) mới xem được danh sách tài khoản.</td></tr>`;
    }
    const auditBody = document.getElementById('table-audit-logs-body');
    if (auditBody) {
      auditBody.innerHTML = `<tr><td colspan="5" class="text-center" style="padding: 20px; color: var(--text-muted);">Chỉ tài khoản Quản trị viên (Admin) mới xem được nhật ký hệ thống.</td></tr>`;
    }
    return;
  }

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
  if (!tbody) return;
  if (!users.length) {
    tbody.innerHTML = `<tr><td colspan="6" class="text-center" style="padding: 32px; color: var(--text-muted);">Chưa có dữ liệu người dùng.</td></tr>`;
    return;
  }

  const currentUserId = state.user ? state.user.id : null;
  const activeAdminCount = users.filter(x => String(x.role || '').toLowerCase() === 'admin' && x.isActive !== false).length;

  tbody.innerHTML = users.map(u => {
    const isAdmin = String(u.role || '').toLowerCase() === 'admin';
    const isActive = u.isActive !== false;
    const isLastActiveAdmin = isAdmin && isActive && activeAdminCount <= 1;
    const isSelf = u.id === currentUserId;
    const nextRole = isAdmin ? 'Employee' : 'Admin';
    const disabledAttr = (isLastActiveAdmin || isSelf) ? 'disabled style="opacity:0.45;cursor:not-allowed;"' : '';

    return `
      <tr>
        <td><span class="mono-tag">#${u.id}</span></td>
        <td style="font-weight: 600;">${escapeHtml(u.name)}</td>
        <td>${escapeHtml(u.email)}</td>
        <td>
          <span class="badge ${isAdmin ? 'badge-primary' : 'badge-secondary'}">
            <span class="status-dot-sm"></span> ${isAdmin ? 'Admin' : 'Nhân viên'}
          </span>
        </td>
        <td style="font-size: 13px; color: var(--text-muted);">${formatDate(u.createdAt)}</td>
        <td>
          <div style="display: flex; gap: 6px;">
            <button type="button" class="btn btn-secondary btn-sm" ${disabledAttr}
              onclick="toggleUserRole(${u.id}, '${nextRole}', '${escapeHtml(u.email)}')"
              title="${isSelf ? 'Không thể tự đổi quyền mình' : (isLastActiveAdmin ? 'Không thể hạ quyền Quản trị viên cuối cùng' : `Đổi sang ${nextRole}`)}">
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

export async function toggleUserRole(userId, newRole, email) {
  if (!confirm(`Đổi vai trò của ${email} sang ${newRole}?`)) return;
  try {
    const res = await api(`/api/Users/${userId}/role`, 'PUT', { role: newRole });
    showToast(res.message || 'Đã cập nhật phân quyền!', 'success');
    await loadUsers(true);
  } catch (err) {
    showToast(`Lỗi đổi quyền: ${err.message}`, 'error');
  }
}

export async function deleteUserAccount(userId, email) {
  if (!confirm(`Bạn có chắc chắn muốn xóa tài khoản ${email}?`)) return;
  try {
    const res = await api(`/api/Users/${userId}`, 'DELETE');
    showToast(res.message || 'Đã xóa tài khoản!', 'success');
    await loadUsers(true);
  } catch (err) {
    showToast(`Không thể xóa tài khoản: ${err.message}`, 'error');
  }
}

export async function loadAuditLogs(pageOverride = null) {
  const tbody = document.getElementById('table-audit-logs-body');
  if (!tbody) return;
  const targetPage = typeof pageOverride === 'number' ? pageOverride : auditLogPageState.page;
  if (typeof pageOverride === 'number') auditLogPageState.page = pageOverride;

  try {
    const df = document.getElementById('audit-date-from')?.value || '';
    const dt = document.getElementById('audit-date-to')?.value || '';
    const qs = new URLSearchParams({
      page: String(Math.max(1, targetPage)),
      pageSize: String(auditLogPageState.pageSize || 20)
    });
    if (df) qs.set('fromDate', `${df}T00:00:00`);
    if (dt) qs.set('toDate', `${dt}T23:59:59`);
    const res = await api(`/api/AuditLogs/paged?${qs.toString()}`);
    const logs = Array.isArray(res?.items) ? res.items : [];

    auditLogPageState = {
      ...auditLogPageState,
      page: res.page || targetPage,
      pageSize: res.pageSize || auditLogPageState.pageSize,
      totalCount: res.totalCount ?? logs.length,
      totalPages: res.totalPages || 1,
      hasPreviousPage: Boolean(res.hasPreviousPage),
      hasNextPage: Boolean(res.hasNextPage)
    };

    if (!logs.length) {
      tbody.innerHTML = `<tr><td colspan="5" class="text-center" style="padding: 24px; color: var(--text-muted);">Chưa có nhật ký thao tác nào.</td></tr>`;
    } else {
      tbody.innerHTML = logs.map(l => `
        <tr>
          <td style="font-size: 12px; color: var(--text-muted); white-space: nowrap;">${formatDate(l.createdAt)}</td>
          <td style="font-weight: 600;">${escapeHtml(l.actorName || l.actorEmail || 'Hệ thống')}</td>
          <td><span class="badge badge-secondary">${escapeHtml(l.action)}</span></td>
          <td><span class="mono-tag" style="font-size: 11.5px;">${escapeHtml(l.entityType)}${l.entityId ? ` #${l.entityId}` : ''}</span></td>
          <td style="font-size: 12.5px;">${escapeHtml(l.details)}</td>
        </tr>
      `).join('');
    }

    renderPaginationBar(
      'audit-logs-pagination',
      auditLogPageState,
      (nextPage) => loadAuditLogs(nextPage),
      (nextSize) => {
        auditLogPageState.pageSize = nextSize;
        loadAuditLogs(1);
      },
      { pageSizeOptions: [20, 50, 100], unitLabel: 'nhật ký' }
    );
  } catch (err) {
    tbody.innerHTML = `<tr><td colspan="5" class="text-center" style="padding: 20px; color: var(--text-muted);">Chỉ tài khoản Admin mới xem được nhật ký hệ thống.</td></tr>`;
    renderPaginationBar('audit-logs-pagination', { page: 1, pageSize: 20, totalCount: 0, totalPages: 1 }, () => {});
  }
}

export function setupUserEvents() {
  initEmailReportEvents();
  initFacebookConfigEvents();

  document.getElementById('btn-hub-tab-gemini')?.addEventListener('click', () => {
    switchAutomationHubTab('gemini');
    loadGeminiConfigPanel();
  });

  document.getElementById('btn-hub-tab-email')?.addEventListener('click', () => {
    switchAutomationHubTab('email');
    loadEmailReportSection();
  });

  document.getElementById('btn-hub-tab-facebook')?.addEventListener('click', () => {
    switchAutomationHubTab('facebook');
    loadFacebookConfigSection();
  });

  document.getElementById('form-user')?.addEventListener('submit', async (e) => {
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

  document.getElementById('btn-add-user')?.addEventListener('click', () => {
    document.getElementById('form-user').reset();
    openModal('modal-user');
  });

  document.getElementById('btn-refresh-audit-logs')?.addEventListener('click', () => loadAuditLogs());
  document.getElementById('audit-date-from')?.addEventListener('change', () => loadAuditLogs(1));
  document.getElementById('audit-date-to')?.addEventListener('change', () => loadAuditLogs(1));
}
