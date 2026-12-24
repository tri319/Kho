import { state } from '../../core/state.js';
import { api } from '../../core/api.js';
import { formatCurrency, escapeHtml } from '../../core/utils.js';
import { showToast, openModal, closeModal, switchView } from '../../core/ui.js';
import { mountCopilotBar } from '../../core/ai_copilot.js?v=20261225_v35';

let categoriesCopilotMounted = false;

export async function loadAndRenderProductBatches(productId) {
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

export function filterCategoriesTable() {
  const q = (document.getElementById('search-category')?.value || '').trim().toLowerCase();
  const list = Array.isArray(state.categories) ? state.categories : [];
  const filtered = q
    ? list.filter(c =>
        String(c.name || '').toLowerCase().includes(q) ||
        String(c.description || '').toLowerCase().includes(q))
    : list;
  renderCategoriesTable(filtered);
}

function renderCategoriesTable(categories) {
  const tbody = document.getElementById('table-categories-body');
  if (!tbody) return;
  if (!categories.length) {
    tbody.innerHTML = `<tr><td colspan="5" class="text-center" style="padding: 32px; color: var(--text-muted);">Chưa có danh mục nào.</td></tr>`;
    return;
  }

  const countMap = {};
  (state.overview?.categoryStockDistribution || []).forEach(x => {
    if (x && x.categoryId != null) countMap[x.categoryId] = x.productCount ?? 0;
  });

  tbody.innerHTML = categories.map(c => {
    const productCount = Object.prototype.hasOwnProperty.call(countMap, c.id)
      ? countMap[c.id]
      : (state.products || []).filter(p => p.categoryId === c.id).length;
    return `
    <tr>
      <td><span class="mono-tag">#${c.id}</span></td>
      <td style="font-weight: 600; color: var(--primary);">${escapeHtml(c.name)}</td>
      <td style="font-size: 13px; color: var(--text-muted);">${escapeHtml(c.description || '--')}</td>
      <td><span class="badge badge-secondary">${productCount} SP</span></td>
      <td>
        <div style="display: flex; gap: 6px;">
          <button type="button" class="icon-btn" onclick="openEditCategoryModal(${c.id})" title="Sửa"><i class="fa-solid fa-pen"></i></button>
          <button type="button" class="icon-btn danger" onclick="deleteCategory(${c.id})" title="Xóa"><i class="fa-solid fa-trash"></i></button>
        </div>
      </td>
    </tr>
  `;
  }).join('');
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

export async function handleCategoryFormSubmit(e) {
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
}
