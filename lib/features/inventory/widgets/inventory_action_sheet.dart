import 'dart:ui';
import 'package:flutter/material.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../screens/add_transaction_screen.dart';

void showInventoryActionSheet(BuildContext context) {
  showModalBottomSheet(
    context: context,
    backgroundColor: Colors.transparent,
    builder: (ctx) {
      return ClipRRect(
        borderRadius: const BorderRadius.vertical(top: Radius.circular(AppTheme.sheetRadius)),
        child: BackdropFilter(
          filter: ImageFilter.blur(sigmaX: 20, sigmaY: 20),
          child: Container(
            decoration: BoxDecoration(
              gradient: LinearGradient(
                begin: Alignment.topCenter,
                end: Alignment.bottomCenter,
                colors: [
                  const Color(0xFFFAF6F0).withValues(alpha: 0.94),
                  const Color(0xFFEBE1D3).withValues(alpha: 0.92),
                ],
              ),
              border: Border.all(color: Colors.white, width: 1.2),
            ),
            child: SafeArea(
              child: Padding(
                padding: const EdgeInsets.fromLTRB(18, 14, 18, 24),
                child: Column(
                  mainAxisSize: MainAxisSize.min,
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Center(
                      child: Container(
                        width: 40,
                        height: 4,
                        decoration: BoxDecoration(
                          color: AppTheme.textTertiary.withValues(alpha: 0.5),
                          borderRadius: BorderRadius.circular(999),
                        ),
                      ),
                    ),
                    const SizedBox(height: 16),
                    const Text(
                      'Chọn loại phiếu biến động kho',
                      style: TextStyle(fontSize: 18, fontWeight: FontWeight.w800, color: AppTheme.textPrimary),
                    ),
                    const SizedBox(height: 4),
                    const Text(
                      'Đầy đủ thông tin chứng từ, nhiều mặt hàng và hỗ trợ xuất PDF theo mẫu.',
                      style: TextStyle(fontSize: 12.5, color: AppTheme.textSecondary),
                    ),
                    const SizedBox(height: 18),
                    _buildActionTile(
                      title: 'Phiếu Nhập Kho (IN)',
                      subtitle: 'Nhập hàng từ nhà cung cấp, ghi nhận đơn giá & chữ ký',
                      icon: Icons.south_west_rounded,
                      gradient: AppTheme.successGradient,
                      iconColor: Colors.white,
                      onTap: () {
                        Navigator.pop(ctx);
                        Navigator.push(context, MaterialPageRoute(builder: (_) => const AddTransactionScreen(type: 'IN')));
                      },
                    ),
                    const SizedBox(height: 10),
                    _buildActionTile(
                      title: 'Phiếu Xuất Kho (OUT)',
                      subtitle: 'Xuất hàng cho khách/bộ phận, tự trừ tồn & xuất PDF mẫu',
                      icon: Icons.north_east_rounded,
                      gradient: const LinearGradient(
                        begin: Alignment.topLeft,
                        end: Alignment.bottomRight,
                        colors: [Color(0xFF2563EB), Color(0xFF1D4ED8)],
                      ),
                      iconColor: const Color(0xFFFDE047),
                      onTap: () {
                        Navigator.pop(ctx);
                        Navigator.push(context, MaterialPageRoute(builder: (_) => const AddTransactionScreen(type: 'OUT')));
                      },
                    ),
                    const SizedBox(height: 10),
                    _buildActionTile(
                      title: 'Phiếu Kiểm Kê & Cân Đối (ADJUST)',
                      subtitle: 'Kiểm kê định kỳ thực tế so với sổ sách',
                      icon: Icons.tune_rounded,
                      gradient: AppTheme.primaryGradient,
                      iconColor: AppTheme.solarGold,
                      onTap: () {
                        Navigator.pop(ctx);
                        Navigator.push(context, MaterialPageRoute(builder: (_) => const AddTransactionScreen(type: 'ADJUST')));
                      },
                    ),
                  ],
                ),
              ),
            ),
          ),
        ),
      );
    },
  );
}

Widget _buildActionTile({
  required String title,
  required String subtitle,
  required IconData icon,
  required Gradient gradient,
  required Color iconColor,
  required VoidCallback onTap,
}) {
  return GlassCard(
    variant: GlassCardVariant.milky,
    borderRadius: AppTheme.cardRadius,
    padding: const EdgeInsets.all(14),
    onTap: onTap,
    child: Row(
      children: [
        Container(
          width: 44,
          height: 44,
          decoration: BoxDecoration(
            gradient: gradient,
            borderRadius: BorderRadius.circular(12),
          ),
          child: Icon(icon, color: iconColor, size: 21),
        ),
        const SizedBox(width: 12),
        Expanded(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(title, style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 14, color: AppTheme.textPrimary)),
              const SizedBox(height: 2),
              Text(subtitle, style: const TextStyle(fontSize: 12, color: AppTheme.textSecondary)),
            ],
          ),
        ),
        const Icon(Icons.arrow_forward_ios_rounded, size: 14, color: AppTheme.textSecondary),
      ],
    ),
  );
}
