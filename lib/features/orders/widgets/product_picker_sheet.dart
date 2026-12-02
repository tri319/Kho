import 'dart:async';
import 'dart:ui';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:intl/intl.dart';
import '../../../core/providers/paginated_list_state.dart';
import '../../../core/providers/repository_providers.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../../../core/widgets/paginated_list_footer.dart';
import '../../../data/models/paged_result_model.dart';
import '../../../data/models/product_model.dart';

void showProductPickerSheet({
  required BuildContext context,
  required NumberFormat currencyFormat,
  required ValueChanged<ProductModel> onProductSelected,
}) {
  showModalBottomSheet(
    context: context,
    isScrollControlled: true,
    backgroundColor: Colors.transparent,
    builder: (ctx) {
      return DraggableScrollableSheet(
        expand: false,
        initialChildSize: 0.72,
        maxChildSize: 0.92,
        builder: (_, controller) => _ProductPickerSheetContent(
          scrollController: controller,
          currencyFormat: currencyFormat,
          onProductSelected: (p) {
            onProductSelected(p);
            Navigator.pop(ctx);
          },
        ),
      );
    },
  );
}

class _ProductPickerSheetContent extends ConsumerStatefulWidget {
  final ScrollController scrollController;
  final NumberFormat currencyFormat;
  final ValueChanged<ProductModel> onProductSelected;

  const _ProductPickerSheetContent({
    required this.scrollController,
    required this.currencyFormat,
    required this.onProductSelected,
  });

  @override
  ConsumerState<_ProductPickerSheetContent> createState() => _ProductPickerSheetContentState();
}

class _ProductPickerSheetContentState extends ConsumerState<_ProductPickerSheetContent> {
  final TextEditingController _searchController = TextEditingController();
  Timer? _debounce;

  PagedResult<ProductModel>? _pagedResult;
  bool _isLoading = true;
  bool _isLoadingMore = false;
  String? _errorMessage;

  @override
  void initState() {
    super.initState();
    widget.scrollController.addListener(_onScroll);
    _loadFirstPage();
  }

  @override
  void dispose() {
    _debounce?.cancel();
    widget.scrollController.removeListener(_onScroll);
    _searchController.dispose();
    super.dispose();
  }

  void _onScroll() {
    handleInfiniteScrollNotification(widget.scrollController, _loadMore);
  }

  Future<void> _loadFirstPage() async {
    setState(() {
      _isLoading = true;
      _errorMessage = null;
    });
    try {
      final res = await ref.read(productRepositoryProvider).getProductsPaged(
            page: 1,
            pageSize: 20,
            search: _searchController.text.trim(),
            stockStatus: 'sellable',
            sortBy: 'name_asc',
          );
      if (mounted) {
        setState(() {
          _pagedResult = res;
          _isLoading = false;
        });
      }
    } catch (e) {
      if (mounted) {
        setState(() {
          _errorMessage = e.toString().replaceFirst('Exception: ', '');
          _isLoading = false;
        });
      }
    }
  }

  Future<void> _loadMore() async {
    final current = _pagedResult;
    if (current == null || _isLoadingMore || !current.hasNextPage) return;

    setState(() => _isLoadingMore = true);
    try {
      final next = await ref.read(productRepositoryProvider).getProductsPaged(
            page: current.page + 1,
            pageSize: current.pageSize,
            search: _searchController.text.trim(),
            stockStatus: 'sellable',
            sortBy: 'name_asc',
          );
      if (mounted) {
        setState(() {
          _pagedResult = current.appendPage(next, (p) => p.id);
          _isLoadingMore = false;
        });
      }
    } catch (_) {
      if (mounted) setState(() => _isLoadingMore = false);
    }
  }

  void _onSearchChanged(String _) {
    _debounce?.cancel();
    _debounce = Timer(const Duration(milliseconds: 350), _loadFirstPage);
    setState(() {});
  }

  @override
  Widget build(BuildContext context) {
    final products = _pagedResult?.items ?? const <ProductModel>[];

    return ClipRRect(
      borderRadius: const BorderRadius.vertical(top: Radius.circular(28)),
      child: BackdropFilter(
        filter: ImageFilter.blur(sigmaX: 20, sigmaY: 20),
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
          child: Column(
            children: [
              const SizedBox(height: 12),
              Container(
                width: 40,
                height: 4,
                decoration: BoxDecoration(
                  color: AppTheme.textTertiary.withValues(alpha: 0.5),
                  borderRadius: BorderRadius.circular(999),
                ),
              ),
              const Padding(
                padding: EdgeInsets.fromLTRB(16, 12, 16, 8),
                child: Text(
                  'Chọn sản phẩm thêm vào đơn',
                  style: TextStyle(
                    fontSize: 17,
                    fontWeight: FontWeight.w800,
                    color: AppTheme.textPrimary,
                  ),
                ),
              ),
              Padding(
                padding: const EdgeInsets.fromLTRB(14, 0, 14, 10),
                child: GlassSearchBar(
                  controller: _searchController,
                  hintText: 'Tìm nhanh tên hoặc mã SKU trên Server...',
                  onChanged: _onSearchChanged,
                  onClear: () {
                    _debounce?.cancel();
                    _searchController.clear();
                    setState(() {});
                    _loadFirstPage();
                  },
                ),
              ),
              Expanded(
                child: _isLoading
                    ? const Center(child: CircularProgressIndicator())
                    : _errorMessage != null
                        ? Center(
                            child: Padding(
                              padding: const EdgeInsets.all(24.0),
                              child: Column(
                                mainAxisSize: MainAxisSize.min,
                                children: [
                                  const Icon(Icons.wifi_off_rounded, color: AppTheme.error, size: 36),
                                  const SizedBox(height: 8),
                                  Text(
                                    _errorMessage!,
                                    textAlign: TextAlign.center,
                                    style: const TextStyle(color: AppTheme.error),
                                  ),
                                  const SizedBox(height: 10),
                                  ElevatedButton(
                                    onPressed: _loadFirstPage,
                                    child: const Text('Thử lại'),
                                  ),
                                ],
                              ),
                            ),
                          )
                        : products.isEmpty
                            ? const Center(child: Text('Không có sản phẩm còn hàng nào khớp từ khóa.'))
                            : ListView.separated(
                                controller: widget.scrollController,
                                padding: const EdgeInsets.fromLTRB(14, 0, 14, 24),
                                itemCount: products.length + 1,
                                separatorBuilder: (_, _) => const SizedBox(height: 8),
                                itemBuilder: (_, index) {
                                  if (index == products.length) {
                                    return PaginatedListFooter(
                                      isLoadingMore: _isLoadingMore,
                                      hasNextPage: _pagedResult?.hasNextPage ?? false,
                                      loadedCount: products.length,
                                      totalCount: _pagedResult?.totalCount ?? products.length,
                                      onRetry: _loadMore,
                                    );
                                  }
                                  final p = products[index];
                                  return GlassCard(
                                    variant: GlassCardVariant.milky,
                                    borderRadius: 16,
                                    padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 10),
                                    onTap: () => widget.onProductSelected(p),
                                    child: Row(
                                      children: [
                                        Container(
                                          width: 40,
                                          height: 40,
                                          decoration: const BoxDecoration(
                                            color: AppTheme.obsidian,
                                            shape: BoxShape.circle,
                                          ),
                                          child: Center(
                                            child: Text(
                                              p.name.isNotEmpty ? p.name.substring(0, 1).toUpperCase() : 'P',
                                              style: const TextStyle(
                                                color: AppTheme.solarGold,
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
                                                p.name,
                                                style: const TextStyle(
                                                  fontWeight: FontWeight.w700,
                                                  fontSize: 14,
                                                  color: AppTheme.textPrimary,
                                                ),
                                                maxLines: 1,
                                                overflow: TextOverflow.ellipsis,
                                              ),
                                              Text(
                                                '${p.sku} • ${widget.currencyFormat.format(p.price)}đ • Tồn: ${p.stockQuantity}',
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
                                        Container(
                                          width: 32,
                                          height: 32,
                                          decoration: const BoxDecoration(
                                            color: AppTheme.solarGold,
                                            shape: BoxShape.circle,
                                          ),
                                          child: const Icon(
                                            Icons.add_rounded,
                                            color: AppTheme.obsidian,
                                            size: 18,
                                          ),
                                        ),
                                      ],
                                    ),
                                  );
                                },
                              ),
              ),
            ],
          ),
        ),
      ),
    );
  }
}
