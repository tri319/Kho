import 'dart:io';
import 'dart:typed_data';
import 'package:path_provider/path_provider.dart';
import 'package:pdf/pdf.dart';
import 'package:pdf/widgets.dart' as pw;
import '../../../data/models/order_model.dart';
import '../../../data/models/product_model.dart';
import '../../../data/models/report_model.dart';
import 'pdf_document_theme.dart';

/// Builder xuất PDF Báo cáo Tổng quan, Tem nhãn Mã vạch Code128 và file Excel CSV UTF-8.
class ReportPdfBuilder {
  static Future<Uint8List> buildOverviewReport({
    required OverviewReportModel overview,
  }) async {
    final fonts = await PdfDocumentTheme.loadVietnameseFonts();
    final fontBold = fonts.bold;
    final fontItalic = fonts.italic;
    final now = DateTime.now();

    final doc = pw.Document();
    doc.addPage(
      pw.MultiPage(
        pageFormat: PdfPageFormat.a4,
        theme: fonts.toThemeData(),
        margin: const pw.EdgeInsets.all(32),
        footer: (ctx) => PdfDocumentTheme.buildPageFooter(ctx, fontItalic),
        build: (pw.Context context) {
          return [
            pw.Row(
              mainAxisAlignment: pw.MainAxisAlignment.spaceBetween,
              children: [
                pw.Column(
                  crossAxisAlignment: pw.CrossAxisAlignment.start,
                  children: [
                    pw.Text(
                      'HỆ THỐNG QUẢN LÝ KHO KHO-PRO',
                      style: pw.TextStyle(font: fontBold, fontSize: 16, color: PdfDocumentTheme.brandPrimary),
                    ),
                    pw.Text('BÁO CÁO TỔNG QUAN TỒN KHO & DOANH THU', style: pw.TextStyle(font: fontBold, fontSize: 14)),
                  ],
                ),
                pw.Text('Ngày lập: ${PdfDocumentTheme.dateFormat.format(now)}', style: pw.TextStyle(font: fontItalic, fontSize: 9)),
              ],
            ),
            pw.SizedBox(height: 12),
            pw.Divider(thickness: 1, color: PdfColors.grey300),
            pw.SizedBox(height: 12),
            pw.Row(
              children: [
                _kpiCard('TỔNG DOANH THU', PdfDocumentTheme.formatVnd(overview.totalRevenue), PdfColors.green700, fontBold),
                pw.SizedBox(width: 12),
                _kpiCard('LỢI NHUẬN GỘP (${overview.profitMargin.toStringAsFixed(1)}%)', PdfDocumentTheme.formatVnd(overview.grossProfit), PdfColors.teal700, fontBold),
              ],
            ),
            pw.SizedBox(height: 12),
            pw.Row(
              children: [
                _kpiCard('GIÁ TRỊ TỒN KHO (BÁN)', PdfDocumentTheme.formatVnd(overview.totalInventoryValue), PdfColors.blue700, fontBold),
                pw.SizedBox(width: 12),
                _kpiCard('CÔNG NỢ KHÁCH HÀNG', '${PdfDocumentTheme.formatVnd(overview.totalCustomerDebt)} (${overview.debtOrdersCount} đơn)', PdfColors.orange800, fontBold),
              ],
            ),
            pw.SizedBox(height: 12),
            pw.Row(
              children: [
                _kpiCard('CẢNH BÁO TỒN KHO', '${overview.lowStockProducts.length} mặt hàng', PdfColors.red700, fontBold),
                pw.SizedBox(width: 12),
                _kpiCard('TỔNG SẢN PHẨM', '${overview.totalProducts} sản phẩm', PdfColors.purple700, fontBold),
              ],
            ),
            pw.SizedBox(height: 20),
            pw.Text('TOP 5 SẢN PHẨM BÁN CHẠY NHẤT', style: pw.TextStyle(font: fontBold, fontSize: 12, color: PdfDocumentTheme.brandDark)),
            pw.SizedBox(height: 8),
            pw.Table(
              border: pw.TableBorder.all(color: PdfColors.grey300, width: 0.5),
              children: [
                pw.TableRow(
                  decoration: const pw.BoxDecoration(color: PdfDocumentTheme.brandPrimary),
                  repeat: true,
                  children: [
                    PdfDocumentTheme.buildTableHeaderCell('STT', fontBold, align: pw.TextAlign.center),
                    PdfDocumentTheme.buildTableHeaderCell('Tên sản phẩm', fontBold),
                    PdfDocumentTheme.buildTableHeaderCell('Số lượng đã bán', fontBold, align: pw.TextAlign.center),
                    PdfDocumentTheme.buildTableHeaderCell('Doanh thu (đ)', fontBold, align: pw.TextAlign.right),
                  ],
                ),
                ...List.generate(overview.topSellingProducts.length, (index) {
                  final item = overview.topSellingProducts[index];
                  return pw.TableRow(
                    decoration: pw.BoxDecoration(color: index.isEven ? PdfColors.white : PdfColors.grey50),
                    children: [
                      PdfDocumentTheme.buildTableCell('${index + 1}', align: pw.TextAlign.center),
                      PdfDocumentTheme.buildTableCell(item.productName, font: fontBold),
                      PdfDocumentTheme.buildTableCell('${item.totalSold}', align: pw.TextAlign.center),
                      PdfDocumentTheme.buildTableCell(PdfDocumentTheme.currencyFormat.format(item.totalRevenue), align: pw.TextAlign.right, font: fontBold),
                    ],
                  );
                }),
              ],
            ),
            pw.SizedBox(height: 20),
            pw.Text('DANH SÁCH MẶT HÀNG DƯỚI ĐỊNH MỨC AN TOÀN', style: pw.TextStyle(font: fontBold, fontSize: 12, color: PdfColors.red800)),
            pw.SizedBox(height: 8),
            if (overview.lowStockProducts.isEmpty)
              pw.Container(
                padding: const pw.EdgeInsets.all(12),
                decoration: pw.BoxDecoration(color: PdfColors.green50, borderRadius: pw.BorderRadius.circular(4)),
                child: pw.Center(
                  child: pw.Text('Kho hàng an toàn: Toàn bộ sản phẩm đều đạt định mức tồn tối thiểu!', style: const pw.TextStyle(color: PdfColors.green800)),
                ),
              )
            else
              pw.Table(
                border: pw.TableBorder.all(color: PdfColors.grey300, width: 0.5),
                children: [
                  pw.TableRow(
                    decoration: const pw.BoxDecoration(color: PdfColors.red800),
                    repeat: true,
                    children: [
                      PdfDocumentTheme.buildTableHeaderCell('Mã SKU', fontBold),
                      PdfDocumentTheme.buildTableHeaderCell('Tên sản phẩm', fontBold),
                      PdfDocumentTheme.buildTableHeaderCell('Tồn hiện tại', fontBold, align: pw.TextAlign.center),
                      PdfDocumentTheme.buildTableHeaderCell('Định mức tối thiểu', fontBold, align: pw.TextAlign.center),
                    ],
                  ),
                  ...List.generate(overview.lowStockProducts.length, (index) {
                    final item = overview.lowStockProducts[index];
                    return pw.TableRow(
                      decoration: pw.BoxDecoration(color: index.isEven ? PdfColors.white : PdfColors.grey50),
                      children: [
                        PdfDocumentTheme.buildTableCell(item.sku),
                        PdfDocumentTheme.buildTableCell(item.name, font: fontBold),
                        PdfDocumentTheme.buildTableCell('${item.stockQuantity}', align: pw.TextAlign.center, font: fontBold),
                        PdfDocumentTheme.buildTableCell('${item.minStockLevel}', align: pw.TextAlign.center),
                      ],
                    );
                  }),
                ],
              ),
            pw.SizedBox(height: 24),
            PdfDocumentTheme.buildSignatureBlock(
              leftTitle: 'Kế toán kho',
              rightTitle: 'Giám đốc / Quản lý kho',
              rightSubtitle: '(Ký, đóng dấu)',
              fontBold: fontBold,
              fontItalic: fontItalic,
            ),
          ];
        },
      ),
    );

    return doc.save();
  }

  static Future<Uint8List> buildBarcodeLabels({
    required List<ProductModel> products,
    int copiesPerProduct = 1,
    String shopName = 'KHO-PRO',
  }) async {
    final fonts = await PdfDocumentTheme.loadVietnameseFonts();
    final fontBold = fonts.bold;

    final expandedLabels = <ProductModel>[];
    for (final p in products) {
      final count = copiesPerProduct.clamp(1, 50);
      for (int i = 0; i < count; i++) {
        expandedLabels.add(p);
      }
    }

    const int labelsPerPage = 15;
    final int totalPages = (expandedLabels.length / labelsPerPage).ceil().clamp(1, 100);
    final doc = pw.Document();

    for (int pageIndex = 0; pageIndex < totalPages; pageIndex++) {
      final start = pageIndex * labelsPerPage;
      final end = (start + labelsPerPage).clamp(0, expandedLabels.length);
      final pageLabels = expandedLabels.isEmpty ? <ProductModel>[] : expandedLabels.sublist(start, end);

      doc.addPage(
        pw.Page(
          pageFormat: PdfPageFormat.a4,
          theme: fonts.toThemeData(),
          margin: const pw.EdgeInsets.all(24),
          build: (pw.Context context) {
            return pw.Column(
              crossAxisAlignment: pw.CrossAxisAlignment.start,
              children: [
                pw.Container(
                  margin: const pw.EdgeInsets.only(bottom: 12),
                  padding: const pw.EdgeInsets.only(bottom: 6),
                  decoration: const pw.BoxDecoration(
                    border: pw.Border(bottom: pw.BorderSide(color: PdfColors.grey300, width: 0.8)),
                  ),
                  child: pw.Row(
                    mainAxisAlignment: pw.MainAxisAlignment.spaceBetween,
                    children: [
                      pw.Text(
                        'BẢNG TEM NHÃN MÃ VẠCH SẢN PHẨM ($shopName)',
                        style: pw.TextStyle(font: fontBold, fontSize: 12, color: PdfDocumentTheme.brandDark),
                      ),
                      pw.Text(
                        'Trang ${pageIndex + 1}/$totalPages • Tổng: ${expandedLabels.length} tem',
                        style: pw.TextStyle(font: fonts.regular, fontSize: 9, color: PdfColors.grey700),
                      ),
                    ],
                  ),
                ),
                pw.Wrap(
                  spacing: 10,
                  runSpacing: 10,
                  children: pageLabels.map((product) {
                    final rawSku = product.sku.trim();
                    final safeSku = rawSku.isNotEmpty
                        ? rawSku.replaceAll(RegExp(r'[^\x20-\x7E]'), '-')
                        : 'SP-${product.id ?? 0}';
                    return pw.Container(
                      width: 174,
                      padding: const pw.EdgeInsets.symmetric(horizontal: 10, vertical: 8),
                      decoration: pw.BoxDecoration(
                        border: pw.Border.all(color: PdfColors.grey400, width: 0.8),
                        borderRadius: pw.BorderRadius.circular(6),
                      ),
                      child: pw.Column(
                        crossAxisAlignment: pw.CrossAxisAlignment.center,
                        mainAxisSize: pw.MainAxisSize.min,
                        children: [
                          pw.Text(shopName, style: pw.TextStyle(font: fontBold, fontSize: 7.5, color: PdfDocumentTheme.brandPrimary)),
                          pw.SizedBox(height: 2),
                          pw.Text(product.name, maxLines: 2, textAlign: pw.TextAlign.center, style: pw.TextStyle(font: fontBold, fontSize: 8.5)),
                          pw.SizedBox(height: 6),
                          pw.BarcodeWidget(
                            barcode: pw.Barcode.code128(),
                            data: safeSku.isEmpty ? 'SP-${product.id ?? 0}' : safeSku,
                            width: 145,
                            height: 38,
                            drawText: true,
                            textStyle: pw.TextStyle(font: fontBold, fontSize: 8),
                          ),
                          pw.SizedBox(height: 4),
                          pw.Text(
                            'Giá: ${PdfDocumentTheme.formatVnd(product.price)}',
                            style: pw.TextStyle(font: fontBold, fontSize: 9.5, color: PdfColors.red800),
                          ),
                        ],
                      ),
                    );
                  }).toList(),
                ),
              ],
            );
          },
        ),
      );
    }

    return doc.save();
  }

  static Future<File> exportProductsToCsv(List<ProductModel> products) async {
    final buffer = StringBuffer()..write('\uFEFF');
    buffer.writeln('ID,Mã SKU,Tên sản phẩm,Danh mục ID,Tồn kho,Định mức tối thiểu,Giá vốn (đ),Giá bán (đ),Lợi nhuận/SP (đ),Ngày tạo');

    for (final p in products) {
      buffer.writeln([
        p.id ?? '',
        _escapeCsv(p.sku),
        _escapeCsv(p.name),
        p.categoryId,
        p.stockQuantity,
        p.minStockLevel,
        p.costPrice,
        p.price,
        p.profitPerUnit,
        _escapeCsv(p.createdAt),
      ].join(','));
    }

    final tempDir = await getTemporaryDirectory();
    final file = File('${tempDir.path}/danh_muc_san_pham_${DateTime.now().millisecondsSinceEpoch}.csv');
    await file.writeAsString(buffer.toString());
    return file;
  }

  static Future<File> exportOrdersToCsv(List<OrderModel> orders) async {
    final buffer = StringBuffer()..write('\uFEFF');
    buffer.writeln('Mã đơn hàng,Ngày đặt,Khách hàng ID,Tên khách hàng,Số điện thoại,Trạng thái,Địa chỉ giao hàng,Tổng tiền (đ),Đã thanh toán (đ),Còn nợ (đ),Nhân viên lập');

    for (final o in orders) {
      buffer.writeln([
        o.id ?? '',
        _escapeCsv(o.orderDate),
        o.customerId,
        _escapeCsv(o.customerName ?? ''),
        _escapeCsv(o.customerPhone ?? ''),
        _escapeCsv(o.status),
        _escapeCsv(o.shippingAddress ?? ''),
        o.totalAmount,
        o.paidAmount,
        o.debtAmount,
        _escapeCsv(o.createdByName ?? ''),
      ].join(','));
    }

    final tempDir = await getTemporaryDirectory();
    final file = File('${tempDir.path}/danh_sach_don_hang_${DateTime.now().millisecondsSinceEpoch}.csv');
    await file.writeAsString(buffer.toString());
    return file;
  }

  static pw.Widget _kpiCard(String title, String value, PdfColor color, pw.Font fontBold) {
    return pw.Expanded(
      child: pw.Container(
        padding: const pw.EdgeInsets.all(10),
        decoration: pw.BoxDecoration(
          border: pw.Border.all(color: color, width: 1),
          borderRadius: pw.BorderRadius.circular(6),
          color: PdfColors.grey50,
        ),
        child: pw.Column(
          crossAxisAlignment: pw.CrossAxisAlignment.start,
          children: [
            pw.Text(title, style: const pw.TextStyle(fontSize: 8.5, color: PdfColors.grey700)),
            pw.SizedBox(height: 4),
            pw.Text(value, style: pw.TextStyle(font: fontBold, fontSize: 13, color: color)),
          ],
        ),
      ),
    );
  }

  static String _escapeCsv(String value) {
    var sanitized = value;
    if (sanitized.isNotEmpty && RegExp(r'^[=+\-@\t\r]').hasMatch(sanitized)) {
      sanitized = "'$sanitized";
    }
    if (sanitized.contains(',') ||
        sanitized.contains('"') ||
        sanitized.contains('\n') ||
        sanitized.contains('\r')) {
      return '"${sanitized.replaceAll('"', '""')}"';
    }
    return sanitized;
  }
}
