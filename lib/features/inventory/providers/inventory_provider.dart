import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import '../../../core/providers/paginated_list_state.dart';
import '../../../core/providers/repository_providers.dart';
import '../../../data/models/inventory_transaction_model.dart';
import '../../../data/models/inventory_voucher_model.dart';
import '../../../data/models/paged_result_model.dart';
import '../../dashboard/providers/dashboard_provider.dart';
import '../../products/providers/product_provider.dart';

final inventorySearchQueryProvider = NotifierProvider<InventorySearchQueryNotifier, String>(() {
  return InventorySearchQueryNotifier();
});

class InventorySearchQueryNotifier extends Notifier<String> {
  @override
  String build() => '';
  void updateQuery(String query) => state = query;
}

final inventoryListProvider = AsyncNotifierProvider<InventoryListNotifier, List<InventoryTransactionModel>>(() {
  return InventoryListNotifier();
});

class InventoryListNotifier extends AsyncNotifier<List<InventoryTransactionModel>> {
  @override
  Future<List<InventoryTransactionModel>> build() async {
    return _loadTransactions();
  }

  Future<List<InventoryTransactionModel>> _loadTransactions() async {
    final repo = ref.read(inventoryRepositoryProvider);
    return await repo.getAllTransactions();
  }

  Future<void> addTransaction(InventoryTransactionModel transaction) async {
    state = const AsyncValue.loading();
    try {
      final repo = ref.read(inventoryRepositoryProvider);
      await repo.insertTransaction(transaction);

      ref.invalidate(productListProvider);
      ref.invalidate(voucherListProvider);
      ref.invalidate(dashboardSummaryProvider);
      ref.invalidate(pagedVoucherListProvider);
      ref.invalidate(pagedProductListProvider);

      final transactions = await _loadTransactions();
      state = AsyncValue.data(transactions);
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

final voucherListProvider = AsyncNotifierProvider<VoucherListNotifier, List<InventoryVoucherModel>>(() {
  return VoucherListNotifier();
});

class VoucherListNotifier extends AsyncNotifier<List<InventoryVoucherModel>> {
  @override
  Future<List<InventoryVoucherModel>> build() async {
    return _loadVouchers();
  }

  Future<List<InventoryVoucherModel>> _loadVouchers() async {
    final repo = ref.read(inventoryRepositoryProvider);
    return await repo.getAllVouchers();
  }

  Future<InventoryVoucherModel> createVoucher(Map<String, dynamic> payload) async {
    final repo = ref.read(inventoryRepositoryProvider);
    final created = await repo.createVoucher(payload);

    ref.invalidate(productListProvider);
    ref.invalidate(inventoryListProvider);
    ref.invalidate(dashboardSummaryProvider);
    ref.invalidate(pagedVoucherListProvider);
    ref.invalidate(pagedProductListProvider);

    final vouchers = await _loadVouchers();
    state = AsyncValue.data(vouchers);
    return created;
  }

  void refresh() {
    state = const AsyncValue.loading();
    ref.invalidateSelf();
  }
}

final filteredInventoryProvider = Provider<AsyncValue<List<InventoryTransactionModel>>>((ref) {
  final state = ref.watch(inventoryListProvider);
  final query = ref.watch(inventorySearchQueryProvider).toLowerCase();

  return state.whenData((transactions) {
    if (query.isEmpty) return transactions;
    return transactions.where((tx) {
      return (tx.note?.toLowerCase().contains(query) ?? false) ||
          (tx.voucherNumber?.toLowerCase().contains(query) ?? false) ||
          (tx.partnerName?.toLowerCase().contains(query) ?? false) ||
          tx.type.toLowerCase().contains(query);
    }).toList();
  });
});

final filteredVouchersProvider = Provider<AsyncValue<List<InventoryVoucherModel>>>((ref) {
  final state = ref.watch(voucherListProvider);
  final query = ref.watch(inventorySearchQueryProvider).toLowerCase().trim();

  return state.whenData((vouchers) {
    if (query.isEmpty) return vouchers;
    return vouchers.where((v) {
      final itemsMatch = v.items.any(
        (it) =>
            (it.productName?.toLowerCase().contains(query) ?? false) ||
            (it.productSku?.toLowerCase().contains(query) ?? false),
      );
      return v.displayNumber.toLowerCase().contains(query) ||
          v.displayPartner.toLowerCase().contains(query) ||
          (v.warehouseName?.toLowerCase().contains(query) ?? false) ||
          (v.note?.toLowerCase().contains(query) ?? false) ||
          (v.warehouseKeeperName?.toLowerCase().contains(query) ?? false) ||
          (v.receiverName?.toLowerCase().contains(query) ?? false) ||
          v.type.toLowerCase().contains(query) ||
          itemsMatch;
    }).toList();
  });
});

class VoucherListFilter {
  final String search;
  final String type;
  final DateTimeRange? dateRange;

  const VoucherListFilter({
    this.search = '',
    this.type = 'ALL',
    this.dateRange,
  });
}

final pagedVoucherListProvider =
    AsyncNotifierProvider<PagedVoucherListNotifier, PaginatedListState<InventoryVoucherModel>>(
  () => PagedVoucherListNotifier(),
  retry: (_, _) => null,
);

class PagedVoucherListNotifier extends PaginatedNotifierBase<InventoryVoucherModel, VoucherListFilter> {
  @override
  VoucherListFilter createInitialFilter() => const VoucherListFilter();

  @override
  int? idOf(InventoryVoucherModel item) => item.id;

  @override
  Future<PagedResult<InventoryVoucherModel>> fetchPage(VoucherListFilter filter, int page, int pageSize) {
    return ref.read(inventoryRepositoryProvider).getVouchersPaged(
          page: page,
          pageSize: pageSize,
          search: filter.search,
          type: filter.type,
          fromDate: filter.dateRange?.start,
          toDate: filter.dateRange?.end,
        );
  }
}
