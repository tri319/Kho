import 'package:flutter/material.dart';
import '../theme/app_theme.dart';
import 'glass_widgets.dart';
import 'server_connection_dialog.dart';

class CommonErrorWidget extends StatelessWidget {
  final Object error;
  final VoidCallback? onRetry;
  final String? customTitle;
  final String? retryLabel;

  const CommonErrorWidget({
    super.key,
    required this.error,
    this.onRetry,
    this.customTitle,
    this.retryLabel,
  });

  bool _isConnectionError(String msg) {
    final lower = msg.toLowerCase();
    return lower.contains('connection refused') ||
        lower.contains('socketexception') ||
        lower.contains('failed host lookup') ||
        lower.contains('network is unreachable') ||
        lower.contains('connection timed out') ||
        lower.contains('errno = 111') ||
        lower.contains('clientexception') ||
        lower.contains('không thể kết nối');
  }

  @override
  Widget build(BuildContext context) {
    final rawError = error.toString();
    final isConnErr = _isConnectionError(rawError);

    final title = customTitle ?? (isConnErr ? 'Mất kết nối máy chủ' : 'Đã xảy ra sự cố');
    final message = isConnErr
        ? 'Không thể kết nối đến máy chủ backend. Vui lòng kiểm tra cáp USB hoặc đảm bảo điện thoại cùng mạng Wi-Fi với máy tính.'
        : rawError.replaceFirst('Exception: ', '').replaceFirst('ClientException: ', '');

    return Center(
      child: SingleChildScrollView(
        padding: const EdgeInsets.symmetric(horizontal: 24, vertical: 24),
        child: GlassCard(
          padding: const EdgeInsets.all(24),
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              Container(
                width: 68,
                height: 68,
                decoration: BoxDecoration(
                  color: isConnErr ? AppTheme.errorLight : AppTheme.solarGoldSoft,
                  shape: BoxShape.circle,
                  border: Border.all(
                    color: Colors.white.withValues(alpha: 0.9),
                    width: 1.5,
                  ),
                ),
                child: Icon(
                  isConnErr ? Icons.wifi_off_rounded : Icons.error_outline_rounded,
                  size: 32,
                  color: isConnErr ? AppTheme.error : AppTheme.obsidian,
                ),
              ),
              const SizedBox(height: 16),
              Text(
                title,
                textAlign: TextAlign.center,
                style: const TextStyle(
                  fontSize: 17,
                  fontWeight: FontWeight.w700,
                  color: AppTheme.textPrimary,
                ),
              ),
              const SizedBox(height: 8),
              Text(
                message,
                textAlign: TextAlign.center,
                style: const TextStyle(
                  fontSize: 13,
                  color: AppTheme.textSecondary,
                  height: 1.45,
                ),
              ),
              const SizedBox(height: 22),
              Wrap(
                spacing: 10,
                runSpacing: 10,
                alignment: WrapAlignment.center,
                children: [
                  if (onRetry != null)
                    ElevatedButton.icon(
                      onPressed: onRetry,
                      icon: const Icon(Icons.refresh_rounded, size: 17, color: AppTheme.solarGold),
                      label: Text(retryLabel ?? 'Thử lại'),
                    ),
                  if (isConnErr)
                    OutlinedButton.icon(
                      onPressed: () {
                        showDialog(
                          context: context,
                          builder: (_) => ServerConnectionDialog(
                            onConnected: () {
                              if (onRetry != null) onRetry!();
                            },
                          ),
                        );
                      },
                      icon: const Icon(Icons.settings_ethernet_rounded, size: 17),
                      label: const Text('Đổi máy chủ'),
                    ),
                ],
              ),
            ],
          ),
        ),
      ),
    );
  }
}
