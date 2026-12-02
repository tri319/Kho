import 'package:flutter/material.dart';
import 'package:intl/intl.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../../../data/models/dashboard_summary_model.dart';
import '../../orders/screens/order_detail_screen.dart';

class RecentOrdersSection extends StatelessWidget {
  final List<DashboardRecentOrderModel> recentOrders;
  final NumberFormat currencyFormat;
  final VoidCallback? onViewAll;

  const RecentOrdersSection({
    super.key,
    required this.recentOrders,
    required this.currencyFormat,
    this.onViewAll,
  });

  @override
  Widget build(BuildContext context) {
    final displayOrders = recentOrders.take(5).toList();

    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Row(
          mainAxisAlignment: MainAxisAlignment.spaceBetween,
          children: [
            const Text(
              'Đơn hàng gần đây',
              style: TextStyle(
                fontSize: 16,
                fontWeight: FontWeight.w700,
                color: AppTheme.textPrimary,
                letterSpacing: -0.3,
              ),
            ),
            GestureDetector(
              onTap: onViewAll,
              child: Container(
                padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 6),
                decoration: BoxDecoration(
                  color: Colors.white.withValues(alpha: 0.72),
                  borderRadius: BorderRadius.circular(999),
                  border: Border.all(color: Colors.white),
                ),
                child: const Row(
                  mainAxisSize: MainAxisSize.min,
                  children: [
                    Text(
                      'Xem tất cả',
                      style: TextStyle(fontSize: 12, fontWeight: FontWeight.w700, color: AppTheme.obsidian),
                    ),
                    SizedBox(width: 4),
                    Icon(Icons.arrow_forward_rounded, size: 13, color: AppTheme.obsidian),
                  ],
                ),
              ),
            ),
          ],
        ),
        const SizedBox(height: 10),
        if (displayOrders.isEmpty)
          GlassCard(
            padding: const EdgeInsets.all(28),
            child: const Center(
              child: Column(
                children: [
                  Icon(Icons.receipt_long_outlined, size: 42, color: AppTheme.textTertiary),
                  SizedBox(height: 8),
                  Text(
                    'Chưa có đơn hàng nào',
                    style: TextStyle(fontWeight: FontWeight.w600, color: AppTheme.textSecondary),
                  ),
                ],
              ),
            ),
          )
        else
          ListView.separated(
            shrinkWrap: true,
            physics: const NeverScrollableScrollPhysics(),
            itemCount: displayOrders.length,
            separatorBuilder: (_, _) => const SizedBox(height: 10),
            itemBuilder: (context, index) {
              final order = displayOrders[index];
              final statusUpper = order.status.toUpperCase();
              GlassPillTone pillTone;
              String statusText;
              if (statusUpper == 'COMPLETED') {
                pillTone = GlassPillTone.mint;
                statusText = 'Hoàn thành';
              } else if (statusUpper == 'PENDING') {
                pillTone = GlassPillTone.gold;
                statusText = 'Chờ xử lý';
              } else if (statusUpper == 'SHIPPED' || statusUpper == 'PROCESSING') {
                pillTone = GlassPillTone.obsidian;
                statusText = statusUpper == 'SHIPPED' ? 'Đang giao' : 'Đang chuẩn bị';
              } else {
                pillTone = GlassPillTone.coral;
                statusText = 'Đã hủy';
              }

              return GlassCard(
                padding: const EdgeInsets.symmetric(horizontal: 15, vertical: 13),
                onTap: () {
                  Navigator.push(
                    context,
                    MaterialPageRoute(
                      builder: (_) => OrderDetailScreen(order: order.toOrderModel()),
                    ),
                  );
                },
                child: Row(
                  children: [
                    Container(
                      width: 42,
                      height: 42,
                      decoration: BoxDecoration(
                        color: AppTheme.obsidian,
                        borderRadius: BorderRadius.circular(13),
                      ),
                      child: const Icon(Icons.receipt_long_rounded, color: AppTheme.solarGold, size: 20),
                    ),
                    const SizedBox(width: 12),
                    Expanded(
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Row(
                            children: [
                              Flexible(
                                child: Text(
                                  'Đơn #${order.id}',
                                  style: const TextStyle(
                                    fontWeight: FontWeight.w700,
                                    fontSize: 14.5,
                                    color: AppTheme.textPrimary,
                                  ),
                                  maxLines: 1,
                                  overflow: TextOverflow.ellipsis,
                                ),
                              ),
                              const SizedBox(width: 8),
                              GlassStatusPill(label: statusText, tone: pillTone),
                            ],
                          ),
                          const SizedBox(height: 3),
                          Text(
                            order.customerName,
                            style: const TextStyle(color: AppTheme.textSecondary, fontSize: 12.5),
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
                          '${currencyFormat.format(order.totalAmount)}đ',
                          style: const TextStyle(
                            fontWeight: FontWeight.w800,
                            fontSize: 14.5,
                            color: AppTheme.textPrimary,
                          ),
                        ),
                        const SizedBox(height: 3),
                        Text(
                          order.orderDate.split('T').first,
                          style: const TextStyle(color: AppTheme.textTertiary, fontSize: 11),
                        ),
                      ],
                    ),
                  ],
                ),
              );
            },
          ),
      ],
    );
  }
}
