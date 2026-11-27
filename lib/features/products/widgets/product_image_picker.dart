import 'dart:io';
import 'package:flutter/material.dart';
import 'package:image_picker/image_picker.dart';
import '../../../core/constants/api_constants.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/glass_widgets.dart';

class ProductImagePicker extends StatelessWidget {
  final String? imageUrl;
  final String? localPreviewPath;
  final bool isUploading;
  final VoidCallback onClearImage;
  final ValueChanged<ImageSource> onPickImage;

  const ProductImagePicker({
    super.key,
    required this.imageUrl,
    required this.localPreviewPath,
    required this.isUploading,
    required this.onClearImage,
    required this.onPickImage,
  });

  @override
  Widget build(BuildContext context) {
    final hasImage = localPreviewPath != null || (imageUrl != null && imageUrl!.isNotEmpty);

    return GlassCard(
      variant: GlassCardVariant.milky,
      borderRadius: 18,
      padding: const EdgeInsets.all(14),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              const Icon(
                Icons.image_outlined,
                size: 18,
                color: AppTheme.obsidian,
              ),
              const SizedBox(width: 8),
              const Expanded(
                child: Text(
                  'Hình ảnh sản phẩm',
                  style: TextStyle(
                    fontWeight: FontWeight.w700,
                    fontSize: 13.5,
                    color: AppTheme.textPrimary,
                  ),
                ),
              ),
              if (hasImage)
                TextButton.icon(
                  onPressed: isUploading ? null : onClearImage,
                  icon: const Icon(
                    Icons.delete_outline_rounded,
                    size: 16,
                    color: AppTheme.error,
                  ),
                  label: const Text(
                    'Xóa ảnh',
                    style: TextStyle(
                      fontSize: 12,
                      color: AppTheme.error,
                      fontWeight: FontWeight.w700,
                    ),
                  ),
                ),
            ],
          ),
          const SizedBox(height: 10),
          if (hasImage) ...[
            ClipRRect(
              borderRadius: BorderRadius.circular(14),
              child: Stack(
                alignment: Alignment.center,
                children: [
                  SizedBox(
                    width: double.infinity,
                    height: 150,
                    child: localPreviewPath != null
                        ? Image.file(
                            File(localPreviewPath!),
                            fit: BoxFit.cover,
                          )
                        : Image.network(
                            ApiConstants.resolveImageUrl(imageUrl),
                            fit: BoxFit.cover,
                            errorBuilder: (_, _, _) => Container(
                              color: AppTheme.surfaceVariant,
                              child: const Center(
                                child: Icon(
                                  Icons.broken_image_outlined,
                                  color: AppTheme.textTertiary,
                                ),
                              ),
                            ),
                          ),
                  ),
                  if (isUploading)
                    Container(
                      width: double.infinity,
                      height: 150,
                      color: Colors.black.withValues(alpha: 0.45),
                      child: const Column(
                        mainAxisAlignment: MainAxisAlignment.center,
                        children: [
                          CircularProgressIndicator(
                            color: AppTheme.solarGold,
                          ),
                          SizedBox(height: 8),
                          Text(
                            'Đang tải ảnh lên máy chủ...',
                            style: TextStyle(
                              color: Colors.white,
                              fontSize: 12,
                              fontWeight: FontWeight.w700,
                            ),
                          ),
                        ],
                      ),
                    ),
                ],
              ),
            ),
            const SizedBox(height: 10),
          ],
          Row(
            children: [
              Expanded(
                child: OutlinedButton.icon(
                  onPressed: isUploading ? null : () => onPickImage(ImageSource.gallery),
                  icon: const Icon(Icons.photo_library_outlined, size: 17),
                  label: const Text(
                    'Chọn từ thư viện',
                    style: TextStyle(fontSize: 12.5, fontWeight: FontWeight.w700),
                  ),
                ),
              ),
              const SizedBox(width: 8),
              Expanded(
                child: OutlinedButton.icon(
                  onPressed: isUploading ? null : () => onPickImage(ImageSource.camera),
                  icon: const Icon(Icons.camera_alt_outlined, size: 17),
                  label: const Text(
                    'Chụp ảnh',
                    style: TextStyle(fontSize: 12.5, fontWeight: FontWeight.w700),
                  ),
                ),
              ),
            ],
          ),
        ],
      ),
    );
  }
}
