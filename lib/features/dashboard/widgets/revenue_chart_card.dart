import 'package:flutter/material.dart';
import 'package:intl/intl.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/glass_widgets.dart';

class RevenueChartCard extends StatelessWidget {
  final double revenue;
  final int completedOrders;
  final int lowStock;
  final int expiringCount;
  final List<double> buckets;
  final List<String> labels;
  final NumberFormat currencyFormat;
  final String Function(double) formatCompactVnd;
  final VoidCallback? onTap;

  const RevenueChartCard({
    super.key,
    required this.revenue,
    required this.completedOrders,
    required this.lowStock,
    required this.expiringCount,
    required this.buckets,
    required this.labels,
    required this.currencyFormat,
    required this.formatCompactVnd,
    this.onTap,
  });

  @override
  Widget build(BuildContext context) {
    return GlassCard(
      borderRadius: AppTheme.cardRadius,
      onTap: onTap,
      padding: const EdgeInsets.all(16),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              const Expanded(
                child: Text(
                  'DOANH THU HOÀN TẤT',
                  style: TextStyle(
                    fontSize: 11,
                    fontWeight: FontWeight.w700,
                    letterSpacing: 0.7,
                    color: AppTheme.textSecondary,
                  ),
                ),
              ),
              GlassStatusPill(
                label: '$completedOrders đơn hoàn tất',
                tone: GlassPillTone.mint,
                icon: Icons.trending_up_rounded,
              ),
            ],
          ),
          const SizedBox(height: 6),
          FittedBox(
            fit: BoxFit.scaleDown,
            alignment: Alignment.centerLeft,
            child: Text(
              '${currencyFormat.format(revenue)}đ',
              style: AppTheme.numericStyle(
                fontSize: 26,
                fontWeight: FontWeight.w800,
                color: AppTheme.textPrimary,
                letterSpacing: -0.7,
              ),
            ),
          ),
          const SizedBox(height: 16),
          _buildCapsuleBarChart(buckets, labels),
          const SizedBox(height: 14),
          Container(
            decoration: BoxDecoration(
              color: AppTheme.warmSurface,
              borderRadius: BorderRadius.circular(12),
              border: Border.all(color: AppTheme.borderSubtle),
            ),
            padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 10),
            child: Row(
              children: [
                Expanded(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      const Text(
                        'Tình trạng tồn kho & hạn dùng',
                        style: TextStyle(
                          fontSize: 12.5,
                          fontWeight: FontWeight.w700,
                          color: AppTheme.textPrimary,
                        ),
                        maxLines: 1,
                        overflow: TextOverflow.ellipsis,
                      ),
                      const SizedBox(height: 2),
                      Text(
                        lowStock > 0
                            ? '$lowStock mặt hàng chạm mức tối thiểu • $expiringCount cận/quá hạn'
                            : 'Toàn bộ danh mục đang ở ngưỡng an toàn',
                        style: const TextStyle(
                          fontSize: 11.5,
                          color: AppTheme.textSecondary,
                          fontFeatures: AppTheme.tabularFigures,
                        ),
                        maxLines: 1,
                        overflow: TextOverflow.ellipsis,
                      ),
                    ],
                  ),
                ),
                const SizedBox(width: 8),
                GlassStatusPill(
                  label: lowStock > 0 ? '$lowStock cần nhập' : 'Ổn định',
                  tone: lowStock > 0 ? GlassPillTone.gold : GlassPillTone.obsidian,
                ),
              ],
            ),
          ),
        ],
      ),
    );
  }

  Widget _buildCapsuleBarChart(List<double> values, List<String> labels) {
    double maxVal = 0;
    int maxIdx = values.isNotEmpty ? values.length - 1 : 0;
    for (int i = 0; i < values.length; i++) {
      if (values[i] >= maxVal) {
        maxVal = values[i];
        maxIdx = i;
      }
    }

    final hasData = maxVal > 0;
    const fallbackRatios = [0.42, 0.56, 0.48, 0.72, 0.62, 0.92, 0.58];

    return Container(
      padding: const EdgeInsets.fromLTRB(8, 10, 8, 8),
      decoration: BoxDecoration(
        gradient: LinearGradient(
          begin: Alignment.topCenter,
          end: Alignment.bottomCenter,
          colors: [
            AppTheme.amberSoft.withValues(alpha: 0.25),
            Colors.white.withValues(alpha: 0.55),
          ],
        ),
        borderRadius: BorderRadius.circular(12),
        border: Border.all(color: AppTheme.borderSubtle),
      ),
      child: SizedBox(
        height: 118,
        child: Stack(
          children: [
            // Subtle horizontal guide lines matching Editorial Web chart
            Positioned.fill(
              bottom: 22,
              child: Column(
                mainAxisAlignment: MainAxisAlignment.spaceBetween,
                children: List.generate(
                  3,
                  (_) => Divider(
                    height: 1,
                    color: AppTheme.warmDivider.withValues(alpha: 0.7),
                  ),
                ),
              ),
            ),
            Row(
              crossAxisAlignment: CrossAxisAlignment.end,
              children: List.generate(values.length, (i) {
                final isHighlight = i == maxIdx;
                final ratio = hasData
                    ? (values[i] / maxVal).clamp(0.16, 1.0)
                    : fallbackRatios[i % fallbackRatios.length];

                return Expanded(
                  child: Column(
                    mainAxisAlignment: MainAxisAlignment.end,
                    children: [
                      if (isHighlight && hasData)
                        Container(
                          margin: const EdgeInsets.only(bottom: 4),
                          padding: const EdgeInsets.symmetric(
                            horizontal: 6,
                            vertical: 2,
                          ),
                          decoration: BoxDecoration(
                            gradient: const LinearGradient(
                              colors: [Color(0xFFFDE047), Color(0xFFD97706)],
                            ),
                            borderRadius: BorderRadius.circular(999),
                            boxShadow: [
                              BoxShadow(
                                color: AppTheme.amberAccent.withValues(alpha: 0.3),
                                blurRadius: 6,
                                offset: const Offset(0, 2),
                              ),
                            ],
                          ),
                          child: FittedBox(
                            fit: BoxFit.scaleDown,
                            child: Text(
                              formatCompactVnd(values[i]),
                              style: AppTheme.numericStyle(
                                fontSize: 9.5,
                                fontWeight: FontWeight.w800,
                                color: AppTheme.obsidian,
                              ),
                            ),
                          ),
                        )
                      else
                        const SizedBox(height: 18),
                      Container(
                        width: 20,
                        height: 70 * ratio,
                        decoration: BoxDecoration(
                          gradient: isHighlight
                              ? const LinearGradient(
                                  begin: Alignment.topCenter,
                                  end: Alignment.bottomCenter,
                                  colors: [
                                    Color(0xFFF59E0B),
                                    Color(0xFFD97706),
                                  ],
                                )
                              : const LinearGradient(
                                  begin: Alignment.topCenter,
                                  end: Alignment.bottomCenter,
                                  colors: [
                                    Color(0xFF47433E),
                                    Color(0xFF1F1E1C),
                                  ],
                                ),
                          borderRadius: BorderRadius.circular(999),
                          boxShadow: isHighlight
                              ? [
                                  BoxShadow(
                                    color: AppTheme.amberAccent
                                        .withValues(alpha: 0.38),
                                    blurRadius: 10,
                                    offset: const Offset(0, 4),
                                  ),
                                ]
                              : null,
                        ),
                      ),
                      const SizedBox(height: 6),
                      Text(
                        labels[i],
                        style: TextStyle(
                          fontSize: 10,
                          fontWeight:
                              isHighlight ? FontWeight.w800 : FontWeight.w600,
                          color: isHighlight
                              ? AppTheme.amberAccent
                              : AppTheme.textSecondary,
                          fontFeatures: AppTheme.tabularFigures,
                        ),
                        maxLines: 1,
                        overflow: TextOverflow.ellipsis,
                      ),
                    ],
                  ),
                );
              }),
            ),
          ],
        ),
      ),
    );
  }
}
