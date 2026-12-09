import 'package:flutter/material.dart';
import 'package:intl/intl.dart';
import '../../../core/constants/api_constants.dart';
import '../../../core/services/pdf_invoice_service.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../../../core/widgets/pdf_preview_screen.dart';
import '../../../data/models/product_model.dart';

void showPrintBarcodeDialog(BuildContext context, ProductModel product) {
  int copies = 6;
  showDialog(
    context: context,
    builder: (ctx) => StatefulBuilder(
      builder: (ctx, setDialogState) => AlertDialog(
        title: Row(
          children: [
            Container(
              width: 34,
              height: 34,
              decoration: const BoxDecoration(
                color: AppTheme.obsidian,
                shape: BoxShape.circle,
              ),
              child: const Icon(
                Icons.qr_code_2_rounded,
                color: AppTheme.solarGold,
                size: 18,
              ),
            ),
            const SizedBox(width: 10),
            const Expanded(
              child: Text('In tem mã vạch', style: TextStyle(fontSize: 17)),
            ),
          ],
        ),
        content: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(
              product.name,
              style: const TextStyle(
                fontWeight: FontWeight.w700,
                fontSize: 14,
                color: AppTheme.textPrimary,
              ),
            ),
            const SizedBox(height: 4),
            Text(
              'Mã SKU: ${product.sku}',
              style: AppTheme.numericStyle(
                fontSize: 12,
                fontWeight: FontWeight.w600,
                color: AppTheme.textSecondary,
              ),
            ),
            const SizedBox(height: 16),
            const Text(
              'Chọn số lượng tem cần in:',
              style: TextStyle(
                fontSize: 13,
                fontWeight: FontWeight.w600,
                color: AppTheme.textPrimary,
              ),
            ),
            const SizedBox(height: 10),
            Wrap(
              spacing: 8,
              runSpacing: 8,
              children: [3, 6, 12, 24].map((count) {
                final selected = copies == count;
                return GestureDetector(
                  onTap: () => setDialogState(() => copies = count),
                  child: Container(
                    padding: const EdgeInsets.symmetric(
                      horizontal: 14,
                      vertical: 8,
                    ),
                    decoration: BoxDecoration(
                      color: selected ? AppTheme.obsidian : Colors.white,
                      borderRadius: BorderRadius.circular(999),
                      border: Border.all(
                        color: selected ? AppTheme.obsidian : AppTheme.border,
                      ),
                    ),
                    child: Text(
                      '$count tem',
                      style: TextStyle(
                        fontSize: 12.5,
                        fontWeight: FontWeight.w700,
                        fontFeatures: AppTheme.tabularFigures,
                        color:
                            selected ? AppTheme.solarGold : AppTheme.textPrimary,
                      ),
                    ),
                  ),
                );
              }).toList(),
            ),
          ],
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(ctx),
            child: const Text('Hủy'),
          ),
          ElevatedButton.icon(
            onPressed: () {
              Navigator.pop(ctx);
              Navigator.push(
                context,
                MaterialPageRoute(
                  builder: (_) => PdfPreviewScreen(
                    title: 'Tem mã vạch: ${product.sku} ($copies tem)',
                    pdfFileName: 'Tem_barcode_${product.sku}.pdf',
                    buildPdf: () =>
                        PdfInvoiceService.generateProductBarcodeLabelsPdf(
                      products: [product],
                      copiesPerProduct: copies,
                    ),
                  ),
                ),
              );
            },
            icon: const Icon(
              Icons.print_rounded,
              size: 17,
              color: AppTheme.solarGold,
            ),
            label: const Text('Xem & In PDF'),
          ),
        ],
      ),
    ),
  );
}

class ProductCard extends StatelessWidget {
  final ProductModel product;
  final bool isAdmin;
  final NumberFormat currencyFormat;
  final VoidCallback onTap;
  final VoidCallback onPrintBarcode;
  final VoidCallback onDelete;
  final VoidCallback? onFacebookPost;

  const ProductCard({
    super.key,
    required this.product,
    required this.isAdmin,
    required this.currencyFormat,
    required this.onTap,
    required this.onPrintBarcode,
    required this.onDelete,
    this.onFacebookPost,
  });

  Widget _buildShelfLifeBadge() {
    final dateFormat = DateFormat('dd/MM/yyyy');
    if (product.hasExpiry) {
      if (product.isExpired) {
        final daysAgo = product.remainingExpiryDays?.abs() ?? 0;
        return GlassStatusPill(
          label:
              'ĐÃ HẾT HẠN (${daysAgo == 0 ? "Hôm nay" : "Quá $daysAgo ngày"})',
          tone: GlassPillTone.coral,
          icon: Icons.cancel_rounded,
        );
      } else if (product.isExpiringSoon) {
        return GlassStatusPill(
          label:
              'HSD: Còn ${product.remainingExpiryDays} ngày (${product.expiryDateTime != null ? dateFormat.format(product.expiryDateTime!) : ""})',
          tone: GlassPillTone.gold,
          icon: Icons.access_time_filled_rounded,
        );
      } else {
        return GlassStatusPill(
          label:
              'HSD: ${product.expiryDateTime != null ? dateFormat.format(product.expiryDateTime!) : ""}',
          tone: GlassPillTone.mint,
          icon: Icons.verified_outlined,
        );
      }
    } else {
      final days = product.daysInStock;
      final isStagnant = days > 180;
      final isOld = days > 60;
      return GlassStatusPill(
        label: isStagnant
            ? 'Tồn kho $days ngày (Ứ đọng)'
            : (isOld ? 'Tồn kho $days ngày (Tồn lâu)' : 'Đã lưu kho $days ngày'),
        tone: isStagnant
            ? GlassPillTone.coral
            : (isOld ? GlassPillTone.amber : GlassPillTone.frosted),
        icon: isStagnant
            ? Icons.warning_amber_rounded
            : (isOld ? Icons.hourglass_top_rounded : Icons.schedule_rounded),
      );
    }
  }

  Widget _buildInitialAvatar() {
    return Container(
      decoration: const BoxDecoration(
        gradient: AppTheme.primaryGradient,
      ),
      child: Center(
        child: Text(
          product.name.isNotEmpty
              ? product.name.substring(0, 1).toUpperCase()
              : 'P',
          style: const TextStyle(
            color: AppTheme.solarGold,
            fontSize: 22,
            fontWeight: FontWeight.w800,
          ),
        ),
      ),
    );
  }

  Widget _buildImagePlaceholder({double? progress}) {
    return Container(
      decoration: const BoxDecoration(
        gradient: LinearGradient(
          begin: Alignment.topLeft,
          end: Alignment.bottomRight,
          colors: [Color(0xFFF5F0E6), Color(0xFFE7DEC9)],
        ),
      ),
      child: Center(
        child: SizedBox(
          width: 22,
          height: 22,
          child: CircularProgressIndicator(
            value: progress,
            strokeWidth: 2,
            color: AppTheme.amberAccent,
            backgroundColor: Colors.white.withValues(alpha: 0.7),
          ),
        ),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final isLowStock = product.stockQuantity <= product.minStockLevel;
    final isOutOfStock = product.stockQuantity <= 0;

    return GlassCard(
      borderRadius: AppTheme.cardRadius,
      padding: const EdgeInsets.all(14),
      customBorderColor: isOutOfStock
          ? AppTheme.error.withValues(alpha: 0.45)
          : (isLowStock
              ? AppTheme.amberAccent.withValues(alpha: 0.48)
              : null),
      onTap: onTap,
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              // Crisp Rounded Product Thumbnail with Luxury Loading Placeholder
              Container(
                width: 60,
                height: 60,
                decoration: BoxDecoration(
                  color: AppTheme.surfaceVariant,
                  borderRadius: BorderRadius.circular(12),
                  border: Border.all(
                    color: AppTheme.border,
                    width: 1,
                  ),
                ),
                child: ClipRRect(
                  borderRadius: BorderRadius.circular(11),
                  child: (product.imageUrl != null &&
                          product.imageUrl!.isNotEmpty)
                      ? Image.network(
                          ApiConstants.resolveImageUrl(product.imageUrl),
                          fit: BoxFit.cover,
                          loadingBuilder: (context, child, loadingProgress) {
                            if (loadingProgress == null) return child;
                            final total = loadingProgress.expectedTotalBytes;
                            final progress = total != null && total > 0
                                ? loadingProgress.cumulativeBytesLoaded / total
                                : null;
                            return _buildImagePlaceholder(progress: progress);
                          },
                          errorBuilder: (_, _, _) => _buildInitialAvatar(),
                        )
                      : _buildInitialAvatar(),
                ),
              ),
              const SizedBox(width: 12),

              // Product Name & Clean SKU Pill (never overlapped by badges)
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      product.name,
                      style: const TextStyle(
                        fontWeight: FontWeight.w700,
                        fontSize: 15,
                        color: AppTheme.textPrimary,
                        height: 1.28,
                      ),
                      maxLines: 2,
                      overflow: TextOverflow.ellipsis,
                    ),
                    const SizedBox(height: 6),
                    Container(
                      padding: const EdgeInsets.symmetric(
                        horizontal: 8,
                        vertical: 3,
                      ),
                      decoration: BoxDecoration(
                        color: AppTheme.warmSurface,
                        borderRadius: BorderRadius.circular(6),
                        border: Border.all(color: AppTheme.border),
                      ),
                      child: Text(
                        'SKU: ${product.sku}',
                        style: AppTheme.numericStyle(
                          fontSize: 11,
                          fontWeight: FontWeight.w700,
                          color: AppTheme.textSecondary,
                        ),
                        maxLines: 1,
                        overflow: TextOverflow.ellipsis,
                      ),
                    ),
                  ],
                ),
              ),
              const SizedBox(width: 8),

              // Action Cluster (QR Print & Admin Delete)
              Row(
                mainAxisSize: MainAxisSize.min,
                children: [
                  GlassCircleButton(
                    size: 34,
                    icon: Icons.qr_code_2_rounded,
                    tooltip: 'In tem mã vạch',
                    onTap: onPrintBarcode,
                  ),
                  if (isAdmin) ...[
                    const SizedBox(width: 6),
                    GlassCircleButton(
                      size: 34,
                      icon: Icons.delete_outline_rounded,
                      iconColor: AppTheme.error,
                      tooltip: 'Xóa sản phẩm',
                      onTap: onDelete,
                    ),
                  ],
                ],
              ),
            ],
          ),

          const SizedBox(height: 10),

          // Shelf-life / Stock Age Pill given full horizontal room
          Wrap(
            spacing: 6,
            runSpacing: 6,
            children: [
              _buildShelfLifeBadge(),
            ],
          ),

          const SizedBox(height: 10),

          // Inner Editorial Price + Profit Margin + Stock Capsule
          Container(
            decoration: BoxDecoration(
              color: AppTheme.warmSurface,
              borderRadius: BorderRadius.circular(12),
              border: Border.all(color: AppTheme.borderSubtle),
            ),
            padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 10),
            child: Row(
              children: [
                Expanded(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Row(
                        children: [
                          Flexible(
                            child: FittedBox(
                              fit: BoxFit.scaleDown,
                              alignment: Alignment.centerLeft,
                              child: Text(
                                '${currencyFormat.format(product.price)}đ',
                                style: AppTheme.numericStyle(
                                  fontSize: 16.5,
                                  fontWeight: FontWeight.w800,
                                  color: AppTheme.textPrimary,
                                ),
                              ),
                            ),
                          ),
                          const SizedBox(width: 6),
                          GlassStatusPill(
                            label:
                                'Lãi +${product.profitMarginPercent.toStringAsFixed(0)}%',
                            tone: GlassPillTone.mint,
                          ),
                        ],
                      ),
                      const SizedBox(height: 2),
                      Text(
                        'Giá vốn: ${currencyFormat.format(product.costPrice)}đ',
                        style: AppTheme.numericStyle(
                          fontSize: 11,
                          fontWeight: FontWeight.w500,
                          color: AppTheme.textSecondary,
                        ),
                        maxLines: 1,
                        overflow: TextOverflow.ellipsis,
                      ),
                    ],
                  ),
                ),
                const SizedBox(width: 8),
                GlassStatusPill(
                  label: isOutOfStock
                      ? 'Hết hàng'
                      : (isLowStock
                          ? 'Tồn: ${product.stockQuantity} (Min: ${product.minStockLevel})'
                          : 'Tồn: ${product.stockQuantity}'),
                  tone: isOutOfStock
                      ? GlassPillTone.coral
                      : (isLowStock ? GlassPillTone.gold : GlassPillTone.obsidian),
                ),
              ],
            ),
          ),
          if (onFacebookPost != null) ...[
            const SizedBox(height: 8),
            SizedBox(
              width: double.infinity,
              child: OutlinedButton.icon(
                key: Key('product_fb_post_btn_${product.id}'),
                style: OutlinedButton.styleFrom(
                  foregroundColor: const Color(0xFF1877F2),
                  side: BorderSide(
                    color: const Color(0xFF1877F2).withValues(alpha: 0.35),
                  ),
                  backgroundColor:
                      const Color(0xFF1877F2).withValues(alpha: 0.06),
                  padding: const EdgeInsets.symmetric(
                    horizontal: 10,
                    vertical: 7,
                  ),
                  shape: RoundedRectangleBorder(
                    borderRadius: BorderRadius.circular(10),
                  ),
                ),
                onPressed: onFacebookPost,
                icon: const Icon(Icons.facebook_rounded, size: 17),
                label: const Text(
                  'AI Soạn & Đăng Facebook',
                  maxLines: 1,
                  overflow: TextOverflow.ellipsis,
                  style: TextStyle(
                    fontSize: 12,
                    fontWeight: FontWeight.w700,
                  ),
                ),
              ),
            ),
          ],
        ],
      ),
    );
  }
}
