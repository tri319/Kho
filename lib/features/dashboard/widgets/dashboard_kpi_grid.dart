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
      borderRadius: AppTheme.cardRadius,
      padding: const EdgeInsets.all(12),
      child: Column(
        children: [
          Row(
            children: [
              Expanded(
                child: _buildKpiTile(
                  icon: Icons.inventory_2_rounded,
                  iconBg: AppTheme.emeraldLight,
                  iconFg: AppTheme.emerald,
                  value: '$totalProducts',
                  label: 'DANH MỤC SP',
                  onTap: () => onNavigateTab?.call(1),
                ),
              ),
              const SizedBox(width: 8),
              Expanded(
                child: _buildKpiTile(
                  icon: Icons.pending_actions_rounded,
                  iconBg: AppTheme.warningLight,
                  iconFg: AppTheme.amberAccent,
                  value: '$pendingOrders',
                  label: 'ĐƠN CHỜ XỬ LÝ',
                  onTap: () => onNavigateTab?.call(3),
                ),
              ),
              const SizedBox(width: 8),
              Expanded(
                child: _buildKpiTile(
                  icon: Icons.payments_rounded,
                  iconBg: AppTheme.surfaceVariant,
                  iconFg: AppTheme.obsidian,
                  value: compactRevenue,
                  label: 'DOANH THU',
                  onTap: () => onNavigateTab?.call(6),
                ),
              ),
            ],
          ),
          const SizedBox(height: 12),
          _buildSegmentedOverviewBar(
            donePercent: donePercent,
            safeStockPercent: safeStockPercent,
            paidPercent: paidPercent,
          ),
        ],
      ),
    );
  }

  Widget _buildKpiTile({
    required IconData icon,
    required Color iconBg,
    required Color iconFg,
    required String value,
    required String label,
    VoidCallback? onTap,
  }) {
    return Material(
      color: Colors.transparent,
      borderRadius: BorderRadius.circular(12),
      child: InkWell(
        borderRadius: BorderRadius.circular(12),
        onTap: onTap,
        child: Ink(
          padding: const EdgeInsets.all(9),
          decoration: BoxDecoration(
            color: AppTheme.warmSurface,
            borderRadius: BorderRadius.circular(12),
            border: Border.all(color: AppTheme.borderSubtle, width: 1),
          ),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Row(
                mainAxisAlignment: MainAxisAlignment.spaceBetween,
                children: [
                  Container(
                    width: 26,
                    height: 26,
                    decoration: BoxDecoration(
                      color: iconBg,
                      borderRadius: BorderRadius.circular(8),
                    ),
                    child: Icon(icon, size: 15, color: iconFg),
                  ),
                  const Icon(
                    Icons.north_east_rounded,
                    size: 12,
                    color: AppTheme.textTertiary,
                  ),
                ],
              ),
              const SizedBox(height: 8),
              FittedBox(
                fit: BoxFit.scaleDown,
                alignment: Alignment.centerLeft,
                child: Text(
                  value,
                  style: AppTheme.numericStyle(
                    fontSize: 21,
                    fontWeight: FontWeight.w800,
                    color: AppTheme.textPrimary,
                    letterSpacing: -0.6,
                  ),
                ),
              ),
              const SizedBox(height: 2),
              Text(
                label,
                style: const TextStyle(
                  fontSize: 9.5,
                  fontWeight: FontWeight.w700,
                  letterSpacing: 0.25,
                  color: AppTheme.textSecondary,
                ),
                maxLines: 1,
                overflow: TextOverflow.ellipsis,
              ),
            ],
          ),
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
                style: TextStyle(
                  fontSize: 10,
                  color: AppTheme.textSecondary,
                  fontWeight: FontWeight.w600,
                ),
                maxLines: 1,
                overflow: TextOverflow.ellipsis,
              ),
            ),
            SizedBox(width: 6),
            Expanded(
              flex: 3,
              child: Text(
                'Kho an toàn',
                style: TextStyle(
                  fontSize: 10,
                  color: AppTheme.textSecondary,
                  fontWeight: FontWeight.w600,
                ),
                maxLines: 1,
                overflow: TextOverflow.ellipsis,
              ),
            ),
            SizedBox(width: 6),
            Expanded(
              flex: 4,
              child: Text(
                'Tỷ lệ thu tiền',
                style: TextStyle(
                  fontSize: 10,
                  color: AppTheme.textSecondary,
                  fontWeight: FontWeight.w600,
                ),
                maxLines: 1,
                overflow: TextOverflow.ellipsis,
              ),
            ),
          ],
        ),
        const SizedBox(height: 6),
        Row(
          children: [
            Expanded(
              flex: 3,
              child: Container(
                height: 26,
                padding: const EdgeInsets.symmetric(horizontal: 10),
                alignment: Alignment.centerLeft,
                decoration: BoxDecoration(
                  gradient: AppTheme.primaryGradient,
                  borderRadius: BorderRadius.circular(999),
                ),
                child: Text(
                  '$donePercent%',
                  style: AppTheme.numericStyle(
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
                  gradient: const LinearGradient(
                    colors: [Color(0xFFFDE047), Color(0xFFF59E0B)],
                  ),
                  borderRadius: BorderRadius.circular(999),
                ),
                child: Text(
                  '$safeStockPercent%',
                  style: AppTheme.numericStyle(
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
                  color: Colors.white,
                  borderRadius: BorderRadius.circular(999),
                  border: Border.all(color: AppTheme.border),
                ),
                child: Text(
                  '$paidPercent% thanh toán',
                  style: AppTheme.numericStyle(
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
