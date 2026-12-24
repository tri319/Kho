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
import '../ai_and_automation_hub_sheet.dart';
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
    final canManageAiAutomation = authState.canManageEmailReports;
    final name =
        (user?['name'] ?? user?['fullName'] ?? 'Quản Lý Kho').toString();
    final resolvedAvatar = ApiConstants.resolveImageUrl(
      user?['pictureUrl']?.toString(),
    );

    return Drawer(
      backgroundColor: Colors.transparent,
      elevation: 0,
      child: ClipRRect(
        borderRadius: const BorderRadius.horizontal(
          right: Radius.circular(AppTheme.sheetRadius),
        ),
        child: BackdropFilter(
          filter: ImageFilter.blur(sigmaX: 20, sigmaY: 20),
          child: Container(
            decoration: BoxDecoration(
              gradient: LinearGradient(
                begin: Alignment.topLeft,
                end: Alignment.bottomRight,
                colors: [
                  const Color(0xFFFAF8F4).withValues(alpha: 0.94),
                  const Color(0xFFF0EADF).withValues(alpha: 0.90),
                ],
              ),
              border: Border(
                right: BorderSide(
                  color: Colors.white.withValues(alpha: 0.9),
                  width: 1.2,
                ),
              ),
            ),
            child: SafeArea(
              child: Column(
                children: [
                  // Obsidian Profile Summary Card
                  Padding(
                    padding: const EdgeInsets.fromLTRB(16, 16, 16, 12),
                    child: GlassCard(
                      variant: GlassCardVariant.obsidian,
                      borderRadius: AppTheme.cardRadius,
                      padding: const EdgeInsets.all(16),
                      onTap: () {
                        Navigator.pop(context);
                        Navigator.push(
                          context,
                          MaterialPageRoute(
                            builder: (_) => const ProfileScreen(),
                          ),
                        );
                      },
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Row(
                            children: [
                              Container(
                                padding: const EdgeInsets.all(2),
                                decoration: BoxDecoration(
                                  shape: BoxShape.circle,
                                  border: Border.all(
                                    color: AppTheme.solarGold
                                        .withValues(alpha: 0.6),
                                    width: 1.4,
                                  ),
                                ),
                                child: CircleAvatar(
                                  radius: 21,
                                  backgroundColor: AppTheme.solarGold,
                                  backgroundImage: resolvedAvatar.isNotEmpty
                                      ? NetworkImage(resolvedAvatar)
                                      : null,
                                  child: resolvedAvatar.isEmpty
                                      ? Text(
                                          name.isNotEmpty
                                              ? name
                                                  .substring(0, 1)
                                                  .toUpperCase()
                                              : 'U',
                                          style: const TextStyle(
                                            fontSize: 19,
                                            fontWeight: FontWeight.w800,
                                            color: AppTheme.obsidian,
                                          ),
                                        )
                                      : null,
                                ),
                              ),
                              const Spacer(),
                              GlassStatusPill(
                                label: switch ((user?['role'] ?? 'Employee').toString().toLowerCase()) {
                                  'admin' => 'Admin',
                                  'manager' => 'Quản lý',
                                  'warehousestaff' => 'Thủ kho',
                                  'salesstaff' => 'Bán hàng',
                                  _ => 'Nhân viên',
                                },
                                tone: isAdmin
                                    ? GlassPillTone.gold
                                    : GlassPillTone.frosted,
                                icon: isAdmin
                                    ? Icons.shield_rounded
                                    : Icons.badge_outlined,
                              ),
                            ],
                          ),
                          const SizedBox(height: 12),
                          Text(
                            name,
                            style: const TextStyle(
                              color: AppTheme.textOnDark,
                              fontSize: 16.5,
                              fontWeight: FontWeight.w700,
                            ),
                            maxLines: 1,
                            overflow: TextOverflow.ellipsis,
                          ),
                          const SizedBox(height: 2),
                          Row(
                            children: [
                              Expanded(
                                child: Text(
                                  (user?['email'] ?? '').toString(),
                                  style: const TextStyle(
                                    color: AppTheme.textOnDarkMuted,
                                    fontSize: 12.5,
                                  ),
                                  maxLines: 1,
                                  overflow: TextOverflow.ellipsis,
                                ),
                              ),
                              const Icon(
                                Icons.chevron_right_rounded,
                                color: AppTheme.solarGold,
                                size: 18,
                              ),
                            ],
                          ),
                        ],
                      ),
                    ),
                  ),

                  // Grouped Ergonomic Scrollable Menu
                  Expanded(
                    child: ListView(
                      padding: const EdgeInsets.symmetric(
                        horizontal: 14,
                        vertical: 4,
                      ),
                      children: [
                        _buildSectionHeader('ĐIỀU HƯỚNG CHÍNH'),
                        for (int i = 0; i < navLabels.length; i++)
                          _buildDrawerNavTile(
                            context,
                            navIcons[i],
                            navLabels[i],
                            i,
                          ),
                        const SizedBox(height: 8),
                        const Divider(height: 16),
                        _buildSectionHeader('QUẢN LÝ & HỆ THỐNG'),
                        _buildSecondaryTile(
                          icon: Icons.person_outline_rounded,
                          title: 'Tài khoản cá nhân',
                          onTap: () {
                            Navigator.pop(context);
                            Navigator.push(
                              context,
                              MaterialPageRoute(
                                builder: (_) => const ProfileScreen(),
                              ),
                            );
                          },
                        ),
                        _buildSecondaryTile(
                          icon: Icons.category_rounded,
                          title: 'Quản lý danh mục',
                          onTap: () {
                            Navigator.pop(context);
                            Navigator.push(
                              context,
                              MaterialPageRoute(
                                builder: (_) => const CategoryListScreen(),
                              ),
                            );
                          },
                        ),
                        if (isAdmin)
                          _buildSecondaryTile(
                            icon: Icons.manage_accounts_rounded,
                            title: 'Quản lý nhân viên',
                            badgeTone: true,
                            onTap: () {
                              Navigator.pop(context);
                              Navigator.push(
                                context,
                                MaterialPageRoute(
                                  builder: (_) => const UserManagementScreen(),
                                ),
                              );
                            },
                          ),
                        if (canManageAiAutomation)
                          _buildSecondaryTile(
                            icon: Icons.tune_rounded,
                            title: 'Cấu hình AI & Tự động hóa',
                            badgeTone: true,
                            onTap: () {
                              final navCtx =
                                  Navigator.of(context, rootNavigator: true)
                                      .context;
                              Navigator.pop(context);
                              showAiAndAutomationHubSheet(
                                context: navCtx,
                                initialTabIndex: 0,
                              );
                            },
                          ),
                      ],
                    ),
                  ),

                  const Divider(height: 1),

                  // Utility & Session Footer
                  Padding(
                    padding: const EdgeInsets.fromLTRB(14, 8, 14, 4),
                    child: Material(
                      color: Colors.transparent,
                      borderRadius: BorderRadius.circular(14),
                      child: ListTile(
                        dense: true,
                        shape: RoundedRectangleBorder(
                          borderRadius: BorderRadius.circular(14),
                        ),
                        leading: Container(
                          width: 34,
                          height: 34,
                          decoration: BoxDecoration(
                            gradient: AppTheme.primaryGradient,
                            borderRadius: BorderRadius.circular(10),
                          ),
                          child: const Icon(
                            Icons.auto_awesome_rounded,
                            color: AppTheme.solarGold,
                            size: 17,
                          ),
                        ),
                        title: const Text(
                          'Trợ lý AI & Quản lý API',
                          style: TextStyle(
                            fontWeight: FontWeight.w700,
                            fontSize: 13,
                            color: AppTheme.textPrimary,
                          ),
                        ),
                        trailing: const Icon(
                          Icons.chevron_right_rounded,
                          size: 18,
                          color: AppTheme.textTertiary,
                        ),
                        onTap: () {
                          Navigator.pop(context);
                          Navigator.push(
                            context,
                            MaterialPageRoute(
                              builder: (_) => const AiChatScreen(),
                            ),
                          );
                        },
                      ),
                    ),
                  ),
                  Padding(
                    padding: const EdgeInsets.fromLTRB(14, 0, 14, 4),
                    child: Material(
                      color: Colors.transparent,
                      borderRadius: BorderRadius.circular(14),
                      child: ListTile(
                        dense: true,
                        shape: RoundedRectangleBorder(
                          borderRadius: BorderRadius.circular(14),
                        ),
                        leading: Container(
                          width: 34,
                          height: 34,
                          decoration: BoxDecoration(
                            color: Colors.white.withValues(alpha: 0.9),
                            borderRadius: BorderRadius.circular(10),
                            border: Border.all(color: AppTheme.border),
                          ),
                          child: const Icon(
                            Icons.settings_ethernet_rounded,
                            color: AppTheme.obsidian,
                            size: 17,
                          ),
                        ),
                        title: const Text(
                          'Kết nối máy chủ (USB / Wi-Fi)',
                          style: TextStyle(
                            fontWeight: FontWeight.w600,
                            fontSize: 13,
                            color: AppTheme.textPrimary,
                          ),
                        ),
                        onTap: () {
                          Navigator.pop(context);
                          ServerConnectionDialog.show(
                            context,
                            onConnected: onServerConnected,
                          );
                        },
                      ),
                    ),
                  ),
                  Padding(
                    padding: const EdgeInsets.fromLTRB(14, 0, 14, 12),
                    child: Material(
                      color: Colors.transparent,
                      borderRadius: BorderRadius.circular(14),
                      child: ListTile(
                        dense: true,
                        shape: RoundedRectangleBorder(
                          borderRadius: BorderRadius.circular(14),
                        ),
                        leading: Container(
                          width: 34,
                          height: 34,
                          decoration: BoxDecoration(
                            color: AppTheme.errorLight,
                            borderRadius: BorderRadius.circular(10),
                          ),
                          child: const Icon(
                            Icons.logout_rounded,
                            color: AppTheme.error,
                            size: 17,
                          ),
                        ),
                        title: const Text(
                          'Đăng xuất tài khoản',
                          style: TextStyle(
                            fontWeight: FontWeight.w700,
                            fontSize: 13.5,
                            color: AppTheme.error,
                          ),
                        ),
                        onTap: () {
                          final hasBiometric =
                              ref.read(authProvider).isBiometricEnabled;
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
                                TextButton(
                                  onPressed: () => Navigator.pop(ctx),
                                  child: const Text('Hủy'),
                                ),
                                if (hasBiometric)
                                  TextButton(
                                    onPressed: () {
                                      Navigator.pop(ctx);
                                      ref.read(authProvider.notifier).logout(
                                            forgetBiometric: true,
                                          );
                                    },
                                    child: const Text(
                                      'Xóa cả vân tay',
                                      style: TextStyle(color: AppTheme.error),
                                    ),
                                  ),
                                ElevatedButton(
                                  style: ElevatedButton.styleFrom(
                                    backgroundColor: AppTheme.error,
                                    foregroundColor: Colors.white,
                                  ),
                                  onPressed: () {
                                    Navigator.pop(ctx);
                                    ref.read(authProvider.notifier).logout();
                                  },
                                  child: Text(
                                    hasBiometric
                                        ? 'Đăng xuất (Giữ vân tay)'
                                        : 'Đăng xuất',
                                  ),
                                ),
                              ],
                            ),
                          );
                        },
                      ),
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

  Widget _buildSectionHeader(String label) {
    return Padding(
      padding: const EdgeInsets.fromLTRB(10, 6, 10, 6),
      child: Text(
        label,
        style: const TextStyle(
          fontSize: 10,
          fontWeight: FontWeight.w700,
          letterSpacing: 0.9,
          color: AppTheme.textTertiary,
        ),
      ),
    );
  }

  Widget _buildSecondaryTile({
    required IconData icon,
    required String title,
    required VoidCallback onTap,
    bool badgeTone = false,
  }) {
    return Padding(
      padding: const EdgeInsets.only(bottom: 4),
      child: Material(
        color: Colors.transparent,
        borderRadius: BorderRadius.circular(14),
        child: ListTile(
          dense: true,
          shape: RoundedRectangleBorder(
            borderRadius: BorderRadius.circular(14),
          ),
          leading: badgeTone
              ? Container(
                  width: 32,
                  height: 32,
                  decoration: const BoxDecoration(
                    color: AppTheme.solarGoldSoft,
                    shape: BoxShape.circle,
                  ),
                  child: Icon(icon, color: AppTheme.obsidian, size: 17),
                )
              : Icon(icon, size: 20, color: AppTheme.textSecondary),
          title: Text(
            title,
            style: TextStyle(
              fontSize: 14,
              fontWeight: badgeTone ? FontWeight.w700 : FontWeight.w600,
              color: AppTheme.textPrimary,
            ),
          ),
          onTap: onTap,
        ),
      ),
    );
  }

  Widget _buildDrawerNavTile(
    BuildContext context,
    IconData icon,
    String title,
    int index,
  ) {
    final isSelected = selectedIndex == index;
    return Padding(
      padding: const EdgeInsets.only(bottom: 4),
      child: AnimatedContainer(
        duration: const Duration(milliseconds: 180),
        curve: Curves.easeOutCubic,
        decoration: BoxDecoration(
          color: isSelected ? AppTheme.obsidian : Colors.transparent,
          borderRadius: BorderRadius.circular(14),
          boxShadow: isSelected
              ? [
                  BoxShadow(
                    color: AppTheme.obsidian.withValues(alpha: 0.16),
                    blurRadius: 10,
                    offset: const Offset(0, 3),
                  ),
                ]
              : null,
        ),
        child: Material(
          color: Colors.transparent,
          borderRadius: BorderRadius.circular(14),
          child: ListTile(
            dense: true,
            shape: RoundedRectangleBorder(
              borderRadius: BorderRadius.circular(14),
            ),
            leading: Icon(
              icon,
              size: 20,
              color: isSelected ? AppTheme.solarGold : AppTheme.textSecondary,
            ),
            title: Text(
              title,
              style: TextStyle(
                fontSize: 14,
                fontWeight: isSelected ? FontWeight.w700 : FontWeight.w600,
                color: isSelected ? AppTheme.textOnDark : AppTheme.textPrimary,
              ),
            ),
            trailing: isSelected
                ? Container(
                    width: 6,
                    height: 6,
                    decoration: const BoxDecoration(
                      color: AppTheme.solarGold,
                      shape: BoxShape.circle,
                    ),
                  )
                : null,
            onTap: () {
              onSelectTab(index);
              Navigator.pop(context);
            },
          ),
        ),
      ),
    );
  }
}
