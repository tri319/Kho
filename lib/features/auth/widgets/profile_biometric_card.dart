import 'package:flutter/material.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/glass_widgets.dart';

class ProfileBiometricCard extends StatelessWidget {
  final bool isBiometricSupported;
  final bool isBiometricEnabled;
  final bool isUpdatingBiometric;
  final ValueChanged<bool> onToggleBiometric;
  final VoidCallback onLockNow;

  const ProfileBiometricCard({
    super.key,
    required this.isBiometricSupported,
    required this.isBiometricEnabled,
    required this.isUpdatingBiometric,
    required this.onToggleBiometric,
    required this.onLockNow,
  });

  @override
  Widget build(BuildContext context) {
    return GlassCard(
      padding: const EdgeInsets.all(18),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          const Row(
            children: [
              Icon(Icons.fingerprint_rounded, color: AppTheme.obsidian, size: 22),
              SizedBox(width: 8),
              Text(
                'Bảo mật vân tay trên thiết bị',
                style: TextStyle(fontSize: 15.5, fontWeight: FontWeight.w800, color: AppTheme.obsidian),
              ),
            ],
          ),
          const SizedBox(height: 8),
          if (isBiometricSupported) ...[
            SwitchListTile(
              contentPadding: EdgeInsets.zero,
              activeTrackColor: AppTheme.obsidian,
              activeThumbColor: AppTheme.solarGold,
              title: const Text(
                'Xác thực vân tay khi mở lại app',
                style: TextStyle(fontSize: 14, fontWeight: FontWeight.w700, color: AppTheme.textPrimary),
              ),
              subtitle: const Text(
                'Lưu tài khoản trên máy này và yêu cầu vân tay khi mở lại ứng dụng hoặc đăng nhập nhanh.',
                style: TextStyle(fontSize: 12.5, color: AppTheme.textSecondary),
              ),
              value: isBiometricEnabled,
              onChanged: isUpdatingBiometric ? null : onToggleBiometric,
            ),
            if (isBiometricEnabled) ...[
              const SizedBox(height: 10),
              OutlinedButton.icon(
                onPressed: onLockNow,
                style: OutlinedButton.styleFrom(
                  foregroundColor: AppTheme.obsidian,
                  side: BorderSide(color: AppTheme.obsidian.withValues(alpha: 0.25)),
                  shape: const StadiumBorder(),
                ),
                icon: const Icon(Icons.lock_outline_rounded, size: 18),
                label: const Text('Khóa & kiểm tra vân tay ngay', style: TextStyle(fontWeight: FontWeight.w700)),
              ),
            ],
          ] else
            Container(
              padding: const EdgeInsets.all(12),
              decoration: BoxDecoration(color: AppTheme.warmSurface, borderRadius: BorderRadius.circular(14)),
              child: const Row(
                children: [
                  Icon(Icons.info_outline_rounded, color: AppTheme.textSecondary, size: 18),
                  SizedBox(width: 10),
                  Expanded(
                    child: Text(
                      'Thiết bị chưa đăng ký vân tay/sinh trắc học trong Cài đặt máy hoặc phần cứng không hỗ trợ.',
                      style: TextStyle(fontSize: 12.5, color: AppTheme.textSecondary),
                    ),
                  ),
                ],
              ),
            ),
        ],
      ),
    );
  }
}
