import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:image_picker/image_picker.dart';
import '../../../core/constants/api_constants.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../providers/auth_provider.dart';
import '../widgets/profile_biometric_card.dart';
import '../widgets/profile_password_card.dart';

class ProfileScreen extends ConsumerStatefulWidget {
  const ProfileScreen({super.key});

  @override
  ConsumerState<ProfileScreen> createState() => _ProfileScreenState();
}

class _ProfileScreenState extends ConsumerState<ProfileScreen> {
  final _profileFormKey = GlobalKey<FormState>();
  final _passwordFormKey = GlobalKey<FormState>();

  late final TextEditingController _nameController;
  final _currentPasswordController = TextEditingController();
  final _newPasswordController = TextEditingController();
  final _confirmPasswordController = TextEditingController();

  bool _isSavingProfile = false;
  bool _isUploadingAvatar = false;
  bool _isSavingPassword = false;
  bool _isUpdatingBiometric = false;

  bool _obscureCurrent = true;
  bool _obscureNew = true;
  bool _obscureConfirm = true;

  @override
  void initState() {
    super.initState();
    final user = ref.read(authProvider).user;
    final initialName = (user?['name'] ?? user?['fullName'] ?? '').toString();
    _nameController = TextEditingController(text: initialName);
  }

  @override
  void dispose() {
    _nameController.dispose();
    _currentPasswordController.dispose();
    _newPasswordController.dispose();
    _confirmPasswordController.dispose();
    super.dispose();
  }

  void _showSnack(String message, {bool isError = false}) {
    if (!mounted) return;
    ScaffoldMessenger.of(context).showSnackBar(
      SnackBar(
        content: Text(message),
        backgroundColor: isError ? AppTheme.error : AppTheme.obsidian,
        behavior: SnackBarBehavior.floating,
      ),
    );
  }

  Future<void> _pickAndUploadAvatar(ImageSource source) async {
    final picker = ImagePicker();
    final picked = await picker.pickImage(source: source, maxWidth: 800, maxHeight: 800, imageQuality: 85);
    if (picked == null || !mounted) return;

    setState(() => _isUploadingAvatar = true);
    try {
      final notifier = ref.read(authProvider.notifier);
      final uploadedUrl = await notifier.uploadAvatar(picked.path);
      final currentName = _nameController.text.trim().isNotEmpty
          ? _nameController.text.trim()
          : (ref.read(authProvider).user?['name'] ?? 'Người dùng').toString();

      await notifier.updateProfile(name: currentName, pictureUrl: uploadedUrl);
      _showSnack('Đã cập nhật ảnh đại diện thành công!');
    } catch (e) {
      _showSnack(e.toString().replaceFirst('Exception: ', ''), isError: true);
    } finally {
      if (mounted) setState(() => _isUploadingAvatar = false);
    }
  }

  void _showAvatarSourceSheet() {
    showModalBottomSheet(
      context: context,
      backgroundColor: AppTheme.warmSurface,
      shape: const RoundedRectangleBorder(borderRadius: BorderRadius.vertical(top: Radius.circular(24))),
      builder: (ctx) => SafeArea(
        child: Padding(
          padding: const EdgeInsets.fromLTRB(16, 14, 16, 20),
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              Container(
                width: 40,
                height: 4,
                decoration: BoxDecoration(color: Colors.black.withValues(alpha: 0.16), borderRadius: BorderRadius.circular(999)),
              ),
              const SizedBox(height: 14),
              const Text('Thay đổi ảnh đại diện', style: TextStyle(fontSize: 16, fontWeight: FontWeight.w800, color: AppTheme.obsidian)),
              const SizedBox(height: 12),
              ListTile(
                shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(14)),
                leading: const CircleAvatar(backgroundColor: AppTheme.solarGoldSoft, child: Icon(Icons.camera_alt_rounded, color: AppTheme.obsidian)),
                title: const Text('Chụp ảnh mới', style: TextStyle(fontWeight: FontWeight.w700)),
                subtitle: const Text('Sử dụng camera điện thoại'),
                onTap: () {
                  Navigator.pop(ctx);
                  _pickAndUploadAvatar(ImageSource.camera);
                },
              ),
              const SizedBox(height: 6),
              ListTile(
                shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(14)),
                leading: CircleAvatar(backgroundColor: AppTheme.obsidian.withValues(alpha: 0.08), child: const Icon(Icons.photo_library_rounded, color: AppTheme.obsidian)),
                title: const Text('Chọn từ thư viện ảnh', style: TextStyle(fontWeight: FontWeight.w700)),
                subtitle: const Text('Chọn ảnh có sẵn trên máy'),
                onTap: () {
                  Navigator.pop(ctx);
                  _pickAndUploadAvatar(ImageSource.gallery);
                },
              ),
            ],
          ),
        ),
      ),
    );
  }

  Future<void> _saveProfile() async {
    if (!_profileFormKey.currentState!.validate()) return;
    setState(() => _isSavingProfile = true);
    try {
      final currentPic = ref.read(authProvider).user?['pictureUrl']?.toString();
      await ref.read(authProvider.notifier).updateProfile(name: _nameController.text.trim(), pictureUrl: currentPic);
      _showSnack('Đã lưu thông tin cá nhân.');
    } catch (e) {
      _showSnack(e.toString().replaceFirst('Exception: ', ''), isError: true);
    } finally {
      if (mounted) setState(() => _isSavingProfile = false);
    }
  }

  Future<void> _savePassword() async {
    if (!_passwordFormKey.currentState!.validate()) return;
    final hasPassword = ref.read(authProvider).hasPassword;
    setState(() => _isSavingPassword = true);
    try {
      await ref.read(authProvider.notifier).changePassword(
            currentPassword: hasPassword ? _currentPasswordController.text : null,
            newPassword: _newPasswordController.text,
          );
      _currentPasswordController.clear();
      _newPasswordController.clear();
      _confirmPasswordController.clear();
      _showSnack(hasPassword ? 'Đổi mật khẩu thành công!' : 'Đã thiết lập mật khẩu đăng nhập cho tài khoản!');
    } catch (e) {
      _showSnack(e.toString().replaceFirst('Exception: ', ''), isError: true);
    } finally {
      if (mounted) setState(() => _isSavingPassword = false);
    }
  }

  Future<void> _toggleBiometric(bool enabled) async {
    setState(() => _isUpdatingBiometric = true);
    final res = await ref.read(authProvider.notifier).setBiometricEnabled(enabled);
    if (!mounted) return;
    setState(() => _isUpdatingBiometric = false);

    if (res.success) {
      _showSnack(enabled ? 'Đã bật khóa vân tay cho tài khoản này trên thiết bị.' : 'Đã tắt khóa vân tay.');
    } else {
      _showSnack(res.errorMessage ?? 'Không thể cập nhật cài đặt vân tay.', isError: true);
    }
  }

  void _lockNow() {
    ref.read(authProvider.notifier).lockAppNow();
    Navigator.of(context).popUntil((route) => route.isFirst);
  }

  @override
  Widget build(BuildContext context) {
    final authState = ref.watch(authProvider);
    final user = authState.user;
    final name = (user?['name'] ?? user?['fullName'] ?? 'Người dùng KhoXR').toString();
    final email = (user?['email'] ?? '').toString();
    final resolvedAvatar = ApiConstants.resolveImageUrl((user?['pictureUrl'] ?? '').toString());
    final initial = name.isNotEmpty ? name.substring(0, 1).toUpperCase() : 'U';
    final isGoogleLinked = (user?['googleId'] ?? '').toString().isNotEmpty;

    return GlassSubPageScaffold(
      title: 'Tài khoản cá nhân',
      subtitle: 'Cập nhật tên, ảnh đại diện, mật khẩu & khóa vân tay',
      body: ListView(
        padding: const EdgeInsets.fromLTRB(14, 8, 14, 28),
        children: [
          GlassCard(
            variant: GlassCardVariant.obsidian,
            padding: const EdgeInsets.all(20),
            child: Column(
              children: [
                Stack(
                  alignment: Alignment.bottomRight,
                  children: [
                    GestureDetector(
                      onTap: _isUploadingAvatar ? null : _showAvatarSourceSheet,
                      child: CircleAvatar(
                        radius: 44,
                        backgroundColor: AppTheme.solarGold,
                        backgroundImage: resolvedAvatar.isNotEmpty ? NetworkImage(resolvedAvatar) : null,
                        child: _isUploadingAvatar
                            ? const SizedBox(
                                width: 26,
                                height: 26,
                                child: CircularProgressIndicator(strokeWidth: 2.5, color: AppTheme.obsidian),
                              )
                            : resolvedAvatar.isEmpty
                                ? Text(initial, style: const TextStyle(fontSize: 32, fontWeight: FontWeight.w800, color: AppTheme.obsidian))
                                : null,
                      ),
                    ),
                    GestureDetector(
                      onTap: _isUploadingAvatar ? null : _showAvatarSourceSheet,
                      child: Container(
                        width: 30,
                        height: 30,
                        decoration: BoxDecoration(
                          color: Colors.white,
                          shape: BoxShape.circle,
                          border: Border.all(color: AppTheme.obsidian, width: 2),
                        ),
                        child: const Icon(Icons.camera_alt_rounded, size: 15, color: AppTheme.obsidian),
                      ),
                    ),
                  ],
                ),
                const SizedBox(height: 12),
                Text(name, style: const TextStyle(color: AppTheme.textOnDark, fontSize: 18, fontWeight: FontWeight.w800), textAlign: TextAlign.center),
                const SizedBox(height: 4),
                Text(email, style: const TextStyle(color: AppTheme.textOnDarkMuted, fontSize: 13), textAlign: TextAlign.center),
                const SizedBox(height: 12),
                Wrap(
                  spacing: 8,
                  runSpacing: 6,
                  alignment: WrapAlignment.center,
                  children: [
                    GlassStatusPill(
                      label: switch ((authState.user?['role'] ?? 'Employee').toString().toLowerCase()) {
                        'admin' => 'Admin',
                        'manager' => 'Quản lý',
                        'warehousestaff' => 'Thủ kho',
                        'salesstaff' => 'Bán hàng',
                        _ => 'Nhân viên',
                      },
                      tone: authState.isAdmin ? GlassPillTone.gold : GlassPillTone.frosted,
                      icon: authState.isAdmin ? Icons.shield_rounded : Icons.badge_outlined,
                    ),
                    if (isGoogleLinked)
                      const GlassStatusPill(label: 'Đã liên kết Google', tone: GlassPillTone.mint, icon: Icons.g_mobiledata_rounded),
                  ],
                ),
                const SizedBox(height: 12),
                OutlinedButton.icon(
                  onPressed: _isUploadingAvatar ? null : _showAvatarSourceSheet,
                  style: OutlinedButton.styleFrom(
                    foregroundColor: AppTheme.solarGold,
                    side: BorderSide(color: AppTheme.solarGold.withValues(alpha: 0.65)),
                    shape: const StadiumBorder(),
                  ),
                  icon: const Icon(Icons.photo_camera_outlined, size: 17),
                  label: Text(_isUploadingAvatar ? 'Đang tải ảnh lên...' : 'Đổi ảnh đại diện', style: const TextStyle(fontWeight: FontWeight.w700)),
                ),
              ],
            ),
          ),
          const SizedBox(height: 14),
          GlassCard(
            padding: const EdgeInsets.all(18),
            child: Form(
              key: _profileFormKey,
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  const Row(
                    children: [
                      Icon(Icons.person_outline_rounded, color: AppTheme.obsidian, size: 20),
                      SizedBox(width: 8),
                      Text('Thông tin hiển thị', style: TextStyle(fontSize: 15.5, fontWeight: FontWeight.w800, color: AppTheme.obsidian)),
                    ],
                  ),
                  const SizedBox(height: 14),
                  TextFormField(
                    controller: _nameController,
                    textCapitalization: TextCapitalization.words,
                    decoration: const InputDecoration(labelText: 'Họ và tên', prefixIcon: Icon(Icons.badge_outlined)),
                    validator: (value) => (value == null || value.trim().length < 2) ? 'Tên hiển thị phải có ít nhất 2 ký tự' : null,
                  ),
                  const SizedBox(height: 12),
                  TextFormField(
                    initialValue: email,
                    readOnly: true,
                    decoration: const InputDecoration(labelText: 'Email tài khoản', prefixIcon: Icon(Icons.email_outlined)),
                  ),
                  const SizedBox(height: 16),
                  SizedBox(
                    height: 46,
                    child: ElevatedButton.icon(
                      onPressed: _isSavingProfile ? null : _saveProfile,
                      icon: _isSavingProfile
                          ? const SizedBox(width: 16, height: 16, child: CircularProgressIndicator(strokeWidth: 2, color: Colors.white))
                          : const Icon(Icons.save_rounded, size: 18),
                      label: Text(_isSavingProfile ? 'Đang lưu...' : 'Lưu thông tin cá nhân'),
                    ),
                  ),
                ],
              ),
            ),
          ),
          const SizedBox(height: 14),
          ProfileBiometricCard(
            isBiometricSupported: authState.isBiometricSupported,
            isBiometricEnabled: authState.isBiometricEnabled,
            isUpdatingBiometric: _isUpdatingBiometric,
            onToggleBiometric: _toggleBiometric,
            onLockNow: _lockNow,
          ),
          const SizedBox(height: 14),
          ProfilePasswordCard(
            formKey: _passwordFormKey,
            hasPassword: authState.hasPassword,
            isSaving: _isSavingPassword,
            currentPasswordController: _currentPasswordController,
            newPasswordController: _newPasswordController,
            confirmPasswordController: _confirmPasswordController,
            obscureCurrent: _obscureCurrent,
            obscureNew: _obscureNew,
            obscureConfirm: _obscureConfirm,
            onToggleCurrent: () => setState(() => _obscureCurrent = !_obscureCurrent),
            onToggleNew: () => setState(() => _obscureNew = !_obscureNew),
            onToggleConfirm: () => setState(() => _obscureConfirm = !_obscureConfirm),
            onSave: _savePassword,
          ),
        ],
      ),
    );
  }
}
