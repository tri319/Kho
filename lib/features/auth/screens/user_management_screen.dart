import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/ai_copilot_sheet.dart';
import '../../../core/widgets/common_error_widget.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../../../data/models/copilot_model.dart';
import '../../../data/models/user_model.dart';
import '../providers/auth_provider.dart';
import '../providers/user_management_provider.dart';

class UserManagementScreen extends ConsumerWidget {
  const UserManagementScreen({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final usersAsync = ref.watch(userManagementProvider);
    final currentUserId = ref.watch(authProvider).user?['id'];

    return GlassSubPageScaffold(
      title: 'Quản lý nhân viên',
      subtitle: 'Phân quyền Quản trị viên (Admin) & Nhân viên kho',
      actions: [
        GlassCircleButton(
          size: 38,
          isDark: true,
          icon: Icons.security_rounded,
          iconColor: AppTheme.solarGold,
          tooltip: '🛡️ AI Rà soát An ninh & Nhật ký',
          onTap: () => showAiCopilotSheet(
            context: context,
            module: 'security_audit',
            title: '🛡️ AI Rà soát An ninh & Nhật ký',
            filterSummary: 'Giám sát AuditLogs & Phân quyền Admin',
            chips: const [
              CopilotChipOption(
                taskType: 'anomaly_scan',
                label: '🛡️ Quét bất thường & Thất thoát',
              ),
              CopilotChipOption(
                taskType: 'rbac_review',
                label: '🔐 Rà soát phân quyền',
              ),
              CopilotChipOption(
                taskType: 'audit_summary',
                label: '📋 Tóm tắt theo nhân sự',
              ),
            ],
          ),
        ),
        const SizedBox(width: 6),
        GlassCircleButton(
          size: 38,
          icon: Icons.refresh_rounded,
          tooltip: 'Làm mới',
          onTap: () => ref.read(userManagementProvider.notifier).refresh(),
        ),
      ],
      body: usersAsync.when(
        loading: () => const Center(child: CircularProgressIndicator()),
        error: (err, _) => CommonErrorWidget(
          error: err,
          onRetry: () => ref.read(userManagementProvider.notifier).refresh(),
        ),
        data: (users) {
          if (users.isEmpty) {
            return const Center(child: Text('Không có người dùng nào.'));
          }

          final activeAdminCount = users.where((u) => u.isAdmin && u.isActive).length;

          return RefreshIndicator(
            color: AppTheme.obsidian,
            backgroundColor: AppTheme.warmSurface,
            onRefresh: () => ref.read(userManagementProvider.notifier).refresh(),
            child: ListView.separated(
              padding: const EdgeInsets.fromLTRB(14, 8, 14, 28),
              itemCount: users.length,
              separatorBuilder: (_, _) => const SizedBox(height: 10),
              itemBuilder: (context, index) {
                final user = users[index];
                final isSelf = user.id == currentUserId;
                final isAdmin = user.isAdmin;
                final isLastActiveAdmin = isAdmin && user.isActive && activeAdminCount <= 1;

                return GlassCard(
                  padding: const EdgeInsets.all(15),
                  child: Row(
                    children: [
                      if (user.pictureUrl != null && user.pictureUrl!.isNotEmpty)
                        CircleAvatar(
                          radius: 23,
                          backgroundImage: NetworkImage(user.pictureUrl!),
                        )
                      else
                        Container(
                          width: 46,
                          height: 46,
                          decoration: BoxDecoration(
                            color: isAdmin ? AppTheme.solarGold : AppTheme.obsidian,
                            shape: BoxShape.circle,
                          ),
                          child: Center(
                            child: Text(
                              user.name.isNotEmpty
                                  ? user.name.substring(0, 1).toUpperCase()
                                  : 'U',
                              style: TextStyle(
                                fontSize: 18,
                                fontWeight: FontWeight.w800,
                                color: isAdmin ? AppTheme.obsidian : AppTheme.textOnDark,
                              ),
                            ),
                          ),
                        ),
                      const SizedBox(width: 12),
                      Expanded(
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Row(
                              children: [
                                Flexible(
                                  child: Text(
                                    user.name,
                                    style: const TextStyle(
                                      fontSize: 15,
                                      fontWeight: FontWeight.w700,
                                      color: AppTheme.textPrimary,
                                    ),
                                    maxLines: 1,
                                    overflow: TextOverflow.ellipsis,
                                  ),
                                ),
                                const SizedBox(width: 8),
                                GlassStatusPill(
                                  label: isAdmin ? 'Admin' : 'Nhân viên',
                                  tone: isAdmin ? GlassPillTone.gold : GlassPillTone.obsidian,
                                ),
                              ],
                            ),
                            const SizedBox(height: 3),
                            Text(
                              user.email,
                              style: const TextStyle(
                                fontSize: 12.5,
                                color: AppTheme.textSecondary,
                              ),
                              maxLines: 1,
                              overflow: TextOverflow.ellipsis,
                            ),
                            if (isSelf)
                              const Padding(
                                padding: EdgeInsets.only(top: 4),
                                child: Text(
                                  '(Tài khoản của bạn)',
                                  style: TextStyle(
                                    fontSize: 11,
                                    color: AppTheme.success,
                                    fontWeight: FontWeight.w700,
                                  ),
                                ),
                              )
                            else if (isLastActiveAdmin)
                              const Padding(
                                padding: EdgeInsets.only(top: 4),
                                child: Text(
                                  'Quản trị viên hoạt động cuối cùng',
                                  style: TextStyle(
                                    fontSize: 11,
                                    color: AppTheme.warning,
                                    fontWeight: FontWeight.w700,
                                  ),
                                ),
                              ),
                          ],
                        ),
                      ),
                      if (!isLastActiveAdmin && !isSelf)
                        PopupMenuButton<String>(
                          tooltip: 'Tùy chọn',
                          icon: const Icon(Icons.more_vert_rounded, color: AppTheme.obsidian),
                          onSelected: (value) async {
                            if (value == 'toggle_role') {
                              final newRole = isAdmin ? 'Employee' : 'Admin';
                              final success = await ref
                                  .read(userManagementProvider.notifier)
                                  .updateUserRole(user.id, newRole);

                              if (context.mounted) {
                                ScaffoldMessenger.of(context).showSnackBar(
                                  SnackBar(
                                    content: Text(
                                      success
                                          ? 'Đã đổi quyền thành $newRole'
                                          : 'Không thể đổi quyền',
                                    ),
                                  ),
                                );
                              }
                            } else if (value == 'delete') {
                              _showDeleteDialog(context, ref, user);
                            }
                          },
                          itemBuilder: (_) => [
                            PopupMenuItem(
                              value: 'toggle_role',
                              child: Row(
                                children: [
                                  Icon(
                                    isAdmin ? Icons.person_outline : Icons.shield_outlined,
                                    size: 19,
                                  ),
                                  const SizedBox(width: 8),
                                  Text(
                                    isAdmin ? 'Chuyển thành Nhân viên' : 'Nâng cấp làm Admin',
                                  ),
                                ],
                              ),
                            ),
                            const PopupMenuItem(
                              value: 'delete',
                              child: Row(
                                children: [
                                  Icon(Icons.delete_outline, color: AppTheme.error, size: 19),
                                  SizedBox(width: 8),
                                  Text(
                                    'Xóa tài khoản',
                                    style: TextStyle(color: AppTheme.error),
                                  ),
                                ],
                              ),
                            ),
                          ],
                        ),
                    ],
                  ),
                );
              },
            ),
          );
        },
      ),
    );
  }

  void _showDeleteDialog(BuildContext context, WidgetRef ref, UserModel user) {
    showDialog(
      context: context,
      builder: (ctx) => AlertDialog(
        title: const Text('Xác nhận xóa tài khoản'),
        content: Text(
          'Bạn có chắc chắn muốn xóa tài khoản "${user.email}" khỏi hệ thống không?',
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(ctx),
            child: const Text('Hủy'),
          ),
          ElevatedButton(
            style: ElevatedButton.styleFrom(
              backgroundColor: AppTheme.error,
              foregroundColor: Colors.white,
            ),
            onPressed: () async {
              Navigator.pop(ctx);
              final success =
                  await ref.read(userManagementProvider.notifier).deleteUser(user.id);

              if (context.mounted) {
                ScaffoldMessenger.of(context).showSnackBar(
                  SnackBar(
                    content: Text(
                      success ? 'Đã xóa người dùng thành công' : 'Xóa người dùng thất bại',
                    ),
                  ),
                );
              }
            },
            child: const Text('Xóa'),
          ),
        ],
      ),
    );
  }
}
