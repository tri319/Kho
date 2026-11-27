import 'package:flutter/material.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/glass_widgets.dart';

class LowStockAlertList extends StatelessWidget {
  final double paidRatio;
  final String compactPaid;
  final double stockHealthRatio;
  final int safeStockCount;
  final int lowStock;
  final int expiringCount;
  final ValueChanged<int>? onNavigateTab;

  const LowStockAlertList({
    super.key,
    required this.paidRatio,
    required this.compactPaid,
    required this.stockHealthRatio,
    required this.safeStockCount,
    required this.lowStock,
    required this.expiringCount,
    this.onNavigateTab,
  });

  @override
  Widget build(BuildContext context) {
    return Row(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Expanded(
          child: GlassCard(
            onTap: () => onNavigateTab?.call(3),
            padding: const EdgeInsets.all(15),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Row(
                  children: [
                    const Expanded(
                      child: Text(
                        'Tỷ lệ Thu tiền',
                        style: TextStyle(
                          fontSize: 13.5,
                          fontWeight: FontWeight.w700,
                          color: AppTheme.textPrimary,
                        ),
                        maxLines: 1,
                        overflow: TextOverflow.ellipsis,
                      ),
                    ),
                    Container(
                      width: 24,
                      height: 24,
                      decoration: BoxDecoration(
                        color: Colors.white.withValues(alpha: 0.8),
                        shape: BoxShape.circle,
                      ),
                      child: const Icon(Icons.north_east_rounded, size: 13, color: AppTheme.obsidian),
                    ),
                  ],
                ),
                const SizedBox(height: 12),
                Center(
                  child: GlassRadialGauge(
                    size: 108,
                    progress: paidRatio,
                    centerTitle: '${(paidRatio * 100).round()}%',
                    centerSubtitle: 'ĐÃ THANH TOÁN',
                  ),
                ),
                const SizedBox(height: 10),
                Center(
                  child: Text(
                    'Đã thu $compactPaid',
                    style: const TextStyle(
                      fontSize: 11.5,
                      fontWeight: FontWeight.w600,
                      color: AppTheme.textSecondary,
                    ),
                    maxLines: 1,
                    overflow: TextOverflow.ellipsis,
                  ),
                ),
              ],
            ),
          ),
        ),
        const SizedBox(width: 12),
        Expanded(
          child: GlassCard(
            onTap: () => onNavigateTab?.call(1),
            padding: const EdgeInsets.all(15),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Row(
                  children: [
                    const Expanded(
                      child: Text(
                        'Sức khỏe Kho',
                        style: TextStyle(
                          fontSize: 13.5,
                          fontWeight: FontWeight.w700,
                          color: AppTheme.textPrimary,
                        ),
                        maxLines: 1,
                        overflow: TextOverflow.ellipsis,
                      ),
                    ),
                    Text(
                      '${(stockHealthRatio * 100).round()}%',
                      style: const TextStyle(
                        fontSize: 18,
                        fontWeight: FontWeight.w800,
                        color: AppTheme.textPrimary,
                      ),
                    ),
                  ],
                ),
                const SizedBox(height: 12),
                _buildMiniConversionBar(
                  label: 'Đủ tồn kho',
                  valueText: '$safeStockCount SP',
                  tone: GlassPillTone.gold,
                ),
                const SizedBox(height: 8),
                _buildMiniConversionBar(
                  label: 'Tồn kho thấp',
                  valueText: '$lowStock SP',
                  tone: GlassPillTone.obsidian,
                ),
                const SizedBox(height: 8),
                _buildMiniConversionBar(
                  label: 'Cận / Quá hạn',
                  valueText: '$expiringCount SP',
                  tone: expiringCount > 0 ? GlassPillTone.coral : GlassPillTone.frosted,
                ),
              ],
            ),
          ),
        ),
      ],
    );
  }

  Widget _buildMiniConversionBar({
    required String label,
    required String valueText,
    required GlassPillTone tone,
  }) {
    Color bg;
    Color fg;
    if (tone == GlassPillTone.gold) {
      bg = AppTheme.solarGold;
      fg = AppTheme.obsidian;
    } else if (tone == GlassPillTone.obsidian) {
      bg = AppTheme.obsidian;
      fg = AppTheme.textOnDark;
    } else if (tone == GlassPillTone.coral) {
      bg = AppTheme.errorLight;
      fg = AppTheme.error;
    } else {
      bg = Colors.white.withValues(alpha: 0.78);
      fg = AppTheme.textPrimary;
    }

    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 7),
      decoration: BoxDecoration(color: bg, borderRadius: BorderRadius.circular(11)),
      child: Row(
        mainAxisAlignment: MainAxisAlignment.spaceBetween,
        children: [
          Flexible(
            child: Text(
              label,
              style: TextStyle(fontSize: 11, fontWeight: FontWeight.w600, color: fg),
              maxLines: 1,
              overflow: TextOverflow.ellipsis,
            ),
          ),
          const SizedBox(width: 4),
          Text(valueText, style: TextStyle(fontSize: 11, fontWeight: FontWeight.w800, color: fg)),
        ],
      ),
    );
  }
}
