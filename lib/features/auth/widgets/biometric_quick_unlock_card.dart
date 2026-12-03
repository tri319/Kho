import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import '../../../core/constants/api_constants.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../../../core/widgets/server_connection_dialog.dart';
import '../providers/auth_provider.dart';

class AuthErrorBanner extends StatelessWidget {
  final String error;
  final VoidCallback onClear;

  const AuthErrorBanner({
    super.key,
    required this.error,
    required this.onClear,
  });

  @override
  Widget build(BuildContext context) {
    final lower = error.toLowerCase();
    final isConnErr = lower.contains('connection refused') ||
        lower.contains('socketexception') ||
        lower.contains('errno = 111') ||
        lower.contains('không thể kết nối');
    final displayMsg = isConnErr
        ? 'Không thể kết nối đến máy chủ. Vui lòng kiểm tra cáp USB hoặc Wi-Fi.'
        : error;

    return GlassCard(
      padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 12),
      customBorderColor: AppTheme.error.withValues(alpha: 0.45),
      child: Row(
        children: [
          Icon(
            isConnErr ? Icons.wifi_off_rounded : Icons.error_outline,
            color: AppTheme.error,
            size: 20,
          ),
          const SizedBox(width: 10),
          Expanded(
            child: Text(
              displayMsg,
              style: const TextStyle(
                color: AppTheme.error,
                fontSize: 12.5,
                fontWeight: FontWeight.w600,
              ),
            ),
          ),
          if (isConnErr)
            TextButton(
              onPressed: () => ServerConnectionDialog.show(context),
              child: const Text(
                'Đổi',
                style: TextStyle(fontWeight: FontWeight.w800, fontSize: 12),
              ),
            ),
          GestureDetector(
            onTap: onClear,
            child: const Icon(
              Icons.close_rounded,
              size: 18,
              color: AppTheme.textSecondary,
            ),
          ),
        ],
      ),
    );
  }
}

class BiometricQuickUnlockCard extends ConsumerWidget {
  final Map<String, dynamic> savedUser;

  const BiometricQuickUnlockCard({
    super.key,
    required this.savedUser,
  });

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final savedName = (savedUser['name'] ?? 'Người dùng KhoXR').toString();
    final savedEmail = (savedUser['email'] ?? '').toString();
    final savedAvatar = ApiConstants.resolveImageUrl(
      savedUser['pictureUrl']?.toString(),
    );
    final savedInitial =
        savedName.isNotEmpty ? savedName.substring(0, 1).toUpperCase() : 'U';

    return GlassCard(
      variant: GlassCardVariant.obsidian,
      borderRadius: AppTheme.cardRadius,
      padding: const EdgeInsets.all(16),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Row(
            children: [
              Container(
                padding: const EdgeInsets.all(2),
                decoration: BoxDecoration(
                  shape: BoxShape.circle,
                  border: Border.all(
                    color: AppTheme.solarGold.withValues(alpha: 0.65),
                    width: 1.4,
                  ),
                ),
                child: CircleAvatar(
                  radius: 21,
                  backgroundColor: AppTheme.solarGold,
                  backgroundImage:
                      savedAvatar.isNotEmpty ? NetworkImage(savedAvatar) : null,
                  child: savedAvatar.isEmpty
                      ? Text(
                          savedInitial,
                          style: const TextStyle(
                            fontWeight: FontWeight.w800,
                            color: AppTheme.obsidian,
                          ),
                        )
                      : null,
                ),
              ),
              const SizedBox(width: 12),
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      savedName,
                      style: const TextStyle(
                        color: AppTheme.textOnDark,
                        fontSize: 15,
                        fontWeight: FontWeight.w700,
                      ),
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                    ),
                    const SizedBox(height: 2),
                    Text(
                      savedEmail,
                      style: const TextStyle(
                        color: AppTheme.textOnDarkMuted,
                        fontSize: 12,
                      ),
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                    ),
                  ],
                ),
              ),
              IconButton(
                tooltip: 'Quên tài khoản vân tay này',
                onPressed: () =>
                    ref.read(authProvider.notifier).logout(forgetBiometric: true),
                icon: const Icon(
                  Icons.close_rounded,
                  size: 18,
                  color: AppTheme.textOnDarkMuted,
                ),
              ),
            ],
          ),
          const SizedBox(height: 12),
          SizedBox(
            height: 46,
            child: ElevatedButton.icon(
              style: ElevatedButton.styleFrom(
                backgroundColor: AppTheme.solarGold,
                foregroundColor: AppTheme.obsidian,
                shape: RoundedRectangleBorder(
                  borderRadius: BorderRadius.circular(14),
                ),
              ),
              onPressed: () async {
                final res =
                    await ref.read(authProvider.notifier).unlockWithBiometrics();
                if (!res.success && context.mounted) {
                  ScaffoldMessenger.of(context).showSnackBar(
                    SnackBar(
                      content: Text(
                        res.errorMessage ?? 'Xác thực vân tay thất bại',
                      ),
                      backgroundColor: AppTheme.error,
                    ),
                  );
                }
              },
              icon: const Icon(Icons.fingerprint_rounded, size: 20),
              label: const Text(
                'Đăng nhập nhanh bằng vân tay',
                style: TextStyle(fontWeight: FontWeight.w800),
              ),
            ),
          ),
        ],
      ),
    );
  }
}
