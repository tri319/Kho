import 'package:flutter_riverpod/flutter_riverpod.dart';
import '../../../core/providers/paginated_list_state.dart';
import '../../../core/providers/repository_providers.dart';
import '../../../data/models/paged_result_model.dart';
import '../../../data/models/supplier_model.dart';
import '../../../data/repositories/supplier_repository.dart';

// Notifier cho việc tìm kiếm Nhà cung cấp
class SupplierSearchQueryNotifier extends Notifier<String> {
  @override
  String build() => '';

  void updateQuery(String query) {
    state = query;
  }
}

final supplierSearchQueryProvider = NotifierProvider<SupplierSearchQueryNotifier, String>(() {
  return SupplierSearchQueryNotifier();
});

// Provider quản lý danh sách Nhà cung cấp (Lấy từ API)
final supplierListProvider = AsyncNotifierProvider<SupplierListNotifier, List<SupplierModel>>(() {
  return SupplierListNotifier();
});

class SupplierListNotifier extends AsyncNotifier<List<SupplierModel>> {
  @override
  Future<List<SupplierModel>> build() async {
    return _loadSuppliers();
  }
  
  SupplierRepository get _repository => ref.read(supplierRepositoryProvider);

  Future<List<SupplierModel>> _loadSuppliers() async {
    return await _repository.getAllSuppliers();
  }

  Future<void> addSupplier(SupplierModel supplier) async {
    state = const AsyncValue.loading();
    try {
      await _repository.insert(supplier);
      ref.invalidate(pagedSupplierListProvider);
      final suppliers = await _loadSuppliers();
      state = AsyncValue.data(suppliers);
    } catch (e, st) {
      state = AsyncValue.error(e, st);
      rethrow;
    }
  }
  
  Future<void> updateSupplier(SupplierModel supplier) async {
    state = const AsyncValue.loading();
    try {
      await _repository.update(supplier);
      ref.invalidate(pagedSupplierListProvider);
      final suppliers = await _loadSuppliers();
      state = AsyncValue.data(suppliers);
    } catch (e, st) {
      state = AsyncValue.error(e, st);
      rethrow;
    }
  }

  Future<void> deleteSupplier(int id) async {
    state = const AsyncValue.loading();
    try {
      await _repository.delete(id);
      ref.invalidate(pagedSupplierListProvider);
      final suppliers = await _loadSuppliers();
      state = AsyncValue.data(suppliers);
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

// Provider kết hợp giữa danh sách và tìm kiếm
final filteredSuppliersProvider = Provider<AsyncValue<List<SupplierModel>>>((ref) {
  final suppliersState = ref.watch(supplierListProvider);
  final searchQuery = ref.watch(supplierSearchQueryProvider).toLowerCase();

  return suppliersState.whenData((suppliers) {
    if (searchQuery.isEmpty) {
      return suppliers;
    }
    return suppliers.where((supplier) {
      return supplier.name.toLowerCase().contains(searchQuery) ||
             supplier.phone.contains(searchQuery) ||
             (supplier.email?.toLowerCase().contains(searchQuery) ?? false);
    }).toList();
  });
});

class SupplierListFilter {
  final String search;

  const SupplierListFilter({this.search = ''});
}

final pagedSupplierListProvider =
    AsyncNotifierProvider<PagedSupplierListNotifier, PaginatedListState<SupplierModel>>(
  () => PagedSupplierListNotifier(),
  retry: (_, _) => null,
);

class PagedSupplierListNotifier extends PaginatedNotifierBase<SupplierModel, SupplierListFilter> {
  @override
  SupplierListFilter createInitialFilter() => const SupplierListFilter();

  @override
  int? idOf(SupplierModel item) => item.id;

  @override
  Future<PagedResult<SupplierModel>> fetchPage(SupplierListFilter filter, int page, int pageSize) {
    return ref.read(supplierRepositoryProvider).getSuppliersPaged(
          page: page,
          pageSize: pageSize,
          search: filter.search,
        );
  }
}
