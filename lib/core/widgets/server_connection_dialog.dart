import 'package:flutter/foundation.dart';
import 'package:flutter/material.dart';
import 'package:http/http.dart' as http;
import 'package:shared_preferences/shared_preferences.dart';
import '../constants/api_constants.dart';
import '../theme/app_theme.dart';

class ServerConnectionDialog extends StatefulWidget {
  final VoidCallback? onConnected;
  const ServerConnectionDialog({super.key, this.onConnected});

  static Future<void> show(BuildContext context, {VoidCallback? onConnected}) {
    return showDialog(
      context: context,
      builder: (_) => ServerConnectionDialog(onConnected: onConnected),
    );
  }

  @override
  State<ServerConnectionDialog> createState() => _ServerConnectionDialogState();
}

class _ServerConnectionDialogState extends State<ServerConnectionDialog> {
  late final TextEditingController _hostController;
  bool _isTesting = false;
  String? _testResult;
  bool _testSuccess = false;

  @override
  void initState() {
    super.initState();
    _hostController = TextEditingController(text: ApiConstants.activeHost);
  }

  @override
  void dispose() {
    _hostController.dispose();
    super.dispose();
  }

  Future<void> _testConnection(String hostUrl) async {
    final trimmed = hostUrl.trim().replaceAll(RegExp(r'/+$'), '');
    if (trimmed.isEmpty || trimmed == 'http://' || trimmed == 'https://') {
      setState(() {
        _isTesting = false;
        _testSuccess = false;
        _testResult = 'Vui lòng nhập địa chỉ máy chủ hợp lệ!';
      });
      return;
    }
    final parsed = Uri.tryParse(trimmed);
    if (parsed == null || !parsed.hasScheme || parsed.host.isEmpty) {
      setState(() {
        _isTesting = false;
        _testSuccess = false;
        _testResult = 'Vui lòng nhập địa chỉ máy chủ hợp lệ (VD: https://api.example.com)!';
      });
      return;
    }
    if (kReleaseMode && parsed.scheme.toLowerCase() != 'https') {
      setState(() {
        _isTesting = false;
        _testSuccess = false;
        _testResult = 'Bản phát hành chỉ cho phép kết nối HTTPS an toàn.';
      });
      return;
    }

    setState(() {
      _isTesting = true;
      _testResult = null;
    });

    bool connected = false;

    try {
      final uri = Uri.parse('$trimmed/index.html');
      final resp = await http.get(uri).timeout(const Duration(milliseconds: 1500));
      if (resp.statusCode > 0 && resp.statusCode < 500) {
        connected = true;
      }
    } catch (_) {
      try {
        final uri2 = Uri.parse('$trimmed/api/Categories');
        final resp2 = await http.get(uri2).timeout(const Duration(milliseconds: 1500));
        if (resp2.statusCode > 0 && resp2.statusCode < 500) {
          connected = true;
        }
      } catch (_) {
        connected = false;
      }
    }

    if (!mounted) return;

    if (connected) {
      setState(() {
        _isTesting = false;
        _testSuccess = true;
        _testResult = 'Kết nối thành công tới máy chủ ($trimmed)!';
      });
      return;
    }

    // Nếu không kết nối được -> Hướng dẫn cụ thể
    String detailTip;
    if (trimmed.contains('127.0.0.1') || trimmed.contains('localhost')) {
      detailTip = 'Không thể kết nối qua cáp USB tới $trimmed.\n'
          '• Hãy đảm bảo KhoBackend đang chạy trên Visual Studio.\n'
          '• Nhấp đúp file KetNoiAdb5187 trên Desktop để mở cổng USB.';
    } else if (trimmed.contains('trycloudflare.com')) {
      detailTip = 'Không thể kết nối tới Cloudflare: $trimmed.\n'
          '• Hãy nhấp đúp file KetNoiKhongDay trên Desktop để lấy link mới.';
    } else {
      detailTip = 'Không thể kết nối tới $trimmed.\n'
          '• Đảm bảo điện thoại và laptop cùng Wi-Fi (hoặc phát Hotspot).\n'
          '• Đảm bảo KhoBackend đang chạy trên Visual Studio.';
    }

    setState(() {
      _isTesting = false;
      _testSuccess = false;
      _testResult = detailTip;
    });
  }

  Future<void> _saveAndApply(String hostUrl) async {
    final trimmed = hostUrl.trim().replaceAll(RegExp(r'/+$'), '');
    final parsed = Uri.tryParse(trimmed);
    if (parsed == null || !parsed.hasScheme || parsed.host.isEmpty) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text('Địa chỉ máy chủ không hợp lệ.'),
        ),
      );
      return;
    }
    if (kReleaseMode && parsed.scheme.toLowerCase() != 'https') {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text('Bản phát hành yêu cầu kết nối HTTPS an toàn.'),
        ),
      );
      return;
    }
    ApiConstants.activeHost = trimmed;
    final prefs = await SharedPreferences.getInstance();
    await prefs.setString('preferred_server_host', trimmed);
    if (!mounted) return;
    widget.onConnected?.call();
    Navigator.pop(context);
    ScaffoldMessenger.of(context).showSnackBar(
      SnackBar(
        content: Text('Đã chuyển sang kết nối: $trimmed'),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final currentText = _hostController.text.trim();
    final isUsb = currentText == ApiConstants.defaultUsbHost;
    final isLan = currentText == ApiConstants.defaultLanHost;
    final isCloud = currentText.contains('trycloudflare.com') ||
        currentText.contains('ngrok') ||
        (currentText.startsWith('https://') && !isUsb && !isLan);

    return AlertDialog(
      title: Row(
        children: [
          Container(
            width: 34,
            height: 34,
            decoration: const BoxDecoration(
              color: AppTheme.obsidian,
              shape: BoxShape.circle,
            ),
            child: const Icon(
              Icons.settings_ethernet_rounded,
              color: AppTheme.solarGold,
              size: 18,
            ),
          ),
          const SizedBox(width: 10),
          const Expanded(
            child: Text(
              'Cài đặt Máy chủ',
              style: TextStyle(fontSize: 17, fontWeight: FontWeight.w700),
            ),
          ),
        ],
      ),
      content: SingleChildScrollView(
        child: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            const Text(
              'Chọn chế độ kết nối giữa điện thoại và máy tính:',
              style: TextStyle(fontSize: 13, color: AppTheme.textSecondary),
            ),
            const SizedBox(height: 12),
            Row(
              children: [
                Expanded(
                  child: GestureDetector(
                    onTap: () {
                      setState(() {
                        _hostController.text = ApiConstants.defaultUsbHost;
                        _testResult = null;
                      });
                    },
                    child: Container(
                      padding: const EdgeInsets.symmetric(vertical: 9, horizontal: 4),
                      decoration: BoxDecoration(
                        color: isUsb ? AppTheme.obsidian : Colors.white.withValues(alpha: 0.8),
                        borderRadius: BorderRadius.circular(999),
                        border: Border.all(
                          color: isUsb ? AppTheme.obsidian : Colors.white,
                        ),
                      ),
                      child: Row(
                        mainAxisAlignment: MainAxisAlignment.center,
                        children: [
                          Icon(
                            Icons.usb_rounded,
                            size: 14,
                            color: isUsb ? AppTheme.solarGold : AppTheme.textPrimary,
                          ),
                          const SizedBox(width: 4),
                          Flexible(
                            child: Text(
                              'Cáp USB',
                              style: TextStyle(
                                fontSize: 11,
                                fontWeight: FontWeight.w700,
                                color: isUsb ? AppTheme.textOnDark : AppTheme.textPrimary,
                              ),
                              overflow: TextOverflow.ellipsis,
                            ),
                          ),
                        ],
                      ),
                    ),
                  ),
                ),
                const SizedBox(width: 6),
                Expanded(
                  child: GestureDetector(
                    onTap: () {
                      setState(() {
                        _hostController.text = ApiConstants.defaultLanHost;
                        _testResult = null;
                      });
                    },
                    child: Container(
                      padding: const EdgeInsets.symmetric(vertical: 9, horizontal: 4),
                      decoration: BoxDecoration(
                        color: isLan ? AppTheme.obsidian : Colors.white.withValues(alpha: 0.8),
                        borderRadius: BorderRadius.circular(999),
                        border: Border.all(
                          color: isLan ? AppTheme.obsidian : Colors.white,
                        ),
                      ),
                      child: Row(
                        mainAxisAlignment: MainAxisAlignment.center,
                        children: [
                          Icon(
                            Icons.wifi_rounded,
                            size: 14,
                            color: isLan ? AppTheme.solarGold : AppTheme.textPrimary,
                          ),
                          const SizedBox(width: 4),
                          Flexible(
                            child: Text(
                              'Wi-Fi LAN',
                              style: TextStyle(
                                fontSize: 11,
                                fontWeight: FontWeight.w700,
                                color: isLan ? AppTheme.textOnDark : AppTheme.textPrimary,
                              ),
                              overflow: TextOverflow.ellipsis,
                            ),
                          ),
                        ],
                      ),
                    ),
                  ),
                ),
                const SizedBox(width: 6),
                Expanded(
                  child: GestureDetector(
                    onTap: () {
                      if (!isCloud) {
                        setState(() => _hostController.text = 'https://');
                      }
                    },
                    child: Container(
                      padding: const EdgeInsets.symmetric(vertical: 9, horizontal: 4),
                      decoration: BoxDecoration(
                        color: isCloud ? AppTheme.obsidian : Colors.white.withValues(alpha: 0.8),
                        borderRadius: BorderRadius.circular(999),
                        border: Border.all(
                          color: isCloud ? AppTheme.obsidian : Colors.white,
                        ),
                      ),
                      child: Row(
                        mainAxisAlignment: MainAxisAlignment.center,
                        children: [
                          Icon(
                            Icons.cloud_sync_rounded,
                            size: 14,
                            color: isCloud ? AppTheme.solarGold : AppTheme.textPrimary,
                          ),
                          const SizedBox(width: 4),
                          Flexible(
                            child: Text(
                              '4G / Cloud',
                              style: TextStyle(
                                fontSize: 11,
                                fontWeight: FontWeight.w700,
                                color: isCloud ? AppTheme.textOnDark : AppTheme.textPrimary,
                              ),
                              overflow: TextOverflow.ellipsis,
                            ),
                          ),
                        ],
                      ),
                    ),
                  ),
                ),
              ],
            ),
            const SizedBox(height: 14),
            TextField(
              controller: _hostController,
              onChanged: (_) => setState(() {}),
              decoration: InputDecoration(
                labelText: 'Địa chỉ Host API',
                hintText: isCloud ? 'https://xxx.trycloudflare.com' : 'http://127.0.0.1:5187',
                prefixIcon: const Icon(Icons.dns_rounded),
              ),
            ),
            const SizedBox(height: 8),
            TextButton.icon(
              onPressed: _isTesting ? null : () => _testConnection(_hostController.text),
              icon: _isTesting
                  ? const SizedBox(
                      width: 14,
                      height: 14,
                      child: CircularProgressIndicator(strokeWidth: 2),
                    )
                  : const Icon(Icons.network_check_rounded, size: 17),
              label: const Text('Kiểm tra kết nối'),
            ),
            if (_testResult != null) ...[
              const SizedBox(height: 6),
              Container(
                padding: const EdgeInsets.all(12),
                decoration: BoxDecoration(
                  color: _testSuccess ? AppTheme.successLight : AppTheme.errorLight,
                  borderRadius: BorderRadius.circular(14),
                ),
                child: Text(
                  _testResult!,
                  style: TextStyle(
                    fontSize: 12,
                    fontWeight: FontWeight.w600,
                    color: _testSuccess ? AppTheme.success : AppTheme.error,
                  ),
                ),
              ),
            ],
          ],
        ),
      ),
      actions: [
        TextButton(
          onPressed: () => Navigator.pop(context),
          child: const Text('Hủy'),
        ),
        ElevatedButton(
          onPressed: () => _saveAndApply(_hostController.text),
          child: const Text('Lưu & Áp dụng'),
        ),
      ],
    );
  }
}
