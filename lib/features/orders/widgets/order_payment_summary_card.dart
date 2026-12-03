import 'package:flutter/material.dart';
import 'package:intl/intl.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../../../data/models/order_model.dart';

class OrderPaymentSummaryCard extends StatelessWidget {
  final OrderModel order;
  final NumberFormat currencyFormat;
  final VoidCallback onCollectDebt;
  final List<OrderPaymentModel> payments;
  final bool isLoadingPayments;
  final DateFormat? dateFormat;

  const OrderPaymentSummaryCard({
    super.key,
    required this.order,
    required this.currencyFormat,
    required this.onCollectDebt,
    this.payments = const [],
    this.isLoadingPayments = false,
    this.dateFormat,
  });

  String _formatTimestamp(String raw) {
    try {
      final dt = DateTime.parse(raw).toLocal();
      return (dateFormat ?? DateFormat('dd/MM/yyyy HH:mm')).format(dt);
    } catch (_) {
      return raw;
    }
  }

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
          if (order.status == 'PENDING' && order.holdExpiresAt != null) ...[
            const SizedBox(height: 8),
            (() {
              DateTime? exp;
              try {
                exp = DateTime.parse(order.holdExpiresAt!).toLocal();
              } catch (_) {}
              final isExpired = exp != null && exp.isBefore(DateTime.now());
              return GlassStatusPill(
                label: isExpired
                    ? 'Quá hạn giữ hàng: ${_formatTimestamp(order.holdExpiresAt!)}'
                    : 'Giữ tồn đến: ${_formatTimestamp(order.holdExpiresAt!)}',
                tone: isExpired ? GlassPillTone.coral : GlassPillTone.gold,
                icon: Icons.schedule_rounded,
              );
            })(),
          ],
          if (order.status != 'CANCELLED' && order.totalAmount > 0) ...[
            const SizedBox(height: 12),
            (() {
              final progress = (order.paidAmount / order.totalAmount).clamp(0.0, 1.0);
              final pct = (progress * 100).round();
              return Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Row(
                    mainAxisAlignment: MainAxisAlignment.spaceBetween,
                    children: [
                      const Text(
                        'Tiến độ thanh toán',
                        style: TextStyle(fontSize: 11, color: AppTheme.textOnDarkMuted),
                      ),
                      Text(
                        '$pct%',
                        style: const TextStyle(
                          fontSize: 11.5,
                          fontWeight: FontWeight.w800,
                          color: AppTheme.solarGold,
                        ),
                      ),
                    ],
                  ),
                  const SizedBox(height: 5),
                  ClipRRect(
                    borderRadius: BorderRadius.circular(6),
                    child: LinearProgressIndicator(
                      value: progress,
                      minHeight: 7,
                      backgroundColor: Colors.white.withValues(alpha: 0.12),
                      valueColor: AlwaysStoppedAnimation<Color>(
                        order.isFullyPaid ? AppTheme.success : AppTheme.solarGold,
                      ),
                    ),
                  ),
                ],
              );
            })(),
          ],
          const SizedBox(height: 14),
          Container(
            padding: const EdgeInsets.all(11),
            decoration: BoxDecoration(
              color: Colors.white.withValues(alpha: 0.06),
              borderRadius: BorderRadius.circular(14),
              border: Border.all(color: Colors.white.withValues(alpha: 0.1)),
            ),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Row(
                  children: [
                    const Icon(Icons.receipt_long_rounded, size: 14, color: AppTheme.solarGold),
                    const SizedBox(width: 6),
                    Expanded(
                      child: Text(
                        'Lịch sử Thu tiền (${payments.length} bút toán)',
                        style: const TextStyle(
                          fontSize: 12,
                          fontWeight: FontWeight.w700,
                          color: AppTheme.textOnDark,
                        ),
                      ),
                    ),
                  ],
                ),
                const SizedBox(height: 8),
                if (isLoadingPayments)
                  const Padding(
                    padding: EdgeInsets.symmetric(vertical: 8),
                    child: Center(
                      child: SizedBox(
                        width: 18,
                        height: 18,
                        child: CircularProgressIndicator(strokeWidth: 2, color: AppTheme.solarGold),
                      ),
                    ),
                  )
                else if (payments.isEmpty)
                  const Text(
                    'Chưa có bút toán thu tiền trong sổ cái.',
                    style: TextStyle(fontSize: 11.5, color: AppTheme.textOnDarkMuted),
                  )
                else
                  ...payments.map((p) {
                    final isRefund = p.amount < 0;
                    final metaParts = <String>[
                      p.paymentMethodLabel,
                      if (p.referenceCode != null && p.referenceCode!.isNotEmpty) 'Mã: ${p.referenceCode}',
                      p.collectedByUsername,
                    ];
                    return Padding(
                      padding: const EdgeInsets.only(bottom: 8),
                      child: Row(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Expanded(
                            child: Column(
                              crossAxisAlignment: CrossAxisAlignment.start,
                              children: [
                                Text(
                                  _formatTimestamp(p.createdAt),
                                  style: const TextStyle(fontSize: 11, color: AppTheme.textOnDarkMuted),
                                ),
                                const SizedBox(height: 1),
                                Text(
                                  metaParts.join(' • '),
                                  style: const TextStyle(
                                    fontSize: 11.5,
                                    color: AppTheme.textOnDark,
                                    fontWeight: FontWeight.w500,
                                  ),
                                ),
                                if (p.note != null && p.note!.isNotEmpty)
                                  Text(
                                    p.note!,
                                    style: const TextStyle(
                                      fontSize: 11,
                                      fontStyle: FontStyle.italic,
                                      color: AppTheme.textOnDarkMuted,
                                    ),
                                  ),
                              ],
                            ),
                          ),
                          const SizedBox(width: 8),
                          Text(
                            '${isRefund ? '' : '+'}${currencyFormat.format(p.amount)}đ',
                            style: TextStyle(
                              fontSize: 12.5,
                              fontWeight: FontWeight.w800,
                              fontFeatures: const [FontFeature.tabularFigures()],
                              color: isRefund ? const Color(0xFFFCA5A5) : AppTheme.solarGold,
                            ),
                          ),
                        ],
                      ),
                    );
                  }),
              ],
            ),
          ),
          if (order.status != 'CANCELLED' && order.debtAmount > 0) ...[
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
                  'Thu thêm tiền đơn hàng',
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
