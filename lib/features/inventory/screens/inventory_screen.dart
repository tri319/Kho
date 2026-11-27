import 'dart:ui';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:intl/intl.dart';
import '../../../core/services/pdf_invoice_service.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/common_error_widget.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../../../core/widgets/pdf_preview_screen.dart';
import '../providers/inventory_provider.dart';
import 'add_transaction_screen.dart';
import 'voucher_detail_screen.dart';

class InventoryScreen extends ConsumerStatefulWidget {
  const InventoryScreen({super.key});

  @override
  ConsumerState<InventoryScreen> createState() => _InventoryScreenState();
}

class _InventoryScreenState extends ConsumerState<InventoryScreen> {
  final TextEditingController _searchController = TextEditingController();
  String _selectedFilter = 'ALL'; // 'ALL', 'IN', 'OUT', 'ADJUST'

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
        onTap: () => _showActionBottomSheet(context),
      ),
      body: Column(
        children: [
          // 1. FROSTED SEARCH & CAPSULE FILTER PILLS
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
                    GlassTabItem(
                      value: 'IN',
                      label: 'Nhập kho',
                      dotColor: AppTheme.success,
                    ),
                    GlassTabItem(
                      value: 'OUT',
                      label: 'Xuất kho',
                      dotColor: AppTheme.solarGoldDeep,
                    ),
                    GlassTabItem(
                      value: 'ADJUST',
                      label: 'Kiểm kê',
                      dotColor: AppTheme.obsidian,
                    ),
                  ],
                ),
              ],
            ),
          ),

          // 2. VOUCHERS HISTORY GLASS CARDS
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
                              decoration: const BoxDecoration(
                                color: AppTheme.solarGoldSoft,
                                shape: BoxShape.circle,
                              ),
                              child: const Icon(
                                Icons.receipt_long_rounded,
                                size: 30,
                                color: AppTheme.obsidian,
                              ),
                            ),
                            const SizedBox(height: 14),
                            const Text(
                              'Chưa có phiếu nhập / xuất kho',
                              style: TextStyle(
                                fontSize: 16,
                                fontWeight: FontWeight.w700,
                                color: AppTheme.textPrimary,
                              ),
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
                    itemBuilder: (context, index) {
                      final v = vouchers[index];

                      IconData iconData;
                      GlassPillTone pillTone;
                      Color qtyColor;
                      String typeText;
                      String quantityPrefix;

                      if (v.type == 'IN') {
                        iconData = Icons.south_west_rounded;
                        pillTone = GlassPillTone.mint;
                        qtyColor = AppTheme.success;
                        typeText = 'Phiếu Nhập';
                        quantityPrefix = '+';
                      } else if (v.type == 'OUT') {
                        iconData = Icons.north_east_rounded;
                        pillTone = GlassPillTone.gold;
                        qtyColor = AppTheme.warning;
                        typeText = 'Phiếu Xuất';
                        quantityPrefix = '-';
                      } else {
                        iconData = Icons.tune_rounded;
                        pillTone = GlassPillTone.obsidian;
                        qtyColor = AppTheme.obsidian;
                        typeText = 'Kiểm kê';
                        quantityPrefix = v.totalQuantity >= 0 ? '+' : '';
                      }

                      DateTime parsedDate;
                      try {
                        parsedDate = DateTime.parse(v.voucherDate).toLocal();
                      } catch (_) {
                        parsedDate = DateTime.now();
                      }

                      final firstItemName = v.items.isNotEmpty
                          ? (v.items.first.productName ?? 'Sản phẩm #${v.items.first.productId}')
                          : 'Chưa có mặt hàng';
                      final summaryTitle = v.items.length > 1
                          ? '$firstItemName (+${v.items.length - 1} món)'
                          : firstItemName;

                      return GlassCard(
                        padding: const EdgeInsets.all(14),
                        onTap: () {
                          Navigator.push(
                            context,
                            MaterialPageRoute(
                              builder: (_) => VoucherDetailScreen(voucher: v),
                            ),
                          );
                        },
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Row(
                              crossAxisAlignment: CrossAxisAlignment.start,
                              children: [
                                Container(
                                  width: 44,
                                  height: 44,
                                  decoration: BoxDecoration(
                                    color: v.type == 'OUT'
                                        ? AppTheme.solarGold
                                        : AppTheme.obsidian,
                                    borderRadius: BorderRadius.circular(14),
                                  ),
                                  child: Icon(
                                    iconData,
                                    color: v.type == 'OUT'
                                        ? AppTheme.obsidian
                                        : AppTheme.solarGold,
                                    size: 21,
                                  ),
                                ),
                                const SizedBox(width: 12),
                                Expanded(
                                  child: Column(
                                    crossAxisAlignment: CrossAxisAlignment.start,
                                    children: [
                                      Wrap(
                                        spacing: 6,
                                        runSpacing: 4,
                                        crossAxisAlignment: WrapCrossAlignment.center,
                                        children: [
                                          GlassStatusPill(label: typeText, tone: pillTone),
                                          Container(
                                            padding: const EdgeInsets.symmetric(horizontal: 7, vertical: 2),
                                            decoration: BoxDecoration(
                                              color: const Color(0xFFD92D20).withValues(alpha: 0.1),
                                              borderRadius: BorderRadius.circular(6),
                                            ),
                                            child: Text(
                                              'Số: ${v.displayNumber}',
                                              style: const TextStyle(
                                                fontSize: 11,
                                                color: Color(0xFFD92D20),
                                                fontWeight: FontWeight.w800,
                                              ),
                                              maxLines: 1,
                                              overflow: TextOverflow.ellipsis,
                                            ),
                                          ),
                                        ],
                                      ),
                                      const SizedBox(height: 6),
                                      Text(
                                        summaryTitle,
                                        style: const TextStyle(
                                          fontWeight: FontWeight.w700,
                                          fontSize: 14.5,
                                          color: AppTheme.textPrimary,
                                        ),
                                        maxLines: 2,
                                        overflow: TextOverflow.ellipsis,
                                      ),
                                      const SizedBox(height: 3),
                                      Text(
                                        '${v.warehouseName ?? 'Kho chính'}${v.displayPartner.isNotEmpty ? ' • ${v.displayPartner}' : ''}',
                                        style: const TextStyle(
                                          fontSize: 12,
                                          color: AppTheme.success,
                                          fontWeight: FontWeight.w600,
                                        ),
                                        maxLines: 1,
                                        overflow: TextOverflow.ellipsis,
                                      ),
                                      const SizedBox(height: 2),
                                      Text(
                                        'Thủ kho: ${v.warehouseKeeperName ?? v.createdByName ?? 'Hệ thống'}',
                                        style: const TextStyle(
                                          fontSize: 11.5,
                                          color: AppTheme.textSecondary,
                                        ),
                                        maxLines: 1,
                                        overflow: TextOverflow.ellipsis,
                                      ),
                                    ],
                                  ),
                                ),
                                const SizedBox(width: 8),
                                Column(
                                  crossAxisAlignment: CrossAxisAlignment.end,
                                  children: [
                                    Container(
                                      padding: const EdgeInsets.symmetric(
                                        horizontal: 10,
                                        vertical: 4,
                                      ),
                                      decoration: BoxDecoration(
                                        color: Colors.white.withValues(alpha: 0.85),
                                        borderRadius: BorderRadius.circular(999),
                                      ),
                                      child: Text(
                                        '$quantityPrefix${v.totalQuantity}',
                                        style: TextStyle(
                                          color: qtyColor,
                                          fontSize: 14.5,
                                          fontWeight: FontWeight.w800,
                                        ),
                                      ),
                                    ),
                                    const SizedBox(height: 4),
                                    Text(
                                      '${currencyFmt.format(v.totalAmount)} đ',
                                      style: const TextStyle(
                                        fontWeight: FontWeight.w800,
                                        fontSize: 12.5,
                                        color: AppTheme.obsidian,
                                      ),
                                    ),
                                    const SizedBox(height: 2),
                                    Text(
                                      dateFormat.format(parsedDate),
                                      style: const TextStyle(
                                        color: AppTheme.textTertiary,
                                        fontSize: 10.5,
                                      ),
                                    ),
                                  ],
                                ),
                              ],
                            ),
                            const SizedBox(height: 10),
                            Row(
                              children: [
                                if (v.note != null && v.note!.isNotEmpty)
                                  Expanded(
                                    child: Text(
                                      v.note!,
                                      style: const TextStyle(
                                        fontSize: 11.5,
                                        color: AppTheme.textSecondary,
                                        fontStyle: FontStyle.italic,
                                      ),
                                      maxLines: 1,
                                      overflow: TextOverflow.ellipsis,
                                    ),
                                  )
                                else
                                  const Spacer(),
                                const SizedBox(width: 8),
                                TextButton.icon(
                                  style: TextButton.styleFrom(
                                    padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 4),
                                    minimumSize: Size.zero,
                                    tapTargetSize: MaterialTapTargetSize.shrinkWrap,
                                  ),
                                  onPressed: () {
                                    Navigator.push(
                                      context,
                                      MaterialPageRoute(
                                        builder: (_) => PdfPreviewScreen(
                                          title: '$typeText #${v.displayNumber}',
                                          pdfFileName: 'Phieu_${v.type}_${v.displayNumber}.pdf',
                                          buildPdf: () =>
                                              PdfInvoiceService.generateInventoryVoucherPdf(voucher: v),
                                        ),
                                      ),
                                    );
                                  },
                                  icon: const Icon(Icons.print_rounded, size: 15),
                                  label: const Text('In PDF', style: TextStyle(fontSize: 12)),
                                ),
                              ],
                            ),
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

  void _showActionBottomSheet(BuildContext context) {
    showModalBottomSheet(
      context: context,
      backgroundColor: Colors.transparent,
      builder: (ctx) {
        return ClipRRect(
          borderRadius: const BorderRadius.vertical(top: Radius.circular(28)),
          child: BackdropFilter(
            filter: ImageFilter.blur(sigmaX: 22, sigmaY: 22),
            child: Container(
              decoration: BoxDecoration(
                gradient: LinearGradient(
                  begin: Alignment.topCenter,
                  end: Alignment.bottomCenter,
                  colors: [
                    const Color(0xFFFAF6F0).withValues(alpha: 0.94),
                    const Color(0xFFEBE1D3).withValues(alpha: 0.92),
                  ],
                ),
                border: Border.all(color: Colors.white, width: 1.2),
              ),
              child: SafeArea(
                child: Padding(
                  padding: const EdgeInsets.fromLTRB(18, 14, 18, 24),
                  child: Column(
                    mainAxisSize: MainAxisSize.min,
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Center(
                        child: Container(
                          width: 40,
                          height: 4,
                          decoration: BoxDecoration(
                            color: AppTheme.textTertiary.withValues(alpha: 0.5),
                            borderRadius: BorderRadius.circular(999),
                          ),
                        ),
                      ),
                      const SizedBox(height: 16),
                      const Text(
                        'Chọn loại phiếu biến động kho',
                        style: TextStyle(
                          fontSize: 18,
                          fontWeight: FontWeight.w800,
                          color: AppTheme.textPrimary,
                        ),
                      ),
                      const SizedBox(height: 4),
                      const Text(
                        'Đầy đủ thông tin chứng từ, nhiều mặt hàng và hỗ trợ xuất PDF theo mẫu.',
                        style: TextStyle(fontSize: 12.5, color: AppTheme.textSecondary),
                      ),
                      const SizedBox(height: 18),
                      _buildActionTile(
                        ctx,
                        title: 'Phiếu Nhập Kho (IN)',
                        subtitle: 'Nhập hàng từ nhà cung cấp, ghi nhận đơn giá & chữ ký',
                        icon: Icons.south_west_rounded,
                        isGold: true,
                        onTap: () {
                          Navigator.pop(ctx);
                          Navigator.push(
                            context,
                            MaterialPageRoute(
                              builder: (_) => const AddTransactionScreen(type: 'IN'),
                            ),
                          );
                        },
                      ),
                      const SizedBox(height: 10),
                      _buildActionTile(
                        ctx,
                        title: 'Phiếu Xuất Kho (OUT)',
                        subtitle: 'Xuất hàng cho khách/bộ phận, tự trừ tồn & xuất PDF mẫu',
                        icon: Icons.north_east_rounded,
                        isGold: false,
                        onTap: () {
                          Navigator.pop(ctx);
                          Navigator.push(
                            context,
                            MaterialPageRoute(
                              builder: (_) => const AddTransactionScreen(type: 'OUT'),
                            ),
                          );
                        },
                      ),
                      const SizedBox(height: 10),
                      _buildActionTile(
                        ctx,
                        title: 'Phiếu Kiểm Kê & Cân Đối (ADJUST)',
                        subtitle: 'Kiểm kê định kỳ thực tế so với sổ sách',
                        icon: Icons.tune_rounded,
                        isGold: false,
                        onTap: () {
                          Navigator.pop(ctx);
                          Navigator.push(
                            context,
                            MaterialPageRoute(
                              builder: (_) => const AddTransactionScreen(type: 'ADJUST'),
                            ),
                          );
                        },
                      ),
                    ],
                  ),
                ),
              ),
            ),
          ),
        );
      },
    );
  }

  Widget _buildActionTile(
    BuildContext context, {
    required String title,
    required String subtitle,
    required IconData icon,
    required bool isGold,
    required VoidCallback onTap,
  }) {
    return GlassCard(
      variant: GlassCardVariant.milky,
      borderRadius: 18,
      padding: const EdgeInsets.all(14),
      onTap: onTap,
      child: Row(
        children: [
          Container(
            width: 44,
            height: 44,
            decoration: BoxDecoration(
              color: isGold ? AppTheme.solarGold : AppTheme.obsidian,
              borderRadius: BorderRadius.circular(13),
            ),
            child: Icon(
              icon,
              color: isGold ? AppTheme.obsidian : AppTheme.solarGold,
              size: 21,
            ),
          ),
          const SizedBox(width: 12),
          Expanded(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(
                  title,
                  style: const TextStyle(
                    fontWeight: FontWeight.w700,
                    fontSize: 14,
                    color: AppTheme.textPrimary,
                  ),
                ),
                const SizedBox(height: 2),
                Text(
                  subtitle,
                  style: const TextStyle(fontSize: 12, color: AppTheme.textSecondary),
                ),
              ],
            ),
          ),
          const Icon(Icons.arrow_forward_ios_rounded, size: 14, color: AppTheme.textSecondary),
        ],
      ),
    );
  }
}
