import 'package:flutter/material.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/glass_widgets.dart';

class DashboardKpiGrid extends StatelessWidget {
  final int totalProducts;
  final int pendingOrders;
  final String compactRevenue;
  final int donePercent;
  final int safeStockPercent;
  final int paidPercent;
  final ValueChanged<int>? onNavigateTab;

  const DashboardKpiGrid({
    super.key,
    required this.totalProducts,
    required this.pendingOrders,
    required this.compactRevenue,
    required this.donePercent,
    required this.safeStockPercent,
    required this.paidPercent,
    this.onNavigateTab,
  });

  @override
  Widget build(BuildContext context) {
    return GlassCard(
      padding: const EdgeInsets.fromLTRB(16, 14, 16, 14),
      child: Column(
        children: [
          Row(
            children: [
              Expanded(
                child: _buildTopHeadlineStat(
                  dotColor: AppTheme.success,
                  value: '$totalProducts',
                  label: 'DANH MỤC SP',
                  onTap: () => onNavigateTab?.call(1),
                ),
              ),
              Container(width: 1, height: 34, color: AppTheme.warmDivider),
              Expanded(
                child: _buildTopHeadlineStat(
                  dotColor: AppTheme.solarGold,
                  value: '$pendingOrders',
                  label: 'ĐƠN CHỜ XỬ LÝ',
                  onTap: () => onNavigateTab?.call(3),
                ),
              ),
              Container(width: 1, height: 34, color: AppTheme.warmDivider),
              Expanded(
                child: _buildTopHeadlineStat(
                  dotColor: AppTheme.obsidian,
                  value: compactRevenue,
                  label: 'DOANH THU',
                  onTap: () => onNavigateTab?.call(6),
                ),
              ),
            ],
          ),
          const SizedBox(height: 14),
          _buildSegmentedOverviewBar(
            donePercent: donePercent,
            safeStockPercent: safeStockPercent,
            paidPercent: paidPercent,
          ),
        ],
      ),
    );
  }

  Widget _buildTopHeadlineStat({
    required Color dotColor,
    required String value,
    required String label,
    VoidCallback? onTap,
  }) {
    return InkWell(
      borderRadius: BorderRadius.circular(12),
      onTap: onTap,
      child: Padding(
        padding: const EdgeInsets.symmetric(horizontal: 6, vertical: 2),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Row(
              children: [
                Container(
                  width: 7,
                  height: 7,
                  decoration: BoxDecoration(color: dotColor, shape: BoxShape.circle),
                ),
                const SizedBox(width: 6),
                Expanded(
                  child: FittedBox(
                    fit: BoxFit.scaleDown,
                    alignment: Alignment.centerLeft,
                    child: Text(
                      value,
                      style: const TextStyle(
                        fontSize: 22,
                        fontWeight: FontWeight.w700,
                        color: AppTheme.textPrimary,
                        letterSpacing: -0.6,
                      ),
                    ),
                  ),
                ),
              ],
            ),
            const SizedBox(height: 2),
            Text(
              label,
              style: const TextStyle(
                fontSize: 9.5,
                fontWeight: FontWeight.w700,
                letterSpacing: 0.4,
                color: AppTheme.textSecondary,
              ),
              maxLines: 1,
              overflow: TextOverflow.ellipsis,
            ),
          ],
        ),
      ),
    );
  }

  Widget _buildSegmentedOverviewBar({
    required int donePercent,
    required int safeStockPercent,
    required int paidPercent,
  }) {
    return Column(
      children: [
        const Row(
          children: [
            Expanded(
              flex: 3,
              child: Text(
                'Đơn hoàn tất',
                style: TextStyle(fontSize: 10, color: AppTheme.textSecondary, fontWeight: FontWeight.w600),
                maxLines: 1,
                overflow: TextOverflow.ellipsis,
              ),
            ),
            SizedBox(width: 6),
            Expanded(
              flex: 3,
              child: Text(
                'Kho an toàn',
                style: TextStyle(fontSize: 10, color: AppTheme.textSecondary, fontWeight: FontWeight.w600),
                maxLines: 1,
                overflow: TextOverflow.ellipsis,
              ),
            ),
            SizedBox(width: 6),
            Expanded(
              flex: 4,
              child: Text(
                'Tỷ lệ thu tiền',
                style: TextStyle(fontSize: 10, color: AppTheme.textSecondary, fontWeight: FontWeight.w600),
                maxLines: 1,
                overflow: TextOverflow.ellipsis,
              ),
            ),
          ],
        ),
        const SizedBox(height: 5),
        Row(
          children: [
            Expanded(
              flex: 3,
              child: Container(
                height: 26,
                padding: const EdgeInsets.symmetric(horizontal: 10),
                alignment: Alignment.centerLeft,
                decoration: BoxDecoration(
                  color: AppTheme.obsidian,
                  borderRadius: BorderRadius.circular(999),
                ),
                child: Text(
                  '$donePercent%',
                  style: const TextStyle(
                    fontSize: 11,
                    fontWeight: FontWeight.w700,
                    color: AppTheme.textOnDark,
                  ),
                ),
              ),
            ),
            const SizedBox(width: 6),
            Expanded(
              flex: 3,
              child: Container(
                height: 26,
                padding: const EdgeInsets.symmetric(horizontal: 10),
                alignment: Alignment.centerLeft,
                decoration: BoxDecoration(
                  color: AppTheme.solarGold,
                  borderRadius: BorderRadius.circular(999),
                ),
                child: Text(
                  '$safeStockPercent%',
                  style: const TextStyle(
                    fontSize: 11,
                    fontWeight: FontWeight.w800,
                    color: AppTheme.obsidian,
                  ),
                ),
              ),
            ),
            const SizedBox(width: 6),
            Expanded(
              flex: 4,
              child: Container(
                height: 26,
                padding: const EdgeInsets.symmetric(horizontal: 10),
                alignment: Alignment.centerLeft,
                decoration: BoxDecoration(
                  color: Colors.white.withValues(alpha: 0.78),
                  borderRadius: BorderRadius.circular(999),
                  border: Border.all(color: Colors.white),
                ),
                child: Text(
                  '$paidPercent% thanh toán',
                  style: const TextStyle(
                    fontSize: 11,
                    fontWeight: FontWeight.w700,
                    color: AppTheme.textPrimary,
                  ),
                  maxLines: 1,
                  overflow: TextOverflow.ellipsis,
                ),
              ),
            ),
          ],
        ),
      ],
    );
  }
}
