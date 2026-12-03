import 'package:flutter/material.dart';
import 'package:intl/intl.dart';
import '../../../core/constants/api_constants.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../../../data/models/order_model.dart';

class OrderStatusBanner extends StatelessWidget {
  final OrderModel order;
  final DateFormat dateFormat;
  final VoidCallback? onMarkProcessing;
  final VoidCallback onMarkShipped;
  final VoidCallback onOpenPodSheet;

  const OrderStatusBanner({
    super.key,
    required this.order,
    required this.dateFormat,
    this.onMarkProcessing,
    required this.onMarkShipped,
    required this.onOpenPodSheet,
  });

  Widget _buildInfoRow(String label, String value) {
    return Row(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        SizedBox(
          width: 115,
          child: Text(
            label,
            style: const TextStyle(fontSize: 12.5, color: AppTheme.textSecondary),
          ),
        ),
        Expanded(
          child: Text(
            value,
            style: const TextStyle(
              fontSize: 13,
              fontWeight: FontWeight.w700,
              color: AppTheme.textPrimary,
            ),
          ),
        ),
      ],
    );
  }

  @override
  Widget build(BuildContext context) {
    final canDeliver = order.status == 'PENDING' ||
        order.status == 'PROCESSING' ||
        order.status == 'SHIPPED';

    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        if (canDeliver) ...[
          GlassCard(
            variant: GlassCardVariant.goldTint,
            padding: const EdgeInsets.all(14),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                const Row(
                  children: [
                    Icon(Icons.local_shipping_rounded, size: 18, color: AppTheme.obsidian),
                    SizedBox(width: 8),
                    Text(
                      'Quy trình giao hàng (Camera + GPS)',
                      style: TextStyle(
                        fontSize: 14,
                        fontWeight: FontWeight.w800,
                        color: AppTheme.obsidian,
                      ),
                    ),
                  ],
                ),
                const SizedBox(height: 10),
                if (order.status == 'PENDING' &&
                    order.holdExpiresAt != null &&
                    order.holdExpiresAt!.isNotEmpty) ...[
                  (() {
                    DateTime? exp;
                    try {
                      exp = DateTime.parse(order.holdExpiresAt!).toLocal();
                    } catch (_) {}
                    final isExpired = exp != null && exp.isBefore(DateTime.now());
                    final formattedExp = exp != null ? dateFormat.format(exp) : order.holdExpiresAt!;
                    return Align(
                      alignment: Alignment.centerLeft,
                      child: GlassStatusPill(
                        label: isExpired
                            ? 'Quá hạn giữ hàng: $formattedExp'
                            : 'Hạn giữ tồn đến: $formattedExp',
                        tone: isExpired ? GlassPillTone.coral : GlassPillTone.gold,
                        icon: Icons.schedule_rounded,
                      ),
                    );
                  })(),
                  const SizedBox(height: 10),
                ],
                if (order.status == 'PENDING' && onMarkProcessing != null) ...[
                  OutlinedButton.icon(
                    onPressed: onMarkProcessing,
                    icon: const Icon(Icons.inventory_2_outlined, size: 18),
                    label: const Text(
                      'Xác nhận & Soạn hàng (PROCESSING)',
                      style: TextStyle(fontWeight: FontWeight.w700),
                    ),
                  ),
                  const SizedBox(height: 8),
                ],
                if (order.status == 'PENDING' || order.status == 'PROCESSING') ...[
                  OutlinedButton.icon(
                    onPressed: onMarkShipped,
                    icon: const Icon(Icons.delivery_dining_rounded, size: 18),
                    label: const Text(
                      'Bắt đầu đi giao (SHIPPED)',
                      style: TextStyle(fontWeight: FontWeight.w700),
                    ),
                  ),
                  const SizedBox(height: 8),
                ],
                ElevatedButton.icon(
                  onPressed: onOpenPodSheet,
                  icon: const Icon(Icons.add_a_photo_rounded, size: 18, color: AppTheme.solarGold),
                  label: const Text(
                    'Xác nhận đã giao (Chụp ảnh + GPS)',
                    style: TextStyle(fontWeight: FontWeight.w700),
                  ),
                ),
              ],
            ),
          ),
          const SizedBox(height: 12),
        ] else ...[
          GlassCard(
            padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 12),
            child: Row(
              children: [
                Icon(
                  order.status == 'COMPLETED' ? Icons.verified_rounded : Icons.lock_outline_rounded,
                  size: 18,
                  color: order.status == 'COMPLETED' ? AppTheme.success : AppTheme.error,
                ),
                const SizedBox(width: 10),
                Expanded(
                  child: Text(
                    order.status == 'COMPLETED'
                        ? 'Đơn hàng đã hoàn thành (COMPLETED) — Trạng thái kết thúc, khóa chuyển lùi.'
                        : 'Đơn hàng đã hủy (CANCELLED) — Trạng thái kết thúc.',
                    style: const TextStyle(
                      fontSize: 12.5,
                      fontWeight: FontWeight.w600,
                      color: AppTheme.textSecondary,
                    ),
                  ),
                ),
              ],
            ),
          ),
          const SizedBox(height: 12),
        ],
        if (order.hasDeliveryProof || order.deliveredAt != null) ...[
          GlassCard(
            padding: const EdgeInsets.all(16),
            customBorderColor: AppTheme.success.withValues(alpha: 0.45),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Row(
                  children: [
                    Container(
                      width: 32,
                      height: 32,
                      decoration: const BoxDecoration(
                        color: AppTheme.success,
                        shape: BoxShape.circle,
                      ),
                      child: const Icon(Icons.verified_user_rounded, size: 17, color: Colors.white),
                    ),
                    const SizedBox(width: 10),
                    const Expanded(
                      child: Text(
                        'Xác thực giao hàng (POD)',
                        style: TextStyle(
                          fontSize: 15,
                          fontWeight: FontWeight.w700,
                          color: AppTheme.textPrimary,
                        ),
                      ),
                    ),
                    if (order.deliveryLatitude != null)
                      const GlassStatusPill(
                        label: 'Có GPS',
                        tone: GlassPillTone.mint,
                        icon: Icons.location_on_rounded,
                      ),
                  ],
                ),
                const SizedBox(height: 12),
                if (order.deliveryProofImageUrl != null &&
                    order.deliveryProofImageUrl!.isNotEmpty) ...[
                  ClipRRect(
                    borderRadius: BorderRadius.circular(14),
                    child: Image.network(
                      ApiConstants.resolveImageUrl(order.deliveryProofImageUrl),
                      height: 170,
                      width: double.infinity,
                      fit: BoxFit.cover,
                      errorBuilder: (_, _, _) => Container(
                        height: 90,
                        color: AppTheme.surfaceVariant,
                        child: const Center(child: Text('Không tải được ảnh bàn giao')),
                      ),
                    ),
                  ),
                  const SizedBox(height: 10),
                ],
                _buildInfoRow(
                  'Người giao:',
                  order.deliveredByName ?? order.createdByName ?? 'Nhân viên',
                ),
                if (order.deliveredAt != null) ...[
                  const SizedBox(height: 6),
                  _buildInfoRow(
                    'Thời gian giao:',
                    (() {
                      try {
                        return dateFormat.format(DateTime.parse(order.deliveredAt!).toLocal());
                      } catch (_) {
                        return order.deliveredAt!;
                      }
                    })(),
                  ),
                ],
                if (order.deliveryLatitude != null && order.deliveryLongitude != null) ...[
                  const SizedBox(height: 6),
                  _buildInfoRow(
                    'Tọa độ GPS:',
                    '${order.deliveryLatitude!.toStringAsFixed(6)}, '
                        '${order.deliveryLongitude!.toStringAsFixed(6)}'
                        '${order.deliveryAccuracyMeters != null ? " (±${order.deliveryAccuracyMeters!.round()}m)" : ""}',
                  ),
                ],
                if (order.deliveryAddressNote != null &&
                    order.deliveryAddressNote!.isNotEmpty) ...[
                  const SizedBox(height: 6),
                  _buildInfoRow('Ghi chú giao:', order.deliveryAddressNote!),
                ],
              ],
            ),
          ),
          const SizedBox(height: 12),
        ],
      ],
    );
  }
}
