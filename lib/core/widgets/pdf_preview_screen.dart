import 'dart:typed_data';
import 'package:flutter/material.dart';
import 'package:pdf/pdf.dart';
import 'package:printing/printing.dart';
import '../theme/app_theme.dart';
import 'glass_widgets.dart';

class PdfPreviewScreen extends StatefulWidget {
  final String title;
  final Future<Uint8List> Function() buildPdf;
  final String pdfFileName;

  const PdfPreviewScreen({
    super.key,
    required this.title,
    required this.buildPdf,
    required this.pdfFileName,
  });

  @override
  State<PdfPreviewScreen> createState() => _PdfPreviewScreenState();
}

class _PdfPreviewScreenState extends State<PdfPreviewScreen> {
  Uint8List? _pdfBytes;
  String? _error;
  bool _isLoading = true;

  @override
  void initState() {
    super.initState();
    _generatePdf();
  }

  Future<void> _generatePdf() async {
    setState(() {
      _isLoading = true;
      _error = null;
    });
    try {
      final bytes = await widget.buildPdf();
      if (mounted) {
        setState(() {
          _pdfBytes = bytes;
          _isLoading = false;
        });
      }
    } catch (e) {
      if (mounted) {
        setState(() {
          _error = e.toString();
          _isLoading = false;
        });
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    return GlassSubPageScaffold(
      title: widget.title,
      subtitle: widget.pdfFileName,
      actions: [
        if (_pdfBytes != null) ...[
          GlassCircleButton(
            size: 38,
            icon: Icons.share_outlined,
            tooltip: 'Chia sẻ PDF',
            onTap: () {
              Printing.sharePdf(bytes: _pdfBytes!, filename: widget.pdfFileName);
            },
          ),
          const SizedBox(width: 8),
          GlassCircleButton(
            size: 38,
            isDark: true,
            icon: Icons.print_rounded,
            iconColor: AppTheme.solarGold,
            tooltip: 'In tài liệu',
            onTap: () {
              Printing.layoutPdf(
                name: widget.pdfFileName,
                onLayout: (_) async => _pdfBytes!,
              );
            },
          ),
        ],
      ],
      body: _isLoading
          ? Center(
              child: GlassCard(
                padding: const EdgeInsets.symmetric(horizontal: 28, vertical: 24),
                child: const Column(
                  mainAxisSize: MainAxisSize.min,
                  children: [
                    CircularProgressIndicator(),
                    SizedBox(height: 16),
                    Text(
                      'Đang kết xuất tài liệu PDF tiếng Việt...',
                      style: TextStyle(
                        fontWeight: FontWeight.w600,
                        color: AppTheme.textPrimary,
                      ),
                    ),
                  ],
                ),
              ),
            )
          : (_error != null
              ? Center(
                  child: Padding(
                    padding: const EdgeInsets.all(24.0),
                    child: GlassCard(
                      child: Column(
                        mainAxisSize: MainAxisSize.min,
                        children: [
                          const Icon(Icons.error_outline_rounded, color: AppTheme.error, size: 46),
                          const SizedBox(height: 12),
                          Text(
                            'Không thể tạo bản xem trước PDF:\n$_error',
                            textAlign: TextAlign.center,
                            style: const TextStyle(color: AppTheme.error),
                          ),
                          const SizedBox(height: 16),
                          ElevatedButton.icon(
                            onPressed: _generatePdf,
                            icon: const Icon(Icons.refresh_rounded, color: AppTheme.solarGold),
                            label: const Text('Thử lại'),
                          ),
                        ],
                      ),
                    ),
                  ),
                )
              : Padding(
                  padding: const EdgeInsets.fromLTRB(12, 4, 12, 12),
                  child: ClipRRect(
                    borderRadius: BorderRadius.circular(24),
                    child: PdfPreview(
                      build: (_) async => _pdfBytes!,
                      initialPageFormat: PdfPageFormat.a4,
                      pdfFileName: widget.pdfFileName,
                      canChangePageFormat: false,
                      canChangeOrientation: false,
                      useActions: false,
                      scrollViewDecoration: const BoxDecoration(
                        color: Colors.transparent,
                      ),
                    ),
                  ),
                )),
    );
  }
}
