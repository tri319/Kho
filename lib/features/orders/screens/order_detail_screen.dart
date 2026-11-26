import 'dart:io';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:geolocator/geolocator.dart';
import 'package:image_picker/image_picker.dart';
import 'package:intl/intl.dart';
import 'package:printing/printing.dart';
import '../../../core/constants/api_constants.dart';
import '../../../core/providers/repository_providers.dart';
import '../../../core/services/pdf_invoice_service.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../../../core/widgets/pdf_preview_screen.dart';
import '../../../data/models/order_model.dart';
import '../../auth/providers/auth_provider.dart';
import '../providers/order_provider.dart';

class OrderDetailScreen extends ConsumerStatefulWidget {
  final OrderModel order;

  const OrderDetailScreen({super.key, required this.order});

  @override
  ConsumerState<OrderDetailScreen> createState() => _OrderDetailScreenState();
}

class _OrderDetailScreenState extends ConsumerState<OrderDetailScreen> {
  late OrderModel _currentOrder;
  bool _isLoading = false;
  final _currencyFormat = NumberFormat('#,###', 'vi_VN');
  final _dateFormat = DateFormat('dd/MM/yyyy HH:mm');

  @override
  void initState() {
    super.initState();
    _currentOrder = widget.order;
    _refreshOrder();
  }

  Future<void> _refreshOrder() async {
    if (_currentOrder.id == null) return;
    setState(() => _isLoading = true);
    try {
      final orders = await ref.read(orderListProvider.future);
      final found = orders.firstWhere(
        (o) => o.id == _currentOrder.id,
        orElse: () => _currentOrder,
      );
      if (mounted) {
        setState(() {
          _currentOrder = found;
          _isLoading = false;
        });
      }
    } catch (_) {
      if (mounted) setState(() => _isLoading = false);
    }
  }

  void _openPrintPreview() {
    Navigator.push(
      context,
      MaterialPageRoute(
        builder: (_) => PdfPreviewScreen(
          title: 'Hóa đơn #${_currentOrder.id}',
          pdfFileName: 'Hoa_don_HD_${_currentOrder.id}.pdf',
          buildPdf: () => PdfInvoiceService.generateOrderInvoicePdf(order: _currentOrder),
        ),
      ),
    );
  }

  Future<void> _sharePdfInvoice() async {
    try {
      final bytes = await PdfInvoiceService.generateOrderInvoicePdf(order: _currentOrder);
      await Printing.sharePdf(
        bytes: bytes,
        filename: 'Hoa_don_HD_${_currentOrder.id}.pdf',
      );
    } catch (e) {
      if (mounted) {
        ScaffoldMessenger.of(context).showSnackBar(
          SnackBar(content: Text('Lỗi chia sẻ hóa đơn: $e')),
        );
      }
    }
  }

  void _showCollectDebtDialog() {
    final remainingDebt = _currentOrder.debtAmount;
    final amountCtrl = TextEditingController(text: remainingDebt.toStringAsFixed(0));

    showDialog(
      context: context,
      builder: (ctx) => AlertDialog(
        title: Row(
          children: [
            Container(
              width: 34,
              height: 34,
              decoration: const BoxDecoration(
                color: AppTheme.obsidian,
                shape: BoxShape.circle,
              ),
              child: const Icon(Icons.payments_rounded, color: AppTheme.solarGold, size: 18),
            ),
            const SizedBox(width: 10),
            const Expanded(child: Text('Thu nợ khách hàng', style: TextStyle(fontSize: 17))),
          ],
        ),
        content: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text('Tổng đơn hàng: ${_currencyFormat.format(_currentOrder.totalAmount)}đ'),
            const SizedBox(height: 4),
            Text(
              'Đã thanh toán: ${_currencyFormat.format(_currentOrder.paidAmount)}đ',
              style: const TextStyle(color: AppTheme.success, fontWeight: FontWeight.w700),
            ),
            const SizedBox(height: 4),
            Text(
              'Còn nợ: ${_currencyFormat.format(remainingDebt)}đ',
              style: const TextStyle(color: AppTheme.error, fontWeight: FontWeight.w800),
            ),
            const SizedBox(height: 16),
            TextField(
              controller: amountCtrl,
              keyboardType: TextInputType.number,
              decoration: const InputDecoration(
                labelText: 'Số tiền khách trả thêm (đ)',
                prefixIcon: Icon(Icons.attach_money_rounded),
              ),
            ),
          ],
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(ctx),
            child: const Text('Hủy'),
          ),
          ElevatedButton.icon(
            onPressed: () async {
              final addPaid = double.tryParse(amountCtrl.text.trim()) ?? 0;
              if (addPaid <= 0) return;
              Navigator.pop(ctx);
              final newPaid = (_currentOrder.paidAmount + addPaid)
                  .clamp(0.0, _currentOrder.totalAmount);
              setState(() => _isLoading = true);
              try {
                final updated = await ref
                    .read(orderListProvider.notifier)
                    .updateOrderPayment(_currentOrder.id!, newPaid);
                if (mounted) {
                  setState(() {
                    _currentOrder = updated;
                    _isLoading = false;
                  });
                  ScaffoldMessenger.of(context).showSnackBar(
                    const SnackBar(
                      content: Text('Đã cập nhật thanh toán công nợ thành công!'),
                    ),
                  );
                }
              } catch (e) {
                if (mounted) {
                  setState(() => _isLoading = false);
                  ScaffoldMessenger.of(context).showSnackBar(
                    SnackBar(content: Text('Lỗi: $e')),
                  );
                }
              }
            },
            icon: const Icon(Icons.check_circle_rounded, size: 17, color: AppTheme.solarGold),
            label: const Text('Xác nhận thu tiền'),
          ),
        ],
      ),
    );
  }

  void _confirmDeleteOrder() {
    final auth = ref.read(authProvider);
    if (!auth.isAdmin) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text('Chỉ Quản trị viên (Admin) mới có quyền hủy đơn hàng.'),
        ),
      );
      return;
    }

    showDialog(
      context: context,
      builder: (ctx) => AlertDialog(
        title: const Text('Xác nhận hủy đơn hàng'),
        content: Text(
          'Bạn có chắc chắn muốn hủy Đơn hàng #${_currentOrder.id} không?\n\n'
          'Hệ thống sẽ tự động hoàn trả số lượng tồn kho cho các sản phẩm và cập nhật lại doanh số khách hàng.',
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(ctx),
            child: const Text('Đóng'),
          ),
          ElevatedButton(
            style: ElevatedButton.styleFrom(
              backgroundColor: AppTheme.error,
              foregroundColor: Colors.white,
            ),
            onPressed: () async {
              Navigator.pop(ctx);
              try {
                await ref.read(orderListProvider.notifier).deleteOrder(_currentOrder.id!);
                if (mounted) {
                  ScaffoldMessenger.of(context).showSnackBar(
                    SnackBar(
                      content: Text('Đã hủy Đơn hàng #${_currentOrder.id} và hoàn trả kho!'),
                    ),
                  );
                  Navigator.pop(context);
                }
              } catch (e) {
                if (mounted) {
                  ScaffoldMessenger.of(context).showSnackBar(
                    SnackBar(content: Text('Lỗi: $e')),
                  );
                }
              }
            },
            child: const Text('Hủy đơn & Hoàn kho'),
          ),
        ],
      ),
    );
  }

  Future<void> _markAsShipped() async {
    if (_currentOrder.id == null) return;
    setState(() => _isLoading = true);
    try {
      final updated = await ref.read(orderListProvider.notifier).updateOrderPayment(
            _currentOrder.id!,
            _currentOrder.paidAmount,
            status: 'SHIPPED',
          );
      if (mounted) {
        setState(() {
          _currentOrder = updated;
          _isLoading = false;
        });
        ScaffoldMessenger.of(context).showSnackBar(
          const SnackBar(content: Text('Đã chuyển đơn sang trạng thái Đang giao hàng!')),
        );
      }
    } catch (e) {
      if (mounted) {
        setState(() => _isLoading = false);
        ScaffoldMessenger.of(context).showSnackBar(
          SnackBar(content: Text('Lỗi: ${e.toString().replaceFirst("Exception: ", "")}')),
        );
      }
    }
  }

  Future<void> _showProofOfDeliverySheet() async {
    if (_currentOrder.id == null) return;
    final picker = ImagePicker();
    final noteCtrl = TextEditingController(
      text: _currentOrder.deliveryAddressNote ?? '',
    );

    String? localImgPath;
    String? uploadedImgUrl = _currentOrder.deliveryProofImageUrl;
    double? lat = _currentOrder.deliveryLatitude;
    double? lng = _currentOrder.deliveryLongitude;
    double? accuracy = _currentOrder.deliveryAccuracyMeters;
    bool isUploadingImg = false;
    bool isFetchingGps = false;
    bool isSubmitting = false;
    bool markFullyPaid = _currentOrder.debtAmount > 0;
    String? gpsStatusText = (lat != null && lng != null)
        ? '${lat.toStringAsFixed(6)}, ${lng.toStringAsFixed(6)} (±${accuracy?.round() ?? 0}m)'
        : null;
    String? gpsError;

    Future<void> fetchGps(StateSetter setModalState) async {
      setModalState(() {
        isFetchingGps = true;
        gpsError = null;
      });
      try {
        final serviceEnabled = await Geolocator.isLocationServiceEnabled();
        if (!serviceEnabled) {
          throw Exception('Dịch vụ định vị GPS trên máy đang tắt.');
        }

        var permission = await Geolocator.checkPermission();
        if (permission == LocationPermission.denied) {
          permission = await Geolocator.requestPermission();
        }
        if (permission == LocationPermission.denied ||
            permission == LocationPermission.deniedForever) {
          throw Exception('Ứng dụng chưa được cấp quyền vị trí (GPS).');
        }

        final pos = await Geolocator.getCurrentPosition(
          locationSettings: const LocationSettings(
            accuracy: LocationAccuracy.high,
            timeLimit: Duration(seconds: 12),
          ),
        );

        setModalState(() {
          lat = pos.latitude;
          lng = pos.longitude;
          accuracy = pos.accuracy;
          gpsStatusText =
              '${pos.latitude.toStringAsFixed(6)}, ${pos.longitude.toStringAsFixed(6)} (±${pos.accuracy.round()}m)';
          isFetchingGps = false;
        });
      } catch (e) {
        setModalState(() {
          isFetchingGps = false;
          gpsError = e.toString().replaceFirst('Exception: ', '');
        });
      }
    }

    Future<void> pickDeliveryPhoto(ImageSource source, StateSetter setModalState) async {
      try {
        final picked = await picker.pickImage(
          source: source,
          maxWidth: 1280,
          maxHeight: 1280,
          imageQuality: 85,
        );
        if (picked == null) return;

        setModalState(() {
          localImgPath = picked.path;
          isUploadingImg = true;
        });

        final url = await ref
            .read(orderRepositoryProvider)
            .uploadDeliveryProofImage(picked.path);

        setModalState(() {
          uploadedImgUrl = url;
          isUploadingImg = false;
        });
      } catch (e) {
        setModalState(() => isUploadingImg = false);
        if (mounted) {
          ScaffoldMessenger.of(context).showSnackBar(
            SnackBar(content: Text('Lỗi tải ảnh bàn giao: $e')),
          );
        }
      }
    }

    bool autoStartedGps = false;

    await showModalBottomSheet(
      context: context,
      isScrollControlled: true,
      backgroundColor: Colors.transparent,
      builder: (ctx) => StatefulBuilder(
        builder: (ctx, setModalState) {
          if (!autoStartedGps && lat == null) {
            autoStartedGps = true;
            Future.microtask(() => fetchGps(setModalState));
          }

          return Container(
            padding: EdgeInsets.fromLTRB(
              18,
              16,
              18,
              MediaQuery.of(ctx).viewInsets.bottom + 24,
            ),
            decoration: const BoxDecoration(
              color: Color(0xFFFAF6F0),
              borderRadius: BorderRadius.vertical(top: Radius.circular(28)),
            ),
            child: SingleChildScrollView(
              child: Column(
                mainAxisSize: MainAxisSize.min,
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  Center(
                    child: Container(
                      width: 42,
                      height: 4,
                      decoration: BoxDecoration(
                        color: AppTheme.textTertiary.withValues(alpha: 0.5),
                        borderRadius: BorderRadius.circular(999),
                      ),
                    ),
                  ),
                  const SizedBox(height: 14),
                  Row(
                    children: [
                      Container(
                        width: 38,
                        height: 38,
                        decoration: const BoxDecoration(
                          color: AppTheme.obsidian,
                          shape: BoxShape.circle,
                        ),
                        child: const Icon(
                          Icons.verified_rounded,
                          color: AppTheme.solarGold,
                          size: 20,
                        ),
                      ),
                      const SizedBox(width: 10),
                      const Expanded(
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Text(
                              'Xác nhận giao hàng (POD)',
                              style: TextStyle(
                                fontSize: 16.5,
                                fontWeight: FontWeight.w800,
                                color: AppTheme.textPrimary,
                              ),
                            ),
                            Text(
                              'Chụp ảnh bàn giao & lưu tọa độ GPS thực tế',
                              style: TextStyle(
                                fontSize: 12,
                                color: AppTheme.textSecondary,
                              ),
                            ),
                          ],
                        ),
                      ),
                    ],
                  ),
                  const SizedBox(height: 16),

                  // 1. GPS Section
                  GlassCard(
                    variant: GlassCardVariant.milky,
                    borderRadius: 16,
                    padding: const EdgeInsets.all(12),
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Row(
                          children: [
                            Icon(
                              Icons.location_on_rounded,
                              size: 18,
                              color: lat != null ? AppTheme.success : AppTheme.warning,
                            ),
                            const SizedBox(width: 6),
                            const Expanded(
                              child: Text(
                                'Tọa độ GPS điểm giao',
                                style: TextStyle(
                                  fontWeight: FontWeight.w700,
                                  fontSize: 13,
                                ),
                              ),
                            ),
                            TextButton.icon(
                              onPressed: isFetchingGps ? null : () => fetchGps(setModalState),
                              icon: isFetchingGps
                                  ? const SizedBox(
                                      width: 13,
                                      height: 13,
                                      child: CircularProgressIndicator(strokeWidth: 2),
                                    )
                                  : const Icon(Icons.my_location_rounded, size: 15),
                              label: Text(
                                isFetchingGps ? 'Đang lấy...' : 'Lấy GPS',
                                style: const TextStyle(fontSize: 12, fontWeight: FontWeight.w700),
                              ),
                            ),
                          ],
                        ),
                        if (gpsStatusText != null)
                          Text(
                            gpsStatusText!,
                            style: const TextStyle(
                              fontSize: 12.5,
                              fontWeight: FontWeight.w700,
                              color: AppTheme.success,
                            ),
                          )
                        else if (gpsError != null)
                          Text(
                            gpsError!,
                            style: const TextStyle(
                              fontSize: 12,
                              color: AppTheme.error,
                            ),
                          )
                        else
                          const Text(
                            'Chưa có tọa độ GPS (vẫn có thể xác nhận không kèm GPS)',
                            style: TextStyle(fontSize: 12, color: AppTheme.textSecondary),
                          ),
                      ],
                    ),
                  ),
                  const SizedBox(height: 12),

                  // 2. Camera Proof Photo Section
                  GlassCard(
                    variant: GlassCardVariant.milky,
                    borderRadius: 16,
                    padding: const EdgeInsets.all(12),
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        const Row(
                          children: [
                            Icon(Icons.camera_alt_rounded, size: 18, color: AppTheme.obsidian),
                            SizedBox(width: 6),
                            Text(
                              'Ảnh bàn giao hàng (Tùy chọn)',
                              style: TextStyle(fontWeight: FontWeight.w700, fontSize: 13),
                            ),
                          ],
                        ),
                        const SizedBox(height: 10),
                        if (localImgPath != null ||
                            (uploadedImgUrl != null && uploadedImgUrl!.isNotEmpty)) ...[
                          ClipRRect(
                            borderRadius: BorderRadius.circular(12),
                            child: Stack(
                              alignment: Alignment.center,
                              children: [
                                SizedBox(
                                  width: double.infinity,
                                  height: 140,
                                  child: localImgPath != null
                                      ? Image.file(File(localImgPath!), fit: BoxFit.cover)
                                      : Image.network(
                                          ApiConstants.resolveImageUrl(uploadedImgUrl),
                                          fit: BoxFit.cover,
                                        ),
                                ),
                                if (isUploadingImg)
                                  Container(
                                    width: double.infinity,
                                    height: 140,
                                    color: Colors.black.withValues(alpha: 0.45),
                                    child: const Center(
                                      child: CircularProgressIndicator(color: AppTheme.solarGold),
                                    ),
                                  ),
                              ],
                            ),
                          ),
                          const SizedBox(height: 8),
                        ],
                        Row(
                          children: [
                            Expanded(
                              child: ElevatedButton.icon(
                                onPressed: isUploadingImg
                                    ? null
                                    : () => pickDeliveryPhoto(ImageSource.camera, setModalState),
                                icon: const Icon(Icons.camera_alt_outlined,
                                    size: 16, color: AppTheme.solarGold),
                                label: const Text('Chụp ảnh', style: TextStyle(fontSize: 12.5)),
                              ),
                            ),
                            const SizedBox(width: 8),
                            Expanded(
                              child: OutlinedButton.icon(
                                onPressed: isUploadingImg
                                    ? null
                                    : () => pickDeliveryPhoto(ImageSource.gallery, setModalState),
                                icon: const Icon(Icons.photo_library_outlined, size: 16),
                                label: const Text('Chọn thư viện', style: TextStyle(fontSize: 12.5)),
                              ),
                            ),
                          ],
                        ),
                      ],
                    ),
                  ),
                  const SizedBox(height: 12),

                  TextField(
                    controller: noteCtrl,
                    decoration: const InputDecoration(
                      labelText: 'Ghi chú người nhận / địa điểm (Tùy chọn)',
                      hintText: 'VD: Đã giao cho anh Minh - Cổng bảo vệ',
                      prefixIcon: Icon(Icons.edit_note_rounded),
                    ),
                  ),
                  if (_currentOrder.debtAmount > 0) ...[
                    const SizedBox(height: 8),
                    SwitchListTile(
                      contentPadding: EdgeInsets.zero,
                      title: const Text(
                        'Khách đã thanh toán đủ khi nhận hàng',
                        style: TextStyle(fontSize: 13, fontWeight: FontWeight.w700),
                      ),
                      subtitle: Text(
                        'Thu thêm ${_currencyFormat.format(_currentOrder.debtAmount)}đ',
                        style: const TextStyle(fontSize: 11.5, color: AppTheme.success),
                      ),
                      value: markFullyPaid,
                      onChanged: (v) => setModalState(() => markFullyPaid = v),
                    ),
                  ],
                  const SizedBox(height: 14),

                  ElevatedButton.icon(
                    onPressed: (isSubmitting || isUploadingImg)
                        ? null
                        : () async {
                            setModalState(() => isSubmitting = true);
                            try {
                              final newPaid = markFullyPaid
                                  ? _currentOrder.totalAmount
                                  : _currentOrder.paidAmount;
                              final updated = await ref
                                  .read(orderListProvider.notifier)
                                  .updateOrderPayment(
                                    _currentOrder.id!,
                                    newPaid,
                                    status: 'COMPLETED',
                                    deliveryProofImageUrl: uploadedImgUrl,
                                    deliveryLatitude: lat,
                                    deliveryLongitude: lng,
                                    deliveryAccuracyMeters: accuracy,
                                    deliveryAddressNote: noteCtrl.text.trim().isEmpty
                                        ? null
                                        : noteCtrl.text.trim(),
                                  );
                              if (ctx.mounted) Navigator.pop(ctx);
                              if (mounted) {
                                setState(() => _currentOrder = updated);
                                ScaffoldMessenger.of(context).showSnackBar(
                                  const SnackBar(
                                    content: Text(
                                      'Đã xác nhận hoàn tất giao hàng kèm tọa độ & ảnh!',
                                    ),
                                  ),
                                );
                              }
                            } catch (e) {
                              setModalState(() => isSubmitting = false);
                              if (mounted) {
                                ScaffoldMessenger.of(context).showSnackBar(
                                  SnackBar(
                                    content: Text(
                                      'Lỗi: ${e.toString().replaceFirst("Exception: ", "")}',
                                    ),
                                  ),
                                );
                              }
                            }
                          },
                    style: ElevatedButton.styleFrom(
                      padding: const EdgeInsets.symmetric(vertical: 14),
                    ),
                    icon: isSubmitting
                        ? const SizedBox(
                            width: 16,
                            height: 16,
                            child: CircularProgressIndicator(
                              strokeWidth: 2,
                              color: AppTheme.solarGold,
                            ),
                          )
                        : const Icon(Icons.check_circle_rounded, color: AppTheme.solarGold),
                    label: Text(
                      isSubmitting ? 'Đang lưu xác nhận...' : 'Xác nhận đã giao (COMPLETED)',
                      style: const TextStyle(fontSize: 14.5, fontWeight: FontWeight.w800),
                    ),
                  ),
                ],
              ),
            ),
          );
        },
      ),
    );

    noteCtrl.dispose();
  }

  @override
  Widget build(BuildContext context) {
    GlassPillTone statusTone;
    String statusText;

    if (_currentOrder.status == 'COMPLETED') {
      statusTone = GlassPillTone.mint;
      statusText = 'Hoàn thành';
    } else if (_currentOrder.status == 'SHIPPED') {
      statusTone = GlassPillTone.obsidian;
      statusText = 'Đang giao';
    } else if (_currentOrder.status == 'PROCESSING') {
      statusTone = GlassPillTone.frosted;
      statusText = 'Đang chuẩn bị';
    } else if (_currentOrder.status == 'PENDING') {
      statusTone = GlassPillTone.gold;
      statusText = 'Chờ xử lý';
    } else {
      statusTone = GlassPillTone.coral;
      statusText = 'Đã hủy';
    }

    DateTime parsedDate;
    try {
      parsedDate = DateTime.parse(_currentOrder.orderDate).toLocal();
    } catch (_) {
      parsedDate = DateTime.now();
    }

    return GlassSubPageScaffold(
      title: 'Chi tiết đơn #${_currentOrder.id ?? ""}',
      subtitle: _dateFormat.format(parsedDate),
      actions: [
        GlassCircleButton(
          size: 38,
          icon: Icons.share_outlined,
          tooltip: 'Chia sẻ hóa đơn PDF',
          onTap: _sharePdfInvoice,
        ),
        const SizedBox(width: 8),
        GlassCircleButton(
          size: 38,
          isDark: true,
          icon: Icons.print_rounded,
          iconColor: AppTheme.solarGold,
          tooltip: 'In hóa đơn',
          onTap: _openPrintPreview,
        ),
      ],
      body: _isLoading
          ? const Center(child: CircularProgressIndicator())
          : SingleChildScrollView(
              padding: const EdgeInsets.fromLTRB(14, 6, 14, 28),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  // 1. OBSIDIAN FINANCIAL HERO CARD
                  GlassCard(
                    variant: GlassCardVariant.obsidian,
                    padding: const EdgeInsets.all(18),
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Row(
                          children: [
                            Expanded(
                              child: Text(
                                'TỔNG GIÁ TRỊ ĐƠN #${_currentOrder.id}',
                                style: const TextStyle(
                                  fontSize: 11,
                                  fontWeight: FontWeight.w700,
                                  letterSpacing: 0.7,
                                  color: AppTheme.textOnDarkMuted,
                                ),
                                maxLines: 1,
                                overflow: TextOverflow.ellipsis,
                              ),
                            ),
                            GlassStatusPill(label: statusText, tone: statusTone),
                          ],
                        ),
                        const SizedBox(height: 6),
                        FittedBox(
                          fit: BoxFit.scaleDown,
                          alignment: Alignment.centerLeft,
                          child: Text(
                            '${_currencyFormat.format(_currentOrder.totalAmount)} đ',
                            style: const TextStyle(
                              fontSize: 28,
                              fontWeight: FontWeight.w800,
                              color: AppTheme.solarGold,
                              letterSpacing: -0.6,
                            ),
                          ),
                        ),
                        const SizedBox(height: 14),
                        Row(
                          children: [
                            Expanded(
                              child: Container(
                                padding: const EdgeInsets.all(11),
                                decoration: BoxDecoration(
                                  color: Colors.white.withValues(alpha: 0.08),
                                  borderRadius: BorderRadius.circular(14),
                                ),
                                child: Column(
                                  crossAxisAlignment: CrossAxisAlignment.start,
                                  children: [
                                    const Text(
                                      'Đã thanh toán',
                                      style: TextStyle(
                                        fontSize: 11,
                                        color: AppTheme.textOnDarkMuted,
                                      ),
                                    ),
                                    const SizedBox(height: 3),
                                    FittedBox(
                                      fit: BoxFit.scaleDown,
                                      alignment: Alignment.centerLeft,
                                      child: Text(
                                        '${_currencyFormat.format(_currentOrder.paidAmount)}đ',
                                        style: const TextStyle(
                                          fontSize: 14.5,
                                          fontWeight: FontWeight.w700,
                                          color: AppTheme.textOnDark,
                                        ),
                                      ),
                                    ),
                                  ],
                                ),
                              ),
                            ),
                            const SizedBox(width: 10),
                            Expanded(
                              child: Container(
                                padding: const EdgeInsets.all(11),
                                decoration: BoxDecoration(
                                  color: _currentOrder.debtAmount > 0
                                      ? AppTheme.error.withValues(alpha: 0.25)
                                      : Colors.white.withValues(alpha: 0.08),
                                  borderRadius: BorderRadius.circular(14),
                                ),
                                child: Column(
                                  crossAxisAlignment: CrossAxisAlignment.start,
                                  children: [
                                    const Text(
                                      'Công nợ còn lại',
                                      style: TextStyle(
                                        fontSize: 11,
                                        color: AppTheme.textOnDarkMuted,
                                      ),
                                    ),
                                    const SizedBox(height: 3),
                                    FittedBox(
                                      fit: BoxFit.scaleDown,
                                      alignment: Alignment.centerLeft,
                                      child: Text(
                                        '${_currencyFormat.format(_currentOrder.debtAmount)}đ',
                                        style: TextStyle(
                                          fontSize: 14.5,
                                          fontWeight: FontWeight.w800,
                                          color: _currentOrder.debtAmount > 0
                                              ? const Color(0xFFFCA5A5)
                                              : AppTheme.textOnDark,
                                        ),
                                      ),
                                    ),
                                  ],
                                ),
                              ),
                            ),
                          ],
                        ),
                        if (_currentOrder.debtAmount > 0) ...[
                          const SizedBox(height: 14),
                          SizedBox(
                            width: double.infinity,
                            child: ElevatedButton.icon(
                              style: ElevatedButton.styleFrom(
                                backgroundColor: AppTheme.solarGold,
                                foregroundColor: AppTheme.obsidian,
                                padding: const EdgeInsets.symmetric(vertical: 12),
                              ),
                              onPressed: _showCollectDebtDialog,
                              icon: const Icon(Icons.payments_rounded, size: 18),
                              label: const Text(
                                'Thu nợ / Cập nhật thanh toán',
                                style: TextStyle(fontWeight: FontWeight.w800),
                              ),
                            ),
                          ),
                        ],
                      ],
                    ),
                  ),

                  const SizedBox(height: 12),

                  if (_currentOrder.status == 'PENDING' ||
                      _currentOrder.status == 'PROCESSING' ||
                      _currentOrder.status == 'SHIPPED') ...[
                    GlassCard(
                      variant: GlassCardVariant.goldTint,
                      padding: const EdgeInsets.all(14),
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.stretch,
                        children: [
                          const Row(
                            children: [
                              Icon(Icons.local_shipping_rounded,
                                  size: 18, color: AppTheme.obsidian),
                              SizedBox(width: 8),
                              Text(
                                'Quy trình giao hàng (Camera + GPS)',
                                style: TextStyle(
                                  fontSize: 14,
                                  fontWeight: FontWeight.w800,
                                  color: AppTheme.obsidian,
                                ),
                              ),
                            ],
                          ),
                          const SizedBox(height: 10),
                          if (_currentOrder.status == 'PENDING' ||
                              _currentOrder.status == 'PROCESSING') ...[
                            OutlinedButton.icon(
                              onPressed: _markAsShipped,
                              icon: const Icon(Icons.delivery_dining_rounded, size: 18),
                              label: const Text(
                                'Bắt đầu đi giao (SHIPPED)',
                                style: TextStyle(fontWeight: FontWeight.w700),
                              ),
                            ),
                            const SizedBox(height: 8),
                          ],
                          ElevatedButton.icon(
                            onPressed: _showProofOfDeliverySheet,
                            icon: const Icon(Icons.add_a_photo_rounded,
                                size: 18, color: AppTheme.solarGold),
                            label: const Text(
                              'Xác nhận đã giao (Chụp ảnh + GPS)',
                              style: TextStyle(fontWeight: FontWeight.w700),
                            ),
                          ),
                        ],
                      ),
                    ),
                    const SizedBox(height: 12),
                  ],

                  if (_currentOrder.hasDeliveryProof || _currentOrder.deliveredAt != null) ...[
                    GlassCard(
                      padding: const EdgeInsets.all(16),
                      customBorderColor: AppTheme.success.withValues(alpha: 0.45),
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Row(
                            children: [
                              Container(
                                width: 32,
                                height: 32,
                                decoration: const BoxDecoration(
                                  color: AppTheme.success,
                                  shape: BoxShape.circle,
                                ),
                                child: const Icon(
                                  Icons.verified_user_rounded,
                                  size: 17,
                                  color: Colors.white,
                                ),
                              ),
                              const SizedBox(width: 10),
                              const Expanded(
                                child: Text(
                                  'Xác thực giao hàng (POD)',
                                  style: TextStyle(
                                    fontSize: 15,
                                    fontWeight: FontWeight.w700,
                                    color: AppTheme.textPrimary,
                                  ),
                                ),
                              ),
                              if (_currentOrder.deliveryLatitude != null)
                                const GlassStatusPill(
                                  label: 'Có GPS',
                                  tone: GlassPillTone.mint,
                                  icon: Icons.location_on_rounded,
                                ),
                            ],
                          ),
                          const SizedBox(height: 12),
                          if (_currentOrder.deliveryProofImageUrl != null &&
                              _currentOrder.deliveryProofImageUrl!.isNotEmpty) ...[
                            ClipRRect(
                              borderRadius: BorderRadius.circular(14),
                              child: Image.network(
                                ApiConstants.resolveImageUrl(
                                    _currentOrder.deliveryProofImageUrl),
                                height: 170,
                                width: double.infinity,
                                fit: BoxFit.cover,
                                errorBuilder: (_, _, _) => Container(
                                  height: 90,
                                  color: AppTheme.surfaceVariant,
                                  child: const Center(
                                    child: Text('Không tải được ảnh bàn giao'),
                                  ),
                                ),
                              ),
                            ),
                            const SizedBox(height: 10),
                          ],
                          _buildInfoRow(
                            'Người giao:',
                            _currentOrder.deliveredByName ??
                                _currentOrder.createdByName ??
                                'Nhân viên',
                          ),
                          if (_currentOrder.deliveredAt != null) ...[
                            const SizedBox(height: 6),
                            _buildInfoRow(
                              'Thời gian giao:',
                              (() {
                                try {
                                  return _dateFormat.format(
                                      DateTime.parse(_currentOrder.deliveredAt!).toLocal());
                                } catch (_) {
                                  return _currentOrder.deliveredAt!;
                                }
                              })(),
                            ),
                          ],
                          if (_currentOrder.deliveryLatitude != null &&
                              _currentOrder.deliveryLongitude != null) ...[
                            const SizedBox(height: 6),
                            _buildInfoRow(
                              'Tọa độ GPS:',
                              '${_currentOrder.deliveryLatitude!.toStringAsFixed(6)}, '
                                  '${_currentOrder.deliveryLongitude!.toStringAsFixed(6)}'
                                  '${_currentOrder.deliveryAccuracyMeters != null ? " (±${_currentOrder.deliveryAccuracyMeters!.round()}m)" : ""}',
                            ),
                          ],
                          if (_currentOrder.deliveryAddressNote != null &&
                              _currentOrder.deliveryAddressNote!.isNotEmpty) ...[
                            const SizedBox(height: 6),
                            _buildInfoRow(
                              'Ghi chú giao:',
                              _currentOrder.deliveryAddressNote!,
                            ),
                          ],
                        ],
                      ),
                    ),
                    const SizedBox(height: 12),
                  ],

                  // 2. CUSTOMER INFO FROSTED CARD
                  GlassCard(
                    padding: const EdgeInsets.all(16),
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Row(
                          children: [
                            Container(
                              width: 32,
                              height: 32,
                              decoration: const BoxDecoration(
                                color: AppTheme.obsidian,
                                shape: BoxShape.circle,
                              ),
                              child: const Icon(
                                Icons.person_rounded,
                                size: 17,
                                color: AppTheme.solarGold,
                              ),
                            ),
                            const SizedBox(width: 10),
                            const Expanded(
                              child: Text(
                                'Thông tin khách hàng & giao nhận',
                                style: TextStyle(
                                  fontSize: 15,
                                  fontWeight: FontWeight.w700,
                                  color: AppTheme.textPrimary,
                                ),
                                maxLines: 1,
                                overflow: TextOverflow.ellipsis,
                              ),
                            ),
                          ],
                        ),
                        const SizedBox(height: 14),
                        const Divider(height: 1),
                        const SizedBox(height: 12),
                        _buildInfoRow(
                          'Khách hàng:',
                          _currentOrder.customerName ?? 'Khách hàng #${_currentOrder.customerId}',
                        ),
                        const SizedBox(height: 8),
                        _buildInfoRow('Số điện thoại:', _currentOrder.customerPhone ?? '---'),
                        const SizedBox(height: 8),
                        _buildInfoRow(
                          'Địa chỉ giao:',
                          _currentOrder.shippingAddress ?? 'Tại quầy kho',
                        ),
                        const SizedBox(height: 8),
                        _buildInfoRow(
                          'Nhân viên lập:',
                          _currentOrder.createdByName ?? 'Hệ thống',
                        ),
                      ],
                    ),
                  ),

                  const SizedBox(height: 12),

                  // 3. ORDER ITEMS FROSTED CARD
                  GlassCard(
                    padding: const EdgeInsets.all(16),
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Row(
                          children: [
                            Container(
                              width: 32,
                              height: 32,
                              decoration: const BoxDecoration(
                                color: AppTheme.solarGold,
                                shape: BoxShape.circle,
                              ),
                              child: const Icon(
                                Icons.shopping_bag_rounded,
                                size: 17,
                                color: AppTheme.obsidian,
                              ),
                            ),
                            const SizedBox(width: 10),
                            const Expanded(
                              child: Text(
                                'Danh sách sản phẩm',
                                style: TextStyle(
                                  fontSize: 15,
                                  fontWeight: FontWeight.w700,
                                  color: AppTheme.textPrimary,
                                ),
                              ),
                            ),
                            GlassStatusPill(
                              label: '${_currentOrder.items.length} món',
                              tone: GlassPillTone.obsidian,
                            ),
                          ],
                        ),
                        const SizedBox(height: 14),
                        const Divider(height: 1),
                        const SizedBox(height: 12),
                        if (_currentOrder.items.isEmpty)
                          const Padding(
                            padding: EdgeInsets.symmetric(vertical: 16.0),
                            child: Center(
                              child: Text(
                                'Chưa có dữ liệu chi tiết từng món cho đơn này.',
                                style: TextStyle(color: AppTheme.textSecondary),
                              ),
                            ),
                          )
                        else
                          ListView.separated(
                            shrinkWrap: true,
                            physics: const NeverScrollableScrollPhysics(),
                            itemCount: _currentOrder.items.length,
                            separatorBuilder: (_, _) => const Divider(height: 18),
                            itemBuilder: (_, i) {
                              final item = _currentOrder.items[i];
                              final itemTotal = item.quantity * item.price;

                              return Row(
                                crossAxisAlignment: CrossAxisAlignment.start,
                                children: [
                                  Container(
                                    width: 26,
                                    height: 26,
                                    decoration: BoxDecoration(
                                      color: Colors.white.withValues(alpha: 0.85),
                                      shape: BoxShape.circle,
                                    ),
                                    child: Center(
                                      child: Text(
                                        '${i + 1}',
                                        style: const TextStyle(
                                          fontSize: 11.5,
                                          fontWeight: FontWeight.w800,
                                          color: AppTheme.obsidian,
                                        ),
                                      ),
                                    ),
                                  ),
                                  const SizedBox(width: 10),
                                  Expanded(
                                    child: Column(
                                      crossAxisAlignment: CrossAxisAlignment.start,
                                      children: [
                                        Text(
                                          item.productName ?? 'Sản phẩm #${item.productId}',
                                          style: const TextStyle(
                                            fontWeight: FontWeight.w700,
                                            fontSize: 13.5,
                                            color: AppTheme.textPrimary,
                                          ),
                                        ),
                                        const SizedBox(height: 2),
                                        Text(
                                          'SKU: ${item.productSku ?? "SP-${item.productId}"} • ${_currencyFormat.format(item.price)}đ × ${item.quantity}',
                                          style: const TextStyle(
                                            fontSize: 12,
                                            color: AppTheme.textSecondary,
                                          ),
                                        ),
                                      ],
                                    ),
                                  ),
                                  const SizedBox(width: 8),
                                  Text(
                                    '${_currencyFormat.format(itemTotal)}đ',
                                    style: const TextStyle(
                                      fontWeight: FontWeight.w800,
                                      fontSize: 14,
                                      color: AppTheme.textPrimary,
                                    ),
                                  ),
                                ],
                              );
                            },
                          ),
                      ],
                    ),
                  ),

                  const SizedBox(height: 18),

                  // 4. SHARE / PRINT ACTIONS
                  Row(
                    children: [
                      Expanded(
                        child: OutlinedButton.icon(
                          onPressed: _sharePdfInvoice,
                          icon: const Icon(Icons.share_rounded, size: 18),
                          label: const Text('Chia sẻ PDF'),
                        ),
                      ),
                      const SizedBox(width: 10),
                      Expanded(
                        child: ElevatedButton.icon(
                          onPressed: _openPrintPreview,
                          icon: const Icon(
                            Icons.print_rounded,
                            size: 18,
                            color: AppTheme.solarGold,
                          ),
                          label: const Text('In Hóa đơn'),
                        ),
                      ),
                    ],
                  ),

                  if (ref.read(authProvider).isAdmin && _currentOrder.status != 'CANCELLED') ...[
                    const SizedBox(height: 10),
                    TextButton.icon(
                      onPressed: _confirmDeleteOrder,
                      style: TextButton.styleFrom(foregroundColor: AppTheme.error),
                      icon: const Icon(Icons.cancel_outlined, size: 18),
                      label: const Text(
                        'Hủy đơn hàng & Hoàn trả kho',
                        style: TextStyle(fontWeight: FontWeight.w700),
                      ),
                    ),
                  ],
                ],
              ),
            ),
    );
  }

  Widget _buildInfoRow(String label, String value) {
    return Row(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        SizedBox(
          width: 115,
          child: Text(
            label,
            style: const TextStyle(fontSize: 12.5, color: AppTheme.textSecondary),
          ),
        ),
        Expanded(
          child: Text(
            value,
            style: const TextStyle(
              fontSize: 13,
              fontWeight: FontWeight.w700,
              color: AppTheme.textPrimary,
            ),
          ),
        ),
      ],
    );
  }
}
