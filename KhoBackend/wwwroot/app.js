/**
 * KHO PRO - Enterprise Warehouse & Inventory Management System (ES Module Entrypoint)
 */
import { loadAllViewPartials } from './js/modules/core/view_loader.js?v=20261225_v33';
import { state } from './js/modules/core/state.js';
import { showToast, openModal, closeModal, toggleLeftDrawer, closeLeftDrawer, registerViewLoaders, switchView } from './js/modules/core/ui.js';
import { handleUnauthorized, updateUserUI, applyRoleVisibility, handleGoogleCredentialResponse, initGoogleSignInButton, setOnAuthenticatedHandler, setupAuthEvents } from './js/modules/features/auth.js?v=20261225_v35';
import { loadDashboard } from './js/modules/features/dashboard.js?v=20261225_v33';
import { loadReports, printReportSummary } from './js/modules/features/reports.js?v=20261225_v35';
import { loadProducts, loadCategories, toggleProductExpiryFields, handleProductImageUpload, removeProductImage, openEditProductModal, deleteProduct, openPrintBarcodeModal, printBarcodeLabels, openEditCategoryModal, deleteCategory, setupProductAndCategoryEvents } from './js/modules/features/products.js?v=20261225_v33';
import { loadTransactions, openCreateTransactionModal, addTxItemRow, removeTxItemRow, onTxItemProductChange, recalculateTxTotal, onTxPartnerSelectChange, onTxTypeChange, viewVoucherDetail, printInventoryVoucher, setupInventoryEvents } from './js/modules/features/inventory.js?v=20261225_v33';
import { loadOrders, openCreateOrderModal, onOrderCustomerChange, addOrderItemRow, removeOrderItemRow, onOrderItemProductChange, recalculateOrderTotal, viewOrderDetail, updateOrderPayment, submitNewOrderPayment, toggleOrderReturnForm, submitOrderReturn, addUpsellProductToOrder, setupOrderEvents } from './js/modules/features/orders.js?v=20261225_v33';
import { loadCustomers, loadSuppliers, openCustomerHistory, openEditCustomerModal, deleteCustomer, openEditSupplierModal, deleteSupplier, askCustomerCrmPitch, draftSupplierPurchaseOrder, setupPartnerEvents } from './js/modules/features/partners.js?v=20261225_v33';
import { loadUsers, toggleUserRole, deleteUserAccount, setupUserEvents } from './js/modules/features/users.js?v=20261225_v35';
import { openChatbotPanel, openAiConfigModal, setupChatbotEvents } from './js/modules/features/chat.js?v=20261225_v35';
import { openFacebookPostModal } from './js/modules/features/facebook_posts.js?v=20261225_v33';

if (window.Chart) {
  window.Chart.defaults.font.family = "'Be Vietnam Pro', -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, sans-serif";
}

registerViewLoaders({
  dashboard: () => loadDashboard(),
  reports: () => loadReports(),
  products: () => loadProducts(),
  inventory: () => loadTransactions(),
  orders: () => loadOrders(),
  customers: () => loadCustomers(),
  suppliers: () => loadSuppliers(),
  categories: () => loadCategories(),
  users: () => loadUsers()
});

async function initializeApp(force = false) {
  try {
    const statusEl = document.getElementById('server-status');
    if (statusEl) statusEl.innerHTML = `<span class="status-dot"></span><span>Hệ Thống Sẵn Sàng (API Online)</span>`;
    await Promise.all([loadCategories(force), loadSuppliers(force), loadCustomers(force), loadDashboard(force)]);
    switchView(state.currentView);
  } catch (err) {
    console.warn('Initial load warning:', err.message);
  }
}

setOnAuthenticatedHandler(() => initializeApp());

function setupNavigation() {
  document.querySelectorAll('.nav-link[data-view], .drawer-nav-item[data-view]').forEach(item => {
    item.addEventListener('click', (e) => {
      e.preventDefault();
      switchView(item.getAttribute('data-view'));
      closeLeftDrawer();
    });
  });

  document.getElementById('btn-toggle-left-drawer')?.addEventListener('click', toggleLeftDrawer);
  document.getElementById('btn-close-left-drawer')?.addEventListener('click', closeLeftDrawer);
  document.getElementById('left-drawer-backdrop')?.addEventListener('click', closeLeftDrawer);
  document.getElementById('sidebar-user-avatar')?.addEventListener('click', toggleLeftDrawer);
  document.getElementById('user-pill-trigger')?.addEventListener('click', toggleLeftDrawer);
  document.addEventListener('keydown', (e) => { if (e.key === 'Escape') closeLeftDrawer(); });

  document.getElementById('drawer-quick-order')?.addEventListener('click', () => { closeLeftDrawer(); openCreateOrderModal(); });
  document.getElementById('drawer-quick-tx')?.addEventListener('click', () => { closeLeftDrawer(); openCreateTransactionModal(); });
  document.getElementById('drawer-open-chatbot')?.addEventListener('click', () => { closeLeftDrawer(); openChatbotPanel(); });
  document.getElementById('drawer-open-ai-config')?.addEventListener('click', () => { closeLeftDrawer(); openAiConfigModal(); });
  document.getElementById('drawer-refresh-all')?.addEventListener('click', async () => {
    closeLeftDrawer();
    await initializeApp(true);
    showToast('Đã làm mới toàn bộ dữ liệu!', 'success');
  });

  const handleLogout = () => {
    if (confirm('Bạn có chắc chắn muốn đăng xuất?')) {
      closeLeftDrawer();
      handleUnauthorized();
      showToast('Đã đăng xuất khỏi hệ thống.', 'info');
    }
  };
  document.getElementById('btn-sidebar-logout')?.addEventListener('click', handleLogout);
  document.getElementById('btn-drawer-logout')?.addEventListener('click', handleLogout);
}

// Explicit global bridge for inline HTML handlers and GIS callback
Object.assign(window, {
  closeModal, loadReports, printReportSummary, handleGoogleCredentialResponse,
  toggleProductExpiryFields, handleProductImageUpload, removeProductImage, openPrintBarcodeModal,
  openEditProductModal, deleteProduct, printBarcodeLabels, onTxTypeChange, onTxPartnerSelectChange,
  addTxItemRow, removeTxItemRow, onTxItemProductChange, recalculateTxTotal, viewVoucherDetail,
  printInventoryVoucher, onOrderCustomerChange, addOrderItemRow, removeOrderItemRow,
  onOrderItemProductChange, recalculateOrderTotal, viewOrderDetail, updateOrderPayment, submitNewOrderPayment, toggleOrderReturnForm, submitOrderReturn, addUpsellProductToOrder,
  openCustomerHistory, openEditCustomerModal, deleteCustomer, openEditSupplierModal,
  deleteSupplier, askCustomerCrmPitch, draftSupplierPurchaseOrder, openEditCategoryModal, deleteCategory, toggleUserRole, deleteUserAccount, openFacebookPostModal
});

async function bootstrapApplication() {
  if (document.readyState === 'loading') {
    await new Promise(resolve => document.addEventListener('DOMContentLoaded', resolve, { once: true }));
  }

  await loadAllViewPartials();

  setupNavigation();
  setupAuthEvents();
  applyRoleVisibility();
  initGoogleSignInButton();
  setupProductAndCategoryEvents();
  setupInventoryEvents();
  setupOrderEvents();
  setupPartnerEvents();
  setupUserEvents();
  setupChatbotEvents();

  if (!state.user) {
    openModal('modal-login');
  } else {
    updateUserUI();
    initializeApp();
  }
}

bootstrapApplication().catch(err => {
  console.error('KhoXR bootstrap error:', err);
});
