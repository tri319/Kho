import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:intl/intl.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/ai_copilot_banner.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../../../data/models/copilot_model.dart';
import '../../auth/providers/auth_provider.dart';
import '../../orders/providers/order_provider.dart';
import '../../orders/screens/create_order_screen.dart';
import '../../products/providers/product_provider.dart';
import '../widgets/dashboard_kpi_grid.dart';
import '../widgets/low_stock_alert_list.dart';
import '../widgets/quick_actions_bar.dart';
import '../widgets/recent_orders_section.dart';
import '../widgets/revenue_chart_card.dart';

class DashboardStats {
  final int totalProducts;
  final int lowStock;
  final int expiringCount;
  final int pendingOrders;
  final int completedOrders;
  final double revenue;
  final double totalPaid;
  final double totalBilled;
  final List<double> last6Buckets;
  final List<String> bucketLabels;

  DashboardStats({
    this.totalProducts = 0,
    this.lowStock = 0,
    this.expiringCount = 0,
    this.pendingOrders = 0,
    this.completedOrders = 0,
    this.revenue = 0.0,
    this.totalPaid = 0.0,
    this.totalBilled = 0.0,
    required this.last6Buckets,
    required this.bucketLabels,
  });
}

final dashboardStatsProvider = Provider<DashboardStats>((ref) {
  final asyncProducts = ref.watch(productListProvider);
  final asyncOrders = ref.watch(orderListProvider);

  int totalProducts = 0;
  int lowStock = 0;
  int expiringCount = 0;
  int pendingOrders = 0;
  int completedOrders = 0;
  double revenue = 0.0;
  double totalPaid = 0.0;
  double totalBilled = 0.0;

  final now = DateTime.now();
  final List<double> last6Buckets = List.filled(6, 0.0);
  final List<String> bucketLabels = List.generate(6, (i) {
    final d = now.subtract(Duration(days: 5 - i));
    return '${d.day}/${d.month}';
  });

  asyncProducts.whenData((products) {
    totalProducts = products.length;
    lowStock = products.where((p) => p.stockQuantity <= p.minStockLevel).length;
    expiringCount = products.where((p) => p.isExpired || p.isExpiringSoon).length;
  });

  asyncOrders.whenData((orders) {
    pendingOrders = orders.where((o) => o.status == 'PENDING').length;
    completedOrders = orders.where((o) => o.status == 'COMPLETED').length;
    for (final o in orders) {
      if (o.status != 'CANCELLED') {
        totalBilled += o.totalAmount;
        totalPaid += o.paidAmount;
      }
      if (o.status == 'COMPLETED') {
        revenue += o.totalAmount;
      }
      try {
        final dt = DateTime.parse(o.orderDate).toLocal();
        final diff = DateTime(now.year, now.month, now.day)
            .difference(DateTime(dt.year, dt.month, dt.day))
            .inDays;
        if (diff >= 0 && diff < 6 && o.status != 'CANCELLED') {
          last6Buckets[5 - diff] += o.totalAmount;
        }
      } catch (e) {
        debugPrint('Lỗi parse ngày tháng đơn hàng ${o.id}: $e');
      }
    }
  });

  return DashboardStats(
    totalProducts: totalProducts,
    lowStock: lowStock,
    expiringCount: expiringCount,
    pendingOrders: pendingOrders,
    completedOrders: completedOrders,
    revenue: revenue,
    totalPaid: totalPaid,
    totalBilled: totalBilled,
    last6Buckets: last6Buckets,
    bucketLabels: bucketLabels,
  );
});

class DashboardScreen extends ConsumerWidget {
  final void Function(int tabIndex)? onNavigateTab;

  const DashboardScreen({super.key, this.onNavigateTab});

  String _formatHeaderDate(DateTime dt) {
    const weekdays = ['Thứ Hai', 'Thứ Ba', 'Thứ Tư', 'Thứ Năm', 'Thứ Sáu', 'Thứ Bảy', 'Chủ Nhật'];
    final weekday = weekdays[(dt.weekday - 1) % 7];
    final day = dt.day.toString().padLeft(2, '0');
    final month = dt.month.toString().padLeft(2, '0');
    return '$weekday, $day/$month/${dt.year}';
  }

  String _formatCompactVnd(double amount) {
    if (amount >= 1000000000) return '${(amount / 1000000000).toStringAsFixed(1)} tỷ';
    if (amount >= 1000000) return '${(amount / 1000000).toStringAsFixed(1)}tr';
    if (amount >= 1000) return '${(amount / 1000).toStringAsFixed(0)}k';
    return '${amount.toStringAsFixed(0)}đ';
  }

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final asyncOrders = ref.watch(orderListProvider); // Vẫn giữ cho RecentOrdersSection
    final authState = ref.watch(authProvider);
    final stats = ref.watch(dashboardStatsProvider);

    final totalProducts = stats.totalProducts;
    final lowStock = stats.lowStock;
    final expiringCount = stats.expiringCount;
    final pendingOrders = stats.pendingOrders;
    final completedOrders = stats.completedOrders;
    final revenue = stats.revenue;
    final totalPaid = stats.totalPaid;
    final totalBilled = stats.totalBilled;
    final last6Buckets = stats.last6Buckets;
    final bucketLabels = stats.bucketLabels;

    final now = DateTime.now();
    final currencyFormat = NumberFormat('#,###', 'vi_VN');
    final greeting = now.hour < 12
        ? 'Chào buổi sáng'
        : (now.hour < 18 ? 'Chào buổi chiều' : 'Chào buổi tối');
    final userName = (authState.user?['fullName'] ?? authState.user?['name'] ?? 'Quản lý').toString();

    final safeStockCount = (totalProducts - lowStock).clamp(0, 999999);
    final stockHealthRatio = totalProducts > 0 ? (safeStockCount / totalProducts).clamp(0.0, 1.0) : 1.0;
    final paidRatio = totalBilled > 0 ? (totalPaid / totalBilled).clamp(0.0, 1.0) : 1.0;
    final orderDoneRatio = (completedOrders + pendingOrders) > 0
        ? (completedOrders / (completedOrders + pendingOrders)).clamp(0.0, 1.0)
        : 1.0;

    return RefreshIndicator(
      color: AppTheme.obsidian,
      backgroundColor: AppTheme.warmSurface,
      onRefresh: () async {
        ref.invalidate(productListProvider);
        ref.invalidate(orderListProvider);
      },
      child: SingleChildScrollView(
        physics: const AlwaysScrollableScrollPhysics(),
        padding: const EdgeInsets.fromLTRB(14, 6, 14, 28),
        child: GlassAppear(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Row(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Expanded(
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(
                          '$greeting, $userName',
                          style: const TextStyle(
                            fontSize: 22,
                            fontWeight: FontWeight.w700,
                            color: AppTheme.textPrimary,
                            letterSpacing: -0.6,
                            height: 1.15,
                          ),
                          maxLines: 2,
                          overflow: TextOverflow.ellipsis,
                        ),
                        const SizedBox(height: 3),
                        Text(
                          _formatHeaderDate(now),
                          style: const TextStyle(
                            fontSize: 12.5,
                            color: AppTheme.textSecondary,
                            fontWeight: FontWeight.w500,
                          ),
                        ),
                      ],
                    ),
                  ),
                  const SizedBox(width: 10),
                  GlassGoldActionButton(
                    label: 'Bán hàng',
                    icon: Icons.add_rounded,
                    compact: true,
                    onTap: () {
                      Navigator.push(
                        context,
                        MaterialPageRoute(builder: (_) => const CreateOrderScreen()),
                      );
                    },
                  ),
                ],
              ),
              const SizedBox(height: 14),
              AiCopilotBanner(
                module: 'dashboard',
                title: '✨ Bản tin điều hành AI hôm nay',
                subtitle: '3 việc khẩn, cảnh báo bất thường & tăng doanh số',
                chips: const [
                  CopilotChipOption(
                    taskType: 'daily_briefing',
                    label: '☀️ 3 Việc khẩn đầu ngày',
                  ),
                  CopilotChipOption(
                    taskType: 'anomaly_alert',
                    label: '🚨 Cảnh báo bất thường',
                  ),
                  CopilotChipOption(
                    taskType: 'growth_strategy',
                    label: '🚀 Chiến lược tăng doanh số',
                  ),
                  CopilotChipOption(
                    taskType: 'custom',
                    label: '✍️ Tự nhập yêu cầu',
                  ),
                ],
                onQuickAction: (qa) {
                  if (qa.actionType == 'navigate_expiring_products') {
                    onNavigateTab?.call(1);
                  } else if (qa.actionType == 'navigate_pending_orders') {
                    onNavigateTab?.call(3);
                  } else if (qa.actionType == 'navigate_inventory') {
                    onNavigateTab?.call(2);
                  }
                },
              ),
              const SizedBox(height: 14),
              DashboardKpiGrid(
                totalProducts: totalProducts,
                pendingOrders: pendingOrders,
                compactRevenue: _formatCompactVnd(revenue),
                donePercent: (orderDoneRatio * 100).round(),
                safeStockPercent: (stockHealthRatio * 100).round(),
                paidPercent: (paidRatio * 100).round(),
                onNavigateTab: onNavigateTab,
              ),
              const SizedBox(height: 14),
              RevenueChartCard(
                revenue: revenue,
                completedOrders: completedOrders,
                lowStock: lowStock,
                expiringCount: expiringCount,
                buckets: last6Buckets,
                labels: bucketLabels,
                currencyFormat: currencyFormat,
                formatCompactVnd: _formatCompactVnd,
                onTap: () => onNavigateTab?.call(6),
              ),
              const SizedBox(height: 14),
              LowStockAlertList(
                paidRatio: paidRatio,
                compactPaid: _formatCompactVnd(totalPaid),
                stockHealthRatio: stockHealthRatio,
                safeStockCount: safeStockCount,
                lowStock: lowStock,
                expiringCount: expiringCount,
                onNavigateTab: onNavigateTab,
              ),
              const SizedBox(height: 14),
              QuickActionsBar(pendingOrders: pendingOrders, lowStock: lowStock),
              const SizedBox(height: 18),
              RecentOrdersSection(
                asyncOrders: asyncOrders,
                currencyFormat: currencyFormat,
                onRetry: () => ref.invalidate(orderListProvider),
                onViewAll: () => onNavigateTab?.call(3),
              ),
            ],
          ),
        ),
      ),
    );
  }
}
