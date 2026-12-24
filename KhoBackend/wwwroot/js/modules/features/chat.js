import { state, chatState } from '../core/state.js';
import { api } from '../core/api.js';
import { formatDate, formatCurrency, escapeHtml } from '../core/utils.js';
import { showToast, openModal, closeModal, switchView } from '../core/ui.js';

function formatChatMessageHtml(text) {
  let safe = escapeHtml(text || '');
  safe = safe.replace(/\*\*(.+?)\*\*/g, '<strong>$1</strong>');
  safe = safe.replace(/`([^`]+)`/g, '<code style="background:rgba(30,29,27,0.08);padding:1px 5px;border-radius:6px;font-size:12px;">$1</code>');
  safe = safe.replace(/\n/g, '<br>');
  return safe;
}

function formatAdvisorMarkdownHtml(text) {
  const safe = escapeHtml(text || '');
  const lines = safe.split(/\r?\n/);
  const htmlParts = [];
  let inList = false;
  let tableRows = [];

  const formatInline = (line) => line
    .replace(/\*\*(.+?)\*\*/g, '<strong>$1</strong>')
    .replace(/`([^`]+)`/g, '<code style="background:rgba(28,25,23,0.07);padding:1px 6px;border-radius:6px;font-family:var(--font-mono);font-size:12px;">$1</code>');

  const flushList = () => {
    if (inList) {
      htmlParts.push('</ul>');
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
    htmlParts.push(html);
    tableRows = [];
  };

  for (const rawLine of lines) {
    const line = rawLine.trim();
    if (!line) {
      flushList();
      flushTable();
      continue;
    }

    if (line.startsWith('|') && line.endsWith('|') && line.length > 2) {
      flushList();
      tableRows.push(line.slice(1, -1).split('|'));
      continue;
    }
    flushTable();

    if (line.startsWith('### ')) {
      flushList();
      htmlParts.push(`<h4>${formatInline(line.slice(4))}</h4>`);
    } else if (line.startsWith('## ')) {
      flushList();
      htmlParts.push(`<h3>${formatInline(line.slice(3))}</h3>`);
    } else if (line.startsWith('- ') || line.startsWith('* ')) {
      if (!inList) { htmlParts.push('<ul>'); inList = true; }
      htmlParts.push(`<li>${formatInline(line.slice(2))}</li>`);
    } else {
      flushList();
      htmlParts.push(`<p style="margin: 4px 0;">${formatInline(line)}</p>`);
    }
  }
  flushList();
  flushTable();
  return htmlParts.join('');
}

let advisorContext = {
  productIds: [],
  filterSummary: 'Tất cả sản phẩm',
  taskType: 'business_clearance',
  lastAdviceText: ''
};

export async function runInlineProductAiAdvisor(filteredProducts, filterSummary) {
  const list = Array.isArray(filteredProducts) ? filteredProducts : [];
  if (!list.length) {
    showToast('Không có sản phẩm nào trong bộ lọc hiện tại để phân tích!', 'warning');
    return;
  }

  advisorContext.productIds = list.map(p => p.id).filter(Boolean);
  advisorContext.filterSummary = filterSummary || 'Tập sản phẩm đang lọc';
  advisorContext.lastAdviceText = '';

  const runBtn = document.getElementById('btn-uf-run-ai');
  const runLabel = document.getElementById('btn-uf-run-ai-label');
  const panel = document.getElementById('uf-ai-result-panel');
  const loadingEl = document.getElementById('uf-ai-loading');
  const bodyEl = document.getElementById('uf-ai-body');
  const contentEl = document.getElementById('uf-ai-result-content');
  const metaEl = document.getElementById('uf-ai-meta');
  const noticeEl = document.getElementById('uf-ai-notice');
  const customPrompt = document.getElementById('uf-ai-custom-prompt')?.value.trim() || null;

  if (panel) panel.style.display = 'block';
  if (loadingEl) loadingEl.style.display = 'flex';
  if (bodyEl) bodyEl.style.display = 'none';
  if (runBtn) runBtn.disabled = true;
  if (runLabel) runLabel.textContent = 'Đang phân tích...';

  try {
    const res = await api('/api/chat/product-advisor', 'POST', {
      productIds: advisorContext.productIds,
      taskType: advisorContext.taskType,
      filterContextSummary: advisorContext.filterSummary,
      customPrompt
    });

    advisorContext.lastAdviceText = res.advice || '';
    if (loadingEl) loadingEl.style.display = 'none';
    if (bodyEl) bodyEl.style.display = 'block';
    if (contentEl) contentEl.innerHTML = formatAdvisorMarkdownHtml(advisorContext.lastAdviceText);
    if (metaEl) {
      metaEl.textContent = `Model: ${res.modelUsed || 'AI'} • ${res.summary?.totalMatchedProducts || advisorContext.productIds.length} SP • ${advisorContext.filterSummary}`;
    }
    if (noticeEl) {
      if (res.notice) {
        noticeEl.style.display = 'block';
        noticeEl.textContent = res.notice;
      } else {
        noticeEl.style.display = 'none';
      }
    }
  } catch (err) {
    if (loadingEl) loadingEl.style.display = 'none';
    if (panel) panel.style.display = 'none';
    showToast(`Lỗi phân tích AI: ${err.message}`, 'error');
  } finally {
    if (runBtn) runBtn.disabled = false;
    if (runLabel) runLabel.textContent = `✨ AI Phân tích (${advisorContext.productIds.length} SP)`;
  }
}

export function setAdvisorTaskType(taskType) {
  advisorContext.taskType = taskType || 'business_clearance';
  document.querySelectorAll('#uf-ai-task-chips .uf-task-chip').forEach(chip => {
    chip.classList.toggle('active', chip.getAttribute('data-task') === advisorContext.taskType);
  });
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

export function openChatbotPanel() {
  const panel = document.getElementById('chatbot-panel');
  if (!panel) return;
  panel.classList.add('active');
  panel.setAttribute('aria-hidden', 'false');
  loadAiConfigSummary();
  setTimeout(() => document.getElementById('chatbot-input')?.focus(), 180);
}

export function closeChatbotPanel() {
  const panel = document.getElementById('chatbot-panel');
  if (!panel) return;
  panel.classList.remove('active');
  panel.setAttribute('aria-hidden', 'true');
}

export function toggleChatbotPanel() {
  const panel = document.getElementById('chatbot-panel');
  if (!panel) return;
  if (panel.classList.contains('active')) {
    closeChatbotPanel();
  } else {
    openChatbotPanel();
  }
}

function canManageAiConfig() {
  const role = String(state.user?.role || '').toLowerCase();
  return role === 'admin' || role === 'manager';
}

export async function loadAiConfigSummary() {
  if (!state.token && !state.user) return null;
  try {
    const cfg = await api('/api/Chat/Config');
    chatState.config = cfg;
    const sub = document.getElementById('chatbot-model-subtitle');
    if (sub) {
      if (!cfg.isEnabled) {
        sub.textContent = canManageAiConfig()
          ? 'Chatbot đang tắt • Bấm cài đặt để bật'
          : 'Chatbot đang tạm tắt';
      } else if (!cfg.hasApiKey) {
        sub.textContent = canManageAiConfig()
          ? 'Chưa có API Key • Cần cấu hình'
          : 'Trợ lý AI chưa sẵn sàng';
      } else {
        sub.textContent = `${cfg.modelName || 'gemini-3.5-flash'} • Dữ liệu máy chủ trực tiếp`;
      }
    }
    return cfg;
  } catch {
    return null;
  }
}

export async function loadGeminiConfigPanel() {
  const testBox = document.getElementById('ai-cfg-test-result');
  if (testBox) {
    testBox.style.display = 'none';
    testBox.textContent = '';
  }

  const cfg = await loadAiConfigSummary();
  if (!cfg) return null;

  const enabledEl = document.getElementById('ai-cfg-enabled');
  const keyEl = document.getElementById('ai-cfg-apikey');
  const hintEl = document.getElementById('ai-cfg-masked-hint');
  const modelSelect = document.getElementById('ai-cfg-model');
  const promptEl = document.getElementById('ai-cfg-prompt');
  const statusBadge = document.getElementById('ai-config-status-badge');
  const updatedMeta = document.getElementById('ai-cfg-updated-meta');
  const saveBtn = document.getElementById('btn-save-ai-config');
  const testBtn = document.getElementById('btn-test-ai-connection');

  if (enabledEl) enabledEl.checked = !!cfg.isEnabled;
  if (keyEl) keyEl.value = cfg.apiKey || '';
  if (hintEl) {
    hintEl.textContent = cfg.hasApiKey
      ? `Khóa hiện tại: ${cfg.maskedApiKey}`
      : 'Chưa cấu hình API Key';
  }

  if (modelSelect) {
    if (cfg.modelName && !Array.from(modelSelect.options).some(o => o.value === cfg.modelName)) {
      const opt = document.createElement('option');
      opt.value = cfg.modelName;
      opt.textContent = cfg.modelName;
      modelSelect.appendChild(opt);
    }
    if (cfg.modelName) modelSelect.value = cfg.modelName;
  }

  if (promptEl) promptEl.value = cfg.systemPrompt || '';
  if (statusBadge) {
    statusBadge.textContent = cfg.isEnabled ? 'Đang bật' : 'Đang tắt';
    statusBadge.className = `badge ${cfg.isEnabled ? 'badge-success' : 'badge-danger'}`;
  }

  if (updatedMeta) {
    updatedMeta.textContent = `Cập nhật lần cuối: ${formatDate(cfg.updatedAt)} bởi ${cfg.updatedBy || 'System'}`;
  }

  const isAdmin = !!cfg.isAdmin;
  if (saveBtn) saveBtn.disabled = !isAdmin;
  if (testBtn) testBtn.disabled = !isAdmin;
  if (enabledEl) enabledEl.disabled = !isAdmin;
  if (keyEl) keyEl.disabled = !isAdmin;
  if (modelSelect) modelSelect.disabled = !isAdmin;
  if (promptEl) promptEl.disabled = !isAdmin;

  if (!isAdmin && testBox) {
    testBox.style.display = 'block';
    testBox.style.background = 'var(--warning-light)';
    testBox.style.color = 'var(--warning)';
    testBox.textContent = 'Chỉ tài khoản Admin mới có quyền chỉnh sửa hoặc kiểm tra API Key trên máy chủ.';
  }

  return cfg;
}

export async function openAiConfigModal(targetTab = 'gemini') {
  if (!canManageAiConfig()) return;
  closeChatbotPanel();
  state.pendingAutomationHubTab = targetTab === 'email' ? 'email' : 'gemini';
  state.scrollToAutomationHub = true;
  switchView('users');
}

async function sendChatMessage(rawText) {
  const text = (rawText || '').trim();
  if (!text || chatState.isSending) return;
  if (!state.token && !state.user) {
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

export function setupChatbotEvents() {
  document.getElementById('chatbot-fab')?.addEventListener('click', toggleChatbotPanel);
  document.getElementById('btn-chat-close')?.addEventListener('click', closeChatbotPanel);
  document.getElementById('btn-chat-open-config')?.addEventListener('click', () => openAiConfigModal('gemini'));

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

  document.getElementById('ai-cfg-enabled')?.addEventListener('change', (e) => {
    const statusBadge = document.getElementById('ai-config-status-badge');
    if (statusBadge) {
      const on = Boolean(e.target.checked);
      statusBadge.textContent = on ? 'Đang bật' : 'Đang tắt';
      statusBadge.className = `badge ${on ? 'badge-success' : 'badge-danger'}`;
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
      await loadGeminiConfigPanel();
    } catch (err) {
      showToast(`Lỗi lưu cấu hình API: ${err.message}`, 'error');
    } finally {
      if (saveBtn) saveBtn.disabled = false;
    }
  });

  // Inline Unified AI Strategy Bar toolbar events
  document.getElementById('btn-uf-open-ai-config')?.addEventListener('click', () => openAiConfigModal('gemini'));

  document.getElementById('btn-uf-ai-collapse')?.addEventListener('click', () => {
    const panel = document.getElementById('uf-ai-result-panel');
    if (panel) panel.style.display = 'none';
  });

  document.getElementById('btn-uf-ai-copy')?.addEventListener('click', async () => {
    if (!advisorContext.lastAdviceText) return;
    try {
      await navigator.clipboard.writeText(advisorContext.lastAdviceText);
      showToast('Đã sao chép kế hoạch vào clipboard!', 'success');
    } catch {
      showToast('Không thể sao chép tự động, vui lòng bôi đen nội dung.', 'warning');
    }
  });

  document.getElementById('btn-uf-ai-download')?.addEventListener('click', () => {
    if (!advisorContext.lastAdviceText) return;
    const blob = new Blob([advisorContext.lastAdviceText], { type: 'text/markdown;charset=utf-8' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = `KhoXR_AI_Advisor_${Date.now()}.md`;
    document.body.appendChild(a);
    a.click();
    a.remove();
    URL.revokeObjectURL(url);
    showToast('Đã tải xuống file kế hoạch (.md)!', 'success');
  });

  document.getElementById('btn-uf-ai-to-chat')?.addEventListener('click', () => {
    if (!advisorContext.lastAdviceText) return;
    openChatbotPanel();
    const summaryIntro = `Ngữ cảnh từ Trạm AI (${advisorContext.filterSummary}, ${advisorContext.productIds.length} SP)`;
    chatState.history.push({ role: 'user', text: summaryIntro });
    chatState.history.push({ role: 'model', text: advisorContext.lastAdviceText });
    appendChatMessage('bot', `Đã nạp kế hoạch phân tích **${advisorContext.productIds.length} sản phẩm** (${advisorContext.filterSummary}). Bạn muốn hỏi sâu thêm điểm nào?`, 'Từ Trạm AI Chiến Lược');
  });
}
