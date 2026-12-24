import { state } from '../../core/state.js';
import { api } from '../../core/api.js';
import { formatCurrency, getProductImageUrl, downloadCsvFile, escapeHtml } from '../../core/utils.js';
import { showToast, syncDrawerBadges, renderPaginationBar } from '../../core/ui.js';
import { buildProductsPagedQuery, getProductExpiryOrAgeBadge } from './products_helpers.js';

let currentFilteredProducts = [];
let currentFilterSummary = 'Tất cả sản phẩm';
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

export function getCurrentFilteredProducts() {
  return currentFilteredProducts;
}

export function getCurrentFilterSummary() {
  return currentFilterSummary;
}

function readDomProductFilterParams(page) {
  const cat = document.getElementById('filter-product-cat')?.value || 'ALL';
  const catObj = cat !== 'ALL'
    ? (state.categories || []).find(c => String(c.id) === String(cat))
    : null;
  const shelfSelect = document.getElementById('filter-product-shelf');
  const shelf = shelfSelect?.value || 'ALL';
  const shelfLabel = shelfSelect?.options[shelfSelect.selectedIndex]?.text || shelf;

  return buildProductsPagedQuery({
    page,
    pageSize: productPageState.pageSize || 12,
    search: document.getElementById('search-product')?.value || '',
    categoryId: cat,
    categoryName: catObj?.name || '',
    shelf,
    shelfLabel,
    customDaysRaw: document.getElementById('filter-custom-days')?.value ?? '',
    dateField: document.getElementById('filter-date-field')?.value || 'expiry',
    dateFrom: document.getElementById('filter-date-from')?.value || '',
    dateTo: document.getElementById('filter-date-to')?.value || '',
    sortBy: document.getElementById('filter-product-sort')?.value || 'default'
  });
}

export async function resolveProductById(id) {
  const cached = currentFilteredProducts.find(p => p.id === id) || (state.products || []).find(p => p.id === id);
  if (cached) return cached;
  try {
    return await api(`/api/Products/${id}`);
  } catch {
    return null;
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

export async function loadProducts(force = false, pageOverride = null) {
  const role = String(state.user?.role || '').toLowerCase();
  const canManageFb = role === 'admin' || role === 'manager';
  const fbTopBtn = document.getElementById('btn-products-open-fb-post');
  if (fbTopBtn) fbTopBtn.style.display = canManageFb ? '' : 'none';

  const targetPage = pageOverride != null ? pageOverride : productPageState.page;
  if (pageOverride != null) productPageState.page = pageOverride;

  if (!force && pageOverride == null && currentFilteredProducts.length > 0 && productPageState.totalCount > 0) {
    renderProductsList(currentFilteredProducts);
    renderProductsPagination();
    return;
  }

  const { queryString, filterSummary, hasActiveFilters } = readDomProductFilterParams(targetPage);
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

export function applyProductFilters() {
  return loadProducts(true, 1);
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
  const role = String(state.user?.role || '').toLowerCase();
  const canManageFb = role === 'admin' || role === 'manager';

  container.innerHTML = products.map(p => {
    const isLow = p.stockQuantity <= p.minStockLevel;
    const catName = catMap[p.categoryId] || 'Danh mục khác';
    const imgUrl = getProductImageUrl(p.imageUrl);
    const fbBtnHtml = canManageFb
      ? `<button type="button" class="icon-btn fb-post-btn" onclick="openFacebookPostModal(${p.id})" title="AI Soạn &amp; Đăng Facebook" aria-label="AI Soạn &amp; Đăng Facebook"><i class="fa-brands fa-facebook-f"></i></button>`
      : '';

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
              ${fbBtnHtml}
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

export async function exportProductsCsvWeb() {
  try {
    const allProducts = [];
    for (let page = 1; page <= 100; page++) {
      const res = await api(`/api/Products/paged?page=${page}&pageSize=100`);
      const items = Array.isArray(res?.items) ? res.items : [];
      allProducts.push(...items);
      if (!res?.hasNextPage || items.length === 0) break;
    }
    if (!allProducts.length) {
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
