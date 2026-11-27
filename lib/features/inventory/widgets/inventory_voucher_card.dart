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
    IconData iconData;
    GlassPillTone pillTone;
    Color qtyColor;
    String typeText;
    String quantityPrefix;

    if (v.type == 'IN') {
      iconData = Icons.south_west_rounded;
      pillTone = GlassPillTone.mint;
      qtyColor = AppTheme.success;
      typeText = 'Phiếu Nhập';
      quantityPrefix = '+';
    } else if (v.type == 'OUT') {
      iconData = Icons.north_east_rounded;
      pillTone = GlassPillTone.gold;
      qtyColor = AppTheme.warning;
      typeText = 'Phiếu Xuất';
      quantityPrefix = '-';
    } else {
      iconData = Icons.tune_rounded;
      pillTone = GlassPillTone.obsidian;
      qtyColor = AppTheme.obsidian;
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
    final summaryTitle = v.items.length > 1 ? '$firstItemName (+${v.items.length - 1} món)' : firstItemName;

    return GlassCard(
      padding: const EdgeInsets.all(14),
      onTap: () {
        Navigator.push(context, MaterialPageRoute(builder: (_) => VoucherDetailScreen(voucher: v)));
      },
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Container(
                width: 44,
                height: 44,
                decoration: BoxDecoration(
                  color: v.type == 'OUT' ? AppTheme.solarGold : AppTheme.obsidian,
                  borderRadius: BorderRadius.circular(14),
                ),
                child: Icon(
                  iconData,
                  color: v.type == 'OUT' ? AppTheme.obsidian : AppTheme.solarGold,
                  size: 21,
                ),
              ),
              const SizedBox(width: 12),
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
                          padding: const EdgeInsets.symmetric(horizontal: 7, vertical: 2),
                          decoration: BoxDecoration(
                            color: const Color(0xFFD92D20).withValues(alpha: 0.1),
                            borderRadius: BorderRadius.circular(6),
                          ),
                          child: Text(
                            'Số: ${v.displayNumber}',
                            style: const TextStyle(fontSize: 11, color: Color(0xFFD92D20), fontWeight: FontWeight.w800),
                            maxLines: 1,
                            overflow: TextOverflow.ellipsis,
                          ),
                        ),
                      ],
                    ),
                    const SizedBox(height: 6),
                    Text(
                      summaryTitle,
                      style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 14.5, color: AppTheme.textPrimary),
                      maxLines: 2,
                      overflow: TextOverflow.ellipsis,
                    ),
                    const SizedBox(height: 3),
                    Text(
                      '${v.warehouseName ?? 'Kho chính'}${v.displayPartner.isNotEmpty ? ' • ${v.displayPartner}' : ''}',
                      style: const TextStyle(fontSize: 12, color: AppTheme.success, fontWeight: FontWeight.w600),
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                    ),
                    const SizedBox(height: 2),
                    Text(
                      'Thủ kho: ${v.warehouseKeeperName ?? v.createdByName ?? 'Hệ thống'}',
                      style: const TextStyle(fontSize: 11.5, color: AppTheme.textSecondary),
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                    ),
                  ],
                ),
              ),
              const SizedBox(width: 8),
              Column(
                crossAxisAlignment: CrossAxisAlignment.end,
                children: [
                  Container(
                    padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 4),
                    decoration: BoxDecoration(
                      color: Colors.white.withValues(alpha: 0.85),
                      borderRadius: BorderRadius.circular(999),
                    ),
                    child: Text(
                      '$quantityPrefix${v.totalQuantity}',
                      style: TextStyle(color: qtyColor, fontSize: 14.5, fontWeight: FontWeight.w800),
                    ),
                  ),
                  const SizedBox(height: 4),
                  Text(
                    '${currencyFormat.format(v.totalAmount)} đ',
                    style: const TextStyle(fontWeight: FontWeight.w800, fontSize: 12.5, color: AppTheme.obsidian),
                  ),
                  const SizedBox(height: 2),
                  Text(dateFormat.format(parsedDate), style: const TextStyle(color: AppTheme.textTertiary, fontSize: 10.5)),
                ],
              ),
            ],
          ),
          const SizedBox(height: 10),
          Row(
            children: [
              if (v.note != null && v.note!.isNotEmpty)
                Expanded(
                  child: Text(
                    v.note!,
                    style: const TextStyle(fontSize: 11.5, color: AppTheme.textSecondary, fontStyle: FontStyle.italic),
                    maxLines: 1,
                    overflow: TextOverflow.ellipsis,
                  ),
                )
              else
                const Spacer(),
              const SizedBox(width: 8),
              TextButton.icon(
                style: TextButton.styleFrom(
                  padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 4),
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
                        buildPdf: () => PdfInvoiceService.generateInventoryVoucherPdf(voucher: v),
                      ),
                    ),
                  );
                },
                icon: const Icon(Icons.print_rounded, size: 15),
                label: const Text('In PDF', style: TextStyle(fontSize: 12)),
              ),
            ],
          ),
        ],
      ),
    );
  }
}
