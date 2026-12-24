/**
 * Parallel HTML view-partial loader for KhoXR Native ES Modules UI.
 */

import { escapeHtml } from './utils.js';

function showLoaderOverlay() {
  let overlay = document.getElementById('view-loader-overlay');
  if (!overlay) {
    overlay = document.createElement('div');
    overlay.id = 'view-loader-overlay';
    overlay.style.cssText = [
      'position:fixed', 'inset:0', 'z-index:9999',
      'display:flex', 'flex-direction:column', 'align-items:center', 'justify-content:center',
      'background:rgba(246,241,233,0.92)', 'backdrop-filter:blur(10px)',
      'font-family:"Be Vietnam Pro",sans-serif', 'color:#1E1D1B', 'transition:opacity 0.2s ease'
    ].join(';');
    overlay.innerHTML = `
      <div style="padding:20px 28px;border-radius:18px;background:rgba(255,255,255,0.88);border:1px solid rgba(30,29,27,0.1);box-shadow:0 12px 32px rgba(30,29,27,0.08);text-align:center;">
        <div style="font-size:15px;font-weight:700;margin-bottom:6px;">KhoXR Pro đang khởi tạo giao diện...</div>
        <div style="font-size:12px;color:#78716C;">Đang nạp các phân hệ quản trị kho</div>
      </div>`;
    document.body.appendChild(overlay);
  }
  return overlay;
}

function showLoaderError(overlay, errorMessage, retryFn) {
  if (!overlay) return;
  overlay.innerHTML = `
    <div style="max-width:420px;padding:22px 26px;border-radius:18px;background:#FFF;border:1px solid #FCA5A5;box-shadow:0 12px 32px rgba(0,0,0,0.1);text-align:center;">
      <div style="font-size:16px;font-weight:800;color:#B91C1C;margin-bottom:8px;">Không thể tải giao diện ứng dụng</div>
      <div style="font-size:13px;color:#57534E;margin-bottom:14px;">${escapeHtml(errorMessage || 'Kết nối mạng bị gián đoạn khi nạp thành phần HTML.')}</div>
      <button type="button" id="btn-retry-view-load" class="btn btn-primary" style="padding:8px 18px;cursor:pointer;">Thử tải lại</button>
    </div>`;
  document.getElementById('btn-retry-view-load')?.addEventListener('click', retryFn);
}

/**
 * Fetches all `[data-view]` partial HTML fragments in parallel and injects them into the DOM.
 * Preserves element order and strips placeholder wrapper using outerHTML replacement.
 */
export async function loadAllViewPartials() {
  const placeholders = Array.from(document.querySelectorAll('[data-view]'))
    .filter(el => {
      const val = el.getAttribute('data-view') || '';
      return val.endsWith('.html');
    });

  if (placeholders.length === 0) return;

  const overlay = showLoaderOverlay();

  try {
    const htmlList = await Promise.all(
      placeholders.map(async (el) => {
        const viewPath = el.getAttribute('data-view');
        const res = await fetch(viewPath, { cache: 'no-cache' });
        if (!res.ok) {
          throw new Error(`Không thể nạp ${viewPath} (HTTP ${res.status})`);
        }
        return await res.text();
      })
    );

    placeholders.forEach((el, idx) => {
      el.outerHTML = htmlList[idx];
    });

    overlay.style.opacity = '0';
    setTimeout(() => overlay.remove(), 220);
  } catch (err) {
    console.error('View loader failed:', err);
    showLoaderError(overlay, err?.message, () => window.location.reload());
    throw err;
  }
}
