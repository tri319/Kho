import 'dart:async';
import 'dart:ui';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:intl/intl.dart';
import '../../../core/providers/paginated_list_state.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/barcode_scanner_screen.dart';
import '../../../core/widgets/common_error_widget.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../../../core/widgets/paginated_list_footer.dart';
import '../../../data/models/product_model.dart';
import '../../auth/providers/auth_provider.dart';
import '../providers/product_provider.dart';
import '../widgets/add_product_bottom_sheet.dart';
import '../widgets/product_ai_advisor_bottom_sheet.dart';
import '../widgets/product_card.dart';
import '../widgets/product_facebook_post_sheet.dart';

class ProductListScreen extends ConsumerStatefulWidget {
  const ProductListScreen({super.key});

  @override
  ConsumerState<ProductListScreen> createState() => _ProductListScreenState();
}

class _ProductListScreenState extends ConsumerState<ProductListScreen> {
  final TextEditingController _searchController = TextEditingController();
  final ScrollController _scrollController = ScrollController();
  Timer? _searchDebounce;
  String _filterType = 'ALL'; // 'ALL', 'LOW_STOCK', 'EXPIRING', 'OLD_STOCK'
  int? _customExpiryDays;
  int? _customAgeDays;
  DateTimeRange? _dateRange;
  String _dateField = 'expiry'; // 'expiry' | 'created'
  String _sortBy = 'default';

  @override
  void initState() {
    super.initState();
    _scrollController.addListener(() {
      handleInfiniteScrollNotification(
        _scrollController,
        () => ref.read(pagedProductListProvider.notifier).loadMore(),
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

  bool get _hasCustomFilter =>
      _customExpiryDays != null ||
      _customAgeDays != null ||
      _dateRange != null ||
      _sortBy != 'default';

  ProductListFilter _buildBackendFilter() {
    final mappedStatus = switch (_filterType) {
      'LOW_STOCK' => 'low_stock_all',
      'EXPIRING' => 'expiring',
      'OLD_STOCK' => 'old_stock',
      _ => 'all',
    };

    return ProductListFilter(
      search: _searchController.text.trim(),
      stockStatus: mappedStatus,
      expiryWithinDays: _customExpiryDays,
      stockAgeOverDays: _customAgeDays,
      expiryFrom: _dateField == 'expiry' ? _dateRange?.start : null,
      expiryTo: _dateField == 'expiry' ? _dateRange?.end : null,
      createdFrom: _dateField == 'created' ? _dateRange?.start : null,
      createdTo: _dateField == 'created' ? _dateRange?.end : null,
      sortBy: _sortBy,
    );
  }

  void _applyServerFilters() {
    ref.read(pagedProductListProvider.notifier).applyFilter(_buildBackendFilter());
  }

  void _onSearchChanged(String _) {
    _searchDebounce?.cancel();
    _searchDebounce = Timer(const Duration(milliseconds: 350), _applyServerFilters);
    setState(() {});
  }

  void _resetAllFilters() {
    setState(() {
      _filterType = 'ALL';
      _customExpiryDays = null;
      _customAgeDays = null;
      _dateRange = null;
      _dateField = 'expiry';
      _sortBy = 'default';
    });
    _applyServerFilters();
  }

  String _buildFilterSummaryText() {
    final parts = <String>[];
    if (_searchController.text.trim().isNotEmpty) {
      parts.add('Từ khóa "${_searchController.text.trim()}"');
    }
    if (_filterType == 'LOW_STOCK') parts.add('Cảnh báo tồn ít');
    if (_filterType == 'EXPIRING') parts.add('Cận date / Hết hạn');
    if (_filterType == 'OLD_STOCK') parts.add('Tồn lâu (>60 ngày)');
    if (_customExpiryDays != null) {
      parts.add('Hạn sử dụng <= $_customExpiryDays ngày');
    }
    if (_customAgeDays != null) parts.add('Tồn kho > $_customAgeDays ngày');
    if (_dateRange != null) {
      final df = DateFormat('dd/MM/yyyy');
      final label = _dateField == 'expiry' ? 'HSD' : 'Ngày nhập';
      parts.add(
        '$label: ${df.format(_dateRange!.start)} - ${df.format(_dateRange!.end)}',
      );
    }
    return parts.isEmpty ? 'Tất cả sản phẩm' : parts.join(' • ');
  }

  void _openCustomFilterSheet() {
    final expCtrl = TextEditingController(
      text: _customExpiryDays?.toString() ?? '',
    );
    final ageCtrl = TextEditingController(
      text: _customAgeDays?.toString() ?? '',
    );
    String tempDateField = _dateField;
    DateTimeRange? tempRange = _dateRange;
    String tempSortBy = _sortBy;

    showModalBottomSheet(
      context: context,
      isScrollControlled: true,
      backgroundColor: Colors.transparent,
      builder: (ctx) => StatefulBuilder(
        builder: (ctx, setSheetState) => ClipRRect(
          borderRadius: const BorderRadius.vertical(
            top: Radius.circular(AppTheme.sheetRadius),
          ),
          child: BackdropFilter(
            filter: ImageFilter.blur(sigmaX: 18, sigmaY: 18),
            child: Container(
              padding: EdgeInsets.fromLTRB(
                16,
                16,
                16,
                MediaQuery.of(ctx).viewInsets.bottom + 24,
              ),
              decoration: BoxDecoration(
                color: AppTheme.warmSurface.withValues(alpha: 0.94),
                borderRadius: const BorderRadius.vertical(
                  top: Radius.circular(AppTheme.sheetRadius),
                ),
                border: Border.all(color: Colors.white, width: 1.1),
              ),
              child: SingleChildScrollView(
            child: Column(
              mainAxisSize: MainAxisSize.min,
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Row(
                  mainAxisAlignment: MainAxisAlignment.spaceBetween,
                  children: [
                    const Text(
                      'Tùy chỉnh bộ lọc sản phẩm',
                      style: TextStyle(
                        fontSize: 16,
                        fontWeight: FontWeight.w800,
                        color: AppTheme.obsidian,
                      ),
                    ),
                    TextButton(
                      onPressed: () {
                        Navigator.pop(ctx);
                        _resetAllFilters();
                      },
                      child: const Text('Đặt lại'),
                    ),
                  ],
                ),
                const SizedBox(height: 10),
                Row(
                  children: [
                    Expanded(
                      child: TextField(
                        controller: expCtrl,
                        keyboardType: TextInputType.number,
                        decoration: InputDecoration(
                          labelText: 'Hạn <= (ngày)',
                          hintText: 'VD: 15',
                          filled: true,
                          fillColor: Colors.white.withValues(alpha: 0.85),
                          border: OutlineInputBorder(
                            borderRadius: BorderRadius.circular(12),
                          ),
                        ),
                      ),
                    ),
                    const SizedBox(width: 10),
                    Expanded(
                      child: TextField(
                        controller: ageCtrl,
                        keyboardType: TextInputType.number,
                        decoration: InputDecoration(
                          labelText: 'Tồn > (ngày)',
                          hintText: 'VD: 90',
                          filled: true,
                          fillColor: Colors.white.withValues(alpha: 0.85),
                          border: OutlineInputBorder(
                            borderRadius: BorderRadius.circular(12),
                          ),
                        ),
                      ),
                    ),
                  ],
                ),
                const SizedBox(height: 12),
                Row(
                  children: [
                    Expanded(
                      child: DropdownButtonFormField<String>(
                        initialValue: tempDateField,
                        decoration: InputDecoration(
                          labelText: 'Lọc theo ngày',
                          filled: true,
                          fillColor: Colors.white.withValues(alpha: 0.85),
                          border: OutlineInputBorder(
                            borderRadius: BorderRadius.circular(12),
                          ),
                        ),
                        items: const [
                          DropdownMenuItem(
                            value: 'expiry',
                            child: Text('Hạn sử dụng'),
                          ),
                          DropdownMenuItem(
                            value: 'created',
                            child: Text('Ngày nhập kho'),
                          ),
                        ],
                        onChanged: (v) {
                          if (v != null) {
                            setSheetState(() => tempDateField = v);
                          }
                        },
                      ),
                    ),
                    const SizedBox(width: 10),
                    Expanded(
                      child: OutlinedButton.icon(
                        style: OutlinedButton.styleFrom(
                          padding: const EdgeInsets.symmetric(vertical: 15),
                          shape: RoundedRectangleBorder(
                            borderRadius: BorderRadius.circular(12),
                          ),
                        ),
                        onPressed: () async {
                          final picked = await showDateRangePicker(
                            context: ctx,
                            firstDate: DateTime(2020),
                            lastDate: DateTime(2035),
                            initialDateRange: tempRange,
                          );
                          if (picked != null) {
                            setSheetState(() => tempRange = picked);
                          }
                        },
                        icon: const Icon(Icons.date_range_rounded, size: 18),
                        label: Text(
                          tempRange == null
                              ? 'Chọn lịch'
                              : '${DateFormat('dd/MM').format(tempRange!.start)} - ${DateFormat('dd/MM').format(tempRange!.end)}',
                          overflow: TextOverflow.ellipsis,
                        ),
                      ),
                    ),
                  ],
                ),
                const SizedBox(height: 12),
                DropdownButtonFormField<String>(
                  initialValue: tempSortBy,
                  decoration: InputDecoration(
                    labelText: 'Sắp xếp ưu tiên',
                    filled: true,
                    fillColor: Colors.white.withValues(alpha: 0.85),
                    border: OutlineInputBorder(
                      borderRadius: BorderRadius.circular(12),
                    ),
                  ),
                  items: const [
                    DropdownMenuItem(value: 'default', child: Text('Mặc định')),
                    DropdownMenuItem(
                      value: 'fefo_asc',
                      child: Text('FEFO - Hạn gần nhất'),
                    ),
                    DropdownMenuItem(
                      value: 'aging_desc',
                      child: Text('Tồn lâu nhất'),
                    ),
                    DropdownMenuItem(
                      value: 'stock_value_desc',
                      child: Text('Giá trị vốn tồn cao nhất'),
                    ),
                  ],
                  onChanged: (v) {
                    if (v != null) setSheetState(() => tempSortBy = v);
                  },
                ),
                const SizedBox(height: 16),
                SizedBox(
                  width: double.infinity,
                  child: ElevatedButton(
                    style: ElevatedButton.styleFrom(
                      backgroundColor: AppTheme.obsidian,
                      foregroundColor: AppTheme.solarGold,
                      padding: const EdgeInsets.symmetric(vertical: 14),
                      shape: RoundedRectangleBorder(
                        borderRadius: BorderRadius.circular(999),
                      ),
                    ),
                    onPressed: () {
                      setState(() {
                        _customExpiryDays = int.tryParse(expCtrl.text.trim());
                        _customAgeDays = int.tryParse(ageCtrl.text.trim());
                        _dateField = tempDateField;
                        _dateRange = tempRange;
                        _sortBy = tempSortBy;
                      });
                      Navigator.pop(ctx);
                      _applyServerFilters();
                    },
                    child: const Text(
                      'Áp dụng bộ lọc',
                      style: TextStyle(fontWeight: FontWeight.w700),
                    ),
                  ),
                ),
              ],
            ),
          ),
        ),
      ),
    ),
    ),
    );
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
                ref.read(pagedProductListProvider.notifier).deleteProductAndReload(product.id!);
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
    final pagedProductsState = ref.watch(pagedProductListProvider);
    final authState = ref.watch(authProvider);
    final isAdmin = authState.isAdmin;
    final canManageFacebook = authState.canManageEmailReports;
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
            padding: const EdgeInsets.fromLTRB(16, 4, 16, 8),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                GlassSearchBar(
                  controller: _searchController,
                  hintText: 'Tìm theo tên sản phẩm hoặc mã SKU...',
                  onChanged: _onSearchChanged,
                  onClear: () {
                    _searchDebounce?.cancel();
                    _searchController.clear();
                    setState(() {});
                    _applyServerFilters();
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
                      _searchDebounce?.cancel();
                      _searchController.text = scannedCode;
                      setState(() {});
                      _applyServerFilters();
                    }
                  },
                ),
                const SizedBox(height: 10),
                GlassPillTabs<String>(
                  wrapInTrack: false,
                  selectedValue: _filterType,
                  onSelected: (val) {
                    setState(() => _filterType = val);
                    _applyServerFilters();
                  },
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
                const SizedBox(height: 8),
                Builder(
                  builder: (context) {
                    final currentState = pagedProductsState.value;
                    final currentList = currentState?.items ?? const <ProductModel>[];
                    final totalMatched = currentState?.totalCount ?? currentList.length;
                    return Row(
                      mainAxisAlignment: MainAxisAlignment.spaceBetween,
                      children: [
                        Flexible(
                          child: Row(
                            mainAxisSize: MainAxisSize.min,
                            children: [
                              Flexible(
                                child: OutlinedButton.icon(
                                  style: OutlinedButton.styleFrom(
                                    padding: const EdgeInsets.symmetric(
                                      horizontal: 12,
                                      vertical: 8,
                                    ),
                                    backgroundColor: _hasCustomFilter
                                        ? AppTheme.amberSoft
                                        : Colors.white.withValues(alpha: 0.92),
                                    shape: RoundedRectangleBorder(
                                      borderRadius: BorderRadius.circular(999),
                                    ),
                                  ),
                                  onPressed: _openCustomFilterSheet,
                                  icon: const Icon(Icons.tune_rounded, size: 16),
                                  label: Text(
                                    _hasCustomFilter
                                        ? 'Đã lọc tùy chỉnh'
                                        : 'Tùy chỉnh lọc',
                                    maxLines: 1,
                                    overflow: TextOverflow.ellipsis,
                                    style: const TextStyle(
                                      fontSize: 12,
                                      fontWeight: FontWeight.w600,
                                    ),
                                  ),
                                ),
                              ),
                              if (_hasCustomFilter) ...[
                                const SizedBox(width: 4),
                                IconButton(
                                  tooltip: 'Đặt lại bộ lọc',
                                  onPressed: _resetAllFilters,
                                  icon: const Icon(
                                    Icons.restart_alt_rounded,
                                    size: 20,
                                  ),
                                ),
                              ],
                            ],
                          ),
                        ),
                        const SizedBox(width: 8),
                        Flexible(
                          child: ElevatedButton.icon(
                            style: ElevatedButton.styleFrom(
                              backgroundColor: AppTheme.obsidian,
                              foregroundColor: AppTheme.solarGold,
                              padding: const EdgeInsets.symmetric(
                                horizontal: 14,
                                vertical: 8,
                              ),
                              shape: RoundedRectangleBorder(
                                borderRadius: BorderRadius.circular(999),
                              ),
                            ),
                            onPressed: currentList.isEmpty
                                ? null
                                : () {
                                    showModalBottomSheet(
                                      context: context,
                                      isScrollControlled: true,
                                      backgroundColor: Colors.transparent,
                                      builder: (_) =>
                                          ProductAiAdvisorBottomSheet(
                                        filteredProducts: currentList,
                                        filterSummary:
                                            _buildFilterSummaryText(),
                                      ),
                                    );
                                  },
                            icon: const Icon(
                              Icons.auto_awesome_rounded,
                              size: 16,
                            ),
                            label: Text(
                              'AI ($totalMatched SP)',
                              maxLines: 1,
                              overflow: TextOverflow.ellipsis,
                              style: AppTheme.numericStyle(
                                fontSize: 12,
                                fontWeight: FontWeight.w700,
                                color: AppTheme.solarGold,
                              ),
                            ),
                          ),
                        ),
                      ],
                    );
                  },
                ),
              ],
            ),
          ),

          // 2. PRODUCT GLASS CARDS LIST (SERVER-SIDE PAGINATED & INFINITE SCROLL)
          Expanded(
            child: pagedProductsState.when(
              loading: () => const Center(child: CircularProgressIndicator()),
              error: (err, _) => CommonErrorWidget(
                error: err,
                onRetry: () => ref.invalidate(pagedProductListProvider),
              ),
              data: (pagedState) {
                final products = pagedState.items;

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
                  onRefresh: () => ref.read(pagedProductListProvider.notifier).refreshList(),
                  child: ListView.separated(
                    controller: _scrollController,
                    physics: const AlwaysScrollableScrollPhysics(),
                    padding: const EdgeInsets.fromLTRB(16, 6, 16, 96),
                    itemCount: products.length + 1,
                    separatorBuilder: (_, _) => const SizedBox(height: 10),
                    itemBuilder: (context, index) {
                      if (index == products.length) {
                        return PaginatedListFooter(
                          isLoadingMore: pagedState.isLoadingMore,
                          hasNextPage: pagedState.hasNextPage,
                          loadedCount: products.length,
                          totalCount: pagedState.totalCount,
                          errorMessage: pagedState.loadMoreError,
                          onRetry: () => ref.read(pagedProductListProvider.notifier).loadMore(),
                        );
                      }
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
                        onFacebookPost: canManageFacebook
                            ? () => showProductFacebookPostSheet(context, product)
                            : null,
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
