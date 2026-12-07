import { state } from '../core/state.js';
import { debounce } from '../core/utils.js';
import { mountCopilotBar } from '../core/ai_copilot.js?v=20261203_v27';
import {
  getCurrentFilteredVouchers,
  getInventoryPageState,
  loadTransactions,
  renderTransactionsTable,
  viewVoucherDetail,
  printInventoryVoucher
} from './inventory/inventory_list.js';
import {
  openCreateTransactionModal,
  addTxItemRow,
  removeTxItemRow,
  onTxItemProductChange,
  recalculateTxTotal,
  onTxPartnerSelectChange,
  onTxTypeChange,
  openAiRestockDraftModal,
  handleCreateVoucherSubmit
} from './inventory/inventory_voucher_modal.js';

let inventoryCopilotMounted = false;

export {
  loadTransactions,
  renderTransactionsTable,
  viewVoucherDetail,
  printInventoryVoucher,
  openCreateTransactionModal,
  addTxItemRow,
  removeTxItemRow,
  onTxItemProductChange,
  recalculateTxTotal,
  onTxPartnerSelectChange,
  onTxTypeChange,
  openAiRestockDraftModal
};

export function setupInventoryEvents() {
  document.getElementById('form-transaction')?.addEventListener('submit', handleCreateVoucherSubmit);

  function applyVoucherFilters() {
    return loadTransactions(true, 1);
  }

  document.getElementById('search-transaction')?.addEventListener('input', debounce(applyVoucherFilters, 300));
  document.getElementById('inv-date-from')?.addEventListener('change', applyVoucherFilters);
  document.getElementById('inv-date-to')?.addEventListener('change', applyVoucherFilters);

  document.querySelectorAll('#filter-tx-type .btn').forEach(btn => {
    btn.addEventListener('click', () => {
      document.querySelectorAll('#filter-tx-type .btn').forEach(b => b.classList.remove('active'));
      btn.classList.add('active');
      applyVoucherFilters();
    });
  });

  document.getElementById('btn-add-transaction')?.addEventListener('click', openCreateTransactionModal);
  document.getElementById('btn-quick-new-transaction')?.addEventListener('click', openCreateTransactionModal);
  document.getElementById('btn-ai-restock-draft')?.addEventListener('click', openAiRestockDraftModal);

  if (!inventoryCopilotMounted && document.getElementById('inventory-copilot-mount')) {
    inventoryCopilotMounted = true;
    mountCopilotBar('inventory-copilot-mount', {
      module: 'inventory',
      title: 'Cố vấn Xuất - Nhập - Tồn',
      placeholder: 'Hỏi AI về dự báo hết hàng, lịch kiểm kê hoặc phiếu kho...',
      chips: [
        { id: 'restock_forecast', label: '📦 Dự báo đứt hàng & Gợi ý nhập' },
        { id: 'cycle_count_plan', label: '📋 Lịch kiểm kê ưu tiên' },
        { id: 'fefo_dispatch_check', label: '⏳ Nhắc xuất chuẩn FEFO' },
        { id: 'voucher_anomaly', label: '🔍 Soát phiếu bất thường' }
      ],
      getContext: () => {
        const df = document.getElementById('inv-date-from')?.value || null;
        const dt = document.getElementById('inv-date-to')?.value || null;
        const activeType = document.querySelector('#filter-tx-type .btn.active')?.getAttribute('data-type') || 'ALL';
        const current = getCurrentFilteredVouchers();
        const pageState = getInventoryPageState();
        const list = current.length ? current : (state.vouchers || []);
        const totalMatched = pageState.totalCount || list.length;
        return {
          entityIds: list.map(v => v.id),
          metricsBadgeText: `${totalMatched} phiếu • Trang ${pageState.page}/${pageState.totalPages}`,
          dateFrom: df ? `${df}T00:00:00` : null,
          dateTo: dt ? `${dt}T23:59:59` : null,
          filterSummary: `Loại: ${activeType}${(df || dt) ? ` • ${df || '...'} → ${dt || '...'}` : ''} (${totalMatched} phiếu)`
        };
      },
      onQuickAction: (qa) => {
        if (qa.actionType === 'create_restock_draft') {
          openAiRestockDraftModal();
        } else if (qa.actionType === 'filter_vouchers_in' || qa.actionType === 'filter_vouchers_out') {
          const targetType = qa.actionType === 'filter_vouchers_in' ? 'IN' : 'OUT';
          const btn = document.querySelector(`#filter-tx-type .btn[data-type="${targetType}"]`);
          btn?.click();
        }
      }
    });
  }
}
