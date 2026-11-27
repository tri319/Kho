import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:intl/intl.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/barcode_scanner_screen.dart';
import '../../../core/widgets/common_error_widget.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../../../data/models/product_model.dart';
import '../../auth/providers/auth_provider.dart';
import '../providers/product_provider.dart';
import '../widgets/add_product_bottom_sheet.dart';
import '../widgets/product_card.dart';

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

  void _confirmDeleteProduct(BuildContext context, ProductModel product) {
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
                ref.read(productListProvider.notifier).deleteProduct(product.id!);
              }
            },
            child: const Text('Xóa vĩnh viễn'),
          ),
        ],
      ),
    );
  }

  String _emptyMessageForFilter() {
    switch (_filterType) {
      case 'LOW_STOCK':
        return 'Hiện không có sản phẩm nào chạm ngưỡng tồn kho tối thiểu.';
      case 'EXPIRING':
        return 'Tuyệt vời! Không có sản phẩm nào cận date hoặc quá hạn.';
      case 'OLD_STOCK':
        return 'Không có mặt hàng nào lưu kho trên 60 ngày.';
      default:
        return 'Thử thay đổi từ khóa hoặc thêm mới sản phẩm vào kho.';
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
                              _emptyMessageForFilter(),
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
                      return ProductCard(
                        product: product,
                        isAdmin: isAdmin,
                        currencyFormat: currencyFormat,
                        onTap: () {
                          showModalBottomSheet(
                            context: context,
                            isScrollControlled: true,
                            backgroundColor: Colors.transparent,
                            builder: (_) => AddProductBottomSheet(existingProduct: product),
                          );
                        },
                        onPrintBarcode: () => showPrintBarcodeDialog(context, product),
                        onDelete: () => _confirmDeleteProduct(context, product),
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
