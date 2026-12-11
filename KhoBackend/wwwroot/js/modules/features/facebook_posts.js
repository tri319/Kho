import { state } from '../core/state.js';
import { api } from '../core/api.js';
import { formatCurrency, formatDate, getProductImageUrl, escapeHtml } from '../core/utils.js';
import { showToast, openModal, closeModal, switchView } from '../core/ui.js';
import { resolveProductById, getCurrentFilteredProducts } from './products/products_grid.js';

let currentFbConfig = null;
let fbEventsBound = false;
let fbModalProductId = null;

function canManageFacebook() {
  const role = String(state.user?.role || '').toLowerCase();
  return role === 'admin' || role === 'manager';
}

function formatTriggerLabel(triggerType) {
  return triggerType === 'ScheduledAutoPost' ? 'Tự động AI' : 'Đăng tay AI';
}

function applyFacebookConfigToUi(cfg) {
  if (!cfg) return;
  currentFbConfig = cfg;

  const isEnabled = Boolean(cfg.isAutoPostEnabled);
  const canEditCreds = cfg.canEditPageCredentials !== false;
  const hh = String(cfg.scheduleHourLocal ?? 10).padStart(2, '0');
  const mm = String(cfg.scheduleMinuteLocal ?? 0).padStart(2, '0');
  const timeStr = `${hh}:${mm}`;

  const enabledEl = document.getElementById('fb-cfg-enabled');
  const badgeEl = document.getElementById('fb-cfg-status-badge');
  const permNoteEl = document.getElementById('fb-cfg-perm-note');
  const pageIdEl = document.getElementById('fb-cfg-page-id');
  const pageNameEl = document.getElementById('fb-cfg-page-name');
  const versionEl = document.getElementById('fb-cfg-graph-version');
  const tokenEl = document.getElementById('fb-cfg-page-token');
  const tokenBadgeEl = document.getElementById('fb-cfg-token-badge');
  const triggerEl = document.getElementById('fb-cfg-trigger-type');
  const timeEl = document.getElementById('fb-cfg-time');
  const ctaEl = document.getElementById('fb-cfg-cta');
  const lastRunEl = document.getElementById('fb-cfg-last-run-box');

  if (enabledEl) enabledEl.checked = isEnabled;
  if (badgeEl) {
    badgeEl.classList.toggle('active', isEnabled);
    badgeEl.textContent = isEnabled ? `Đang bật • ${timeStr} hàng ngày` : 'Đang tạm tắt';
  }

  if (permNoteEl) permNoteEl.style.display = canEditCreds ? 'none' : 'block';

  if (pageIdEl) {
    pageIdEl.value = cfg.pageId || '';
    pageIdEl.disabled = !canEditCreds;
  }
  if (pageNameEl) {
    pageNameEl.value = cfg.pageName || '';
    pageNameEl.disabled = !canEditCreds;
  }
  if (versionEl) {
    versionEl.value = cfg.graphApiVersion || 'v22.0';
    versionEl.disabled = !canEditCreds;
  }
  if (tokenEl) {
    tokenEl.value = '';
    tokenEl.disabled = !canEditCreds;
    tokenEl.placeholder = cfg.hasPageAccessToken
      ? 'Để trống nếu giữ nguyên Page Access Token đã mã hóa...'
      : 'EAAG... (dán Page Access Token dài hạn tại đây)';
  }
  if (tokenBadgeEl) {
    tokenBadgeEl.classList.toggle('saved', Boolean(cfg.hasPageAccessToken));
    tokenBadgeEl.textContent = cfg.hasPageAccessToken ? 'Đã lưu Token mã hóa' : 'Chưa lưu Token';
  }

  if (triggerEl) triggerEl.value = cfg.autoPostTriggerType || 'NearExpiryAndNew';
  if (timeEl) timeEl.value = timeStr;
  if (ctaEl) ctaEl.value = cfg.defaultCallToAction || '';

  if (lastRunEl) {
    lastRunEl.classList.remove('success', 'failed');
    if (cfg.lastRunMessage) {
      const statusLower = String(cfg.lastRunStatus || '').toLowerCase();
      if (statusLower === 'success') lastRunEl.classList.add('success');
      if (statusLower === 'failed') lastRunEl.classList.add('failed');
      lastRunEl.textContent = `Lần đăng gần nhất (${cfg.lastRunStatus || '--'}): ${cfg.lastRunMessage}`;
    } else {
      lastRunEl.textContent = 'Chưa có lịch sử tự động đăng bài hoặc đăng thủ công lên Facebook.';
    }
  }
}

function renderFacebookLogsTable(logs) {
  const tbody = document.getElementById('fb-post-logs-body');
  if (!tbody) return;
  if (!Array.isArray(logs) || logs.length === 0) {
    tbody.innerHTML = `<tr><td colspan="6" style="text-align: center; color: var(--text-muted); padding: 14px;">Chưa có lịch sử đăng bài Fanpage nào.</td></tr>`;
    return;
  }

  tbody.innerHTML = logs.map(log => {
    const badgeClass = log.isSuccess ? 'badge-success' : 'badge-danger';
    const statusText = log.isSuccess ? 'Thành công' : 'Thất bại';
    const postMeta = log.facebookPostId
      ? `<span class="mono-tag" style="font-size: 11px;">${escapeHtml(log.facebookPostId)}</span>`
      : '';
    const errLine = log.errorSummary
      ? `<div style="font-size: 11px; color: #B91C1C; margin-top: 2px;">${escapeHtml(log.errorSummary)}</div>`
      : '';

    return `
      <tr>
        <td style="white-space: nowrap; font-size: 12px; color: var(--text-muted);">${formatDate(log.createdAtUtc)}</td>
        <td style="font-weight: 600;">${escapeHtml(log.productName || (log.productId ? `SP #${log.productId}` : 'Sản phẩm'))}</td>
        <td><span class="badge badge-secondary">${escapeHtml(formatTriggerLabel(log.triggerType))}</span></td>
        <td>${log.hasPhoto ? '<span class="badge badge-primary">Kèm ảnh</span>' : '<span class="badge badge-secondary">Chỉ chữ</span>'}</td>
        <td>
          ${postMeta}
          <div style="font-size: 11.5px; color: var(--text-secondary); margin-top: 2px; max-width: 260px; white-space: nowrap; overflow: hidden; text-overflow: ellipsis;">
            ${escapeHtml(log.caption || '')}
          </div>
          ${errLine}
        </td>
        <td><span class="badge ${badgeClass}">${statusText}</span></td>
      </tr>
    `;
  }).join('');
}

let messengerConfigBridge = null;

export function registerMessengerConfigBridge(bridge) {
  messengerConfigBridge = bridge || null;
}

export async function loadFacebookConfigSection() {
  if (!canManageFacebook()) return null;
  try {
    const [cfg, logs] = await Promise.all([
      api('/api/facebook/config'),
      api('/api/facebook/logs?limit=10')
    ]);
    applyFacebookConfigToUi(cfg);
    if (messengerConfigBridge?.applyConfig) {
      messengerConfigBridge.applyConfig(cfg);
    }
    renderFacebookLogsTable(logs);
    return cfg;
  } catch (err) {
    const lastRunEl = document.getElementById('fb-cfg-last-run-box');
    if (lastRunEl) {
      lastRunEl.classList.add('failed');
      lastRunEl.textContent = `Không tải được cấu hình Facebook: ${err.message}`;
    }
    return null;
  }
}

function buildFacebookConfigPayloadFromForm() {
  const timeVal = document.getElementById('fb-cfg-time')?.value || '10:00';
  const [hhRaw, mmRaw] = timeVal.split(':');
  const scheduleHourLocal = Math.min(23, Math.max(0, parseInt(hhRaw || '10', 10) || 0));
  const scheduleMinuteLocal = Math.min(59, Math.max(0, parseInt(mmRaw || '0', 10) || 0));

  const payload = {
    isAutoPostEnabled: Boolean(document.getElementById('fb-cfg-enabled')?.checked),
    autoPostTriggerType: document.getElementById('fb-cfg-trigger-type')?.value || 'NearExpiryAndNew',
    scheduleHourLocal,
    scheduleMinuteLocal,
    timeZoneId: 'Asia/Ho_Chi_Minh',
    defaultCallToAction: document.getElementById('fb-cfg-cta')?.value.trim() || ''
  };

  if (currentFbConfig?.canEditPageCredentials !== false) {
    payload.pageId = document.getElementById('fb-cfg-page-id')?.value.trim() || '';
    payload.pageName = document.getElementById('fb-cfg-page-name')?.value.trim() || '';
    payload.graphApiVersion = document.getElementById('fb-cfg-graph-version')?.value.trim() || 'v22.0';
    const rawToken = document.getElementById('fb-cfg-page-token')?.value.trim() || '';
    if (rawToken.length > 0) {
      payload.pageAccessToken = rawToken;
    }
  }

  return payload;
}

export async function saveFacebookConfig() {
  const saveBtn = document.getElementById('btn-fb-save-config');
  const msgSaveBtn = document.getElementById('btn-msg-save-config');
  if (saveBtn) saveBtn.disabled = true;
  if (msgSaveBtn) msgSaveBtn.disabled = true;

  try {
    const payload = buildFacebookConfigPayloadFromForm();
    if (messengerConfigBridge?.buildPayload) {
      Object.assign(payload, messengerConfigBridge.buildPayload());
    }
    const updated = await api('/api/facebook/config', 'PUT', payload);
    applyFacebookConfigToUi(updated);
    if (messengerConfigBridge?.applyConfig) {
      messengerConfigBridge.applyConfig(updated);
    }
    showToast('Đã lưu cấu hình Fanpage Facebook & AI Messenger!', 'success');
  } catch (err) {
    showToast(`Lỗi lưu cấu hình Fanpage: ${err.message}`, 'error');
  } finally {
    if (saveBtn) saveBtn.disabled = false;
    if (msgSaveBtn) msgSaveBtn.disabled = false;
  }
}

async function verifyFacebookConnection() {
  const btn = document.getElementById('btn-fb-verify-connection');
  const resultBox = document.getElementById('fb-cfg-verify-result');
  if (btn) btn.disabled = true;
  if (resultBox) {
    resultBox.style.display = 'block';
    resultBox.style.background = '#F5F2EB';
    resultBox.style.border = '1px solid rgba(28, 25, 23, 0.14)';
    resultBox.style.color = '#1C1917';
    resultBox.textContent = '⏳ Đang kiểm tra kết nối tới Meta Graph API...';
  }

  try {
    const req = {};
    if (currentFbConfig?.canEditPageCredentials !== false) {
      const pageId = document.getElementById('fb-cfg-page-id')?.value.trim();
      const version = document.getElementById('fb-cfg-graph-version')?.value.trim();
      const token = document.getElementById('fb-cfg-page-token')?.value.trim();
      if (pageId) req.pageId = pageId;
      if (version) req.graphApiVersion = version;
      if (token) req.pageAccessToken = token;
    }

    const res = await api('/api/facebook/verify-connection', 'POST', req);
    if (res?.pageName) {
      const pageNameEl = document.getElementById('fb-cfg-page-name');
      if (pageNameEl) {
        pageNameEl.value = res.pageName;
      }
    }

    if (res?.tokenAutoUpgraded) {
      const tokenEl = document.getElementById('fb-cfg-page-token');
      const tokenBadgeEl = document.getElementById('fb-cfg-token-badge');
      if (tokenEl) {
        tokenEl.value = '';
        tokenEl.placeholder = 'Đã tự quy đổi & lưu Page Access Token mã hóa (để trống nếu giữ nguyên)...';
      }
      if (tokenBadgeEl) {
        tokenBadgeEl.classList.add('saved');
        tokenBadgeEl.textContent = 'Đã lưu Token mã hóa';
      }
      if (currentFbConfig) {
        currentFbConfig.hasPageAccessToken = true;
      }
    }

    if (resultBox) {
      resultBox.style.background = 'rgba(31, 157, 99, 0.10)';
      resultBox.style.border = '1px solid rgba(31, 157, 99, 0.28)';
      resultBox.style.color = '#065F46';
      resultBox.textContent = `✅ ${res.message || 'Kết nối Fanpage Facebook thành công!'}`;
    }
    showToast(res.message || 'Kết nối Fanpage thành công!', 'success');
  } catch (err) {
    if (resultBox) {
      resultBox.style.background = 'rgba(217, 72, 72, 0.10)';
      resultBox.style.border = '1px solid rgba(217, 72, 72, 0.28)';
      resultBox.style.color = '#991B1B';
      resultBox.textContent = `❌ ${err.message}`;
    }
    showToast(`Kiểm tra thất bại: ${err.message}`, 'error');
  } finally {
    if (btn) btn.disabled = false;
  }
}

function renderFbModalProductPreview(product) {
  const previewEl = document.getElementById('fb-post-product-preview');
  const attachEl = document.getElementById('fb-post-attach-photo');
  if (!previewEl) return;

  if (!product) {
    previewEl.innerHTML = `<span style="font-size: 12.5px; color: var(--text-muted);">Chưa chọn sản phẩm.</span>`;
    return;
  }

  const imgUrl = getProductImageUrl(product.imageUrl);
  const expText = product.expiryDate
    ? ` • HSD: ${formatDate(product.expiryDate)}`
    : '';
  previewEl.innerHTML = `
    <img src="${escapeHtml(imgUrl)}" alt="${escapeHtml(product.name)}" onerror="this.src='/uploads/products/p1.jpg'">
    <div style="min-width: 0; flex: 1;">
      <div style="font-weight: 800; font-size: 13.5px; color: var(--obsidian); white-space: nowrap; overflow: hidden; text-overflow: ellipsis;">
        ${escapeHtml(product.name)}
      </div>
      <div style="font-size: 12px; color: var(--text-secondary); margin-top: 2px;">
        <span class="mono-tag" style="font-size: 11px;">${escapeHtml(product.sku)}</span>
        • <strong style="color: #B45309;">${formatCurrency(product.price)}</strong>
        • Tồn: <strong>${product.stockQuantity}</strong>${escapeHtml(expText)}
      </div>
    </div>
  `;

  if (attachEl) {
    attachEl.checked = Boolean(product.imageUrl);
  }
}

async function generateDraftForModal() {
  if (!fbModalProductId) {
    showToast('Vui lòng chọn sản phẩm trước!', 'warning');
    return;
  }

  const draftBtn = document.getElementById('btn-fb-generate-draft');
  const captionEl = document.getElementById('fb-post-caption');
  const metaEl = document.getElementById('fb-post-ai-meta');
  const goalEl = document.getElementById('fb-post-campaign-goal');

  if (draftBtn) {
    draftBtn.disabled = true;
    draftBtn.innerHTML = `<i class="fa-solid fa-spinner fa-spin"></i> <span>AI đang viết...</span>`;
  }
  if (metaEl) metaEl.textContent = 'Đang soạn thảo bằng AI...';

  try {
    const res = await api('/api/facebook/generate-draft', 'POST', {
      productId: fbModalProductId,
      campaignGoal: goalEl?.value || null
    });
    if (captionEl) captionEl.value = res.caption || '';
    if (metaEl) {
      metaEl.textContent = res.usedAi
        ? `✨ AI (${res.modelUsed || 'Gemini'})`
        : '📝 Mẫu chuẩn KhoXR';
    }
  } catch (err) {
    if (metaEl) metaEl.textContent = 'Lỗi tạo bài viết';
    showToast(`Không tạo được bản nháp AI: ${err.message}`, 'error');
  } finally {
    if (draftBtn) {
      draftBtn.disabled = false;
      draftBtn.innerHTML = `<i class="fa-solid fa-wand-magic-sparkles"></i> <span>✨ AI Soạn lại bài</span>`;
    }
  }
}

async function publishModalPostNow() {
  if (!fbModalProductId) {
    showToast('Chưa chọn sản phẩm để đăng bài.', 'warning');
    return;
  }

  const publishBtn = document.getElementById('btn-fb-publish-now');
  const caption = document.getElementById('fb-post-caption')?.value.trim() || '';
  const attachPhoto = Boolean(document.getElementById('fb-post-attach-photo')?.checked);
  const campaignGoal = document.getElementById('fb-post-campaign-goal')?.value || null;

  if (publishBtn) {
    publishBtn.disabled = true;
    publishBtn.innerHTML = `<i class="fa-solid fa-spinner fa-spin"></i> <span>Đang đăng Fanpage...</span>`;
  }

  try {
    const res = await api('/api/facebook/publish', 'POST', {
      productId: fbModalProductId,
      customCaption: caption || null,
      attachPhoto,
      campaignGoal
    });

    showToast(res.message || 'Đã đăng bài lên Fanpage Facebook thành công!', 'success');
    closeModal('modal-facebook-post');
    loadFacebookConfigSection();
  } catch (err) {
    showToast(`Đăng Fanpage thất bại: ${err.message}`, 'error');
  } finally {
    if (publishBtn) {
      publishBtn.disabled = false;
      publishBtn.innerHTML = `<i class="fa-brands fa-facebook"></i> <span>Đăng lên Fanpage ngay</span>`;
    }
  }
}

export async function openFacebookPostModal(productId = null) {
  initFacebookConfigEvents();

  if (!canManageFacebook()) {
    showToast('Chỉ Quản trị viên hoặc Quản lý mới có quyền đăng bài Fanpage.', 'warning');
    return;
  }

  let candidateProducts = getCurrentFilteredProducts();
  if (!candidateProducts || !candidateProducts.length) {
    candidateProducts = state.products || [];
  }

  if ((!candidateProducts || !candidateProducts.length) && !productId) {
    try {
      const paged = await api('/api/Products/paged?page=1&pageSize=20');
      candidateProducts = Array.isArray(paged?.items) ? paged.items : [];
    } catch {
      candidateProducts = [];
    }
  }

  let selectedProduct = productId ? await resolveProductById(productId) : candidateProducts[0] || null;
  if (!selectedProduct) {
    showToast('Chưa có sản phẩm nào để soạn bài đăng Facebook!', 'warning');
    return;
  }

  fbModalProductId = selectedProduct.id;

  const pickerWrap = document.getElementById('fb-post-product-picker-wrap');
  const selectEl = document.getElementById('fb-post-product-select');
  if (selectEl && pickerWrap) {
    const listForSelect = candidateProducts.some(p => p.id === selectedProduct.id)
      ? candidateProducts
      : [selectedProduct, ...candidateProducts];
    selectEl.innerHTML = listForSelect.map(p =>
      `<option value="${p.id}">${escapeHtml(p.name)} (${escapeHtml(p.sku)}) - ${formatCurrency(p.price)}</option>`
    ).join('');
    selectEl.value = String(selectedProduct.id);
    pickerWrap.style.display = productId && listForSelect.length <= 1 ? 'none' : 'block';
  }

  renderFbModalProductPreview(selectedProduct);
  const captionEl = document.getElementById('fb-post-caption');
  if (captionEl) captionEl.value = '';
  const goalEl = document.getElementById('fb-post-campaign-goal');
  if (goalEl) goalEl.value = '';

  const cfgWarningEl = document.getElementById('fb-post-config-warning');
  try {
    const cfg = await api('/api/facebook/config');
    currentFbConfig = cfg;
    if (cfgWarningEl) {
      const missingCreds = !cfg?.pageId || !cfg?.hasPageAccessToken;
      cfgWarningEl.style.display = missingCreds ? 'block' : 'none';
    }
  } catch {
    if (cfgWarningEl) cfgWarningEl.style.display = 'none';
  }

  openModal('modal-facebook-post');
  await generateDraftForModal();
}

export function initFacebookConfigEvents() {
  if (fbEventsBound) return;
  fbEventsBound = true;

  document.getElementById('form-fb-page-config')?.addEventListener('submit', async (e) => {
    e.preventDefault();
    await saveFacebookConfig();
  });

  document.getElementById('btn-fb-verify-connection')?.addEventListener('click', verifyFacebookConnection);

  document.getElementById('btn-fb-toggle-token-visibility')?.addEventListener('click', () => {
    const input = document.getElementById('fb-cfg-page-token');
    const icon = document.querySelector('#btn-fb-toggle-token-visibility i');
    if (!input) return;
    const isPwd = input.type === 'password';
    input.type = isPwd ? 'text' : 'password';
    if (icon) icon.className = isPwd ? 'fa-solid fa-eye-slash' : 'fa-solid fa-eye';
  });

  document.getElementById('fb-cfg-enabled')?.addEventListener('change', () => {
    const enabled = Boolean(document.getElementById('fb-cfg-enabled')?.checked);
    const badgeEl = document.getElementById('fb-cfg-status-badge');
    const timeVal = document.getElementById('fb-cfg-time')?.value || '10:00';
    if (badgeEl) {
      badgeEl.classList.toggle('active', enabled);
      badgeEl.textContent = enabled ? `Sẽ bật • ${timeVal} hàng ngày` : 'Đang tạm tắt';
    }
  });

  document.getElementById('fb-post-product-select')?.addEventListener('change', async (e) => {
    const id = parseInt(e.target.value, 10);
    if (!id) return;
    fbModalProductId = id;
    const prod = await resolveProductById(id);
    renderFbModalProductPreview(prod);
    await generateDraftForModal();
  });

  document.getElementById('btn-fb-generate-draft')?.addEventListener('click', generateDraftForModal);
  document.getElementById('btn-fb-publish-now')?.addEventListener('click', publishModalPostNow);

  document.getElementById('btn-fb-goto-config')?.addEventListener('click', () => {
    closeModal('modal-facebook-post');
    state.pendingAutomationHubTab = 'facebook';
    state.scrollToAutomationHub = true;
    switchView('users');
  });
}
