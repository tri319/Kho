import { API_BASE, state } from '../../core/state.js';
import { api } from '../../core/api.js';
import { formatCurrency, getProductImageUrl, escapeHtml } from '../../core/utils.js';
import { showToast, openModal, closeModal } from '../../core/ui.js';
import { loadDashboard } from '../dashboard.js?v=20261203_v27';
import { generateBarcodeSvg } from './products_helpers.js';
import { loadProducts, resolveProductById } from './products_grid.js';
import { loadAndRenderProductBatches } from './products_batches.js';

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

export async function handleProductFormSubmit(e) {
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
}

export async function handleProductAutoFillClick() {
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
    if (catSelect && res.suggestedCategoryId) catSelect.value = String(res.suggestedCategoryId);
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
