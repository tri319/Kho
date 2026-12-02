import 'package:flutter_riverpod/flutter_riverpod.dart';
import '../../../core/providers/repository_providers.dart';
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
      final products = await _loadProducts();
      state = AsyncValue.data(products);
    } catch (e, st) {
      state = AsyncValue.error(e, st);
    }
  }
  
  Future<void> updateProduct(ProductModel product) async {
    state = const AsyncValue.loading();
    try {
      await _repository.update(product);
      ref.invalidate(dashboardSummaryProvider);
      final products = await _loadProducts();
      state = AsyncValue.data(products);
    } catch (e, st) {
      state = AsyncValue.error(e, st);
    }
  }

  Future<void> deleteProduct(int id) async {
    state = const AsyncValue.loading();
    try {
      await _repository.delete(id);
      ref.invalidate(dashboardSummaryProvider);
      final products = await _loadProducts();
      state = AsyncValue.data(products);
    } catch (e, st) {
      state = AsyncValue.error(e, st);
    }
  }
}
