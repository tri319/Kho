import { state } from '../core/state.js';
import { api } from '../core/api.js';
import { formatDate, escapeHtml } from '../core/utils.js';
import { showToast } from '../core/ui.js';

let messengerEventsBound = false;
let currentCanEditCredentials = true;
let saveCombinedConfigHandler = null;
let selectedConversationId = null;

export function registerSaveCombinedFacebookHandler(fn) {
  saveCombinedConfigHandler = typeof fn === 'function' ? fn : null;
}

function isAdminUser() {
  return String(state.user?.role || '').toLowerCase() === 'admin';
}

function isPrivilegedAutomationUser() {
  const role = String(state.user?.role || '').toLowerCase();
  return role === 'admin' || role === 'manager';
}

export function buildMessengerConfigPayloadFromForm() {
  const holdRaw = parseInt(document.getElementById('msg-cfg-hold-minutes')?.value || '120', 10);
  const holdMinutes = Number.isFinite(holdRaw) ? Math.min(10080, Math.max(5, holdRaw)) : 120;

  const payload = {
    isMessengerBotEnabled: Boolean(document.getElementById('msg-cfg-enabled')?.checked),
    messengerOrderHoldMinutes: holdMinutes,
    autoCreateOrderOnCheckoutIntent: Boolean(document.getElementById('msg-cfg-auto-order')?.checked),
    messengerSalesPolicyNote: document.getElementById('msg-cfg-policy-note')?.value.trim() || ''
  };

  if (currentCanEditCredentials) {
    const verifyToken = document.getElementById('msg-cfg-verify-token')?.value.trim() || '';
    const appSecret = document.getElementById('msg-cfg-app-secret')?.value.trim() || '';
    if (verifyToken) payload.webhookVerifyToken = verifyToken;
    if (appSecret) payload.appSecret = appSecret;
  }

  return payload;
}

export function applyMessengerConfigToUi(cfg) {
  if (!cfg) return;
  currentCanEditCredentials = cfg.canEditPageCredentials !== false && isAdminUser();

  const enabledEl = document.getElementById('msg-cfg-enabled');
  const statusBadgeEl = document.getElementById('msg-cfg-status-badge');
  const verifyTokenEl = document.getElementById('msg-cfg-verify-token');
  const verifyBadgeEl = document.getElementById('msg-cfg-verify-badge');
  const appSecretEl = document.getElementById('msg-cfg-app-secret');
  const secretBadgeEl = document.getElementById('msg-cfg-secret-badge');
  const webhookUrlEl = document.getElementById('msg-cfg-webhook-url');
  const holdEl = document.getElementById('msg-cfg-hold-minutes');
  const autoOrderEl = document.getElementById('msg-cfg-auto-order');
  const policyEl = document.getElementById('msg-cfg-policy-note');

  const isEnabled = Boolean(cfg.isMessengerBotEnabled);
  if (enabledEl) enabledEl.checked = isEnabled;

  if (statusBadgeEl) {
    statusBadgeEl.classList.toggle('active', isEnabled);
    statusBadgeEl.textContent = isEnabled ? 'AI Bot đang bật' : 'Bot đang tắt';
  }

  if (verifyTokenEl) {
    verifyTokenEl.value = '';
    verifyTokenEl.disabled = !currentCanEditCredentials;
    verifyTokenEl.placeholder = cfg.hasWebhookVerifyToken
      ? 'Đã lưu Verify Token (để trống nếu giữ nguyên)...'
      : 'Nhập chuỗi tự đặt (VD: khoxr_verify_2026)...';
  }
  if (verifyBadgeEl) {
    verifyBadgeEl.classList.toggle('saved', Boolean(cfg.hasWebhookVerifyToken));
    verifyBadgeEl.textContent = cfg.hasWebhookVerifyToken ? 'Đã lưu Token mã hóa' : 'Chưa lưu Token';
  }

  if (appSecretEl) {
    appSecretEl.value = '';
    appSecretEl.disabled = !currentCanEditCredentials;
    appSecretEl.placeholder = cfg.hasAppSecret
      ? 'Đã lưu App Secret (để trống nếu giữ nguyên)...'
      : 'App Secret trong Meta App Settings (tùy chọn)...';
  }
  if (secretBadgeEl) {
    secretBadgeEl.classList.toggle('saved', Boolean(cfg.hasAppSecret));
    secretBadgeEl.textContent = cfg.hasAppSecret ? 'Đã lưu Secret mã hóa' : 'Chưa lưu Secret';
  }

  if (webhookUrlEl) {
    const path = cfg.webhookPath || '/api/messenger/webhook';
    webhookUrlEl.value = `${window.location.origin}${path}`;
  }

  if (holdEl) {
    holdEl.value = String(cfg.messengerOrderHoldMinutes || 120);
  }
  if (autoOrderEl) {
    autoOrderEl.checked = cfg.autoCreateOrderOnCheckoutIntent !== false;
  }
  if (policyEl) {
    policyEl.value = cfg.messengerSalesPolicyNote || '';
  }

  const simCard = document.getElementById('msg-simulate-card');
  const simBtn = document.getElementById('btn-msg-simulate-send');
  if (simCard) {
    simCard.style.opacity = isAdminUser() ? '1' : '0.68';
  }
  if (simBtn) {
    simBtn.disabled = !isAdminUser();
  }
}

function toggleSecretInputVisibility(inputId, btnId) {
  const input = document.getElementById(inputId);
  const btn = document.getElementById(btnId);
  if (!input) return;
  const isPwd = input.type === 'password';
  input.type = isPwd ? 'text' : 'password';
  if (btn) {
    btn.innerHTML = isPwd
      ? '<i class="fa-regular fa-eye-slash"></i>'
      : '<i class="fa-regular fa-eye"></i>';
  }
}

async function copyWebhookUrl() {
  const urlEl = document.getElementById('msg-cfg-webhook-url');
  const text = urlEl?.value?.trim() || `${window.location.origin}/api/messenger/webhook`;
  try {
    if (navigator.clipboard?.writeText) {
      await navigator.clipboard.writeText(text);
    } else if (urlEl) {
      urlEl.select();
      document.execCommand('copy');
    }
    showToast('Đã sao chép Webhook Callback URL!', 'success');
  } catch {
    showToast(`URL Webhook: ${text}`, 'info');
  }
}

async function handleSimulateSubmit(e) {
  e.preventDefault();
  if (!isAdminUser()) {
    showToast('Chỉ Quản trị viên (Admin) mới được chạy mô phỏng hội thoại AI.', 'warning');
    return;
  }

  const textEl = document.getElementById('msg-sim-text');
  const messageText = textEl?.value.trim() || '';
  if (!messageText) {
    showToast('Vui lòng nhập nội dung tin nhắn khách hàng để test AI.', 'warning');
    return;
  }

  const psid = document.getElementById('msg-sim-psid')?.value.trim() || 'sim-local-customer';
  const senderName = document.getElementById('msg-sim-name')?.value.trim() || null;
  const btn = document.getElementById('btn-msg-simulate-send');
  const resultBox = document.getElementById('msg-sim-result');

  if (btn) btn.disabled = true;
  if (resultBox) {
    resultBox.style.display = 'block';
    resultBox.innerHTML = `<span style="color: var(--text-muted);"><i class="fa-solid fa-spinner fa-spin"></i> AI đang đọc tồn kho thực tế và soạn phản hồi...</span>`;
  }

  try {
    const res = await api('/api/messenger/simulate', 'POST', {
      senderPsid: psid,
      senderName,
      messageText
    });

    if (resultBox) {
      const orderHtml = res.createdOrderId
        ? `<div style="margin-top: 8px; padding: 8px 10px; border-radius: 8px; background: rgba(31, 157, 99, 0.12); border: 1px solid rgba(31, 157, 99, 0.30); color: #065F46; font-weight: 600;">
             ✅ AI đã tạo đơn hàng #${escapeHtml(String(res.createdOrderId))}
             • Tổng: ${Number(res.orderTotalAmount || 0).toLocaleString('vi-VN')}đ
             ${res.orderHoldExpiresAtUtc ? `• Giữ hàng đến ${escapeHtml(formatDate(res.orderHoldExpiresAtUtc))}` : ''}
           </div>`
        : '';

      resultBox.innerHTML = `
        <div style="display: flex; flex-wrap: wrap; gap: 6px; align-items: center; margin-bottom: 6px;">
          <span class="badge badge-primary">Intent: ${escapeHtml(res.detectedIntent || 'INQUIRY')}</span>
          <span class="badge badge-secondary">${res.usedAi ? `✨ ${escapeHtml(res.modelUsed || 'Gemini')}` : '📝 Fallback Rule'}</span>
          ${res.isBotPausedForHuman ? '<span class="badge badge-danger">Đang nhường nhân viên</span>' : ''}
        </div>
        <div style="white-space: pre-wrap; line-height: 1.5; color: var(--obsidian); background: #FFFFFF; border: 1px solid rgba(28, 25, 23, 0.10); border-radius: 10px; padding: 10px;">${escapeHtml(res.replyText || '')}</div>
        ${orderHtml}
      `;
    }

    if (res.createdOrderId) {
      showToast(`AI Messenger đã chốt đơn #${res.createdOrderId}!`, 'success');
    }

    await loadMessengerConversationsSection();
    if (selectedConversationId && res.conversationId === selectedConversationId) {
      await openMessengerConversationDetail(selectedConversationId);
    }
  } catch (err) {
    if (resultBox) {
      resultBox.innerHTML = `<span style="color: #991B1B;">❌ Lỗi chạy test: ${escapeHtml(err.message)}</span>`;
    }
    showToast(`Lỗi test Messenger AI: ${err.message}`, 'error');
  } finally {
    if (btn) btn.disabled = !isAdminUser();
  }
}

export async function loadMessengerConversationsSection() {
  if (!isPrivilegedAutomationUser()) return [];
  const tbody = document.getElementById('msg-conversations-body');
  try {
    const rows = await api('/api/messenger/conversations?limit=10');
    renderMessengerConversationsTable(Array.isArray(rows) ? rows : []);
    return rows;
  } catch (err) {
    if (tbody) {
      tbody.innerHTML = `<tr><td colspan="5" style="text-align: center; color: #991B1B; padding: 12px;">Không tải được hội thoại Messenger (${escapeHtml(err.message)}).</td></tr>`;
    }
    return [];
  }
}

function renderMessengerConversationsTable(rows) {
  const tbody = document.getElementById('msg-conversations-body');
  if (!tbody) return;

  if (!rows.length) {
    tbody.innerHTML = `<tr><td colspan="5" style="text-align: center; color: var(--text-muted); padding: 14px;">Chưa có hội thoại Messenger nào. Dùng khung "Test thử AI Chốt đơn" bên trên hoặc kết nối Meta Webhook để bắt đầu.</td></tr>`;
    return;
  }

  tbody.innerHTML = rows.map(c => {
    const paused = Boolean(c.isBotPausedForHuman);
    const displayName = c.senderName || c.linkedCustomerName || 'Khách Messenger';
    const orderBadge = c.lastOrderId
      ? `<span class="badge badge-success">Đơn #${escapeHtml(String(c.lastOrderId))}</span>`
      : `<span style="color: var(--text-muted); font-size: 12px;">Chưa có đơn</span>`;
    const statusBadge = paused
      ? `<span class="badge badge-secondary">Nhân viên tiếp quản</span>`
      : `<span class="badge badge-primary">AI đang bật</span>`;
    const toggleLabel = paused ? 'Bật lại AI' : 'Tạm dừng AI';
    const toggleClass = paused ? 'btn-primary' : 'btn-secondary';

    return `
      <tr>
        <td>
          <div style="font-weight: 600; color: var(--obsidian);">${escapeHtml(displayName)}</div>
          <div style="font-size: 11px; color: var(--text-muted);">PSID: ${escapeHtml(c.senderPsid)}${c.linkedCustomerPhone ? ` • ${escapeHtml(c.linkedCustomerPhone)}` : ''}</div>
        </td>
        <td style="max-width: 240px;">
          <div style="font-size: 12px; color: var(--obsidian); overflow: hidden; text-overflow: ellipsis; white-space: nowrap;">${escapeHtml(c.lastMessagePreview || '—')}</div>
          <div style="font-size: 11px; color: var(--text-muted);">${escapeHtml(formatDate(c.lastMessageAtUtc))}</div>
        </td>
        <td>${orderBadge}</td>
        <td>${statusBadge}</td>
        <td>
          <div style="display: flex; gap: 6px; flex-wrap: wrap;">
            <button type="button" class="btn btn-secondary btn-sm" data-msg-view-id="${c.id}" data-msg-view-name="${escapeHtml(displayName)}">
              <i class="fa-regular fa-comments"></i> Xem
            </button>
            <button type="button" class="btn ${toggleClass} btn-sm" data-msg-toggle-id="${c.id}" data-msg-next-paused="${!paused}">
              ${toggleLabel}
            </button>
          </div>
        </td>
      </tr>
    `;
  }).join('');
}

async function openMessengerConversationDetail(conversationId, labelOverride = null) {
  const detailBox = document.getElementById('msg-conv-detail-box');
  const titleEl = document.getElementById('msg-conv-detail-title');
  const bodyEl = document.getElementById('msg-conv-messages-body');
  if (!detailBox || !bodyEl) return;

  selectedConversationId = conversationId;
  detailBox.style.display = 'block';
  if (titleEl && labelOverride) {
    titleEl.textContent = `Lịch sử tin nhắn — ${labelOverride}`;
  }
  bodyEl.innerHTML = `<div style="color: var(--text-muted); font-size: 12.5px; padding: 8px;">Đang tải tin nhắn...</div>`;

  try {
    const messages = await api(`/api/messenger/conversations/${conversationId}/messages?limit=30`);
    const list = Array.isArray(messages) ? messages : [];
    if (!list.length) {
      bodyEl.innerHTML = `<div style="color: var(--text-muted); font-size: 12.5px; padding: 8px;">Chưa có tin nhắn nào.</div>`;
      return;
    }

    bodyEl.innerHTML = list.map(m => {
      const isInbound = m.direction === 'Inbound';
      const isHuman = m.direction === 'OutboundHumanEcho';
      const label = isInbound ? 'Khách hàng' : (isHuman ? 'Nhân viên Page' : 'AI KhoXR');
      const bg = isInbound
        ? '#FFFFFF'
        : (isHuman ? 'rgba(245, 158, 11, 0.12)' : 'rgba(24, 119, 242, 0.08)');
      const border = isInbound
        ? 'rgba(28, 25, 23, 0.12)'
        : (isHuman ? 'rgba(245, 158, 11, 0.30)' : 'rgba(24, 119, 242, 0.25)');

      return `
        <div style="background: ${bg}; border: 1px solid ${border}; border-radius: 10px; padding: 8px 10px; margin-bottom: 8px;">
          <div style="display: flex; justify-content: space-between; gap: 8px; font-size: 11px; color: var(--text-muted); margin-bottom: 4px;">
            <strong style="color: var(--obsidian);">${escapeHtml(label)}${m.detectedIntent ? ` • ${escapeHtml(m.detectedIntent)}` : ''}</strong>
            <span>${escapeHtml(formatDate(m.createdAtUtc))}</span>
          </div>
          <div style="white-space: pre-wrap; font-size: 12.5px; color: var(--obsidian); line-height: 1.45;">${escapeHtml(m.messageText || '')}</div>
          ${m.createdOrderId ? `<div style="margin-top: 4px; font-size: 11.5px; color: #065F46; font-weight: 600;">✅ Đã chốt đơn #${escapeHtml(String(m.createdOrderId))}</div>` : ''}
          ${!m.isSuccess && m.errorSummary ? `<div style="margin-top: 4px; font-size: 11.5px; color: #991B1B;">Lỗi: ${escapeHtml(m.errorSummary)}</div>` : ''}
        </div>
      `;
    }).join('');
  } catch (err) {
    bodyEl.innerHTML = `<div style="color: #991B1B; font-size: 12.5px; padding: 8px;">Lỗi tải lịch sử: ${escapeHtml(err.message)}</div>`;
  }
}

async function handleToggleConversationBot(conversationId, nextPaused) {
  try {
    const res = await api(`/api/messenger/conversations/${conversationId}/toggle-bot`, 'POST', {
      isPaused: nextPaused
    });
    showToast(res.message || 'Đã cập nhật trạng thái AI cho hội thoại.', 'success');
    await loadMessengerConversationsSection();
  } catch (err) {
    showToast(`Không thể cập nhật trạng thái bot: ${err.message}`, 'error');
  }
}

export function initMessengerEvents() {
  if (messengerEventsBound) return;
  messengerEventsBound = true;

  document.getElementById('btn-msg-toggle-verify-eye')?.addEventListener('click', () => {
    toggleSecretInputVisibility('msg-cfg-verify-token', 'btn-msg-toggle-verify-eye');
  });

  document.getElementById('btn-msg-toggle-secret-eye')?.addEventListener('click', () => {
    toggleSecretInputVisibility('msg-cfg-app-secret', 'btn-msg-toggle-secret-eye');
  });

  document.getElementById('btn-msg-copy-webhook')?.addEventListener('click', copyWebhookUrl);

  document.getElementById('btn-msg-save-config')?.addEventListener('click', () => {
    if (saveCombinedConfigHandler) {
      saveCombinedConfigHandler();
    } else {
      document.getElementById('btn-fb-save-config')?.click();
    }
  });

  document.getElementById('form-msg-simulate')?.addEventListener('submit', handleSimulateSubmit);
  document.getElementById('btn-msg-refresh-conversations')?.addEventListener('click', loadMessengerConversationsSection);

  document.getElementById('btn-msg-close-detail')?.addEventListener('click', () => {
    selectedConversationId = null;
    const detailBox = document.getElementById('msg-conv-detail-box');
    if (detailBox) detailBox.style.display = 'none';
  });

  document.getElementById('msg-conversations-body')?.addEventListener('click', e => {
    const viewBtn = e.target.closest('button[data-msg-view-id]');
    if (viewBtn) {
      const id = Number(viewBtn.getAttribute('data-msg-view-id'));
      const label = viewBtn.getAttribute('data-msg-view-name') || `#${id}`;
      if (id) openMessengerConversationDetail(id, label);
      return;
    }

    const toggleBtn = e.target.closest('button[data-msg-toggle-id]');
    if (toggleBtn) {
      const id = Number(toggleBtn.getAttribute('data-msg-toggle-id'));
      const nextPaused = toggleBtn.getAttribute('data-msg-next-paused') === 'true';
      if (id) handleToggleConversationBot(id, nextPaused);
    }
  });
}
