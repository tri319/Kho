import { debounce } from '../core/utils.js';
import { runInlineProductAiAdvisor, setAdvisorTaskType } from './chat.js?v=20261225_v35';
import { openFacebookPostModal, initFacebookConfigEvents } from './facebook_posts.js?v=20261225_v33';
import {
  getCurrentFilteredProducts,
  getCurrentFilterSummary,
  loadProducts,
  applyProductFilters,
  renderProductsList,
  exportProductsCsvWeb
} from './products/products_grid.js';
import {
  toggleProductExpiryFields,
  handleProductImageUpload,
  removeProductImage,
  openAddProductModal,
  openEditProductModal,
  deleteProduct,
  handleProductFormSubmit,
  handleProductAutoFillClick,
  openPrintBarcodeModal,
  printBarcodeLabels
} from './products/products_modal_autofill.js?v=20261225_v36';
import {
  loadCategories,
  filterCategoriesTable,
  openAddCategoryModal,
  openEditCategoryModal,
  deleteCategory,
  handleCategoryFormSubmit
} from './products/products_batches.js';

export {
  loadProducts,
  applyProductFilters,
  renderProductsList,
  exportProductsCsvWeb,
  toggleProductExpiryFields,
  handleProductImageUpload,
  removeProductImage,
  openAddProductModal,
  openEditProductModal,
  deleteProduct,
  openPrintBarcodeModal,
  printBarcodeLabels,
  loadCategories,
  openAddCategoryModal,
  openEditCategoryModal,
  deleteCategory
};

export function setupProductAndCategoryEvents() {
  document.getElementById('form-product')?.addEventListener('submit', handleProductFormSubmit);
  document.getElementById('form-category')?.addEventListener('submit', handleCategoryFormSubmit);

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
  document.getElementById('search-category')?.addEventListener('input', debounce(filterCategoriesTable, 200));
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
      runInlineProductAiAdvisor(getCurrentFilteredProducts(), getCurrentFilterSummary());
    });
  });

  document.getElementById('btn-uf-run-ai')?.addEventListener('click', () => {
    runInlineProductAiAdvisor(getCurrentFilteredProducts(), getCurrentFilterSummary());
  });

  document.getElementById('btn-ai-autofill-product')?.addEventListener('click', handleProductAutoFillClick);
  document.getElementById('btn-add-product')?.addEventListener('click', openAddProductModal);
  document.getElementById('btn-add-category')?.addEventListener('click', openAddCategoryModal);
  document.getElementById('btn-export-products-csv')?.addEventListener('click', exportProductsCsvWeb);
  document.getElementById('btn-products-open-fb-post')?.addEventListener('click', () => openFacebookPostModal(null));
  initFacebookConfigEvents();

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
