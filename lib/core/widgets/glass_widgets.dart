import 'dart:math' as math;
import 'dart:ui';
import 'package:flutter/material.dart';
import '../theme/app_theme.dart';

/// Spatial Warm Sunlit Minimalist Interior Backdrop (matches Glassy Dashboard V4 video).
/// Wrapped in a static RepaintBoundary so the GPU caches the blurred interior once for 60fps scrolling.
class GlassSpatialBackground extends StatelessWidget {
  final Widget child;

  const GlassSpatialBackground({super.key, required this.child});

  @override
  Widget build(BuildContext context) {
    return Stack(
      fit: StackFit.expand,
      children: [
        const RepaintBoundary(
          child: CustomPaint(
            painter: _WarmInteriorSpatialPainter(),
            child: SizedBox.expand(),
          ),
        ),
        child,
      ],
    );
  }
}

class _WarmInteriorSpatialPainter extends CustomPainter {
  const _WarmInteriorSpatialPainter();

  @override
  void paint(Canvas canvas, Size size) {
    final rect = Offset.zero & size;

    // 1. Base architectural warm wall gradient (sunlit cream -> warm taupe -> soft sand)
    final basePaint = Paint()
      ..shader = const LinearGradient(
        begin: Alignment.topRight,
        end: Alignment.bottomLeft,
        colors: [
          Color(0xFFF4ECE0),
          Color(0xFFE3D6C4),
          Color(0xFFD2C0AA),
          Color(0xFFC6B39B),
        ],
        stops: [0.0, 0.35, 0.72, 1.0],
      ).createShader(rect);
    canvas.drawRect(rect, basePaint);

    // 2. Sunlight window glow from top-right (sheer curtain sunlight)
    final windowGlow = Paint()
      ..shader = RadialGradient(
        center: const Alignment(0.85, -0.72),
        radius: 1.15,
        colors: [
          const Color(0xFFFFFCF6).withValues(alpha: 0.92),
          const Color(0xFFF9EFE0).withValues(alpha: 0.55),
          const Color(0xFFE5D5BF).withValues(alpha: 0.0),
        ],
        stops: const [0.0, 0.45, 1.0],
      ).createShader(rect);
    canvas.drawRect(rect, windowGlow);

    // 3. Soft blurred botanical / olive shadow on left edge (like indoor plant in video)
    final leftBotanical = Paint()
      ..shader = RadialGradient(
        center: const Alignment(-1.05, -0.18),
        radius: 0.75,
        colors: [
          const Color(0xFF6B6550).withValues(alpha: 0.34),
          const Color(0xFF8C806B).withValues(alpha: 0.14),
          Colors.transparent,
        ],
      ).createShader(rect);
    canvas.drawRect(rect, leftBotanical);

    // 4. Warm walnut wood & coffee table depth in lower-middle
    final walnutDepth = Paint()
      ..shader = RadialGradient(
        center: const Alignment(-0.08, 0.65),
        radius: 0.85,
        colors: [
          const Color(0xFF8B6E52).withValues(alpha: 0.28),
          const Color(0xFFA98E73).withValues(alpha: 0.12),
          Colors.transparent,
        ],
      ).createShader(rect);
    canvas.drawRect(rect, walnutDepth);

    // 5. Soft linen sofa highlight on bottom-right
    final linenSofa = Paint()
      ..shader = RadialGradient(
        center: const Alignment(0.95, 0.82),
        radius: 0.78,
        colors: [
          const Color(0xFFF6F0E8).withValues(alpha: 0.72),
          const Color(0xFFE8DDD0).withValues(alpha: 0.25),
          Colors.transparent,
        ],
      ).createShader(rect);
    canvas.drawRect(rect, linenSofa);

    // 6. Subtle golden bokeh sunlight orb in center-top
    final goldBokeh = Paint()
      ..shader = RadialGradient(
        center: const Alignment(0.25, -0.25),
        radius: 0.62,
        colors: [
          const Color(0xFFFBE7A1).withValues(alpha: 0.22),
          Colors.transparent,
        ],
      ).createShader(rect);
    canvas.drawRect(rect, goldBokeh);

    // 7. Frosted spatial glass veil over the entire room
    final frostVeil = Paint()
      ..shader = LinearGradient(
        begin: Alignment.topCenter,
        end: Alignment.bottomCenter,
        colors: [
          Colors.white.withValues(alpha: 0.24),
          const Color(0xFFF5EFE6).withValues(alpha: 0.14),
          const Color(0xFFE9DFD2).withValues(alpha: 0.22),
        ],
      ).createShader(rect);
    canvas.drawRect(rect, frostVeil);
  }

  @override
  bool shouldRepaint(covariant CustomPainter oldDelegate) => false;
}

enum GlassCardVariant { frosted, milky, obsidian, goldTint }

/// Core Glassy V4 Card with crisp specular border, translucent gradient, and optional real blur.
class GlassCard extends StatelessWidget {
  final Widget child;
  final EdgeInsetsGeometry padding;
  final EdgeInsetsGeometry? margin;
  final double borderRadius;
  final GlassCardVariant variant;
  final VoidCallback? onTap;
  final VoidCallback? onLongPress;
  final bool enableBlur;
  final Color? customBorderColor;

  const GlassCard({
    super.key,
    required this.child,
    this.padding = const EdgeInsets.all(16),
    this.margin,
    this.borderRadius = 24,
    this.variant = GlassCardVariant.frosted,
    this.onTap,
    this.onLongPress,
    this.enableBlur = false,
    this.customBorderColor,
  });

  @override
  Widget build(BuildContext context) {
    Gradient gradient;
    Color borderColor;
    List<BoxShadow> shadows;

    switch (variant) {
      case GlassCardVariant.obsidian:
        gradient = const LinearGradient(
          begin: Alignment.topLeft,
          end: Alignment.bottomRight,
          colors: [
            Color(0xF2282623),
            Color(0xF7191816),
          ],
        );
        borderColor = customBorderColor ?? Colors.white.withValues(alpha: 0.16);
        shadows = AppTheme.darkCardShadow;
        break;
      case GlassCardVariant.milky:
        gradient = LinearGradient(
          begin: Alignment.topLeft,
          end: Alignment.bottomRight,
          colors: [
            Colors.white.withValues(alpha: 0.86),
            const Color(0xFFF8F3EC).withValues(alpha: 0.72),
          ],
        );
        borderColor = customBorderColor ?? Colors.white.withValues(alpha: 0.92);
        shadows = [
          BoxShadow(
            color: const Color(0xFF2D2216).withValues(alpha: 0.05),
            blurRadius: 14,
            offset: const Offset(0, 5),
          ),
        ];
        break;
      case GlassCardVariant.goldTint:
        gradient = LinearGradient(
          begin: Alignment.topLeft,
          end: Alignment.bottomRight,
          colors: [
            const Color(0xFFFFFBEB).withValues(alpha: 0.82),
            const Color(0xFFFDF0B8).withValues(alpha: 0.58),
          ],
        );
        borderColor = customBorderColor ?? const Color(0xFFF5D042).withValues(alpha: 0.65);
        shadows = AppTheme.cardShadow;
        break;
      case GlassCardVariant.frosted:
        gradient = LinearGradient(
          begin: Alignment.topLeft,
          end: Alignment.bottomRight,
          colors: [
            const Color(0xFFFAF7F2).withValues(alpha: 0.74),
            const Color(0xFFEDE4D8).withValues(alpha: 0.54),
          ],
        );
        borderColor = customBorderColor ?? Colors.white.withValues(alpha: 0.78);
        shadows = AppTheme.cardShadow;
        break;
    }

    Widget cardBody = Container(
      decoration: BoxDecoration(
        gradient: gradient,
        borderRadius: BorderRadius.circular(borderRadius),
        border: Border.all(color: borderColor, width: 1.1),
        boxShadow: shadows,
      ),
      child: Material(
        color: Colors.transparent,
        borderRadius: BorderRadius.circular(borderRadius),
        child: (onTap != null || onLongPress != null)
            ? InkWell(
                borderRadius: BorderRadius.circular(borderRadius),
                onTap: onTap,
                onLongPress: onLongPress,
                splashColor: (variant == GlassCardVariant.obsidian
                        ? Colors.white
                        : AppTheme.obsidian)
                    .withValues(alpha: 0.06),
                highlightColor: Colors.transparent,
                child: Padding(padding: padding, child: child),
              )
            : Padding(padding: padding, child: child),
      ),
    );

    if (enableBlur) {
      cardBody = ClipRRect(
        borderRadius: BorderRadius.circular(borderRadius),
        child: BackdropFilter(
          filter: ImageFilter.blur(sigmaX: 16, sigmaY: 16),
          child: cardBody,
        ),
      );
    }

    if (margin != null) {
      return Padding(padding: margin!, child: cardBody);
    }
    return cardBody;
  }
}

/// Sub-page Spatial Scaffold for pushed detail / form screens.
class GlassSubPageScaffold extends StatelessWidget {
  final String title;
  final String? subtitle;
  final List<Widget>? actions;
  final Widget body;
  final Widget? bottomBar;
  final Widget? floatingActionButton;

  const GlassSubPageScaffold({
    super.key,
    required this.title,
    this.subtitle,
    this.actions,
    required this.body,
    this.bottomBar,
    this.floatingActionButton,
  });

  @override
  Widget build(BuildContext context) {
    return GlassSpatialBackground(
      child: Scaffold(
        backgroundColor: Colors.transparent,
        floatingActionButton: floatingActionButton,
        bottomNavigationBar: bottomBar,
        body: SafeArea(
          bottom: bottomBar == null,
          child: Column(
            children: [
              // Floating Frosted Top Header
              Padding(
                padding: const EdgeInsets.fromLTRB(16, 10, 16, 8),
                child: Row(
                  children: [
                    GlassCircleButton(
                      icon: Icons.arrow_back_rounded,
                      tooltip: 'Quay lại',
                      onTap: () => Navigator.of(context).maybePop(),
                    ),
                    const SizedBox(width: 12),
                    Expanded(
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Text(
                            title,
                            style: const TextStyle(
                              fontSize: 18,
                              fontWeight: FontWeight.w700,
                              color: AppTheme.textPrimary,
                              letterSpacing: -0.3,
                            ),
                            maxLines: 1,
                            overflow: TextOverflow.ellipsis,
                          ),
                          if (subtitle != null)
                            Text(
                              subtitle!,
                              style: const TextStyle(
                                fontSize: 12,
                                color: AppTheme.textSecondary,
                              ),
                              maxLines: 1,
                              overflow: TextOverflow.ellipsis,
                            ),
                        ],
                      ),
                    ),
                    ...?actions,
                  ],
                ),
              ),
              Expanded(child: body),
            ],
          ),
        ),
      ),
    );
  }
}

/// Circular Frosted Glass Icon Button (top-right utility buttons in video).
class GlassCircleButton extends StatelessWidget {
  final IconData icon;
  final VoidCallback? onTap;
  final String? tooltip;
  final bool isDark;
  final double size;
  final Color? iconColor;

  const GlassCircleButton({
    super.key,
    required this.icon,
    this.onTap,
    this.tooltip,
    this.isDark = false,
    this.size = 40,
    this.iconColor,
  });

  @override
  Widget build(BuildContext context) {
    final btn = Container(
      width: size,
      height: size,
      decoration: BoxDecoration(
        color: isDark
            ? AppTheme.obsidian
            : Colors.white.withValues(alpha: 0.78),
        shape: BoxShape.circle,
        border: Border.all(
          color: isDark
              ? Colors.white.withValues(alpha: 0.15)
              : Colors.white.withValues(alpha: 0.92),
          width: 1.1,
        ),
        boxShadow: [
          BoxShadow(
            color: const Color(0xFF2A2015).withValues(alpha: 0.08),
            blurRadius: 10,
            offset: const Offset(0, 3),
          ),
        ],
      ),
      child: Material(
        color: Colors.transparent,
        shape: const CircleBorder(),
        child: InkWell(
          customBorder: const CircleBorder(),
          onTap: onTap,
          child: Icon(
            icon,
            size: size * 0.48,
            color: iconColor ?? (isDark ? AppTheme.textOnDark : AppTheme.obsidian),
          ),
        ),
      ),
    );

    if (tooltip != null && tooltip!.isNotEmpty) {
      return Tooltip(message: tooltip!, child: btn);
    }
    return btn;
  }
}

/// Signature Obsidian Stadium CTA with circular Solar Gold icon badge (`[ (+) New CRM Deal ]` in video).
class GlassGoldActionButton extends StatelessWidget {
  final String label;
  final IconData icon;
  final VoidCallback? onTap;
  final bool compact;

  const GlassGoldActionButton({
    super.key,
    required this.label,
    this.icon = Icons.add_rounded,
    this.onTap,
    this.compact = false,
  });

  @override
  Widget build(BuildContext context) {
    return Container(
      decoration: BoxDecoration(
        color: AppTheme.obsidian,
        borderRadius: BorderRadius.circular(999),
        border: Border.all(color: Colors.white.withValues(alpha: 0.16), width: 1),
        boxShadow: [
          BoxShadow(
            color: AppTheme.obsidian.withValues(alpha: 0.28),
            blurRadius: 18,
            offset: const Offset(0, 8),
          ),
        ],
      ),
      child: Material(
        color: Colors.transparent,
        borderRadius: BorderRadius.circular(999),
        child: InkWell(
          borderRadius: BorderRadius.circular(999),
          onTap: onTap,
          child: Padding(
            padding: EdgeInsets.fromLTRB(
              compact ? 6 : 8,
              compact ? 6 : 7,
              compact ? 14 : 18,
              compact ? 6 : 7,
            ),
            child: Row(
              mainAxisSize: MainAxisSize.min,
              children: [
                Container(
                  width: compact ? 26 : 30,
                  height: compact ? 26 : 30,
                  decoration: const BoxDecoration(
                    color: AppTheme.solarGold,
                    shape: BoxShape.circle,
                  ),
                  child: Icon(
                    icon,
                    size: compact ? 16 : 18,
                    color: AppTheme.obsidian,
                  ),
                ),
                SizedBox(width: compact ? 8 : 10),
                Flexible(
                  child: Text(
                    label,
                    style: TextStyle(
                      color: AppTheme.textOnDark,
                      fontSize: compact ? 12.5 : 13.5,
                      fontWeight: FontWeight.w700,
                      letterSpacing: -0.2,
                    ),
                    maxLines: 1,
                    overflow: TextOverflow.ellipsis,
                  ),
                ),
              ],
            ),
          ),
        ),
      ),
    );
  }
}

class GlassTabItem<T> {
  final T value;
  final String label;
  final IconData? icon;
  final Color? dotColor;

  const GlassTabItem({
    required this.value,
    required this.label,
    this.icon,
    this.dotColor,
  });
}

/// Frosted Capsule Tab / Filter Strip with solid `#1E1D1B` Obsidian active pill (exact match to video).
class GlassPillTabs<T> extends StatelessWidget {
  final List<GlassTabItem<T>> items;
  final T selectedValue;
  final ValueChanged<T> onSelected;
  final bool wrapInTrack;

  const GlassPillTabs({
    super.key,
    required this.items,
    required this.selectedValue,
    required this.onSelected,
    this.wrapInTrack = true,
  });

  @override
  Widget build(BuildContext context) {
    final row = Row(
      mainAxisSize: MainAxisSize.min,
      children: items.map((item) {
        final isSelected = item.value == selectedValue;
        return Padding(
          padding: const EdgeInsets.symmetric(horizontal: 2),
          child: GestureDetector(
            onTap: () => onSelected(item.value),
            child: AnimatedContainer(
              duration: const Duration(milliseconds: 220),
              curve: Curves.easeOutCubic,
              padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 8),
              decoration: BoxDecoration(
                color: isSelected
                    ? AppTheme.obsidian
                    : (wrapInTrack
                        ? Colors.transparent
                        : Colors.white.withValues(alpha: 0.68)),
                borderRadius: BorderRadius.circular(999),
                border: (!wrapInTrack && !isSelected)
                    ? Border.all(color: Colors.white.withValues(alpha: 0.85))
                    : null,
                boxShadow: isSelected
                    ? [
                        BoxShadow(
                          color: AppTheme.obsidian.withValues(alpha: 0.22),
                          blurRadius: 8,
                          offset: const Offset(0, 3),
                        ),
                      ]
                    : null,
              ),
              child: Row(
                mainAxisSize: MainAxisSize.min,
                children: [
                  if (item.dotColor != null) ...[
                    Container(
                      width: 7,
                      height: 7,
                      decoration: BoxDecoration(
                        color: isSelected ? AppTheme.solarGold : item.dotColor,
                        shape: BoxShape.circle,
                      ),
                    ),
                    const SizedBox(width: 6),
                  ] else if (item.icon != null) ...[
                    Icon(
                      item.icon,
                      size: 14,
                      color: isSelected ? AppTheme.solarGold : AppTheme.textSecondary,
                    ),
                    const SizedBox(width: 5),
                  ],
                  Text(
                    item.label,
                    style: TextStyle(
                      fontSize: 12.5,
                      fontWeight: isSelected ? FontWeight.w700 : FontWeight.w600,
                      color: isSelected ? AppTheme.textOnDark : AppTheme.textPrimary,
                    ),
                  ),
                ],
              ),
            ),
          ),
        );
      }).toList(),
    );

    if (!wrapInTrack) {
      return SingleChildScrollView(
        scrollDirection: Axis.horizontal,
        child: row,
      );
    }

    return SingleChildScrollView(
      scrollDirection: Axis.horizontal,
      child: Container(
        padding: const EdgeInsets.all(4),
        decoration: BoxDecoration(
          color: Colors.white.withValues(alpha: 0.68),
          borderRadius: BorderRadius.circular(999),
          border: Border.all(color: Colors.white.withValues(alpha: 0.9), width: 1),
          boxShadow: [
            BoxShadow(
              color: const Color(0xFF2C2217).withValues(alpha: 0.05),
              blurRadius: 12,
              offset: const Offset(0, 4),
            ),
          ],
        ),
        child: row,
      ),
    );
  }
}

/// Frosted Milky Search Input Bar with optional trailing QR scan button.
class GlassSearchBar extends StatelessWidget {
  final TextEditingController controller;
  final String hintText;
  final ValueChanged<String> onChanged;
  final VoidCallback onClear;
  final VoidCallback? onScanTap;

  const GlassSearchBar({
    super.key,
    required this.controller,
    required this.hintText,
    required this.onChanged,
    required this.onClear,
    this.onScanTap,
  });

  @override
  Widget build(BuildContext context) {
    return Row(
      children: [
        Expanded(
          child: Container(
            decoration: BoxDecoration(
              color: Colors.white.withValues(alpha: 0.78),
              borderRadius: BorderRadius.circular(999),
              border: Border.all(color: Colors.white.withValues(alpha: 0.95), width: 1.1),
              boxShadow: [
                BoxShadow(
                  color: const Color(0xFF2C2217).withValues(alpha: 0.05),
                  blurRadius: 14,
                  offset: const Offset(0, 4),
                ),
              ],
            ),
            child: TextField(
              controller: controller,
              onChanged: onChanged,
              style: const TextStyle(
                fontSize: 13.5,
                color: AppTheme.textPrimary,
                fontWeight: FontWeight.w500,
              ),
              decoration: InputDecoration(
                hintText: hintText,
                hintStyle: const TextStyle(color: AppTheme.textTertiary, fontSize: 13.5),
                prefixIcon: const Icon(Icons.search_rounded, color: AppTheme.textSecondary, size: 20),
                suffixIcon: controller.text.isNotEmpty
                    ? IconButton(
                        icon: const Icon(Icons.close_rounded, size: 18, color: AppTheme.textSecondary),
                        onPressed: onClear,
                      )
                    : null,
                filled: false,
                border: InputBorder.none,
                enabledBorder: InputBorder.none,
                focusedBorder: InputBorder.none,
                contentPadding: const EdgeInsets.symmetric(horizontal: 16, vertical: 12),
              ),
            ),
          ),
        ),
        if (onScanTap != null) ...[
          const SizedBox(width: 10),
          GestureDetector(
            onTap: onScanTap,
            child: Container(
              width: 46,
              height: 46,
              decoration: BoxDecoration(
                color: AppTheme.obsidian,
                shape: BoxShape.circle,
                border: Border.all(color: Colors.white.withValues(alpha: 0.18)),
                boxShadow: [
                  BoxShadow(
                    color: AppTheme.obsidian.withValues(alpha: 0.22),
                    blurRadius: 12,
                    offset: const Offset(0, 4),
                  ),
                ],
              ),
              child: const Icon(
                Icons.qr_code_scanner_rounded,
                color: AppTheme.solarGold,
                size: 21,
              ),
            ),
          ),
        ],
      ],
    );
  }
}

enum GlassPillTone { gold, obsidian, mint, coral, amber, frosted }

/// Overflow-safe compact status pill badge.
class GlassStatusPill extends StatelessWidget {
  final String label;
  final GlassPillTone tone;
  final IconData? icon;

  const GlassStatusPill({
    super.key,
    required this.label,
    this.tone = GlassPillTone.frosted,
    this.icon,
  });

  @override
  Widget build(BuildContext context) {
    Color bg;
    Color fg;
    Color? border;

    switch (tone) {
      case GlassPillTone.gold:
        bg = AppTheme.solarGold;
        fg = AppTheme.obsidian;
        break;
      case GlassPillTone.obsidian:
        bg = AppTheme.obsidian;
        fg = AppTheme.textOnDark;
        break;
      case GlassPillTone.mint:
        bg = AppTheme.successLight;
        fg = AppTheme.success;
        border = const Color(0xFFB3E6C2);
        break;
      case GlassPillTone.coral:
        bg = AppTheme.errorLight;
        fg = AppTheme.error;
        border = const Color(0xFFF8BDBD);
        break;
      case GlassPillTone.amber:
        bg = AppTheme.warningLight;
        fg = AppTheme.warning;
        border = const Color(0xFFF8DC94);
        break;
      case GlassPillTone.frosted:
        bg = Colors.white.withValues(alpha: 0.76);
        fg = AppTheme.textSecondary;
        border = Colors.white;
        break;
    }

    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 9, vertical: 4),
      decoration: BoxDecoration(
        color: bg,
        borderRadius: BorderRadius.circular(999),
        border: border != null ? Border.all(color: border, width: 1) : null,
      ),
      child: Row(
        mainAxisSize: MainAxisSize.min,
        children: [
          if (icon != null) ...[
            Icon(icon, size: 12, color: fg),
            const SizedBox(width: 4),
          ],
          Flexible(
            child: Text(
              label,
              style: TextStyle(
                color: fg,
                fontSize: 11,
                fontWeight: FontWeight.w700,
              ),
              maxLines: 1,
              overflow: TextOverflow.ellipsis,
            ),
          ),
        ],
      ),
    );
  }
}

/// Smooth Circular Radial Gauge (matches `Sales Dialer` / radial gauge in `frame_1400.png`).
class GlassRadialGauge extends StatelessWidget {
  final double progress; // 0.0 -> 1.0
  final String centerTitle;
  final String centerSubtitle;
  final double size;

  const GlassRadialGauge({
    super.key,
    required this.progress,
    required this.centerTitle,
    required this.centerSubtitle,
    this.size = 116,
  });

  @override
  Widget build(BuildContext context) {
    return SizedBox(
      width: size,
      height: size,
      child: CustomPaint(
        painter: _RadialGaugePainter(progress: progress.clamp(0.0, 1.0)),
        child: Center(
          child: Padding(
            padding: const EdgeInsets.all(14),
            child: Column(
              mainAxisSize: MainAxisSize.min,
              children: [
                FittedBox(
                  fit: BoxFit.scaleDown,
                  child: Text(
                    centerTitle,
                    style: const TextStyle(
                      fontSize: 19,
                      fontWeight: FontWeight.w800,
                      color: AppTheme.textPrimary,
                      letterSpacing: -0.5,
                    ),
                  ),
                ),
                const SizedBox(height: 2),
                Text(
                  centerSubtitle,
                  style: const TextStyle(
                    fontSize: 10,
                    fontWeight: FontWeight.w600,
                    color: AppTheme.textSecondary,
                  ),
                  maxLines: 1,
                  overflow: TextOverflow.ellipsis,
                ),
              ],
            ),
          ),
        ),
      ),
    );
  }
}

class _RadialGaugePainter extends CustomPainter {
  final double progress;

  _RadialGaugePainter({required this.progress});

  @override
  void paint(Canvas canvas, Size size) {
    const strokeWidth = 10.0;
    final center = Offset(size.width / 2, size.height / 2);
    final radius = (math.min(size.width, size.height) - strokeWidth) / 2;

    final trackPaint = Paint()
      ..color = Colors.white.withValues(alpha: 0.55)
      ..style = PaintingStyle.stroke
      ..strokeWidth = strokeWidth;
    canvas.drawCircle(center, radius, trackPaint);

    if (progress > 0) {
      final arcPaint = Paint()
        ..color = AppTheme.solarGold
        ..style = PaintingStyle.stroke
        ..strokeCap = StrokeCap.round
        ..strokeWidth = strokeWidth;
      canvas.drawArc(
        Rect.fromCircle(center: center, radius: radius),
        -math.pi / 2,
        2 * math.pi * progress,
        false,
        arcPaint,
      );
    }
  }

  @override
  bool shouldRepaint(covariant _RadialGaugePainter oldDelegate) =>
      oldDelegate.progress != progress;
}

class GlassDonutSegment {
  final double value;
  final Color color;
  final String label;
  final String formattedValue;

  const GlassDonutSegment({
    required this.value,
    required this.color,
    required this.label,
    required this.formattedValue,
  });
}

/// Multi-segment Donut Chart (matches `ARR by Acquisition Channel` `$356k` donut in `frame_4800.png`).
class GlassDonutChart extends StatelessWidget {
  final List<GlassDonutSegment> segments;
  final String centerTopLabel;
  final String centerValue;
  final double size;

  const GlassDonutChart({
    super.key,
    required this.segments,
    required this.centerTopLabel,
    required this.centerValue,
    this.size = 122,
  });

  @override
  Widget build(BuildContext context) {
    return SizedBox(
      width: size,
      height: size,
      child: CustomPaint(
        painter: _DonutChartPainter(segments: segments),
        child: Center(
          child: Padding(
            padding: const EdgeInsets.all(18),
            child: Column(
              mainAxisSize: MainAxisSize.min,
              children: [
                Text(
                  centerTopLabel,
                  style: const TextStyle(
                    fontSize: 9.5,
                    fontWeight: FontWeight.w600,
                    color: AppTheme.textSecondary,
                  ),
                  maxLines: 1,
                  overflow: TextOverflow.ellipsis,
                ),
                const SizedBox(height: 2),
                FittedBox(
                  fit: BoxFit.scaleDown,
                  child: Text(
                    centerValue,
                    style: const TextStyle(
                      fontSize: 16,
                      fontWeight: FontWeight.w800,
                      color: AppTheme.textPrimary,
                    ),
                  ),
                ),
              ],
            ),
          ),
        ),
      ),
    );
  }
}

class _DonutChartPainter extends CustomPainter {
  final List<GlassDonutSegment> segments;

  _DonutChartPainter({required this.segments});

  @override
  void paint(Canvas canvas, Size size) {
    const strokeWidth = 14.0;
    final center = Offset(size.width / 2, size.height / 2);
    final radius = (math.min(size.width, size.height) - strokeWidth) / 2;
    final total = segments.fold<double>(0.0, (sum, s) => sum + (s.value > 0 ? s.value : 0));

    if (total <= 0) {
      final emptyPaint = Paint()
        ..color = Colors.white.withValues(alpha: 0.55)
        ..style = PaintingStyle.stroke
        ..strokeWidth = strokeWidth;
      canvas.drawCircle(center, radius, emptyPaint);
      return;
    }

    double startAngle = -math.pi / 2;
    const gapRadians = 0.05;

    for (final seg in segments) {
      if (seg.value <= 0) continue;
      final sweep = (seg.value / total) * (2 * math.pi);
      final adjustedSweep = math.max(0.02, sweep - gapRadians);
      final paint = Paint()
        ..color = seg.color
        ..style = PaintingStyle.stroke
        ..strokeWidth = strokeWidth
        ..strokeCap = StrokeCap.butt;
      canvas.drawArc(
        Rect.fromCircle(center: center, radius: radius),
        startAngle,
        adjustedSweep,
        false,
        paint,
      );
      startAngle += sweep;
    }
  }

  @override
  bool shouldRepaint(covariant _DonutChartPainter oldDelegate) => true;
}

/// Subtle Framer-Motion-like upward fade entrance animation.
class GlassAppear extends StatelessWidget {
  final Widget child;
  final int delayMs;

  const GlassAppear({
    super.key,
    required this.child,
    this.delayMs = 0,
  });

  @override
  Widget build(BuildContext context) {
    return TweenAnimationBuilder<double>(
      tween: Tween(begin: 0.0, end: 1.0),
      duration: Duration(milliseconds: 340 + delayMs.clamp(0, 240)),
      curve: Curves.easeOutCubic,
      builder: (context, value, child) {
        return Opacity(
          opacity: value,
          child: Transform.translate(
            offset: Offset(0, (1.0 - value) * 10),
            child: child,
          ),
        );
      },
      child: child,
    );
  }
}

