import 'package:flutter/material.dart';
import 'package:intl/intl.dart';
import 'package:printing/printing.dart';
import '../../../core/services/pdf_invoice_service.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../../../core/widgets/pdf_preview_screen.dart';
import '../../../data/models/inventory_voucher_model.dart';

class VoucherDetailScreen extends StatelessWidget {
  final InventoryVoucherModel voucher;

  const VoucherDetailScreen({super.key, required this.voucher});

  @override
  Widget build(BuildContext context) {
    final currencyFmt = NumberFormat('#,###', 'vi_VN');
    final timeFmt = DateFormat('HH:mm');

    DateTime vDate;
    try {
      vDate = DateTime.parse(voucher.voucherDate).toLocal();
    } catch (_) {
      vDate = DateTime.now();
    }

    final day = vDate.day.toString().padLeft(2, '0');
    final month = vDate.month.toString().padLeft(2, '0');
    final year = vDate.year.toString();

    String title = 'PHIẾU NHẬP KHO';
    String partnerLabel = 'Nhà cung cấp';
    String warehouseLabel = 'Nhập tại kho';
    if (voucher.type == 'OUT') {
      title = 'PHIẾU XUẤT KHO';
      partnerLabel = 'Khách hàng / Nơi nhận';
      warehouseLabel = 'Xuất tại kho';
    } else if (voucher.type == 'ADJUST') {
      title = 'PHIẾU KIỂM KÊ KHO';
      partnerLabel = 'Bộ phận / Đối tượng';
      warehouseLabel = 'Kiểm kê tại kho';
    }

    final partnerText = voucher.displayPartner.isNotEmpty
        ? voucher.displayPartner
        : '---';
    final warehouseText = (voucher.warehouseName ?? '').isNotEmpty
        ? voucher.warehouseName!
        : 'Kho chính';
    final receiverText = (voucher.receiverName ?? '').isNotEmpty
        ? voucher.receiverName!
        : (voucher.type == 'IN'
            ? (voucher.warehouseKeeperName ?? voucher.createdByName ?? '---')
            : partnerText);

    return GlassSubPageScaffold(
      title: '$title • ${voucher.displayNumber}',
      subtitle: 'Ngày $day/$month/$year',
      actions: [
        GlassCircleButton(
          size: 38,
          icon: Icons.share_outlined,
          tooltip: 'Chia sẻ PDF',
          onTap: () async {
            final bytes = await PdfInvoiceService.generateInventoryVoucherPdf(voucher: voucher);
            await Printing.sharePdf(
              bytes: bytes,
              filename: 'Phieu_${voucher.type}_${voucher.displayNumber}.pdf',
            );
          },
        ),
        const SizedBox(width: 8),
        GlassCircleButton(
          size: 38,
          isDark: true,
          icon: Icons.print_rounded,
          iconColor: AppTheme.solarGold,
          tooltip: 'Xem & In PDF',
          onTap: () {
            Navigator.push(
              context,
              MaterialPageRoute(
                builder: (_) => PdfPreviewScreen(
                  title: '$title #${voucher.displayNumber}',
                  pdfFileName: 'Phieu_${voucher.type}_${voucher.displayNumber}.pdf',
                  buildPdf: () => PdfInvoiceService.generateInventoryVoucherPdf(voucher: voucher),
                ),
              ),
            );
          },
        ),
      ],
      body: SingleChildScrollView(
        padding: const EdgeInsets.fromLTRB(12, 8, 12, 28),
        child: Column(
          children: [
            // BẢN MẪU CHỨNG TỪ TRỰC QUAN
            Container(
              width: double.infinity,
              padding: const EdgeInsets.all(16),
              decoration: BoxDecoration(
                color: Colors.white,
                borderRadius: BorderRadius.circular(18),
                border: Border.all(color: Colors.grey.shade300),
                boxShadow: [
                  BoxShadow(
                    color: Colors.black.withValues(alpha: 0.06),
                    blurRadius: 12,
                    offset: const Offset(0, 4),
                  ),
                ],
              ),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  // Header đơn vị & Số phiếu đỏ
                  Row(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      const Expanded(
                        flex: 6,
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Text(
                              'KHO HÀNG THÔNG MINH KHO-PRO',
                              style: TextStyle(fontSize: 11.5, fontWeight: FontWeight.w800),
                            ),
                            SizedBox(height: 2),
                            Text('Địa chỉ: 720A Điện Biên Phủ, TP. HCM', style: TextStyle(fontSize: 10)),
                            Text('ĐT: 028.3899.6831 • Hotline: 0909 123 456', style: TextStyle(fontSize: 10)),
                          ],
                        ),
                      ),
                      Expanded(
                        flex: 4,
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.end,
                          children: [
                            RichText(
                              text: TextSpan(
                                style: const TextStyle(color: Colors.black, fontSize: 12),
                                children: [
                                  const TextSpan(text: 'Số: ', style: TextStyle(fontWeight: FontWeight.w700)),
                                  TextSpan(
                                    text: voucher.displayNumber,
                                    style: const TextStyle(
                                      color: Color(0xFFD92D20),
                                      fontWeight: FontWeight.w900,
                                      fontSize: 15,
                                    ),
                                  ),
                                ],
                              ),
                            ),
                          ],
                        ),
                      ),
                    ],
                  ),
                  const SizedBox(height: 12),
                  Center(
                    child: Column(
                      children: [
                        Text(
                          title,
                          style: const TextStyle(
                            fontSize: 18,
                            fontWeight: FontWeight.w900,
                            letterSpacing: 0.5,
                          ),
                        ),
                        const SizedBox(height: 3),
                        Text(
                          'Ngày $day tháng $month năm $year',
                          style: const TextStyle(fontSize: 12, fontStyle: FontStyle.italic),
                        ),
                      ],
                    ),
                  ),
                  const Divider(height: 20, thickness: 1),

                  // Khối thông tin
                  _infoLine('$partnerLabel:', partnerText),
                  const SizedBox(height: 6),
                  Row(
                    children: [
                      Expanded(child: _infoLine('$warehouseLabel:', warehouseText)),
                      const SizedBox(width: 8),
                      Expanded(child: _infoLine('Người nhận:', receiverText)),
                    ],
                  ),
                  if (voucher.note != null && voucher.note!.isNotEmpty) ...[
                    const SizedBox(height: 6),
                    _infoLine('Ghi chú:', voucher.note!),
                  ],
                  const SizedBox(height: 14),

                  // Bảng chi tiết 7 cột (hỗ trợ cuộn ngang trên màn hình nhỏ)
                  SingleChildScrollView(
                    scrollDirection: Axis.horizontal,
                    child: Table(
                      border: TableBorder.all(color: Colors.black87, width: 0.8),
                      columnWidths: const {
                        0: FixedColumnWidth(48),
                        1: FixedColumnWidth(160),
                        2: FixedColumnWidth(48),
                        3: FixedColumnWidth(42),
                        4: FixedColumnWidth(84),
                        5: FixedColumnWidth(96),
                        6: FixedColumnWidth(110),
                      },
                      children: [
                        TableRow(
                          decoration: BoxDecoration(color: Colors.grey.shade200),
                          children: [
                            _th('GIỜ'),
                            _th('TÊN HÀNG'),
                            _th('ĐVT'),
                            _th('SL'),
                            _th('ĐƠN GIÁ'),
                            _th('THÀNH TIỀN'),
                            _th('GHI CHÚ'),
                          ],
                        ),
                        ...voucher.items.map((item) {
                          DateTime dt;
                          try {
                            dt = DateTime.parse(item.transactionDate).toLocal();
                          } catch (_) {
                            dt = vDate;
                          }
                          final lineTotal = item.lineTotal > 0
                              ? item.lineTotal
                              : item.quantity.abs() * item.unitPrice;
                          return TableRow(
                            children: [
                              _td(timeFmt.format(dt), align: TextAlign.center),
                              _td(item.productName ?? 'SP #${item.productId}', bold: true),
                              _td(item.unit ?? 'Cái', align: TextAlign.center),
                              _td('${item.quantity}', align: TextAlign.center, bold: true),
                              _td(currencyFmt.format(item.unitPrice), align: TextAlign.right),
                              _td(currencyFmt.format(lineTotal), align: TextAlign.right, bold: true),
                              _td(item.note ?? ''),
                            ],
                          );
                        }),
                        TableRow(
                          decoration: BoxDecoration(color: Colors.grey.shade100),
                          children: [
                            _td('TỔNG:', align: TextAlign.center, bold: true),
                            _td('(${voucher.items.length} mặt hàng)'),
                            _td(''),
                            _td('${voucher.totalQuantity}', align: TextAlign.center, bold: true),
                            _td(''),
                            _td(
                              currencyFmt.format(voucher.totalAmount),
                              align: TextAlign.right,
                              bold: true,
                              color: const Color(0xFFD92D20),
                            ),
                            _td(''),
                          ],
                        ),
                      ],
                    ),
                  ),

                  const SizedBox(height: 18),
                  // 5 ô chữ ký
                  Row(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      _signBox('Người giao', voucher.delivererName),
                      _signBox('Thủ kho', voucher.warehouseKeeperName ?? voucher.createdByName),
                      _signBox('Người nhận', voucher.receiverName),
                      _signBox('Kế toán', voucher.accountantName),
                      _signBox('Quản lý', voucher.managerName),
                    ],
                  ),
                ],
              ),
            ),

            const SizedBox(height: 16),
            SizedBox(
              width: double.infinity,
              child: ElevatedButton.icon(
                onPressed: () {
                  Navigator.push(
                    context,
                    MaterialPageRoute(
                      builder: (_) => PdfPreviewScreen(
                        title: '$title #${voucher.displayNumber}',
                        pdfFileName: 'Phieu_${voucher.type}_${voucher.displayNumber}.pdf',
                        buildPdf: () => PdfInvoiceService.generateInventoryVoucherPdf(voucher: voucher),
                      ),
                    ),
                  );
                },
                style: ElevatedButton.styleFrom(
                  padding: const EdgeInsets.symmetric(vertical: 14),
                ),
                icon: const Icon(Icons.picture_as_pdf_rounded, color: AppTheme.solarGold),
                label: const Text(
                  'Xem & In Bản PDF Chuẩn A4',
                  style: TextStyle(fontSize: 15, fontWeight: FontWeight.w700),
                ),
              ),
            ),
          ],
        ),
      ),
    );
  }

  Widget _infoLine(String label, String value) {
    return RichText(
      text: TextSpan(
        style: const TextStyle(color: Colors.black87, fontSize: 12.5),
        children: [
          TextSpan(text: '$label ', style: const TextStyle(fontWeight: FontWeight.w700)),
          TextSpan(text: value),
        ],
      ),
    );
  }

  Widget _th(String text) {
    return Padding(
      padding: const EdgeInsets.symmetric(horizontal: 4, vertical: 7),
      child: Text(
        text,
        textAlign: TextAlign.center,
        style: const TextStyle(fontSize: 10.5, fontWeight: FontWeight.w800),
      ),
    );
  }

  Widget _td(
    String text, {
    TextAlign align = TextAlign.left,
    bool bold = false,
    Color? color,
  }) {
    return Padding(
      padding: const EdgeInsets.symmetric(horizontal: 5, vertical: 7),
      child: Text(
        text,
        textAlign: align,
        style: TextStyle(
          fontSize: 11,
          fontWeight: bold ? FontWeight.w700 : FontWeight.w400,
          color: color ?? Colors.black87,
        ),
      ),
    );
  }

  Widget _signBox(String role, String? name) {
    return Expanded(
      child: Column(
        children: [
          Text(
            role,
            textAlign: TextAlign.center,
            style: const TextStyle(fontSize: 10.5, fontWeight: FontWeight.w800),
          ),
          const Text(
            '(Ký, họ tên)',
            textAlign: TextAlign.center,
            style: TextStyle(fontSize: 8.5, fontStyle: FontStyle.italic, color: Colors.black54),
          ),
          const SizedBox(height: 28),
          if (name != null && name.isNotEmpty)
            Text(
              name,
              textAlign: TextAlign.center,
              maxLines: 2,
              overflow: TextOverflow.ellipsis,
              style: const TextStyle(fontSize: 9.5, fontWeight: FontWeight.w700),
            ),
        ],
      ),
    );
  }
}
