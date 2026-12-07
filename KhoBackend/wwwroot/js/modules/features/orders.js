import { state } from '../core/state.js';
import { debounce } from '../core/utils.js';
import { mountCopilotBar } from '../core/ai_copilot.js?v=20261203_v27';
import {
  getCurrentFilteredOrders,
  getOrderPageState,
  loadOrders,
  renderOrdersTable,
  exportOrdersCsvWeb
} from './orders/orders_list.js';
import {
  openCreateOrderModal,
  onOrderCustomerChange,
  addOrderItemRow,
  removeOrderItemRow,
  onOrderItemProductChange,
  recalculateOrderTotal,
  refreshOrderUpsell,
  triggerOrderUpsellRefresh,
  addUpsellProductToOrder,
  handleCreateOrderSubmit
} from './orders/orders_create_modal.js';
import {
  viewOrderDetail,
  submitNewOrderPayment,
  updateOrderPayment
} from './orders/orders_detail_ledger.js';
import {
  toggleOrderReturnForm,
  submitOrderReturn
} from './orders/orders_returns.js';

let ordersCopilotMounted = false;

export {
  loadOrders,
  renderOrdersTable,
  exportOrdersCsvWeb,
  openCreateOrderModal,
  onOrderCustomerChange,
  addOrderItemRow,
  removeOrderItemRow,
  onOrderItemProductChange,
  recalculateOrderTotal,
  refreshOrderUpsell,
  triggerOrderUpsellRefresh,
  addUpsellProductToOrder,
  viewOrderDetail,
  submitNewOrderPayment,
  updateOrderPayment,
  toggleOrderReturnForm,
  submitOrderReturn
};

export function setupOrderEvents() {
  document.getElementById('form-create-order')?.addEventListener('submit', handleCreateOrderSubmit);

  function applyOrderFilters() {
    return loadOrders(true, 1);
  }

  document.getElementById('search-orders')?.addEventListener('input', debounce(applyOrderFilters, 300));
  document.getElementById('filter-order-status')?.addEventListener('change', applyOrderFilters);
  document.getElementById('filter-order-debt')?.addEventListener('change', applyOrderFilters);
  document.getElementById('ord-date-from')?.addEventListener('change', applyOrderFilters);
  document.getElementById('ord-date-to')?.addEventListener('change', applyOrderFilters);
  document.getElementById('btn-refresh-order-upsell')?.addEventListener('click', refreshOrderUpsell);

  document.getElementById('btn-create-order')?.addEventListener('click', openCreateOrderModal);
  document.getElementById('btn-quick-new-order')?.addEventListener('click', openCreateOrderModal);
  document.getElementById('btn-export-orders-csv')?.addEventListener('click', exportOrdersCsvWeb);

  if (!ordersCopilotMounted && document.getElementById('orders-copilot-mount')) {
    ordersCopilotMounted = true;
    mountCopilotBar('orders-copilot-mount', {
      module: 'orders',
      title: 'Cố vấn Đơn hàng & CSKH',
      placeholder: 'Hỏi AI về ưu tiên giao vận, soạn tin nhắn CSKH hoặc phân tích đơn hủy...',
      chips: [
        { id: 'fulfillment_priority', label: '🚚 Ưu tiên soạn & giao đơn' },
        { id: 'customer_message', label: '💬 Soạn tin nhắn CSKH' },
        { id: 'cancellation_insight', label: '📉 Phân tích đơn hủy/treo' },
        { id: 'promotion_bundle', label: '📈 Chiến lược tăng giá trị đơn' }
      ],
      getContext: () => {
        const status = document.getElementById('filter-order-status')?.value || 'ALL';
        const df = document.getElementById('ord-date-from')?.value || null;
        const dt = document.getElementById('ord-date-to')?.value || null;
        const current = getCurrentFilteredOrders();
        const pageState = getOrderPageState();
        const list = current.length ? current : (state.orders || []);
        const totalMatched = pageState.totalCount || list.length;
        return {
          entityIds: list.map(o => o.id),
          metricsBadgeText: `${totalMatched} đơn • Trang ${pageState.page}/${pageState.totalPages}`,
          dateFrom: df ? `${df}T00:00:00` : null,
          dateTo: dt ? `${dt}T23:59:59` : null,
          filterSummary: `Trạng thái: ${status}${(df || dt) ? ` • ${df || '...'} → ${dt || '...'}` : ''} (${totalMatched} đơn)`
        };
      },
      onQuickAction: (qa) => {
        if (qa.actionType === 'filter_pending_orders') {
          const sel = document.getElementById('filter-order-status');
          if (sel) {
            sel.value = 'PENDING';
            applyOrderFilters();
          }
        } else if (qa.actionType === 'filter_debt_orders') {
          const sel = document.getElementById('filter-order-debt');
          if (sel) {
            sel.value = 'DEBT';
            applyOrderFilters();
          }
        }
      }
    });
  }

  document.getElementById('order-pay-full')?.addEventListener('change', (e) => {
    const paidInput = document.getElementById('order-paid-amount');
    if (!paidInput) return;
    paidInput.readOnly = e.target.checked;
    if (e.target.checked) {
      recalculateOrderTotal();
    }
  });
}
