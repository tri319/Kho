import 'package:flutter_riverpod/flutter_riverpod.dart';
import '../../../core/providers/paginated_list_state.dart';
import '../../../core/providers/repository_providers.dart';
import '../../../data/models/order_model.dart';
import '../../../data/models/paged_result_model.dart';
import '../../dashboard/providers/dashboard_provider.dart';
import '../../products/providers/product_provider.dart';
import '../../customers/providers/customer_provider.dart';
import '../../inventory/providers/inventory_provider.dart';

final orderSearchQueryProvider = NotifierProvider<OrderSearchQueryNotifier, String>(() {
  return OrderSearchQueryNotifier();
});

class OrderSearchQueryNotifier extends Notifier<String> {
  @override
  String build() => '';
  void updateQuery(String query) => state = query;
}

final orderListProvider = AsyncNotifierProvider<OrderListNotifier, List<OrderModel>>(() {
  return OrderListNotifier();
});

class OrderListNotifier extends AsyncNotifier<List<OrderModel>> {
  @override
  Future<List<OrderModel>> build() async {
    return _loadOrders();
  }

  Future<List<OrderModel>> _loadOrders() async {
    final repo = ref.read(orderRepositoryProvider);
    return await repo.getAllOrders();
  }

  Future<int> createOrder(OrderModel order, List<OrderItemModel> items) async {
    state = const AsyncValue.loading();
    try {
      final repo = ref.read(orderRepositoryProvider);
      final newOrderId = await repo.insertOrder(order, items);
      
      // Làm mới sản phẩm, khách hàng, lịch sử kho và tổng quan tự động
      ref.invalidate(productListProvider);
      ref.invalidate(customerListProvider);
      ref.invalidate(inventoryListProvider);
      ref.invalidate(voucherListProvider);
      ref.invalidate(dashboardSummaryProvider);
      ref.invalidate(pagedOrderListProvider);
      ref.invalidate(pagedProductListProvider);
      ref.invalidate(pagedCustomerListProvider);
      ref.invalidate(pagedVoucherListProvider);

      final orders = await _loadOrders();
      state = AsyncValue.data(orders);
      return newOrderId;
    } catch (e, st) {
      state = AsyncValue.error(e, st);
      rethrow;
    }
  }

  Future<List<OrderPaymentModel>> getOrderPayments(int orderId) async {
    final repo = ref.read(orderRepositoryProvider);
    return await repo.getOrderPayments(orderId);
  }

  Future<OrderPaymentModel> addOrderPayment(
    int orderId, {
    required double amount,
    required String paymentMethod,
    String? referenceCode,
    String? note,
  }) async {
    final repo = ref.read(orderRepositoryProvider);
    final payment = await repo.addOrderPayment(
      orderId,
      amount: amount,
      paymentMethod: paymentMethod,
      referenceCode: referenceCode,
      note: note,
    );
    ref.invalidate(dashboardSummaryProvider);
    ref.invalidate(pagedOrderListProvider);
    ref.invalidate(customerListProvider);
    ref.invalidate(pagedCustomerListProvider);
    final orders = await _loadOrders();
    state = AsyncValue.data(orders);
    return payment;
  }

  Future<List<OrderReturnModel>> getOrderReturns(int orderId) async {
    final repo = ref.read(orderRepositoryProvider);
    return await repo.getOrderReturns(orderId);
  }

  Future<OrderReturnModel> createOrderReturn(
    int orderId, {
    required String reason,
    required List<Map<String, dynamic>> items,
  }) async {
    final repo = ref.read(orderRepositoryProvider);
    final created = await repo.createOrderReturn(orderId, reason: reason, items: items);
    ref.invalidate(productListProvider);
    ref.invalidate(customerListProvider);
    ref.invalidate(inventoryListProvider);
    ref.invalidate(voucherListProvider);
    ref.invalidate(dashboardSummaryProvider);
    ref.invalidate(pagedOrderListProvider);
    ref.invalidate(pagedProductListProvider);
    ref.invalidate(pagedCustomerListProvider);
    ref.invalidate(pagedVoucherListProvider);
    final orders = await _loadOrders();
    state = AsyncValue.data(orders);
    return created;
  }

  Future<OrderModel> updateOrderPayment(
    int orderId,
    double? paidAmount, {
    String? status,
    String? deliveryProofImageUrl,
    double? deliveryLatitude,
    double? deliveryLongitude,
    double? deliveryAccuracyMeters,
    String? deliveryAddressNote,
  }) async {
    try {
      final repo = ref.read(orderRepositoryProvider);
      final updated = await repo.updateOrderPayment(
        orderId,
        paidAmount,
        status: status,
        deliveryProofImageUrl: deliveryProofImageUrl,
        deliveryLatitude: deliveryLatitude,
        deliveryLongitude: deliveryLongitude,
        deliveryAccuracyMeters: deliveryAccuracyMeters,
        deliveryAddressNote: deliveryAddressNote,
      );
      ref.invalidate(dashboardSummaryProvider);
      ref.invalidate(pagedOrderListProvider);
      if (status != null) {
        ref.invalidate(productListProvider);
        ref.invalidate(customerListProvider);
        ref.invalidate(inventoryListProvider);
        ref.invalidate(voucherListProvider);
        ref.invalidate(pagedProductListProvider);
        ref.invalidate(pagedCustomerListProvider);
        ref.invalidate(pagedVoucherListProvider);
      }
      final orders = await _loadOrders();
      state = AsyncValue.data(orders);
      return updated;
    } catch (e) {
      rethrow;
    }
  }

  Future<void> deleteOrder(int orderId) async {
    state = const AsyncValue.loading();
    try {
      final repo = ref.read(orderRepositoryProvider);
      await repo.deleteOrder(orderId);

      // Làm mới tồn kho, doanh số khách hàng và tổng quan sau khi hủy đơn
      ref.invalidate(productListProvider);
      ref.invalidate(customerListProvider);
      ref.invalidate(inventoryListProvider);
      ref.invalidate(voucherListProvider);
      ref.invalidate(dashboardSummaryProvider);
      ref.invalidate(pagedOrderListProvider);
      ref.invalidate(pagedProductListProvider);
      ref.invalidate(pagedCustomerListProvider);
      ref.invalidate(pagedVoucherListProvider);

      final orders = await _loadOrders();
      state = AsyncValue.data(orders);
    } catch (e, st) {
      state = AsyncValue.error(e, st);
      rethrow;
    }
  }

  void refresh() {
    state = const AsyncValue.loading();
    ref.invalidateSelf();
  }
}

final filteredOrdersProvider = Provider<AsyncValue<List<OrderModel>>>((ref) {
  final state = ref.watch(orderListProvider);
  final query = ref.watch(orderSearchQueryProvider).toLowerCase();

  return state.whenData((orders) {
    if (query.isEmpty) return orders;
    return orders.where((order) {
      return order.status.toLowerCase().contains(query) ||
             (order.id.toString() == query);
    }).toList();
  });
});

class OrderListFilter {
  final String search;
  final String status;

  const OrderListFilter({
    this.search = '',
    this.status = 'ALL',
  });
}

final pagedOrderListProvider =
    AsyncNotifierProvider<PagedOrderListNotifier, PaginatedListState<OrderModel>>(
  () => PagedOrderListNotifier(),
  retry: (_, _) => null,
);

class PagedOrderListNotifier extends PaginatedNotifierBase<OrderModel, OrderListFilter> {
  @override
  OrderListFilter createInitialFilter() => const OrderListFilter();

  @override
  int? idOf(OrderModel item) => item.id;

  @override
  Future<PagedResult<OrderModel>> fetchPage(OrderListFilter filter, int page, int pageSize) {
    return ref.read(orderRepositoryProvider).getOrdersPaged(
          page: page,
          pageSize: pageSize,
          search: filter.search,
          status: filter.status,
        );
  }

  Future<void> deleteOrderAndReload(int orderId) async {
    await ref.read(orderListProvider.notifier).deleteOrder(orderId);
    await refreshList();
  }
}
