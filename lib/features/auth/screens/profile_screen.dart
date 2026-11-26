import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:image_picker/image_picker.dart';
import '../../../core/constants/api_constants.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../providers/auth_provider.dart';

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
    final picked = await picker.pickImage(
      source: source,
      maxWidth: 800,
      maxHeight: 800,
      imageQuality: 85,
    );
    if (picked == null || !mounted) return;

    setState(() => _isUploadingAvatar = true);
    try {
      final notifier = ref.read(authProvider.notifier);
      final uploadedUrl = await notifier.uploadAvatar(picked.path);
      final currentName = _nameController.text.trim().isNotEmpty
          ? _nameController.text.trim()
          : (ref.read(authProvider).user?['name'] ?? 'Người dùng').toString();

      await notifier.updateProfile(
        name: currentName,
        pictureUrl: uploadedUrl,
      );
      _showSnack('Đã cập nhật ảnh đại diện thành công!');
    } catch (e) {
      _showSnack(
        e.toString().replaceFirst('Exception: ', ''),
        isError: true,
      );
    } finally {
      if (mounted) {
        setState(() => _isUploadingAvatar = false);
      }
    }
  }

  void _showAvatarSourceSheet() {
    showModalBottomSheet(
      context: context,
      backgroundColor: AppTheme.warmSurface,
      shape: const RoundedRectangleBorder(
        borderRadius: BorderRadius.vertical(top: Radius.circular(24)),
      ),
      builder: (ctx) => SafeArea(
        child: Padding(
          padding: const EdgeInsets.fromLTRB(16, 14, 16, 20),
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              Container(
                width: 40,
                height: 4,
                decoration: BoxDecoration(
                  color: Colors.black.withValues(alpha: 0.16),
                  borderRadius: BorderRadius.circular(999),
                ),
              ),
              const SizedBox(height: 14),
              const Text(
                'Thay đổi ảnh đại diện',
                style: TextStyle(
                  fontSize: 16,
                  fontWeight: FontWeight.w800,
                  color: AppTheme.obsidian,
                ),
              ),
              const SizedBox(height: 12),
              ListTile(
                shape: RoundedRectangleBorder(
                  borderRadius: BorderRadius.circular(14),
                ),
                leading: const CircleAvatar(
                  backgroundColor: AppTheme.solarGoldSoft,
                  child: Icon(Icons.camera_alt_rounded, color: AppTheme.obsidian),
                ),
                title: const Text(
                  'Chụp ảnh mới',
                  style: TextStyle(fontWeight: FontWeight.w700),
                ),
                subtitle: const Text('Sử dụng camera điện thoại'),
                onTap: () {
                  Navigator.pop(ctx);
                  _pickAndUploadAvatar(ImageSource.camera);
                },
              ),
              const SizedBox(height: 6),
              ListTile(
                shape: RoundedRectangleBorder(
                  borderRadius: BorderRadius.circular(14),
                ),
                leading: CircleAvatar(
                  backgroundColor: AppTheme.obsidian.withValues(alpha: 0.08),
                  child: const Icon(Icons.photo_library_rounded, color: AppTheme.obsidian),
                ),
                title: const Text(
                  'Chọn từ thư viện ảnh',
                  style: TextStyle(fontWeight: FontWeight.w700),
                ),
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
      await ref.read(authProvider.notifier).updateProfile(
            name: _nameController.text.trim(),
            pictureUrl: currentPic,
          );
      _showSnack('Đã lưu thông tin cá nhân.');
    } catch (e) {
      _showSnack(
        e.toString().replaceFirst('Exception: ', ''),
        isError: true,
      );
    } finally {
      if (mounted) {
        setState(() => _isSavingProfile = false);
      }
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
      _showSnack(
        hasPassword
            ? 'Đổi mật khẩu thành công!'
            : 'Đã thiết lập mật khẩu đăng nhập cho tài khoản!',
      );
    } catch (e) {
      _showSnack(
        e.toString().replaceFirst('Exception: ', ''),
        isError: true,
      );
    } finally {
      if (mounted) {
        setState(() => _isSavingPassword = false);
      }
    }
  }

  Future<void> _toggleBiometric(bool enabled) async {
    setState(() => _isUpdatingBiometric = true);
    final res = await ref.read(authProvider.notifier).setBiometricEnabled(enabled);
    if (!mounted) return;
    setState(() => _isUpdatingBiometric = false);

    if (res.success) {
      _showSnack(
        enabled
            ? 'Đã bật khóa vân tay cho tài khoản này trên thiết bị.'
            : 'Đã tắt khóa vân tay.',
      );
    } else {
      _showSnack(
        res.errorMessage ?? 'Không thể cập nhật cài đặt vân tay.',
        isError: true,
      );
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
    final pictureUrl = (user?['pictureUrl'] ?? '').toString();
    final resolvedAvatar = ApiConstants.resolveImageUrl(pictureUrl);
    final initial = name.isNotEmpty ? name.substring(0, 1).toUpperCase() : 'U';
    final isGoogleLinked = (user?['googleId'] ?? '').toString().isNotEmpty;

    return GlassSubPageScaffold(
      title: 'Tài khoản cá nhân',
      subtitle: 'Cập nhật tên, ảnh đại diện, mật khẩu & khóa vân tay',
      body: ListView(
        padding: const EdgeInsets.fromLTRB(14, 8, 14, 28),
        children: [
          // 1. Obsidian Profile Summary & Avatar Picker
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
                        backgroundImage: resolvedAvatar.isNotEmpty
                            ? NetworkImage(resolvedAvatar)
                            : null,
                        child: _isUploadingAvatar
                            ? const SizedBox(
                                width: 26,
                                height: 26,
                                child: CircularProgressIndicator(
                                  strokeWidth: 2.5,
                                  color: AppTheme.obsidian,
                                ),
                              )
                            : resolvedAvatar.isEmpty
                                ? Text(
                                    initial,
                                    style: const TextStyle(
                                      fontSize: 32,
                                      fontWeight: FontWeight.w800,
                                      color: AppTheme.obsidian,
                                    ),
                                  )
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
                        child: const Icon(
                          Icons.camera_alt_rounded,
                          size: 15,
                          color: AppTheme.obsidian,
                        ),
                      ),
                    ),
                  ],
                ),
                const SizedBox(height: 12),
                Text(
                  name,
                  style: const TextStyle(
                    color: AppTheme.textOnDark,
                    fontSize: 18,
                    fontWeight: FontWeight.w800,
                  ),
                  textAlign: TextAlign.center,
                ),
                const SizedBox(height: 4),
                Text(
                  email,
                  style: const TextStyle(
                    color: AppTheme.textOnDarkMuted,
                    fontSize: 13,
                  ),
                  textAlign: TextAlign.center,
                ),
                const SizedBox(height: 12),
                Wrap(
                  spacing: 8,
                  runSpacing: 6,
                  alignment: WrapAlignment.center,
                  children: [
                    GlassStatusPill(
                      label: authState.isAdmin ? 'Admin' : 'Nhân viên',
                      tone: authState.isAdmin
                          ? GlassPillTone.gold
                          : GlassPillTone.frosted,
                      icon: authState.isAdmin
                          ? Icons.shield_rounded
                          : Icons.badge_outlined,
                    ),
                    if (isGoogleLinked)
                      const GlassStatusPill(
                        label: 'Đã liên kết Google',
                        tone: GlassPillTone.mint,
                        icon: Icons.g_mobiledata_rounded,
                      ),
                  ],
                ),
                const SizedBox(height: 12),
                OutlinedButton.icon(
                  onPressed: _isUploadingAvatar ? null : _showAvatarSourceSheet,
                  style: OutlinedButton.styleFrom(
                    foregroundColor: AppTheme.solarGold,
                    side: BorderSide(
                      color: AppTheme.solarGold.withValues(alpha: 0.65),
                    ),
                    shape: const StadiumBorder(),
                  ),
                  icon: const Icon(Icons.photo_camera_outlined, size: 17),
                  label: Text(
                    _isUploadingAvatar ? 'Đang tải ảnh lên...' : 'Đổi ảnh đại diện',
                    style: const TextStyle(fontWeight: FontWeight.w700),
                  ),
                ),
              ],
            ),
          ),

          const SizedBox(height: 14),

          // 2. Basic Info Card (Name + Email)
          GlassCard(
            padding: const EdgeInsets.all(18),
            child: Form(
              key: _profileFormKey,
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  const Row(
                    children: [
                      Icon(Icons.person_outline_rounded,
                          color: AppTheme.obsidian, size: 20),
                      SizedBox(width: 8),
                      Text(
                        'Thông tin hiển thị',
                        style: TextStyle(
                          fontSize: 15.5,
                          fontWeight: FontWeight.w800,
                          color: AppTheme.obsidian,
                        ),
                      ),
                    ],
                  ),
                  const SizedBox(height: 14),
                  TextFormField(
                    controller: _nameController,
                    textCapitalization: TextCapitalization.words,
                    decoration: const InputDecoration(
                      labelText: 'Họ và tên',
                      prefixIcon: Icon(Icons.badge_outlined),
                    ),
                    validator: (value) {
                      if (value == null || value.trim().length < 2) {
                        return 'Tên hiển thị phải có ít nhất 2 ký tự';
                      }
                      return null;
                    },
                  ),
                  const SizedBox(height: 12),
                  TextFormField(
                    initialValue: email,
                    readOnly: true,
                    decoration: const InputDecoration(
                      labelText: 'Email tài khoản',
                      prefixIcon: Icon(Icons.email_outlined),
                    ),
                  ),
                  const SizedBox(height: 16),
                  SizedBox(
                    height: 46,
                    child: ElevatedButton.icon(
                      onPressed: _isSavingProfile ? null : _saveProfile,
                      icon: _isSavingProfile
                          ? const SizedBox(
                              width: 16,
                              height: 16,
                              child: CircularProgressIndicator(
                                strokeWidth: 2,
                                color: Colors.white,
                              ),
                            )
                          : const Icon(Icons.save_rounded, size: 18),
                      label: Text(
                        _isSavingProfile ? 'Đang lưu...' : 'Lưu thông tin cá nhân',
                      ),
                    ),
                  ),
                ],
              ),
            ),
          ),

          const SizedBox(height: 14),

          // 3. Biometric Fingerprint Card
          GlassCard(
            padding: const EdgeInsets.all(18),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                const Row(
                  children: [
                    Icon(Icons.fingerprint_rounded,
                        color: AppTheme.obsidian, size: 22),
                    SizedBox(width: 8),
                    Text(
                      'Bảo mật vân tay trên thiết bị',
                      style: TextStyle(
                        fontSize: 15.5,
                        fontWeight: FontWeight.w800,
                        color: AppTheme.obsidian,
                      ),
                    ),
                  ],
                ),
                const SizedBox(height: 8),
                if (authState.isBiometricSupported) ...[
                  SwitchListTile(
                    contentPadding: EdgeInsets.zero,
                    activeTrackColor: AppTheme.obsidian,
                    activeThumbColor: AppTheme.solarGold,
                    title: const Text(
                      'Xác thực vân tay khi mở lại app',
                      style: TextStyle(
                        fontSize: 14,
                        fontWeight: FontWeight.w700,
                        color: AppTheme.textPrimary,
                      ),
                    ),
                    subtitle: const Text(
                      'Lưu tài khoản trên máy này và yêu cầu vân tay khi mở lại ứng dụng hoặc đăng nhập nhanh.',
                      style: TextStyle(
                        fontSize: 12.5,
                        color: AppTheme.textSecondary,
                      ),
                    ),
                    value: authState.isBiometricEnabled,
                    onChanged: _isUpdatingBiometric ? null : _toggleBiometric,
                  ),
                  if (authState.isBiometricEnabled) ...[
                    const SizedBox(height: 10),
                    OutlinedButton.icon(
                      onPressed: _lockNow,
                      style: OutlinedButton.styleFrom(
                        foregroundColor: AppTheme.obsidian,
                        side: BorderSide(
                          color: AppTheme.obsidian.withValues(alpha: 0.25),
                        ),
                        shape: const StadiumBorder(),
                      ),
                      icon: const Icon(Icons.lock_outline_rounded, size: 18),
                      label: const Text(
                        'Khóa & kiểm tra vân tay ngay',
                        style: TextStyle(fontWeight: FontWeight.w700),
                      ),
                    ),
                  ],
                ] else
                  Container(
                    padding: const EdgeInsets.all(12),
                    decoration: BoxDecoration(
                      color: AppTheme.warmSurface,
                      borderRadius: BorderRadius.circular(14),
                    ),
                    child: const Row(
                      children: [
                        Icon(Icons.info_outline_rounded,
                            color: AppTheme.textSecondary, size: 18),
                        SizedBox(width: 10),
                        Expanded(
                          child: Text(
                            'Thiết bị chưa đăng ký vân tay/sinh trắc học trong Cài đặt máy hoặc phần cứng không hỗ trợ.',
                            style: TextStyle(
                              fontSize: 12.5,
                              color: AppTheme.textSecondary,
                            ),
                          ),
                        ),
                      ],
                    ),
                  ),
              ],
            ),
          ),

          const SizedBox(height: 14),

          // 4. Change / Set Password Card
          GlassCard(
            padding: const EdgeInsets.all(18),
            child: Form(
              key: _passwordFormKey,
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  Row(
                    children: [
                      const Icon(Icons.lock_reset_rounded,
                          color: AppTheme.obsidian, size: 20),
                      const SizedBox(width: 8),
                      Expanded(
                        child: Text(
                          authState.hasPassword
                              ? 'Đổi mật khẩu'
                              : 'Thiết lập mật khẩu đăng nhập',
                          style: const TextStyle(
                            fontSize: 15.5,
                            fontWeight: FontWeight.w800,
                            color: AppTheme.obsidian,
                          ),
                        ),
                      ),
                    ],
                  ),
                  const SizedBox(height: 6),
                  Text(
                    authState.hasPassword
                        ? 'Nhập mật khẩu hiện tại để đổi sang mật khẩu mới.'
                        : 'Tài khoản này đăng nhập bằng Google nên chưa có mật khẩu. Bạn có thể tạo mật khẩu riêng tại đây.',
                    style: const TextStyle(
                      fontSize: 12.5,
                      color: AppTheme.textSecondary,
                    ),
                  ),
                  const SizedBox(height: 14),
                  if (authState.hasPassword) ...[
                    TextFormField(
                      controller: _currentPasswordController,
                      obscureText: _obscureCurrent,
                      decoration: InputDecoration(
                        labelText: 'Mật khẩu hiện tại',
                        prefixIcon: const Icon(Icons.lock_outline_rounded),
                        suffixIcon: IconButton(
                          icon: Icon(_obscureCurrent
                              ? Icons.visibility_outlined
                              : Icons.visibility_off_outlined),
                          onPressed: () =>
                              setState(() => _obscureCurrent = !_obscureCurrent),
                        ),
                      ),
                      validator: (v) {
                        if (v == null || v.isEmpty) {
                          return 'Vui lòng nhập mật khẩu hiện tại';
                        }
                        return null;
                      },
                    ),
                    const SizedBox(height: 12),
                  ],
                  TextFormField(
                    controller: _newPasswordController,
                    obscureText: _obscureNew,
                    decoration: InputDecoration(
                      labelText: 'Mật khẩu mới',
                      prefixIcon: const Icon(Icons.vpn_key_outlined),
                      suffixIcon: IconButton(
                        icon: Icon(_obscureNew
                            ? Icons.visibility_outlined
                            : Icons.visibility_off_outlined),
                        onPressed: () =>
                            setState(() => _obscureNew = !_obscureNew),
                      ),
                    ),
                    validator: (v) {
                      if (v == null || v.length < 6) {
                        return 'Mật khẩu mới phải có ít nhất 6 ký tự';
                      }
                      return null;
                    },
                  ),
                  const SizedBox(height: 12),
                  TextFormField(
                    controller: _confirmPasswordController,
                    obscureText: _obscureConfirm,
                    decoration: InputDecoration(
                      labelText: 'Xác nhận mật khẩu mới',
                      prefixIcon: const Icon(Icons.check_circle_outline_rounded),
                      suffixIcon: IconButton(
                        icon: Icon(_obscureConfirm
                            ? Icons.visibility_outlined
                            : Icons.visibility_off_outlined),
                        onPressed: () =>
                            setState(() => _obscureConfirm = !_obscureConfirm),
                      ),
                    ),
                    validator: (v) {
                      if (v != _newPasswordController.text) {
                        return 'Mật khẩu xác nhận không khớp';
                      }
                      return null;
                    },
                  ),
                  const SizedBox(height: 16),
                  SizedBox(
                    height: 46,
                    child: ElevatedButton.icon(
                      onPressed: _isSavingPassword ? null : _savePassword,
                      style: ElevatedButton.styleFrom(
                        backgroundColor: AppTheme.obsidian,
                        foregroundColor: Colors.white,
                      ),
                      icon: _isSavingPassword
                          ? const SizedBox(
                              width: 16,
                              height: 16,
                              child: CircularProgressIndicator(
                                strokeWidth: 2,
                                color: Colors.white,
                              ),
                            )
                          : const Icon(Icons.shield_outlined, size: 18),
                      label: Text(
                        _isSavingPassword
                            ? 'Đang cập nhật...'
                            : (authState.hasPassword
                                ? 'Cập nhật mật khẩu'
                                : 'Tạo mật khẩu đăng nhập'),
                      ),
                    ),
                  ),
                ],
              ),
            ),
          ),
        ],
      ),
    );
  }
}
