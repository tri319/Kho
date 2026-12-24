import { api } from './api.js';
import { state, chatState } from './state.js';
import { escapeHtml } from './utils.js';
import { showToast } from './ui.js';
import { openAiConfigModal, openChatbotPanel } from '../features/chat.js?v=20261225_v35';

function renderSafeMarkdown(text) {
  const safe = escapeHtml(text || '');
  const lines = safe.split(/\r?\n/);
  const parts = [];
  let inList = false;
  let tableRows = [];

  const formatInline = (line) => line
    .replace(/\*\*(.+?)\*\*/g, '<strong>$1</strong>')
    .replace(/`([^`]+)`/g, '<code style="background:rgba(28,25,23,0.07);padding:1px 6px;border-radius:6px;font-family:var(--font-mono);font-size:12px;">$1</code>');

  const flushList = () => {
    if (inList) {
      parts.push('</ul>');
      inList = false;
    }
  };

  const flushTable = () => {
    if (!tableRows.length) return;
    const isSeparatorRow = (cells) => cells.every(c => /^:?-{2,}:?$/.test(c.trim()));
    const headerCells = tableRows[0];
    const startBodyIdx = tableRows.length > 1 && isSeparatorRow(tableRows[1]) ? 2 : 1;
    let html = '<div class="khoxr-cp-md-table-wrap"><table class="khoxr-cp-md-table"><thead><tr>';
    headerCells.forEach(c => { html += `<th>${formatInline(c.trim())}</th>`; });
    html += '</tr></thead><tbody>';
    for (let i = startBodyIdx; i < tableRows.length; i += 1) {
      html += '<tr>';
      tableRows[i].forEach(c => { html += `<td>${formatInline(c.trim())}</td>`; });
      html += '</tr>';
    }
    html += '</tbody></table></div>';
    parts.push(html);
    tableRows = [];
  };

  for (const raw of lines) {
    const line = raw.trim();
    if (!line) {
      flushList();
      flushTable();
      continue;
    }
    if (line.startsWith('|') && line.endsWith('|') && line.length > 2) {
      flushList();
      const cells = line.slice(1, -1).split('|');
      tableRows.push(cells);
      continue;
    }
    flushTable();
    if (line.startsWith('### ')) {
      flushList();
      parts.push(`<h4>${formatInline(line.slice(4))}</h4>`);
    } else if (line.startsWith('## ')) {
      flushList();
      parts.push(`<h3>${formatInline(line.slice(3))}</h3>`);
    } else if (line.startsWith('- ') || line.startsWith('* ')) {
      if (!inList) { parts.push('<ul>'); inList = true; }
      parts.push(`<li>${formatInline(line.slice(2))}</li>`);
    } else {
      flushList();
      parts.push(`<p style="margin:4px 0;">${formatInline(line)}</p>`);
    }
  }
  flushList();
  flushTable();
  return parts.join('');
}

/**
 * Mounts a unified KhoXR AI Copilot bar into the given container element.
 */
export function mountCopilotBar(containerId, config = {}) {
  const container = document.getElementById(containerId);
  if (!container) return null;

  const moduleName = config.module || 'dashboard';
  const chips = Array.isArray(config.chips) && config.chips.length
    ? config.chips
    : [{ id: 'overview', label: '✨ Tổng quan thông minh' }];

  let selectedTask = chips[0].id;
  let lastMarkdown = '';

  const chipsHtml = chips.map((c, idx) =>
    `<button type="button" class="khoxr-cp-chip${idx === 0 ? ' active' : ''}" data-cp-task="${escapeHtml(c.id)}">${escapeHtml(c.label)}</button>`
  ).join('');

  container.innerHTML = `
    <div class="khoxr-copilot-bar" data-copilot-module="${escapeHtml(moduleName)}">
      <div class="khoxr-cp-top">
        <div class="khoxr-cp-badge" data-cp-badge>
          <span>✨ AI Copilot: ${escapeHtml(config.title || moduleName)}</span>
        </div>
        <div class="khoxr-cp-chips" data-cp-chips>${chipsHtml}</div>
      </div>

      <div class="khoxr-cp-exec">
        <input type="text" class="khoxr-cp-input" data-cp-input placeholder="${escapeHtml(config.placeholder || 'Nhập yêu cầu riêng cho AI phân tích dữ liệu hiện tại...')}">
        <button type="button" class="khoxr-cp-btn khoxr-cp-btn-api" data-cp-api>🔑 API AI</button>
        <button type="button" class="khoxr-cp-btn khoxr-cp-btn-run" data-cp-run>✨ AI Phân tích</button>
      </div>

      <div class="khoxr-copilot-result" data-cp-result>
        <div class="khoxr-cp-notice" data-cp-notice style="display:none;"></div>
        <div class="khoxr-cp-toolbar">
          <div class="khoxr-cp-meta" data-cp-meta>Model: --</div>
          <div class="khoxr-cp-tools">
            <button type="button" class="khoxr-cp-tool" data-cp-copy>📋 Sao chép</button>
            <button type="button" class="khoxr-cp-tool" data-cp-download>⬇️ Tải .md</button>
            <button type="button" class="khoxr-cp-tool khoxr-cp-tool-dark" data-cp-chat>💬 Đẩy sang Chat</button>
            <button type="button" class="khoxr-cp-tool" data-cp-collapse>▲ Thu gọn</button>
          </div>
        </div>
        <div class="khoxr-cp-body" data-cp-body></div>
        <div class="khoxr-cp-quick-actions" data-cp-actions style="display:none;"></div>
      </div>
    </div>
  `;

  const root = container.querySelector('.khoxr-copilot-bar');
  const badgeEl = root.querySelector('[data-cp-badge]');
  const inputEl = root.querySelector('[data-cp-input]');
  const apiBtn = root.querySelector('[data-cp-api]');
  const role = String(state.user?.role || '').toLowerCase();
  if (apiBtn) {
    apiBtn.style.display = (role === 'admin' || role === 'manager') ? '' : 'none';
  }
  const runBtn = root.querySelector('[data-cp-run]');
  const resultBox = root.querySelector('[data-cp-result]');
  const noticeEl = root.querySelector('[data-cp-notice]');
  const metaEl = root.querySelector('[data-cp-meta]');
  const bodyEl = root.querySelector('[data-cp-body]');
  const actionsEl = root.querySelector('[data-cp-actions]');

  const updateBadge = (text) => {
    if (badgeEl && text) {
      badgeEl.textContent = text;
    }
  };

  async function runAnalysis(override = null) {
    const ctx = typeof config.getContext === 'function' ? (config.getContext() || {}) : {};
    if (ctx.metricsBadgeText) updateBadge(ctx.metricsBadgeText);

    const effTask = override?.taskType || selectedTask;
    const effIds = override?.entityIds || ctx.entityIds || null;
    const effSummary = override?.filterSummary || ctx.filterSummary || null;

    if (override?.taskType) {
      root.querySelectorAll('.khoxr-cp-chip').forEach(c => {
        c.classList.toggle('active', c.getAttribute('data-cp-task') === effTask);
      });
    }

    runBtn.disabled = true;
    runBtn.textContent = 'Đang phân tích...';
    root.classList.add('is-analyzing');
    resultBox.style.display = 'block';
    noticeEl.style.display = 'none';
    actionsEl.style.display = 'none';
    metaEl.textContent = 'Đang tổng hợp dữ liệu SQL Server...';
    bodyEl.innerHTML = `
      <div class="khoxr-cp-shimmer-wrap">
        <div class="khoxr-cp-shimmer" style="width: 62%;"></div>
        <div class="khoxr-cp-shimmer" style="width: 94%;"></div>
        <div class="khoxr-cp-shimmer" style="width: 78%;"></div>
      </div>
    `;

    try {
      const res = await api('/api/chat/copilot', 'POST', {
        module: moduleName,
        taskType: effTask,
        entityIds: effIds,
        dateFrom: ctx.dateFrom || null,
        dateTo: ctx.dateTo || null,
        filterSummary: effSummary,
        customPrompt: inputEl.value.trim() || null
      });

      lastMarkdown = res.analysisMarkdown || '';
      if (res.contextMetricsSummary) {
        updateBadge(res.contextMetricsSummary);
      }
      metaEl.textContent = `Model: ${res.modelUsed || 'AI'} • ${res.usedLiveAi ? 'Live LLM' : 'SQL Fallback'}`;

      if (res.notice) {
        noticeEl.style.display = 'block';
        noticeEl.textContent = res.notice;
      } else {
        noticeEl.style.display = 'none';
      }

      bodyEl.innerHTML = renderSafeMarkdown(lastMarkdown);

      const quickActions = Array.isArray(res.quickActions) ? res.quickActions : [];
      if (quickActions.length > 0) {
        actionsEl.style.display = 'flex';
        actionsEl.innerHTML = quickActions.map((qa, idx) =>
          `<button type="button" class="khoxr-cp-quick-btn" data-qa-idx="${idx}">${escapeHtml(qa.label || qa.actionType)}</button>`
        ).join('');
        actionsEl.querySelectorAll('[data-qa-idx]').forEach(btn => {
          btn.addEventListener('click', () => {
            const qa = quickActions[parseInt(btn.getAttribute('data-qa-idx'), 10)];
            if (qa && typeof config.onQuickAction === 'function') {
              config.onQuickAction(qa);
            }
          });
        });
      }
    } catch (err) {
      resultBox.style.display = 'none';
      showToast(`Lỗi AI Copilot: ${err.message}`, 'error');
    } finally {
      root.classList.remove('is-analyzing');
      runBtn.disabled = false;
      runBtn.textContent = '✨ AI Phân tích';
    }
  }

  root.querySelectorAll('.khoxr-cp-chip').forEach(chip => {
    chip.addEventListener('click', () => {
      root.querySelectorAll('.khoxr-cp-chip').forEach(c => c.classList.remove('active'));
      chip.classList.add('active');
      selectedTask = chip.getAttribute('data-cp-task') || chips[0].id;
    });
    chip.addEventListener('dblclick', () => {
      root.querySelectorAll('.khoxr-cp-chip').forEach(c => c.classList.remove('active'));
      chip.classList.add('active');
      selectedTask = chip.getAttribute('data-cp-task') || chips[0].id;
      runAnalysis();
    });
  });

  apiBtn?.addEventListener('click', () => openAiConfigModal());
  runBtn?.addEventListener('click', runAnalysis);
  root.querySelector('[data-cp-collapse]')?.addEventListener('click', () => {
    resultBox.style.display = 'none';
  });

  root.querySelector('[data-cp-copy]')?.addEventListener('click', async () => {
    if (!lastMarkdown) return;
    try {
      await navigator.clipboard.writeText(lastMarkdown);
      showToast('Đã sao chép kết quả AI!', 'success');
    } catch {
      showToast('Không thể sao chép tự động.', 'warning');
    }
  });

  root.querySelector('[data-cp-download]')?.addEventListener('click', () => {
    if (!lastMarkdown) return;
    const blob = new Blob([lastMarkdown], { type: 'text/markdown;charset=utf-8' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = `KhoXR_Copilot_${moduleName}_${Date.now()}.md`;
    document.body.appendChild(a);
    a.click();
    a.remove();
    URL.revokeObjectURL(url);
    showToast('Đã tải xuống file kế hoạch (.md)!', 'success');
  });

  root.querySelector('[data-cp-chat]')?.addEventListener('click', () => {
    if (!lastMarkdown) return;
    openChatbotPanel();
    chatState.history.push({ role: 'user', text: `Ngữ cảnh AI Copilot phân hệ ${moduleName}` });
    chatState.history.push({ role: 'model', text: lastMarkdown });
    showToast('Đã đẩy ngữ cảnh sang Trợ lý Chat AI!', 'success');
  });

  return { updateBadge, runAnalysis };
}
