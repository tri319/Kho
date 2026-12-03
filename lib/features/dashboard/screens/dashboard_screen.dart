import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:intl/intl.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/ai_copilot_banner.dart';
import '../../../core/widgets/common_error_widget.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../../../data/models/copilot_model.dart';
import '../../../data/models/dashboard_summary_model.dart';
import '../../auth/providers/auth_provider.dart';
import '../../orders/screens/create_order_screen.dart';
import '../providers/dashboard_provider.dart';
import '../widgets/dashboard_kpi_grid.dart';
import '../widgets/dashboard_shimmer_skeleton.dart';
import '../widgets/low_stock_alert_list.dart';
import '../widgets/quick_actions_bar.dart';
import '../widgets/recent_orders_section.dart';
import '../widgets/revenue_chart_card.dart';

class DashboardScreen extends ConsumerWidget {
  final void Function(int tabIndex)? onNavigateTab;

  const DashboardScreen({super.key, this.onNavigateTab});

  String _formatHeaderDate(DateTime dt) {
    const weekdays = [
      'Thứ Hai',
      'Thứ Ba',
      'Thứ Tư',
      'Thứ Năm',
      'Thứ Sáu',
      'Thứ Bảy',
      'Chủ Nhật',
    ];
    final weekday = weekdays[(dt.weekday - 1) % 7];
    final day = dt.day.toString().padLeft(2, '0');
    final month = dt.month.toString().padLeft(2, '0');
    return '$weekday, $day/$month/${dt.year}';
  }

  String _formatCompactVnd(double amount) {
    if (amount >= 1000000000) {
      return '${(amount / 1000000000).toStringAsFixed(1)} tỷ';
    }
    if (amount >= 1000000) return '${(amount / 1000000).toStringAsFixed(1)}tr';
    if (amount >= 1000) return '${(amount / 1000).toStringAsFixed(0)}k';
    return '${amount.toStringAsFixed(0)}đ';
  }

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    ref.listen<AsyncValue<DashboardSummaryModel>>(dashboardSummaryProvider, (
      previous,
      next,
    ) {
      if (next.hasError &&
          next.hasValue &&
          (previous?.error != next.error || previous?.isLoading == true)) {
        final errText = next.error.toString().replaceFirst('Exception: ', '');
        ScaffoldMessenger.of(context)
          ..hideCurrentSnackBar()
          ..showSnackBar(
            SnackBar(
              content: Text('Không thể làm mới số liệu: $errText'),
              behavior: SnackBarBehavior.floating,
              action: SnackBarAction(
                label: 'Thử lại',
                textColor: AppTheme.solarGold,
                onPressed: () => ref
                    .read(dashboardSummaryProvider.notifier)
                    .refreshSummary(),
              ),
            ),
          );
      }
    });

    final summaryAsync = ref.watch(dashboardSummaryProvider);
    final authState = ref.watch(authProvider);

    final now = DateTime.now();
    final currencyFormat = NumberFormat('#,###', 'vi_VN');
    final greeting = now.hour < 12
        ? 'Chào buổi sáng'
        : (now.hour < 18 ? 'Chào buổi chiều' : 'Chào buổi tối');
    final userName =
        (authState.user?['fullName'] ?? authState.user?['name'] ?? 'Quản lý')
            .toString();

    return RefreshIndicator(
      color: AppTheme.obsidian,
      backgroundColor: AppTheme.warmSurface,
      onRefresh: () =>
          ref.read(dashboardSummaryProvider.notifier).refreshSummary(),
      child: SingleChildScrollView(
        physics: const AlwaysScrollableScrollPhysics(),
        padding: const EdgeInsets.fromLTRB(16, 8, 16, 32),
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
                            fontWeight: FontWeight.w800,
                            color: AppTheme.textPrimary,
                            letterSpacing: -0.6,
                            height: 1.15,
                          ),
                          maxLines: 2,
                          overflow: TextOverflow.ellipsis,
                        ),
                        const SizedBox(height: 4),
                        Row(
                          children: [
                            const Icon(
                              Icons.calendar_today_rounded,
                              size: 12.5,
                              color: AppTheme.amberAccent,
                            ),
                            const SizedBox(width: 5),
                            Flexible(
                              child: Text(
                                _formatHeaderDate(now),
                                style: const TextStyle(
                                  fontSize: 12.5,
                                  color: AppTheme.textSecondary,
                                  fontWeight: FontWeight.w600,
                                  fontFeatures: AppTheme.tabularFigures,
                                ),
                                maxLines: 1,
                                overflow: TextOverflow.ellipsis,
                              ),
                            ),
                          ],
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
                        MaterialPageRoute(
                          builder: (_) => const CreateOrderScreen(),
                        ),
                      );
                    },
                  ),
                ],
              ),
              const SizedBox(height: 16),
              if (summaryAsync.isLoading && !summaryAsync.hasValue)
                const DashboardShimmerSkeleton()
              else if (summaryAsync.hasError && !summaryAsync.hasValue)
                CommonErrorWidget(
                  error: summaryAsync.error!,
                  customTitle: 'Không thể tải dữ liệu Tổng quan',
                  retryLabel: 'Tải lại dữ liệu',
                  onRetry: () => ref.invalidate(dashboardSummaryProvider),
                )
              else
                _buildLoadedContent(
                  ref: ref,
                  summary: summaryAsync.requireValue,
                  isRefreshing: summaryAsync.isLoading,
                  currencyFormat: currencyFormat,
                ),
            ],
          ),
        ),
      ),
    );
  }

  Widget _buildLoadedContent({
    required WidgetRef ref,
    required DashboardSummaryModel summary,
    required bool isRefreshing,
    required NumberFormat currencyFormat,
  }) {
    final chartPoints = summary.revenueChartPoints;
    final buckets = chartPoints.isNotEmpty
        ? chartPoints.map((p) => p.revenue).toList()
        : List.filled(7, 0.0);
    final labels = chartPoints.isNotEmpty
        ? chartPoints
            .map((p) => p.dayOfWeek.isNotEmpty ? p.dayOfWeek : p.label)
            .toList()
        : const ['T2', 'T3', 'T4', 'T5', 'T6', 'T7', 'CN'];

    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        if (isRefreshing)
          const Padding(
            padding: EdgeInsets.only(bottom: 12),
            child: ClipRRect(
              borderRadius: BorderRadius.all(Radius.circular(999)),
              child: LinearProgressIndicator(
                minHeight: 3,
                color: AppTheme.amberAccent,
                backgroundColor: AppTheme.surfaceVariant,
              ),
            ),
          ),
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
        const SizedBox(height: 16),
        DashboardKpiGrid(
          totalProducts: summary.totalProducts,
          pendingOrders: summary.pendingOrders,
          compactRevenue: _formatCompactVnd(summary.totalRevenue),
          donePercent: (summary.orderDoneRatio * 100).round(),
          safeStockPercent: (summary.stockHealthRatio * 100).round(),
          paidPercent: (summary.paidRatio * 100).round(),
          onNavigateTab: onNavigateTab,
        ),
        const SizedBox(height: 16),
        RevenueChartCard(
          revenue: summary.totalRevenue,
          completedOrders: summary.completedOrders,
          lowStock: summary.lowStockCount,
          expiringCount: summary.expiringOrExpiredCount,
          buckets: buckets,
          labels: labels,
          currencyFormat: currencyFormat,
          formatCompactVnd: _formatCompactVnd,
          onTap: () => onNavigateTab?.call(6),
        ),
        const SizedBox(height: 16),
        LowStockAlertList(
          paidRatio: summary.paidRatio,
          compactPaid: _formatCompactVnd(summary.totalPaidAmount),
          stockHealthRatio: summary.stockHealthRatio,
          safeStockCount: summary.safeStockCount,
          lowStock: summary.lowStockCount,
          expiringCount: summary.expiringOrExpiredCount,
          onNavigateTab: onNavigateTab,
        ),
        const SizedBox(height: 16),
        QuickActionsBar(
          pendingOrders: summary.pendingOrders,
          lowStock: summary.lowStockCount,
        ),
        const SizedBox(height: 20),
        RecentOrdersSection(
          recentOrders: summary.recentOrders,
          currencyFormat: currencyFormat,
          onViewAll: () => onNavigateTab?.call(3),
        ),
      ],
    );
  }
}
