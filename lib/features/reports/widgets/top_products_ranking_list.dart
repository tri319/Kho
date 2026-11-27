import 'package:flutter/material.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../../../data/models/report_model.dart';

class TopProductsRankingList extends StatelessWidget {
  final List<TopSellingItemModel> topSelling;
  final List<LowStockItemModel> lowStock;
  final String Function(double) formatCompact;

  const TopProductsRankingList({
    super.key,
    required this.topSelling,
    required this.lowStock,
    required this.formatCompact,
  });

  @override
  Widget build(BuildContext context) {
    return Column(
      children: [
        _buildTopSellingCard(),
        const SizedBox(height: 14),
        _buildLowStockCard(),
      ],
    );
  }

  Widget _buildTopSellingCard() {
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
                  style: TextStyle(fontSize: 15.5, fontWeight: FontWeight.w700, color: AppTheme.textPrimary),
                ),
              ),
              GlassStatusPill(label: 'Bán chạy', tone: GlassPillTone.gold, icon: Icons.star_rounded),
            ],
          ),
          const SizedBox(height: 14),
          if (topSelling.isEmpty)
            const Padding(
              padding: EdgeInsets.symmetric(vertical: 20),
              child: Center(
                child: Text('Chưa có đơn hàng nào được ghi nhận', style: TextStyle(color: AppTheme.textSecondary)),
              ),
            )
          else
            ListView.separated(
              shrinkWrap: true,
              physics: const NeverScrollableScrollPhysics(),
              itemCount: topSelling.length,
              separatorBuilder: (_, _) => const SizedBox(height: 10),
              itemBuilder: (_, index) {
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
                              style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 13.5, color: AppTheme.textPrimary),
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
                                valueColor: AlwaysStoppedAnimation<Color>(isTop1 ? AppTheme.solarGoldDeep : AppTheme.obsidian),
                              ),
                            ),
                          ),
                          const SizedBox(width: 10),
                          Text(
                            formatCompact(item.totalRevenue),
                            style: const TextStyle(fontSize: 11.5, fontWeight: FontWeight.w700, color: AppTheme.textSecondary),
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

  Widget _buildLowStockCard() {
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
                  style: TextStyle(fontSize: 15.5, fontWeight: FontWeight.w700, color: AppTheme.textPrimary),
                  maxLines: 1,
                  overflow: TextOverflow.ellipsis,
                ),
              ),
              const SizedBox(width: 8),
              GlassStatusPill(
                label: '${lowStock.length} mặt hàng',
                tone: lowStock.isNotEmpty ? GlassPillTone.coral : GlassPillTone.mint,
                icon: lowStock.isNotEmpty ? Icons.warning_amber_rounded : Icons.check_circle_outline_rounded,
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
                      style: TextStyle(color: AppTheme.success, fontWeight: FontWeight.w600, fontSize: 13),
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
              itemBuilder: (_, index) {
                final item = lowStock[index];
                return Row(
                  children: [
                    Container(
                      width: 38,
                      height: 38,
                      decoration: BoxDecoration(color: AppTheme.errorLight, borderRadius: BorderRadius.circular(12)),
                      child: const Icon(Icons.inventory_2_outlined, color: AppTheme.error, size: 19),
                    ),
                    const SizedBox(width: 12),
                    Expanded(
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Text(
                            item.name,
                            style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 13.5, color: AppTheme.textPrimary),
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
                        Text('Tồn: ${item.stockQuantity}', style: const TextStyle(fontSize: 13.5, fontWeight: FontWeight.w800, color: AppTheme.error)),
                        Text('Min: ${item.minStockLevel}', style: const TextStyle(fontSize: 11, color: AppTheme.textTertiary)),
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
