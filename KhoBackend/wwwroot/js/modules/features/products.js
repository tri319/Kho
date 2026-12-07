import { API_BASE, state } from '../core/state.js';
import { api } from '../core/api.js';
import { formatCurrency, getProductImageUrl, downloadCsvFile, debounce, escapeHtml } from '../core/utils.js';
import { showToast, openModal, closeModal, syncDrawerBadges, switchView, renderPaginationBar } from '../core/ui.js';
import { mountCopilotBar } from '../core/ai_copilot.js?v=20261203_v27';
import { loadDashboard } from './dashboard.js?v=20261203_v27';
import { runInlineProductAiAdvisor, setAdvisorTaskType } from './chat.js?v=20261203_v27';

let currentFilteredProducts = [];
let currentFilterSummary = 'Tất cả sản phẩm';
let categoriesCopilotMounted = false;
let productPageState = {
  page: 1,
  pageSize: 12,
  totalCount: 0,
  totalPages: 1,
  hasPreviousPage: false,
  hasNextPage: false,
  summary: null
};
let unfilteredProductCount = null;
let productDropdownPopulated = false;

function readProductFilterParams(page) {
  const q = (document.getElementById('search-product')?.value || '').trim();
  const cat = document.getElementById('filter-product-cat')?.value || 'ALL';
  const shelf = document.getElementById('filter-product-shelf')?.value || 'ALL';
  const customDaysRaw = document.getElementById('filter-custom-days')?.value ?? '';
  const dateField = document.getElementById('filter-date-field')?.value || 'expiry';
  const dateFromStr = document.getElementById('filter-date-from')?.value || '';
  const dateToStr = document.getElementById('filter-date-to')?.value || '';
  const sortBy = document.getElementById('filter-product-sort')?.value || 'default';

  const customDays = customDaysRaw !== '' ? Math.max(0, parseInt(customDaysRaw, 10)) : null;
  const hasCustomDays = customDays !== null && !Number.isNaN(customDays);

  let stockStatus = 'all';
  if (shelf === 'EXPIRED') stockStatus = 'expired';
  else if (shelf === 'EXPIRING') stockStatus = 'expiring';
  else if (shelf === 'OLD_STOCK') stockStatus = 'old_stock';
  else if (shelf === 'LOW_STOCK') stockStatus = 'low_stock';
  else if (shelf === 'OUT_OF_STOCK') stockStatus = 'out_of_stock';

  const params = new URLSearchParams({
    page: String(Math.max(1, page || 1)),
    pageSize: String(productPageState.pageSize || 12),
    stockStatus,
    sortBy
  });

  if (q) params.set('search', q);
  if (cat !== 'ALL') params.set('categoryId', String(cat));
  if (shelf === 'EXPIRING') params.set('expiryWithinDays', String(hasCustomDays ? customDays : 30));
  if (shelf === 'OLD_STOCK') params.set('stockAgeOverDays', String(hasCustomDays ? customDays : 90));
  if (dateField === 'expiry') {
    if (dateFromStr) params.set('expiryFrom', `${dateFromStr}T00:00:00`);
    if (dateToStr) params.set('expiryTo', `${dateToStr}T23:59:59`);
  } else {
    if (dateFromStr) params.set('createdFrom', `${dateFromStr}T00:00:00`);
    if (dateToStr) params.set('createdTo', `${dateToStr}T23:59:59`);
  }

  const summaryParts = [];
  if (q) summaryParts.push(`Từ khóa "${q}"`);
  if (cat !== 'ALL') {
    const catObj = (state.categories || []).find(c => String(c.id) === String(cat));
    if (catObj) summaryParts.push(`Danh mục ${catObj.name}`);
  }
  if (shelf === 'EXPIRING') {
    summaryParts.push(`Sắp hết hạn ≤ ${hasCustomDays ? customDays : 30} ngày`);
  } else if (shelf === 'OLD_STOCK') {
    summaryParts.push(`Tồn kho lâu > ${hasCustomDays ? customDays : 90} ngày`);
  } else if (shelf !== 'ALL') {
    const shelfSelect = document.getElementById('filter-product-shelf');
    const selectedText = shelfSelect?.options[shelfSelect.selectedIndex]?.text || shelf;
    summaryParts.push(selectedText);
  }
  if (dateFromStr || dateToStr) {
    const fieldLabel = dateField === 'expiry' ? 'HSD' : 'Ngày nhập';
    summaryParts.push(`${fieldLabel}: ${dateFromStr || '...'} → ${dateToStr || '...'}`);
  }

  const hasActiveFilters = Boolean(q || cat !== 'ALL' || shelf !== 'ALL' || dateFromStr || dateToStr);

  return {
    queryString: params.toString(),
    filterSummary: summaryParts.length ? summaryParts.join(' • ') : 'Tất cả sản phẩm',
    hasActiveFilters
  };
}

async function resolveProductById(id) {
  const cached = currentFilteredProducts.find(p => p.id === id) || (state.products || []).find(p => p.id === id);
  if (cached) return cached;
  try {
    return await api(`/api/Products/${id}`);
  } catch {
    return null;
  }
}

export async function loadProducts(force = false, pageOverride = null) {
  const targetPage = pageOverride != null ? pageOverride : productPageState.page;
  if (pageOverride != null) productPageState.page = pageOverride;

  if (!force && pageOverride == null && currentFilteredProducts.length > 0 && productPageState.totalCount > 0) {
    renderProductsList(currentFilteredProducts);
    renderProductsPagination();
    return;
  }

  const { queryString, filterSummary, hasActiveFilters } = readProductFilterParams(targetPage);
  currentFilterSummary = filterSummary;

  try {
    const res = await api(`/api/Products/paged?${queryString}`);
    const items = Array.isArray(res?.items) ? res.items : [];
    currentFilteredProducts = items;
    state.products = items;

    productPageState = {
      ...productPageState,
      page: res.page || targetPage,
      pageSize: res.pageSize || productPageState.pageSize,
      totalCount: res.totalCount ?? items.length,
      totalPages: res.totalPages || 1,
      hasPreviousPage: Boolean(res.hasPreviousPage),
      hasNextPage: Boolean(res.hasNextPage),
      summary: res.summary || null
    };

    if (!hasActiveFilters) {
      unfilteredProductCount = productPageState.totalCount;
    }

    const sidebarCount = unfilteredProductCount ?? productPageState.totalCount;
    const sidebarCountEl = document.getElementById('sidebar-products-count');
    if (sidebarCountEl) sidebarCountEl.textContent = sidebarCount;
    syncDrawerBadges();

    if (!productDropdownPopulated || force) {
      populateProductFilterDropdown();
      productDropdownPopulated = true;
    }

    const totalUnits = res.summary?.totalStockUnits ?? items.reduce((sum, p) => sum + (p.stockQuantity || 0), 0);
    const totalValue = res.summary?.totalStockValue ?? items.reduce((sum, p) => sum + ((p.costPrice || 0) * (p.stockQuantity || 0)), 0);

    const countEl = document.getElementById('summary-matched-count');
    const unitsEl = document.getElementById('summary-total-units');
    const valEl = document.getElementById('summary-total-value');
    const aiRunLabelEl = document.getElementById('btn-uf-run-ai-label');

    if (countEl) countEl.textContent = productPageState.totalCount;
    if (unitsEl) unitsEl.textContent = new Intl.NumberFormat('vi-VN').format(totalUnits);
    if (valEl) valEl.textContent = formatCurrency(totalValue);
    if (aiRunLabelEl) {
      aiRunLabelEl.textContent = `✨ AI Phân tích (${productPageState.totalCount} SP)`;
    }

    renderProductsList(items);
    renderProductsPagination();
  } catch (err) {
    showToast(`Lỗi tải danh sách sản phẩm: ${err.message}`, 'error');
  }
}

function renderProductsPagination() {
  renderPaginationBar(
    'products-pagination',
    productPageState,
    (nextPage) => loadProducts(true, nextPage),
    (nextSize) => {
      productPageState.pageSize = nextSize;
      loadProducts(true, 1);
    },
    { pageSizeOptions: [12, 24, 48], unitLabel: 'sản phẩm' }
  );
}

export function renderProductsList(products) {
  const container = document.getElementById('products-grid-container');
  if (!container) return;
  if (!products.length) {
    container.innerHTML = `<div style="grid-column: 1/-1; padding: 48px; text-align: center; color: var(--text-muted); background: white; border-radius: 16px;">Không tìm thấy sản phẩm nào.</div>`;
    return;
  }

  const catMap = {};
  state.categories.forEach(c => { catMap[c.id] = c.name; });

  container.innerHTML = products.map(p => {
    const isLow = p.stockQuantity <= p.minStockLevel;
    const catName = catMap[p.categoryId] || 'Danh mục khác';
    const imgUrl = getProductImageUrl(p.imageUrl);

    return `
      <div class="product-item-card">
        <div class="product-img-wrapper">
          <img src="${escapeHtml(imgUrl)}" alt="${escapeHtml(p.name)}" class="product-img" onerror="this.src='/uploads/products/p1.jpg'">
          <span class="product-sku-badge">${escapeHtml(p.sku)}</span>
          <div class="product-stock-badge">
            ${isLow
              ? `<span class="badge badge-danger"><span class="status-dot-sm"></span> Tồn: ${p.stockQuantity}</span>`
              : `<span class="badge badge-success"><span class="status-dot-sm"></span> Tồn: ${p.stockQuantity}</span>`}
          </div>
        </div>
        <div class="product-body">
          <div class="product-cat-name">${escapeHtml(catName)}</div>
          <h4 class="product-name-title" title="${escapeHtml(p.name)}">${escapeHtml(p.name)}</h4>
          <div class="product-shelf-slot">
            ${getProductExpiryOrAgeBadge(p)}
          </div>
          <div class="product-footer-row">
            <span class="product-price-tag">${formatCurrency(p.price)}</span>
            <div class="product-action-btns">
              <button type="button" class="icon-btn" onclick="openPrintBarcodeModal(${p.id})" title="In tem mã vạch Barcode" aria-label="In tem mã vạch">
                <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-linecap="round" stroke-linejoin="round"><path d="M3 5v14"/><path d="M8 5v14"/><path d="M12 5v14"/><path d="M17 5v14"/><path d="M21 5v14"/></svg>
              </button>
              <button type="button" class="icon-btn" onclick="openEditProductModal(${p.id})" title="Chỉnh sửa sản phẩm" aria-label="Chỉnh sửa sản phẩm">
                <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-linecap="round" stroke-linejoin="round"><path d="M12 20h9"/><path d="M16.5 3.5a2.12 2.12 0 0 1 3 3L7 19l-4 1 1-4Z"/></svg>
              </button>
              <button type="button" class="icon-btn danger" onclick="deleteProduct(${p.id})" title="Xóa sản phẩm" aria-label="Xóa sản phẩm">
                <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-linecap="round" stroke-linejoin="round"><path d="M3 6h18"/><path d="M19 6v14a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6"/><path d="M8 6V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2"/></svg>
              </button>
            </div>
          </div>
        </div>
      </div>
    `;
  }).join('');
}

function getProductExpiryOrAgeBadge(p) {
  if (p.expiryDate) {
    const today = new Date();
    today.setHours(0, 0, 0, 0);
    const exp = new Date(p.expiryDate);
    exp.setHours(0, 0, 0, 0);
    const diffDays = Math.round((exp - today) / (1000 * 60 * 60 * 24));

    if (diffDays < 0) {
      return `<span class="badge badge-danger" style="font-weight:700;"><i class="fa-solid fa-ban"></i> ĐÃ HẾT HẠN (${Math.abs(diffDays)} ngày trước)</span>`;
    } else if (diffDays <= 30) {
      return `<span class="badge badge-warning" style="font-weight:700;"><i class="fa-solid fa-clock"></i> Sắp hết hạn (Còn ${diffDays} ngày)</span>`;
    } else {
      return `<span class="badge badge-success"><i class="fa-solid fa-calendar-check"></i> HSD: ${exp.toLocaleDateString('vi-VN')} (Còn ${diffDays} ngày)</span>`;
    }
  } else {
    const start = p.createdAt ? new Date(p.createdAt) : new Date();
    const now = new Date();
    const daysInStock = Math.max(0, Math.floor((now - start) / (1000 * 60 * 60 * 24)));

    if (daysInStock > 180) {
      return `<span class="badge badge-danger" title="Hàng tồn đọng rất lâu (>6 tháng)"><i class="fa-solid fa-hourglass-end"></i> Đã tồn kho: ${daysInStock} ngày (Ứ đọng)</span>`;
    } else if (daysInStock > 90) {
      return `<span class="badge badge-warning" title="Hàng lưu kho trên 3 tháng"><i class="fa-solid fa-hourglass-half"></i> Đã tồn kho: ${daysInStock} ngày (Lâu)</span>`;
    } else if (daysInStock > 30) {
      return `<span class="badge badge-secondary" title="Thời gian lưu kho"><i class="fa-solid fa-warehouse"></i> Đã tồn kho: ${daysInStock} ngày</span>`;
    } else {
      return `<span class="badge badge-info" title="Hàng mới nhập trong tháng"><i class="fa-solid fa-sparkles"></i> Mới nhập (${daysInStock} ngày)</span>`;
    }
  }
}

export function toggleProductExpiryFields() {
  const hasExpiry = document.getElementById('prod-has-expiry').checked;
  const fields = document.getElementById('prod-expiry-fields');
  const hint = document.getElementById('expiry-type-hint');

  if (fields) fields.style.display = hasExpiry ? 'grid' : 'none';
  if (hint) {
    hint.textContent = hasExpiry
      ? '(Theo dõi HSD & Cảnh báo hết hạn)'
      : '(Mặc định: Tự động tính thời gian lưu kho)';
  }
}

export async function handleProductImageUpload(event) {
  const file = event.target.files && event.target.files[0];
  if (!file) return;

  const statusEl = document.getElementById('upload-status-indicator');
  const previewBox = document.getElementById('image-preview-box');
  const previewImg = document.getElementById('image-preview-img');
  const placeholder = document.getElementById('image-upload-placeholder');
  const hiddenInput = document.getElementById('prod-image');

  try {
    if (statusEl) statusEl.style.display = 'block';

    const formData = new FormData();
    formData.append('file', file);

    const headers = {};
    if (state.token) {
      headers['Authorization'] = `Bearer ${state.token}`;
    }

    const res = await fetch(`${API_BASE}/api/Upload`, {
      method: 'POST',
      headers,
      credentials: 'same-origin',
      body: formData
    });

    if (!res.ok) {
      const err = await res.json().catch(() => ({}));
      throw new Error(err.message || 'Lỗi khi tải ảnh lên máy chủ');
    }

    const data = await res.json();
    hiddenInput.value = data.url;
    previewImg.src = data.url;
    previewBox.style.display = 'block';
    placeholder.style.display = 'none';

    showToast('Tải ảnh lên máy chủ thành công!', 'success');
  } catch (err) {
    showToast(err.message || 'Không thể tải ảnh lên', 'error');
  } finally {
    if (statusEl) statusEl.style.display = 'none';
    event.target.value = '';
  }
}

export function removeProductImage() {
  const hiddenInput = document.getElementById('prod-image');
  const fileInput = document.getElementById('prod-image-file');
  const previewBox = document.getElementById('image-preview-box');
  const previewImg = document.getElementById('image-preview-img');
  const placeholder = document.getElementById('image-upload-placeholder');

  if (hiddenInput) hiddenInput.value = '';
  if (fileInput) fileInput.value = '';
  if (previewImg) previewImg.src = '';
  if (previewBox) previewBox.style.display = 'none';
  if (placeholder) placeholder.style.display = 'flex';
}

function setProductImagePreview(url) {
  const hiddenInput = document.getElementById('prod-image');
  const previewBox = document.getElementById('image-preview-box');
  const previewImg = document.getElementById('image-preview-img');
  const placeholder = document.getElementById('image-upload-placeholder');

  if (url) {
    hiddenInput.value = url;
    previewImg.src = getProductImageUrl(url);
    previewBox.style.display = 'block';
    placeholder.style.display = 'none';
  } else {
    removeProductImage();
  }
}

function populateProductFilterDropdown() {
  const select = document.getElementById('filter-product-cat');
  if (!select) return;
  const currentVal = select.value;
  const countLabel = unfilteredProductCount != null ? ` (${unfilteredProductCount})` : '';
  select.innerHTML = `<option value="ALL">Tất cả danh mục${countLabel}</option>` +
    state.categories.map(c => `<option value="${c.id}">${escapeHtml(c.name)}</option>`).join('');
  select.value = currentVal || 'ALL';
}

export function openAddProductModal() {
  document.getElementById('modal-product-title').textContent = 'Thêm Sản Phẩm Mới';
  document.getElementById('form-product').reset();
  document.getElementById('prod-id').value = '';
  document.getElementById('prod-cost-price').value = '';
  const unitEl = document.getElementById('prod-unit');
  if (unitEl) unitEl.value = '';
  const descEl = document.getElementById('prod-desc-note');
  if (descEl) descEl.value = '';
  document.getElementById('prod-has-expiry').checked = false;
  toggleProductExpiryFields();
  document.getElementById('prod-expiry-date').value = '';
  document.getElementById('prod-mfg-date').value = '';
  setProductImagePreview('');

  const batchSec = document.getElementById('product-batches-section');
  if (batchSec) batchSec.style.display = 'none';

  const catSelect = document.getElementById('prod-category');
  catSelect.innerHTML = state.categories.map(c => `<option value="${c.id}">${escapeHtml(c.name)}</option>`).join('');

  openModal('modal-product');
}

export async function openEditProductModal(id) {
  const prod = await resolveProductById(id);
  if (!prod) {
    showToast('Không tìm thấy thông tin sản phẩm.', 'error');
    return;
  }

  document.getElementById('modal-product-title').textContent = 'Chỉnh Sửa Sản Phẩm';
  document.getElementById('prod-id').value = prod.id;
  document.getElementById('prod-sku').value = prod.sku;
  document.getElementById('prod-name').value = prod.name;
  document.getElementById('prod-price').value = prod.price;
  document.getElementById('prod-cost-price').value = prod.costPrice != null ? prod.costPrice : '';
  document.getElementById('prod-min-stock').value = prod.minStockLevel;
  document.getElementById('prod-stock').value = prod.stockQuantity;

  const hasExp = !!prod.expiryDate;
  document.getElementById('prod-has-expiry').checked = hasExp;
  toggleProductExpiryFields();
  document.getElementById('prod-expiry-date').value = hasExp ? prod.expiryDate.split('T')[0] : '';
  document.getElementById('prod-mfg-date').value = prod.manufacturingDate ? prod.manufacturingDate.split('T')[0] : '';

  setProductImagePreview(prod.imageUrl || '');

  const catSelect = document.getElementById('prod-category');
  catSelect.innerHTML = state.categories.map(c => `<option value="${c.id}">${escapeHtml(c.name)}</option>`).join('');
  catSelect.value = prod.categoryId;

  loadAndRenderProductBatches(prod.id);

  openModal('modal-product');
}

async function loadAndRenderProductBatches(productId) {
  const sec = document.getElementById('product-batches-section');
  const tbody = document.getElementById('product-batches-tbody');
  const countEl = document.getElementById('product-batches-count');
  if (!sec || !tbody) return;

  sec.style.display = 'block';
  tbody.innerHTML = `<tr><td colspan="4" class="text-center" style="color: var(--text-muted); padding: 10px;">Đang tải danh sách lô...</td></tr>`;
  try {
    const batches = await api(`/api/Products/${productId}/batches`);
    const list = Array.isArray(batches) ? batches : [];
    if (countEl) countEl.textContent = `${list.length} lô`;
    if (!list.length) {
      tbody.innerHTML = `<tr><td colspan="4" class="text-center" style="color: var(--text-muted); padding: 10px;">Sản phẩm chưa phát sinh lô nhập (đang dùng tồn tổng).</td></tr>`;
      return;
    }

    let highlightedNextFefo = false;
    tbody.innerHTML = list.map(b => {
      const expText = b.expiryDate ? new Date(b.expiryDate).toLocaleDateString('vi-VN') : 'Không HSD';
      const isFefoNext = !highlightedNextFefo && b.quantity > 0;
      if (isFefoNext) highlightedNextFefo = true;
      const fefoBadge = isFefoNext ? ` <span class="badge badge-warning" style="font-size: 10px;">Xuất tiếp FEFO</span>` : '';
      return `
        <tr>
          <td><span class="mono-tag">${escapeHtml(b.batchNumber)}</span>${fefoBadge}</td>
          <td style="font-weight: 700; font-variant-numeric: tabular-nums;">${b.quantity} / ${b.initialQuantity}</td>
          <td>${escapeHtml(expText)}</td>
          <td style="font-variant-numeric: tabular-nums;">${formatCurrency(b.unitCost || 0)}</td>
        </tr>
      `;
    }).join('');
  } catch {
    tbody.innerHTML = `<tr><td colspan="4" class="text-center" style="color: var(--danger); padding: 10px;">Không tải được dữ liệu lô.</td></tr>`;
  }
}

export async function deleteProduct(id) {
  const prod = await resolveProductById(id);
  if (!confirm(`Bạn có chắc chắn muốn xóa sản phẩm "${prod ? prod.name : id}"?`)) return;

  try {
    await api(`/api/Products/${id}`, 'DELETE');
    showToast('Đã xóa sản phẩm thành công.', 'success');
    await loadProducts(true);
    if (state.currentView === 'dashboard') loadDashboard(true);
  } catch (err) {
    showToast(`Không thể xóa sản phẩm: ${err.message}`, 'error');
  }
}

function generateBarcodeSvg(text, width = 240, height = 55) {
  const CODE128_PATTERNS = [
    "212222","222122","222221","121223","121322","131222","122213","122312","132212","221213",
    "221312","231212","112232","122132","122231","113222","123122","123221","223211","221132",
    "221231","213212","223112","312131","311222","321122","321221","312212","322112","322211",
    "212123","212321","232121","111323","131123","131321","112313","132113","132311","211313",
    "231113","231311","112133","112331","132131","113123","113321","133121","313121","211331",
    "231131","213113","213311","213131","311123","311321","331121","312113","312311","332111",
    "314111","221411","431111","111224","111422","121124","121421","141122","141221","112214",
    "112412","122114","122411","142112","142211","241211","221114","413111","241112","134111",
    "111242","121142","121241","114212","124112","124211","411212","421112","421211","212141",
    "214121","412121","111143","111341","131141","114113","114311","411113","411311","113141",
    "114131","311141","411131","211412","211214","211232","2331112"
  ];

  const raw = String(text || '').trim();
  const codes = [104];
  let checkSum = 104;
  for (let i = 0; i < raw.length; i++) {
    const code = raw.charCodeAt(i) - 32;
    if (code >= 0 && code <= 95) {
      codes.push(code);
      checkSum += code * (i + 1);
    }
  }
  codes.push(checkSum % 103);
  codes.push(106);

  const patternStr = codes.map(c => CODE128_PATTERNS[c] || '').join('');
  let totalModules = 0;
  for (let i = 0; i < patternStr.length; i++) {
    totalModules += parseInt(patternStr[i], 10);
  }

  const quietZone = 10;
  const fullWidth = totalModules + quietZone * 2;
  let currentX = quietZone;
  const svgPaths = [];

  for (let i = 0; i < patternStr.length; i++) {
    const w = parseInt(patternStr[i], 10);
    if (i % 2 === 0) {
      svgPaths.push(`<rect x="${currentX}" y="0" width="${w}" height="${height}" fill="#111" />`);
    }
    currentX += w;
  }

  return `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ${fullWidth} ${height}" preserveAspectRatio="none" style="width: 100%; max-width: ${width}px; height: ${height}px; display: block; margin: 0 auto;">${svgPaths.join('')}</svg>`;
}

export async function openPrintBarcodeModal(productId) {
  const prod = await resolveProductById(productId);
  if (!prod) return;

  state.currentBarcodeProduct = prod;

  document.getElementById('barcode-modal-subtitle').textContent = `${prod.name} — Mã SKU: ${prod.sku}`;
  const barcodeSvg = generateBarcodeSvg(prod.sku, 240, 50);

  document.getElementById('barcode-single-preview').innerHTML = `
    <div style="font-size: 11px; text-transform: uppercase; font-weight: 800; color: #888; letter-spacing: 0.5px; margin-bottom: 4px;">KHO HÀNG PRO</div>
    <div style="font-weight: 700; font-size: 14px; color: var(--obsidian); margin-bottom: 2px; overflow: hidden; text-overflow: ellipsis; white-space: nowrap;">${escapeHtml(prod.name)}</div>
    <div style="font-size: 15px; font-weight: 800; color: var(--solar-gold-deep); margin-bottom: 8px;">${formatCurrency(prod.price)}</div>
    ${barcodeSvg}
    <div style="font-family: monospace; font-size: 13px; font-weight: 700; letter-spacing: 2px; margin-top: 4px; color: #222;">${escapeHtml(prod.sku)}</div>
  `;

  openModal('modal-barcode-print');
}

export function printBarcodeLabels() {
  const prod = state.currentBarcodeProduct;
  if (!prod) return;

  const copies = parseInt(document.getElementById('barcode-copies-select').value, 10) || 12;
  const barcodeSvg = generateBarcodeSvg(prod.sku, 220, 48);

  const stickersHtml = Array(copies).fill(0).map(() => `
    <div class="barcode-sticker-item" style="border: 1px dashed #A0A0A0; border-radius: 8px; padding: 10px; text-align: center; background: white; page-break-inside: avoid; display: flex; flex-direction: column; align-items: center; justify-content: center;">
      <div style="font-size: 9px; font-weight: 800; text-transform: uppercase; color: #666; letter-spacing: 0.5px;">KHO HÀNG PRO</div>
      <div style="font-weight: 700; font-size: 12px; color: #111; margin: 2px 0; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; max-width: 100%;">${escapeHtml(prod.name)}</div>
      <div style="font-size: 13px; font-weight: 800; color: #B45309; margin-bottom: 4px;">${formatCurrency(prod.price)}</div>
      ${barcodeSvg}
      <div style="font-family: monospace; font-size: 11px; font-weight: 700; letter-spacing: 1.5px; margin-top: 3px; color: #111;">${escapeHtml(prod.sku)}</div>
    </div>
  `).join('');

  const printArea = document.getElementById('print-barcode-area');
  printArea.innerHTML = `
    <div class="barcode-sheet-grid" style="display: grid; grid-template-columns: repeat(3, 1fr); gap: 14px; padding: 10px;">
      ${stickersHtml}
    </div>
  `;

  document.body.classList.add('printing-barcode');
  window.print();
  setTimeout(() => {
    document.body.classList.remove('printing-barcode');
  }, 1000);
}

export async function exportProductsCsvWeb() {
  try {
    const allProducts = await api('/api/Products');
    if (!allProducts || !allProducts.length) {
      showToast('Không có dữ liệu sản phẩm để xuất CSV!', 'warning');
      return;
    }
    const catMap = {};
    (state.categories || []).forEach(c => { catMap[c.id] = c.name; });
    const rows = [['ID', 'SKU', 'Tên sản phẩm', 'Danh mục', 'Giá vốn', 'Giá bán', 'Tồn kho', 'Định mức tối thiểu', 'Hạn sử dụng']];
    allProducts.forEach(p => {
      rows.push([
        p.id,
        p.sku,
        p.name,
        catMap[p.categoryId] || 'Khác',
        p.costPrice || 0,
        p.price || 0,
        p.stockQuantity || 0,
        p.minStockLevel || 0,
        p.expiryDate ? p.expiryDate.split('T')[0] : ''
      ]);
    });
    downloadCsvFile(`KhoXR_SanPham_${Date.now()}.csv`, rows);
    showToast(`Đã xuất ${allProducts.length} sản phẩm ra file CSV.`, 'success');
  } catch (err) {
    showToast(`Lỗi xuất CSV: ${err.message}`, 'error');
  }
}

export async function loadCategories(force = false) {
  if (!categoriesCopilotMounted && document.getElementById('categories-copilot-mount')) {
    categoriesCopilotMounted = true;
    mountCopilotBar('categories-copilot-mount', {
      module: 'categories',
      title: 'Phân tích Danh mục & Ngành hàng',
      placeholder: 'Hỏi AI về tối ưu vốn ngành hàng hoặc cơ cấu sản phẩm...',
      chips: [
        { id: 'portfolio_balance', label: '📊 Tối ưu cơ cấu vốn ngành hàng' },
        { id: 'misplaced_audit', label: '🔍 Rà soát SP lệch danh mục' },
        { id: 'pricing_tier', label: '🏷️ Chiến lược giá theo nhóm' }
      ],
      getContext: () => ({
        entityIds: (state.categories || []).map(c => c.id),
        filterSummary: `${(state.categories || []).length} danh mục`
      }),
      onQuickAction: (qa) => {
        if (qa.actionType === 'navigate_products') switchView('products');
        else if (qa.actionType === 'open_add_category') openAddCategoryModal();
      }
    });
  }
  if (state.categories && state.categories.length && !force) {
    renderCategoriesTable(state.categories);
    return;
  }
  try {
    state.categories = await api('/api/Categories');
    renderCategoriesTable(state.categories);
  } catch (err) {
    showToast(`Lỗi tải danh mục: ${err.message}`, 'error');
  }
}

function renderCategoriesTable(categories) {
  const tbody = document.getElementById('table-categories-body');
  if (!tbody) return;
  if (!categories.length) {
    tbody.innerHTML = `<tr><td colspan="5" class="text-center" style="padding: 32px; color: var(--text-muted);">Chưa có danh mục nào.</td></tr>`;
    return;
  }

  tbody.innerHTML = categories.map(c => `
    <tr>
      <td><span class="mono-tag">#${c.id}</span></td>
      <td style="font-weight: 600; color: var(--primary);">${escapeHtml(c.name)}</td>
      <td style="font-size: 13px; color: var(--text-muted);">${escapeHtml(c.description || '--')}</td>
      <td><span class="badge badge-secondary">${(state.products.filter(p => p.categoryId === c.id)).length} SP</span></td>
      <td>
        <div style="display: flex; gap: 6px;">
          <button type="button" class="icon-btn" onclick="openEditCategoryModal(${c.id})" title="Sửa"><i class="fa-solid fa-pen"></i></button>
          <button type="button" class="icon-btn danger" onclick="deleteCategory(${c.id})" title="Xóa"><i class="fa-solid fa-trash"></i></button>
        </div>
      </td>
    </tr>
  `).join('');
}

export function openAddCategoryModal() {
  document.getElementById('modal-category-title').textContent = 'Thêm Danh Mục Hàng Hóa';
  document.getElementById('form-category').reset();
  document.getElementById('cat-id').value = '';
  openModal('modal-category');
}

export function openEditCategoryModal(id) {
  const cat = state.categories.find(c => c.id === id);
  if (!cat) return;

  document.getElementById('modal-category-title').textContent = 'Chỉnh Sửa Danh Mục';
  document.getElementById('cat-id').value = cat.id;
  document.getElementById('cat-name').value = cat.name;
  document.getElementById('cat-desc').value = cat.description || '';
  openModal('modal-category');
}

export async function deleteCategory(id) {
  if (!confirm('Bạn có chắc chắn muốn xóa danh mục này?')) return;
  try {
    await api(`/api/Categories/${id}`, 'DELETE');
    showToast('Đã xóa danh mục thành công.', 'success');
    loadCategories(true);
  } catch (err) {
    showToast(`Không thể xóa danh mục: ${err.message}`, 'error');
  }
}

export function applyProductFilters() {
  return loadProducts(true, 1);
}

export function setupProductAndCategoryEvents() {
  document.getElementById('form-product')?.addEventListener('submit', async (e) => {
    e.preventDefault();
    const id = document.getElementById('prod-id').value;
    const hasExpiry = document.getElementById('prod-has-expiry').checked;
    const expDate = hasExpiry ? document.getElementById('prod-expiry-date').value : null;
    const mfgDate = hasExpiry ? document.getElementById('prod-mfg-date').value : null;
    const salePrice = parseFloat(document.getElementById('prod-price').value) || 0;
    const rawCost = document.getElementById('prod-cost-price').value;
    const costPrice = rawCost !== '' ? (parseFloat(rawCost) || 0) : Math.round(salePrice * 0.78);

    const data = {
      sku: document.getElementById('prod-sku').value.trim(),
      name: document.getElementById('prod-name').value.trim(),
      categoryId: parseInt(document.getElementById('prod-category').value, 10),
      price: salePrice,
      costPrice,
      minStockLevel: parseInt(document.getElementById('prod-min-stock').value, 10) || 0,
      stockQuantity: parseInt(document.getElementById('prod-stock').value, 10) || 0,
      imageUrl: document.getElementById('prod-image').value.trim() || null,
      expiryDate: expDate ? new Date(expDate).toISOString() : null,
      manufacturingDate: mfgDate ? new Date(mfgDate).toISOString() : null
    };

    try {
      if (id) {
        data.id = parseInt(id, 10);
        await api(`/api/Products/${id}`, 'PUT', data);
        showToast('Cập nhật sản phẩm thành công!', 'success');
      } else {
        await api('/api/Products', 'POST', data);
        showToast('Thêm sản phẩm mới thành công!', 'success');
      }
      closeModal('modal-product');
      loadProducts(true);
      if (state.currentView === 'dashboard') loadDashboard(true);
    } catch (err) {
      showToast(err.message, 'error');
    }
  });

  document.getElementById('form-category')?.addEventListener('submit', async (e) => {
    e.preventDefault();
    const id = document.getElementById('cat-id').value;
    const data = {
      name: document.getElementById('cat-name').value.trim(),
      description: document.getElementById('cat-desc').value.trim() || null
    };

    try {
      if (id) {
        data.id = parseInt(id, 10);
        await api(`/api/Categories/${id}`, 'PUT', data);
        showToast('Cập nhật danh mục thành công!', 'success');
      } else {
        await api('/api/Categories', 'POST', data);
        showToast('Thêm danh mục mới thành công!', 'success');
      }
      closeModal('modal-category');
      loadCategories(true);
    } catch (err) {
      showToast(err.message, 'error');
    }
  });

  function renderDynamicDayChips() {
    const shelf = document.getElementById('filter-product-shelf')?.value || 'ALL';
    const chipsWrap = document.getElementById('uf-dynamic-chips');
    const daysInput = document.getElementById('filter-custom-days');
    if (!chipsWrap) return;

    const presets = shelf === 'OLD_STOCK' ? [60, 90, 180] : [3, 7, 15, 30];
    const currentVal = daysInput?.value ? parseInt(daysInput.value, 10) : null;
    if (daysInput) {
      daysInput.placeholder = shelf === 'OLD_STOCK' ? '90' : '15';
    }

    chipsWrap.innerHTML = presets.map(d =>
      `<button type="button" class="uf-day-chip${currentVal === d ? ' active' : ''}" data-days="${d}">${d}d</button>`
    ).join('');

    chipsWrap.querySelectorAll('.uf-day-chip').forEach(chip => {
      chip.addEventListener('click', () => {
        const d = chip.getAttribute('data-days');
        const shelfEl = document.getElementById('filter-product-shelf');
        if (shelfEl && shelfEl.value !== 'EXPIRING' && shelfEl.value !== 'OLD_STOCK') {
          shelfEl.value = parseInt(d, 10) >= 60 ? 'OLD_STOCK' : 'EXPIRING';
        }
        if (daysInput) daysInput.value = d;
        renderDynamicDayChips();
        applyProductFilters();
      });
    });
  }

  document.getElementById('search-product')?.addEventListener('input', debounce(applyProductFilters, 300));
  document.getElementById('filter-product-cat')?.addEventListener('change', applyProductFilters);
  document.getElementById('filter-product-shelf')?.addEventListener('change', () => {
    renderDynamicDayChips();
    applyProductFilters();
  });
  document.getElementById('filter-custom-days')?.addEventListener('input', debounce(() => {
    const daysVal = document.getElementById('filter-custom-days')?.value ?? '';
    const shelfEl = document.getElementById('filter-product-shelf');
    if (daysVal !== '' && shelfEl && shelfEl.value !== 'EXPIRING' && shelfEl.value !== 'OLD_STOCK') {
      shelfEl.value = 'EXPIRING';
    }
    renderDynamicDayChips();
    applyProductFilters();
  }, 300));
  document.getElementById('filter-date-field')?.addEventListener('change', applyProductFilters);
  document.getElementById('filter-date-from')?.addEventListener('change', applyProductFilters);
  document.getElementById('filter-date-to')?.addEventListener('change', applyProductFilters);
  document.getElementById('filter-product-sort')?.addEventListener('change', applyProductFilters);

  renderDynamicDayChips();

  document.getElementById('btn-reset-product-filters')?.addEventListener('click', () => {
    ['search-product', 'filter-custom-days', 'filter-date-from', 'filter-date-to'].forEach(id => {
      const el = document.getElementById(id);
      if (el) el.value = '';
    });
    const catEl = document.getElementById('filter-product-cat');
    if (catEl) catEl.value = 'ALL';
    const shelfEl = document.getElementById('filter-product-shelf');
    if (shelfEl) shelfEl.value = 'ALL';
    const sortEl = document.getElementById('filter-product-sort');
    if (sortEl) sortEl.value = 'default';
    renderDynamicDayChips();
    applyProductFilters();
  });

  document.querySelectorAll('#uf-ai-task-chips .uf-task-chip').forEach(chip => {
    chip.addEventListener('click', () => {
      setAdvisorTaskType(chip.getAttribute('data-task'));
    });
    chip.addEventListener('dblclick', () => {
      setAdvisorTaskType(chip.getAttribute('data-task'));
      runInlineProductAiAdvisor(currentFilteredProducts, currentFilterSummary);
    });
  });

  document.getElementById('btn-uf-run-ai')?.addEventListener('click', () => {
    runInlineProductAiAdvisor(currentFilteredProducts, currentFilterSummary);
  });

  document.getElementById('btn-ai-autofill-product')?.addEventListener('click', async () => {
    const nameEl = document.getElementById('prod-name');
    const productName = (nameEl?.value || '').trim();
    if (!productName) {
      showToast('Vui lòng nhập Tên sản phẩm trước khi bấm AI Tự điền!', 'warning');
      nameEl?.focus();
      return;
    }

    const btn = document.getElementById('btn-ai-autofill-product');
    const catSelect = document.getElementById('prod-category');
    const currentCategoryName = catSelect?.options[catSelect.selectedIndex]?.text || null;
    const rawCost = parseFloat(document.getElementById('prod-cost-price')?.value || '');

    if (btn) {
      btn.disabled = true;
      btn.textContent = 'Đang gợi ý...';
    }

    try {
      const res = await api('/api/chat/autofill-product', 'POST', {
        productName,
        currentCategoryName,
        importPrice: Number.isFinite(rawCost) && rawCost > 0 ? rawCost : null
      });

      const skuEl = document.getElementById('prod-sku');
      if (skuEl && res.suggestedSku) skuEl.value = res.suggestedSku;

      if (catSelect && res.suggestedCategoryId) {
        catSelect.value = String(res.suggestedCategoryId);
      }

      const unitEl = document.getElementById('prod-unit');
      if (unitEl && res.suggestedUnit) unitEl.value = res.suggestedUnit;

      const priceEl = document.getElementById('prod-price');
      if (priceEl && res.suggestedPrice != null) priceEl.value = res.suggestedPrice;

      const descEl = document.getElementById('prod-desc-note');
      if (descEl && res.suggestedDescription) descEl.value = res.suggestedDescription;

      if (res.suggestedShelfLifeDays && res.suggestedShelfLifeDays > 0) {
        const hasExpEl = document.getElementById('prod-has-expiry');
        if (hasExpEl) {
          hasExpEl.checked = true;
          toggleProductExpiryFields();
          const mfg = new Date();
          const exp = new Date();
          exp.setDate(exp.getDate() + Number(res.suggestedShelfLifeDays));
          const toYmd = (d) => `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
          const mfgEl = document.getElementById('prod-mfg-date');
          const expEl = document.getElementById('prod-expiry-date');
          if (mfgEl) mfgEl.value = toYmd(mfg);
          if (expEl) expEl.value = toYmd(exp);
        }
      }

      showToast(`AI (${res.modelUsed || 'KhoXR'}) đã điền gợi ý sản phẩm!`, 'success');
    } catch (err) {
      showToast(`Lỗi AI Tự điền: ${err.message}`, 'error');
    } finally {
      if (btn) {
        btn.disabled = false;
        btn.textContent = '✨ AI Tự điền nhanh';
      }
    }
  });

  document.getElementById('btn-add-product')?.addEventListener('click', openAddProductModal);
  document.getElementById('btn-add-category')?.addEventListener('click', openAddCategoryModal);
  document.getElementById('btn-export-products-csv')?.addEventListener('click', exportProductsCsvWeb);

  const dropzone = document.getElementById('prod-dropzone');
  if (dropzone) {
    ['dragenter', 'dragover'].forEach(eventName => {
      dropzone.addEventListener(eventName, (e) => {
        e.preventDefault();
        e.stopPropagation();
        dropzone.classList.add('drag-over');
      });
    });
    ['dragleave', 'drop'].forEach(eventName => {
      dropzone.addEventListener(eventName, (e) => {
        e.preventDefault();
        e.stopPropagation();
        dropzone.classList.remove('drag-over');
      });
    });
    dropzone.addEventListener('drop', (e) => {
      const files = e.dataTransfer?.files;
      if (files && files.length > 0) {
        handleProductImageUpload({ target: { files } });
      }
    });
  }
}
