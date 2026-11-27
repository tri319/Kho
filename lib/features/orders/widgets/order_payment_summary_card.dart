import 'package:flutter/material.dart';
import 'package:intl/intl.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../../../data/models/order_model.dart';

class OrderPaymentSummaryCard extends StatelessWidget {
  final OrderModel order;
  final NumberFormat currencyFormat;
  final VoidCallback onCollectDebt;

  const OrderPaymentSummaryCard({
    super.key,
    required this.order,
    required this.currencyFormat,
    required this.onCollectDebt,
  });

  @override
  Widget build(BuildContext context) {
    GlassPillTone statusTone;
    String statusText;

    if (order.status == 'COMPLETED') {
      statusTone = GlassPillTone.mint;
      statusText = 'Hoàn thành';
    } else if (order.status == 'SHIPPED') {
      statusTone = GlassPillTone.obsidian;
      statusText = 'Đang giao';
    } else if (order.status == 'PROCESSING') {
      statusTone = GlassPillTone.frosted;
      statusText = 'Đang chuẩn bị';
    } else if (order.status == 'PENDING') {
      statusTone = GlassPillTone.gold;
      statusText = 'Chờ xử lý';
    } else {
      statusTone = GlassPillTone.coral;
      statusText = 'Đã hủy';
    }

    return GlassCard(
      variant: GlassCardVariant.obsidian,
      padding: const EdgeInsets.all(18),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              Expanded(
                child: Text(
                  'TỔNG GIÁ TRỊ ĐƠN #${order.id}',
                  style: const TextStyle(
                    fontSize: 11,
                    fontWeight: FontWeight.w700,
                    letterSpacing: 0.7,
                    color: AppTheme.textOnDarkMuted,
                  ),
                  maxLines: 1,
                  overflow: TextOverflow.ellipsis,
                ),
              ),
              GlassStatusPill(label: statusText, tone: statusTone),
            ],
          ),
          const SizedBox(height: 6),
          FittedBox(
            fit: BoxFit.scaleDown,
            alignment: Alignment.centerLeft,
            child: Text(
              '${currencyFormat.format(order.totalAmount)} đ',
              style: const TextStyle(
                fontSize: 28,
                fontWeight: FontWeight.w800,
                color: AppTheme.solarGold,
                letterSpacing: -0.6,
              ),
            ),
          ),
          const SizedBox(height: 14),
          Row(
            children: [
              Expanded(
                child: Container(
                  padding: const EdgeInsets.all(11),
                  decoration: BoxDecoration(
                    color: Colors.white.withValues(alpha: 0.08),
                    borderRadius: BorderRadius.circular(14),
                  ),
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      const Text(
                        'Đã thanh toán',
                        style: TextStyle(fontSize: 11, color: AppTheme.textOnDarkMuted),
                      ),
                      const SizedBox(height: 3),
                      FittedBox(
                        fit: BoxFit.scaleDown,
                        alignment: Alignment.centerLeft,
                        child: Text(
                          '${currencyFormat.format(order.paidAmount)}đ',
                          style: const TextStyle(
                            fontSize: 14.5,
                            fontWeight: FontWeight.w700,
                            color: AppTheme.textOnDark,
                          ),
                        ),
                      ),
                    ],
                  ),
                ),
              ),
              const SizedBox(width: 10),
              Expanded(
                child: Container(
                  padding: const EdgeInsets.all(11),
                  decoration: BoxDecoration(
                    color: order.debtAmount > 0
                        ? AppTheme.error.withValues(alpha: 0.25)
                        : Colors.white.withValues(alpha: 0.08),
                    borderRadius: BorderRadius.circular(14),
                  ),
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      const Text(
                        'Công nợ còn lại',
                        style: TextStyle(fontSize: 11, color: AppTheme.textOnDarkMuted),
                      ),
                      const SizedBox(height: 3),
                      FittedBox(
                        fit: BoxFit.scaleDown,
                        alignment: Alignment.centerLeft,
                        child: Text(
                          '${currencyFormat.format(order.debtAmount)}đ',
                          style: TextStyle(
                            fontSize: 14.5,
                            fontWeight: FontWeight.w800,
                            color: order.debtAmount > 0
                                ? const Color(0xFFFCA5A5)
                                : AppTheme.textOnDark,
                          ),
                        ),
                      ),
                    ],
                  ),
                ),
              ),
            ],
          ),
          if (order.debtAmount > 0) ...[
            const SizedBox(height: 14),
            SizedBox(
              width: double.infinity,
              child: ElevatedButton.icon(
                style: ElevatedButton.styleFrom(
                  backgroundColor: AppTheme.solarGold,
                  foregroundColor: AppTheme.obsidian,
                  padding: const EdgeInsets.symmetric(vertical: 12),
                ),
                onPressed: onCollectDebt,
                icon: const Icon(Icons.payments_rounded, size: 18),
                label: const Text(
                  'Thu nợ / Cập nhật thanh toán',
                  style: TextStyle(fontWeight: FontWeight.w800),
                ),
              ),
            ),
          ],
        ],
      ),
    );
  }
}
