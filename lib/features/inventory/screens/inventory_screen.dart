import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:intl/intl.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/common_error_widget.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../providers/inventory_provider.dart';
import '../widgets/inventory_action_sheet.dart';
import '../widgets/inventory_voucher_card.dart';

class InventoryScreen extends ConsumerStatefulWidget {
  const InventoryScreen({super.key});

  @override
  ConsumerState<InventoryScreen> createState() => _InventoryScreenState();
}

class _InventoryScreenState extends ConsumerState<InventoryScreen> {
  final TextEditingController _searchController = TextEditingController();
  String _selectedFilter = 'ALL';

  @override
  void dispose() {
    _searchController.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final asyncVouchers = ref.watch(filteredVouchersProvider);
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
                  onChanged: (value) {
                    ref.read(inventorySearchQueryProvider.notifier).updateQuery(value);
                    setState(() {});
                  },
                  onClear: () {
                    _searchController.clear();
                    ref.read(inventorySearchQueryProvider.notifier).updateQuery('');
                    setState(() {});
                  },
                ),
                const SizedBox(height: 10),
                GlassPillTabs<String>(
                  wrapInTrack: true,
                  selectedValue: _selectedFilter,
                  onSelected: (val) => setState(() => _selectedFilter = val),
                  items: const [
                    GlassTabItem(value: 'ALL', label: 'Tất cả'),
                    GlassTabItem(value: 'IN', label: 'Nhập kho', dotColor: AppTheme.success),
                    GlassTabItem(value: 'OUT', label: 'Xuất kho', dotColor: AppTheme.solarGoldDeep),
                    GlassTabItem(value: 'ADJUST', label: 'Kiểm kê', dotColor: AppTheme.obsidian),
                  ],
                ),
              ],
            ),
          ),
          Expanded(
            child: asyncVouchers.when(
              loading: () => const Center(child: CircularProgressIndicator()),
              error: (err, _) => CommonErrorWidget(
                error: err,
                onRetry: () => ref.invalidate(voucherListProvider),
              ),
              data: (allVouchers) {
                final vouchers = _selectedFilter == 'ALL'
                    ? allVouchers
                    : allVouchers.where((v) => v.type == _selectedFilter).toList();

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
                  onRefresh: () async {
                    ref.read(voucherListProvider.notifier).refresh();
                  },
                  child: ListView.separated(
                    padding: const EdgeInsets.fromLTRB(14, 6, 14, 96),
                    itemCount: vouchers.length,
                    separatorBuilder: (_, _) => const SizedBox(height: 10),
                    itemBuilder: (_, index) => InventoryVoucherCard(
                      voucher: vouchers[index],
                      dateFormat: dateFormat,
                      currencyFormat: currencyFmt,
                    ),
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
