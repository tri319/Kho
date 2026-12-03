import 'dart:ui';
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
    final initial =
        userName.isNotEmpty ? userName.substring(0, 1).toUpperCase() : 'A';
    final resolvedAvatar = ApiConstants.resolveImageUrl(
      user?['pictureUrl']?.toString(),
    );
    final compactServerButton = topActions.length > 1;

    return ClipRect(
      child: BackdropFilter(
        filter: ImageFilter.blur(sigmaX: 16, sigmaY: 16),
        child: Container(
          padding: const EdgeInsets.fromLTRB(16, 8, 16, 8),
          decoration: BoxDecoration(
            color: const Color(0xFFF7F4EE).withValues(alpha: 0.86),
            border: const Border(
              bottom: BorderSide(color: AppTheme.warmDivider, width: 1),
            ),
          ),
          child: Row(
            children: [
              Material(
                color: Colors.transparent,
                borderRadius: BorderRadius.circular(999),
                child: InkWell(
                  borderRadius: BorderRadius.circular(999),
                  onTap: onOpenDrawer,
                  child: Ink(
                    height: 36,
                    padding: const EdgeInsets.symmetric(horizontal: 12),
                    decoration: BoxDecoration(
                      color: Colors.white.withValues(alpha: 0.92),
                      borderRadius: BorderRadius.circular(999),
                      border: Border.all(
                        color: Colors.white,
                        width: 1,
                      ),
                      boxShadow: [
                        BoxShadow(
                          color: const Color(0xFF1C1917).withValues(alpha: 0.05),
                          blurRadius: 8,
                          offset: const Offset(0, 2),
                        ),
                      ],
                    ),
                    child: Row(
                      mainAxisSize: MainAxisSize.min,
                      children: [
                        const Icon(
                          Icons.menu_rounded,
                          size: 17,
                          color: AppTheme.obsidian,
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
                        const SizedBox(width: 6),
                        Container(
                          width: 7,
                          height: 7,
                          decoration: const BoxDecoration(
                            color: AppTheme.amberAccent,
                            shape: BoxShape.circle,
                          ),
                        ),
                      ],
                    ),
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
                        const SizedBox(width: 6),
                        GlassCircleButton(
                          size: 36,
                          icon: Icons.auto_awesome_rounded,
                          iconColor: AppTheme.amberAccent,
                          tooltip: 'Trợ lý AI dữ liệu kho',
                          onTap: onOpenAiChat,
                        ),
                        const SizedBox(width: 6),
                        if (compactServerButton)
                          GlassCircleButton(
                            size: 36,
                            icon: Icons.settings_outlined,
                            tooltip: 'Cài đặt kết nối máy chủ',
                            onTap: onOpenServerDialog,
                          )
                        else
                          Material(
                            color: Colors.transparent,
                            borderRadius: BorderRadius.circular(999),
                            child: InkWell(
                              borderRadius: BorderRadius.circular(999),
                              onTap: onOpenServerDialog,
                              child: Ink(
                                height: 36,
                                padding: const EdgeInsets.symmetric(
                                  horizontal: 11,
                                ),
                                decoration: BoxDecoration(
                                  color: Colors.white.withValues(alpha: 0.92),
                                  borderRadius: BorderRadius.circular(999),
                                  border: Border.all(color: Colors.white),
                                  boxShadow: [
                                    BoxShadow(
                                      color: const Color(0xFF1C1917)
                                          .withValues(alpha: 0.05),
                                      blurRadius: 8,
                                      offset: const Offset(0, 2),
                                    ),
                                  ],
                                ),
                                child: const Row(
                                  mainAxisSize: MainAxisSize.min,
                                  children: [
                                    Icon(
                                      Icons.settings_outlined,
                                      size: 15,
                                      color: AppTheme.obsidian,
                                    ),
                                    SizedBox(width: 5),
                                    Text(
                                      'Máy chủ',
                                      style: TextStyle(
                                        fontSize: 12,
                                        fontWeight: FontWeight.w700,
                                        color: AppTheme.obsidian,
                                      ),
                                    ),
                                  ],
                                ),
                              ),
                            ),
                          ),
                        const SizedBox(width: 6),
                        GestureDetector(
                          onTap: onOpenDrawer,
                          child: Container(
                            width: 36,
                            height: 36,
                            decoration: BoxDecoration(
                              color: Colors.white.withValues(alpha: 0.94),
                              shape: BoxShape.circle,
                              border: Border.all(
                                color: AppTheme.amberAccent.withValues(alpha: 0.4),
                                width: 1.4,
                              ),
                              boxShadow: [
                                BoxShadow(
                                  color: const Color(0xFF1C1917)
                                      .withValues(alpha: 0.07),
                                  blurRadius: 8,
                                  offset: const Offset(0, 2),
                                ),
                              ],
                            ),
                            child: ClipOval(
                              child: resolvedAvatar.isNotEmpty
                                  ? Image.network(
                                      resolvedAvatar,
                                      width: 36,
                                      height: 36,
                                      fit: BoxFit.cover,
                                      errorBuilder: (_, _, _) => Center(
                                        child: Text(
                                          initial,
                                          style: const TextStyle(
                                            fontSize: 13.5,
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
                                          fontSize: 13.5,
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
        ),
      ),
    );
  }
}
