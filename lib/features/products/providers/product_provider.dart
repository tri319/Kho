import 'package:flutter_riverpod/flutter_riverpod.dart';
import '../../../core/providers/paginated_list_state.dart';
import '../../../core/providers/repository_providers.dart';
import '../../../data/models/paged_result_model.dart';
import '../../../data/models/product_model.dart';
import '../../../data/repositories/product_repository.dart';
import '../../dashboard/providers/dashboard_provider.dart';

class ProductSearchQueryNotifier extends Notifier<String> {
  @override
  String build() => '';

  void updateQuery(String query) {
    state = query;
  }
}

final productSearchQueryProvider = NotifierProvider<ProductSearchQueryNotifier, String>(() {
  return ProductSearchQueryNotifier();
});

final filteredProductsProvider = Provider<AsyncValue<List<ProductModel>>>((ref) {
  final productsState = ref.watch(productListProvider);
  final searchQuery = ref.watch(productSearchQueryProvider).toLowerCase();

  return productsState.whenData((products) {
    if (searchQuery.isEmpty) {
      return products;
    }
    return products.where((product) {
      return product.name.toLowerCase().contains(searchQuery) ||
             product.sku.toLowerCase().contains(searchQuery);
    }).toList();
  });
});

final productListProvider = AsyncNotifierProvider<ProductListNotifier, List<ProductModel>>(() {
  return ProductListNotifier();
});

class ProductListNotifier extends AsyncNotifier<List<ProductModel>> {
  @override
  Future<List<ProductModel>> build() async {
    return _loadProducts();
  }
  
  ProductRepository get _repository => ref.read(productRepositoryProvider);

  Future<List<ProductModel>> _loadProducts() async {
    return _repository.getAllProducts();
  }

  Future<void> addProduct(ProductModel product) async {
    state = const AsyncValue.loading();
    try {
      await _repository.insert(product);
      ref.invalidate(dashboardSummaryProvider);
      ref.invalidate(pagedProductListProvider);
      final products = await _loadProducts();
      state = AsyncValue.data(products);
    } catch (e, st) {
      state = AsyncValue.error(e, st);
      rethrow;
    }
  }
  
  Future<void> updateProduct(ProductModel product) async {
    state = const AsyncValue.loading();
    try {
      await _repository.update(product);
      ref.invalidate(dashboardSummaryProvider);
      ref.invalidate(pagedProductListProvider);
      final products = await _loadProducts();
      state = AsyncValue.data(products);
    } catch (e, st) {
      state = AsyncValue.error(e, st);
      rethrow;
    }
  }

  Future<void> deleteProduct(int id) async {
    state = const AsyncValue.loading();
    try {
      await _repository.delete(id);
      ref.invalidate(dashboardSummaryProvider);
      ref.invalidate(pagedProductListProvider);
      final products = await _loadProducts();
      state = AsyncValue.data(products);
    } catch (e, st) {
      state = AsyncValue.error(e, st);
      rethrow;
    }
  }
}

class ProductListFilter {
  final String search;
  final String stockStatus; // 'all' | 'low_stock_all' | 'expiring' | 'old_stock'
  final int? expiryWithinDays;
  final int? stockAgeOverDays;
  final DateTime? expiryFrom;
  final DateTime? expiryTo;
  final DateTime? createdFrom;
  final DateTime? createdTo;
  final String sortBy;

  const ProductListFilter({
    this.search = '',
    this.stockStatus = 'all',
    this.expiryWithinDays,
    this.stockAgeOverDays,
    this.expiryFrom,
    this.expiryTo,
    this.createdFrom,
    this.createdTo,
    this.sortBy = 'default',
  });
}

final pagedProductListProvider =
    AsyncNotifierProvider<PagedProductListNotifier, PaginatedListState<ProductModel>>(
  () => PagedProductListNotifier(),
  retry: (_, _) => null,
);

class PagedProductListNotifier extends PaginatedNotifierBase<ProductModel, ProductListFilter> {
  @override
  ProductListFilter createInitialFilter() => const ProductListFilter();

  @override
  int? idOf(ProductModel item) => item.id;

  @override
  Future<PagedResult<ProductModel>> fetchPage(ProductListFilter filter, int page, int pageSize) {
    return ref.read(productRepositoryProvider).getProductsPaged(
          page: page,
          pageSize: pageSize,
          search: filter.search,
          stockStatus: filter.stockStatus,
          expiryWithinDays: filter.expiryWithinDays,
          stockAgeOverDays: filter.stockAgeOverDays,
          expiryFrom: filter.expiryFrom,
          expiryTo: filter.expiryTo,
          createdFrom: filter.createdFrom,
          createdTo: filter.createdTo,
          sortBy: filter.sortBy,
        );
  }

  Future<void> deleteProductAndReload(int id) async {
    await ref.read(productRepositoryProvider).delete(id);
    ref.invalidate(dashboardSummaryProvider);
    ref.invalidate(productListProvider);
    await refreshList();
  }
}
