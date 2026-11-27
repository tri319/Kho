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
      onTap: onTap,
      padding: const EdgeInsets.all(18),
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
          const SizedBox(height: 4),
          FittedBox(
            fit: BoxFit.scaleDown,
            alignment: Alignment.centerLeft,
            child: Text(
              '${currencyFormat.format(revenue)}đ',
              style: const TextStyle(
                fontSize: 27,
                fontWeight: FontWeight.w800,
                color: AppTheme.textPrimary,
                letterSpacing: -0.8,
              ),
            ),
          ),
          const SizedBox(height: 16),
          _buildCapsuleBarChart(buckets, labels),
          const SizedBox(height: 14),
          GlassCard(
            variant: GlassCardVariant.milky,
            borderRadius: 16,
            padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 10),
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
                      Text(
                        lowStock > 0
                            ? '$lowStock mặt hàng chạm mức tối thiểu • $expiringCount cận/quá hạn'
                            : 'Toàn bộ danh mục đang ở ngưỡng an toàn',
                        style: const TextStyle(
                          fontSize: 11,
                          color: AppTheme.textSecondary,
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
    int maxIdx = values.length - 1;
    for (int i = 0; i < values.length; i++) {
      if (values[i] >= maxVal) {
        maxVal = values[i];
        maxIdx = i;
      }
    }

    final hasData = maxVal > 0;
    const fallbackRatios = [0.42, 0.56, 0.48, 0.72, 0.62, 0.92];

    return SizedBox(
      height: 116,
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.end,
        children: List.generate(values.length, (i) {
          final isHighlight = i == maxIdx;
          final ratio = hasData
              ? (values[i] / maxVal).clamp(0.18, 1.0)
              : fallbackRatios[i % fallbackRatios.length];

          return Expanded(
            child: Column(
              mainAxisAlignment: MainAxisAlignment.end,
              children: [
                if (isHighlight && hasData)
                  Container(
                    margin: const EdgeInsets.only(bottom: 4),
                    padding: const EdgeInsets.symmetric(horizontal: 6, vertical: 2),
                    decoration: BoxDecoration(
                      color: AppTheme.solarGold,
                      borderRadius: BorderRadius.circular(999),
                    ),
                    child: FittedBox(
                      fit: BoxFit.scaleDown,
                      child: Text(
                        formatCompactVnd(values[i]),
                        style: const TextStyle(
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
                  width: 18,
                  height: 70 * ratio,
                  decoration: BoxDecoration(
                    gradient: isHighlight
                        ? const LinearGradient(
                            begin: Alignment.topCenter,
                            end: Alignment.bottomCenter,
                            colors: [Color(0xFFF9DE5B), Color(0xFFE5B81B)],
                          )
                        : const LinearGradient(
                            begin: Alignment.topCenter,
                            end: Alignment.bottomCenter,
                            colors: [Color(0xFF383531), Color(0xFF1F1E1C)],
                          ),
                    borderRadius: BorderRadius.circular(999),
                    boxShadow: isHighlight
                        ? [
                            BoxShadow(
                              color: AppTheme.solarGold.withValues(alpha: 0.45),
                              blurRadius: 12,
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
                    fontWeight: isHighlight ? FontWeight.w800 : FontWeight.w500,
                    color: isHighlight ? AppTheme.textPrimary : AppTheme.textSecondary,
                  ),
                  maxLines: 1,
                  overflow: TextOverflow.ellipsis,
                ),
              ],
            ),
          );
        }),
      ),
    );
  }
}
