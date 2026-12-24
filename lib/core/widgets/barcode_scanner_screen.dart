import 'package:flutter/material.dart';
import 'package:mobile_scanner/mobile_scanner.dart';
import '../theme/app_theme.dart';
import 'glass_widgets.dart';

class BarcodeScannerScreen extends StatefulWidget {
  final String title;

  const BarcodeScannerScreen({
    super.key,
    this.title = 'Quét mã vạch / QR',
  });

  @override
  State<BarcodeScannerScreen> createState() => _BarcodeScannerScreenState();
}

class _BarcodeScannerScreenState extends State<BarcodeScannerScreen> {
  late final MobileScannerController _controller;
  bool _isTorchOn = false;
  bool _isScanned = false;

  @override
  void initState() {
    super.initState();
    _controller = MobileScannerController(
      detectionSpeed: DetectionSpeed.noDuplicates,
      facing: CameraFacing.back,
      torchEnabled: false,
    );
  }

  @override
  void dispose() {
    _controller.dispose();
    super.dispose();
  }

  void _onDetect(BarcodeCapture capture) {
    if (_isScanned) return;

    for (final barcode in capture.barcodes) {
      final code = barcode.rawValue;
      if (code != null && code.trim().isNotEmpty) {
        setState(() {
          _isScanned = true;
        });
        Navigator.pop(context, code.trim());
        break;
      }
    }
  }

  void _showManualInputDialog() {
    final textController = TextEditingController();
    showDialog(
      context: context,
      builder: (ctx) => AlertDialog(
        title: const Text('Nhập mã thủ công'),
        content: TextField(
          controller: textController,
          autofocus: true,
          decoration: const InputDecoration(
            labelText: 'Mã SKU hoặc Barcode',
            hintText: 'VD: SKU001',
          ),
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(ctx),
            child: const Text('Hủy'),
          ),
          ElevatedButton(
            onPressed: () {
              final val = textController.text.trim();
              if (val.isNotEmpty) {
                Navigator.pop(ctx);
                Navigator.pop(context, val);
              }
            },
            child: const Text('Xác nhận'),
          ),
        ],
      ),
    ).whenComplete(textController.dispose);
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      backgroundColor: AppTheme.obsidian,
      body: Stack(
        children: [
          // 1. Camera view
          MobileScanner(
            controller: _controller,
            onDetect: _onDetect,
            errorBuilder: (context, error) {
              return Center(
                child: Padding(
                  padding: const EdgeInsets.all(24.0),
                  child: GlassCard(
                    variant: GlassCardVariant.obsidian,
                    child: Column(
                      mainAxisSize: MainAxisSize.min,
                      children: [
                        const Icon(Icons.camera_alt_outlined, color: AppTheme.solarGold, size: 54),
                        const SizedBox(height: 14),
                        Text(
                          'Không thể khởi động camera: ${error.errorCode}',
                          style: const TextStyle(color: AppTheme.textOnDark),
                          textAlign: TextAlign.center,
                        ),
                        const SizedBox(height: 18),
                        GlassGoldActionButton(
                          label: 'Nhập mã thủ công',
                          icon: Icons.keyboard_rounded,
                          onTap: _showManualInputDialog,
                        ),
                      ],
                    ),
                  ),
                ),
              );
            },
          ),

          // 2. Top Floating Glass Header
          SafeArea(
            child: Padding(
              padding: const EdgeInsets.fromLTRB(16, 10, 16, 0),
              child: Row(
                children: [
                  GlassCircleButton(
                    icon: Icons.arrow_back_rounded,
                    onTap: () => Navigator.pop(context),
                  ),
                  const SizedBox(width: 12),
                  Expanded(
                    child: Container(
                      padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 9),
                      decoration: BoxDecoration(
                        color: AppTheme.obsidian.withValues(alpha: 0.75),
                        borderRadius: BorderRadius.circular(999),
                        border: Border.all(color: Colors.white.withValues(alpha: 0.2)),
                      ),
                      child: Text(
                        widget.title,
                        style: const TextStyle(
                          color: AppTheme.textOnDark,
                          fontSize: 14,
                          fontWeight: FontWeight.w700,
                        ),
                        maxLines: 1,
                        overflow: TextOverflow.ellipsis,
                      ),
                    ),
                  ),
                  const SizedBox(width: 8),
                  GlassCircleButton(
                    isDark: true,
                    icon: _isTorchOn ? Icons.flash_on_rounded : Icons.flash_off_rounded,
                    iconColor: _isTorchOn ? AppTheme.solarGold : AppTheme.textOnDark,
                    onTap: () async {
                      await _controller.toggleTorch();
                      setState(() => _isTorchOn = !_isTorchOn);
                    },
                  ),
                  const SizedBox(width: 8),
                  GlassCircleButton(
                    isDark: true,
                    icon: Icons.cameraswitch_rounded,
                    onTap: () => _controller.switchCamera(),
                  ),
                ],
              ),
            ),
          ),

          // 3. Solar Gold Spatial Viewfinder
          Center(
            child: Container(
              width: 256,
              height: 256,
              decoration: BoxDecoration(
                border: Border.all(color: Colors.white.withValues(alpha: 0.35), width: 1.5),
                borderRadius: BorderRadius.circular(28),
                boxShadow: [
                  BoxShadow(
                    color: AppTheme.solarGold.withValues(alpha: 0.18),
                    blurRadius: 28,
                    spreadRadius: 2,
                  ),
                ],
              ),
              child: Stack(
                children: [
                  _buildCorner(top: 0, left: 0),
                  _buildCorner(top: 0, right: 0),
                  _buildCorner(bottom: 0, left: 0),
                  _buildCorner(bottom: 0, right: 0),
                ],
              ),
            ),
          ),

          // 4. Bottom Frosted Instruction & Manual Input Pill
          Positioned(
            bottom: 36,
            left: 20,
            right: 20,
            child: Column(
              children: [
                Container(
                  padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 9),
                  decoration: BoxDecoration(
                    color: AppTheme.obsidian.withValues(alpha: 0.78),
                    borderRadius: BorderRadius.circular(999),
                    border: Border.all(color: Colors.white.withValues(alpha: 0.18)),
                  ),
                  child: const Text(
                    'Hướng camera vào mã vạch hoặc QR của sản phẩm',
                    style: TextStyle(color: AppTheme.textOnDark, fontSize: 12.5),
                    textAlign: TextAlign.center,
                  ),
                ),
                const SizedBox(height: 14),
                GlassGoldActionButton(
                  label: 'Nhập mã bằng tay',
                  icon: Icons.keyboard_rounded,
                  onTap: _showManualInputDialog,
                ),
              ],
            ),
          ),
        ],
      ),
    );
  }

  Widget _buildCorner({double? top, double? bottom, double? left, double? right}) {
    return Positioned(
      top: top,
      bottom: bottom,
      left: left,
      right: right,
      child: Container(
        width: 30,
        height: 30,
        decoration: BoxDecoration(
          borderRadius: BorderRadius.only(
            topLeft: top != null && left != null ? const Radius.circular(26) : Radius.zero,
            topRight: top != null && right != null ? const Radius.circular(26) : Radius.zero,
            bottomLeft: bottom != null && left != null ? const Radius.circular(26) : Radius.zero,
            bottomRight: bottom != null && right != null ? const Radius.circular(26) : Radius.zero,
          ),
          border: Border(
            top: top != null
                ? const BorderSide(color: AppTheme.solarGold, width: 4)
                : BorderSide.none,
            bottom: bottom != null
                ? const BorderSide(color: AppTheme.solarGold, width: 4)
                : BorderSide.none,
            left: left != null
                ? const BorderSide(color: AppTheme.solarGold, width: 4)
                : BorderSide.none,
            right: right != null
                ? const BorderSide(color: AppTheme.solarGold, width: 4)
                : BorderSide.none,
          ),
        ),
      ),
    );
  }
}
