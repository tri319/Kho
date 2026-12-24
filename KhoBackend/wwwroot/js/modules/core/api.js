import { API_BASE, state } from './state.js';

let onUnauthorizedCallback = null;
let refreshInFlightPromise = null;

export function setUnauthorizedHandler(fn) {
  onUnauthorizedCallback = fn;
}

export function createIdempotencyKey() {
  if (typeof crypto !== 'undefined' && typeof crypto.randomUUID === 'function') {
    return crypto.randomUUID();
  }
  return `kxr-${Date.now().toString(36)}-${Math.random().toString(36).slice(2, 12)}`;
}

function isAuthBypassEndpoint(endpoint) {
  const lower = String(endpoint || '').toLowerCase();
  return lower.endsWith('/auth/login') ||
    lower.endsWith('/auth/googlelogin') ||
    lower.endsWith('/auth/refresh') ||
    lower.endsWith('/auth/logout') ||
    lower.endsWith('/auth/register');
}

async function tryRefreshSession() {
  if (refreshInFlightPromise) {
    return refreshInFlightPromise;
  }

  refreshInFlightPromise = (async () => {
    try {
      const refreshRes = await fetch(`${API_BASE}/api/Auth/refresh`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        credentials: 'same-origin',
        body: '{}'
      });

      if (!refreshRes.ok) {
        return false;
      }

      const data = await refreshRes.json().catch(() => null);
      if (data && data.user) {
        state.user = data.user;
        localStorage.setItem('kho_user', JSON.stringify(data.user));
      }
      return true;
    } catch {
      return false;
    } finally {
      refreshInFlightPromise = null;
    }
  })();

  return refreshInFlightPromise;
}

export async function api(endpoint, method = 'GET', data = null, extraHeaders = null, _retriedAfterRefresh = false) {
  const headers = { 'Content-Type': 'application/json' };
  if (state.token) {
    headers['Authorization'] = `Bearer ${state.token}`;
  }
  if (extraHeaders && typeof extraHeaders === 'object') {
    Object.assign(headers, extraHeaders);
  }

  const options = { method, headers, credentials: 'same-origin' };
  if (data) {
    options.body = JSON.stringify(data);
  }

  try {
    const res = await fetch(`${API_BASE}${endpoint}`, options);

    if (res.status === 401) {
      if (!_retriedAfterRefresh && !isAuthBypassEndpoint(endpoint)) {
        const refreshed = await tryRefreshSession();
        if (refreshed) {
          return api(endpoint, method, data, extraHeaders, true);
        }
      }
      if (onUnauthorizedCallback) onUnauthorizedCallback();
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

export async function apiUpload(endpoint, formData, _retriedAfterRefresh = false) {
  const headers = {};
  if (state.token) {
    headers['Authorization'] = `Bearer ${state.token}`;
  }

  const res = await fetch(`${API_BASE}${endpoint}`, {
    method: 'POST',
    headers,
    credentials: 'same-origin',
    body: formData
  });

  if (res.status === 401) {
    if (!_retriedAfterRefresh) {
      const refreshed = await tryRefreshSession();
      if (refreshed) {
        return apiUpload(endpoint, formData, true);
      }
    }
    if (onUnauthorizedCallback) onUnauthorizedCallback();
    throw new Error('Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.');
  }

  const json = await res.json().catch(() => ({}));
  if (!res.ok) {
    throw new Error(json?.message || 'Lỗi khi tải ảnh lên máy chủ');
  }
  return json;
}
