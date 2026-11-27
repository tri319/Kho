import 'dart:ui';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import '../../../features/auth/providers/auth_provider.dart';
import '../../../features/auth/screens/profile_screen.dart';
import '../../../features/auth/screens/user_management_screen.dart';
import '../../../features/chat/screens/ai_chat_screen.dart';
import '../../../features/products/screens/category_list_screen.dart';
import '../../constants/api_constants.dart';
import '../../theme/app_theme.dart';
import '../glass_widgets.dart';
import '../server_connection_dialog.dart';

class GlassNavDrawer extends ConsumerWidget {
  final int selectedIndex;
  final List<String> navLabels;
  final List<IconData> navIcons;
  final ValueChanged<int> onSelectTab;
  final VoidCallback onServerConnected;

  const GlassNavDrawer({
    super.key,
    required this.selectedIndex,
    required this.navLabels,
    required this.navIcons,
    required this.onSelectTab,
    required this.onServerConnected,
  });

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final authState = ref.watch(authProvider);
    final user = authState.user;
    final isAdmin = authState.isAdmin;
    final name = (user?['name'] ?? user?['fullName'] ?? 'Quản Lý Kho').toString();
    final resolvedAvatar = ApiConstants.resolveImageUrl(user?['pictureUrl']?.toString());

    return Drawer(
      backgroundColor: Colors.transparent,
      elevation: 0,
      child: ClipRRect(
        borderRadius: const BorderRadius.horizontal(right: Radius.circular(28)),
        child: BackdropFilter(
          filter: ImageFilter.blur(sigmaX: 22, sigmaY: 22),
          child: Container(
            decoration: BoxDecoration(
              gradient: LinearGradient(
                begin: Alignment.topLeft,
                end: Alignment.bottomRight,
                colors: [
                  const Color(0xFFFAF6F0).withValues(alpha: 0.90),
                  const Color(0xFFEAE0D2).withValues(alpha: 0.84),
                ],
              ),
              border: Border(
                right: BorderSide(color: Colors.white.withValues(alpha: 0.85), width: 1.2),
              ),
            ),
            child: SafeArea(
              child: Column(
                children: [
                  Padding(
                    padding: const EdgeInsets.fromLTRB(14, 14, 14, 10),
                    child: GlassCard(
                      variant: GlassCardVariant.obsidian,
                      padding: const EdgeInsets.all(18),
                      onTap: () {
                        Navigator.pop(context);
                        Navigator.push(context, MaterialPageRoute(builder: (_) => const ProfileScreen()));
                      },
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Row(
                            children: [
                              CircleAvatar(
                                radius: 23,
                                backgroundColor: AppTheme.solarGold,
                                backgroundImage: resolvedAvatar.isNotEmpty ? NetworkImage(resolvedAvatar) : null,
                                child: resolvedAvatar.isEmpty
                                    ? Text(
                                        name.isNotEmpty ? name.substring(0, 1).toUpperCase() : 'U',
                                        style: const TextStyle(
                                          fontSize: 20,
                                          fontWeight: FontWeight.w800,
                                          color: AppTheme.obsidian,
                                        ),
                                      )
                                    : null,
                              ),
                              const Spacer(),
                              GlassStatusPill(
                                label: isAdmin ? 'Admin' : 'Nhân viên',
                                tone: isAdmin ? GlassPillTone.gold : GlassPillTone.frosted,
                                icon: isAdmin ? Icons.shield_rounded : Icons.badge_outlined,
                              ),
                            ],
                          ),
                          const SizedBox(height: 14),
                          Text(
                            name,
                            style: const TextStyle(color: AppTheme.textOnDark, fontSize: 17, fontWeight: FontWeight.w700),
                            maxLines: 1,
                            overflow: TextOverflow.ellipsis,
                          ),
                          const SizedBox(height: 2),
                          Row(
                            children: [
                              Expanded(
                                child: Text(
                                  (user?['email'] ?? '').toString(),
                                  style: const TextStyle(color: AppTheme.textOnDarkMuted, fontSize: 12.5),
                                  maxLines: 1,
                                  overflow: TextOverflow.ellipsis,
                                ),
                              ),
                              const Icon(Icons.chevron_right_rounded, color: AppTheme.solarGold, size: 18),
                            ],
                          ),
                        ],
                      ),
                    ),
                  ),
                  Expanded(
                    child: ListView(
                      padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 6),
                      children: [
                        for (int i = 0; i < navLabels.length; i++) _buildDrawerNavTile(context, navIcons[i], navLabels[i], i),
                        ListTile(
                          dense: true,
                          shape: const StadiumBorder(),
                          leading: const Icon(Icons.person_outline_rounded, size: 20, color: AppTheme.textSecondary),
                          title: const Text('Tài khoản cá nhân', style: TextStyle(fontSize: 14, fontWeight: FontWeight.w600, color: AppTheme.textPrimary)),
                          onTap: () {
                            Navigator.pop(context);
                            Navigator.push(context, MaterialPageRoute(builder: (_) => const ProfileScreen()));
                          },
                        ),
                        ListTile(
                          dense: true,
                          shape: const StadiumBorder(),
                          leading: const Icon(Icons.category_rounded, size: 20, color: AppTheme.textSecondary),
                          title: const Text('Quản lý danh mục', style: TextStyle(fontSize: 14, fontWeight: FontWeight.w600, color: AppTheme.textPrimary)),
                          onTap: () {
                            Navigator.pop(context);
                            Navigator.push(context, MaterialPageRoute(builder: (_) => const CategoryListScreen()));
                          },
                        ),
                        if (isAdmin) ...[
                          const Padding(padding: EdgeInsets.symmetric(vertical: 8), child: Divider()),
                          ListTile(
                            dense: true,
                            shape: const StadiumBorder(),
                            leading: Container(
                              width: 32,
                              height: 32,
                              decoration: const BoxDecoration(color: AppTheme.solarGoldSoft, shape: BoxShape.circle),
                              child: const Icon(Icons.manage_accounts_rounded, color: AppTheme.obsidian, size: 18),
                            ),
                            title: const Text('Quản lý nhân viên', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 14, color: AppTheme.textPrimary)),
                            onTap: () {
                              Navigator.pop(context);
                              Navigator.push(context, MaterialPageRoute(builder: (_) => const UserManagementScreen()));
                            },
                          ),
                        ],
                      ],
                    ),
                  ),
                  const Divider(height: 1),
                  Padding(
                    padding: const EdgeInsets.fromLTRB(14, 8, 14, 0),
                    child: ListTile(
                      dense: true,
                      shape: const StadiumBorder(),
                      leading: Container(
                        width: 32,
                        height: 32,
                        decoration: const BoxDecoration(color: AppTheme.obsidian, shape: BoxShape.circle),
                        child: const Icon(Icons.auto_awesome_rounded, color: AppTheme.solarGold, size: 17),
                      ),
                      title: const Text('Trợ lý AI & Quản lý API', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 13, color: AppTheme.textPrimary)),
                      onTap: () {
                        Navigator.pop(context);
                        Navigator.push(context, MaterialPageRoute(builder: (_) => const AiChatScreen()));
                      },
                    ),
                  ),
                  Padding(
                    padding: const EdgeInsets.fromLTRB(14, 4, 14, 4),
                    child: ListTile(
                      dense: true,
                      shape: const StadiumBorder(),
                      leading: Container(
                        width: 32,
                        height: 32,
                        decoration: BoxDecoration(color: Colors.white.withValues(alpha: 0.8), shape: BoxShape.circle),
                        child: const Icon(Icons.settings_ethernet_rounded, color: AppTheme.obsidian, size: 17),
                      ),
                      title: const Text('Kết nối máy chủ (USB / Wi-Fi)', style: TextStyle(fontWeight: FontWeight.w600, fontSize: 13, color: AppTheme.textPrimary)),
                      onTap: () {
                        Navigator.pop(context);
                        ServerConnectionDialog.show(context, onConnected: onServerConnected);
                      },
                    ),
                  ),
                  Padding(
                    padding: const EdgeInsets.fromLTRB(14, 0, 14, 12),
                    child: ListTile(
                      dense: true,
                      shape: const StadiumBorder(),
                      leading: Container(
                        width: 32,
                        height: 32,
                        decoration: const BoxDecoration(color: AppTheme.errorLight, shape: BoxShape.circle),
                        child: const Icon(Icons.logout_rounded, color: AppTheme.error, size: 17),
                      ),
                      title: const Text('Đăng xuất tài khoản', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 13.5, color: AppTheme.error)),
                      onTap: () {
                        final hasBiometric = ref.read(authProvider).isBiometricEnabled;
                        showDialog(
                          context: context,
                          builder: (ctx) => AlertDialog(
                            title: const Text('Xác nhận đăng xuất'),
                            content: Text(
                              hasBiometric
                                  ? 'Bạn muốn giữ tài khoản trên thiết bị để mở khóa nhanh bằng vân tay lần sau, hay xóa hoàn toàn khỏi máy?'
                                  : 'Bạn có chắc chắn muốn đăng xuất khỏi tài khoản không?',
                            ),
                            actions: [
                              TextButton(onPressed: () => Navigator.pop(ctx), child: const Text('Hủy')),
                              if (hasBiometric)
                                TextButton(
                                  onPressed: () {
                                    Navigator.pop(ctx);
                                    ref.read(authProvider.notifier).logout(forgetBiometric: true);
                                  },
                                  child: const Text('Xóa cả vân tay', style: TextStyle(color: AppTheme.error)),
                                ),
                              ElevatedButton(
                                style: ElevatedButton.styleFrom(backgroundColor: AppTheme.error, foregroundColor: Colors.white),
                                onPressed: () {
                                  Navigator.pop(ctx);
                                  ref.read(authProvider.notifier).logout();
                                },
                                child: Text(hasBiometric ? 'Đăng xuất (Giữ vân tay)' : 'Đăng xuất'),
                              ),
                            ],
                          ),
                        );
                      },
                    ),
                  ),
                ],
              ),
            ),
          ),
        ),
      ),
    );
  }

  Widget _buildDrawerNavTile(BuildContext context, IconData icon, String title, int index) {
    final isSelected = selectedIndex == index;
    return Padding(
      padding: const EdgeInsets.only(bottom: 4),
      child: Material(
        color: isSelected ? AppTheme.obsidian : Colors.transparent,
        shape: const StadiumBorder(),
        child: ListTile(
          dense: true,
          shape: const StadiumBorder(),
          leading: Icon(icon, size: 20, color: isSelected ? AppTheme.solarGold : AppTheme.textSecondary),
          title: Text(
            title,
            style: TextStyle(
              fontSize: 14,
              fontWeight: isSelected ? FontWeight.w700 : FontWeight.w600,
              color: isSelected ? AppTheme.textOnDark : AppTheme.textPrimary,
            ),
          ),
          onTap: () {
            onSelectTab(index);
            Navigator.pop(context);
          },
        ),
      ),
    );
  }
}
