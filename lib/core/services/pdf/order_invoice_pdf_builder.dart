import 'dart:typed_data';
import 'package:pdf/pdf.dart';
import 'package:pdf/widgets.dart' as pw;
import '../../../data/models/order_model.dart';
import 'pdf_document_theme.dart';

/// Builder chuyên biệt xuất Hóa đơn Bán hàng / Phiếu Giao hàng hỗ trợ MultiPage & Sổ cái OrderPayments.
class OrderInvoicePdfBuilder {
  static Future<Uint8List> build({
    required OrderModel order,
    String shopName = 'KHO HÀNG THÔNG MINH KHO-PRO',
    String shopAddress = 'Tòa nhà Landmark, 720A Điện Biên Phủ, TP. Hồ Chí Minh',
    String shopPhone = '0909 123 456',
    String shopEmail = 'support@khohangpro.vn',
  }) async {
    final fonts = await PdfDocumentTheme.loadVietnameseFonts();
    final fontBold = fonts.bold;
    final fontItalic = fonts.italic;
    final parsedDate = PdfDocumentTheme.parseDateOrNow(order.orderDate);
    final totalItemsCount = order.items.fold<int>(0, (sum, i) => sum + i.quantity);

    final doc = pw.Document();
    doc.addPage(
      pw.MultiPage(
        pageFormat: PdfPageFormat.a4,
        theme: fonts.toThemeData(),
        margin: const pw.EdgeInsets.all(32),
        footer: (ctx) => PdfDocumentTheme.buildPageFooter(
          ctx,
          fontItalic,
          note: 'Cảm ơn Quý khách đã tin tưởng và đồng hành cùng chúng tôi!',
        ),
        build: (pw.Context context) {
          return [
            PdfDocumentTheme.buildShopHeader(
              shopName: shopName,
              shopAddress: shopAddress,
              shopPhone: shopPhone,
              shopEmail: shopEmail,
              badgeTitle: 'MÃ HÓA ĐƠN',
              badgeCode: '#HD-${order.id ?? "MỚI"}',
              fontBold: fontBold,
            ),
            pw.SizedBox(height: 10),
            pw.Divider(thickness: 1, color: PdfColors.grey300),
            pw.SizedBox(height: 10),
            pw.Center(
              child: pw.Column(
                children: [
                  pw.Text(
                    'HÓA ĐƠN BÁN HÀNG',
                    style: pw.TextStyle(font: fontBold, fontSize: 19, color: PdfDocumentTheme.brandDark),
                  ),
                  pw.SizedBox(height: 4),
                  pw.Text(
                    'Ngày xuất: ${PdfDocumentTheme.dateFormat.format(parsedDate)}',
                    style: pw.TextStyle(font: fontItalic, fontSize: 10, color: PdfColors.grey700),
                  ),
                ],
              ),
            ),
            pw.SizedBox(height: 14),
            _buildCustomerInfoCard(order, fontBold),
            pw.SizedBox(height: 14),
            _buildItemsTable(order, fontBold),
            pw.SizedBox(height: 14),
            _buildSummarySection(order, totalItemsCount, fontBold),
            if (order.payments.isNotEmpty) ...[
              pw.SizedBox(height: 14),
              _buildPaymentLedgerSection(order.payments, fontBold),
            ],
            pw.SizedBox(height: 22),
            pw.Row(
              mainAxisAlignment: pw.MainAxisAlignment.spaceBetween,
              crossAxisAlignment: pw.CrossAxisAlignment.end,
              children: [
                pw.Column(
                  children: [
                    pw.BarcodeWidget(
                      barcode: pw.Barcode.qrCode(),
                      data: 'KHO_ORDER:#HD-${order.id}:TOTAL:${order.totalAmount}:CUST:${order.customerId}',
                      width: 65,
                      height: 65,
                    ),
                    pw.SizedBox(height: 4),
                    pw.Text(
                      'Quét kiểm tra hóa đơn',
                      style: pw.TextStyle(fontSize: 8, font: fontItalic, color: PdfColors.grey700),
                    ),
                  ],
                ),
                PdfDocumentTheme.buildSignatureBlock(
                  leftTitle: 'Người nhận hàng',
                  rightTitle: 'Người lập phiếu',
                  fontBold: fontBold,
                  fontItalic: fontItalic,
                ),
              ],
            ),
          ];
        },
      ),
    );

    return doc.save();
  }

  static pw.Widget _buildCustomerInfoCard(OrderModel order, pw.Font fontBold) {
    return pw.Container(
      padding: const pw.EdgeInsets.all(12),
      decoration: pw.BoxDecoration(
        color: PdfColors.grey100,
        borderRadius: pw.BorderRadius.circular(6),
      ),
      child: pw.Row(
        mainAxisAlignment: pw.MainAxisAlignment.spaceBetween,
        children: [
          pw.Expanded(
            flex: 6,
            child: pw.Column(
              crossAxisAlignment: pw.CrossAxisAlignment.start,
              children: [
                _labelValue('Khách hàng: ', order.customerName ?? 'Khách lẻ vãng lai', fontBold),
                pw.SizedBox(height: 4),
                _labelValue('Số điện thoại: ', order.customerPhone ?? '---', fontBold),
                pw.SizedBox(height: 4),
                _labelValue('Địa chỉ giao: ', order.shippingAddress ?? 'Tại quầy kho', fontBold),
              ],
            ),
          ),
          pw.Expanded(
            flex: 4,
            child: pw.Column(
              crossAxisAlignment: pw.CrossAxisAlignment.end,
              children: [
                pw.RichText(
                  text: pw.TextSpan(
                    children: [
                      pw.TextSpan(text: 'Trạng thái: ', style: pw.TextStyle(font: fontBold, fontSize: 10)),
                      pw.TextSpan(
                        text: order.paymentStatusText,
                        style: pw.TextStyle(
                          font: fontBold,
                          fontSize: 10,
                          color: order.isFullyPaid ? PdfColors.green700 : PdfColors.orange700,
                        ),
                      ),
                    ],
                  ),
                ),
                if (order.createdByName != null && order.createdByName!.isNotEmpty) ...[
                  pw.SizedBox(height: 4),
                  pw.Text(
                    'NV lập phiếu: ${order.createdByName}',
                    style: const pw.TextStyle(fontSize: 9, color: PdfColors.grey700),
                  ),
                ],
              ],
            ),
          ),
        ],
      ),
    );
  }

  static pw.Widget _labelValue(String label, String value, pw.Font fontBold) {
    return pw.RichText(
      text: pw.TextSpan(
        children: [
          pw.TextSpan(text: label, style: pw.TextStyle(font: fontBold, fontSize: 10)),
          pw.TextSpan(text: value, style: const pw.TextStyle(fontSize: 10)),
        ],
      ),
    );
  }

  static pw.Widget _buildItemsTable(OrderModel order, pw.Font fontBold) {
    return pw.Table(
      border: pw.TableBorder.all(color: PdfColors.grey300, width: 0.5),
      columnWidths: const {
        0: pw.FixedColumnWidth(28),
        1: pw.FixedColumnWidth(65),
        2: pw.FlexColumnWidth(3),
        3: pw.FixedColumnWidth(40),
        4: pw.FixedColumnWidth(35),
        5: pw.FixedColumnWidth(75),
        6: pw.FixedColumnWidth(85),
      },
      children: [
        pw.TableRow(
          decoration: const pw.BoxDecoration(color: PdfDocumentTheme.brandPrimary),
          repeat: true,
          children: [
            PdfDocumentTheme.buildTableHeaderCell('STT', fontBold, align: pw.TextAlign.center),
            PdfDocumentTheme.buildTableHeaderCell('Mã SKU', fontBold),
            PdfDocumentTheme.buildTableHeaderCell('Tên sản phẩm', fontBold),
            PdfDocumentTheme.buildTableHeaderCell('ĐVT', fontBold, align: pw.TextAlign.center),
            PdfDocumentTheme.buildTableHeaderCell('SL', fontBold, align: pw.TextAlign.center),
            PdfDocumentTheme.buildTableHeaderCell('Đơn giá (đ)', fontBold, align: pw.TextAlign.right),
            PdfDocumentTheme.buildTableHeaderCell('Thành tiền (đ)', fontBold, align: pw.TextAlign.right),
          ],
        ),
        ...List.generate(order.items.length, (index) {
          final item = order.items[index];
          final lineTotal = item.quantity * item.price;
          return pw.TableRow(
            decoration: pw.BoxDecoration(color: index.isEven ? PdfColors.white : PdfColors.grey50),
            children: [
              PdfDocumentTheme.buildTableCell('${index + 1}', align: pw.TextAlign.center),
              PdfDocumentTheme.buildTableCell(item.productSku ?? 'SP-${item.productId}'),
              PdfDocumentTheme.buildTableCell(item.productName ?? 'Sản phẩm #${item.productId}', font: fontBold),
              PdfDocumentTheme.buildTableCell(item.unit ?? 'Cái', align: pw.TextAlign.center),
              PdfDocumentTheme.buildTableCell('${item.quantity}', align: pw.TextAlign.center),
              PdfDocumentTheme.buildTableCell(
                PdfDocumentTheme.currencyFormat.format(item.price),
                align: pw.TextAlign.right,
              ),
              PdfDocumentTheme.buildTableCell(
                PdfDocumentTheme.currencyFormat.format(lineTotal),
                align: pw.TextAlign.right,
                font: fontBold,
              ),
            ],
          );
        }),
      ],
    );
  }

  static pw.Widget _buildSummarySection(OrderModel order, int totalItemsCount, pw.Font fontBold) {
    return pw.Row(
      mainAxisAlignment: pw.MainAxisAlignment.spaceBetween,
      crossAxisAlignment: pw.CrossAxisAlignment.start,
      children: [
        pw.Column(
          crossAxisAlignment: pw.CrossAxisAlignment.start,
          children: [
            pw.Text('Tổng số lượng mặt hàng: ${order.items.length}', style: const pw.TextStyle(fontSize: 10)),
            pw.Text('Tổng số lượng sản phẩm: $totalItemsCount', style: const pw.TextStyle(fontSize: 10)),
          ],
        ),
        pw.Container(
          padding: const pw.EdgeInsets.symmetric(horizontal: 16, vertical: 10),
          decoration: pw.BoxDecoration(
            color: PdfDocumentTheme.brandAccentTint,
            borderRadius: pw.BorderRadius.circular(6),
            border: pw.Border.all(color: PdfDocumentTheme.brandBorderTint),
          ),
          child: pw.Column(
            crossAxisAlignment: pw.CrossAxisAlignment.end,
            children: [
              pw.Row(
                mainAxisSize: pw.MainAxisSize.min,
                children: [
                  pw.Text('TỔNG TIỀN HÀNG: ', style: pw.TextStyle(font: fontBold, fontSize: 11, color: PdfDocumentTheme.brandDark)),
                  pw.Text(
                    PdfDocumentTheme.formatVnd(order.totalAmount),
                    style: pw.TextStyle(font: fontBold, fontSize: 15, color: PdfDocumentTheme.brandDark),
                  ),
                ],
              ),
              if (order.returnedAmount > 0) ...[
                pw.SizedBox(height: 3),
                pw.Row(
                  mainAxisSize: pw.MainAxisSize.min,
                  children: [
                    pw.Text('Đã giảm trừ hoàn trả: ', style: const pw.TextStyle(fontSize: 10, color: PdfColors.grey800)),
                    pw.Text(
                      '-${PdfDocumentTheme.formatVnd(order.returnedAmount)}',
                      style: pw.TextStyle(font: fontBold, fontSize: 11, color: PdfColors.orange800),
                    ),
                  ],
                ),
              ],
              pw.SizedBox(height: 3),
              pw.Row(
                mainAxisSize: pw.MainAxisSize.min,
                children: [
                  pw.Text('Đã thanh toán: ', style: const pw.TextStyle(fontSize: 10, color: PdfColors.grey800)),
                  pw.Text(
                    PdfDocumentTheme.formatVnd(order.paidAmount),
                    style: pw.TextStyle(font: fontBold, fontSize: 11, color: PdfColors.green700),
                  ),
                ],
              ),
              if (order.debtAmount > 0) ...[
                pw.SizedBox(height: 3),
                pw.Row(
                  mainAxisSize: pw.MainAxisSize.min,
                  children: [
                    pw.Text('CÒN NỢ (CÔNG NỢ): ', style: pw.TextStyle(font: fontBold, fontSize: 10, color: PdfColors.red700)),
                    pw.Text(
                      PdfDocumentTheme.formatVnd(order.debtAmount),
                      style: pw.TextStyle(font: fontBold, fontSize: 12, color: PdfColors.red700),
                    ),
                  ],
                ),
              ],
            ],
          ),
        ),
      ],
    );
  }

  static pw.Widget _buildPaymentLedgerSection(List<OrderPaymentModel> payments, pw.Font fontBold) {
    return pw.Column(
      crossAxisAlignment: pw.CrossAxisAlignment.start,
      children: [
        pw.Text(
          'LỊCH SỬ THU TIỀN (SỔ CÁI THANH TOÁN)',
          style: pw.TextStyle(font: fontBold, fontSize: 10.5, color: PdfDocumentTheme.brandDark),
        ),
        pw.SizedBox(height: 6),
        pw.Table(
          border: pw.TableBorder.all(color: PdfColors.grey300, width: 0.5),
          columnWidths: const {
            0: pw.FixedColumnWidth(90),
            1: pw.FixedColumnWidth(75),
            2: pw.FixedColumnWidth(90),
            3: pw.FlexColumnWidth(2),
            4: pw.FixedColumnWidth(85),
          },
          children: [
            pw.TableRow(
              decoration: const pw.BoxDecoration(color: PdfColors.grey200),
              children: [
                PdfDocumentTheme.buildTableHeaderCell('Thời gian', fontBold, textColor: PdfColors.black),
                PdfDocumentTheme.buildTableHeaderCell('Phương thức', fontBold, textColor: PdfColors.black),
                PdfDocumentTheme.buildTableHeaderCell('Số tiền (đ)', fontBold, align: pw.TextAlign.right, textColor: PdfColors.black),
                PdfDocumentTheme.buildTableHeaderCell('Mã tham chiếu / Ghi chú', fontBold, textColor: PdfColors.black),
                PdfDocumentTheme.buildTableHeaderCell('Người thu', fontBold, textColor: PdfColors.black),
              ],
            ),
            ...payments.map((p) {
              final dt = PdfDocumentTheme.parseDateOrNow(p.createdAt);
              final isRefund = p.amount < 0;
              final noteText = [
                if (p.referenceCode != null && p.referenceCode!.isNotEmpty) 'Mã: ${p.referenceCode}',
                if (p.note != null && p.note!.isNotEmpty) p.note!,
              ].join(' • ');
              return pw.TableRow(
                children: [
                  PdfDocumentTheme.buildTableCell(PdfDocumentTheme.dateFormat.format(dt)),
                  PdfDocumentTheme.buildTableCell(p.paymentMethodLabel),
                  PdfDocumentTheme.buildTableCell(
                    '${isRefund ? '' : '+'}${PdfDocumentTheme.currencyFormat.format(p.amount)}',
                    align: pw.TextAlign.right,
                    font: fontBold,
                    color: isRefund ? PdfColors.red700 : PdfColors.green700,
                  ),
                  PdfDocumentTheme.buildTableCell(noteText.isEmpty ? '--' : noteText),
                  PdfDocumentTheme.buildTableCell(p.collectedByUsername),
                ],
              );
            }),
          ],
        ),
      ],
    );
  }
}
