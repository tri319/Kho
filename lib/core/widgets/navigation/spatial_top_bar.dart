import 'package:flutter/material.dart';
import '../../constants/api_constants.dart';
import '../../theme/app_theme.dart';
import '../glass_widgets.dart';

class SpatialTopBar extends StatelessWidget {
  final List<Widget> topActions;
  final Map<String, dynamic>? user;
  final VoidCallback onOpenDrawer;
  final VoidCallback onOpenAiChat;
  final VoidCallback onOpenServerDialog;

  const SpatialTopBar({
    super.key,
    required this.topActions,
    required this.user,
    required this.onOpenDrawer,
    required this.onOpenAiChat,
    required this.onOpenServerDialog,
  });

  @override
  Widget build(BuildContext context) {
    final userName = (user?['name'] ?? user?['fullName'] ?? 'A').toString();
    final initial = userName.isNotEmpty ? userName.substring(0, 1).toUpperCase() : 'A';
    final resolvedAvatar = ApiConstants.resolveImageUrl(user?['pictureUrl']?.toString());
    final compactServerButton = topActions.length > 1;

    return Padding(
      padding: const EdgeInsets.fromLTRB(14, 8, 14, 6),
      child: Row(
        children: [
          GestureDetector(
            onTap: onOpenDrawer,
            child: Container(
              height: 34,
              padding: const EdgeInsets.symmetric(horizontal: 11),
              decoration: BoxDecoration(
                color: Colors.white.withValues(alpha: 0.78),
                borderRadius: BorderRadius.circular(999),
                border: Border.all(color: Colors.white.withValues(alpha: 0.92), width: 1.1),
                boxShadow: [
                  BoxShadow(
                    color: const Color(0xFF2A2015).withValues(alpha: 0.06),
                    blurRadius: 10,
                    offset: const Offset(0, 3),
                  ),
                ],
              ),
              child: Row(
                mainAxisSize: MainAxisSize.min,
                children: [
                  const Icon(Icons.menu_rounded, size: 17, color: AppTheme.obsidian),
                  const SizedBox(width: 6),
                  const Text(
                    'KhoXR',
                    style: TextStyle(
                      fontSize: 13,
                      fontWeight: FontWeight.w800,
                      color: AppTheme.obsidian,
                      letterSpacing: -0.3,
                    ),
                  ),
                  const SizedBox(width: 5),
                  Container(
                    width: 6,
                    height: 6,
                    decoration: const BoxDecoration(
                      color: AppTheme.solarGold,
                      shape: BoxShape.circle,
                    ),
                  ),
                ],
              ),
            ),
          ),
          const SizedBox(width: 8),
          Expanded(
            child: Align(
              alignment: Alignment.centerRight,
              child: FittedBox(
                fit: BoxFit.scaleDown,
                alignment: Alignment.centerRight,
                child: Row(
                  mainAxisSize: MainAxisSize.min,
                  children: [
                    ...topActions,
                    const SizedBox(width: 5),
                    GlassCircleButton(
                      size: 34,
                      icon: Icons.auto_awesome_rounded,
                      tooltip: 'Trợ lý AI dữ liệu kho',
                      onTap: onOpenAiChat,
                    ),
                    const SizedBox(width: 5),
                    if (compactServerButton)
                      GlassCircleButton(
                        size: 34,
                        icon: Icons.settings_outlined,
                        tooltip: 'Cài đặt kết nối máy chủ',
                        onTap: onOpenServerDialog,
                      )
                    else
                      GestureDetector(
                        onTap: onOpenServerDialog,
                        child: Container(
                          height: 34,
                          padding: const EdgeInsets.symmetric(horizontal: 10),
                          decoration: BoxDecoration(
                            color: Colors.white.withValues(alpha: 0.76),
                            borderRadius: BorderRadius.circular(999),
                            border: Border.all(color: Colors.white.withValues(alpha: 0.92)),
                          ),
                          child: const Row(
                            mainAxisSize: MainAxisSize.min,
                            children: [
                              Icon(Icons.settings_outlined, size: 14.5, color: AppTheme.obsidian),
                              SizedBox(width: 4),
                              Text(
                                'Máy chủ',
                                style: TextStyle(
                                  fontSize: 11.5,
                                  fontWeight: FontWeight.w700,
                                  color: AppTheme.obsidian,
                                ),
                              ),
                            ],
                          ),
                        ),
                      ),
                    const SizedBox(width: 5),
                    GestureDetector(
                      onTap: onOpenDrawer,
                      child: Container(
                        width: 34,
                        height: 34,
                        decoration: BoxDecoration(
                          color: Colors.white.withValues(alpha: 0.85),
                          shape: BoxShape.circle,
                          border: Border.all(color: Colors.white, width: 1.2),
                          boxShadow: [
                            BoxShadow(
                              color: const Color(0xFF2A2015).withValues(alpha: 0.08),
                              blurRadius: 8,
                              offset: const Offset(0, 2),
                            ),
                          ],
                        ),
                        child: ClipOval(
                          child: resolvedAvatar.isNotEmpty
                              ? Image.network(
                                  resolvedAvatar,
                                  width: 34,
                                  height: 34,
                                  fit: BoxFit.cover,
                                  errorBuilder: (_, _, _) => Center(
                                    child: Text(
                                      initial,
                                      style: const TextStyle(
                                        fontSize: 13,
                                        fontWeight: FontWeight.w800,
                                        color: AppTheme.obsidian,
                                      ),
                                    ),
                                  ),
                                )
                              : Center(
                                  child: Text(
                                    initial,
                                    style: const TextStyle(
                                      fontSize: 13,
                                      fontWeight: FontWeight.w800,
                                      color: AppTheme.obsidian,
                                    ),
                                  ),
                                ),
                        ),
                      ),
                    ),
                  ],
                ),
              ),
            ),
          ),
        ],
      ),
    );
  }
}
