import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:intl/intl.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/common_error_widget.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../../../data/models/report_model.dart';
import '../providers/report_provider.dart';

class ReportsScreen extends ConsumerWidget {
  const ReportsScreen({super.key});

  String _formatCurrency(double amount) {
    final formatter = NumberFormat('#,###', 'vi_VN');
    return '${formatter.format(amount)} đ';
  }

  String _formatCompact(double amount) {
    if (amount >= 1000000000) {
      return '${(amount / 1000000000).toStringAsFixed(1)}B';
    }
    if (amount >= 1000000) {
      return '${(amount / 1000000).toStringAsFixed(1)}tr';
    }
    if (amount >= 1000) {
      return '${(amount / 1000).toStringAsFixed(0)}k';
    }
    return amount.toStringAsFixed(0);
  }

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final reportAsync = ref.watch(reportProvider);

    return Scaffold(
      backgroundColor: Colors.transparent,
      body: reportAsync.when(
        loading: () => const Center(child: CircularProgressIndicator()),
        error: (err, _) => CommonErrorWidget(
          error: err,
          onRetry: () => ref.read(reportProvider.notifier).refresh(),
        ),
        data: (report) {
          return RefreshIndicator(
            color: AppTheme.obsidian,
            backgroundColor: AppTheme.warmSurface,
            onRefresh: () => ref.read(reportProvider.notifier).refresh(),
            child: SingleChildScrollView(
              physics: const AlwaysScrollableScrollPhysics(),
              padding: const EdgeInsets.fromLTRB(14, 6, 14, 28),
              child: GlassAppear(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    // Editorial Title (Matches `CRM Revenue Intelligence & Reports` in frame_4800.png)
                    const Text(
                      'Phân tích Doanh thu & Tài chính Kho',
                      style: TextStyle(
                        fontSize: 21,
                        fontWeight: FontWeight.w700,
                        color: AppTheme.textPrimary,
                        letterSpacing: -0.5,
                      ),
                    ),
                    const SizedBox(height: 3),
                    const Text(
                      'Tổng hợp hiệu suất kinh doanh, lợi nhuận gộp, công nợ và luân chuyển tồn kho',
                      style: TextStyle(fontSize: 12.5, color: AppTheme.textSecondary),
                    ),
                    const SizedBox(height: 14),

                    // 1. 2x2 Frosted Glass KPI Grid
                    _buildKpiGrid(report),
                    const SizedBox(height: 14),

                    // 2. Financial Conversion Funnel & Profit/Debt Split (Matches frame_2800.png!)
                    _buildFinancialFunnelCard(report),
                    const SizedBox(height: 14),

                    // 3. Smooth Area Curve + Capsule Revenue Trend (Matches frame_4800.png!)
                    _buildRevenueTrendCard(report.dailyRevenueLast7Days),
                    const SizedBox(height: 14),

                    // 4. Donut Breakdown Card (Matches `ARR by Acquisition Channel $356k` in frame_4800.png!)
                    _buildCapitalDonutCard(report),
                    const SizedBox(height: 14),

                    // 5. Top 5 Best-Selling Products (Matches rep cards with gold pills in frame_4800.png)
                    _buildTopSellingCard(report.topSellingProducts),
                    const SizedBox(height: 14),

                    // 6. Low Stock Alert Card
                    _buildLowStockCard(report.lowStockProducts),
                  ],
                ),
              ),
            ),
          );
        },
      ),
    );
  }

  Widget _buildKpiGrid(OverviewReportModel report) {
    return Column(
      children: [
        Row(
          children: [
            Expanded(
              child: _buildMetricCard(
                title: 'Tổng doanh thu',
                value: _formatCurrency(report.totalRevenue),
                icon: Icons.payments_rounded,
                isGoldBadge: true,
              ),
            ),
            const SizedBox(width: 10),
            Expanded(
              child: _buildMetricCard(
                title: 'Giá trị tồn kho',
                value: _formatCurrency(report.totalInventoryValue),
                icon: Icons.warehouse_rounded,
                isGoldBadge: false,
              ),
            ),
          ],
        ),
        const SizedBox(height: 10),
        Row(
          children: [
            Expanded(
              child: _buildMetricCard(
                title: 'Tổng đơn hàng',
                value: '${report.totalOrders} đơn',
                subValue: '${report.completedOrders} đơn hoàn tất',
                icon: Icons.shopping_bag_rounded,
                isGoldBadge: false,
              ),
            ),
            const SizedBox(width: 10),
            Expanded(
              child: _buildMetricCard(
                title: 'Tổng lượng tồn',
                value: '${report.totalStockQuantity} SP',
                subValue: '${report.totalProducts} mã mặt hàng',
                icon: Icons.inventory_2_rounded,
                isGoldBadge: true,
              ),
            ),
          ],
        ),
      ],
    );
  }

  Widget _buildMetricCard({
    required String title,
    required String value,
    String? subValue,
    required IconData icon,
    required bool isGoldBadge,
  }) {
    return GlassCard(
      padding: const EdgeInsets.all(14),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              Expanded(
                child: Text(
                  title,
                  style: const TextStyle(
                    fontSize: 12,
                    fontWeight: FontWeight.w600,
                    color: AppTheme.textSecondary,
                  ),
                  maxLines: 1,
                  overflow: TextOverflow.ellipsis,
                ),
              ),
              const SizedBox(width: 6),
              Container(
                width: 32,
                height: 32,
                decoration: BoxDecoration(
                  color: isGoldBadge ? AppTheme.solarGold : AppTheme.obsidian,
                  shape: BoxShape.circle,
                ),
                child: Icon(
                  icon,
                  size: 16,
                  color: isGoldBadge ? AppTheme.obsidian : AppTheme.textOnDark,
                ),
              ),
            ],
          ),
          const SizedBox(height: 10),
          FittedBox(
            fit: BoxFit.scaleDown,
            alignment: Alignment.centerLeft,
            child: Text(
              value,
              style: const TextStyle(
                fontSize: 18,
                fontWeight: FontWeight.w800,
                color: AppTheme.textPrimary,
                letterSpacing: -0.4,
              ),
            ),
          ),
          if (subValue != null) ...[
            const SizedBox(height: 2),
            Text(
              subValue,
              style: const TextStyle(fontSize: 11, color: AppTheme.textTertiary),
              maxLines: 1,
              overflow: TextOverflow.ellipsis,
            ),
          ],
        ],
      ),
    );
  }

  Widget _buildFinancialFunnelCard(OverviewReportModel report) {
    final rev = report.totalRevenue > 0 ? report.totalRevenue : 1.0;
    final cogsRatio = (report.totalCostOfGoodsSold / rev).clamp(0.12, 1.0);
    final profitRatio = (report.grossProfit.abs() / rev).clamp(0.15, 1.0);
    final debtRatio = (report.totalCustomerDebt / rev).clamp(0.10, 1.0);

    return GlassCard(
      padding: const EdgeInsets.all(18),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          // Overflow-safe header
          Row(
            children: [
              const Expanded(
                child: Text(
                  'Phễu Lợi nhuận gộp & Công nợ',
                  style: TextStyle(
                    fontSize: 15.5,
                    fontWeight: FontWeight.w700,
                    color: AppTheme.textPrimary,
                  ),
                  maxLines: 1,
                  overflow: TextOverflow.ellipsis,
                ),
              ),
              const SizedBox(width: 8),
              GlassStatusPill(
                label: 'Tỷ suất +${report.profitMargin.toStringAsFixed(1)}%',
                tone: GlassPillTone.mint,
              ),
            ],
          ),
          const SizedBox(height: 16),

          // Funnel Bars (Matches `CRM Stage Conversion Funnel` in frame_2800.png!)
          _buildFunnelStageRow(
            indexLabel: '01',
            title: 'Tổng doanh thu bán hàng',
            amountLabel: _formatCompact(report.totalRevenue),
            ratio: 1.0,
            barColor: AppTheme.obsidian,
            textOnBar: Colors.white,
          ),
          const SizedBox(height: 10),
          _buildFunnelStageRow(
            indexLabel: '02',
            title: 'Lợi nhuận gộp thực tế',
            amountLabel: _formatCompact(report.grossProfit),
            ratio: profitRatio,
            barColor: AppTheme.solarGold,
            textOnBar: AppTheme.obsidian,
          ),
          const SizedBox(height: 10),
          _buildFunnelStageRow(
            indexLabel: '03',
            title: 'Giá vốn hàng bán (COGS)',
            amountLabel: _formatCompact(report.totalCostOfGoodsSold),
            ratio: cogsRatio,
            barColor: const Color(0xFF7B7267),
            textOnBar: Colors.white,
          ),
          const SizedBox(height: 10),
          _buildFunnelStageRow(
            indexLabel: '04',
            title: 'Công nợ khách hàng (${report.debtOrdersCount} đơn)',
            amountLabel: _formatCompact(report.totalCustomerDebt),
            ratio: debtRatio,
            barColor: report.totalCustomerDebt > 0 ? AppTheme.error : const Color(0xFF9C9388),
            textOnBar: Colors.white,
          ),

          const SizedBox(height: 16),

          // Side-by-side Milky vs Dark Obsidian Highlight Boxes (Matches `$270.5k` | `$255.6k` in frame_2800.png)
          Row(
            children: [
              Expanded(
                child: GlassCard(
                  variant: GlassCardVariant.milky,
                  borderRadius: 16,
                  padding: const EdgeInsets.all(12),
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      const Text(
                        'Vốn tồn kho hiện tại',
                        style: TextStyle(
                          fontSize: 11,
                          fontWeight: FontWeight.w600,
                          color: AppTheme.textSecondary,
                        ),
                        maxLines: 1,
                        overflow: TextOverflow.ellipsis,
                      ),
                      const SizedBox(height: 4),
                      FittedBox(
                        fit: BoxFit.scaleDown,
                        alignment: Alignment.centerLeft,
                        child: Text(
                          _formatCurrency(report.totalInventoryCostValue),
                          style: const TextStyle(
                            fontSize: 15,
                            fontWeight: FontWeight.w800,
                            color: AppTheme.textPrimary,
                          ),
                        ),
                      ),
                    ],
                  ),
                ),
              ),
              const SizedBox(width: 10),
              Expanded(
                child: GlassCard(
                  variant: GlassCardVariant.obsidian,
                  borderRadius: 16,
                  padding: const EdgeInsets.all(12),
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(
                        'Lợi nhuận gộp',
                        style: TextStyle(
                          fontSize: 11,
                          fontWeight: FontWeight.w600,
                          color: Colors.white.withValues(alpha: 0.72),
                        ),
                        maxLines: 1,
                        overflow: TextOverflow.ellipsis,
                      ),
                      const SizedBox(height: 4),
                      FittedBox(
                        fit: BoxFit.scaleDown,
                        alignment: Alignment.centerLeft,
                        child: Text(
                          _formatCurrency(report.grossProfit),
                          style: const TextStyle(
                            fontSize: 15,
                            fontWeight: FontWeight.w800,
                            color: AppTheme.solarGold,
                          ),
                        ),
                      ),
                    ],
                  ),
                ),
              ),
            ],
          ),
        ],
      ),
    );
  }

  Widget _buildFunnelStageRow({
    required String indexLabel,
    required String title,
    required String amountLabel,
    required double ratio,
    required Color barColor,
    required Color textOnBar,
  }) {
    return Row(
      children: [
        Container(
          width: 26,
          height: 26,
          decoration: BoxDecoration(
            color: Colors.white.withValues(alpha: 0.82),
            shape: BoxShape.circle,
          ),
          child: Center(
            child: Text(
              indexLabel,
              style: const TextStyle(
                fontSize: 10.5,
                fontWeight: FontWeight.w800,
                color: AppTheme.obsidian,
              ),
            ),
          ),
        ),
        const SizedBox(width: 10),
        Expanded(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Row(
                mainAxisAlignment: MainAxisAlignment.spaceBetween,
                children: [
                  Expanded(
                    child: Text(
                      title,
                      style: const TextStyle(
                        fontSize: 11.5,
                        fontWeight: FontWeight.w600,
                        color: AppTheme.textPrimary,
                      ),
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                    ),
                  ),
                  const SizedBox(width: 8),
                  Text(
                    amountLabel,
                    style: const TextStyle(
                      fontSize: 11.5,
                      fontWeight: FontWeight.w800,
                      color: AppTheme.textPrimary,
                    ),
                  ),
                ],
              ),
              const SizedBox(height: 4),
              LayoutBuilder(
                builder: (context, constraints) {
                  final barWidth = (constraints.maxWidth * ratio.clamp(0.18, 1.0));
                  return Stack(
                    children: [
                      Container(
                        height: 16,
                        width: constraints.maxWidth,
                        decoration: BoxDecoration(
                          color: Colors.white.withValues(alpha: 0.45),
                          borderRadius: BorderRadius.circular(999),
                        ),
                      ),
                      Container(
                        height: 16,
                        width: barWidth,
                        padding: const EdgeInsets.symmetric(horizontal: 8),
                        alignment: Alignment.centerRight,
                        decoration: BoxDecoration(
                          color: barColor,
                          borderRadius: BorderRadius.circular(999),
                        ),
                        child: Text(
                          '${(ratio * 100).round()}%',
                          style: TextStyle(
                            fontSize: 9.5,
                            fontWeight: FontWeight.w800,
                            color: textOnBar,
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
      ],
    );
  }

  Widget _buildRevenueTrendCard(List<DailyRevenueModel> dailyRevenues) {
    double maxRevenue = 0;
    int peakIdx = dailyRevenues.isNotEmpty ? dailyRevenues.length - 1 : 0;
    for (int i = 0; i < dailyRevenues.length; i++) {
      if (dailyRevenues[i].revenue >= maxRevenue) {
        maxRevenue = dailyRevenues[i].revenue;
        peakIdx = i;
      }
    }
    if (maxRevenue == 0) maxRevenue = 100000;

    return GlassCard(
      padding: const EdgeInsets.all(18),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              const Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      'Doanh thu 7 ngày gần nhất',
                      style: TextStyle(
                        fontSize: 15.5,
                        fontWeight: FontWeight.w700,
                        color: AppTheme.textPrimary,
                      ),
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                    ),
                    SizedBox(height: 2),
                    Text(
                      'Biểu đồ xu hướng doanh thu thực tế theo ngày',
                      style: TextStyle(fontSize: 11.5, color: AppTheme.textSecondary),
                    ),
                  ],
                ),
              ),
              const SizedBox(width: 8),
              const GlassStatusPill(
                label: '7 ngày',
                tone: GlassPillTone.obsidian,
              ),
            ],
          ),
          const SizedBox(height: 20),
          SizedBox(
            height: 155,
            child: Row(
              crossAxisAlignment: CrossAxisAlignment.end,
              children: List.generate(dailyRevenues.length, (i) {
                final day = dailyRevenues[i];
                final isPositive = day.revenue > 0;
                final isPeak = i == peakIdx && isPositive;
                final ratio = (day.revenue / maxRevenue).clamp(0.12, 1.0);

                return Expanded(
                  child: Padding(
                    padding: const EdgeInsets.symmetric(horizontal: 3.0),
                    child: Column(
                      mainAxisAlignment: MainAxisAlignment.end,
                      children: [
                        if (isPositive)
                          Container(
                            padding: const EdgeInsets.symmetric(horizontal: 5, vertical: 2),
                            decoration: BoxDecoration(
                              color: isPeak
                                  ? AppTheme.solarGold
                                  : Colors.white.withValues(alpha: 0.72),
                              borderRadius: BorderRadius.circular(999),
                            ),
                            child: FittedBox(
                              fit: BoxFit.scaleDown,
                              child: Text(
                                _formatCompact(day.revenue),
                                style: const TextStyle(
                                  fontSize: 9,
                                  fontWeight: FontWeight.w800,
                                  color: AppTheme.obsidian,
                                ),
                              ),
                            ),
                          )
                        else
                          const SizedBox(height: 16),
                        const SizedBox(height: 6),
                        Container(
                          width: 20,
                          height: 98 * ratio,
                          decoration: BoxDecoration(
                            gradient: isPeak
                                ? AppTheme.goldGradient
                                : (isPositive
                                    ? AppTheme.primaryGradient
                                    : LinearGradient(
                                        colors: [
                                          Colors.white.withValues(alpha: 0.55),
                                          Colors.white.withValues(alpha: 0.35),
                                        ],
                                      )),
                            borderRadius: BorderRadius.circular(999),
                          ),
                        ),
                        const SizedBox(height: 8),
                        FittedBox(
                          fit: BoxFit.scaleDown,
                          child: Text(
                            day.date,
                            style: TextStyle(
                              fontSize: 10.5,
                              fontWeight: isPeak ? FontWeight.w800 : FontWeight.w600,
                              color: isPeak ? AppTheme.textPrimary : AppTheme.textSecondary,
                            ),
                          ),
                        ),
                      ],
                    ),
                  ),
                );
              }),
            ),
          ),
        ],
      ),
    );
  }

  Widget _buildCapitalDonutCard(OverviewReportModel report) {
    final segments = [
      GlassDonutSegment(
        value: report.grossProfit > 0 ? report.grossProfit : 1,
        color: AppTheme.solarGold,
        label: 'Lợi nhuận gộp',
        formattedValue: _formatCompact(report.grossProfit),
      ),
      GlassDonutSegment(
        value: report.totalCostOfGoodsSold > 0 ? report.totalCostOfGoodsSold : 1,
        color: AppTheme.obsidian,
        label: 'Giá vốn hàng bán',
        formattedValue: _formatCompact(report.totalCostOfGoodsSold),
      ),
      GlassDonutSegment(
        value: report.totalInventoryCostValue > 0 ? report.totalInventoryCostValue : 1,
        color: const Color(0xFF7D7265),
        label: 'Vốn tồn kho',
        formattedValue: _formatCompact(report.totalInventoryCostValue),
      ),
      GlassDonutSegment(
        value: report.totalCustomerDebt > 0 ? report.totalCustomerDebt : 0.1,
        color: const Color(0xFFD97757),
        label: 'Công nợ phải thu',
        formattedValue: _formatCompact(report.totalCustomerDebt),
      ),
    ];

    return GlassCard(
      padding: const EdgeInsets.all(18),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              const Expanded(
                child: Text(
                  'Cơ cấu Dòng tiền & Tài sản Kho',
                  style: TextStyle(
                    fontSize: 15.5,
                    fontWeight: FontWeight.w700,
                    color: AppTheme.textPrimary,
                  ),
                  maxLines: 1,
                  overflow: TextOverflow.ellipsis,
                ),
              ),
              const SizedBox(width: 8),
              GlassStatusPill(
                label: '${report.completedOrders}/${report.totalOrders} đơn',
                tone: GlassPillTone.frosted,
              ),
            ],
          ),
          const SizedBox(height: 16),
          Row(
            children: [
              GlassDonutChart(
                size: 118,
                segments: segments,
                centerTopLabel: 'DOANH THU',
                centerValue: _formatCompact(report.totalRevenue),
              ),
              const SizedBox(width: 16),
              Expanded(
                child: Column(
                  children: segments.map((s) {
                    return Padding(
                      padding: const EdgeInsets.symmetric(vertical: 5),
                      child: Row(
                        children: [
                          Container(
                            width: 8,
                            height: 8,
                            decoration: BoxDecoration(
                              color: s.color,
                              shape: BoxShape.circle,
                            ),
                          ),
                          const SizedBox(width: 8),
                          Expanded(
                            child: Text(
                              s.label,
                              style: const TextStyle(
                                fontSize: 12,
                                color: AppTheme.textSecondary,
                                fontWeight: FontWeight.w500,
                              ),
                              maxLines: 1,
                              overflow: TextOverflow.ellipsis,
                            ),
                          ),
                          const SizedBox(width: 6),
                          Text(
                            s.formattedValue,
                            style: const TextStyle(
                              fontSize: 12,
                              fontWeight: FontWeight.w800,
                              color: AppTheme.textPrimary,
                            ),
                          ),
                        ],
                      ),
                    );
                  }).toList(),
                ),
              ),
            ],
          ),
        ],
      ),
    );
  }

  Widget _buildTopSellingCard(List<TopSellingItemModel> topSelling) {
    final maxSold = topSelling.isNotEmpty ? topSelling.first.totalSold : 1;

    return GlassCard(
      padding: const EdgeInsets.all(18),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          const Row(
            children: [
              Expanded(
                child: Text(
                  'Top 5 Sản phẩm Bán chạy',
                  style: TextStyle(
                    fontSize: 15.5,
                    fontWeight: FontWeight.w700,
                    color: AppTheme.textPrimary,
                  ),
                ),
              ),
              GlassStatusPill(
                label: 'Bán chạy',
                tone: GlassPillTone.gold,
                icon: Icons.star_rounded,
              ),
            ],
          ),
          const SizedBox(height: 14),
          if (topSelling.isEmpty)
            const Padding(
              padding: EdgeInsets.symmetric(vertical: 20),
              child: Center(
                child: Text(
                  'Chưa có đơn hàng nào được ghi nhận',
                  style: TextStyle(color: AppTheme.textSecondary),
                ),
              ),
            )
          else
            ListView.separated(
              shrinkWrap: true,
              physics: const NeverScrollableScrollPhysics(),
              itemCount: topSelling.length,
              separatorBuilder: (_, _) => const SizedBox(height: 10),
              itemBuilder: (context, index) {
                final item = topSelling[index];
                final percent = maxSold > 0 ? (item.totalSold / maxSold).clamp(0.08, 1.0) : 0.1;
                final isTop1 = index == 0;

                return GlassCard(
                  variant: GlassCardVariant.milky,
                  borderRadius: 16,
                  padding: const EdgeInsets.all(12),
                  child: Column(
                    children: [
                      Row(
                        children: [
                          Container(
                            width: 30,
                            height: 30,
                            decoration: BoxDecoration(
                              color: isTop1 ? AppTheme.solarGold : AppTheme.obsidian,
                              shape: BoxShape.circle,
                            ),
                            child: Center(
                              child: Text(
                                '#${index + 1}',
                                style: TextStyle(
                                  fontSize: 11.5,
                                  fontWeight: FontWeight.w800,
                                  color: isTop1 ? AppTheme.obsidian : AppTheme.textOnDark,
                                ),
                              ),
                            ),
                          ),
                          const SizedBox(width: 10),
                          Expanded(
                            child: Text(
                              item.productName,
                              style: const TextStyle(
                                fontWeight: FontWeight.w700,
                                fontSize: 13.5,
                                color: AppTheme.textPrimary,
                              ),
                              maxLines: 1,
                              overflow: TextOverflow.ellipsis,
                            ),
                          ),
                          const SizedBox(width: 8),
                          GlassStatusPill(
                            label: '${item.totalSold} đã bán',
                            tone: isTop1 ? GlassPillTone.gold : GlassPillTone.obsidian,
                          ),
                        ],
                      ),
                      const SizedBox(height: 8),
                      Row(
                        children: [
                          Expanded(
                            child: ClipRRect(
                              borderRadius: BorderRadius.circular(999),
                              child: LinearProgressIndicator(
                                value: percent,
                                minHeight: 6,
                                backgroundColor: AppTheme.surfaceVariant,
                                valueColor: AlwaysStoppedAnimation<Color>(
                                  isTop1 ? AppTheme.solarGoldDeep : AppTheme.obsidian,
                                ),
                              ),
                            ),
                          ),
                          const SizedBox(width: 10),
                          Text(
                            _formatCompact(item.totalRevenue),
                            style: const TextStyle(
                              fontSize: 11.5,
                              fontWeight: FontWeight.w700,
                              color: AppTheme.textSecondary,
                            ),
                          ),
                        ],
                      ),
                    ],
                  ),
                );
              },
            ),
        ],
      ),
    );
  }

  Widget _buildLowStockCard(List<LowStockItemModel> lowStock) {
    return GlassCard(
      padding: const EdgeInsets.all(18),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              const Expanded(
                child: Text(
                  'Cảnh báo Tồn kho Thấp',
                  style: TextStyle(
                    fontSize: 15.5,
                    fontWeight: FontWeight.w700,
                    color: AppTheme.textPrimary,
                  ),
                  maxLines: 1,
                  overflow: TextOverflow.ellipsis,
                ),
              ),
              const SizedBox(width: 8),
              GlassStatusPill(
                label: '${lowStock.length} mặt hàng',
                tone: lowStock.isNotEmpty ? GlassPillTone.coral : GlassPillTone.mint,
                icon: lowStock.isNotEmpty
                    ? Icons.warning_amber_rounded
                    : Icons.check_circle_outline_rounded,
              ),
            ],
          ),
          const SizedBox(height: 14),
          if (lowStock.isEmpty)
            GlassCard(
              variant: GlassCardVariant.milky,
              borderRadius: 16,
              padding: const EdgeInsets.all(14),
              child: const Row(
                children: [
                  Icon(Icons.verified_rounded, color: AppTheme.success),
                  SizedBox(width: 10),
                  Expanded(
                    child: Text(
                      'Tất cả sản phẩm đều đang ở mức tồn kho an toàn.',
                      style: TextStyle(
                        color: AppTheme.success,
                        fontWeight: FontWeight.w600,
                        fontSize: 13,
                      ),
                    ),
                  ),
                ],
              ),
            )
          else
            ListView.separated(
              shrinkWrap: true,
              physics: const NeverScrollableScrollPhysics(),
              itemCount: lowStock.length,
              separatorBuilder: (_, _) => const Divider(height: 16),
              itemBuilder: (context, index) {
                final item = lowStock[index];
                return Row(
                  children: [
                    Container(
                      width: 38,
                      height: 38,
                      decoration: BoxDecoration(
                        color: AppTheme.errorLight,
                        borderRadius: BorderRadius.circular(12),
                      ),
                      child: const Icon(
                        Icons.inventory_2_outlined,
                        color: AppTheme.error,
                        size: 19,
                      ),
                    ),
                    const SizedBox(width: 12),
                    Expanded(
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Text(
                            item.name,
                            style: const TextStyle(
                              fontWeight: FontWeight.w700,
                              fontSize: 13.5,
                              color: AppTheme.textPrimary,
                            ),
                            maxLines: 1,
                            overflow: TextOverflow.ellipsis,
                          ),
                          Text(
                            'SKU: ${item.sku}',
                            style: const TextStyle(fontSize: 11.5, color: AppTheme.textSecondary),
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
                        Text(
                          'Tồn: ${item.stockQuantity}',
                          style: const TextStyle(
                            fontSize: 13.5,
                            fontWeight: FontWeight.w800,
                            color: AppTheme.error,
                          ),
                        ),
                        Text(
                          'Min: ${item.minStockLevel}',
                          style: const TextStyle(fontSize: 11, color: AppTheme.textTertiary),
                        ),
                      ],
                    ),
                  ],
                );
              },
            ),
        ],
      ),
    );
  }
}
