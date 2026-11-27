import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../../../core/widgets/server_connection_dialog.dart';
import '../providers/auth_provider.dart';
import '../widgets/biometric_quick_unlock_card.dart';
import '../widgets/login_form_card.dart';

class LoginScreen extends ConsumerStatefulWidget {
  const LoginScreen({super.key});

  @override
  ConsumerState<LoginScreen> createState() => _LoginScreenState();
}

class _LoginScreenState extends ConsumerState<LoginScreen> {
  int _activeTab = 0;

  final _loginFormKey = GlobalKey<FormState>();
  final _loginEmailController = TextEditingController();
  final _loginPasswordController = TextEditingController();
  bool _loginObscurePassword = true;

  final _registerFormKey = GlobalKey<FormState>();
  final _registerNameController = TextEditingController();
  final _registerEmailController = TextEditingController();
  final _registerPasswordController = TextEditingController();
  final _registerConfirmPasswordController = TextEditingController();
  bool _registerObscurePassword = true;
  bool _registerObscureConfirmPassword = true;

  @override
  void dispose() {
    _loginEmailController.dispose();
    _loginPasswordController.dispose();
    _registerNameController.dispose();
    _registerEmailController.dispose();
    _registerPasswordController.dispose();
    _registerConfirmPasswordController.dispose();
    super.dispose();
  }

  void _fillSampleAdmin() {
    _loginEmailController.text = 'admin@kho.com';
    _loginPasswordController.text = 'admin123';
    ScaffoldMessenger.of(context).showSnackBar(
      const SnackBar(
        content: Text('Đã điền tài khoản Quản trị viên mẫu (admin@kho.com)'),
        duration: Duration(seconds: 2),
      ),
    );
  }

  Future<void> _handleLogin() async {
    if (!(_loginFormKey.currentState?.validate() ?? false)) return;
    FocusScope.of(context).unfocus();
    final success = await ref.read(authProvider.notifier).loginWithEmail(
          _loginEmailController.text,
          _loginPasswordController.text,
        );
    if (success && mounted) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(content: Text('Đăng nhập thành công!'), duration: Duration(seconds: 2)),
      );
    }
  }

  Future<void> _handleRegister() async {
    if (!(_registerFormKey.currentState?.validate() ?? false)) return;
    FocusScope.of(context).unfocus();
    final success = await ref.read(authProvider.notifier).register(
          _registerNameController.text,
          _registerEmailController.text,
          _registerPasswordController.text,
        );
    if (success && mounted) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(content: Text('Đăng ký tài khoản thành công!'), duration: Duration(seconds: 2)),
      );
    }
  }

  @override
  Widget build(BuildContext context) {
    final authState = ref.watch(authProvider);

    return GlassSpatialBackground(
      child: Scaffold(
        backgroundColor: Colors.transparent,
        body: SafeArea(
          child: Center(
            child: SingleChildScrollView(
              padding: const EdgeInsets.symmetric(horizontal: 20.0, vertical: 16.0),
              child: ConstrainedBox(
                constraints: const BoxConstraints(maxWidth: 440),
                child: GlassAppear(
                  child: Column(
                    mainAxisAlignment: MainAxisAlignment.center,
                    crossAxisAlignment: CrossAxisAlignment.stretch,
                    children: [
                      Row(
                        mainAxisAlignment: MainAxisAlignment.spaceBetween,
                        children: [
                          Container(
                            padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 6),
                            decoration: BoxDecoration(
                              color: Colors.white.withValues(alpha: 0.78),
                              borderRadius: BorderRadius.circular(999),
                              border: Border.all(color: Colors.white),
                            ),
                            child: Row(
                              mainAxisSize: MainAxisSize.min,
                              children: [
                                const Text('KhoXR', style: TextStyle(fontSize: 13, fontWeight: FontWeight.w800, color: AppTheme.obsidian)),
                                const SizedBox(width: 5),
                                Container(width: 6, height: 6, decoration: const BoxDecoration(color: AppTheme.solarGold, shape: BoxShape.circle)),
                              ],
                            ),
                          ),
                          GestureDetector(
                            onTap: () => ServerConnectionDialog.show(context),
                            child: Container(
                              padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 7),
                              decoration: BoxDecoration(
                                color: Colors.white.withValues(alpha: 0.78),
                                borderRadius: BorderRadius.circular(999),
                                border: Border.all(color: Colors.white),
                              ),
                              child: const Row(
                                mainAxisSize: MainAxisSize.min,
                                children: [
                                  Icon(Icons.settings_ethernet_rounded, size: 15, color: AppTheme.obsidian),
                                  SizedBox(width: 5),
                                  Text('Máy chủ', style: TextStyle(fontSize: 12, fontWeight: FontWeight.w700, color: AppTheme.obsidian)),
                                ],
                              ),
                            ),
                          ),
                        ],
                      ),
                      const SizedBox(height: 22),
                      Center(
                        child: Container(
                          width: 76,
                          height: 76,
                          decoration: BoxDecoration(
                            gradient: AppTheme.primaryGradient,
                            borderRadius: BorderRadius.circular(24),
                            border: Border.all(color: Colors.white.withValues(alpha: 0.25), width: 1.4),
                            boxShadow: AppTheme.darkCardShadow,
                          ),
                          child: const Icon(Icons.inventory_2_rounded, size: 38, color: AppTheme.solarGold),
                        ),
                      ),
                      const SizedBox(height: 16),
                      const Text(
                        'Quản Lý Kho & Đơn Hàng',
                        textAlign: TextAlign.center,
                        style: TextStyle(fontSize: 24, fontWeight: FontWeight.w800, color: AppTheme.textPrimary, letterSpacing: -0.6),
                      ),
                      const SizedBox(height: 5),
                      const Text(
                        'Đăng nhập để vận hành kho bãi, tồn kho và tài chính',
                        textAlign: TextAlign.center,
                        style: TextStyle(fontSize: 13.5, color: AppTheme.textSecondary),
                      ),
                      const SizedBox(height: 20),
                      if (authState.error != null) ...[
                        AuthErrorBanner(
                          error: authState.error!,
                          onClear: () => ref.read(authProvider.notifier).clearError(),
                        ),
                        const SizedBox(height: 14),
                      ],
                      if (authState.hasSavedBiometricAccount && authState.savedBiometricUser != null) ...[
                        BiometricQuickUnlockCard(savedUser: authState.savedBiometricUser!),
                        const SizedBox(height: 14),
                      ],
                      LoginFormCard(
                        activeTab: _activeTab,
                        onTabChanged: (idx) {
                          ref.read(authProvider.notifier).clearError();
                          setState(() => _activeTab = idx);
                        },
                        isLoading: authState.isLoading,
                        loginFormKey: _loginFormKey,
                        loginEmailController: _loginEmailController,
                        loginPasswordController: _loginPasswordController,
                        loginObscurePassword: _loginObscurePassword,
                        onToggleLoginObscure: () => setState(() => _loginObscurePassword = !_loginObscurePassword),
                        onSubmitLogin: _handleLogin,
                        registerFormKey: _registerFormKey,
                        registerNameController: _registerNameController,
                        registerEmailController: _registerEmailController,
                        registerPasswordController: _registerPasswordController,
                        registerConfirmPasswordController: _registerConfirmPasswordController,
                        registerObscurePassword: _registerObscurePassword,
                        registerObscureConfirmPassword: _registerObscureConfirmPassword,
                        onToggleRegisterObscure: () => setState(() => _registerObscurePassword = !_registerObscurePassword),
                        onToggleRegisterConfirmObscure: () => setState(() => _registerObscureConfirmPassword = !_registerObscureConfirmPassword),
                        onSubmitRegister: _handleRegister,
                      ),
                      const SizedBox(height: 18),
                      const Row(
                        children: [
                          Expanded(child: Divider()),
                          Padding(
                            padding: EdgeInsets.symmetric(horizontal: 12),
                            child: Text(
                              'HOẶC TIẾP TỤC VỚI',
                              style: TextStyle(fontSize: 10.5, fontWeight: FontWeight.w700, color: AppTheme.textSecondary, letterSpacing: 0.8),
                            ),
                          ),
                          Expanded(child: Divider()),
                        ],
                      ),
                      const SizedBox(height: 14),
                      OutlinedButton(
                        onPressed: authState.isLoading ? null : () => ref.read(authProvider.notifier).loginWithGoogle(),
                        style: OutlinedButton.styleFrom(
                          padding: const EdgeInsets.symmetric(vertical: 14),
                          backgroundColor: Colors.white.withValues(alpha: 0.82),
                        ),
                        child: Row(
                          mainAxisAlignment: MainAxisAlignment.center,
                          children: [
                            Image.network(
                              'https://upload.wikimedia.org/wikipedia/commons/thumb/c/c1/Google_%22G%22_logo.svg/1200px-Google_%22G%22_logo.svg.png',
                              height: 19,
                              width: 19,
                              errorBuilder: (_, _, _) => const Icon(Icons.g_mobiledata_rounded, size: 24, color: AppTheme.obsidian),
                            ),
                            const SizedBox(width: 10),
                            const Flexible(
                              child: Text(
                                'Đăng nhập với Google',
                                style: TextStyle(fontSize: 14.5, fontWeight: FontWeight.w700, color: AppTheme.textPrimary),
                                overflow: TextOverflow.ellipsis,
                              ),
                            ),
                          ],
                        ),
                      ),
                      const SizedBox(height: 18),
                      Center(
                        child: GestureDetector(
                          onTap: () {
                            setState(() => _activeTab = 0);
                            _fillSampleAdmin();
                          },
                          child: Container(
                            padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 8),
                            decoration: BoxDecoration(
                              color: AppTheme.solarGoldSoft.withValues(alpha: 0.9),
                              borderRadius: BorderRadius.circular(999),
                              border: Border.all(color: Colors.white),
                            ),
                            child: const Row(
                              mainAxisSize: MainAxisSize.min,
                              children: [
                                Icon(Icons.shield_outlined, size: 15, color: AppTheme.obsidian),
                                SizedBox(width: 6),
                                Flexible(
                                  child: Text(
                                    'Điền tài khoản Admin mẫu (admin@kho.com)',
                                    style: TextStyle(fontSize: 11.5, fontWeight: FontWeight.w700, color: AppTheme.obsidian),
                                    overflow: TextOverflow.ellipsis,
                                  ),
                                ),
                              ],
                            ),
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
