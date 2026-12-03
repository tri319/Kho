import 'package:flutter/material.dart';
import 'package:intl/intl.dart';
import '../../../core/services/pdf_invoice_service.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../../../core/widgets/pdf_preview_screen.dart';
import '../../../data/models/inventory_voucher_model.dart';
import '../screens/voucher_detail_screen.dart';

class InventoryVoucherCard extends StatelessWidget {
  final InventoryVoucherModel voucher;
  final DateFormat dateFormat;
  final NumberFormat currencyFormat;

  const InventoryVoucherCard({
    super.key,
    required this.voucher,
    required this.dateFormat,
    required this.currencyFormat,
  });

  @override
  Widget build(BuildContext context) {
    final v = voucher;
    final isIn = v.type == 'IN';
    final isOut = v.type == 'OUT';

    final IconData iconData;
    final GlassPillTone pillTone;
    final Color accentColor;
    final Color softBgColor;
    final Color borderTint;
    final String typeText;
    final String quantityPrefix;

    if (isIn) {
      // Phiếu Nhập: tông Xanh ngọc Emerald
      iconData = Icons.south_west_rounded;
      pillTone = GlassPillTone.mint;
      accentColor = AppTheme.emerald;
      softBgColor = AppTheme.emeraldLight;
      borderTint = AppTheme.emerald.withValues(alpha: 0.35);
      typeText = 'Phiếu Nhập';
      quantityPrefix = '+';
    } else if (isOut) {
      // Phiếu Xuất: tông Xanh dương / Hổ phách
      iconData = Icons.north_east_rounded;
      pillTone = GlassPillTone.blue;
      accentColor = AppTheme.info;
      softBgColor = AppTheme.infoLight;
      borderTint = AppTheme.info.withValues(alpha: 0.32);
      typeText = 'Phiếu Xuất';
      quantityPrefix = '-';
    } else {
      // Kiểm kê: Obsidian
      iconData = Icons.tune_rounded;
      pillTone = GlassPillTone.obsidian;
      accentColor = AppTheme.obsidian;
      softBgColor = AppTheme.surfaceVariant;
      borderTint = AppTheme.border;
      typeText = 'Kiểm kê';
      quantityPrefix = v.totalQuantity >= 0 ? '+' : '';
    }

    DateTime parsedDate;
    try {
      parsedDate = DateTime.parse(v.voucherDate).toLocal();
    } catch (_) {
      parsedDate = DateTime.now();
    }

    final firstItemName = v.items.isNotEmpty
        ? (v.items.first.productName ?? 'Sản phẩm #${v.items.first.productId}')
        : 'Chưa có mặt hàng';
    final summaryTitle = v.items.length > 1
        ? '$firstItemName (+${v.items.length - 1} món)'
        : firstItemName;

    return GlassCard(
      borderRadius: AppTheme.cardRadius,
      customBorderColor: borderTint,
      padding: const EdgeInsets.all(14),
      onTap: () {
        Navigator.push(
          context,
          MaterialPageRoute(builder: (_) => VoucherDetailScreen(voucher: v)),
        );
      },
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              // Distinct Type Gradient Badge (Emerald for IN, Blue/Amber for OUT, Obsidian for ADJUST)
              Container(
                width: 44,
                height: 44,
                decoration: BoxDecoration(
                  gradient: isIn
                      ? AppTheme.successGradient
                      : (isOut
                          ? const LinearGradient(
                              begin: Alignment.topLeft,
                              end: Alignment.bottomRight,
                              colors: [Color(0xFF2563EB), Color(0xFF1D4ED8)],
                            )
                          : AppTheme.primaryGradient),
                  borderRadius: BorderRadius.circular(12),
                  boxShadow: [
                    BoxShadow(
                      color: accentColor.withValues(alpha: 0.22),
                      blurRadius: 8,
                      offset: const Offset(0, 3),
                    ),
                  ],
                ),
                child: Icon(
                  iconData,
                  color: isOut
                      ? const Color(0xFFFDE047)
                      : (isIn ? Colors.white : AppTheme.solarGold),
                  size: 21,
                ),
              ),
              const SizedBox(width: 12),

              // Voucher Meta + Prominent Code Badge + Partner Info
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Wrap(
                      spacing: 6,
                      runSpacing: 4,
                      crossAxisAlignment: WrapCrossAlignment.center,
                      children: [
                        GlassStatusPill(label: typeText, tone: pillTone),
                        Container(
                          padding: const EdgeInsets.symmetric(
                            horizontal: 8,
                            vertical: 3,
                          ),
                          decoration: BoxDecoration(
                            color: isOut ? AppTheme.amberSoft : softBgColor,
                            borderRadius: BorderRadius.circular(6),
                            border: Border.all(
                              color: isOut
                                  ? AppTheme.amberAccent.withValues(alpha: 0.45)
                                  : accentColor.withValues(alpha: 0.3),
                            ),
                          ),
                          child: Text(
                            '#${v.displayNumber}',
                            style: AppTheme.numericStyle(
                              fontSize: 11.5,
                              fontWeight: FontWeight.w800,
                              color: isOut ? AppTheme.warning : accentColor,
                            ),
                            maxLines: 1,
                            overflow: TextOverflow.ellipsis,
                          ),
                        ),
                      ],
                    ),
                    const SizedBox(height: 6),
                    Text(
                      summaryTitle,
                      style: const TextStyle(
                        fontWeight: FontWeight.w700,
                        fontSize: 14.5,
                        color: AppTheme.textPrimary,
                        height: 1.25,
                      ),
                      maxLines: 2,
                      overflow: TextOverflow.ellipsis,
                    ),
                    const SizedBox(height: 3),
                    Text(
                      '${v.warehouseName ?? 'Kho chính'}${v.displayPartner.isNotEmpty ? ' • ${v.displayPartner}' : ''}',
                      style: TextStyle(
                        fontSize: 12,
                        color: accentColor,
                        fontWeight: FontWeight.w600,
                      ),
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                    ),
                    const SizedBox(height: 2),
                    Text(
                      'Thủ kho: ${v.warehouseKeeperName ?? v.createdByName ?? 'Hệ thống'}',
                      style: const TextStyle(
                        fontSize: 11.5,
                        color: AppTheme.textSecondary,
                      ),
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                    ),
                  ],
                ),
              ),
              const SizedBox(width: 8),

              // Right Tabular Quantity + Value + Date
              Column(
                crossAxisAlignment: CrossAxisAlignment.end,
                children: [
                  Container(
                    padding: const EdgeInsets.symmetric(
                      horizontal: 10,
                      vertical: 4,
                    ),
                    decoration: BoxDecoration(
                      color: softBgColor,
                      borderRadius: BorderRadius.circular(999),
                      border: Border.all(
                        color: accentColor.withValues(alpha: 0.25),
                      ),
                    ),
                    child: Text(
                      '$quantityPrefix${v.totalQuantity}',
                      style: AppTheme.numericStyle(
                        color: accentColor,
                        fontSize: 14,
                        fontWeight: FontWeight.w800,
                      ),
                    ),
                  ),
                  const SizedBox(height: 5),
                  Text(
                    '${currencyFormat.format(v.totalAmount)} đ',
                    style: AppTheme.numericStyle(
                      fontWeight: FontWeight.w800,
                      fontSize: 13,
                      color: AppTheme.textPrimary,
                    ),
                  ),
                  const SizedBox(height: 2),
                  Text(
                    dateFormat.format(parsedDate),
                    style: AppTheme.numericStyle(
                      color: AppTheme.textTertiary,
                      fontSize: 10.5,
                      fontWeight: FontWeight.w500,
                    ),
                  ),
                ],
              ),
            ],
          ),

          const SizedBox(height: 10),
          const Divider(height: 1),
          const SizedBox(height: 8),

          Row(
            children: [
              if (v.note != null && v.note!.isNotEmpty)
                Expanded(
                  child: Text(
                    v.note!,
                    style: const TextStyle(
                      fontSize: 11.5,
                      color: AppTheme.textSecondary,
                      fontStyle: FontStyle.italic,
                    ),
                    maxLines: 1,
                    overflow: TextOverflow.ellipsis,
                  ),
                )
              else
                const Spacer(),
              const SizedBox(width: 8),
              TextButton.icon(
                style: TextButton.styleFrom(
                  foregroundColor: AppTheme.obsidian,
                  backgroundColor: AppTheme.warmSurface,
                  padding: const EdgeInsets.symmetric(
                    horizontal: 10,
                    vertical: 5,
                  ),
                  minimumSize: Size.zero,
                  tapTargetSize: MaterialTapTargetSize.shrinkWrap,
                ),
                onPressed: () {
                  Navigator.push(
                    context,
                    MaterialPageRoute(
                      builder: (_) => PdfPreviewScreen(
                        title: '$typeText #${v.displayNumber}',
                        pdfFileName: 'Phieu_${v.type}_${v.displayNumber}.pdf',
                        buildPdf: () =>
                            PdfInvoiceService.generateInventoryVoucherPdf(
                          voucher: v,
                        ),
                      ),
                    ),
                  );
                },
                icon: const Icon(Icons.print_rounded, size: 15),
                label: const Text(
                  'In PDF',
                  style: TextStyle(fontSize: 12, fontWeight: FontWeight.w700),
                ),
              ),
            ],
          ),
        ],
      ),
    );
  }
}
