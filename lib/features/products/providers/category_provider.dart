import 'package:flutter_riverpod/flutter_riverpod.dart';
import '../../../core/providers/repository_providers.dart';
import '../../../data/models/category_model.dart';

final categoryListProvider =
    AsyncNotifierProvider<CategoryListNotifier, List<CategoryModel>>(() {
  return CategoryListNotifier();
});

class CategoryListNotifier extends AsyncNotifier<List<CategoryModel>> {
  @override
  Future<List<CategoryModel>> build() async {
    return ref.read(categoryRepositoryProvider).getAllCategories();
  }

  Future<void> refresh() async {
    state = const AsyncValue.loading();
    state = await AsyncValue.guard(
      () => ref.read(categoryRepositoryProvider).getAllCategories(),
    );
  }

  Future<void> addCategory(CategoryModel category) async {
    await ref.read(categoryRepositoryProvider).insert(category);
    await refresh();
  }

  Future<void> updateCategory(CategoryModel category) async {
    await ref.read(categoryRepositoryProvider).update(category);
    await refresh();
  }

  Future<void> deleteCategory(int id) async {
    await ref.read(categoryRepositoryProvider).delete(id);
    await refresh();
  }
}
