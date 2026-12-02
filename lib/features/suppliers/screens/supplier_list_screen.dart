import 'dart:async';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import '../../../core/providers/paginated_list_state.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/ai_copilot_banner.dart';
import '../../../core/widgets/common_error_widget.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../../../core/widgets/paginated_list_footer.dart';
import '../../../data/models/copilot_model.dart';
import '../../auth/providers/auth_provider.dart';
import '../providers/supplier_provider.dart';
import 'add_edit_supplier_screen.dart';

class SupplierListScreen extends ConsumerStatefulWidget {
  const SupplierListScreen({super.key});

  @override
  ConsumerState<SupplierListScreen> createState() => _SupplierListScreenState();
}

class _SupplierListScreenState extends ConsumerState<SupplierListScreen> {
  final TextEditingController _searchController = TextEditingController();
  final ScrollController _scrollController = ScrollController();
  Timer? _searchDebounce;

  @override
  void initState() {
    super.initState();
    _scrollController.addListener(() {
      handleInfiniteScrollNotification(
        _scrollController,
        () => ref.read(pagedSupplierListProvider.notifier).loadMore(),
      );
    });
  }

  @override
  void dispose() {
    _searchDebounce?.cancel();
    _scrollController.dispose();
    _searchController.dispose();
    super.dispose();
  }

  void _applyServerSearch() {
    ref.read(pagedSupplierListProvider.notifier).applyFilter(
          SupplierListFilter(search: _searchController.text.trim()),
        );
  }

  void _onSearchChanged(String _) {
    _searchDebounce?.cancel();
    _searchDebounce = Timer(const Duration(milliseconds: 350), _applyServerSearch);
    setState(() {});
  }

  String _getInitials(String name) {
    final parts = name.trim().split(RegExp(r'\s+'));
    if (parts.isEmpty || parts.first.isEmpty) return 'NC';
    if (parts.length == 1) return parts.first.substring(0, 1).toUpperCase();
    return '${parts.first.substring(0, 1)}${parts.last.substring(0, 1)}'.toUpperCase();
  }

  @override
  Widget build(BuildContext context) {
    final pagedSuppliersAsync = ref.watch(pagedSupplierListProvider);
    final isAdmin = ref.watch(authProvider).isAdmin;

    return Scaffold(
      backgroundColor: Colors.transparent,
      floatingActionButton: GlassGoldActionButton(
        label: 'Thêm nhà cung cấp',
        icon: Icons.add_business_rounded,
        onTap: () {
          Navigator.push(
            context,
            MaterialPageRoute(builder: (_) => const AddEditSupplierScreen()),
          );
        },
      ),
      body: Column(
        children: [
          // 1. FROSTED SEARCH BAR + PROCUREMENT AI COPILOT
          Padding(
            padding: const EdgeInsets.fromLTRB(14, 4, 14, 8),
            child: Column(
              children: [
                GlassSearchBar(
                  controller: _searchController,
                  hintText: 'Tìm theo tên nhà cung cấp, số điện thoại...',
                  onChanged: _onSearchChanged,
                  onClear: () {
                    _searchDebounce?.cancel();
                    _searchController.clear();
                    setState(() {});
                    _applyServerSearch();
                  },
                ),
                const SizedBox(height: 8),
                const AiCopilotBanner(
                  module: 'suppliers',
                  title: '✨ Cố vấn Thu mua & NCC',
                  subtitle: 'Chấm điểm NCC, đàm phán giá & soạn PO Zalo/Email',
                  chips: [
                    CopilotChipOption(taskType: 'supplier_scorecard', label: '🏆 Đánh giá NCC'),
                    CopilotChipOption(taskType: 'price_negotiation', label: '🤝 Đàm phán chiết khấu'),
                    CopilotChipOption(taskType: 'draft_purchase_order', label: '📝 Soạn đơn đặt hàng'),
                    CopilotChipOption(taskType: 'diversify_risk', label: '🛡️ Rủi ro nguồn cung'),
                  ],
                ),
              ],
            ),
          ),

          // 2. SUPPLIER GLASS CARDS (SERVER-SIDE PAGINATED & INFINITE SCROLL)
          Expanded(
            child: pagedSuppliersAsync.when(
              loading: () => const Center(child: CircularProgressIndicator()),
              error: (err, _) => CommonErrorWidget(
                error: err,
                onRetry: () => ref.invalidate(pagedSupplierListProvider),
              ),
              data: (pagedState) {
                final suppliers = pagedState.items;
                if (suppliers.isEmpty) {
                  return Center(
                    child: Padding(
                      padding: const EdgeInsets.all(24.0),
                      child: GlassCard(
                        padding: const EdgeInsets.all(28),
                        child: Column(
                          mainAxisSize: MainAxisSize.min,
                          children: [
                            Container(
                              width: 64,
                              height: 64,
                              decoration: const BoxDecoration(
                                color: AppTheme.solarGoldSoft,
                                shape: BoxShape.circle,
                              ),
                              child: const Icon(
                                Icons.business_rounded,
                                size: 30,
                                color: AppTheme.obsidian,
                              ),
                            ),
                            const SizedBox(height: 14),
                            const Text(
                              'Chưa có nhà cung cấp nào',
                              style: TextStyle(
                                fontSize: 16,
                                fontWeight: FontWeight.w700,
                                color: AppTheme.textPrimary,
                              ),
                            ),
                            const SizedBox(height: 6),
                            const Text(
                              'Chạm nút Thêm nhà cung cấp bên dưới để lưu nguồn cung hàng hóa.',
                              textAlign: TextAlign.center,
                              style: TextStyle(fontSize: 13, color: AppTheme.textSecondary),
                            ),
                          ],
                        ),
                      ),
                    ),
                  );
                }

                return RefreshIndicator(
                  color: AppTheme.obsidian,
                  backgroundColor: AppTheme.warmSurface,
                  onRefresh: () => ref.read(pagedSupplierListProvider.notifier).refreshList(),
                  child: ListView.separated(
                    controller: _scrollController,
                    physics: const AlwaysScrollableScrollPhysics(),
                    padding: const EdgeInsets.fromLTRB(14, 6, 14, 96),
                    itemCount: suppliers.length + 1,
                    separatorBuilder: (_, _) => const SizedBox(height: 10),
                    itemBuilder: (context, index) {
                      if (index == suppliers.length) {
                        return PaginatedListFooter(
                          isLoadingMore: pagedState.isLoadingMore,
                          hasNextPage: pagedState.hasNextPage,
                          loadedCount: suppliers.length,
                          totalCount: pagedState.totalCount,
                          errorMessage: pagedState.loadMoreError,
                          onRetry: () => ref.read(pagedSupplierListProvider.notifier).loadMore(),
                        );
                      }
                      final supplier = suppliers[index];

                      return GlassCard(
                        padding: const EdgeInsets.all(15),
                        onTap: () {
                          Navigator.push(
                            context,
                            MaterialPageRoute(
                              builder: (_) => AddEditSupplierScreen(supplier: supplier),
                            ),
                          );
                        },
                        onLongPress: () {
                          if (isAdmin && supplier.id != null) {
                            _showDeleteConfirm(context, ref, supplier.id!, supplier.name);
                          }
                        },
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Row(
                              children: [
                                Container(
                                  width: 44,
                                  height: 44,
                                  decoration: BoxDecoration(
                                    color: AppTheme.obsidian,
                                    shape: BoxShape.circle,
                                    border: Border.all(
                                      color: Colors.white.withValues(alpha: 0.7),
                                      width: 1.2,
                                    ),
                                  ),
                                  child: Center(
                                    child: Text(
                                      _getInitials(supplier.name),
                                      style: const TextStyle(
                                        color: AppTheme.solarGold,
                                        fontSize: 14,
                                        fontWeight: FontWeight.w800,
                                      ),
                                    ),
                                  ),
                                ),
                                const SizedBox(width: 12),
                                Expanded(
                                  child: Column(
                                    crossAxisAlignment: CrossAxisAlignment.start,
                                    children: [
                                      Text(
                                        supplier.name,
                                        style: const TextStyle(
                                          fontWeight: FontWeight.w700,
                                          fontSize: 15,
                                          color: AppTheme.textPrimary,
                                        ),
                                        maxLines: 1,
                                        overflow: TextOverflow.ellipsis,
                                      ),
                                      const SizedBox(height: 4),
                                      Wrap(
                                        spacing: 8,
                                        runSpacing: 4,
                                        crossAxisAlignment: WrapCrossAlignment.center,
                                        children: [
                                          Row(
                                            mainAxisSize: MainAxisSize.min,
                                            children: [
                                              const Icon(
                                                Icons.phone_outlined,
                                                size: 13,
                                                color: AppTheme.textSecondary,
                                              ),
                                              const SizedBox(width: 4),
                                              Text(
                                                supplier.phone,
                                                style: const TextStyle(
                                                  fontSize: 12,
                                                  color: AppTheme.textSecondary,
                                                ),
                                              ),
                                            ],
                                          ),
                                          const GlassStatusPill(
                                            label: 'Đối tác NCC',
                                            tone: GlassPillTone.gold,
                                          ),
                                        ],
                                      ),
                                    ],
                                  ),
                                ),
                                const SizedBox(width: 6),
                                GlassCircleButton(
                                  size: 34,
                                  icon: Icons.edit_outlined,
                                  tooltip: 'Sửa thông tin',
                                  onTap: () {
                                    Navigator.push(
                                      context,
                                      MaterialPageRoute(
                                        builder: (_) =>
                                            AddEditSupplierScreen(supplier: supplier),
                                      ),
                                    );
                                  },
                                ),
                              ],
                            ),
                            if ((supplier.address != null && supplier.address!.isNotEmpty) ||
                                (supplier.email != null && supplier.email!.isNotEmpty)) ...[
                              const SizedBox(height: 10),
                              GlassCard(
                                variant: GlassCardVariant.milky,
                                borderRadius: 12,
                                padding: const EdgeInsets.symmetric(horizontal: 11, vertical: 8),
                                child: Column(
                                  crossAxisAlignment: CrossAxisAlignment.start,
                                  children: [
                                    if (supplier.email != null && supplier.email!.isNotEmpty)
                                      Padding(
                                        padding: const EdgeInsets.only(bottom: 3),
                                        child: Row(
                                          children: [
                                            const Icon(
                                              Icons.email_outlined,
                                              size: 13,
                                              color: AppTheme.textSecondary,
                                            ),
                                            const SizedBox(width: 6),
                                            Expanded(
                                              child: Text(
                                                supplier.email!,
                                                style: const TextStyle(
                                                  fontSize: 11.5,
                                                  color: AppTheme.textSecondary,
                                                ),
                                                maxLines: 1,
                                                overflow: TextOverflow.ellipsis,
                                              ),
                                            ),
                                          ],
                                        ),
                                      ),
                                    if (supplier.address != null && supplier.address!.isNotEmpty)
                                      Row(
                                        children: [
                                          const Icon(
                                            Icons.location_on_outlined,
                                            size: 13,
                                            color: AppTheme.textSecondary,
                                          ),
                                          const SizedBox(width: 6),
                                          Expanded(
                                            child: Text(
                                              supplier.address!,
                                              style: const TextStyle(
                                                fontSize: 11.5,
                                                color: AppTheme.textSecondary,
                                              ),
                                              maxLines: 1,
                                              overflow: TextOverflow.ellipsis,
                                            ),
                                          ),
                                        ],
                                      ),
                                  ],
                                ),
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

  void _showDeleteConfirm(BuildContext context, WidgetRef ref, int supplierId, String name) {
    showDialog(
      context: context,
      builder: (ctx) => AlertDialog(
        title: const Text('Xác nhận xóa'),
        content: Text('Bạn có chắc chắn muốn xóa nhà cung cấp "$name" không?'),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(ctx),
            child: const Text('Hủy'),
          ),
          ElevatedButton(
            style: ElevatedButton.styleFrom(
              backgroundColor: AppTheme.error,
              foregroundColor: Colors.white,
            ),
            onPressed: () {
              Navigator.pop(ctx);
              ref.read(supplierListProvider.notifier).deleteSupplier(supplierId);
            },
            child: const Text('Xóa'),
          ),
        ],
      ),
    );
  }
}
