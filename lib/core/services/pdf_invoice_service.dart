import 'dart:io';
import 'dart:typed_data';
import 'package:share_plus/share_plus.dart';
import '../../data/models/inventory_voucher_model.dart';
import '../../data/models/order_model.dart';
import '../../data/models/product_model.dart';
import '../../data/models/report_model.dart';
import 'pdf/inventory_voucher_pdf_builder.dart';
import 'pdf/order_invoice_pdf_builder.dart';
import 'pdf/report_pdf_builder.dart';

/// Facade thống nhất giữ nguyên toàn bộ chữ ký API cũ, điều phối sang các PDF Builder chuyên biệt.
class PdfInvoiceService {
  static Future<Uint8List> generateOrderInvoicePdf({
    required OrderModel order,
    String shopName = 'KHO HÀNG THÔNG MINH KHO-PRO',
    String shopAddress = 'Tòa nhà Landmark, 720A Điện Biên Phủ, TP. Hồ Chí Minh',
    String shopPhone = '0909 123 456',
    String shopEmail = 'support@khohangpro.vn',
  }) {
    return OrderInvoicePdfBuilder.build(
      order: order,
      shopName: shopName,
      shopAddress: shopAddress,
      shopPhone: shopPhone,
      shopEmail: shopEmail,
    );
  }

  static Future<Uint8List> generateOverviewReportPdf({
    required OverviewReportModel overview,
  }) {
    return ReportPdfBuilder.buildOverviewReport(overview: overview);
  }

  static Future<Uint8List> generateProductBarcodeLabelsPdf({
    required List<ProductModel> products,
    int copiesPerProduct = 1,
    String shopName = 'KHO-PRO',
  }) {
    return ReportPdfBuilder.buildBarcodeLabels(
      products: products,
      copiesPerProduct: copiesPerProduct,
      shopName: shopName,
    );
  }

  static Future<Uint8List> generateInventoryVoucherPdf({
    required InventoryVoucherModel voucher,
    String shopName = 'KHO HÀNG THÔNG MINH KHO-PRO',
    String shopAddress = '720A Điện Biên Phủ, TP. Hồ Chí Minh',
    String shopPhone = '028.3899.6831',
    String shopHotline = '0909 123 456',
  }) {
    return InventoryVoucherPdfBuilder.build(
      voucher: voucher,
      shopName: shopName,
      shopAddress: shopAddress,
      shopPhone: shopPhone,
      shopHotline: shopHotline,
    );
  }

  static Future<File> exportProductsToCsv(List<ProductModel> products) =>
      ReportPdfBuilder.exportProductsToCsv(products);

  static Future<File> exportOrdersToCsv(List<OrderModel> orders) =>
      ReportPdfBuilder.exportOrdersToCsv(orders);

  static Future<void> shareCsvFile(File file, String subject) async {
    await SharePlus.instance.share(
      ShareParams(
        files: [XFile(file.path)],
        subject: subject,
        text: '$subject - Xuất từ Hệ thống Kho Pro',
      ),
    );
  }
}
