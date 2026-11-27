import 'package:flutter/material.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../../../data/models/order_model.dart';

class OrderCustomerInfoCard extends StatelessWidget {
  final OrderModel order;

  const OrderCustomerInfoCard({super.key, required this.order});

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
    return GlassCard(
      padding: const EdgeInsets.all(16),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              Container(
                width: 32,
                height: 32,
                decoration: const BoxDecoration(
                  color: AppTheme.obsidian,
                  shape: BoxShape.circle,
                ),
                child: const Icon(Icons.person_rounded, size: 17, color: AppTheme.solarGold),
              ),
              const SizedBox(width: 10),
              const Expanded(
                child: Text(
                  'Thông tin khách hàng & giao nhận',
                  style: TextStyle(
                    fontSize: 15,
                    fontWeight: FontWeight.w700,
                    color: AppTheme.textPrimary,
                  ),
                  maxLines: 1,
                  overflow: TextOverflow.ellipsis,
                ),
              ),
            ],
          ),
          const SizedBox(height: 14),
          const Divider(height: 1),
          const SizedBox(height: 12),
          _buildInfoRow(
            'Khách hàng:',
            order.customerName ?? 'Khách hàng #${order.customerId}',
          ),
          const SizedBox(height: 8),
          _buildInfoRow('Số điện thoại:', order.customerPhone ?? '---'),
          const SizedBox(height: 8),
          _buildInfoRow('Địa chỉ giao:', order.shippingAddress ?? 'Tại quầy kho'),
          const SizedBox(height: 8),
          _buildInfoRow('Nhân viên lập:', order.createdByName ?? 'Hệ thống'),
        ],
      ),
    );
  }
}
