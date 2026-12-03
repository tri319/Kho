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
            borderRadius: AppTheme.cardRadius,
            onTap: () => onNavigateTab?.call(3),
            padding: const EdgeInsets.all(14),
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
                        color: AppTheme.warmSurface,
                        shape: BoxShape.circle,
                        border: Border.all(color: AppTheme.border),
                      ),
                      child: const Icon(
                        Icons.north_east_rounded,
                        size: 13,
                        color: AppTheme.obsidian,
                      ),
                    ),
                  ],
                ),
                const SizedBox(height: 12),
                Center(
                  child: GlassRadialGauge(
                    size: 104,
                    progress: paidRatio,
                    centerTitle: '${(paidRatio * 100).round()}%',
                    centerSubtitle: 'ĐÃ THANH TOÁN',
                  ),
                ),
                const SizedBox(height: 10),
                Center(
                  child: Text(
                    'Đã thu $compactPaid',
                    style: AppTheme.numericStyle(
                      fontSize: 11.5,
                      fontWeight: FontWeight.w700,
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
            borderRadius: AppTheme.cardRadius,
            onTap: () => onNavigateTab?.call(1),
            padding: const EdgeInsets.all(14),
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
                      style: AppTheme.numericStyle(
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
                  tone: GlassPillTone.mint,
                ),
                const SizedBox(height: 8),
                _buildMiniConversionBar(
                  label: 'Tồn kho thấp',
                  valueText: '$lowStock SP',
                  tone: lowStock > 0 ? GlassPillTone.gold : GlassPillTone.obsidian,
                ),
                const SizedBox(height: 8),
                _buildMiniConversionBar(
                  label: 'Cận / Quá hạn',
                  valueText: '$expiringCount SP',
                  tone: expiringCount > 0
                      ? GlassPillTone.coral
                      : GlassPillTone.frosted,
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
    Color? borderColor;

    if (tone == GlassPillTone.mint) {
      bg = AppTheme.emeraldLight;
      fg = AppTheme.emerald;
      borderColor = const Color(0xFFA7F3D0);
    } else if (tone == GlassPillTone.gold) {
      bg = AppTheme.amberSoft;
      fg = AppTheme.warning;
      borderColor = const Color(0xFFFDE68A);
    } else if (tone == GlassPillTone.obsidian) {
      bg = AppTheme.obsidian;
      fg = AppTheme.textOnDark;
    } else if (tone == GlassPillTone.coral) {
      bg = AppTheme.errorLight;
      fg = AppTheme.error;
      borderColor = const Color(0xFFFECACA);
    } else {
      bg = AppTheme.warmSurface;
      fg = AppTheme.textPrimary;
      borderColor = AppTheme.border;
    }

    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 7),
      decoration: BoxDecoration(
        color: bg,
        borderRadius: BorderRadius.circular(10),
        border: borderColor != null ? Border.all(color: borderColor) : null,
      ),
      child: Row(
        mainAxisAlignment: MainAxisAlignment.spaceBetween,
        children: [
          Flexible(
            child: Text(
              label,
              style: TextStyle(
                fontSize: 11,
                fontWeight: FontWeight.w600,
                color: fg,
              ),
              maxLines: 1,
              overflow: TextOverflow.ellipsis,
            ),
          ),
          const SizedBox(width: 4),
          Text(
            valueText,
            style: TextStyle(
              fontSize: 11,
              fontWeight: FontWeight.w800,
              color: fg,
              fontFeatures: AppTheme.tabularFigures,
            ),
          ),
        ],
      ),
    );
  }
}
