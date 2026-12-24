import { state } from '../core/state.js';
import { api } from '../core/api.js';
import { escapeHtml, formatDate } from '../core/utils.js';
import { showToast, switchView } from '../core/ui.js';
import { mountCopilotBar } from '../core/ai_copilot.js?v=20261225_v35';
import { renderDashboardMetrics } from './dashboard.js?v=20261225_v33';

let reportsBound = false;
let emailReportBound = false;
let reportsCopilot = null;
let currentEmailReportConfig = null;

function toYmd(d) {
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
}

function applyPeriodPreset(period) {
  const end = new Date();
  const start = new Date();
  if (period === '7d') {
    start.setDate(end.getDate() - 6);
  } else if (period === 'month') {
    start.setDate(1);
  } else if (period === 'quarter') {
    const qStartMonth = Math.floor(end.getMonth() / 3) * 3;
    start.setMonth(qStartMonth, 1);
  } else {
    start.setDate(end.getDate() - 29);
  }
  const fromEl = document.getElementById('rep-date-from');
  const toEl = document.getElementById('rep-date-to');
  if (fromEl) fromEl.value = toYmd(start);
  if (toEl) toEl.value = toYmd(end);
}

function canManageEmailReports() {
  const role = String(state.user?.role || '').toLowerCase();
  return role === 'admin' || role === 'manager';
}

function applyEmailReportConfigToUi(cfg) {
  currentEmailReportConfig = cfg;
  const enabledEl = document.getElementById('email-rep-enabled');
  const statusBadgeEl = document.getElementById('email-rep-status-badge');
  const smtpNoteEl = document.getElementById('email-rep-smtp-note');
  const senderEmailEl = document.getElementById('email-rep-sender-email');
  const senderNameEl = document.getElementById('email-rep-sender-name');
  const appPassEl = document.getElementById('email-rep-app-password');
  const passBadgeEl = document.getElementById('email-rep-password-badge');
  const recipientsEl = document.getElementById('email-rep-recipients');
  const frequencyEl = document.getElementById('email-rep-frequency');
  const timeEl = document.getElementById('email-rep-time');
  const includeAiEl = document.getElementById('email-rep-include-ai');
  const lastRunBoxEl = document.getElementById('email-rep-last-run-box');

  const isEnabled = Boolean(cfg?.isEnabled);
  const hour = String(cfg?.sendHourLocal ?? 21).padStart(2, '0');
  const minute = String(cfg?.sendMinuteLocal ?? 0).padStart(2, '0');
  const freq = String(cfg?.scheduleFrequency || 'Daily');
  const freqLabel = freq.toLowerCase() === 'weekly' ? 'Chủ nhật hàng tuần' : 'Hàng ngày';

  if (enabledEl) enabledEl.checked = isEnabled;
  if (statusBadgeEl) {
    statusBadgeEl.classList.toggle('active', isEnabled);
    statusBadgeEl.textContent = isEnabled ? `Đang bật • ${hour}:${minute} (${freqLabel})` : 'Đang tạm tắt';
  }

  const canEditSmtp = cfg?.canEditSmtpCredentials !== false;
  if (smtpNoteEl) smtpNoteEl.style.display = canEditSmtp ? 'none' : 'block';
  if (senderEmailEl) {
    senderEmailEl.value = cfg?.senderEmail || '';
    senderEmailEl.disabled = !canEditSmtp;
  }
  if (senderNameEl) {
    senderNameEl.value = cfg?.senderName || 'KhoXR Báo Cáo Tự Động';
    senderNameEl.disabled = !canEditSmtp;
  }
  if (appPassEl) {
    appPassEl.value = '';
    appPassEl.disabled = !canEditSmtp;
  }
  if (passBadgeEl) {
    const hasPass = Boolean(cfg?.hasAppPassword);
    passBadgeEl.classList.toggle('saved', hasPass);
    passBadgeEl.textContent = hasPass ? '🔒 Đã lưu mật khẩu mã hóa' : 'Chưa lưu mật khẩu';
  }

  if (recipientsEl) recipientsEl.value = cfg?.recipientEmails || '';
  if (frequencyEl) frequencyEl.value = freq.toLowerCase() === 'weekly' ? 'Weekly' : 'Daily';
  if (timeEl) timeEl.value = `${hour}:${minute}`;
  if (includeAiEl) includeAiEl.checked = cfg?.includeAiExecutiveSummary !== false;

  if (lastRunBoxEl) {
    lastRunBoxEl.classList.remove('success', 'failed');
    if (cfg?.lastRunStatus) {
      const isOk = String(cfg.lastRunStatus).toLowerCase() === 'success';
      lastRunBoxEl.classList.add(isOk ? 'success' : 'failed');
      const sentAtText = cfg.lastSentAtUtc ? ` (${formatDate(cfg.lastSentAtUtc)})` : '';
      const prefix = isOk ? '✅ Lần chạy gần nhất thành công' : '⚠️ Lần chạy gần nhất thất bại';
      lastRunBoxEl.innerHTML = `<strong>${escapeHtml(prefix)}${escapeHtml(sentAtText)}:</strong> ${escapeHtml(cfg.lastRunMessage || '--')}`;
    } else {
      lastRunBoxEl.textContent = 'Chưa có lịch sử chạy tự động hoặc gửi kiểm tra.';
    }
  }
}

function renderEmailReportLogs(logs) {
  const tbody = document.getElementById('email-rep-logs-body');
  if (!tbody) return;

  const list = Array.isArray(logs) ? logs.slice(0, 5) : [];
  if (!list.length) {
    tbody.innerHTML = `
      <tr>
        <td colspan="6" style="text-align: center; color: var(--text-muted); padding: 14px;">
          Chưa có lịch sử gửi email báo cáo nào.
        </td>
      </tr>
    `;
    return;
  }

  tbody.innerHTML = list.map(log => {
    const isScheduled = String(log.triggerType || '').toLowerCase() === 'scheduled';
    const triggerLabel = isScheduled ? 'Định kỳ' : 'Gửi ngay';
    const triggerStyle = isScheduled
      ? 'background:rgba(20,20,19,0.08);color:var(--obsidian);'
      : 'background:rgba(245,158,11,0.16);color:#92400E;';
    const aiBadge = log.usedAiSummary
      ? '<span style="padding:2px 8px;border-radius:999px;font-size:11px;font-weight:700;background:#FEF3C7;color:#92400E;">✨ AI</span>'
      : '<span style="padding:2px 8px;border-radius:999px;font-size:11px;font-weight:600;background:#F3F4F6;color:#4B5563;">SQL</span>';
    const statusBadge = log.isSuccess
      ? '<span style="padding:2px 8px;border-radius:999px;font-size:11px;font-weight:700;background:#ECFDF5;color:#047857;">Thành công</span>'
      : '<span style="padding:2px 8px;border-radius:999px;font-size:11px;font-weight:700;background:#FEF2F2;color:#B91C1C;">Thất bại</span>';
    const errHtml = log.errorSummary
      ? `<div style="font-size:11.5px;color:#B91C1C;margin-top:3px;">${escapeHtml(log.errorSummary)}</div>`
      : '';

    return `
      <tr>
        <td style="white-space:nowrap;color:var(--text-secondary);">${escapeHtml(formatDate(log.createdAtUtc))}</td>
        <td><span style="padding:2px 8px;border-radius:999px;font-size:11px;font-weight:700;${triggerStyle}">${escapeHtml(triggerLabel)}</span></td>
        <td style="max-width:190px;word-break:break-word;">${escapeHtml(log.recipients || '--')}</td>
        <td>
          <div style="font-weight:600;color:var(--obsidian);">${escapeHtml(log.subject || '--')}</div>
          ${errHtml}
        </td>
        <td>${aiBadge}</td>
        <td>${statusBadge}</td>
      </tr>
    `;
  }).join('');
}

export async function loadEmailReportSection() {
  const card = document.getElementById('email-rep-card');
  if (!card) return;

  if (!canManageEmailReports()) {
    card.style.display = 'none';
    return;
  }
  card.style.display = '';

  try {
    const [cfg, logs] = await Promise.all([
      api('/api/email-reports/config'),
      api('/api/email-reports/logs?limit=5')
    ]);
    applyEmailReportConfigToUi(cfg);
    renderEmailReportLogs(logs);
  } catch (err) {
    showToast(`Không thể tải cấu hình báo cáo Email: ${err.message}`, 'warning');
  }
}

function buildEmailConfigPayloadFromForm() {
  const enabledEl = document.getElementById('email-rep-enabled');
  const senderEmailEl = document.getElementById('email-rep-sender-email');
  const senderNameEl = document.getElementById('email-rep-sender-name');
  const appPassEl = document.getElementById('email-rep-app-password');
  const recipientsEl = document.getElementById('email-rep-recipients');
  const frequencyEl = document.getElementById('email-rep-frequency');
  const timeEl = document.getElementById('email-rep-time');
  const includeAiEl = document.getElementById('email-rep-include-ai');

  const timeParts = String(timeEl?.value || '21:00').split(':');
  const sendHourLocal = Number.parseInt(timeParts[0], 10);
  const sendMinuteLocal = Number.parseInt(timeParts[1], 10);

  const payload = {
    isEnabled: Boolean(enabledEl?.checked),
    recipientEmails: recipientsEl?.value.trim() || '',
    scheduleFrequency: frequencyEl?.value || 'Daily',
    sendHourLocal: Number.isFinite(sendHourLocal) ? sendHourLocal : 21,
    sendMinuteLocal: Number.isFinite(sendMinuteLocal) ? sendMinuteLocal : 0,
    timeZoneId: 'Asia/Ho_Chi_Minh',
    includeAiExecutiveSummary: Boolean(includeAiEl?.checked)
  };

  if (currentEmailReportConfig?.canEditSmtpCredentials !== false) {
    payload.smtpHost = 'smtp.gmail.com';
    payload.smtpPort = 587;
    payload.useSsl = true;
    payload.senderEmail = senderEmailEl?.value.trim() || '';
    payload.senderName = senderNameEl?.value.trim() || 'KhoXR Báo Cáo Tự Động';
    const rawPass = appPassEl?.value || '';
    if (rawPass.trim().length > 0) {
      payload.appPassword = rawPass;
    }
  }

  return payload;
}

async function saveEmailReportConfig(silent = false) {
  const saveBtn = document.getElementById('btn-email-rep-save');
  if (saveBtn) saveBtn.disabled = true;

  try {
    const payload = buildEmailConfigPayloadFromForm();
    const updated = await api('/api/email-reports/config', 'PUT', payload);
    applyEmailReportConfigToUi(updated);
    if (!silent) {
      showToast('Đã lưu cấu hình Báo cáo Email tự động!', 'success');
    }
    return true;
  } catch (err) {
    showToast(`Lỗi lưu cấu hình Email: ${err.message}`, 'error');
    return false;
  } finally {
    if (saveBtn) saveBtn.disabled = false;
  }
}

async function sendEmailReportNow() {
  const sendBtn = document.getElementById('btn-email-rep-send-now');
  const senderEmailEl = document.getElementById('email-rep-sender-email');
  const appPassEl = document.getElementById('email-rep-app-password');
  const recipientsEl = document.getElementById('email-rep-recipients');

  const canEditSmtp = currentEmailReportConfig?.canEditSmtpCredentials !== false;
  const typedPass = appPassEl?.value.trim() || '';
  const typedSender = senderEmailEl?.value.trim() || '';
  const savedSender = currentEmailReportConfig?.senderEmail || '';
  const typedRecipients = recipientsEl?.value.trim() || '';

  if (canEditSmtp && (typedPass.length > 0 || typedSender !== savedSender)) {
    const saved = await saveEmailReportConfig(true);
    if (!saved) return;
  }

  if (sendBtn) {
    sendBtn.disabled = true;
    sendBtn.textContent = '⏳ Đang tổng hợp AI & gửi Gmail...';
  }

  try {
    const res = await api('/api/email-reports/send-now', 'POST', {
      overrideRecipientEmails: typedRecipients || null
    });
    showToast(res?.message || 'Đã gửi báo cáo Email thành công!', 'success');
  } catch (err) {
    showToast(`Gửi báo cáo thất bại: ${err.message}`, 'error');
  } finally {
    if (sendBtn) {
      sendBtn.disabled = false;
      sendBtn.textContent = '🚀 Gửi báo cáo ngay';
    }
    await loadEmailReportSection();
  }
}

export function initEmailReportEvents() {
  if (emailReportBound) return;
  const form = document.getElementById('form-email-report-config');
  if (!form) return;

  emailReportBound = true;
  form.addEventListener('submit', async (e) => {
    e.preventDefault();
    await saveEmailReportConfig(false);
  });

  document.getElementById('email-rep-enabled')?.addEventListener('change', () => {
    const enabledEl = document.getElementById('email-rep-enabled');
    const statusBadgeEl = document.getElementById('email-rep-status-badge');
    const timeEl = document.getElementById('email-rep-time');
    const frequencyEl = document.getElementById('email-rep-frequency');
    if (statusBadgeEl && enabledEl) {
      const isEnabled = enabledEl.checked;
      const freqLabel = frequencyEl?.value === 'Weekly' ? 'Chủ nhật hàng tuần' : 'Hàng ngày';
      statusBadgeEl.classList.toggle('active', isEnabled);
      statusBadgeEl.textContent = isEnabled
        ? `Sẽ bật • ${timeEl?.value || '21:00'} (${freqLabel})`
        : 'Đang tạm tắt';
    }
  });

  document.getElementById('btn-email-rep-send-now')?.addEventListener('click', sendEmailReportNow);
}

function initReportsToolbarAndCopilot() {
  const fromEl = document.getElementById('rep-date-from');
  const toEl = document.getElementById('rep-date-to');
  const shortcutBtn = document.getElementById('btn-rep-open-automation-hub');
  if (shortcutBtn) {
    shortcutBtn.style.display = canManageEmailReports() ? '' : 'none';
  }

  if (!reportsBound) {
    reportsBound = true;
    if (fromEl && !fromEl.value) applyPeriodPreset('30d');

    document.querySelectorAll('#rep-quick-period-chips [data-rep-period]').forEach(btn => {
      btn.addEventListener('click', () => {
        document.querySelectorAll('#rep-quick-period-chips [data-rep-period]').forEach(b => b.classList.remove('active'));
        btn.classList.add('active');
        applyPeriodPreset(btn.getAttribute('data-rep-period'));
        loadReports(true);
      });
    });

    shortcutBtn?.addEventListener('click', () => {
      state.pendingAutomationHubTab = 'email';
      state.scrollToAutomationHub = true;
      switchView('users');
    });

    fromEl?.addEventListener('change', () => loadReports(true));
    toEl?.addEventListener('change', () => loadReports(true));
  }

  if (!reportsCopilot && document.getElementById('reports-copilot-mount')) {
    reportsCopilot = mountCopilotBar('reports-copilot-mount', {
      module: 'reports',
      title: 'Cố vấn Phân tích Báo cáo & Dự báo Tài chính',
      placeholder: 'Hỏi AI về biến động biểu đồ, dự báo doanh thu hoặc báo cáo gửi Giám đốc...',
      chips: [
        { id: 'chart_narrative', label: '📊 AI Đọc hiểu biểu đồ' },
        { id: 'revenue_forecast', label: '🔮 Dự báo doanh thu 30 ngày' },
        { id: 'profit_optimization', label: '💰 Tối ưu lợi nhuận & dòng tiền' },
        { id: 'executive_report', label: '📑 Xuất báo cáo Giám đốc' }
      ],
      getContext: () => {
        const df = fromEl?.value || null;
        const dt = toEl?.value || null;
        return {
          dateFrom: df ? `${df}T00:00:00` : null,
          dateTo: dt ? `${dt}T23:59:59` : null,
          filterSummary: (df || dt) ? `Kỳ báo cáo: ${df || '...'} → ${dt || '...'}` : 'Toàn kỳ'
        };
      }
    });
  }
}

export async function loadReports(force = false) {
  if (!canManageEmailReports()) return;
  initReportsToolbarAndCopilot();
  try {
    const df = document.getElementById('rep-date-from')?.value || '';
    const dt = document.getElementById('rep-date-to')?.value || '';
    if (df || dt || force) {
      const qs = new URLSearchParams();
      if (df) qs.set('fromDate', df);
      if (dt) qs.set('toDate', dt);
      const url = qs.toString() ? `/api/Reports/Overview?${qs.toString()}` : '/api/Reports/Overview';
      state.overview = await api(url);
      renderDashboardMetrics(state.overview);
    } else if (state.overview) {
      renderDashboardMetrics(state.overview);
    } else {
      state.overview = await api('/api/Reports/Overview');
      renderDashboardMetrics(state.overview);
    }
  } catch (err) {
    showToast(`Lỗi tải báo cáo kỳ chọn: ${err.message}`, 'error');
  }
}

export function printReportSummary() {
  document.body.classList.add('printing-report');
  window.print();
  setTimeout(() => {
    document.body.classList.remove('printing-report');
  }, 1000);
}
