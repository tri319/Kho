import 'package:flutter/material.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/glass_widgets.dart';

class LoginFormCard extends StatelessWidget {
  final int activeTab;
  final ValueChanged<int> onTabChanged;
  final bool isLoading;

  final GlobalKey<FormState> loginFormKey;
  final TextEditingController loginEmailController;
  final TextEditingController loginPasswordController;
  final bool loginObscurePassword;
  final VoidCallback onToggleLoginObscure;
  final VoidCallback onSubmitLogin;

  final GlobalKey<FormState> registerFormKey;
  final TextEditingController registerNameController;
  final TextEditingController registerEmailController;
  final TextEditingController registerPasswordController;
  final TextEditingController registerConfirmPasswordController;
  final bool registerObscurePassword;
  final bool registerObscureConfirmPassword;
  final VoidCallback onToggleRegisterObscure;
  final VoidCallback onToggleRegisterConfirmObscure;
  final VoidCallback onSubmitRegister;

  const LoginFormCard({
    super.key,
    required this.activeTab,
    required this.onTabChanged,
    required this.isLoading,
    required this.loginFormKey,
    required this.loginEmailController,
    required this.loginPasswordController,
    required this.loginObscurePassword,
    required this.onToggleLoginObscure,
    required this.onSubmitLogin,
    required this.registerFormKey,
    required this.registerNameController,
    required this.registerEmailController,
    required this.registerPasswordController,
    required this.registerConfirmPasswordController,
    required this.registerObscurePassword,
    required this.registerObscureConfirmPassword,
    required this.onToggleRegisterObscure,
    required this.onToggleRegisterConfirmObscure,
    required this.onSubmitRegister,
  });

  @override
  Widget build(BuildContext context) {
    return GlassCard(
      enableBlur: true,
      padding: const EdgeInsets.all(18),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Container(
            padding: const EdgeInsets.symmetric(vertical: 10, horizontal: 14),
            decoration: BoxDecoration(
              color: AppTheme.obsidian,
              borderRadius: BorderRadius.circular(999),
            ),
            child: const Text(
              'Đăng nhập tài khoản',
              textAlign: TextAlign.center,
              style: TextStyle(
                fontSize: 13.5,
                fontWeight: FontWeight.w700,
                color: AppTheme.solarGold,
              ),
            ),
          ),
          const SizedBox(height: 16),
          _buildLoginForm(),
        ],
      ),
    );
  }

  Widget _buildLoginForm() {
    return Form(
      key: loginFormKey,
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          TextFormField(
            controller: loginEmailController,
            keyboardType: TextInputType.emailAddress,
            decoration: const InputDecoration(
              labelText: 'Email',
              hintText: 'name@example.com',
              prefixIcon: Icon(Icons.email_outlined),
            ),
            validator: (value) {
              if (value == null || value.trim().isEmpty) return 'Vui lòng nhập email';
              if (!value.contains('@') || !value.contains('.')) return 'Email không đúng định dạng';
              return null;
            },
          ),
          const SizedBox(height: 14),
          TextFormField(
            controller: loginPasswordController,
            obscureText: loginObscurePassword,
            decoration: InputDecoration(
              labelText: 'Mật khẩu',
              prefixIcon: const Icon(Icons.lock_outline),
              suffixIcon: IconButton(
                icon: Icon(loginObscurePassword ? Icons.visibility_off_outlined : Icons.visibility_outlined, size: 20),
                onPressed: onToggleLoginObscure,
              ),
            ),
            validator: (value) {
              if (value == null || value.isEmpty) return 'Vui lòng nhập mật khẩu';
              return null;
            },
          ),
          const SizedBox(height: 18),
          ElevatedButton(
            onPressed: isLoading ? null : onSubmitLogin,
            style: ElevatedButton.styleFrom(padding: const EdgeInsets.symmetric(vertical: 15)),
            child: isLoading
                ? const SizedBox(
                    width: 20,
                    height: 20,
                    child: CircularProgressIndicator(strokeWidth: 2.3, color: AppTheme.solarGold),
                  )
                : const Row(
                    mainAxisAlignment: MainAxisAlignment.center,
                    children: [
                      Text('Đăng nhập hệ thống', style: TextStyle(fontSize: 15, fontWeight: FontWeight.w700)),
                      SizedBox(width: 8),
                      Icon(Icons.arrow_forward_rounded, size: 18, color: AppTheme.solarGold),
                    ],
                  ),
          ),
        ],
      ),
    );
  }
}
