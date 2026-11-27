import 'package:flutter/material.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../../../data/models/report_model.dart';

class ReportChartsView extends StatelessWidget {
  final OverviewReportModel report;
  final String Function(double) formatCompact;

  const ReportChartsView({
    super.key,
    required this.report,
    required this.formatCompact,
  });

  @override
  Widget build(BuildContext context) {
    return Column(
      children: [
        _buildRevenueTrendCard(report.dailyRevenueLast7Days),
        const SizedBox(height: 14),
        _buildCapitalDonutCard(),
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
          const Row(
            children: [
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      'Doanh thu 7 ngày gần nhất',
                      style: TextStyle(fontSize: 15.5, fontWeight: FontWeight.w700, color: AppTheme.textPrimary),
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
              SizedBox(width: 8),
              GlassStatusPill(label: '7 ngày', tone: GlassPillTone.obsidian),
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
                              color: isPeak ? AppTheme.solarGold : Colors.white.withValues(alpha: 0.72),
                              borderRadius: BorderRadius.circular(999),
                            ),
                            child: FittedBox(
                              fit: BoxFit.scaleDown,
                              child: Text(
                                formatCompact(day.revenue),
                                style: const TextStyle(fontSize: 9, fontWeight: FontWeight.w800, color: AppTheme.obsidian),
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

  Widget _buildCapitalDonutCard() {
    final segments = [
      GlassDonutSegment(
        value: report.grossProfit > 0 ? report.grossProfit : 1,
        color: AppTheme.solarGold,
        label: 'Lợi nhuận gộp',
        formattedValue: formatCompact(report.grossProfit),
      ),
      GlassDonutSegment(
        value: report.totalCostOfGoodsSold > 0 ? report.totalCostOfGoodsSold : 1,
        color: AppTheme.obsidian,
        label: 'Giá vốn hàng bán',
        formattedValue: formatCompact(report.totalCostOfGoodsSold),
      ),
      GlassDonutSegment(
        value: report.totalInventoryCostValue > 0 ? report.totalInventoryCostValue : 1,
        color: const Color(0xFF7D7265),
        label: 'Vốn tồn kho',
        formattedValue: formatCompact(report.totalInventoryCostValue),
      ),
      GlassDonutSegment(
        value: report.totalCustomerDebt > 0 ? report.totalCustomerDebt : 0.1,
        color: const Color(0xFFD97757),
        label: 'Công nợ phải thu',
        formattedValue: formatCompact(report.totalCustomerDebt),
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
                  style: TextStyle(fontSize: 15.5, fontWeight: FontWeight.w700, color: AppTheme.textPrimary),
                  maxLines: 1,
                  overflow: TextOverflow.ellipsis,
                ),
              ),
              const SizedBox(width: 8),
              GlassStatusPill(label: '${report.completedOrders}/${report.totalOrders} đơn', tone: GlassPillTone.frosted),
            ],
          ),
          const SizedBox(height: 16),
          Row(
            children: [
              GlassDonutChart(
                size: 118,
                segments: segments,
                centerTopLabel: 'DOANH THU',
                centerValue: formatCompact(report.totalRevenue),
              ),
              const SizedBox(width: 16),
              Expanded(
                child: Column(
                  children: segments.map((s) {
                    return Padding(
                      padding: const EdgeInsets.symmetric(vertical: 5),
                      child: Row(
                        children: [
                          Container(width: 8, height: 8, decoration: BoxDecoration(color: s.color, shape: BoxShape.circle)),
                          const SizedBox(width: 8),
                          Expanded(
                            child: Text(
                              s.label,
                              style: const TextStyle(fontSize: 12, color: AppTheme.textSecondary, fontWeight: FontWeight.w500),
                              maxLines: 1,
                              overflow: TextOverflow.ellipsis,
                            ),
                          ),
                          const SizedBox(width: 6),
                          Text(s.formattedValue, style: const TextStyle(fontSize: 12, fontWeight: FontWeight.w800, color: AppTheme.textPrimary)),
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
}
