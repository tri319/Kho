import 'dart:async';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:intl/intl.dart';
import '../../../core/providers/paginated_list_state.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/ai_copilot_banner.dart';
import '../../../core/widgets/common_error_widget.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../../../core/widgets/paginated_list_footer.dart';
import '../../../data/models/copilot_model.dart';
import '../providers/inventory_provider.dart';
import '../widgets/inventory_action_sheet.dart';
import '../widgets/inventory_voucher_card.dart';
import 'add_transaction_screen.dart';

class InventoryScreen extends ConsumerStatefulWidget {
  const InventoryScreen({super.key});

  @override
  ConsumerState<InventoryScreen> createState() => _InventoryScreenState();
}

class _InventoryScreenState extends ConsumerState<InventoryScreen> {
  final TextEditingController _searchController = TextEditingController();
  final ScrollController _scrollController = ScrollController();
  Timer? _searchDebounce;
  String _selectedFilter = 'ALL';
  DateTimeRange? _dateRange;

  @override
  void initState() {
    super.initState();
    _scrollController.addListener(() {
      handleInfiniteScrollNotification(
        _scrollController,
        () => ref.read(pagedVoucherListProvider.notifier).loadMore(),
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

  void _applyServerFilters() {
    ref.read(pagedVoucherListProvider.notifier).applyFilter(
          VoucherListFilter(
            search: _searchController.text.trim(),
            type: _selectedFilter,
            dateRange: _dateRange,
          ),
        );
  }

  void _onSearchChanged(String _) {
    _searchDebounce?.cancel();
    _searchDebounce = Timer(const Duration(milliseconds: 350), _applyServerFilters);
    setState(() {});
  }

  Future<void> _pickDateRange() async {
    final picked = await showDateRangePicker(
      context: context,
      firstDate: DateTime(2020),
      lastDate: DateTime(2035),
      initialDateRange: _dateRange,
    );
    if (picked != null && mounted) {
      setState(() => _dateRange = picked);
      _applyServerFilters();
    }
  }

  @override
  Widget build(BuildContext context) {
    final asyncPagedVouchers = ref.watch(pagedVoucherListProvider);
    final dateFormat = DateFormat('dd/MM/yyyy HH:mm');
    final currencyFmt = NumberFormat('#,###', 'vi_VN');

    return Scaffold(
      backgroundColor: Colors.transparent,
      floatingActionButton: GlassGoldActionButton(
        label: 'Tạo phiếu kho',
        icon: Icons.add_rounded,
        onTap: () => showInventoryActionSheet(context),
      ),
      body: Column(
        children: [
          Padding(
            padding: const EdgeInsets.fromLTRB(14, 4, 14, 8),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                GlassSearchBar(
                  controller: _searchController,
                  hintText: 'Tìm số phiếu, sản phẩm, đối tác, kho...',
                  onChanged: _onSearchChanged,
                  onClear: () {
                    _searchDebounce?.cancel();
                    _searchController.clear();
                    setState(() {});
                    _applyServerFilters();
                  },
                ),
                const SizedBox(height: 10),
                GlassPillTabs<String>(
                  wrapInTrack: true,
                  selectedValue: _selectedFilter,
                  onSelected: (val) {
                    setState(() => _selectedFilter = val);
                    _applyServerFilters();
                  },
                  items: const [
                    GlassTabItem(value: 'ALL', label: 'Tất cả'),
                    GlassTabItem(value: 'IN', label: 'Nhập kho', dotColor: AppTheme.success),
                    GlassTabItem(value: 'OUT', label: 'Xuất kho', dotColor: AppTheme.solarGoldDeep),
                    GlassTabItem(value: 'ADJUST', label: 'Kiểm kê', dotColor: AppTheme.obsidian),
                  ],
                ),
                const SizedBox(height: 8),
                Row(
                  children: [
                    OutlinedButton.icon(
                      style: OutlinedButton.styleFrom(
                        padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 6),
                        backgroundColor: Colors.white.withValues(alpha: 0.78),
                        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(999)),
                      ),
                      onPressed: _pickDateRange,
                      icon: const Icon(Icons.date_range_rounded, size: 15),
                      label: Text(
                        _dateRange == null
                            ? 'Lọc theo ngày'
                            : '${DateFormat('dd/MM').format(_dateRange!.start)} - ${DateFormat('dd/MM').format(_dateRange!.end)}',
                        style: const TextStyle(fontSize: 12),
                      ),
                    ),
                    if (_dateRange != null)
                      IconButton(
                        tooltip: 'Xóa lọc ngày',
                        icon: const Icon(Icons.clear_rounded, size: 18),
                        onPressed: () {
                          setState(() => _dateRange = null);
                          _applyServerFilters();
                        },
                      ),
                  ],
                ),
                const SizedBox(height: 8),
                AiCopilotBanner(
                  module: 'inventory',
                  title: '✨ Cố vấn Nhập kho & Kiểm kê AI',
                  subtitle: 'Dự báo đứt hàng, lập nháp phiếu nhập & FEFO',
                  initialDateRange: _dateRange,
                  filterSummary: 'Loại: $_selectedFilter',
                  chips: const [
                    CopilotChipOption(taskType: 'restock_forecast', label: '📦 Dự báo & Gợi ý nhập'),
                    CopilotChipOption(taskType: 'cycle_count_plan', label: '📋 Lịch kiểm kê'),
                    CopilotChipOption(taskType: 'fefo_dispatch_check', label: '⏳ Nhắc xuất FEFO'),
                    CopilotChipOption(taskType: 'voucher_anomaly', label: '🔍 Soát phiếu bất thường'),
                  ],
                  onQuickAction: (qa) {
                    if (qa.actionType == 'create_restock_draft') {
                      Navigator.push(
                        context,
                        MaterialPageRoute(
                          builder: (_) => const AddTransactionScreen(type: 'IN', autoFillAiDraft: true),
                        ),
                      );
                    } else if (qa.actionType == 'filter_vouchers_in') {
                      setState(() => _selectedFilter = 'IN');
                      _applyServerFilters();
                    } else if (qa.actionType == 'filter_vouchers_out') {
                      setState(() => _selectedFilter = 'OUT');
                      _applyServerFilters();
                    }
                  },
                ),
              ],
            ),
          ),
          Expanded(
            child: asyncPagedVouchers.when(
              loading: () => const Center(child: CircularProgressIndicator()),
              error: (err, _) => CommonErrorWidget(
                error: err,
                onRetry: () => ref.invalidate(pagedVoucherListProvider),
              ),
              data: (pagedState) {
                final vouchers = pagedState.items;

                if (vouchers.isEmpty) {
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
                              decoration: const BoxDecoration(color: AppTheme.solarGoldSoft, shape: BoxShape.circle),
                              child: const Icon(Icons.receipt_long_rounded, size: 30, color: AppTheme.obsidian),
                            ),
                            const SizedBox(height: 14),
                            const Text(
                              'Chưa có phiếu nhập / xuất kho',
                              style: TextStyle(fontSize: 16, fontWeight: FontWeight.w700, color: AppTheme.textPrimary),
                            ),
                            const SizedBox(height: 6),
                            const Text(
                              'Chạm nút Tạo phiếu kho bên dưới để lập phiếu nhập, xuất đầy đủ thông tin và in PDF.',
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
                  onRefresh: () => ref.read(pagedVoucherListProvider.notifier).refreshList(),
                  child: ListView.separated(
                    controller: _scrollController,
                    physics: const AlwaysScrollableScrollPhysics(),
                    padding: const EdgeInsets.fromLTRB(14, 6, 14, 96),
                    itemCount: vouchers.length + 1,
                    separatorBuilder: (_, _) => const SizedBox(height: 10),
                    itemBuilder: (_, index) {
                      if (index == vouchers.length) {
                        return PaginatedListFooter(
                          isLoadingMore: pagedState.isLoadingMore,
                          hasNextPage: pagedState.hasNextPage,
                          loadedCount: vouchers.length,
                          totalCount: pagedState.totalCount,
                          errorMessage: pagedState.loadMoreError,
                          onRetry: () => ref.read(pagedVoucherListProvider.notifier).loadMore(),
                        );
                      }
                      return InventoryVoucherCard(
                        voucher: vouchers[index],
                        dateFormat: dateFormat,
                        currencyFormat: currencyFmt,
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
