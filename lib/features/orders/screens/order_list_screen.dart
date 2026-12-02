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
import '../../auth/providers/auth_provider.dart';
import '../providers/order_provider.dart';
import 'create_order_screen.dart';
import 'order_detail_screen.dart';

class OrderListScreen extends ConsumerStatefulWidget {
  const OrderListScreen({super.key});

  @override
  ConsumerState<OrderListScreen> createState() => _OrderListScreenState();
}

class _OrderListScreenState extends ConsumerState<OrderListScreen> {
  final TextEditingController _searchController = TextEditingController();
  final ScrollController _scrollController = ScrollController();
  Timer? _searchDebounce;
  String _selectedStatus = 'ALL'; // 'ALL', 'DEBT', 'PENDING', 'COMPLETED', 'CANCELLED'

  @override
  void initState() {
    super.initState();
    _scrollController.addListener(() {
      handleInfiniteScrollNotification(
        _scrollController,
        () => ref.read(pagedOrderListProvider.notifier).loadMore(),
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
    ref.read(pagedOrderListProvider.notifier).applyFilter(
          OrderListFilter(
            search: _searchController.text.trim(),
            status: _selectedStatus,
          ),
        );
  }

  void _onSearchChanged(String _) {
    _searchDebounce?.cancel();
    _searchDebounce = Timer(const Duration(milliseconds: 350), _applyServerFilters);
    setState(() {});
  }

  @override
  Widget build(BuildContext context) {
    final asyncPagedOrders = ref.watch(pagedOrderListProvider);
    final isAdmin = ref.watch(authProvider).isAdmin;
    final currencyFormat = NumberFormat('#,###', 'vi_VN');
    final dateFormat = DateFormat('dd/MM/yyyy HH:mm');

    return Scaffold(
      backgroundColor: Colors.transparent,
      floatingActionButton: GlassGoldActionButton(
        label: 'Bán hàng',
        icon: Icons.add_shopping_cart_rounded,
        onTap: () {
          Navigator.push(
            context,
            MaterialPageRoute(builder: (_) => const CreateOrderScreen()),
          );
        },
      ),
      body: Column(
        children: [
          // 1. FROSTED SEARCH & PIPELINE FILTER TABS (Matches frame_2800.png `[ All | Discovery | Proposal | ... ]`)
          Padding(
            padding: const EdgeInsets.fromLTRB(14, 4, 14, 8),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                GlassSearchBar(
                  controller: _searchController,
                  hintText: 'Tìm theo mã đơn, tên hoặc SĐT khách hàng...',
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
                  selectedValue: _selectedStatus,
                  onSelected: (val) {
                    setState(() => _selectedStatus = val);
                    _applyServerFilters();
                  },
                  items: const [
                    GlassTabItem(value: 'ALL', label: 'Tất cả'),
                    GlassTabItem(
                      value: 'DEBT',
                      label: 'Còn công nợ',
                      dotColor: AppTheme.error,
                    ),
                    GlassTabItem(
                      value: 'PENDING',
                      label: 'Chờ xử lý',
                      dotColor: AppTheme.solarGoldDeep,
                    ),
                    GlassTabItem(
                      value: 'PROCESSING',
                      label: 'Chuẩn bị',
                      dotColor: Color(0xFF1E90FF),
                    ),
                    GlassTabItem(
                      value: 'SHIPPED',
                      label: 'Đang giao',
                      dotColor: AppTheme.obsidian,
                    ),
                    GlassTabItem(
                      value: 'COMPLETED',
                      label: 'Hoàn thành',
                      dotColor: AppTheme.success,
                    ),
                    GlassTabItem(
                      value: 'CANCELLED',
                      label: 'Đã hủy',
                    ),
                  ],
                ),
                const SizedBox(height: 8),
                AiCopilotBanner(
                  module: 'orders',
                  title: '✨ Cố vấn Đơn hàng & CSKH AI',
                  subtitle: 'Ưu tiên giao hàng, tin nhắn CSKH & tăng AOV',
                  filterSummary: 'Trạng thái: $_selectedStatus',
                  chips: const [
                    CopilotChipOption(taskType: 'fulfillment_priority', label: '🚚 Ưu tiên giao đơn'),
                    CopilotChipOption(taskType: 'customer_message', label: '💬 Soạn tin nhắn CSKH'),
                    CopilotChipOption(taskType: 'cancellation_insight', label: '📉 Phân tích hủy/treo'),
                    CopilotChipOption(taskType: 'promotion_bundle', label: '📈 Tăng giá trị đơn'),
                  ],
                  onQuickAction: (qa) {
                    if (qa.actionType == 'filter_pending_orders') {
                      setState(() => _selectedStatus = 'PENDING');
                      _applyServerFilters();
                    } else if (qa.actionType == 'filter_debt_orders') {
                      setState(() => _selectedStatus = 'DEBT');
                      _applyServerFilters();
                    }
                  },
                ),
              ],
            ),
          ),

          // 2. PIPELINE DEAL STYLE ORDER CARDS (SERVER-SIDE PAGINATED & INFINITE SCROLL)
          Expanded(
            child: asyncPagedOrders.when(
              loading: () => const Center(child: CircularProgressIndicator()),
              error: (err, _) => CommonErrorWidget(
                error: err,
                onRetry: () => ref.invalidate(pagedOrderListProvider),
              ),
              data: (pagedState) {
                final sortedOrders = pagedState.items;

                if (sortedOrders.isEmpty) {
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
                                Icons.receipt_long_outlined,
                                size: 30,
                                color: AppTheme.obsidian,
                              ),
                            ),
                            const SizedBox(height: 14),
                            const Text(
                              'Không có đơn hàng nào',
                              style: TextStyle(
                                fontSize: 16,
                                fontWeight: FontWeight.w700,
                                color: AppTheme.textPrimary,
                              ),
                            ),
                            const SizedBox(height: 6),
                            const Text(
                              'Chạm nút Bán hàng bên dưới để tạo đơn xuất kho mới.',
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
                  onRefresh: () => ref.read(pagedOrderListProvider.notifier).refreshList(),
                  child: ListView.separated(
                    controller: _scrollController,
                    physics: const AlwaysScrollableScrollPhysics(),
                    padding: const EdgeInsets.fromLTRB(14, 6, 14, 96),
                    itemCount: sortedOrders.length + 1,
                    separatorBuilder: (_, _) => const SizedBox(height: 10),
                    itemBuilder: (context, index) {
                      if (index == sortedOrders.length) {
                        return PaginatedListFooter(
                          isLoadingMore: pagedState.isLoadingMore,
                          hasNextPage: pagedState.hasNextPage,
                          loadedCount: sortedOrders.length,
                          totalCount: pagedState.totalCount,
                          errorMessage: pagedState.loadMoreError,
                          onRetry: () => ref.read(pagedOrderListProvider.notifier).loadMore(),
                        );
                      }
                      final order = sortedOrders[index];

                      GlassPillTone statusTone;
                      String statusText;
                      if (order.status == 'COMPLETED') {
                        statusTone = GlassPillTone.mint;
                        statusText = 'Hoàn thành';
                      } else if (order.status == 'SHIPPED') {
                        statusTone = GlassPillTone.obsidian;
                        statusText = 'Đang giao';
                      } else if (order.status == 'PROCESSING') {
                        statusTone = GlassPillTone.frosted;
                        statusText = 'Chuẩn bị';
                      } else if (order.status == 'PENDING') {
                        statusTone = GlassPillTone.gold;
                        statusText = 'Chờ xử lý';
                      } else {
                        statusTone = GlassPillTone.coral;
                        statusText = 'Đã hủy';
                      }

                      DateTime parsedDate;
                      try {
                        parsedDate = DateTime.parse(order.orderDate).toLocal();
                      } catch (_) {
                        parsedDate = DateTime.now();
                      }

                      final paidPercent = order.totalAmount > 0
                          ? (order.paidAmount / order.totalAmount).clamp(0.0, 1.0)
                          : 1.0;
                      final customerLabel = order.customerName ?? 'Khách #${order.customerId}';
                      final initials = customerLabel.isNotEmpty
                          ? customerLabel.substring(0, 1).toUpperCase()
                          : 'K';

                      return GlassCard(
                        padding: const EdgeInsets.all(15),
                        onTap: () {
                          Navigator.push(
                            context,
                            MaterialPageRoute(
                              builder: (_) => OrderDetailScreen(order: order),
                            ),
                          );
                        },
                        onLongPress: () {
                          if (isAdmin && order.status != 'CANCELLED') {
                            _confirmCancelOrder(context, order.id!);
                          }
                        },
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            // Top Row: Order Code + Timestamp + Status Pill
                            Row(
                              children: [
                                GlassStatusPill(
                                  label: 'Đơn #${order.id}',
                                  tone: GlassPillTone.obsidian,
                                ),
                                if (order.hasDeliveryProof) ...[
                                  const SizedBox(width: 6),
                                  const GlassStatusPill(
                                    label: 'POD',
                                    tone: GlassPillTone.mint,
                                    icon: Icons.location_on_rounded,
                                  ),
                                ],
                                const SizedBox(width: 8),
                                Expanded(
                                  child: Text(
                                    dateFormat.format(parsedDate),
                                    style: const TextStyle(
                                      fontSize: 11.5,
                                      color: AppTheme.textSecondary,
                                      fontWeight: FontWeight.w500,
                                    ),
                                    maxLines: 1,
                                    overflow: TextOverflow.ellipsis,
                                  ),
                                ),
                                const SizedBox(width: 6),
                                GlassStatusPill(
                                  label: statusText,
                                  tone: statusTone,
                                ),
                              ],
                            ),

                            const SizedBox(height: 12),

                            // Inner Milky Card (Matches `Vercel Cloud Corp` deal card in frame_2800.png!)
                            GlassCard(
                              variant: GlassCardVariant.milky,
                              borderRadius: 16,
                              padding: const EdgeInsets.all(12),
                              child: Column(
                                crossAxisAlignment: CrossAxisAlignment.start,
                                children: [
                                  Row(
                                    children: [
                                      Container(
                                        width: 36,
                                        height: 36,
                                        decoration: BoxDecoration(
                                          color: order.debtAmount > 0
                                              ? AppTheme.solarGold
                                              : AppTheme.obsidian,
                                          borderRadius: BorderRadius.circular(11),
                                        ),
                                        child: Center(
                                          child: Text(
                                            initials,
                                            style: TextStyle(
                                              fontWeight: FontWeight.w800,
                                              fontSize: 15,
                                              color: order.debtAmount > 0
                                                  ? AppTheme.obsidian
                                                  : AppTheme.textOnDark,
                                            ),
                                          ),
                                        ),
                                      ),
                                      const SizedBox(width: 10),
                                      Expanded(
                                        child: Column(
                                          crossAxisAlignment: CrossAxisAlignment.start,
                                          children: [
                                            Text(
                                              customerLabel,
                                              style: const TextStyle(
                                                fontWeight: FontWeight.w700,
                                                fontSize: 14,
                                                color: AppTheme.textPrimary,
                                              ),
                                              maxLines: 1,
                                              overflow: TextOverflow.ellipsis,
                                            ),
                                            Text(
                                              [
                                                if (order.customerPhone != null &&
                                                    order.customerPhone!.isNotEmpty)
                                                  order.customerPhone!,
                                                if (order.createdByName != null &&
                                                    order.createdByName!.isNotEmpty)
                                                  'NV: ${order.createdByName}',
                                              ].join(' • '),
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
                                          FittedBox(
                                            fit: BoxFit.scaleDown,
                                            child: Text(
                                              '${currencyFormat.format(order.totalAmount)}đ',
                                              style: const TextStyle(
                                                fontWeight: FontWeight.w800,
                                                fontSize: 15.5,
                                                color: AppTheme.textPrimary,
                                              ),
                                            ),
                                          ),
                                          if (order.items.isNotEmpty)
                                            Text(
                                              '${order.items.length} mặt hàng',
                                              style: const TextStyle(
                                                fontSize: 10.5,
                                                color: AppTheme.textTertiary,
                                              ),
                                            ),
                                        ],
                                      ),
                                    ],
                                  ),
                                  const SizedBox(height: 10),

                                  // Payment Progress Bar (`Win probability 92%` style from frame_2800.png)
                                  Row(
                                    children: [
                                      Expanded(
                                        child: Text(
                                          order.debtAmount > 0
                                              ? 'Còn công nợ: ${currencyFormat.format(order.debtAmount)}đ'
                                              : 'Đã thanh toán đủ',
                                          style: TextStyle(
                                            fontSize: 11,
                                            fontWeight: FontWeight.w700,
                                            color: order.debtAmount > 0
                                                ? AppTheme.error
                                                : AppTheme.textSecondary,
                                          ),
                                          maxLines: 1,
                                          overflow: TextOverflow.ellipsis,
                                        ),
                                      ),
                                      const SizedBox(width: 8),
                                      Text(
                                        '${(paidPercent * 100).round()}%',
                                        style: const TextStyle(
                                          fontSize: 11,
                                          fontWeight: FontWeight.w800,
                                          color: AppTheme.textPrimary,
                                        ),
                                      ),
                                    ],
                                  ),
                                  const SizedBox(height: 4),
                                  ClipRRect(
                                    borderRadius: BorderRadius.circular(999),
                                    child: LinearProgressIndicator(
                                      value: paidPercent,
                                      minHeight: 5,
                                      backgroundColor: AppTheme.surfaceVariant,
                                      valueColor: AlwaysStoppedAnimation<Color>(
                                        order.debtAmount > 0
                                            ? AppTheme.solarGoldDeep
                                            : AppTheme.obsidian,
                                      ),
                                    ),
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

  void _confirmCancelOrder(BuildContext context, int orderId) {
    showDialog(
      context: context,
      builder: (ctx) => AlertDialog(
        title: const Text('Xác nhận hủy đơn hàng'),
        content: Text(
          'Bạn có chắc chắn muốn hủy Đơn hàng #$orderId không?\n\n'
          'Hệ thống sẽ tự động hoàn trả số lượng tồn kho cho các sản phẩm và cập nhật lại doanh số khách hàng.',
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(ctx),
            child: const Text('Đóng'),
          ),
          ElevatedButton(
            style: ElevatedButton.styleFrom(
              backgroundColor: AppTheme.error,
              foregroundColor: Colors.white,
            ),
            onPressed: () async {
              Navigator.pop(ctx);
              try {
                await ref.read(pagedOrderListProvider.notifier).deleteOrderAndReload(orderId);
                if (context.mounted) {
                  ScaffoldMessenger.of(context).showSnackBar(
                    SnackBar(
                      content: Text(
                        'Đã hủy Đơn hàng #$orderId và hoàn trả tồn kho thành công!',
                      ),
                    ),
                  );
                }
              } catch (e) {
                if (context.mounted) {
                  ScaffoldMessenger.of(context).showSnackBar(
                    SnackBar(content: Text('Lỗi: $e')),
                  );
                }
              }
            },
            child: const Text('Hủy đơn & Hoàn kho'),
          ),
        ],
      ),
    );
  }
}
