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

  Future<void> _handleLogin() async {
    if (!(_loginFormKey.currentState?.validate() ?? false)) return;
    FocusScope.of(context).unfocus();
    final success = await ref.read(authProvider.notifier).loginWithEmail(
          _loginEmailController.text,
          _loginPasswordController.text,
        );
    if (success && mounted) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text('Đăng nhập thành công!'),
          duration: Duration(seconds: 2),
        ),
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
        const SnackBar(
          content: Text('Đăng ký tài khoản thành công!'),
          duration: Duration(seconds: 2),
        ),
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
              padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 16),
              child: ConstrainedBox(
                constraints: const BoxConstraints(maxWidth: 440),
                child: GlassAppear(
                  child: Column(
                    mainAxisAlignment: MainAxisAlignment.center,
                    crossAxisAlignment: CrossAxisAlignment.stretch,
                    children: [
                      // Top Brand & Server Utility Strip
                      Row(
                        mainAxisAlignment: MainAxisAlignment.spaceBetween,
                        children: [
                          Container(
                            padding: const EdgeInsets.symmetric(
                              horizontal: 12,
                              vertical: 7,
                            ),
                            decoration: BoxDecoration(
                              color: Colors.white.withValues(alpha: 0.9),
                              borderRadius: BorderRadius.circular(999),
                              border: Border.all(
                                color: AppTheme.border,
                                width: 1,
                              ),
                              boxShadow: AppTheme.cardShadow,
                            ),
                            child: Row(
                              mainAxisSize: MainAxisSize.min,
                              children: [
                                Container(
                                  width: 7,
                                  height: 7,
                                  decoration: const BoxDecoration(
                                    color: AppTheme.amberAccent,
                                    shape: BoxShape.circle,
                                  ),
                                ),
                                const SizedBox(width: 7),
                                const Text(
                                  'KhoXR',
                                  style: TextStyle(
                                    fontSize: 13.5,
                                    fontWeight: FontWeight.w800,
                                    color: AppTheme.obsidian,
                                    letterSpacing: -0.3,
                                  ),
                                ),
                              ],
                            ),
                          ),
                          Material(
                            color: Colors.transparent,
                            borderRadius: BorderRadius.circular(999),
                            child: InkWell(
                              borderRadius: BorderRadius.circular(999),
                              onTap: () => ServerConnectionDialog.show(context),
                              child: Ink(
                                padding: const EdgeInsets.symmetric(
                                  horizontal: 12,
                                  vertical: 7,
                                ),
                                decoration: BoxDecoration(
                                  color: Colors.white.withValues(alpha: 0.9),
                                  borderRadius: BorderRadius.circular(999),
                                  border: Border.all(
                                    color: AppTheme.border,
                                    width: 1,
                                  ),
                                  boxShadow: AppTheme.cardShadow,
                                ),
                                child: const Row(
                                  mainAxisSize: MainAxisSize.min,
                                  children: [
                                    Icon(
                                      Icons.settings_ethernet_rounded,
                                      size: 15,
                                      color: AppTheme.amberAccent,
                                    ),
                                    SizedBox(width: 6),
                                    Text(
                                      'Máy chủ',
                                      style: TextStyle(
                                        fontSize: 12.5,
                                        fontWeight: FontWeight.w700,
                                        color: AppTheme.obsidian,
                                      ),
                                    ),
                                  ],
                                ),
                              ),
                            ),
                          ),
                        ],
                      ),

                      const SizedBox(height: 24),

                      // Signature Obsidian Emblem with Subtle Warm Halo
                      Center(
                        child: Container(
                          padding: const EdgeInsets.all(6),
                          decoration: BoxDecoration(
                            shape: BoxShape.circle,
                            gradient: RadialGradient(
                              colors: [
                                AppTheme.solarGold.withValues(alpha: 0.38),
                                AppTheme.amberAccent.withValues(alpha: 0.12),
                                Colors.transparent,
                              ],
                            ),
                          ),
                          child: Container(
                            width: 74,
                            height: 74,
                            decoration: BoxDecoration(
                              gradient: AppTheme.primaryGradient,
                              borderRadius: BorderRadius.circular(22),
                              border: Border.all(
                                color: AppTheme.solarGold.withValues(alpha: 0.48),
                                width: 1.4,
                              ),
                              boxShadow: [
                                ...AppTheme.darkCardShadow,
                                BoxShadow(
                                  color: AppTheme.amberAccent.withValues(alpha: 0.25),
                                  blurRadius: 22,
                                  spreadRadius: 1,
                                ),
                              ],
                            ),
                            child: const Icon(
                              Icons.inventory_2_rounded,
                              size: 36,
                              color: AppTheme.solarGold,
                            ),
                          ),
                        ),
                      ),

                      const SizedBox(height: 16),

                      const Text(
                        'Quản Lý Kho & Đơn Hàng',
                        textAlign: TextAlign.center,
                        style: TextStyle(
                          fontSize: 23,
                          fontWeight: FontWeight.w800,
                          color: AppTheme.textPrimary,
                          letterSpacing: -0.6,
                        ),
                      ),
                      const SizedBox(height: 6),
                      const Text(
                        'Đăng nhập để vận hành kho bãi, tồn kho và tài chính',
                        textAlign: TextAlign.center,
                        style: TextStyle(
                          fontSize: 13.5,
                          color: AppTheme.textSecondary,
                          height: 1.35,
                        ),
                      ),

                      const SizedBox(height: 20),

                      if (authState.error != null) ...[
                        AuthErrorBanner(
                          error: authState.error!,
                          onClear: () => ref.read(authProvider.notifier).clearError(),
                        ),
                        const SizedBox(height: 16),
                      ],

                      if (authState.hasSavedBiometricAccount &&
                          authState.savedBiometricUser != null) ...[
                        BiometricQuickUnlockCard(
                          savedUser: authState.savedBiometricUser!,
                        ),
                        const SizedBox(height: 16),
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
                        onToggleLoginObscure: () => setState(
                          () => _loginObscurePassword = !_loginObscurePassword,
                        ),
                        onSubmitLogin: _handleLogin,
                        registerFormKey: _registerFormKey,
                        registerNameController: _registerNameController,
                        registerEmailController: _registerEmailController,
                        registerPasswordController: _registerPasswordController,
                        registerConfirmPasswordController:
                            _registerConfirmPasswordController,
                        registerObscurePassword: _registerObscurePassword,
                        registerObscureConfirmPassword:
                            _registerObscureConfirmPassword,
                        onToggleRegisterObscure: () => setState(
                          () => _registerObscurePassword = !_registerObscurePassword,
                        ),
                        onToggleRegisterConfirmObscure: () => setState(
                          () => _registerObscureConfirmPassword =
                              !_registerObscureConfirmPassword,
                        ),
                        onSubmitRegister: _handleRegister,
                      ),

                      const SizedBox(height: 16),

                      const Row(
                        children: [
                          Expanded(child: Divider()),
                          Padding(
                            padding: EdgeInsets.symmetric(horizontal: 12),
                            child: Text(
                              'HOẶC TIẾP TỤC VỚI',
                              style: TextStyle(
                                fontSize: 10.5,
                                fontWeight: FontWeight.w700,
                                color: AppTheme.textSecondary,
                                letterSpacing: 0.8,
                              ),
                            ),
                          ),
                          Expanded(child: Divider()),
                        ],
                      ),

                      const SizedBox(height: 16),

                      OutlinedButton(
                        onPressed: authState.isLoading
                            ? null
                            : () => ref.read(authProvider.notifier).loginWithGoogle(),
                        style: OutlinedButton.styleFrom(
                          padding: const EdgeInsets.symmetric(vertical: 14),
                          backgroundColor: Colors.white.withValues(alpha: 0.94),
                          side: const BorderSide(color: AppTheme.border, width: 1.1),
                          shape: RoundedRectangleBorder(
                            borderRadius: BorderRadius.circular(14),
                          ),
                        ),
                        child: Row(
                          mainAxisAlignment: MainAxisAlignment.center,
                          children: [
                            Image.network(
                              'https://upload.wikimedia.org/wikipedia/commons/thumb/c/c1/Google_%22G%22_logo.svg/1200px-Google_%22G%22_logo.svg.png',
                              height: 19,
                              width: 19,
                              errorBuilder: (_, _, _) => const Icon(
                                Icons.g_mobiledata_rounded,
                                size: 24,
                                color: AppTheme.obsidian,
                              ),
                            ),
                            const SizedBox(width: 10),
                            const Flexible(
                              child: Text(
                                'Đăng nhập với Google',
                                style: TextStyle(
                                  fontSize: 14.5,
                                  fontWeight: FontWeight.w700,
                                  color: AppTheme.textPrimary,
                                ),
                                overflow: TextOverflow.ellipsis,
                              ),
                            ),
                          ],
                        ),
                      ),

                      const SizedBox(height: 16),

                      const Center(
                        child: Text(
                          'Chưa có tài khoản? Liên hệ Quản trị viên để được cấp quyền.',
                          textAlign: TextAlign.center,
                          style: TextStyle(
                            fontSize: 12,
                            color: AppTheme.textSecondary,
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
