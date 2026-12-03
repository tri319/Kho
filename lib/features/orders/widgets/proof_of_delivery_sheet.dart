import 'dart:io';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:geolocator/geolocator.dart';
import 'package:image_picker/image_picker.dart';
import 'package:intl/intl.dart';
import '../../../core/constants/api_constants.dart';
import '../../../core/providers/repository_providers.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../../../data/models/order_model.dart';
import '../providers/order_provider.dart';

Future<OrderModel?> showProofOfDeliverySheet({
  required BuildContext context,
  required WidgetRef ref,
  required OrderModel order,
  required NumberFormat currencyFormat,
}) async {
  if (order.id == null) return null;
  final picker = ImagePicker();
  final noteCtrl = TextEditingController(text: order.deliveryAddressNote ?? '');

  String? localImgPath;
  String? uploadedImgUrl = order.deliveryProofImageUrl;
  double? lat = order.deliveryLatitude;
  double? lng = order.deliveryLongitude;
  double? accuracy = order.deliveryAccuracyMeters;
  bool isUploadingImg = false;
  bool isFetchingGps = false;
  bool isSubmitting = false;
  bool markFullyPaid = order.debtAmount > 0;
  String? gpsStatusText = (lat != null && lng != null)
      ? '${lat.toStringAsFixed(6)}, ${lng.toStringAsFixed(6)} (±${accuracy?.round() ?? 0}m)'
      : null;
  String? gpsError;
  OrderModel? updatedOrder;

  Future<void> fetchGps(StateSetter setModalState) async {
    setModalState(() {
      isFetchingGps = true;
      gpsError = null;
    });
    try {
      final serviceEnabled = await Geolocator.isLocationServiceEnabled();
      if (!serviceEnabled) throw Exception('Dịch vụ định vị GPS trên máy đang tắt.');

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

      final url = await ref.read(orderRepositoryProvider).uploadDeliveryProofImage(picked.path);
      setModalState(() {
        uploadedImgUrl = url;
        isUploadingImg = false;
      });
    } catch (e) {
      setModalState(() => isUploadingImg = false);
      if (context.mounted) {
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
          padding: EdgeInsets.fromLTRB(18, 16, 18, MediaQuery.of(ctx).viewInsets.bottom + 24),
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
                      decoration: const BoxDecoration(color: AppTheme.obsidian, shape: BoxShape.circle),
                      child: const Icon(Icons.verified_rounded, color: AppTheme.solarGold, size: 20),
                    ),
                    const SizedBox(width: 10),
                    const Expanded(
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Text(
                            'Xác nhận giao hàng (POD)',
                            style: TextStyle(fontSize: 16.5, fontWeight: FontWeight.w800, color: AppTheme.textPrimary),
                          ),
                          Text(
                            'Chụp ảnh bàn giao & lưu tọa độ GPS thực tế',
                            style: TextStyle(fontSize: 12, color: AppTheme.textSecondary),
                          ),
                        ],
                      ),
                    ),
                  ],
                ),
                const SizedBox(height: 16),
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
                            child: Text('Tọa độ GPS điểm giao', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 13)),
                          ),
                          TextButton.icon(
                            onPressed: isFetchingGps ? null : () => fetchGps(setModalState),
                            icon: isFetchingGps
                                ? const SizedBox(width: 13, height: 13, child: CircularProgressIndicator(strokeWidth: 2))
                                : const Icon(Icons.my_location_rounded, size: 15),
                            label: Text(
                              isFetchingGps ? 'Đang lấy...' : 'Lấy GPS',
                              style: const TextStyle(fontSize: 12, fontWeight: FontWeight.w700),
                            ),
                          ),
                        ],
                      ),
                      if (gpsStatusText != null)
                        Text(gpsStatusText!, style: const TextStyle(fontSize: 12.5, fontWeight: FontWeight.w700, color: AppTheme.success))
                      else if (gpsError != null)
                        Text(gpsError!, style: const TextStyle(fontSize: 12, color: AppTheme.error))
                      else
                        const Text(
                          'Chưa có tọa độ GPS (vẫn có thể xác nhận không kèm GPS)',
                          style: TextStyle(fontSize: 12, color: AppTheme.textSecondary),
                        ),
                    ],
                  ),
                ),
                const SizedBox(height: 12),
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
                          Text('Ảnh bàn giao hàng (Tùy chọn)', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 13)),
                        ],
                      ),
                      const SizedBox(height: 10),
                      if (localImgPath != null || (uploadedImgUrl != null && uploadedImgUrl!.isNotEmpty)) ...[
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
                                    : Image.network(ApiConstants.resolveImageUrl(uploadedImgUrl), fit: BoxFit.cover),
                              ),
                              if (isUploadingImg)
                                Container(
                                  width: double.infinity,
                                  height: 140,
                                  color: Colors.black.withValues(alpha: 0.45),
                                  child: const Center(child: CircularProgressIndicator(color: AppTheme.solarGold)),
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
                              onPressed: isUploadingImg ? null : () => pickDeliveryPhoto(ImageSource.camera, setModalState),
                              icon: const Icon(Icons.camera_alt_outlined, size: 16, color: AppTheme.solarGold),
                              label: const Text('Chụp ảnh', style: TextStyle(fontSize: 12.5)),
                            ),
                          ),
                          const SizedBox(width: 8),
                          Expanded(
                            child: OutlinedButton.icon(
                              onPressed: isUploadingImg ? null : () => pickDeliveryPhoto(ImageSource.gallery, setModalState),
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
                if (order.debtAmount > 0) ...[
                  const SizedBox(height: 8),
                  SwitchListTile(
                    contentPadding: EdgeInsets.zero,
                    title: const Text('Khách đã thanh toán đủ khi nhận hàng', style: TextStyle(fontSize: 13, fontWeight: FontWeight.w700)),
                    subtitle: Text('Thu thêm ${currencyFormat.format(order.debtAmount)}đ', style: const TextStyle(fontSize: 11.5, color: AppTheme.success)),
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
                            if (markFullyPaid && order.debtAmount > 0) {
                              await ref.read(orderListProvider.notifier).addOrderPayment(
                                    order.id!,
                                    amount: order.debtAmount,
                                    paymentMethod: 'Cash',
                                    note: 'Thu đủ khi xác nhận giao hàng (POD)',
                                  );
                            }
                            updatedOrder = await ref.read(orderListProvider.notifier).updateOrderPayment(
                                  order.id!,
                                  null,
                                  status: 'COMPLETED',
                                  deliveryProofImageUrl: uploadedImgUrl,
                                  deliveryLatitude: lat,
                                  deliveryLongitude: lng,
                                  deliveryAccuracyMeters: accuracy,
                                  deliveryAddressNote: noteCtrl.text.trim().isEmpty ? null : noteCtrl.text.trim(),
                                );
                            if (ctx.mounted) Navigator.pop(ctx);
                          } catch (e) {
                            setModalState(() => isSubmitting = false);
                            if (context.mounted) {
                              ScaffoldMessenger.of(context).showSnackBar(
                                SnackBar(content: Text('Lỗi: ${e.toString().replaceFirst("Exception: ", "")}')),
                              );
                            }
                          }
                        },
                  style: ElevatedButton.styleFrom(padding: const EdgeInsets.symmetric(vertical: 14)),
                  icon: isSubmitting
                      ? const SizedBox(width: 16, height: 16, child: CircularProgressIndicator(strokeWidth: 2, color: AppTheme.solarGold))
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
  return updatedOrder;
}
