import 'package:flutter/services.dart' show rootBundle;
import 'package:intl/intl.dart';
import 'package:pdf/pdf.dart';
import 'package:pdf/widgets.dart' as pw;
import 'package:printing/printing.dart';

class PdfFontBundle {
  final pw.Font regular;
  final pw.Font bold;
  final pw.Font italic;

  const PdfFontBundle({
    required this.regular,
    required this.bold,
    required this.italic,
  });

  pw.ThemeData toThemeData() => pw.ThemeData.withFont(
        base: regular,
        bold: bold,
        italic: italic,
      );
}

/// Tài nguyên dùng chung cho phân hệ xuất chứng từ PDF KhoXR:
/// Bảng màu thương hiệu, nạp & cache Font Roboto tiếng Việt, format VNĐ/Ngày, Header/Footer.
class PdfDocumentTheme {
  static final currencyFormat = NumberFormat('#,###', 'vi_VN');
  static final dateFormat = DateFormat('dd/MM/yyyy HH:mm');
  static final timeFormat = DateFormat('HH:mm');

  static const PdfColor brandPrimary = PdfColors.blue800;
  static const PdfColor brandDark = PdfColors.blue900;
  static const PdfColor brandAccentTint = PdfColors.blue50;
  static const PdfColor brandBorderTint = PdfColors.blue200;

  static PdfFontBundle? _cachedFonts;

  static Future<pw.Font?> _tryLoadSingleFont(String assetPath) async {
    try {
      final data = await rootBundle.load(assetPath);
      if (data.lengthInBytes > 0) {
        return pw.Font.ttf(data);
      }
    } catch (_) {}
    return null;
  }

  /// Tải font Roboto tiếng Việt (có bộ đệm cache, fallback an toàn khi offline/test).
  static Future<PdfFontBundle> loadVietnameseFonts() async {
    if (_cachedFonts != null) return _cachedFonts!;

    pw.Font? regular = await _tryLoadSingleFont('assets/fonts/Roboto-Regular.ttf');
    pw.Font? bold = await _tryLoadSingleFont('assets/fonts/Roboto-Bold.ttf');
    pw.Font? italic = await _tryLoadSingleFont('assets/fonts/Roboto-Italic.ttf');

    if (regular == null || bold == null || italic == null) {
      try {
        regular ??= await PdfGoogleFonts.robotoRegular().timeout(const Duration(seconds: 3));
        bold ??= await PdfGoogleFonts.robotoBold().timeout(const Duration(seconds: 3));
        italic ??= await PdfGoogleFonts.robotoItalic().timeout(const Duration(seconds: 3));
      } catch (_) {}
    }

    final bundle = PdfFontBundle(
      regular: regular ?? pw.Font.helvetica(),
      bold: bold ?? regular ?? pw.Font.helveticaBold(),
      italic: italic ?? regular ?? pw.Font.helveticaOblique(),
    );

    if (regular != null) {
      _cachedFonts = bundle;
    }
    return bundle;
  }

  static String formatVnd(num amount) => '${currencyFormat.format(amount)} đ';

  static DateTime parseDateOrNow(String? iso) {
    if (iso == null || iso.isEmpty) return DateTime.now();
    try {
      return DateTime.parse(iso).toLocal();
    } catch (_) {
      return DateTime.now();
    }
  }

  static pw.Widget buildShopHeader({
    required String shopName,
    required String shopAddress,
    required String shopPhone,
    required String shopEmail,
    required String badgeTitle,
    required String badgeCode,
    required pw.Font fontBold,
  }) {
    return pw.Row(
      mainAxisAlignment: pw.MainAxisAlignment.spaceBetween,
      crossAxisAlignment: pw.CrossAxisAlignment.start,
      children: [
        pw.Expanded(
          child: pw.Column(
            crossAxisAlignment: pw.CrossAxisAlignment.start,
            children: [
              pw.Text(
                shopName,
                style: pw.TextStyle(font: fontBold, fontSize: 17, color: brandPrimary),
              ),
              pw.SizedBox(height: 4),
              pw.Text('Địa chỉ: $shopAddress', style: const pw.TextStyle(fontSize: 9)),
              pw.Text('Hotline: $shopPhone  |  Email: $shopEmail', style: const pw.TextStyle(fontSize: 9)),
            ],
          ),
        ),
        pw.SizedBox(width: 12),
        pw.Container(
          padding: const pw.EdgeInsets.symmetric(horizontal: 10, vertical: 6),
          decoration: pw.BoxDecoration(
            border: pw.Border.all(color: brandPrimary, width: 1.5),
            borderRadius: pw.BorderRadius.circular(6),
          ),
          child: pw.Column(
            children: [
              pw.Text(badgeTitle, style: pw.TextStyle(font: fontBold, fontSize: 9.5, color: brandPrimary)),
              pw.SizedBox(height: 2),
              pw.Text(badgeCode, style: pw.TextStyle(font: fontBold, fontSize: 13)),
            ],
          ),
        ),
      ],
    );
  }

  static pw.Widget buildPageFooter(pw.Context context, pw.Font fontItalic, {String? note}) {
    return pw.Column(
      mainAxisSize: pw.MainAxisSize.min,
      children: [
        pw.Divider(thickness: 0.5, color: PdfColors.grey300),
        pw.Row(
          mainAxisAlignment: pw.MainAxisAlignment.spaceBetween,
          children: [
            pw.Text(
              note ?? 'Hệ thống Quản lý Kho Hàng Thông Minh KhoXR Pro',
              style: pw.TextStyle(font: fontItalic, fontSize: 8.5, color: PdfColors.grey700),
            ),
            pw.Text(
              'Trang ${context.pageNumber} / ${context.pagesCount}',
              style: pw.TextStyle(font: fontItalic, fontSize: 8.5, color: PdfColors.grey700),
            ),
          ],
        ),
      ],
    );
  }

  static pw.Widget buildTableHeaderCell(
    String text,
    pw.Font fontBold, {
    pw.TextAlign align = pw.TextAlign.left,
    PdfColor textColor = PdfColors.white,
  }) {
    return pw.Padding(
      padding: const pw.EdgeInsets.symmetric(horizontal: 6, vertical: 5),
      child: pw.Text(
        text,
        textAlign: align,
        style: pw.TextStyle(font: fontBold, fontSize: 8.5, color: textColor),
      ),
    );
  }

  static pw.Widget buildTableCell(
    String text, {
    pw.TextAlign align = pw.TextAlign.left,
    pw.Font? font,
    PdfColor? color,
  }) {
    return pw.Padding(
      padding: const pw.EdgeInsets.symmetric(horizontal: 6, vertical: 4.5),
      child: pw.Text(
        text,
        textAlign: align,
        style: pw.TextStyle(font: font, fontSize: 8.5, color: color ?? PdfColors.black),
      ),
    );
  }

  static pw.Widget buildSignatureBlock({
    required String leftTitle,
    required String rightTitle,
    required pw.Font fontBold,
    required pw.Font fontItalic,
    String? leftSubtitle,
    String? rightSubtitle,
  }) {
    return pw.Row(
      children: [
        pw.Column(
          children: [
            pw.Text(leftTitle, style: pw.TextStyle(font: fontBold, fontSize: 10)),
            pw.Text(leftSubtitle ?? '(Ký, ghi rõ họ tên)', style: pw.TextStyle(font: fontItalic, fontSize: 8)),
            pw.SizedBox(height: 40),
          ],
        ),
        pw.SizedBox(width: 48),
        pw.Column(
          children: [
            pw.Text(rightTitle, style: pw.TextStyle(font: fontBold, fontSize: 10)),
            pw.Text(rightSubtitle ?? '(Ký, ghi rõ họ tên)', style: pw.TextStyle(font: fontItalic, fontSize: 8)),
            pw.SizedBox(height: 40),
          ],
        ),
      ],
    );
  }
}
