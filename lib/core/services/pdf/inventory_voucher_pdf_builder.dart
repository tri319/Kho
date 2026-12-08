import 'dart:typed_data';
import 'package:pdf/pdf.dart';
import 'package:pdf/widgets.dart' as pw;
import '../../../data/models/inventory_voucher_model.dart';
import 'pdf_document_theme.dart';

/// Builder chuyên biệt xuất Phiếu Nhập kho / Phiếu Xuất kho / Phiếu Kiểm kê.
class InventoryVoucherPdfBuilder {
  static Future<Uint8List> build({
    required InventoryVoucherModel voucher,
    String shopName = 'KHO HÀNG THÔNG MINH KHO-PRO',
    String shopAddress = '720A Điện Biên Phủ, TP. Hồ Chí Minh',
    String shopPhone = '028.3899.6831',
    String shopHotline = '0909 123 456',
  }) async {
    final fonts = await PdfDocumentTheme.loadVietnameseFonts();
    final fontBold = fonts.bold;
    final fontItalic = fonts.italic;
    final vDate = PdfDocumentTheme.parseDateOrNow(voucher.voucherDate);

    final dayStr = vDate.day.toString().padLeft(2, '0');
    final monthStr = vDate.month.toString().padLeft(2, '0');
    final yearStr = vDate.year.toString();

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
        : '........................................................';
    final warehouseText = (voucher.warehouseName ?? '').isNotEmpty
        ? voucher.warehouseName!
        : 'Kho chính';
    final receiverText = (voucher.receiverName ?? '').isNotEmpty
        ? voucher.receiverName!
        : (voucher.type == 'IN'
            ? (voucher.warehouseKeeperName ?? voucher.createdByName ?? '................................')
            : partnerText);

    final tableRows = _buildVoucherTableRows(voucher, vDate, fontBold, fontItalic);

    final doc = pw.Document();
    doc.addPage(
      pw.MultiPage(
        pageFormat: PdfPageFormat.a4,
        theme: fonts.toThemeData(),
        margin: const pw.EdgeInsets.all(24),
        footer: (ctx) => PdfDocumentTheme.buildPageFooter(ctx, fontItalic),
        build: (pw.Context context) {
          return [
            _buildVoucherHeader(
              shopName: shopName,
              shopAddress: shopAddress,
              shopPhone: shopPhone,
              shopHotline: shopHotline,
              title: title,
              dayStr: dayStr,
              monthStr: monthStr,
              yearStr: yearStr,
              voucherNumber: voucher.displayNumber,
              fontBold: fontBold,
              fontItalic: fontItalic,
            ),
            pw.SizedBox(height: 8),
            pw.Divider(thickness: 0.8, color: PdfColors.grey500),
            pw.SizedBox(height: 6),
            _buildPartnerMetadata(
              partnerLabel: partnerLabel,
              partnerText: partnerText,
              warehouseLabel: warehouseLabel,
              warehouseText: warehouseText,
              receiverText: receiverText,
              note: voucher.note,
              fontBold: fontBold,
              fontItalic: fontItalic,
            ),
            pw.SizedBox(height: 10),
            pw.Table(
              border: pw.TableBorder.all(color: PdfColors.black, width: 0.8),
              columnWidths: const {
                0: pw.FixedColumnWidth(38),
                1: pw.FlexColumnWidth(2.6),
                2: pw.FixedColumnWidth(38),
                3: pw.FixedColumnWidth(34),
                4: pw.FixedColumnWidth(68),
                5: pw.FixedColumnWidth(78),
                6: pw.FlexColumnWidth(1.3),
              },
              children: tableRows,
            ),
            pw.SizedBox(height: 20),
            pw.Row(
              mainAxisAlignment: pw.MainAxisAlignment.spaceBetween,
              crossAxisAlignment: pw.CrossAxisAlignment.start,
              children: [
                _voucherSignatureCol('Người giao', voucher.delivererName, fontBold, fontItalic),
                _voucherSignatureCol('Thủ kho', voucher.warehouseKeeperName ?? voucher.createdByName, fontBold, fontItalic),
                _voucherSignatureCol('Người nhận', voucher.receiverName, fontBold, fontItalic),
                _voucherSignatureCol('Kế toán', voucher.accountantName, fontBold, fontItalic),
                _voucherSignatureCol('Quản lý kho', voucher.managerName, fontBold, fontItalic),
              ],
            ),
          ];
        },
      ),
    );

    return doc.save();
  }

  static List<pw.TableRow> _buildVoucherTableRows(
    InventoryVoucherModel voucher,
    DateTime vDate,
    pw.Font fontBold,
    pw.Font fontItalic,
  ) {
    final items = voucher.items;
    const int minRows = 6;
    final int rowCount = items.length > minRows ? items.length : minRows;

    final rows = <pw.TableRow>[
      pw.TableRow(
        decoration: const pw.BoxDecoration(color: PdfColors.grey200),
        repeat: true,
        children: [
          _voucherHeaderCell('GIỜ', fontBold),
          _voucherHeaderCell('TÊN HÀNG', fontBold),
          _voucherHeaderCell('ĐVT', fontBold),
          _voucherHeaderCell('SL', fontBold),
          _voucherHeaderCell('ĐƠN GIÁ', fontBold),
          _voucherHeaderCell('THÀNH TIỀN', fontBold),
          _voucherHeaderCell('GHI CHÚ', fontBold),
        ],
      ),
    ];

    for (int i = 0; i < rowCount; i++) {
      if (i < items.length) {
        final item = items[i];
        final itemDt = PdfDocumentTheme.parseDateOrNow(item.transactionDate);
        final prodName = item.productName ?? 'Sản phẩm #${item.productId}';
        final skuPart = (item.productSku != null && item.productSku!.isNotEmpty) ? ' (${item.productSku})' : '';
        final uPrice = item.unitPrice;
        final lTotal = item.lineTotal > 0 ? item.lineTotal : (item.quantity.abs() * uPrice);

        rows.add(
          pw.TableRow(
            children: [
              _voucherBodyCell(PdfDocumentTheme.timeFormat.format(itemDt), align: pw.TextAlign.center),
              _voucherBodyCell('$prodName$skuPart', font: fontBold),
              _voucherBodyCell(item.unit ?? 'Cái', align: pw.TextAlign.center),
              _voucherBodyCell('${item.quantity}', align: pw.TextAlign.center, font: fontBold),
              _voucherBodyCell(PdfDocumentTheme.currencyFormat.format(uPrice), align: pw.TextAlign.right),
              _voucherBodyCell(PdfDocumentTheme.currencyFormat.format(lTotal), align: pw.TextAlign.right, font: fontBold),
              _voucherBodyCell(item.note ?? ''),
            ],
          ),
        );
      } else {
        rows.add(pw.TableRow(children: List.generate(7, (_) => _voucherBodyCell(' '))));
      }
    }

    rows.add(
      pw.TableRow(
        decoration: const pw.BoxDecoration(color: PdfColors.grey100),
        children: [
          _voucherBodyCell('TỔNG:', align: pw.TextAlign.center, font: fontBold),
          _voucherBodyCell('(${items.length} mặt hàng)', font: fontItalic),
          _voucherBodyCell(''),
          _voucherBodyCell('${voucher.totalQuantity}', align: pw.TextAlign.center, font: fontBold),
          _voucherBodyCell(''),
          _voucherBodyCell(
            PdfDocumentTheme.currencyFormat.format(voucher.totalAmount),
            align: pw.TextAlign.right,
            font: fontBold,
            color: PdfColors.red800,
          ),
          _voucherBodyCell(''),
        ],
      ),
    );
    return rows;
  }

  static pw.Widget _buildVoucherHeader({
    required String shopName,
    required String shopAddress,
    required String shopPhone,
    required String shopHotline,
    required String title,
    required String dayStr,
    required String monthStr,
    required String yearStr,
    required String voucherNumber,
    required pw.Font fontBold,
    required pw.Font fontItalic,
  }) {
    return pw.Row(
      crossAxisAlignment: pw.CrossAxisAlignment.start,
      mainAxisAlignment: pw.MainAxisAlignment.spaceBetween,
      children: [
        pw.Expanded(
          flex: 4,
          child: pw.Column(
            crossAxisAlignment: pw.CrossAxisAlignment.start,
            children: [
              pw.Text(shopName, style: pw.TextStyle(font: fontBold, fontSize: 10)),
              pw.SizedBox(height: 2),
              pw.Text('Địa chỉ: $shopAddress', style: const pw.TextStyle(fontSize: 8)),
              pw.Text('Điện thoại: $shopPhone', style: const pw.TextStyle(fontSize: 8)),
              pw.Text('Hotline: $shopHotline', style: pw.TextStyle(font: fontBold, fontSize: 8.5)),
            ],
          ),
        ),
        pw.Expanded(
          flex: 4,
          child: pw.Column(
            crossAxisAlignment: pw.CrossAxisAlignment.center,
            children: [
              pw.Text(title, style: pw.TextStyle(font: fontBold, fontSize: 16)),
              pw.SizedBox(height: 4),
              pw.Text('Ngày $dayStr tháng $monthStr năm $yearStr', style: pw.TextStyle(font: fontItalic, fontSize: 9.5)),
            ],
          ),
        ),
        pw.Expanded(
          flex: 3,
          child: pw.Align(
            alignment: pw.Alignment.topRight,
            child: pw.RichText(
              text: pw.TextSpan(
                children: [
                  pw.TextSpan(text: 'Số: ', style: pw.TextStyle(font: fontBold, fontSize: 11)),
                  pw.TextSpan(text: voucherNumber, style: pw.TextStyle(font: fontBold, fontSize: 14, color: PdfColors.red700)),
                ],
              ),
            ),
          ),
        ),
      ],
    );
  }

  static pw.Widget _buildPartnerMetadata({
    required String partnerLabel,
    required String partnerText,
    required String warehouseLabel,
    required String warehouseText,
    required String receiverText,
    required String? note,
    required pw.Font fontBold,
    required pw.Font fontItalic,
  }) {
    return pw.Column(
      crossAxisAlignment: pw.CrossAxisAlignment.start,
      children: [
        pw.Container(
          padding: const pw.EdgeInsets.only(bottom: 3),
          decoration: const pw.BoxDecoration(border: pw.Border(bottom: pw.BorderSide(color: PdfColors.grey400, width: 0.5))),
          width: double.infinity,
          child: pw.RichText(
            text: pw.TextSpan(
              children: [
                pw.TextSpan(text: '$partnerLabel: ', style: pw.TextStyle(font: fontBold, fontSize: 9.5)),
                pw.TextSpan(text: partnerText, style: const pw.TextStyle(fontSize: 9.5)),
              ],
            ),
          ),
        ),
        pw.SizedBox(height: 5),
        pw.Container(
          padding: const pw.EdgeInsets.only(bottom: 3),
          decoration: const pw.BoxDecoration(border: pw.Border(bottom: pw.BorderSide(color: PdfColors.grey400, width: 0.5))),
          child: pw.Row(
            children: [
              pw.Expanded(
                child: pw.RichText(
                  text: pw.TextSpan(
                    children: [
                      pw.TextSpan(text: '$warehouseLabel: ', style: pw.TextStyle(font: fontBold, fontSize: 9.5)),
                      pw.TextSpan(text: warehouseText, style: const pw.TextStyle(fontSize: 9.5)),
                    ],
                  ),
                ),
              ),
              pw.Expanded(
                child: pw.RichText(
                  text: pw.TextSpan(
                    children: [
                      pw.TextSpan(text: 'Người nhận: ', style: pw.TextStyle(font: fontBold, fontSize: 9.5)),
                      pw.TextSpan(text: receiverText, style: const pw.TextStyle(fontSize: 9.5)),
                    ],
                  ),
                ),
              ),
            ],
          ),
        ),
        if (note != null && note.isNotEmpty) ...[
          pw.SizedBox(height: 5),
          pw.RichText(
            text: pw.TextSpan(
              children: [
                pw.TextSpan(text: 'Diễn giải / Ghi chú: ', style: pw.TextStyle(font: fontBold, fontSize: 9)),
                pw.TextSpan(text: note, style: pw.TextStyle(font: fontItalic, fontSize: 9)),
              ],
            ),
          ),
        ],
      ],
    );
  }

  static pw.Widget _voucherHeaderCell(String text, pw.Font fontBold) {
    return pw.Padding(
      padding: const pw.EdgeInsets.symmetric(horizontal: 4, vertical: 6),
      child: pw.Text(
        text,
        textAlign: pw.TextAlign.center,
        style: pw.TextStyle(font: fontBold, fontSize: 8.5, color: PdfColors.black),
      ),
    );
  }

  static pw.Widget _voucherBodyCell(
    String text, {
    pw.TextAlign align = pw.TextAlign.left,
    pw.Font? font,
    PdfColor? color,
  }) {
    return pw.Padding(
      padding: const pw.EdgeInsets.symmetric(horizontal: 5, vertical: 6),
      child: pw.Text(
        text,
        textAlign: align,
        style: pw.TextStyle(font: font, fontSize: 8.5, color: color ?? PdfColors.black),
      ),
    );
  }

  static pw.Widget _voucherSignatureCol(String role, String? name, pw.Font fontBold, pw.Font fontItalic) {
    return pw.Expanded(
      child: pw.Column(
        children: [
          pw.Text(role, style: pw.TextStyle(font: fontBold, fontSize: 9.5), textAlign: pw.TextAlign.center),
          pw.Text('(Ký, họ tên)', style: pw.TextStyle(font: fontItalic, fontSize: 8), textAlign: pw.TextAlign.center),
          pw.SizedBox(height: 36),
          if (name != null && name.isNotEmpty)
            pw.Text(name, style: pw.TextStyle(font: fontBold, fontSize: 8.5), textAlign: pw.TextAlign.center),
        ],
      ),
    );
  }
}
