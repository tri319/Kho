import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import '../../../core/constants/api_constants.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../providers/auth_provider.dart';

class BiometricLockScreen extends ConsumerStatefulWidget {
  const BiometricLockScreen({super.key});

  @override
  ConsumerState<BiometricLockScreen> createState() => _BiometricLockScreenState();
}

class _BiometricLockScreenState extends ConsumerState<BiometricLockScreen> {
  bool _isAuthenticating = false;
  String? _statusMessage;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      _promptFingerprint();
    });
  }

  Future<void> _promptFingerprint() async {
    if (_isAuthenticating) return;
    setState(() {
      _isAuthenticating = true;
      _statusMessage = null;
    });

    final res = await ref.read(authProvider.notifier).unlockWithBiometrics();
    if (!mounted) return;
    setState(() {
      _isAuthenticating = false;
      if (!res.success) {
        _statusMessage = res.errorMessage ?? 'Vui lòng chạm cảm biến vân tay để mở khóa.';
      }
    });
  }

  @override
  Widget build(BuildContext context) {
    final authState = ref.watch(authProvider);
    final user = authState.user ?? authState.savedBiometricUser;
    final name = (user?['name'] ?? 'Người dùng KhoXR').toString();
    final email = (user?['email'] ?? '').toString();
    final pictureUrl = (user?['pictureUrl'] ?? '').toString();
    final resolvedAvatar = ApiConstants.resolveImageUrl(pictureUrl);
    final initial = name.isNotEmpty ? name.substring(0, 1).toUpperCase() : 'U';

    return GlassSpatialBackground(
      child: Scaffold(
        backgroundColor: Colors.transparent,
        body: SafeArea(
          child: Center(
            child: SingleChildScrollView(
              padding: const EdgeInsets.all(24),
              child: ConstrainedBox(
                constraints: const BoxConstraints(maxWidth: 400),
                child: GlassCard(
                  variant: GlassCardVariant.obsidian,
                  padding: const EdgeInsets.all(24),
                  child: Column(
                    mainAxisSize: MainAxisSize.min,
                    children: [
                      Container(
                        padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 5),
                        decoration: BoxDecoration(
                          color: Colors.white.withValues(alpha: 0.1),
                          borderRadius: BorderRadius.circular(999),
                        ),
                        child: const Row(
                          mainAxisSize: MainAxisSize.min,
                          children: [
                            Icon(Icons.lock_outline_rounded,
                                size: 14, color: AppTheme.solarGold),
                            SizedBox(width: 6),
                            Text(
                              'KhoXR • Bảo mật vân tay',
                              style: TextStyle(
                                color: AppTheme.solarGold,
                                fontSize: 11.5,
                                fontWeight: FontWeight.w700,
                              ),
                            ),
                          ],
                        ),
                      ),
                      const SizedBox(height: 22),
                      CircleAvatar(
                        radius: 40,
                        backgroundColor: AppTheme.solarGold,
                        backgroundImage:
                            resolvedAvatar.isNotEmpty ? NetworkImage(resolvedAvatar) : null,
                        child: resolvedAvatar.isEmpty
                            ? Text(
                                initial,
                                style: const TextStyle(
                                  fontSize: 30,
                                  fontWeight: FontWeight.w800,
                                  color: AppTheme.obsidian,
                                ),
                              )
                            : null,
                      ),
                      const SizedBox(height: 14),
                      Text(
                        name,
                        textAlign: TextAlign.center,
                        style: const TextStyle(
                          color: AppTheme.textOnDark,
                          fontSize: 20,
                          fontWeight: FontWeight.w800,
                        ),
                      ),
                      if (email.isNotEmpty) ...[
                        const SizedBox(height: 4),
                        Text(
                          email,
                          textAlign: TextAlign.center,
                          style: const TextStyle(
                            color: AppTheme.textOnDarkMuted,
                            fontSize: 13,
                          ),
                        ),
                      ],
                      const SizedBox(height: 24),
                      InkWell(
                        onTap: _isAuthenticating ? null : _promptFingerprint,
                        borderRadius: BorderRadius.circular(999),
                        child: Container(
                          width: 84,
                          height: 84,
                          decoration: BoxDecoration(
                            color: AppTheme.solarGold.withValues(alpha: 0.16),
                            shape: BoxShape.circle,
                            border: Border.all(
                              color: AppTheme.solarGold,
                              width: 1.8,
                            ),
                          ),
                          child: _isAuthenticating
                              ? const Padding(
                                  padding: EdgeInsets.all(24),
                                  child: CircularProgressIndicator(
                                    color: AppTheme.solarGold,
                                    strokeWidth: 2.5,
                                  ),
                                )
                              : const Icon(
                                  Icons.fingerprint_rounded,
                                  size: 46,
                                  color: AppTheme.solarGold,
                                ),
                        ),
                      ),
                      const SizedBox(height: 14),
                      Text(
                        _statusMessage ?? 'Chạm biểu tượng để xác nhận bằng vân tay',
                        textAlign: TextAlign.center,
                        style: TextStyle(
                          color: _statusMessage != null
                              ? const Color(0xFFFCA5A5)
                              : AppTheme.textOnDarkMuted,
                          fontSize: 12.5,
                          fontWeight: FontWeight.w600,
                        ),
                      ),
                      const SizedBox(height: 20),
                      SizedBox(
                        width: double.infinity,
                        child: ElevatedButton.icon(
                          style: ElevatedButton.styleFrom(
                            backgroundColor: AppTheme.solarGold,
                            foregroundColor: AppTheme.obsidian,
                            padding: const EdgeInsets.symmetric(vertical: 13),
                          ),
                          onPressed: _isAuthenticating ? null : _promptFingerprint,
                          icon: const Icon(Icons.fingerprint_rounded),
                          label: const Text(
                            'Xác nhận vân tay',
                            style: TextStyle(fontWeight: FontWeight.w800),
                          ),
                        ),
                      ),
                      const SizedBox(height: 8),
                      TextButton(
                        onPressed: () =>
                            ref.read(authProvider.notifier).logout(forgetBiometric: false),
                        child: const Text(
                          'Đăng nhập bằng tài khoản khác',
                          style: TextStyle(
                            color: AppTheme.textOnDarkMuted,
                            fontSize: 12.5,
                            fontWeight: FontWeight.w600,
                          ),
                        ),
                      ),
                    ],
                  ),
                ),
              ),
            ),
          ),
        ),
      ),
    );
  }
}
