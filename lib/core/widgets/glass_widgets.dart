import 'dart:math' as math;
import 'dart:ui';
import 'package:flutter/material.dart';
import '../theme/app_theme.dart';

/// Spatial Warm Luxe Backdrop (synced with KhoXR Warm Cream Canvas).
/// Wrapped in a static RepaintBoundary so the GPU caches the background once for 60–90fps scrolling.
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

    // 1. Base editorial warm cream canvas (#F5F2EB -> #ECE6DA -> #E3DBCD)
    final basePaint = Paint()
      ..shader = const LinearGradient(
        begin: Alignment.topRight,
        end: Alignment.bottomLeft,
        colors: [
          Color(0xFFF8F5EE),
          Color(0xFFF5F2EB),
          Color(0xFFEDE7DC),
          Color(0xFFE5DDD0),
        ],
        stops: [0.0, 0.36, 0.72, 1.0],
      ).createShader(rect);
    canvas.drawRect(rect, basePaint);

    // 2. Crisp daylight glow from top-right window
    final windowGlow = Paint()
      ..shader = RadialGradient(
        center: const Alignment(0.85, -0.78),
        radius: 1.15,
        colors: [
          const Color(0xFFFFFEFA).withValues(alpha: 0.94),
          const Color(0xFFFAF3E6).withValues(alpha: 0.45),
          const Color(0xFFF5F2EB).withValues(alpha: 0.0),
        ],
        stops: const [0.0, 0.45, 1.0],
      ).createShader(rect);
    canvas.drawRect(rect, windowGlow);

    // 3. Subtle warm amber ambient wash near top-center (echoes Web Portal glow)
    final amberWash = Paint()
      ..shader = RadialGradient(
        center: const Alignment(-0.25, -0.55),
        radius: 0.85,
        colors: [
          const Color(0xFFF59E0B).withValues(alpha: 0.065),
          const Color(0xFFFDE68A).withValues(alpha: 0.025),
          Colors.transparent,
        ],
        stops: const [0.0, 0.45, 1.0],
      ).createShader(rect);
    canvas.drawRect(rect, amberWash);

    // 4. Soft warm taupe architectural depth near lower-left
    final lowerDepth = Paint()
      ..shader = RadialGradient(
        center: const Alignment(-0.7, 0.85),
        radius: 0.88,
        colors: [
          const Color(0xFF9A846B).withValues(alpha: 0.14),
          const Color(0xFFBBAE9C).withValues(alpha: 0.06),
          Colors.transparent,
        ],
      ).createShader(rect);
    canvas.drawRect(rect, lowerDepth);

    // 5. Soft ivory linen highlight on bottom-right
    final bottomHighlight = Paint()
      ..shader = RadialGradient(
        center: const Alignment(0.95, 0.88),
        radius: 0.75,
        colors: [
          const Color(0xFFFAF7F2).withValues(alpha: 0.75),
          Colors.transparent,
        ],
      ).createShader(rect);
    canvas.drawRect(rect, bottomHighlight);
  }

  @override
  bool shouldRepaint(covariant CustomPainter oldDelegate) => false;
}

enum GlassCardVariant { frosted, milky, obsidian, goldTint }

/// Core Spatial Warm Luxe 60fps Card:
/// Uses subtle gradient surface + 1px specular diagonal border + soft elevation shadow
/// (never allocates expensive per-card BackdropFilter inside lists/grids).
class GlassCard extends StatefulWidget {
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
    this.borderRadius = AppTheme.cardRadius,
    this.variant = GlassCardVariant.frosted,
    this.onTap,
    this.onLongPress,
    this.enableBlur = false,
    this.customBorderColor,
  });

  @override
  State<GlassCard> createState() => _GlassCardState();
}

class _GlassCardState extends State<GlassCard> {
  bool _isPressed = false;

  @override
  Widget build(BuildContext context) {
    final hasInteraction = widget.onTap != null || widget.onLongPress != null;

    Gradient gradient;
    Color borderColor;
    Color topHighlightColor;
    List<BoxShadow> shadows;

    switch (widget.variant) {
      case GlassCardVariant.obsidian:
        gradient = const LinearGradient(
          begin: Alignment.topLeft,
          end: Alignment.bottomRight,
          colors: [
            Color(0xFF282623),
            Color(0xFF141413),
          ],
        );
        borderColor =
            widget.customBorderColor ?? Colors.white.withValues(alpha: 0.16);
        topHighlightColor = Colors.white.withValues(alpha: 0.12);
        shadows = AppTheme.darkCardShadow;
        break;
      case GlassCardVariant.milky:
        gradient = const LinearGradient(
          begin: Alignment.topLeft,
          end: Alignment.bottomRight,
          colors: [
            Color(0xFFFFFFFF),
            Color(0xFFFAF7F1),
          ],
        );
        borderColor = widget.customBorderColor ?? AppTheme.border;
        topHighlightColor = Colors.white;
        shadows = [
          BoxShadow(
            color: const Color(0xFF1C1917).withValues(alpha: 0.035),
            blurRadius: 10,
            offset: const Offset(0, 3),
          ),
        ];
        break;
      case GlassCardVariant.goldTint:
        gradient = const LinearGradient(
          begin: Alignment.topLeft,
          end: Alignment.bottomRight,
          colors: [
            Color(0xFFFFFDF7),
            Color(0xFFFEF3C7),
          ],
        );
        borderColor = widget.customBorderColor ??
            AppTheme.amberAccent.withValues(alpha: 0.42);
        topHighlightColor = Colors.white.withValues(alpha: 0.9);
        shadows = AppTheme.cardShadow;
        break;
      case GlassCardVariant.frosted:
        gradient = const LinearGradient(
          begin: Alignment.topLeft,
          end: Alignment.bottomRight,
          colors: [
            Color(0xFFFFFFFF),
            Color(0xFFF7F3EB),
          ],
        );
        borderColor = widget.customBorderColor ??
            const Color(0xFFFFFFFF).withValues(alpha: 0.92);
        topHighlightColor = Colors.white;
        shadows = AppTheme.cardShadow;
        break;
    }

    final radius = BorderRadius.circular(widget.borderRadius);

    Widget cardBody = Container(
      decoration: BoxDecoration(
        gradient: gradient,
        borderRadius: radius,
        border: Border.all(
          color: borderColor,
          width: 1.0,
        ),
        boxShadow: [
          ...shadows,
          // Hairline outer warm stroke for crisp editorial separation on warm canvas
          if (widget.variant != GlassCardVariant.obsidian)
            BoxShadow(
              color: const Color(0xFF1C1917).withValues(alpha: 0.055),
              blurRadius: 0,
              spreadRadius: 0.5,
            ),
        ],
      ),
      child: DecoratedBox(
        decoration: BoxDecoration(
          borderRadius: radius,
          gradient: LinearGradient(
            begin: Alignment.topCenter,
            end: Alignment.bottomCenter,
            stops: const [0.0, 0.14],
            colors: [
              topHighlightColor.withValues(alpha: 0.28),
              Colors.transparent,
            ],
          ),
        ),
        child: Material(
          color: Colors.transparent,
          borderRadius: radius,
          child: hasInteraction
              ? InkWell(
                  borderRadius: radius,
                  onTap: widget.onTap,
                  onLongPress: widget.onLongPress,
                  onHighlightChanged: (pressed) {
                    if (_isPressed != pressed) {
                      setState(() => _isPressed = pressed);
                    }
                  },
                  splashColor: (widget.variant == GlassCardVariant.obsidian
                          ? Colors.white
                          : AppTheme.amberAccent)
                      .withValues(alpha: 0.08),
                  highlightColor: (widget.variant == GlassCardVariant.obsidian
                          ? Colors.white
                          : AppTheme.obsidian)
                      .withValues(alpha: 0.03),
                  child: Padding(padding: widget.padding, child: widget.child),
                )
              : Padding(padding: widget.padding, child: widget.child),
        ),
      ),
    );

    if (widget.enableBlur) {
      cardBody = ClipRRect(
        borderRadius: radius,
        child: BackdropFilter(
          filter: ImageFilter.blur(sigmaX: 14, sigmaY: 14),
          child: cardBody,
        ),
      );
    }

    if (hasInteraction) {
      cardBody = AnimatedScale(
        scale: _isPressed ? 0.985 : 1.0,
        duration: const Duration(milliseconds: 110),
        curve: Curves.easeOutCubic,
        child: cardBody,
      );
    }

    if (widget.margin != null) {
      return Padding(padding: widget.margin!, child: cardBody);
    }
    return cardBody;
  }
}

/// Sub-page Spatial Scaffold with Frosted Sticky Top Header for pushed detail / form screens.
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
    final topPad = MediaQuery.of(context).padding.top;

    return GlassSpatialBackground(
      child: Scaffold(
        backgroundColor: Colors.transparent,
        floatingActionButton: floatingActionButton,
        bottomNavigationBar: bottomBar,
        body: Column(
          children: [
            ClipRect(
              child: BackdropFilter(
                filter: ImageFilter.blur(sigmaX: 16, sigmaY: 16),
                child: Container(
                  padding: EdgeInsets.fromLTRB(16, topPad + 8, 16, 10),
                  decoration: BoxDecoration(
                    color: const Color(0xFFF7F4EE).withValues(alpha: 0.84),
                    border: const Border(
                      bottom: BorderSide(color: AppTheme.warmDivider, width: 1),
                    ),
                  ),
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
                                fontSize: 17.5,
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
              ),
            ),
            Expanded(
              child: SafeArea(
                top: false,
                bottom: bottomBar == null,
                child: body,
              ),
            ),
          ],
        ),
      ),
    );
  }
}

/// Circular Tactile Icon Button with 1px Specular Highlight Border.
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
        gradient: isDark
            ? AppTheme.primaryGradient
            : const LinearGradient(
                begin: Alignment.topLeft,
                end: Alignment.bottomRight,
                colors: [Color(0xFFFFFFFF), Color(0xFFF6F2EA)],
              ),
        shape: BoxShape.circle,
        border: Border.all(
          color: isDark
              ? Colors.white.withValues(alpha: 0.16)
              : Colors.white.withValues(alpha: 0.95),
          width: 1.0,
        ),
        boxShadow: [
          BoxShadow(
            color: const Color(0xFF1C1917).withValues(alpha: isDark ? 0.18 : 0.06),
            blurRadius: 8,
            offset: const Offset(0, 2),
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

/// Signature Obsidian Stadium CTA with Amber-Gold Icon Badge.
class GlassGoldActionButton extends StatefulWidget {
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
  State<GlassGoldActionButton> createState() => _GlassGoldActionButtonState();
}

class _GlassGoldActionButtonState extends State<GlassGoldActionButton> {
  bool _pressed = false;

  @override
  Widget build(BuildContext context) {
    return AnimatedScale(
      scale: _pressed ? 0.97 : 1.0,
      duration: const Duration(milliseconds: 100),
      curve: Curves.easeOutCubic,
      child: Container(
        decoration: BoxDecoration(
          gradient: AppTheme.primaryGradient,
          borderRadius: BorderRadius.circular(999),
          border: Border.all(
            color: AppTheme.amberAccent.withValues(alpha: 0.35),
            width: 1,
          ),
          boxShadow: [
            BoxShadow(
              color: AppTheme.obsidian.withValues(alpha: 0.24),
              blurRadius: 16,
              offset: const Offset(0, 6),
            ),
          ],
        ),
        child: Material(
          color: Colors.transparent,
          borderRadius: BorderRadius.circular(999),
          child: InkWell(
            borderRadius: BorderRadius.circular(999),
            onTap: widget.onTap,
            onHighlightChanged: (v) {
              if (_pressed != v) setState(() => _pressed = v);
            },
            child: Padding(
              padding: EdgeInsets.fromLTRB(
                widget.compact ? 6 : 8,
                widget.compact ? 6 : 7,
                widget.compact ? 14 : 18,
                widget.compact ? 6 : 7,
              ),
              child: Row(
                mainAxisSize: MainAxisSize.min,
                children: [
                  Container(
                    width: widget.compact ? 26 : 30,
                    height: widget.compact ? 26 : 30,
                    decoration: const BoxDecoration(
                      gradient: LinearGradient(
                        begin: Alignment.topLeft,
                        end: Alignment.bottomRight,
                        colors: [Color(0xFFFDE047), Color(0xFFF59E0B)],
                      ),
                      shape: BoxShape.circle,
                    ),
                    child: Icon(
                      widget.icon,
                      size: widget.compact ? 16 : 18,
                      color: AppTheme.obsidian,
                    ),
                  ),
                  SizedBox(width: widget.compact ? 8 : 10),
                  Flexible(
                    child: Text(
                      widget.label,
                      style: TextStyle(
                        color: AppTheme.textOnDark,
                        fontSize: widget.compact ? 12.5 : 13.5,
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

/// Editorial Capsule Tab / Filter Strip with `#141413` Obsidian active pill.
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
              duration: const Duration(milliseconds: 200),
              curve: Curves.easeOutCubic,
              padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 8),
              decoration: BoxDecoration(
                color: isSelected
                    ? AppTheme.obsidian
                    : (wrapInTrack
                        ? Colors.transparent
                        : Colors.white.withValues(alpha: 0.85)),
                borderRadius: BorderRadius.circular(999),
                border: (!wrapInTrack && !isSelected)
                    ? Border.all(color: AppTheme.border)
                    : null,
                boxShadow: isSelected
                    ? [
                        BoxShadow(
                          color: AppTheme.obsidian.withValues(alpha: 0.18),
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
          color: Colors.white.withValues(alpha: 0.78),
          borderRadius: BorderRadius.circular(999),
          border: Border.all(color: Colors.white.withValues(alpha: 0.95), width: 1),
          boxShadow: [
            BoxShadow(
              color: const Color(0xFF1C1917).withValues(alpha: 0.04),
              blurRadius: 10,
              offset: const Offset(0, 3),
            ),
          ],
        ),
        child: row,
      ),
    );
  }
}

/// Editorial 12px Rounded Search Input Bar with Amber Focus & Optional QR Scan Button.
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
              borderRadius: BorderRadius.circular(AppTheme.inputRadius),
              boxShadow: [
                BoxShadow(
                  color: const Color(0xFF1C1917).withValues(alpha: 0.04),
                  blurRadius: 10,
                  offset: const Offset(0, 3),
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
                filled: true,
                fillColor: Colors.white.withValues(alpha: 0.92),
                contentPadding: const EdgeInsets.symmetric(horizontal: 14, vertical: 11),
                isDense: true,
                border: OutlineInputBorder(
                  borderRadius: BorderRadius.circular(AppTheme.inputRadius),
                  borderSide: const BorderSide(color: AppTheme.border, width: 1),
                ),
                enabledBorder: OutlineInputBorder(
                  borderRadius: BorderRadius.circular(AppTheme.inputRadius),
                  borderSide: const BorderSide(color: AppTheme.border, width: 1),
                ),
                focusedBorder: OutlineInputBorder(
                  borderRadius: BorderRadius.circular(AppTheme.inputRadius),
                  borderSide: const BorderSide(color: AppTheme.amberAccent, width: 1.6),
                ),
              ),
            ),
          ),
        ),
        if (onScanTap != null) ...[
          const SizedBox(width: 8),
          Material(
            color: Colors.transparent,
            borderRadius: BorderRadius.circular(AppTheme.inputRadius),
            child: InkWell(
              borderRadius: BorderRadius.circular(AppTheme.inputRadius),
              onTap: onScanTap,
              child: Ink(
                width: 44,
                height: 44,
                decoration: BoxDecoration(
                  gradient: AppTheme.primaryGradient,
                  borderRadius: BorderRadius.circular(AppTheme.inputRadius),
                  border: Border.all(color: Colors.white.withValues(alpha: 0.16)),
                  boxShadow: [
                    BoxShadow(
                      color: AppTheme.obsidian.withValues(alpha: 0.2),
                      blurRadius: 10,
                      offset: const Offset(0, 3),
                    ),
                  ],
                ),
                child: const Icon(
                  Icons.qr_code_scanner_rounded,
                  color: AppTheme.solarGold,
                  size: 20,
                ),
              ),
            ),
          ),
        ],
      ],
    );
  }
}

enum GlassPillTone { gold, obsidian, mint, coral, amber, blue, frosted }

/// Overflow-safe Compact Status Pill Badge with Tabular Numbers.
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
        bg = AppTheme.solarGoldSoft;
        fg = AppTheme.warning;
        border = AppTheme.amberAccent.withValues(alpha: 0.35);
        break;
      case GlassPillTone.obsidian:
        bg = AppTheme.obsidian;
        fg = AppTheme.textOnDark;
        break;
      case GlassPillTone.mint:
        bg = AppTheme.emeraldLight;
        fg = AppTheme.emerald;
        border = const Color(0xFFA7F3D0);
        break;
      case GlassPillTone.coral:
        bg = AppTheme.errorLight;
        fg = AppTheme.error;
        border = const Color(0xFFFECACA);
        break;
      case GlassPillTone.amber:
        bg = AppTheme.warningLight;
        fg = AppTheme.warning;
        border = const Color(0xFFFDE68A);
        break;
      case GlassPillTone.blue:
        bg = AppTheme.infoLight;
        fg = AppTheme.info;
        border = const Color(0xFFBFDBFE);
        break;
      case GlassPillTone.frosted:
        bg = Colors.white.withValues(alpha: 0.9);
        fg = AppTheme.textSecondary;
        border = AppTheme.border;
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
                fontFeatures: AppTheme.tabularFigures,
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

/// Smooth Circular Radial Gauge with Tabular Figures.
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
                    style: AppTheme.numericStyle(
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
                    fontSize: 9.5,
                    fontWeight: FontWeight.w700,
                    color: AppTheme.textSecondary,
                    letterSpacing: 0.3,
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
      ..color = AppTheme.surfaceVariant
      ..style = PaintingStyle.stroke
      ..strokeWidth = strokeWidth;
    canvas.drawCircle(center, radius, trackPaint);

    if (progress > 0) {
      final arcRect = Rect.fromCircle(center: center, radius: radius);
      final arcPaint = Paint()
        ..shader = const LinearGradient(
          colors: [Color(0xFFF5D042), Color(0xFFD97706)],
          begin: Alignment.topLeft,
          end: Alignment.bottomRight,
        ).createShader(arcRect)
        ..style = PaintingStyle.stroke
        ..strokeCap = StrokeCap.round
        ..strokeWidth = strokeWidth;
      canvas.drawArc(
        arcRect,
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

/// Multi-segment Donut Chart with Tabular Figures.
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
                    style: AppTheme.numericStyle(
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
        ..color = AppTheme.surfaceVariant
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
  bool shouldRepaint(covariant _DonutChartPainter oldDelegate) {
    if (oldDelegate.segments.length != segments.length) {
      return true;
    }
    for (int i = 0; i < segments.length; i++) {
      if (oldDelegate.segments[i].value != segments[i].value ||
          oldDelegate.segments[i].color != segments[i].color) {
        return true;
      }
    }
    return false;
  }
}

/// Snappy 60fps upward fade entrance animation.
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
      duration: Duration(milliseconds: 260 + delayMs.clamp(0, 180)),
      curve: Curves.easeOutCubic,
      builder: (context, value, child) {
        return Opacity(
          opacity: value,
          child: Transform.translate(
            offset: Offset(0, (1.0 - value) * 8),
            child: child,
          ),
        );
      },
      child: child,
    );
  }
}
