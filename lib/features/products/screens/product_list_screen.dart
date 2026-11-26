import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:intl/intl.dart';
import '../../../core/constants/api_constants.dart';
import '../../../core/services/pdf_invoice_service.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/barcode_scanner_screen.dart';
import '../../../core/widgets/common_error_widget.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../../../core/widgets/pdf_preview_screen.dart';
import '../../../data/models/product_model.dart';
import '../../auth/providers/auth_provider.dart';
import '../providers/product_provider.dart';
import '../widgets/add_product_bottom_sheet.dart';

class ProductListScreen extends ConsumerStatefulWidget {
  const ProductListScreen({super.key});

  @override
  ConsumerState<ProductListScreen> createState() => _ProductListScreenState();
}

class _ProductListScreenState extends ConsumerState<ProductListScreen> {
  final TextEditingController _searchController = TextEditingController();
  String _filterType = 'ALL'; // 'ALL', 'LOW_STOCK', 'EXPIRING', 'OLD_STOCK'

  @override
  void dispose() {
    _searchController.dispose();
    super.dispose();
  }

  void _showPrintBarcodeDialog(BuildContext context, ProductModel product) {
    int copies = 6;
    showDialog(
      context: context,
      builder: (ctx) => StatefulBuilder(
        builder: (ctx, setDialogState) => AlertDialog(
          title: Row(
            children: [
              Container(
                width: 34,
                height: 34,
                decoration: const BoxDecoration(
                  color: AppTheme.obsidian,
                  shape: BoxShape.circle,
                ),
                child: const Icon(
                  Icons.qr_code_2_rounded,
                  color: AppTheme.solarGold,
                  size: 18,
                ),
              ),
              const SizedBox(width: 10),
              const Expanded(
                child: Text('In tem mã vạch', style: TextStyle(fontSize: 17)),
              ),
            ],
          ),
          content: Column(
            mainAxisSize: MainAxisSize.min,
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(
                product.name,
                style: const TextStyle(
                  fontWeight: FontWeight.w700,
                  fontSize: 14,
                  color: AppTheme.textPrimary,
                ),
              ),
              const SizedBox(height: 4),
              Text(
                'Mã SKU: ${product.sku}',
                style: const TextStyle(fontSize: 12, color: AppTheme.textSecondary),
              ),
              const SizedBox(height: 16),
              const Text(
                'Chọn số lượng tem cần in:',
                style: TextStyle(
                  fontSize: 13,
                  fontWeight: FontWeight.w600,
                  color: AppTheme.textPrimary,
                ),
              ),
              const SizedBox(height: 10),
              Wrap(
                spacing: 8,
                runSpacing: 8,
                children: [3, 6, 12, 24].map((count) {
                  final selected = copies == count;
                  return GestureDetector(
                    onTap: () => setDialogState(() => copies = count),
                    child: Container(
                      padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 8),
                      decoration: BoxDecoration(
                        color: selected ? AppTheme.obsidian : Colors.white.withValues(alpha: 0.8),
                        borderRadius: BorderRadius.circular(999),
                        border: Border.all(
                          color: selected ? AppTheme.obsidian : Colors.white,
                        ),
                      ),
                      child: Text(
                        '$count tem',
                        style: TextStyle(
                          fontSize: 12.5,
                          fontWeight: FontWeight.w700,
                          color: selected ? AppTheme.solarGold : AppTheme.textPrimary,
                        ),
                      ),
                    ),
                  );
                }).toList(),
              ),
            ],
          ),
          actions: [
            TextButton(
              onPressed: () => Navigator.pop(ctx),
              child: const Text('Hủy'),
            ),
            ElevatedButton.icon(
              onPressed: () {
                Navigator.pop(ctx);
                Navigator.push(
                  context,
                  MaterialPageRoute(
                    builder: (_) => PdfPreviewScreen(
                      title: 'Tem mã vạch: ${product.sku} ($copies tem)',
                      pdfFileName: 'Tem_barcode_${product.sku}.pdf',
                      buildPdf: () => PdfInvoiceService.generateProductBarcodeLabelsPdf(
                        products: [product],
                        copiesPerProduct: copies,
                      ),
                    ),
                  ),
                );
              },
              icon: const Icon(Icons.print_rounded, size: 17, color: AppTheme.solarGold),
              label: const Text('Xem & In PDF'),
            ),
          ],
        ),
      ),
    );
  }

  Widget _buildShelfLifeBadge(ProductModel product) {
    final dateFormat = DateFormat('dd/MM/yyyy');
    if (product.hasExpiry) {
      if (product.isExpired) {
        final daysAgo = product.remainingExpiryDays?.abs() ?? 0;
        return GlassStatusPill(
          label: 'ĐÃ HẾT HẠN (${daysAgo == 0 ? "Hôm nay" : "Quá $daysAgo ngày"})',
          tone: GlassPillTone.coral,
          icon: Icons.cancel_rounded,
        );
      } else if (product.isExpiringSoon) {
        return GlassStatusPill(
          label:
              'HSD: Còn ${product.remainingExpiryDays} ngày (${product.expiryDateTime != null ? dateFormat.format(product.expiryDateTime!) : ""})',
          tone: GlassPillTone.gold,
          icon: Icons.access_time_filled_rounded,
        );
      } else {
        return GlassStatusPill(
          label:
              'HSD: ${product.expiryDateTime != null ? dateFormat.format(product.expiryDateTime!) : ""}',
          tone: GlassPillTone.mint,
          icon: Icons.verified_outlined,
        );
      }
    } else {
      final days = product.daysInStock;
      final isStagnant = days > 180;
      final isOld = days > 60;
      return GlassStatusPill(
        label: isStagnant
            ? 'Tồn kho $days ngày (Ứ đọng)'
            : (isOld ? 'Tồn kho $days ngày (Tồn lâu)' : 'Đã lưu kho $days ngày'),
        tone: isStagnant
            ? GlassPillTone.coral
            : (isOld ? GlassPillTone.amber : GlassPillTone.frosted),
        icon: isStagnant
            ? Icons.warning_amber_rounded
            : (isOld ? Icons.hourglass_top_rounded : Icons.schedule_rounded),
      );
    }
  }

  @override
  Widget build(BuildContext context) {
    final productsState = ref.watch(filteredProductsProvider);
    final isAdmin = ref.watch(authProvider).isAdmin;
    final currencyFormat = NumberFormat('#,###', 'vi_VN');

    return Scaffold(
      backgroundColor: Colors.transparent,
      floatingActionButton: GlassGoldActionButton(
        label: 'Thêm sản phẩm',
        icon: Icons.add_rounded,
        onTap: () {
          showModalBottomSheet(
            context: context,
            isScrollControlled: true,
            backgroundColor: Colors.transparent,
            builder: (_) => const AddProductBottomSheet(),
          );
        },
      ),
      body: Column(
        children: [
          // 1. FROSTED SEARCH & CAPSULE FILTER STRIP
          Padding(
            padding: const EdgeInsets.fromLTRB(14, 4, 14, 8),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                GlassSearchBar(
                  controller: _searchController,
                  hintText: 'Tìm theo tên sản phẩm hoặc mã SKU...',
                  onChanged: (value) {
                    ref.read(productSearchQueryProvider.notifier).updateQuery(value);
                    setState(() {});
                  },
                  onClear: () {
                    _searchController.clear();
                    ref.read(productSearchQueryProvider.notifier).updateQuery('');
                    setState(() {});
                  },
                  onScanTap: () async {
                    final scannedCode = await Navigator.push<String>(
                      context,
                      MaterialPageRoute(
                        builder: (_) => const BarcodeScannerScreen(
                          title: 'Quét Barcode / QR Sản Phẩm',
                        ),
                      ),
                    );
                    if (scannedCode != null && scannedCode.isNotEmpty) {
                      _searchController.text = scannedCode;
                      ref.read(productSearchQueryProvider.notifier).updateQuery(scannedCode);
                      setState(() {});
                    }
                  },
                ),
                const SizedBox(height: 10),
                GlassPillTabs<String>(
                  wrapInTrack: false,
                  selectedValue: _filterType,
                  onSelected: (val) => setState(() => _filterType = val),
                  items: const [
                    GlassTabItem(value: 'ALL', label: 'Tất cả'),
                    GlassTabItem(
                      value: 'LOW_STOCK',
                      label: 'Cảnh báo tồn ít',
                      dotColor: AppTheme.error,
                    ),
                    GlassTabItem(
                      value: 'EXPIRING',
                      label: 'Cận date / Hết hạn',
                      dotColor: AppTheme.solarGoldDeep,
                    ),
                    GlassTabItem(
                      value: 'OLD_STOCK',
                      label: 'Tồn lâu (>60 ngày)',
                      dotColor: AppTheme.obsidian,
                    ),
                  ],
                ),
              ],
            ),
          ),

          // 2. PRODUCT GLASS CARDS LIST
          Expanded(
            child: productsState.when(
              loading: () => const Center(child: CircularProgressIndicator()),
              error: (err, _) => CommonErrorWidget(
                error: err,
                onRetry: () => ref.invalidate(productListProvider),
              ),
              data: (allProducts) {
                final products = allProducts.where((p) {
                  if (_filterType == 'LOW_STOCK') {
                    return p.stockQuantity <= p.minStockLevel;
                  }
                  if (_filterType == 'EXPIRING') {
                    return p.isExpired || p.isExpiringSoon;
                  }
                  if (_filterType == 'OLD_STOCK') {
                    return p.isOldStock;
                  }
                  return true;
                }).toList();

                if (products.isEmpty) {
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
                                Icons.inventory_2_outlined,
                                size: 30,
                                color: AppTheme.obsidian,
                              ),
                            ),
                            const SizedBox(height: 14),
                            const Text(
                              'Không tìm thấy sản phẩm nào',
                              style: TextStyle(
                                fontSize: 16,
                                fontWeight: FontWeight.w700,
                                color: AppTheme.textPrimary,
                              ),
                            ),
                            const SizedBox(height: 6),
                            Text(
                              _filterType == 'LOW_STOCK'
                                  ? 'Hiện không có sản phẩm nào chạm ngưỡng tồn kho tối thiểu.'
                                  : (_filterType == 'EXPIRING'
                                      ? 'Tuyệt vời! Không có sản phẩm nào cận date hoặc quá hạn.'
                                      : (_filterType == 'OLD_STOCK'
                                          ? 'Không có mặt hàng nào lưu kho trên 60 ngày.'
                                          : 'Thử thay đổi từ khóa hoặc thêm mới sản phẩm vào kho.')),
                              textAlign: TextAlign.center,
                              style: const TextStyle(fontSize: 13, color: AppTheme.textSecondary),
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
                  onRefresh: () async => ref.invalidate(productListProvider),
                  child: ListView.separated(
                    padding: const EdgeInsets.fromLTRB(14, 6, 14, 96),
                    itemCount: products.length,
                    separatorBuilder: (_, _) => const SizedBox(height: 10),
                    itemBuilder: (context, index) {
                      final product = products[index];
                      final isLowStock = product.stockQuantity <= product.minStockLevel;
                      final isOutOfStock = product.stockQuantity <= 0;

                      return GlassCard(
                        padding: const EdgeInsets.all(14),
                        customBorderColor: isLowStock
                            ? AppTheme.error.withValues(alpha: 0.45)
                            : null,
                        onTap: () {
                          showModalBottomSheet(
                            context: context,
                            isScrollControlled: true,
                            backgroundColor: Colors.transparent,
                            builder: (_) => AddProductBottomSheet(existingProduct: product),
                          );
                        },
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Row(
                              crossAxisAlignment: CrossAxisAlignment.start,
                              children: [
                                // Thumbnail / Initial Avatar
                                Container(
                                  width: 52,
                                  height: 52,
                                  decoration: BoxDecoration(
                                    color: AppTheme.obsidian,
                                    borderRadius: BorderRadius.circular(15),
                                    border: Border.all(
                                      color: Colors.white.withValues(alpha: 0.85),
                                      width: 1.2,
                                    ),
                                  ),
                                  child: ClipRRect(
                                    borderRadius: BorderRadius.circular(14),
                                    child: (product.imageUrl != null &&
                                            product.imageUrl!.isNotEmpty)
                                        ? Image.network(
                                            ApiConstants.resolveImageUrl(product.imageUrl),
                                            fit: BoxFit.cover,
                                            errorBuilder: (_, _, _) => Center(
                                              child: Text(
                                                product.name.isNotEmpty
                                                    ? product.name.substring(0, 1).toUpperCase()
                                                    : 'P',
                                                style: const TextStyle(
                                                  color: AppTheme.solarGold,
                                                  fontSize: 20,
                                                  fontWeight: FontWeight.w800,
                                                ),
                                              ),
                                            ),
                                          )
                                        : Center(
                                            child: Text(
                                              product.name.isNotEmpty
                                                  ? product.name.substring(0, 1).toUpperCase()
                                                  : 'P',
                                              style: const TextStyle(
                                                color: AppTheme.solarGold,
                                                fontSize: 20,
                                                fontWeight: FontWeight.w800,
                                              ),
                                            ),
                                          ),
                                  ),
                                ),
                                const SizedBox(width: 12),

                                // Overflow-safe Product Name + SKU + Shelf-life badge
                                Expanded(
                                  child: Column(
                                    crossAxisAlignment: CrossAxisAlignment.start,
                                    children: [
                                      Text(
                                        product.name,
                                        style: const TextStyle(
                                          fontWeight: FontWeight.w700,
                                          fontSize: 15,
                                          color: AppTheme.textPrimary,
                                          height: 1.25,
                                        ),
                                        maxLines: 2,
                                        overflow: TextOverflow.ellipsis,
                                      ),
                                      const SizedBox(height: 6),
                                      Row(
                                        children: [
                                          Flexible(
                                            child: Container(
                                              padding: const EdgeInsets.symmetric(
                                                horizontal: 8,
                                                vertical: 3,
                                              ),
                                              decoration: BoxDecoration(
                                                color: Colors.white.withValues(alpha: 0.78),
                                                borderRadius: BorderRadius.circular(999),
                                                border: Border.all(color: Colors.white),
                                              ),
                                              child: Text(
                                                'SKU: ${product.sku}',
                                                style: const TextStyle(
                                                  color: AppTheme.textSecondary,
                                                  fontSize: 11,
                                                  fontWeight: FontWeight.w700,
                                                ),
                                                maxLines: 1,
                                                overflow: TextOverflow.ellipsis,
                                              ),
                                            ),
                                          ),
                                        ],
                                      ),
                                      const SizedBox(height: 5),
                                      Row(
                                        children: [
                                          Flexible(child: _buildShelfLifeBadge(product)),
                                        ],
                                      ),
                                    ],
                                  ),
                                ),
                                const SizedBox(width: 8),

                                // Circular Frosted QR & Delete Buttons
                                Row(
                                  mainAxisSize: MainAxisSize.min,
                                  children: [
                                    GlassCircleButton(
                                      size: 34,
                                      icon: Icons.qr_code_2_rounded,
                                      tooltip: 'In tem mã vạch',
                                      onTap: () => _showPrintBarcodeDialog(context, product),
                                    ),
                                    if (isAdmin) ...[
                                      const SizedBox(width: 6),
                                      GlassCircleButton(
                                        size: 34,
                                        icon: Icons.delete_outline_rounded,
                                        iconColor: AppTheme.error,
                                        tooltip: 'Xóa sản phẩm',
                                        onTap: () {
                                          showDialog(
                                            context: context,
                                            builder: (ctx) => AlertDialog(
                                              title: const Text('Xác nhận xóa'),
                                              content: Text(
                                                'Bạn có chắc chắn muốn xóa "${product.name}" khỏi danh mục kho?',
                                              ),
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
                                                    if (product.id != null) {
                                                      ref
                                                          .read(productListProvider.notifier)
                                                          .deleteProduct(product.id!);
                                                    }
                                                  },
                                                  child: const Text('Xóa vĩnh viễn'),
                                                ),
                                              ],
                                            ),
                                          );
                                        },
                                      ),
                                    ],
                                  ],
                                ),
                              ],
                            ),

                            const SizedBox(height: 12),

                            // Inner Milky Footer Strip: Selling Price + Profit Margin + Stock Capsule
                            GlassCard(
                              variant: GlassCardVariant.milky,
                              borderRadius: 14,
                              padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 9),
                              child: Row(
                                children: [
                                  Expanded(
                                    child: Column(
                                      crossAxisAlignment: CrossAxisAlignment.start,
                                      children: [
                                        Row(
                                          children: [
                                            Flexible(
                                              child: FittedBox(
                                                fit: BoxFit.scaleDown,
                                                alignment: Alignment.centerLeft,
                                                child: Text(
                                                  '${currencyFormat.format(product.price)}đ',
                                                  style: const TextStyle(
                                                    fontSize: 16,
                                                    fontWeight: FontWeight.w800,
                                                    color: AppTheme.textPrimary,
                                                  ),
                                                ),
                                              ),
                                            ),
                                            const SizedBox(width: 6),
                                            GlassStatusPill(
                                              label:
                                                  'Lãi +${product.profitMarginPercent.toStringAsFixed(0)}%',
                                              tone: GlassPillTone.mint,
                                            ),
                                          ],
                                        ),
                                        const SizedBox(height: 2),
                                        Text(
                                          'Giá vốn: ${currencyFormat.format(product.costPrice)}đ',
                                          style: const TextStyle(
                                            fontSize: 11,
                                            color: AppTheme.textSecondary,
                                          ),
                                          maxLines: 1,
                                          overflow: TextOverflow.ellipsis,
                                        ),
                                      ],
                                    ),
                                  ),
                                  const SizedBox(width: 8),
                                  GlassStatusPill(
                                    label: isOutOfStock
                                        ? 'Hết hàng'
                                        : (isLowStock
                                            ? 'Tồn: ${product.stockQuantity} (Min: ${product.minStockLevel})'
                                            : 'Tồn: ${product.stockQuantity}'),
                                    tone: isOutOfStock
                                        ? GlassPillTone.coral
                                        : (isLowStock
                                            ? GlassPillTone.gold
                                            : GlassPillTone.obsidian),
                                  ),
                                ],
                              ),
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
}
