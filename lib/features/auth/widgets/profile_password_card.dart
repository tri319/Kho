import 'package:flutter/material.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/glass_widgets.dart';

class ProfilePasswordCard extends StatelessWidget {
  final GlobalKey<FormState> formKey;
  final bool hasPassword;
  final bool isSaving;
  final TextEditingController currentPasswordController;
  final TextEditingController newPasswordController;
  final TextEditingController confirmPasswordController;
  final bool obscureCurrent;
  final bool obscureNew;
  final bool obscureConfirm;
  final VoidCallback onToggleCurrent;
  final VoidCallback onToggleNew;
  final VoidCallback onToggleConfirm;
  final VoidCallback onSave;

  const ProfilePasswordCard({
    super.key,
    required this.formKey,
    required this.hasPassword,
    required this.isSaving,
    required this.currentPasswordController,
    required this.newPasswordController,
    required this.confirmPasswordController,
    required this.obscureCurrent,
    required this.obscureNew,
    required this.obscureConfirm,
    required this.onToggleCurrent,
    required this.onToggleNew,
    required this.onToggleConfirm,
    required this.onSave,
  });

  @override
  Widget build(BuildContext context) {
    return GlassCard(
      padding: const EdgeInsets.all(18),
      child: Form(
        key: formKey,
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Row(
              children: [
                const Icon(Icons.lock_reset_rounded, color: AppTheme.obsidian, size: 20),
                const SizedBox(width: 8),
                Expanded(
                  child: Text(
                    hasPassword ? 'Đổi mật khẩu' : 'Thiết lập mật khẩu đăng nhập',
                    style: const TextStyle(fontSize: 15.5, fontWeight: FontWeight.w800, color: AppTheme.obsidian),
                  ),
                ),
              ],
            ),
            const SizedBox(height: 6),
            Text(
              hasPassword
                  ? 'Nhập mật khẩu hiện tại để đổi sang mật khẩu mới.'
                  : 'Tài khoản này đăng nhập bằng Google nên chưa có mật khẩu. Bạn có thể tạo mật khẩu riêng tại đây.',
              style: const TextStyle(fontSize: 12.5, color: AppTheme.textSecondary),
            ),
            const SizedBox(height: 14),
            if (hasPassword) ...[
              TextFormField(
                controller: currentPasswordController,
                obscureText: obscureCurrent,
                decoration: InputDecoration(
                  labelText: 'Mật khẩu hiện tại',
                  prefixIcon: const Icon(Icons.lock_outline_rounded),
                  suffixIcon: IconButton(
                    icon: Icon(obscureCurrent ? Icons.visibility_outlined : Icons.visibility_off_outlined),
                    onPressed: onToggleCurrent,
                  ),
                ),
                validator: (v) => (v == null || v.isEmpty) ? 'Vui lòng nhập mật khẩu hiện tại' : null,
              ),
              const SizedBox(height: 12),
            ],
            TextFormField(
              controller: newPasswordController,
              obscureText: obscureNew,
              decoration: InputDecoration(
                labelText: 'Mật khẩu mới',
                prefixIcon: const Icon(Icons.vpn_key_outlined),
                suffixIcon: IconButton(
                  icon: Icon(obscureNew ? Icons.visibility_outlined : Icons.visibility_off_outlined),
                  onPressed: onToggleNew,
                ),
              ),
              validator: (v) => (v == null || v.length < 6) ? 'Mật khẩu mới phải có ít nhất 6 ký tự' : null,
            ),
            const SizedBox(height: 12),
            TextFormField(
              controller: confirmPasswordController,
              obscureText: obscureConfirm,
              decoration: InputDecoration(
                labelText: 'Xác nhận mật khẩu mới',
                prefixIcon: const Icon(Icons.check_circle_outline_rounded),
                suffixIcon: IconButton(
                  icon: Icon(obscureConfirm ? Icons.visibility_outlined : Icons.visibility_off_outlined),
                  onPressed: onToggleConfirm,
                ),
              ),
              validator: (v) => (v != newPasswordController.text) ? 'Mật khẩu xác nhận không khớp' : null,
            ),
            const SizedBox(height: 16),
            SizedBox(
              height: 46,
              child: ElevatedButton.icon(
                onPressed: isSaving ? null : onSave,
                style: ElevatedButton.styleFrom(backgroundColor: AppTheme.obsidian, foregroundColor: Colors.white),
                icon: isSaving
                    ? const SizedBox(width: 16, height: 16, child: CircularProgressIndicator(strokeWidth: 2, color: Colors.white))
                    : const Icon(Icons.shield_outlined, size: 18),
                label: Text(
                  isSaving ? 'Đang cập nhật...' : (hasPassword ? 'Cập nhật mật khẩu' : 'Tạo mật khẩu đăng nhập'),
                ),
              ),
            ),
          ],
        ),
      ),
    );
  }
}
