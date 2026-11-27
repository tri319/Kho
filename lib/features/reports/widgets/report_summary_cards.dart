import 'package:flutter/material.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../../../data/models/report_model.dart';

class ReportSummaryCards extends StatelessWidget {
  final OverviewReportModel report;
  final String Function(double) formatCurrency;
  final String Function(double) formatCompact;

  const ReportSummaryCards({
    super.key,
    required this.report,
    required this.formatCurrency,
    required this.formatCompact,
  });

  @override
  Widget build(BuildContext context) {
    return Column(
      children: [
        _buildKpiGrid(),
        const SizedBox(height: 14),
        _buildFinancialFunnelCard(),
      ],
    );
  }

  Widget _buildKpiGrid() {
    return Column(
      children: [
        Row(
          children: [
            Expanded(
              child: _buildMetricCard(
                title: 'Tổng doanh thu',
                value: formatCurrency(report.totalRevenue),
                icon: Icons.payments_rounded,
                isGoldBadge: true,
              ),
            ),
            const SizedBox(width: 10),
            Expanded(
              child: _buildMetricCard(
                title: 'Giá trị tồn kho',
                value: formatCurrency(report.totalInventoryValue),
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
                  style: const TextStyle(fontSize: 12, fontWeight: FontWeight.w600, color: AppTheme.textSecondary),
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
                child: Icon(icon, size: 16, color: isGoldBadge ? AppTheme.obsidian : AppTheme.textOnDark),
              ),
            ],
          ),
          const SizedBox(height: 10),
          FittedBox(
            fit: BoxFit.scaleDown,
            alignment: Alignment.centerLeft,
            child: Text(
              value,
              style: const TextStyle(fontSize: 18, fontWeight: FontWeight.w800, color: AppTheme.textPrimary, letterSpacing: -0.4),
            ),
          ),
          if (subValue != null) ...[
            const SizedBox(height: 2),
            Text(subValue, style: const TextStyle(fontSize: 11, color: AppTheme.textTertiary), maxLines: 1, overflow: TextOverflow.ellipsis),
          ],
        ],
      ),
    );
  }

  Widget _buildFinancialFunnelCard() {
    final rev = report.totalRevenue > 0 ? report.totalRevenue : 1.0;
    final cogsRatio = (report.totalCostOfGoodsSold / rev).clamp(0.12, 1.0);
    final profitRatio = (report.grossProfit.abs() / rev).clamp(0.15, 1.0);
    final debtRatio = (report.totalCustomerDebt / rev).clamp(0.10, 1.0);

    return GlassCard(
      padding: const EdgeInsets.all(18),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              const Expanded(
                child: Text(
                  'Phễu Lợi nhuận gộp & Công nợ',
                  style: TextStyle(fontSize: 15.5, fontWeight: FontWeight.w700, color: AppTheme.textPrimary),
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
          _buildFunnelStageRow('01', 'Tổng doanh thu bán hàng', formatCompact(report.totalRevenue), 1.0, AppTheme.obsidian, Colors.white),
          const SizedBox(height: 10),
          _buildFunnelStageRow('02', 'Lợi nhuận gộp thực tế', formatCompact(report.grossProfit), profitRatio, AppTheme.solarGold, AppTheme.obsidian),
          const SizedBox(height: 10),
          _buildFunnelStageRow('03', 'Giá vốn hàng bán (COGS)', formatCompact(report.totalCostOfGoodsSold), cogsRatio, const Color(0xFF7B7267), Colors.white),
          const SizedBox(height: 10),
          _buildFunnelStageRow(
            '04',
            'Công nợ khách hàng (${report.debtOrdersCount} đơn)',
            formatCompact(report.totalCustomerDebt),
            debtRatio,
            report.totalCustomerDebt > 0 ? AppTheme.error : const Color(0xFF9C9388),
            Colors.white,
          ),
          const SizedBox(height: 16),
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
                      const Text('Vốn tồn kho hiện tại', style: TextStyle(fontSize: 11, fontWeight: FontWeight.w600, color: AppTheme.textSecondary), maxLines: 1, overflow: TextOverflow.ellipsis),
                      const SizedBox(height: 4),
                      FittedBox(
                        fit: BoxFit.scaleDown,
                        alignment: Alignment.centerLeft,
                        child: Text(formatCurrency(report.totalInventoryCostValue), style: const TextStyle(fontSize: 15, fontWeight: FontWeight.w800, color: AppTheme.textPrimary)),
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
                      Text('Lợi nhuận gộp', style: TextStyle(fontSize: 11, fontWeight: FontWeight.w600, color: Colors.white.withValues(alpha: 0.72)), maxLines: 1, overflow: TextOverflow.ellipsis),
                      const SizedBox(height: 4),
                      FittedBox(
                        fit: BoxFit.scaleDown,
                        alignment: Alignment.centerLeft,
                        child: Text(formatCurrency(report.grossProfit), style: const TextStyle(fontSize: 15, fontWeight: FontWeight.w800, color: AppTheme.solarGold)),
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

  Widget _buildFunnelStageRow(String indexLabel, String title, String amountLabel, double ratio, Color barColor, Color textOnBar) {
    return Row(
      children: [
        Container(
          width: 26,
          height: 26,
          decoration: BoxDecoration(color: Colors.white.withValues(alpha: 0.82), shape: BoxShape.circle),
          child: Center(
            child: Text(indexLabel, style: const TextStyle(fontSize: 10.5, fontWeight: FontWeight.w800, color: AppTheme.obsidian)),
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
                    child: Text(title, style: const TextStyle(fontSize: 11.5, fontWeight: FontWeight.w600, color: AppTheme.textPrimary), maxLines: 1, overflow: TextOverflow.ellipsis),
                  ),
                  const SizedBox(width: 8),
                  Text(amountLabel, style: const TextStyle(fontSize: 11.5, fontWeight: FontWeight.w800, color: AppTheme.textPrimary)),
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
                        decoration: BoxDecoration(color: Colors.white.withValues(alpha: 0.45), borderRadius: BorderRadius.circular(999)),
                      ),
                      Container(
                        height: 16,
                        width: barWidth,
                        padding: const EdgeInsets.symmetric(horizontal: 8),
                        alignment: Alignment.centerRight,
                        decoration: BoxDecoration(color: barColor, borderRadius: BorderRadius.circular(999)),
                        child: Text('${(ratio * 100).round()}%', style: TextStyle(fontSize: 9.5, fontWeight: FontWeight.w800, color: textOnBar)),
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
}
