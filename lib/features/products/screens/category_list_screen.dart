import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/ai_copilot_sheet.dart';
import '../../../core/widgets/common_error_widget.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../../../data/models/category_model.dart';
import '../../../data/models/copilot_model.dart';
import '../../auth/providers/auth_provider.dart';
import '../providers/category_provider.dart';
import '../providers/product_provider.dart';

class CategoryListScreen extends ConsumerStatefulWidget {
  const CategoryListScreen({super.key});

  @override
  ConsumerState<CategoryListScreen> createState() => _CategoryListScreenState();
}

class _CategoryListScreenState extends ConsumerState<CategoryListScreen> {
  final TextEditingController _searchController = TextEditingController();
  String _query = '';

  @override
  void dispose() {
    _searchController.dispose();
    super.dispose();
  }

  Future<void> _showAddEditDialog({CategoryModel? existing}) async {
    final nameCtrl = TextEditingController(text: existing?.name ?? '');
    final descCtrl = TextEditingController(text: existing?.description ?? '');
    final formKey = GlobalKey<FormState>();

    await showDialog(
      context: context,
      builder: (ctx) => AlertDialog(
        title: Text(
          existing == null ? 'Thêm danh mục mới' : 'Chỉnh sửa danh mục',
          style: const TextStyle(fontSize: 17, fontWeight: FontWeight.w700),
        ),
        content: Form(
          key: formKey,
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              TextFormField(
                controller: nameCtrl,
                decoration: const InputDecoration(labelText: 'Tên danh mục *'),
                validator: (v) =>
                    (v == null || v.trim().isEmpty) ? 'Vui lòng nhập tên' : null,
              ),
              const SizedBox(height: 12),
              TextFormField(
                controller: descCtrl,
                maxLines: 2,
                decoration: const InputDecoration(labelText: 'Mô tả'),
              ),
            ],
          ),
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(ctx),
            child: const Text('Hủy'),
          ),
          ElevatedButton(
            onPressed: () async {
              if (!formKey.currentState!.validate()) return;
              final cat = CategoryModel(
                id: existing?.id,
                name: nameCtrl.text.trim(),
                description: descCtrl.text.trim().isEmpty
                    ? null
                    : descCtrl.text.trim(),
              );
              Navigator.pop(ctx);
              try {
                if (existing == null) {
                  await ref.read(categoryListProvider.notifier).addCategory(cat);
                } else {
                  await ref
                      .read(categoryListProvider.notifier)
                      .updateCategory(cat);
                }
                if (mounted) {
                  ScaffoldMessenger.of(context).showSnackBar(
                    SnackBar(
                      content: Text(
                        existing == null
                            ? 'Đã thêm danh mục mới!'
                            : 'Đã cập nhật danh mục!',
                      ),
                    ),
                  );
                }
              } catch (e) {
                if (mounted) {
                  ScaffoldMessenger.of(context).showSnackBar(
                    SnackBar(content: Text('Lỗi: $e')),
                  );
                }
              }
            },
            child: const Text('Lưu'),
          ),
        ],
      ),
    );

    nameCtrl.dispose();
    descCtrl.dispose();
  }

  Future<void> _confirmDelete(CategoryModel cat) async {
    final confirm = await showDialog<bool>(
      context: context,
      builder: (ctx) => AlertDialog(
        title: const Text('Xác nhận xóa danh mục'),
        content: Text('Bạn có chắc muốn xóa danh mục "${cat.name}"?'),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(ctx, false),
            child: const Text('Hủy'),
          ),
          ElevatedButton(
            style: ElevatedButton.styleFrom(
              backgroundColor: AppTheme.error,
              foregroundColor: Colors.white,
            ),
            onPressed: () => Navigator.pop(ctx, true),
            child: const Text('Xóa'),
          ),
        ],
      ),
    );

    if (confirm != true || cat.id == null) return;
    try {
      await ref.read(categoryListProvider.notifier).deleteCategory(cat.id!);
      if (mounted) {
        ScaffoldMessenger.of(context).showSnackBar(
          const SnackBar(content: Text('Đã xóa danh mục thành công!')),
        );
      }
    } catch (e) {
      if (mounted) {
        ScaffoldMessenger.of(context).showSnackBar(
          SnackBar(content: Text(e.toString().replaceFirst('Exception: ', ''))),
        );
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    final categoriesAsync = ref.watch(categoryListProvider);
    final products = ref.watch(productListProvider).value ?? [];
    final isAdmin = ref.watch(authProvider).isAdmin;

    return GlassSubPageScaffold(
      title: 'Quản lý danh mục',
      subtitle: 'Phân loại nhóm hàng hóa trong kho',
      floatingActionButton: GlassGoldActionButton(
        label: 'Thêm danh mục',
        icon: Icons.add_rounded,
        onTap: () => _showAddEditDialog(),
      ),
      actions: [
        GlassCircleButton(
          size: 38,
          icon: Icons.auto_awesome_rounded,
          tooltip: 'AI Phân tích Danh mục',
          onTap: () => showAiCopilotSheet(
            context: context,
            module: 'categories',
            title: 'AI Phân tích Danh mục',
            filterSummary: '${categoriesAsync.value?.length ?? 0} danh mục',
            chips: const [
              CopilotChipOption(
                taskType: 'portfolio_balance',
                label: '📊 Cơ cấu vốn ngành hàng',
              ),
              CopilotChipOption(
                taskType: 'misplaced_audit',
                label: '🔍 Rà soát SP lệch nhóm',
              ),
              CopilotChipOption(
                taskType: 'pricing_tier',
                label: '🏷️ Chiến lược giá theo nhóm',
              ),
            ],
            onQuickAction: (qa) {
              if (qa.actionType == 'open_add_category') {
                _showAddEditDialog();
              }
            },
          ),
        ),
        const SizedBox(width: 6),
        GlassCircleButton(
          size: 38,
          icon: Icons.refresh_rounded,
          tooltip: 'Làm mới',
          onTap: () => ref.read(categoryListProvider.notifier).refresh(),
        ),
      ],
      body: Column(
        children: [
          Padding(
            padding: const EdgeInsets.fromLTRB(14, 4, 14, 8),
            child: GlassSearchBar(
              controller: _searchController,
              hintText: 'Tìm kiếm danh mục...',
              onChanged: (v) => setState(() => _query = v.toLowerCase().trim()),
              onClear: () {
                _searchController.clear();
                setState(() => _query = '');
              },
            ),
          ),
          Expanded(
            child: categoriesAsync.when(
              loading: () => const Center(child: CircularProgressIndicator()),
              error: (err, _) => CommonErrorWidget(
                error: err,
                onRetry: () => ref.read(categoryListProvider.notifier).refresh(),
              ),
              data: (categories) {
                final filtered = _query.isEmpty
                    ? categories
                    : categories
                        .where((c) =>
                            c.name.toLowerCase().contains(_query) ||
                            (c.description ?? '').toLowerCase().contains(_query))
                        .toList();

                if (filtered.isEmpty) {
                  return const Center(child: Text('Không có danh mục nào.'));
                }

                return RefreshIndicator(
                  color: AppTheme.obsidian,
                  onRefresh: () =>
                      ref.read(categoryListProvider.notifier).refresh(),
                  child: ListView.separated(
                    padding: const EdgeInsets.fromLTRB(14, 6, 14, 88),
                    itemCount: filtered.length,
                    separatorBuilder: (_, _) => const SizedBox(height: 10),
                    itemBuilder: (context, index) {
                      final cat = filtered[index];
                      final count =
                          products.where((p) => p.categoryId == cat.id).length;

                      return GlassCard(
                        padding: const EdgeInsets.all(15),
                        onTap: () => _showAddEditDialog(existing: cat),
                        child: Row(
                          children: [
                            Container(
                              width: 42,
                              height: 42,
                              decoration: BoxDecoration(
                                color: AppTheme.obsidian,
                                borderRadius: BorderRadius.circular(13),
                              ),
                              child: const Icon(
                                Icons.category_rounded,
                                color: AppTheme.solarGold,
                                size: 20,
                              ),
                            ),
                            const SizedBox(width: 12),
                            Expanded(
                              child: Column(
                                crossAxisAlignment: CrossAxisAlignment.start,
                                children: [
                                  Text(
                                    cat.name,
                                    style: const TextStyle(
                                      fontSize: 15,
                                      fontWeight: FontWeight.w700,
                                      color: AppTheme.textPrimary,
                                    ),
                                  ),
                                  const SizedBox(height: 2),
                                  Text(
                                    (cat.description != null &&
                                            cat.description!.isNotEmpty)
                                        ? cat.description!
                                        : '$count sản phẩm thuộc danh mục này',
                                    style: const TextStyle(
                                      fontSize: 12,
                                      color: AppTheme.textSecondary,
                                    ),
                                    maxLines: 1,
                                    overflow: TextOverflow.ellipsis,
                                  ),
                                ],
                              ),
                            ),
                            GlassStatusPill(
                              label: '$count SP',
                              tone: GlassPillTone.gold,
                            ),
                            if (isAdmin) ...[
                              const SizedBox(width: 6),
                              IconButton(
                                icon: const Icon(
                                  Icons.delete_outline_rounded,
                                  color: AppTheme.error,
                                  size: 20,
                                ),
                                onPressed: () => _confirmDelete(cat),
                              ),
                            ],
                          ],
                        ),
                      );
                    },
                  ),
                );
              },
            ),
          ),
        ],
      ),
    );
  }
}
