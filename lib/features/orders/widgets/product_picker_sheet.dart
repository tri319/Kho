import 'dart:ui';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:intl/intl.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../../../data/models/product_model.dart';
import '../../products/providers/product_provider.dart';

void showProductPickerSheet({
  required BuildContext context,
  required NumberFormat currencyFormat,
  required ValueChanged<ProductModel> onProductSelected,
}) {
  showModalBottomSheet(
    context: context,
    isScrollControlled: true,
    backgroundColor: Colors.transparent,
    builder: (ctx) {
      return DraggableScrollableSheet(
        expand: false,
        initialChildSize: 0.65,
        maxChildSize: 0.9,
        builder: (_, controller) {
          return Consumer(
            builder: (_, ref, _) {
              final asyncProducts = ref.watch(productListProvider);

              return ClipRRect(
                borderRadius: const BorderRadius.vertical(top: Radius.circular(28)),
                child: BackdropFilter(
                  filter: ImageFilter.blur(sigmaX: 20, sigmaY: 20),
                  child: Container(
                    decoration: BoxDecoration(
                      gradient: LinearGradient(
                        begin: Alignment.topCenter,
                        end: Alignment.bottomCenter,
                        colors: [
                          const Color(0xFFFAF6F0).withValues(alpha: 0.94),
                          const Color(0xFFEBE1D3).withValues(alpha: 0.92),
                        ],
                      ),
                      border: Border.all(color: Colors.white, width: 1.2),
                    ),
                    child: asyncProducts.when(
                      loading: () => const Center(child: CircularProgressIndicator()),
                      error: (_, _) => Padding(
                        padding: const EdgeInsets.all(24.0),
                        child: Center(
                          child: Column(
                            mainAxisSize: MainAxisSize.min,
                            children: [
                              const Icon(Icons.wifi_off_rounded, color: AppTheme.error, size: 36),
                              const SizedBox(height: 8),
                              const Text(
                                'Lỗi kết nối máy chủ khi tải sản phẩm',
                                textAlign: TextAlign.center,
                                style: TextStyle(color: AppTheme.error),
                              ),
                              const SizedBox(height: 8),
                              ElevatedButton(
                                onPressed: () => ref.invalidate(productListProvider),
                                child: const Text('Thử lại'),
                              ),
                            ],
                          ),
                        ),
                      ),
                      data: (products) {
                        final availableProducts = products.where((p) => p.stockQuantity > 0).toList();
                        if (availableProducts.isEmpty) {
                          return const Center(child: Text('Không có sản phẩm nào còn hàng.'));
                        }

                        return Column(
                          children: [
                            const SizedBox(height: 12),
                            Container(
                              width: 40,
                              height: 4,
                              decoration: BoxDecoration(
                                color: AppTheme.textTertiary.withValues(alpha: 0.5),
                                borderRadius: BorderRadius.circular(999),
                              ),
                            ),
                            const Padding(
                              padding: EdgeInsets.all(16.0),
                              child: Text(
                                'Chọn sản phẩm thêm vào đơn',
                                style: TextStyle(
                                  fontSize: 17,
                                  fontWeight: FontWeight.w800,
                                  color: AppTheme.textPrimary,
                                ),
                              ),
                            ),
                            Expanded(
                              child: ListView.separated(
                                controller: controller,
                                padding: const EdgeInsets.fromLTRB(14, 0, 14, 24),
                                itemCount: availableProducts.length,
                                separatorBuilder: (_, _) => const SizedBox(height: 8),
                                itemBuilder: (_, index) {
                                  final p = availableProducts[index];
                                  return GlassCard(
                                    variant: GlassCardVariant.milky,
                                    borderRadius: 16,
                                    padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 10),
                                    onTap: () {
                                      onProductSelected(p);
                                      Navigator.pop(ctx);
                                    },
                                    child: Row(
                                      children: [
                                        Container(
                                          width: 40,
                                          height: 40,
                                          decoration: const BoxDecoration(
                                            color: AppTheme.obsidian,
                                            shape: BoxShape.circle,
                                          ),
                                          child: Center(
                                            child: Text(
                                              p.name.isNotEmpty ? p.name.substring(0, 1).toUpperCase() : 'P',
                                              style: const TextStyle(
                                                color: AppTheme.solarGold,
                                                fontWeight: FontWeight.w800,
                                              ),
                                            ),
                                          ),
                                        ),
                                        const SizedBox(width: 12),
                                        Expanded(
                                          child: Column(
                                            crossAxisAlignment: CrossAxisAlignment.start,
                                            children: [
                                              Text(
                                                p.name,
                                                style: const TextStyle(
                                                  fontWeight: FontWeight.w700,
                                                  fontSize: 14,
                                                  color: AppTheme.textPrimary,
                                                ),
                                                maxLines: 1,
                                                overflow: TextOverflow.ellipsis,
                                              ),
                                              Text(
                                                '${currencyFormat.format(p.price)}đ • Tồn: ${p.stockQuantity}',
                                                style: const TextStyle(
                                                  fontSize: 12,
                                                  color: AppTheme.textSecondary,
                                                ),
                                              ),
                                            ],
                                          ),
                                        ),
                                        Container(
                                          width: 32,
                                          height: 32,
                                          decoration: const BoxDecoration(
                                            color: AppTheme.solarGold,
                                            shape: BoxShape.circle,
                                          ),
                                          child: const Icon(
                                            Icons.add_rounded,
                                            color: AppTheme.obsidian,
                                            size: 18,
                                          ),
                                        ),
                                      ],
                                    ),
                                  );
                                },
                              ),
                            ),
                          ],
                        );
                      },
                    ),
                  ),
                ),
              );
            },
          );
        },
      );
    },
  );
}
