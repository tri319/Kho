import 'dart:io';
import 'dart:typed_data';
import 'package:flutter/services.dart' show rootBundle;
import 'package:http/http.dart' as raw_http;
import 'package:intl/intl.dart';
import 'package:path_provider/path_provider.dart';
import 'package:pdf/pdf.dart';
import 'package:pdf/widgets.dart' as pw;
import 'package:printing/printing.dart';
import 'package:share_plus/share_plus.dart';
import '../constants/api_constants.dart';
import '../../data/models/inventory_voucher_model.dart';
import '../../data/models/order_model.dart';
import '../../data/models/product_model.dart';
import '../../data/models/report_model.dart';

class _PdfFontBundle {
  final pw.Font regular;
  final pw.Font bold;
  final pw.Font italic;

  _PdfFontBundle({
    required this.regular,
    required this.bold,
    required this.italic,
  });
}

class PdfInvoiceService {
  static final _currencyFormat = NumberFormat('#,###', 'vi_VN');
  static final _dateFormat = DateFormat('dd/MM/yyyy HH:mm');

  static _PdfFontBundle? _cachedFonts;

  static Future<pw.Font?> _tryLoadSingleFont(String assetPath, String serverFileName) async {
    // 1. Ưu tiên đọc từ Flutter local assets (0ms, không cần mạng)
    try {
      final data = await rootBundle.load(assetPath);
      if (data.lengthInBytes > 0) {
        return pw.Font.ttf(data);
      }
    } catch (_) {}

    // 2. Nếu đang chạy Hot Reload (chưa build lại asset bundle), tải từ KhoBackend nội bộ qua USB (<10ms)
    try {
      final resp = await raw_http
          .get(Uri.parse('${ApiConstants.host}/fonts/$serverFileName'))
          .timeout(const Duration(seconds: 2));
      if (resp.statusCode == 200 && resp.bodyBytes.isNotEmpty) {
        return pw.Font.ttf(resp.bodyBytes.buffer.asByteData());
      }
    } catch (_) {}

    return null;
  }

  /// Tải font tiếng Việt có bộ nhớ đệm (Cache) & chống treo khi mất mạng Internet
  static Future<_PdfFontBundle> _loadVietnameseFonts() async {
    if (_cachedFonts != null) return _cachedFonts!;

    pw.Font? regular = await _tryLoadSingleFont('assets/fonts/arial.ttf', 'arial.ttf');
    pw.Font? bold = await _tryLoadSingleFont('assets/fonts/arialbd.ttf', 'arialbd.ttf');
    pw.Font? italic = await _tryLoadSingleFont('assets/fonts/ariali.ttf', 'ariali.ttf');

    if (regular == null || bold == null || italic == null) {
      try {
        regular ??= await PdfGoogleFonts.robotoRegular().timeout(const Duration(seconds: 3));
        bold ??= await PdfGoogleFonts.robotoBold().timeout(const Duration(seconds: 3));
        italic ??= await PdfGoogleFonts.robotoItalic().timeout(const Duration(seconds: 3));
      } catch (_) {}
    }

    final bundle = _PdfFontBundle(
      regular: regular ?? pw.Font.helvetica(),
      bold: bold ?? regular ?? pw.Font.helveticaBold(),
      italic: italic ?? regular ?? pw.Font.helveticaOblique(),
    );

    if (regular != null) {
      _cachedFonts = bundle;
    }
    return bundle;
  }

  /// 1. Tạo file PDF Hóa đơn bán hàng / Phiếu xuất kho
  static Future<Uint8List> generateOrderInvoicePdf({
    required OrderModel order,
    String shopName = 'KHO HÀNG THÔNG MINH KHO-PRO',
    String shopAddress = 'Tòa nhà Landmark, 720A Điện Biên Phủ, TP. Hồ Chí Minh',
    String shopPhone = '0909 123 456',
    String shopEmail = 'support@khohangpro.vn',
  }) async {
    final doc = pw.Document();

    final fonts = await _loadVietnameseFonts();
    final fontRegular = fonts.regular;
    final fontBold = fonts.bold;
    final fontItalic = fonts.italic;

    final theme = pw.ThemeData.withFont(
      base: fontRegular,
      bold: fontBold,
      italic: fontItalic,
    );

    DateTime parsedDate;
    try {
      parsedDate = DateTime.parse(order.orderDate).toLocal();
    } catch (_) {
      parsedDate = DateTime.now();
    }

    final totalItemsCount = order.items.fold<int>(0, (sum, i) => sum + i.quantity);

    doc.addPage(
      pw.Page(
        pageFormat: PdfPageFormat.a4,
        theme: theme,
        margin: const pw.EdgeInsets.all(32),
        build: (pw.Context context) {
          return pw.Column(
            crossAxisAlignment: pw.CrossAxisAlignment.start,
            children: [
              // HEADER: Doanh nghiệp & Hotline
              pw.Row(
                mainAxisAlignment: pw.MainAxisAlignment.spaceBetween,
                crossAxisAlignment: pw.CrossAxisAlignment.start,
                children: [
                  pw.Column(
                    crossAxisAlignment: pw.CrossAxisAlignment.start,
                    children: [
                      pw.Text(
                        shopName,
                        style: pw.TextStyle(
                          font: fontBold,
                          fontSize: 18,
                          color: PdfColors.blue800,
                        ),
                      ),
                      pw.SizedBox(height: 4),
                      pw.Text('Địa chỉ: $shopAddress', style: const pw.TextStyle(fontSize: 9)),
                      pw.Text('Hotline: $shopPhone  |  Email: $shopEmail', style: const pw.TextStyle(fontSize: 9)),
                    ],
                  ),
                  pw.Container(
                    padding: const pw.EdgeInsets.symmetric(horizontal: 10, vertical: 6),
                    decoration: pw.BoxDecoration(
                      border: pw.Border.all(color: PdfColors.blue800, width: 1.5),
                      borderRadius: pw.BorderRadius.circular(6),
                    ),
                    child: pw.Column(
                      children: [
                        pw.Text('MÃ HÓA ĐƠN', style: pw.TextStyle(font: fontBold, fontSize: 10, color: PdfColors.blue800)),
                        pw.SizedBox(height: 2),
                        pw.Text('#HD-${order.id ?? "MỚI"}', style: pw.TextStyle(font: fontBold, fontSize: 13)),
                      ],
                    ),
                  ),
                ],
              ),
              pw.SizedBox(height: 12),
              pw.Divider(thickness: 1, color: PdfColors.grey300),
              pw.SizedBox(height: 12),

              // TIÊU ĐỀ HÓA ĐƠN
              pw.Center(
                child: pw.Column(
                  children: [
                    pw.Text(
                      'HÓA ĐƠN BÁN HÀNG',
                      style: pw.TextStyle(font: fontBold, fontSize: 20, color: PdfColors.blue900),
                    ),
                    pw.SizedBox(height: 4),
                    pw.Text(
                      'Ngày xuất: ${_dateFormat.format(parsedDate)}',
                      style: pw.TextStyle(font: fontItalic, fontSize: 10, color: PdfColors.grey700),
                    ),
                  ],
                ),
              ),
              pw.SizedBox(height: 16),

              // KHỐI THÔNG TIN KHÁCH HÀNG & GIAO HÀNG
              pw.Container(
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
                          pw.RichText(
                            text: pw.TextSpan(
                              children: [
                                pw.TextSpan(text: 'Khách hàng: ', style: pw.TextStyle(font: fontBold, fontSize: 10)),
                                pw.TextSpan(text: order.customerName ?? 'Khách lẻ vãng lai', style: const pw.TextStyle(fontSize: 10)),
                              ],
                            ),
                          ),
                          pw.SizedBox(height: 4),
                          pw.RichText(
                            text: pw.TextSpan(
                              children: [
                                pw.TextSpan(text: 'Số điện thoại: ', style: pw.TextStyle(font: fontBold, fontSize: 10)),
                                pw.TextSpan(text: order.customerPhone ?? '---', style: const pw.TextStyle(fontSize: 10)),
                              ],
                            ),
                          ),
                          pw.SizedBox(height: 4),
                          pw.RichText(
                            text: pw.TextSpan(
                              children: [
                                pw.TextSpan(text: 'Địa chỉ giao: ', style: pw.TextStyle(font: fontBold, fontSize: 10)),
                                pw.TextSpan(text: order.shippingAddress ?? 'Tại quầy kho', style: const pw.TextStyle(fontSize: 10)),
                              ],
                            ),
                          ),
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
              ),
              pw.SizedBox(height: 16),

              // BẢNG CHI TIẾT SẢN PHẨM
              pw.Table(
                border: pw.TableBorder.all(color: PdfColors.grey300, width: 0.5),
                columnWidths: const {
                  0: pw.FixedColumnWidth(28),  // STT
                  1: pw.FixedColumnWidth(65),  // SKU
                  2: pw.FlexColumnWidth(3),    // Tên món
                  3: pw.FixedColumnWidth(40),  // ĐVT
                  4: pw.FixedColumnWidth(35),  // SL
                  5: pw.FixedColumnWidth(75),  // Đơn giá
                  6: pw.FixedColumnWidth(85),  // Thành tiền
                },
                children: [
                  // Tiêu đề bảng
                  pw.TableRow(
                    decoration: const pw.BoxDecoration(color: PdfColors.blue800),
                    children: [
                      _buildTableHeaderCell('STT', fontBold, align: pw.TextAlign.center),
                      _buildTableHeaderCell('Mã SKU', fontBold),
                      _buildTableHeaderCell('Tên sản phẩm', fontBold),
                      _buildTableHeaderCell('ĐVT', fontBold, align: pw.TextAlign.center),
                      _buildTableHeaderCell('SL', fontBold, align: pw.TextAlign.center),
                      _buildTableHeaderCell('Đơn giá (đ)', fontBold, align: pw.TextAlign.right),
                      _buildTableHeaderCell('Thành tiền (đ)', fontBold, align: pw.TextAlign.right),
                    ],
                  ),
                  // Các dòng sản phẩm
                  ...List.generate(order.items.length, (index) {
                    final item = order.items[index];
                    final rowColor = index.isEven ? PdfColors.white : PdfColors.grey50;
                    final lineTotal = item.quantity * item.price;

                    return pw.TableRow(
                      decoration: pw.BoxDecoration(color: rowColor),
                      children: [
                        _buildTableCell('${index + 1}', align: pw.TextAlign.center),
                        _buildTableCell(item.productSku ?? 'SP-${item.productId}'),
                        _buildTableCell(item.productName ?? 'Sản phẩm #${item.productId}', fontBold: fontBold),
                        _buildTableCell(item.unit ?? 'Cái', align: pw.TextAlign.center),
                        _buildTableCell('${item.quantity}', align: pw.TextAlign.center),
                        _buildTableCell(_currencyFormat.format(item.price), align: pw.TextAlign.right),
                        _buildTableCell(_currencyFormat.format(lineTotal), align: pw.TextAlign.right, fontBold: fontBold),
                      ],
                    );
                  }),
                ],
              ),
              pw.SizedBox(height: 14),

              // KHỐI TỔNG KẾT TIỀN HÀNG
              pw.Row(
                mainAxisAlignment: pw.MainAxisAlignment.spaceBetween,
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
                      color: PdfColors.blue50,
                      borderRadius: pw.BorderRadius.circular(6),
                      border: pw.Border.all(color: PdfColors.blue200),
                    ),
                    child: pw.Column(
                      crossAxisAlignment: pw.CrossAxisAlignment.end,
                      children: [
                        pw.Row(
                          mainAxisSize: pw.MainAxisSize.min,
                          children: [
                            pw.Text('TỔNG TIỀN HÀNG: ', style: pw.TextStyle(font: fontBold, fontSize: 11, color: PdfColors.blue900)),
                            pw.Text(
                              '${_currencyFormat.format(order.totalAmount)} đ',
                              style: pw.TextStyle(font: fontBold, fontSize: 15, color: PdfColors.blue900),
                            ),
                          ],
                        ),
                        pw.SizedBox(height: 3),
                        pw.Row(
                          mainAxisSize: pw.MainAxisSize.min,
                          children: [
                            pw.Text('Đã thanh toán: ', style: const pw.TextStyle(fontSize: 10, color: PdfColors.grey800)),
                            pw.Text(
                              '${_currencyFormat.format(order.paidAmount)} đ',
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
                                '${_currencyFormat.format(order.debtAmount)} đ',
                                style: pw.TextStyle(font: fontBold, fontSize: 12, color: PdfColors.red700),
                              ),
                            ],
                          ),
                        ],
                      ],
                    ),
                  ),
                ],
              ),
              pw.SizedBox(height: 24),

              // MÃ QR XÁC THỰC & CHỮ KÝ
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
                      pw.Text('Quét kiểm tra hóa đơn', style: pw.TextStyle(fontSize: 8, font: fontItalic, color: PdfColors.grey700)),
                    ],
                  ),
                  pw.Row(
                    children: [
                      pw.Column(
                        children: [
                          pw.Text('Người nhận hàng', style: pw.TextStyle(font: fontBold, fontSize: 10)),
                          pw.Text('(Ký, ghi rõ họ tên)', style: pw.TextStyle(font: fontItalic, fontSize: 8)),
                          pw.SizedBox(height: 45),
                        ],
                      ),
                      pw.SizedBox(width: 48),
                      pw.Column(
                        children: [
                          pw.Text('Người lập phiếu', style: pw.TextStyle(font: fontBold, fontSize: 10)),
                          pw.Text('(Ký, ghi rõ họ tên)', style: pw.TextStyle(font: fontItalic, fontSize: 8)),
                          pw.SizedBox(height: 45),
                        ],
                      ),
                    ],
                  ),
                ],
              ),
              pw.Spacer(),

              // CHÂN TRANG LỜI CẢM ƠN
              pw.Divider(thickness: 0.5, color: PdfColors.grey300),
              pw.Center(
                child: pw.Text(
                  'Cảm ơn Quý khách đã tin tưởng và đồng hành cùng chúng tôi!',
                  style: pw.TextStyle(font: fontItalic, fontSize: 9, color: PdfColors.grey700),
                ),
              ),
            ],
          );
        },
      ),
    );

    return doc.save();
  }

  /// 2. Tạo file PDF Báo cáo tổng quan hoạt động kho & Doanh thu
  static Future<Uint8List> generateOverviewReportPdf({
    required OverviewReportModel overview,
  }) async {
    final doc = pw.Document();

    final fonts = await _loadVietnameseFonts();
    final fontRegular = fonts.regular;
    final fontBold = fonts.bold;
    final fontItalic = fonts.italic;

    final theme = pw.ThemeData.withFont(
      base: fontRegular,
      bold: fontBold,
      italic: fontItalic,
    );

    final now = DateTime.now();

    doc.addPage(
      pw.Page(
        pageFormat: PdfPageFormat.a4,
        theme: theme,
        margin: const pw.EdgeInsets.all(32),
        build: (pw.Context context) {
          return pw.Column(
            crossAxisAlignment: pw.CrossAxisAlignment.start,
            children: [
              // HEADER
              pw.Row(
                mainAxisAlignment: pw.MainAxisAlignment.spaceBetween,
                children: [
                  pw.Column(
                    crossAxisAlignment: pw.CrossAxisAlignment.start,
                    children: [
                      pw.Text(
                        'HỆ THỐNG QUẢN LÝ KHO KHO-PRO',
                        style: pw.TextStyle(font: fontBold, fontSize: 16, color: PdfColors.blue800),
                      ),
                      pw.Text('BÁO CÁO TỔNG QUAN TỒN KHO & DOANH THU', style: pw.TextStyle(font: fontBold, fontSize: 14)),
                    ],
                  ),
                  pw.Text('Ngày lập: ${_dateFormat.format(now)}', style: pw.TextStyle(font: fontItalic, fontSize: 9)),
                ],
              ),
              pw.SizedBox(height: 12),
              pw.Divider(thickness: 1, color: PdfColors.grey300),
              pw.SizedBox(height: 12),

              // KPI CARDS
              pw.Row(
                children: [
                  _buildPdfKpiCard('TỔNG DOANH THU', '${_currencyFormat.format(overview.totalRevenue)} đ', PdfColors.green700, fontBold),
                  pw.SizedBox(width: 12),
                  _buildPdfKpiCard(
                    'LỢI NHUẬN GỘP (${overview.profitMargin.toStringAsFixed(1)}%)',
                    '${_currencyFormat.format(overview.grossProfit)} đ',
                    PdfColors.teal700,
                    fontBold,
                  ),
                ],
              ),
              pw.SizedBox(height: 12),
              pw.Row(
                children: [
                  _buildPdfKpiCard('GIÁ TRỊ TỒN KHO (BÁN)', '${_currencyFormat.format(overview.totalInventoryValue)} đ', PdfColors.blue700, fontBold),
                  pw.SizedBox(width: 12),
                  _buildPdfKpiCard('CÔNG NỢ KHÁCH HÀNG', '${_currencyFormat.format(overview.totalCustomerDebt)} đ (${overview.debtOrdersCount} đơn)', PdfColors.orange800, fontBold),
                ],
              ),
              pw.SizedBox(height: 12),
              pw.Row(
                children: [
                  _buildPdfKpiCard('CẢNH BÁO TỒN KHO', '${overview.lowStockProducts.length} mặt hàng', PdfColors.red700, fontBold),
                  pw.SizedBox(width: 12),
                  _buildPdfKpiCard('TỔNG SẢN PHẨM', '${overview.totalProducts} sản phẩm', PdfColors.purple700, fontBold),
                ],
              ),
              pw.SizedBox(height: 20),

              // TOP 5 BÁN CHẠY
              pw.Text('TOP 5 SẢN PHẨM BÁN CHẠY NHẤT', style: pw.TextStyle(font: fontBold, fontSize: 12, color: PdfColors.blue900)),
              pw.SizedBox(height: 8),
              pw.Table(
                border: pw.TableBorder.all(color: PdfColors.grey300, width: 0.5),
                children: [
                  pw.TableRow(
                    decoration: const pw.BoxDecoration(color: PdfColors.blue800),
                    children: [
                      _buildTableHeaderCell('STT', fontBold, align: pw.TextAlign.center),
                      _buildTableHeaderCell('Tên sản phẩm', fontBold),
                      _buildTableHeaderCell('Số lượng đã bán', fontBold, align: pw.TextAlign.center),
                      _buildTableHeaderCell('Doanh thu (đ)', fontBold, align: pw.TextAlign.right),
                    ],
                  ),
                  ...List.generate(overview.topSellingProducts.length, (index) {
                    final item = overview.topSellingProducts[index];
                    return pw.TableRow(
                      decoration: pw.BoxDecoration(color: index.isEven ? PdfColors.white : PdfColors.grey50),
                      children: [
                        _buildTableCell('${index + 1}', align: pw.TextAlign.center),
                        _buildTableCell(item.productName, fontBold: fontBold),
                        _buildTableCell('${item.totalSold}', align: pw.TextAlign.center),
                        _buildTableCell(_currencyFormat.format(item.totalRevenue), align: pw.TextAlign.right, fontBold: fontBold),
                      ],
                    );
                  }),
                ],
              ),
              pw.SizedBox(height: 20),

              // CẢNH BÁO SẮP HẾT HÀNG
              pw.Text('DANH SÁCH MẶT HÀNG DƯỚI ĐỊNH MỨC AN TOÀN', style: pw.TextStyle(font: fontBold, fontSize: 12, color: PdfColors.red800)),
              pw.SizedBox(height: 8),
              if (overview.lowStockProducts.isEmpty)
                pw.Container(
                  padding: const pw.EdgeInsets.all(12),
                  decoration: pw.BoxDecoration(color: PdfColors.green50, borderRadius: pw.BorderRadius.circular(4)),
                  child: pw.Center(
                    child: pw.Text('Kho hàng an toàn: Toàn bộ sản phẩm đều đạt định mức tồn tối thiểu!', style: pw.TextStyle(color: PdfColors.green800)),
                  ),
                )
              else
                pw.Table(
                  border: pw.TableBorder.all(color: PdfColors.grey300, width: 0.5),
                  children: [
                    pw.TableRow(
                      decoration: const pw.BoxDecoration(color: PdfColors.red800),
                      children: [
                        _buildTableHeaderCell('Mã SKU', fontBold),
                        _buildTableHeaderCell('Tên sản phẩm', fontBold),
                        _buildTableHeaderCell('Tồn hiện tại', fontBold, align: pw.TextAlign.center),
                        _buildTableHeaderCell('Định mức tối thiểu', fontBold, align: pw.TextAlign.center),
                      ],
                    ),
                    ...List.generate(overview.lowStockProducts.length, (index) {
                      final item = overview.lowStockProducts[index];
                      return pw.TableRow(
                        decoration: pw.BoxDecoration(color: index.isEven ? PdfColors.white : PdfColors.grey50),
                        children: [
                          _buildTableCell(item.sku),
                          _buildTableCell(item.name, fontBold: fontBold),
                          _buildTableCell('${item.stockQuantity}', align: pw.TextAlign.center, fontBold: fontBold),
                          _buildTableCell('${item.minStockLevel}', align: pw.TextAlign.center),
                        ],
                      );
                    }),
                  ],
                ),

              pw.Spacer(),

              // CHỮ KÝ XÁC NHẬN
              pw.Row(
                mainAxisAlignment: pw.MainAxisAlignment.spaceBetween,
                children: [
                  pw.Column(
                    children: [
                      pw.Text('Kế toán kho', style: pw.TextStyle(font: fontBold, fontSize: 10)),
                      pw.Text('(Ký, ghi rõ họ tên)', style: pw.TextStyle(font: fontItalic, fontSize: 8)),
                      pw.SizedBox(height: 40),
                    ],
                  ),
                  pw.Column(
                    children: [
                      pw.Text('Giám đốc / Quản lý kho', style: pw.TextStyle(font: fontBold, fontSize: 10)),
                      pw.Text('(Ký, đóng dấu)', style: pw.TextStyle(font: fontItalic, fontSize: 8)),
                      pw.SizedBox(height: 40),
                    ],
                  ),
                ],
              ),
            ],
          );
        },
      ),
    );

    return doc.save();
  }

  /// 3. Xuất danh mục sản phẩm ra file Excel CSV (UTF-8 BOM hỗ trợ Excel tiếng Việt)
  static Future<File> exportProductsToCsv(List<ProductModel> products) async {
    final buffer = StringBuffer();
    // Thêm BOM UTF-8 (\uFEFF) để Excel hiển thị tiếng Việt không bị lỗi font
    buffer.write('\uFEFF');
    buffer.writeln('ID,Mã SKU,Tên sản phẩm,Danh mục ID,Tồn kho,Định mức tối thiểu,Giá vốn (đ),Giá bán (đ),Lợi nhuận/SP (đ),Ngày tạo');

    for (final p in products) {
      final line = [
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
      ].join(',');
      buffer.writeln(line);
    }

    final tempDir = await getTemporaryDirectory();
    final file = File('${tempDir.path}/danh_muc_san_pham_${DateTime.now().millisecondsSinceEpoch}.csv');
    await file.writeAsString(buffer.toString());
    return file;
  }

  /// 4. Xuất danh sách đơn hàng ra file Excel CSV
  static Future<File> exportOrdersToCsv(List<OrderModel> orders) async {
    final buffer = StringBuffer();
    buffer.write('\uFEFF');
    buffer.writeln('Mã đơn hàng,Ngày đặt,Khách hàng ID,Tên khách hàng,Số điện thoại,Trạng thái,Địa chỉ giao hàng,Tổng tiền (đ),Đã thanh toán (đ),Còn nợ (đ),Nhân viên lập');

    for (final o in orders) {
      final line = [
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
      ].join(',');
      buffer.writeln(line);
    }

    final tempDir = await getTemporaryDirectory();
    final file = File('${tempDir.path}/danh_sach_don_hang_${DateTime.now().millisecondsSinceEpoch}.csv');
    await file.writeAsString(buffer.toString());
    return file;
  }

  /// 5. Tạo file PDF In Tem Mã Vạch (Barcode Code-128) cho danh sách sản phẩm
  static Future<Uint8List> generateProductBarcodeLabelsPdf({
    required List<ProductModel> products,
    int copiesPerProduct = 1,
    String shopName = 'KHO-PRO',
  }) async {
    final doc = pw.Document();

    final fonts = await _loadVietnameseFonts();
    final fontRegular = fonts.regular;
    final fontBold = fonts.bold;
    final fontItalic = fonts.italic;

    final theme = pw.ThemeData.withFont(
      base: fontRegular,
      bold: fontBold,
      italic: fontItalic,
    );

    final expandedLabels = <ProductModel>[];
    for (final p in products) {
      final count = copiesPerProduct.clamp(1, 50);
      for (int i = 0; i < count; i++) {
        expandedLabels.add(p);
      }
    }

    // Chia thành từng trang (mỗi trang A4 tối đa 15 tem = 5 hàng x 3 cột) để không bao giờ lỗi tràn trang
    const int labelsPerPage = 15;
    final int totalPages = (expandedLabels.length / labelsPerPage).ceil().clamp(1, 100);

    for (int pageIndex = 0; pageIndex < totalPages; pageIndex++) {
      final start = pageIndex * labelsPerPage;
      final end = (start + labelsPerPage).clamp(0, expandedLabels.length);
      final pageLabels = expandedLabels.isEmpty
          ? <ProductModel>[]
          : expandedLabels.sublist(start, end);

      doc.addPage(
        pw.Page(
          pageFormat: PdfPageFormat.a4,
          theme: theme,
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
                        style: pw.TextStyle(font: fontBold, fontSize: 12, color: PdfColors.blue900),
                      ),
                      pw.Text(
                        'Trang ${pageIndex + 1}/$totalPages • Tổng: ${expandedLabels.length} tem',
                        style: pw.TextStyle(font: fontRegular, fontSize: 9, color: PdfColors.grey700),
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
                          pw.Text(
                            shopName,
                            style: pw.TextStyle(font: fontBold, fontSize: 7.5, color: PdfColors.blue800),
                          ),
                          pw.SizedBox(height: 2),
                          pw.Text(
                            product.name,
                            maxLines: 2,
                            textAlign: pw.TextAlign.center,
                            style: pw.TextStyle(font: fontBold, fontSize: 8.5),
                          ),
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
                            'Giá: ${_currencyFormat.format(product.price)} đ',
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

  /// 6. Tạo file PDF Phiếu Nhập Kho / Phiếu Xuất Kho chuẩn mẫu
  static Future<Uint8List> generateInventoryVoucherPdf({
    required InventoryVoucherModel voucher,
    String shopName = 'KHO HÀNG THÔNG MINH KHO-PRO',
    String shopAddress = '720A Điện Biên Phủ, TP. Hồ Chí Minh',
    String shopPhone = '028.3899.6831',
    String shopHotline = '0909 123 456',
  }) async {
    final doc = pw.Document();
    final fonts = await _loadVietnameseFonts();
    final fontRegular = fonts.regular;
    final fontBold = fonts.bold;
    final fontItalic = fonts.italic;

    final theme = pw.ThemeData.withFont(
      base: fontRegular,
      bold: fontBold,
      italic: fontItalic,
    );

    DateTime vDate;
    try {
      vDate = DateTime.parse(voucher.voucherDate).toLocal();
    } catch (_) {
      vDate = DateTime.now();
    }

    final dayStr = vDate.day.toString().padLeft(2, '0');
    final monthStr = vDate.month.toString().padLeft(2, '0');
    final yearStr = vDate.year.toString();
    final timeFmt = DateFormat('HH:mm');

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

    final items = voucher.items;
    const int minRows = 6;
    final int rowCount = items.length > minRows ? items.length : minRows;

    final List<pw.TableRow> tableRows = [
      pw.TableRow(
        decoration: const pw.BoxDecoration(color: PdfColors.grey200),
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
        DateTime itemDt;
        try {
          itemDt = DateTime.parse(item.transactionDate).toLocal();
        } catch (_) {
          itemDt = vDate;
        }
        final prodName = item.productName ?? 'Sản phẩm #${item.productId}';
        final skuPart = (item.productSku != null && item.productSku!.isNotEmpty)
            ? ' (${item.productSku})'
            : '';
        final uPrice = item.unitPrice;
        final lTotal = item.lineTotal > 0 ? item.lineTotal : (item.quantity.abs() * uPrice);

        tableRows.add(
          pw.TableRow(
            children: [
              _voucherBodyCell(timeFmt.format(itemDt), align: pw.TextAlign.center),
              _voucherBodyCell('$prodName$skuPart', font: fontBold),
              _voucherBodyCell(item.unit ?? 'Cái', align: pw.TextAlign.center),
              _voucherBodyCell('${item.quantity}', align: pw.TextAlign.center, font: fontBold),
              _voucherBodyCell(_currencyFormat.format(uPrice), align: pw.TextAlign.right),
              _voucherBodyCell(_currencyFormat.format(lTotal), align: pw.TextAlign.right, font: fontBold),
              _voucherBodyCell(item.note ?? ''),
            ],
          ),
        );
      } else {
        tableRows.add(
          pw.TableRow(
            children: List.generate(7, (_) => _voucherBodyCell(' ')),
          ),
        );
      }
    }

    // Dòng TỔNG:
    tableRows.add(
      pw.TableRow(
        decoration: const pw.BoxDecoration(color: PdfColors.grey100),
        children: [
          _voucherBodyCell('TỔNG:', align: pw.TextAlign.center, font: fontBold),
          _voucherBodyCell('(${items.length} mặt hàng)', font: fontItalic),
          _voucherBodyCell(''),
          _voucherBodyCell('${voucher.totalQuantity}', align: pw.TextAlign.center, font: fontBold),
          _voucherBodyCell(''),
          _voucherBodyCell(
            _currencyFormat.format(voucher.totalAmount),
            align: pw.TextAlign.right,
            font: fontBold,
            color: PdfColors.red800,
          ),
          _voucherBodyCell(''),
        ],
      ),
    );

    doc.addPage(
      pw.Page(
        pageFormat: PdfPageFormat.a4,
        theme: theme,
        margin: const pw.EdgeInsets.all(24),
        build: (pw.Context context) {
          return pw.Column(
            crossAxisAlignment: pw.CrossAxisAlignment.start,
            children: [
              // HEADER 3 CỘT CHUẨN MẪU
              pw.Row(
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
                        pw.Text(
                          'Ngày $dayStr tháng $monthStr năm $yearStr',
                          style: pw.TextStyle(font: fontItalic, fontSize: 9.5),
                        ),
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
                            pw.TextSpan(
                              text: voucher.displayNumber,
                              style: pw.TextStyle(font: fontBold, fontSize: 14, color: PdfColors.red700),
                            ),
                          ],
                        ),
                      ),
                    ),
                  ),
                ],
              ),
              pw.SizedBox(height: 8),
              pw.Divider(thickness: 0.8, color: PdfColors.grey500),
              pw.SizedBox(height: 6),

              // KHỐI THÔNG TIN ĐỐI TÁC & KHO
              pw.Container(
                padding: const pw.EdgeInsets.only(bottom: 3),
                decoration: const pw.BoxDecoration(
                  border: pw.Border(bottom: pw.BorderSide(color: PdfColors.grey400, width: 0.5)),
                ),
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
                decoration: const pw.BoxDecoration(
                  border: pw.Border(bottom: pw.BorderSide(color: PdfColors.grey400, width: 0.5)),
                ),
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
              if (voucher.note != null && voucher.note!.isNotEmpty) ...[
                pw.SizedBox(height: 5),
                pw.RichText(
                  text: pw.TextSpan(
                    children: [
                      pw.TextSpan(text: 'Diễn giải / Ghi chú: ', style: pw.TextStyle(font: fontBold, fontSize: 9)),
                      pw.TextSpan(text: voucher.note!, style: pw.TextStyle(font: fontItalic, fontSize: 9)),
                    ],
                  ),
                ),
              ],
              pw.SizedBox(height: 10),

              // BẢNG 7 CỘT CHUẨN MẪU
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

              // 5 Ô CHỮ KÝ CHUẨN MẪU
              pw.Row(
                mainAxisAlignment: pw.MainAxisAlignment.spaceBetween,
                crossAxisAlignment: pw.CrossAxisAlignment.start,
                children: [
                  _voucherSignatureCol('Người giao', voucher.delivererName, fontBold, fontItalic),
                  _voucherSignatureCol(
                    'Thủ kho',
                    voucher.warehouseKeeperName ?? voucher.createdByName,
                    fontBold,
                    fontItalic,
                  ),
                  _voucherSignatureCol('Người nhận', voucher.receiverName, fontBold, fontItalic),
                  _voucherSignatureCol('Kế toán', voucher.accountantName, fontBold, fontItalic),
                  _voucherSignatureCol('Quản lý kho', voucher.managerName, fontBold, fontItalic),
                ],
              ),
            ],
          );
        },
      ),
    );

    return doc.save();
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

  static pw.Widget _voucherSignatureCol(
    String role,
    String? name,
    pw.Font fontBold,
    pw.Font fontItalic,
  ) {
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

  /// 7. Chia sẻ file CSV trực tiếp qua Zalo / Email / Google Drive
  static Future<void> shareCsvFile(File file, String subject) async {
    await SharePlus.instance.share(
      ShareParams(
        files: [XFile(file.path)],
        subject: subject,
        text: '$subject - Xuất từ Hệ thống Kho Pro',
      ),
    );
  }

  // --- Helper Widgets for PDF ---
  static pw.Widget _buildTableHeaderCell(String text, pw.Font fontBold, {pw.TextAlign align = pw.TextAlign.left}) {
    return pw.Padding(
      padding: const pw.EdgeInsets.symmetric(horizontal: 6, vertical: 5),
      child: pw.Text(
        text,
        textAlign: align,
        style: pw.TextStyle(font: fontBold, fontSize: 8.5, color: PdfColors.white),
      ),
    );
  }

  static pw.Widget _buildTableCell(String text, {pw.TextAlign align = pw.TextAlign.left, pw.Font? fontBold}) {
    return pw.Padding(
      padding: const pw.EdgeInsets.symmetric(horizontal: 6, vertical: 4.5),
      child: pw.Text(
        text,
        textAlign: align,
        style: pw.TextStyle(font: fontBold, fontSize: 8.5),
      ),
    );
  }

  static pw.Widget _buildPdfKpiCard(String title, String value, PdfColor color, pw.Font fontBold) {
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
            pw.Text(title, style: pw.TextStyle(fontSize: 8.5, color: PdfColors.grey700)),
            pw.SizedBox(height: 4),
            pw.Text(value, style: pw.TextStyle(font: fontBold, fontSize: 13, color: color)),
          ],
        ),
      ),
    );
  }

  static String _escapeCsv(String value) {
    if (value.contains(',') || value.contains('"') || value.contains('\n')) {
      return '"${value.replaceAll('"', '""')}"';
    }
    return value;
  }
}
