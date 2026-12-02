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
import '../../../data/models/customer_model.dart';
import '../../../data/models/paged_result_model.dart';

class CustomerSelectorCard extends ConsumerWidget {
  final AsyncValue<List<CustomerModel>> asyncCustomers;
  final CustomerModel? selectedCustomer;
  final TextEditingController addressController;
  final TextEditingController paidAmountController;
  final String selectedStatus;
  final bool payInFull;
  final double totalAmount;
  final NumberFormat currencyFormat;
  final VoidCallback onRetryCustomers;
  final ValueChanged<CustomerModel?> onCustomerChanged;
  final ValueChanged<String> onStatusChanged;
  final ValueChanged<bool> onPayInFullChanged;
  final VoidCallback onPaidAmountChanged;

  const CustomerSelectorCard({
    super.key,
    required this.asyncCustomers,
    required this.selectedCustomer,
    required this.addressController,
    required this.paidAmountController,
    required this.selectedStatus,
    required this.payInFull,
    required this.totalAmount,
    required this.currencyFormat,
    required this.onRetryCustomers,
    required this.onCustomerChanged,
    required this.onStatusChanged,
    required this.onPayInFullChanged,
    required this.onPaidAmountChanged,
  });

  void _openPagedCustomerSearch(BuildContext context) {
    showModalBottomSheet(
      context: context,
      isScrollControlled: true,
      backgroundColor: Colors.transparent,
      builder: (ctx) => DraggableScrollableSheet(
        expand: false,
        initialChildSize: 0.7,
        maxChildSize: 0.9,
        builder: (_, controller) => _PagedCustomerSearchSheet(
          scrollController: controller,
          onSelect: (customer) {
            onCustomerChanged(customer);
            Navigator.pop(ctx);
          },
        ),
      ),
    );
  }

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    return GlassCard(
      padding: const EdgeInsets.all(16),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          asyncCustomers.when(
            loading: () => const LinearProgressIndicator(),
            error: (_, _) => Row(
              children: [
                const Icon(Icons.wifi_off_rounded, color: AppTheme.error, size: 18),
                const SizedBox(width: 6),
                const Expanded(
                  child: Text(
                    'Không thể tải khách hàng (lỗi kết nối máy chủ)',
                    style: TextStyle(color: AppTheme.error, fontSize: 13),
                  ),
                ),
                TextButton(
                  onPressed: onRetryCustomers,
                  child: const Text('Thử lại'),
                ),
              ],
            ),
            data: (customers) {
              final mergedCustomers = List<CustomerModel>.from(customers);
              if (selectedCustomer != null &&
                  !mergedCustomers.any((c) => c.id == selectedCustomer!.id)) {
                mergedCustomers.insert(0, selectedCustomer!);
              }
              final effectiveSelected = selectedCustomer == null
                  ? null
                  : mergedCustomers.where((c) => c.id == selectedCustomer!.id).firstOrNull;

              return Row(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Expanded(
                    child: DropdownButtonFormField<CustomerModel>(
                      key: ValueKey(effectiveSelected?.id),
                      isExpanded: true,
                      decoration: const InputDecoration(
                        labelText: 'Chọn khách hàng *',
                        prefixIcon: Icon(Icons.person_outline_rounded),
                      ),
                      initialValue: effectiveSelected,
                      items: mergedCustomers.map((c) {
                        return DropdownMenuItem(
                          value: c,
                          child: Text(
                            '${c.name} - ${c.phone}',
                            overflow: TextOverflow.ellipsis,
                            maxLines: 1,
                          ),
                        );
                      }).toList(),
                      onChanged: onCustomerChanged,
                    ),
                  ),
                  const SizedBox(width: 8),
                  Padding(
                    padding: const EdgeInsets.only(top: 6),
                    child: GlassCircleButton(
                      size: 42,
                      icon: Icons.search_rounded,
                      tooltip: 'Tìm kiếm khách hàng trên Server',
                      onTap: () => _openPagedCustomerSearch(context),
                    ),
                  ),
                ],
              );
            },
          ),
          const SizedBox(height: 12),
          TextFormField(
            controller: addressController,
            maxLines: 2,
            decoration: const InputDecoration(
              labelText: 'Địa chỉ giao hàng',
              prefixIcon: Icon(Icons.local_shipping_outlined),
            ),
          ),
          const SizedBox(height: 12),
          DropdownButtonFormField<String>(
            key: ValueKey(selectedStatus),
            isExpanded: true,
            decoration: const InputDecoration(
              labelText: 'Trạng thái đơn',
              prefixIcon: Icon(Icons.flag_outlined),
            ),
            initialValue: selectedStatus,
            items: const [
              DropdownMenuItem(value: 'PENDING', child: Text('Chờ xử lý (PENDING)')),
              DropdownMenuItem(value: 'COMPLETED', child: Text('Hoàn thành (COMPLETED)')),
            ],
            onChanged: (val) {
              if (val != null) onStatusChanged(val);
            },
          ),
          const SizedBox(height: 12),
          GlassCard(
            variant: GlassCardVariant.milky,
            borderRadius: 16,
            padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 6),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                SwitchListTile(
                  contentPadding: EdgeInsets.zero,
                  title: const Text(
                    'Khách thanh toán đủ 100%',
                    style: TextStyle(
                      fontWeight: FontWeight.w700,
                      fontSize: 13.5,
                      color: AppTheme.textPrimary,
                    ),
                  ),
                  subtitle: Text(
                    payInFull
                        ? 'Không phát sinh công nợ'
                        : 'Cho phép trả trước một phần hoặc ghi nợ',
                    style: const TextStyle(fontSize: 11.5, color: AppTheme.textSecondary),
                  ),
                  value: payInFull,
                  activeThumbColor: AppTheme.solarGold,
                  activeTrackColor: AppTheme.obsidian,
                  onChanged: onPayInFullChanged,
                ),
                if (!payInFull) ...[
                  const SizedBox(height: 6),
                  TextFormField(
                    controller: paidAmountController,
                    keyboardType: TextInputType.number,
                    decoration: const InputDecoration(
                      labelText: 'Số tiền khách trả trước (đ)',
                      prefixIcon: Icon(Icons.payments_outlined),
                    ),
                    onChanged: (_) => onPaidAmountChanged(),
                  ),
                  const SizedBox(height: 8),
                  Builder(
                    builder: (_) {
                      final paid = (double.tryParse(paidAmountController.text.trim()) ?? 0.0)
                          .clamp(0.0, totalAmount);
                      final debt = (totalAmount - paid).clamp(0.0, double.infinity);
                      return Padding(
                        padding: const EdgeInsets.only(bottom: 6),
                        child: Text(
                          'Ghi nhận công nợ khách hàng: ${currencyFormat.format(debt)}đ',
                          style: const TextStyle(
                            color: AppTheme.error,
                            fontWeight: FontWeight.w700,
                            fontSize: 12.5,
                          ),
                        ),
                      );
                    },
                  ),
                ],
              ],
            ),
          ),
        ],
      ),
    );
  }
}

class _PagedCustomerSearchSheet extends ConsumerStatefulWidget {
  final ScrollController scrollController;
  final ValueChanged<CustomerModel> onSelect;

  const _PagedCustomerSearchSheet({
    required this.scrollController,
    required this.onSelect,
  });

  @override
  ConsumerState<_PagedCustomerSearchSheet> createState() => _PagedCustomerSearchSheetState();
}

class _PagedCustomerSearchSheetState extends ConsumerState<_PagedCustomerSearchSheet> {
  final TextEditingController _searchController = TextEditingController();
  Timer? _debounce;
  PagedResult<CustomerModel>? _result;
  bool _isLoading = true;
  bool _isLoadingMore = false;
  String? _error;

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
      _error = null;
    });
    try {
      final res = await ref.read(customerRepositoryProvider).getCustomersPaged(
            page: 1,
            pageSize: 20,
            search: _searchController.text.trim(),
          );
      if (mounted) {
        setState(() {
          _result = res;
          _isLoading = false;
        });
      }
    } catch (e) {
      if (mounted) {
        setState(() {
          _error = e.toString().replaceFirst('Exception: ', '');
          _isLoading = false;
        });
      }
    }
  }

  Future<void> _loadMore() async {
    final cur = _result;
    if (cur == null || _isLoadingMore || !cur.hasNextPage) return;
    setState(() => _isLoadingMore = true);
    try {
      final next = await ref.read(customerRepositoryProvider).getCustomersPaged(
            page: cur.page + 1,
            pageSize: cur.pageSize,
            search: _searchController.text.trim(),
          );
      if (mounted) {
        setState(() {
          _result = cur.appendPage(next, (c) => c.id);
          _isLoadingMore = false;
        });
      }
    } catch (_) {
      if (mounted) setState(() => _isLoadingMore = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final customers = _result?.items ?? const <CustomerModel>[];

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
                  'Tìm & Chọn khách hàng',
                  style: TextStyle(fontSize: 17, fontWeight: FontWeight.w800, color: AppTheme.textPrimary),
                ),
              ),
              Padding(
                padding: const EdgeInsets.fromLTRB(14, 0, 14, 10),
                child: GlassSearchBar(
                  controller: _searchController,
                  hintText: 'Nhập tên, số điện thoại hoặc email...',
                  onChanged: (_) {
                    _debounce?.cancel();
                    _debounce = Timer(const Duration(milliseconds: 350), _loadFirstPage);
                    setState(() {});
                  },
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
                    : _error != null
                        ? Center(
                            child: Column(
                              mainAxisSize: MainAxisSize.min,
                              children: [
                                Text(_error!, style: const TextStyle(color: AppTheme.error)),
                                TextButton(onPressed: _loadFirstPage, child: const Text('Thử lại')),
                              ],
                            ),
                          )
                        : customers.isEmpty
                            ? const Center(child: Text('Không tìm thấy khách hàng nào.'))
                            : ListView.separated(
                                controller: widget.scrollController,
                                padding: const EdgeInsets.fromLTRB(14, 0, 14, 24),
                                itemCount: customers.length + 1,
                                separatorBuilder: (_, _) => const SizedBox(height: 8),
                                itemBuilder: (_, index) {
                                  if (index == customers.length) {
                                    return PaginatedListFooter(
                                      isLoadingMore: _isLoadingMore,
                                      hasNextPage: _result?.hasNextPage ?? false,
                                      loadedCount: customers.length,
                                      totalCount: _result?.totalCount ?? customers.length,
                                      onRetry: _loadMore,
                                    );
                                  }
                                  final c = customers[index];
                                  return GlassCard(
                                    variant: GlassCardVariant.milky,
                                    borderRadius: 16,
                                    padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 10),
                                    onTap: () => widget.onSelect(c),
                                    child: Row(
                                      children: [
                                        CircleAvatar(
                                          radius: 18,
                                          backgroundColor: AppTheme.obsidian,
                                          child: Text(
                                            c.name.isNotEmpty ? c.name.substring(0, 1).toUpperCase() : 'K',
                                            style: const TextStyle(color: AppTheme.solarGold, fontWeight: FontWeight.w800),
                                          ),
                                        ),
                                        const SizedBox(width: 12),
                                        Expanded(
                                          child: Column(
                                            crossAxisAlignment: CrossAxisAlignment.start,
                                            children: [
                                              Text(c.name, style: const TextStyle(fontWeight: FontWeight.w700)),
                                              Text(
                                                c.phone,
                                                style: const TextStyle(fontSize: 12, color: AppTheme.textSecondary),
                                              ),
                                            ],
                                          ),
                                        ),
                                        const Icon(Icons.chevron_right_rounded, color: AppTheme.textSecondary),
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
