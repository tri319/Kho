import 'package:flutter/material.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/barcode_scanner_screen.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../../inventory/screens/add_transaction_screen.dart';
import '../../orders/screens/create_order_screen.dart';

class QuickActionsBar extends StatelessWidget {
  final int pendingOrders;
  final int lowStock;

  const QuickActionsBar({
    super.key,
    required this.pendingOrders,
    required this.lowStock,
  });

  @override
  Widget build(BuildContext context) {
    return GlassCard(
      variant: GlassCardVariant.obsidian,
      borderRadius: AppTheme.cardRadius,
      padding: const EdgeInsets.all(16),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            mainAxisAlignment: MainAxisAlignment.spaceBetween,
            children: [
              const Expanded(
                child: Text(
                  'Thao tác nhanh & Tác vụ Kho',
                  style: TextStyle(
                    color: AppTheme.textOnDark,
                    fontSize: 15.5,
                    fontWeight: FontWeight.w700,
                  ),
                  maxLines: 1,
                  overflow: TextOverflow.ellipsis,
                ),
              ),
              Container(
                padding: const EdgeInsets.symmetric(
                  horizontal: 10,
                  vertical: 4,
                ),
                decoration: BoxDecoration(
                  color: Colors.white.withValues(alpha: 0.1),
                  borderRadius: BorderRadius.circular(999),
                  border: Border.all(
                    color: AppTheme.solarGold.withValues(alpha: 0.3),
                  ),
                ),
                child: const Text(
                  '4 nghiệp vụ',
                  style: TextStyle(
                    color: AppTheme.solarGold,
                    fontSize: 11,
                    fontWeight: FontWeight.w700,
                    fontFeatures: AppTheme.tabularFigures,
                  ),
                ),
              ),
            ],
          ),
          const SizedBox(height: 12),
          _buildDarkTaskItem(
            title: 'Tạo đơn Bán hàng & Xuất hóa đơn',
            subtitle: pendingOrders > 0
                ? 'Đang có $pendingOrders đơn chờ xử lý xuất kho'
                : 'Tạo đơn mới, trừ tồn kho & theo dõi công nợ',
            icon: Icons.shopping_cart_checkout_rounded,
            highlightGold: true,
            onTap: () {
              Navigator.push(
                context,
                MaterialPageRoute(builder: (_) => const CreateOrderScreen()),
              );
            },
          ),
          _buildDarkTaskDivider(),
          _buildDarkTaskItem(
            title: 'Lập phiếu Nhập kho hàng hóa',
            subtitle: lowStock > 0
                ? 'Cảnh báo: $lowStock mặt hàng cần nhập bổ sung ngay'
                : 'Nhập hàng từ nhà cung cấp vào kho',
            icon: Icons.south_west_rounded,
            highlightGold: lowStock > 0,
            onTap: () {
              Navigator.push(
                context,
                MaterialPageRoute(
                  builder: (_) => const AddTransactionScreen(type: 'IN'),
                ),
              );
            },
          ),
          _buildDarkTaskDivider(),
          _buildDarkTaskItem(
            title: 'Quét mã vạch Barcode / QR Code',
            subtitle: 'Tra cứu nhanh mã SKU hoặc kiểm tra thông tin hàng',
            icon: Icons.qr_code_scanner_rounded,
            highlightGold: false,
            onTap: () async {
              await Navigator.push<String>(
                context,
                MaterialPageRoute(
                  builder: (_) => const BarcodeScannerScreen(
                    title: 'Quét Barcode Sản phẩm',
                  ),
                ),
              );
            },
          ),
          _buildDarkTaskDivider(),
          _buildDarkTaskItem(
            title: 'Kiểm kê & Cân đối tồn kho thực tế',
            subtitle: 'Điều chỉnh chênh lệch sổ sách và kho bãi',
            icon: Icons.fact_check_outlined,
            highlightGold: false,
            onTap: () {
              Navigator.push(
                context,
                MaterialPageRoute(
                  builder: (_) => const AddTransactionScreen(type: 'ADJUST'),
                ),
              );
            },
          ),
        ],
      ),
    );
  }

  Widget _buildDarkTaskItem({
    required String title,
    required String subtitle,
    required IconData icon,
    required bool highlightGold,
    required VoidCallback onTap,
  }) {
    return InkWell(
      onTap: onTap,
      borderRadius: BorderRadius.circular(12),
      child: Padding(
        padding: const EdgeInsets.symmetric(vertical: 8),
        child: Row(
          children: [
            Container(
              width: 36,
              height: 36,
              decoration: BoxDecoration(
                color: Colors.white.withValues(alpha: 0.08),
                borderRadius: BorderRadius.circular(10),
                border: Border.all(
                  color: highlightGold
                      ? AppTheme.solarGold.withValues(alpha: 0.4)
                      : Colors.white.withValues(alpha: 0.1),
                ),
              ),
              child: Icon(
                icon,
                color: highlightGold ? AppTheme.solarGold : AppTheme.textOnDark,
                size: 18,
              ),
            ),
            const SizedBox(width: 12),
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(
                    title,
                    style: const TextStyle(
                      color: AppTheme.textOnDark,
                      fontSize: 13.5,
                      fontWeight: FontWeight.w600,
                    ),
                    maxLines: 1,
                    overflow: TextOverflow.ellipsis,
                  ),
                  const SizedBox(height: 2),
                  Text(
                    subtitle,
                    style: const TextStyle(
                      color: AppTheme.textOnDarkMuted,
                      fontSize: 11.5,
                      fontFeatures: AppTheme.tabularFigures,
                    ),
                    maxLines: 1,
                    overflow: TextOverflow.ellipsis,
                  ),
                ],
              ),
            ),
            const SizedBox(width: 10),
            Container(
              width: 24,
              height: 24,
              decoration: BoxDecoration(
                color: highlightGold
                    ? AppTheme.solarGold
                    : Colors.white.withValues(alpha: 0.12),
                shape: BoxShape.circle,
              ),
              child: Icon(
                Icons.arrow_forward_rounded,
                size: 14,
                color: highlightGold ? AppTheme.obsidian : AppTheme.textOnDark,
              ),
            ),
          ],
        ),
      ),
    );
  }

  Widget _buildDarkTaskDivider() {
    return Divider(height: 8, color: Colors.white.withValues(alpha: 0.08));
  }
}
