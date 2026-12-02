import 'package:flutter/material.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/glass_widgets.dart';

/// Khung xương nhấp nháy (Shimmer/Pulse) theo phong cách Glassmorphism của KhoXR
/// hiển thị khi Dashboard đang tải dữ liệu lần đầu, tuyệt đối không render số 0 ₫ ảo.
class DashboardShimmerSkeleton extends StatefulWidget {
  const DashboardShimmerSkeleton({super.key});

  @override
  State<DashboardShimmerSkeleton> createState() => _DashboardShimmerSkeletonState();
}

class _DashboardShimmerSkeletonState extends State<DashboardShimmerSkeleton>
    with SingleTickerProviderStateMixin {
  late final AnimationController _controller;

  @override
  void initState() {
    super.initState();
    _controller = AnimationController(
      vsync: this,
      duration: const Duration(milliseconds: 1250),
    )..repeat(reverse: true);
  }

  @override
  void dispose() {
    _controller.dispose();
    super.dispose();
  }

  Widget _bone({
    double? width,
    required double height,
    double radius = 10,
    bool dark = false,
  }) {
    return AnimatedBuilder(
      animation: _controller,
      builder: (context, _) {
        final t = _controller.value;
        final baseColor = dark
            ? Color.lerp(
                Colors.white.withValues(alpha: 0.08),
                Colors.white.withValues(alpha: 0.22),
                t,
              )!
            : Color.lerp(
                AppTheme.obsidian.withValues(alpha: 0.07),
                AppTheme.solarGold.withValues(alpha: 0.18),
                t,
              )!;

        return Container(
          width: width,
          height: height,
          decoration: BoxDecoration(
            color: baseColor,
            borderRadius: BorderRadius.circular(radius),
          ),
        );
      },
    );
  }

  @override
  Widget build(BuildContext context) {
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        // 1. Copilot banner skeleton
        GlassCard(
          padding: const EdgeInsets.all(14),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              _bone(width: 190, height: 14),
              const SizedBox(height: 8),
              _bone(width: 240, height: 11),
              const SizedBox(height: 12),
              Row(
                children: [
                  Expanded(child: _bone(height: 30, radius: 999)),
                  const SizedBox(width: 8),
                  Expanded(child: _bone(height: 30, radius: 999)),
                ],
              ),
            ],
          ),
        ),
        const SizedBox(height: 14),

        // 2. KPI Grid skeleton
        GlassCard(
          padding: const EdgeInsets.fromLTRB(16, 14, 16, 14),
          child: Column(
            children: [
              Row(
                children: [
                  Expanded(
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        _bone(width: 56, height: 22),
                        const SizedBox(height: 6),
                        _bone(width: 72, height: 10),
                      ],
                    ),
                  ),
                  const SizedBox(width: 12),
                  Expanded(
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        _bone(width: 48, height: 22),
                        const SizedBox(height: 6),
                        _bone(width: 76, height: 10),
                      ],
                    ),
                  ),
                  const SizedBox(width: 12),
                  Expanded(
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        _bone(width: 68, height: 22),
                        const SizedBox(height: 6),
                        _bone(width: 64, height: 10),
                      ],
                    ),
                  ),
                ],
              ),
              const SizedBox(height: 16),
              Row(
                children: [
                  Expanded(flex: 3, child: _bone(height: 26, radius: 999)),
                  const SizedBox(width: 6),
                  Expanded(flex: 3, child: _bone(height: 26, radius: 999)),
                  const SizedBox(width: 6),
                  Expanded(flex: 4, child: _bone(height: 26, radius: 999)),
                ],
              ),
            ],
          ),
        ),
        const SizedBox(height: 14),

        // 3. Revenue Chart Card skeleton
        GlassCard(
          padding: const EdgeInsets.all(18),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Row(
                mainAxisAlignment: MainAxisAlignment.spaceBetween,
                children: [
                  _bone(width: 130, height: 12),
                  _bone(width: 96, height: 22, radius: 999),
                ],
              ),
              const SizedBox(height: 10),
              _bone(width: 180, height: 28),
              const SizedBox(height: 20),
              SizedBox(
                height: 112,
                child: Row(
                  crossAxisAlignment: CrossAxisAlignment.end,
                  children: List.generate(7, (i) {
                    const heights = [40.0, 58.0, 48.0, 74.0, 52.0, 82.0, 64.0];
                    return Expanded(
                      child: Column(
                        mainAxisAlignment: MainAxisAlignment.end,
                        children: [
                          _bone(width: 18, height: heights[i % heights.length], radius: 999),
                          const SizedBox(height: 6),
                          _bone(width: 22, height: 10),
                        ],
                      ),
                    );
                  }),
                ),
              ),
              const SizedBox(height: 14),
              _bone(height: 46, radius: 16),
            ],
          ),
        ),
        const SizedBox(height: 14),

        // 4. Two-column Radial & Stock health skeleton
        Row(
          children: [
            Expanded(
              child: GlassCard(
                padding: const EdgeInsets.all(15),
                child: Column(
                  children: [
                    _bone(width: 92, height: 14),
                    const SizedBox(height: 16),
                    _bone(width: 104, height: 104, radius: 999),
                    const SizedBox(height: 12),
                    _bone(width: 78, height: 12),
                  ],
                ),
              ),
            ),
            const SizedBox(width: 12),
            Expanded(
              child: GlassCard(
                padding: const EdgeInsets.all(15),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    _bone(width: 100, height: 14),
                    const SizedBox(height: 16),
                    _bone(height: 30, radius: 11),
                    const SizedBox(height: 8),
                    _bone(height: 30, radius: 11),
                    const SizedBox(height: 8),
                    _bone(height: 30, radius: 11),
                  ],
                ),
              ),
            ),
          ],
        ),
        const SizedBox(height: 14),

        // 5. Obsidian quick actions skeleton
        GlassCard(
          variant: GlassCardVariant.obsidian,
          padding: const EdgeInsets.all(18),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              _bone(width: 180, height: 16, dark: true),
              const SizedBox(height: 14),
              _bone(height: 40, dark: true),
              const SizedBox(height: 10),
              _bone(height: 40, dark: true),
              const SizedBox(height: 10),
              _bone(height: 40, dark: true),
            ],
          ),
        ),
        const SizedBox(height: 18),

        // 6. Recent orders skeleton
        _bone(width: 140, height: 16),
        const SizedBox(height: 10),
        ...List.generate(
          3,
          (_) => Padding(
            padding: const EdgeInsets.only(bottom: 10),
            child: GlassCard(
              padding: const EdgeInsets.symmetric(horizontal: 15, vertical: 13),
              child: Row(
                children: [
                  _bone(width: 42, height: 42, radius: 13),
                  const SizedBox(width: 12),
                  Expanded(
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        _bone(width: 130, height: 14),
                        const SizedBox(height: 6),
                        _bone(width: 90, height: 11),
                      ],
                    ),
                  ),
                  const SizedBox(width: 8),
                  _bone(width: 72, height: 15),
                ],
              ),
            ),
          ),
        ),
      ],
    );
  }
}
