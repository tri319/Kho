import 'package:flutter/material.dart';
import '../../../core/theme/app_theme.dart';

class OrderActionBottomBar extends StatelessWidget {
  final bool isAdmin;
  final bool isCancelled;
  final VoidCallback onSharePdf;
  final VoidCallback onPrint;
  final VoidCallback onCancelOrder;

  const OrderActionBottomBar({
    super.key,
    required this.isAdmin,
    required this.isCancelled,
    required this.onSharePdf,
    required this.onPrint,
    required this.onCancelOrder,
  });

  @override
  Widget build(BuildContext context) {
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Row(
          children: [
            Expanded(
              child: OutlinedButton.icon(
                onPressed: onSharePdf,
                icon: const Icon(Icons.share_rounded, size: 18),
                label: const Text('Chia sẻ PDF'),
              ),
            ),
            const SizedBox(width: 10),
            Expanded(
              child: ElevatedButton.icon(
                onPressed: onPrint,
                icon: const Icon(Icons.print_rounded, size: 18, color: AppTheme.solarGold),
                label: const Text('In Hóa đơn'),
              ),
            ),
          ],
        ),
        if (isAdmin && !isCancelled) ...[
          const SizedBox(height: 10),
          TextButton.icon(
            onPressed: onCancelOrder,
            style: TextButton.styleFrom(foregroundColor: AppTheme.error),
            icon: const Icon(Icons.cancel_outlined, size: 18),
            label: const Text(
              'Hủy đơn hàng & Hoàn trả kho',
              style: TextStyle(fontWeight: FontWeight.w700),
            ),
          ),
        ],
      ],
    );
  }
}
