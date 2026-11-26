import 'dart:io';
import 'dart:ui';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:image_picker/image_picker.dart';
import 'package:intl/intl.dart';
import '../../../core/constants/api_constants.dart';
import '../../../core/providers/repository_providers.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../../../data/models/product_model.dart';
import '../providers/category_provider.dart';
import '../providers/product_provider.dart';

class AddProductBottomSheet extends ConsumerStatefulWidget {
  final ProductModel? existingProduct;

  const AddProductBottomSheet({super.key, this.existingProduct});

  @override
  ConsumerState<AddProductBottomSheet> createState() => _AddProductBottomSheetState();
}

class _AddProductBottomSheetState extends ConsumerState<AddProductBottomSheet> {
  final _formKey = GlobalKey<FormState>();
  late final TextEditingController _nameController;
  late final TextEditingController _skuController;
  late final TextEditingController _costPriceController;
  late final TextEditingController _priceController;
  late final TextEditingController _stockController;
  late final TextEditingController _minStockController;

  bool _hasExpiry = false;
  DateTime? _expiryDate;
  DateTime? _manufacturingDate;
  int? _selectedCategoryId;
  String? _imageUrl;
  String? _localPreviewPath;
  bool _isUploadingImage = false;
  final ImagePicker _imagePicker = ImagePicker();

  @override
  void initState() {
    super.initState();
    final p = widget.existingProduct;
    _selectedCategoryId = p?.categoryId;
    _imageUrl = p?.imageUrl;
    _nameController = TextEditingController(text: p?.name ?? '');
    _skuController = TextEditingController(text: p?.sku ?? '');
    _costPriceController =
        TextEditingController(text: p != null ? p.costPrice.toStringAsFixed(0) : '');
    _priceController = TextEditingController(text: p != null ? p.price.toStringAsFixed(0) : '');
    _stockController = TextEditingController(text: p?.stockQuantity.toString() ?? '');
    _minStockController = TextEditingController(text: p?.minStockLevel.toString() ?? '');

    _hasExpiry = p?.hasExpiry ?? false;
    _expiryDate = p?.expiryDateTime;
    if (p?.manufacturingDate != null && p!.manufacturingDate!.isNotEmpty) {
      _manufacturingDate = DateTime.tryParse(p.manufacturingDate!);
    }
  }

  @override
  void dispose() {
    _nameController.dispose();
    _skuController.dispose();
    _costPriceController.dispose();
    _priceController.dispose();
    _stockController.dispose();
    _minStockController.dispose();
    super.dispose();
  }

  Future<void> _pickAndUploadImage(ImageSource source) async {
    try {
      final picked = await _imagePicker.pickImage(
        source: source,
        maxWidth: 1200,
        maxHeight: 1200,
        imageQuality: 85,
      );
      if (picked == null || !mounted) return;

      setState(() {
        _localPreviewPath = picked.path;
        _isUploadingImage = true;
      });

      final uploadedUrl =
          await ref.read(productRepositoryProvider).uploadProductImage(picked.path);

      if (!mounted) return;
      setState(() {
        _imageUrl = uploadedUrl;
        _isUploadingImage = false;
      });

      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(content: Text('Tải ảnh sản phẩm lên máy chủ thành công!')),
      );
    } catch (e) {
      if (!mounted) return;
      setState(() => _isUploadingImage = false);
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(content: Text('Lỗi tải ảnh: ${e.toString().replaceFirst("Exception: ", "")}')),
      );
    }
  }

  void _submitForm() async {
    if (_isUploadingImage) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(content: Text('Đang tải ảnh lên máy chủ, vui lòng đợi...')),
      );
      return;
    }

    if (_formKey.currentState!.validate()) {
      if (_hasExpiry && _expiryDate == null) {
        ScaffoldMessenger.of(context).showSnackBar(
          const SnackBar(
            content: Text('Vui lòng chọn Hạn sử dụng (HSD) cho sản phẩm thực phẩm.'),
          ),
        );
        return;
      }

      final isUpdating = widget.existingProduct != null;
      final salePrice = double.parse(_priceController.text);
      final parsedCost =
          double.tryParse(_costPriceController.text) ?? (salePrice * 0.78).roundToDouble();

      final product = ProductModel(
        id: widget.existingProduct?.id,
        name: _nameController.text.trim(),
        sku: _skuController.text.trim(),
        categoryId: _selectedCategoryId ?? widget.existingProduct?.categoryId ?? 1,
        price: salePrice,
        costPrice: parsedCost,
        stockQuantity: int.parse(_stockController.text),
        minStockLevel: int.parse(_minStockController.text),
        imageUrl: _imageUrl,
        expiryDate: _hasExpiry && _expiryDate != null ? _expiryDate!.toIso8601String() : null,
        manufacturingDate: _hasExpiry && _manufacturingDate != null
            ? _manufacturingDate!.toIso8601String()
            : null,
        createdAt: widget.existingProduct?.createdAt ?? DateTime.now().toIso8601String(),
      );

      try {
        if (isUpdating) {
          await ref.read(productListProvider.notifier).updateProduct(product);
        } else {
          await ref.read(productListProvider.notifier).addProduct(product);
        }
        if (!mounted) return;
        Navigator.pop(context);
        ScaffoldMessenger.of(context).showSnackBar(
          SnackBar(content: Text(isUpdating ? 'Cập nhật thành công!' : 'Thêm sản phẩm thành công!')),
        );
      } catch (error) {
        if (!mounted) return;
        ScaffoldMessenger.of(context).showSnackBar(
          SnackBar(content: Text('Lỗi: $error')),
        );
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    final bottomInset = MediaQuery.of(context).viewInsets.bottom;
    final isUpdating = widget.existingProduct != null;

    return ClipRRect(
      borderRadius: const BorderRadius.vertical(top: Radius.circular(28)),
      child: BackdropFilter(
        filter: ImageFilter.blur(sigmaX: 22, sigmaY: 22),
        child: Container(
          decoration: BoxDecoration(
            gradient: LinearGradient(
              begin: Alignment.topCenter,
              end: Alignment.bottomCenter,
              colors: [
                const Color(0xFFFAF6F0).withValues(alpha: 0.94),
                const Color(0xFFEBE1D3).withValues(alpha: 0.92),
              ],
            ),
            borderRadius: const BorderRadius.vertical(top: Radius.circular(28)),
            border: Border.all(color: Colors.white, width: 1.2),
          ),
          padding: EdgeInsets.fromLTRB(18, 14, 18, bottomInset + 24),
          child: Form(
            key: _formKey,
            child: SingleChildScrollView(
              child: Column(
                mainAxisSize: MainAxisSize.min,
                children: [
                  Container(
                    width: 42,
                    height: 4,
                    decoration: BoxDecoration(
                      color: AppTheme.textTertiary.withValues(alpha: 0.5),
                      borderRadius: BorderRadius.circular(999),
                    ),
                  ),
                  const SizedBox(height: 14),
                  Row(
                    children: [
                      Container(
                        width: 36,
                        height: 36,
                        decoration: const BoxDecoration(
                          color: AppTheme.obsidian,
                          shape: BoxShape.circle,
                        ),
                        child: Icon(
                          isUpdating ? Icons.edit_rounded : Icons.add_box_rounded,
                          color: AppTheme.solarGold,
                          size: 18,
                        ),
                      ),
                      const SizedBox(width: 10),
                      Expanded(
                        child: Text(
                          isUpdating ? 'Cập Nhật Sản Phẩm' : 'Thêm Sản Phẩm Mới',
                          style: const TextStyle(
                            fontSize: 18,
                            fontWeight: FontWeight.w800,
                            color: AppTheme.textPrimary,
                          ),
                        ),
                      ),
                      GlassCircleButton(
                        size: 32,
                        icon: Icons.close_rounded,
                        onTap: () => Navigator.pop(context),
                      ),
                    ],
                  ),
                  const SizedBox(height: 16),
                  TextFormField(
                    controller: _nameController,
                    decoration: const InputDecoration(
                      labelText: 'Tên sản phẩm',
                      prefixIcon: Icon(Icons.inventory_2_outlined),
                    ),
                    validator: (value) => value!.isEmpty ? 'Vui lòng nhập tên' : null,
                  ),
                  const SizedBox(height: 12),
                  TextFormField(
                    controller: _skuController,
                    decoration: const InputDecoration(
                      labelText: 'Mã SKU / Barcode',
                      prefixIcon: Icon(Icons.qr_code_rounded),
                    ),
                    validator: (value) => value!.isEmpty ? 'Vui lòng nhập mã SKU' : null,
                  ),
                  const SizedBox(height: 12),
                  Consumer(
                    builder: (context, ref, _) {
                      final cats = ref.watch(categoryListProvider).value ?? [];
                      if (cats.isEmpty) {
                        return const SizedBox.shrink();
                      }
                      final effectiveId = cats.any((c) => c.id == _selectedCategoryId)
                          ? _selectedCategoryId
                          : cats.first.id;
                      if (_selectedCategoryId == null && effectiveId != null) {
                        WidgetsBinding.instance.addPostFrameCallback((_) {
                          if (mounted && _selectedCategoryId == null) {
                            setState(() => _selectedCategoryId = effectiveId);
                          }
                        });
                      }
                      return DropdownButtonFormField<int>(
                        initialValue: effectiveId,
                        decoration: const InputDecoration(
                          labelText: 'Danh mục sản phẩm',
                          prefixIcon: Icon(Icons.category_outlined),
                        ),
                        items: cats
                            .where((c) => c.id != null)
                            .map(
                              (c) => DropdownMenuItem<int>(
                                value: c.id!,
                                child: Text(c.name),
                              ),
                            )
                            .toList(),
                        onChanged: (val) => setState(() => _selectedCategoryId = val),
                      );
                    },
                  ),
                  const SizedBox(height: 12),
                  Row(
                    children: [
                      Expanded(
                        child: TextFormField(
                          controller: _costPriceController,
                          decoration: const InputDecoration(labelText: 'Giá vốn (đ)'),
                          keyboardType: TextInputType.number,
                          validator: (value) => value!.isEmpty ? 'Nhập giá vốn' : null,
                        ),
                      ),
                      const SizedBox(width: 10),
                      Expanded(
                        child: TextFormField(
                          controller: _priceController,
                          decoration: const InputDecoration(labelText: 'Giá bán (đ)'),
                          keyboardType: TextInputType.number,
                          validator: (value) => value!.isEmpty ? 'Nhập giá bán' : null,
                        ),
                      ),
                    ],
                  ),
                  const SizedBox(height: 12),
                  Row(
                    children: [
                      Expanded(
                        child: TextFormField(
                          controller: _stockController,
                          decoration: const InputDecoration(labelText: 'Tồn kho hiện tại'),
                          keyboardType: TextInputType.number,
                          validator: (value) => value!.isEmpty ? 'Nhập số lượng' : null,
                        ),
                      ),
                      const SizedBox(width: 10),
                      Expanded(
                        child: TextFormField(
                          controller: _minStockController,
                          decoration: const InputDecoration(labelText: 'Tồn tối thiểu'),
                          keyboardType: TextInputType.number,
                          validator: (value) => value!.isEmpty ? 'Nhập mức tồn' : null,
                        ),
                      ),
                    ],
                  ),
                  const SizedBox(height: 14),
                  GlassCard(
                    variant: GlassCardVariant.milky,
                    borderRadius: 18,
                    padding: EdgeInsets.zero,
                    child: Column(
                      children: [
                        SwitchListTile(
                          contentPadding: const EdgeInsets.symmetric(horizontal: 14, vertical: 2),
                          title: const Text(
                            'Hàng thực phẩm / Có hạn sử dụng',
                            style: TextStyle(
                              fontWeight: FontWeight.w700,
                              fontSize: 13.5,
                              color: AppTheme.textPrimary,
                            ),
                          ),
                          subtitle: const Text(
                            'Theo dõi HSD, cảnh báo hết hạn & cận date',
                            style: TextStyle(fontSize: 11.5, color: AppTheme.textSecondary),
                          ),
                          value: _hasExpiry,
                          activeThumbColor: AppTheme.solarGold,
                          activeTrackColor: AppTheme.obsidian,
                          onChanged: (val) {
                            setState(() {
                              _hasExpiry = val;
                              if (!val) {
                                _expiryDate = null;
                                _manufacturingDate = null;
                              }
                            });
                          },
                        ),
                        if (_hasExpiry) ...[
                          const Divider(height: 1),
                          Padding(
                            padding: const EdgeInsets.all(12),
                            child: Column(
                              children: [
                                InkWell(
                                  borderRadius: BorderRadius.circular(12),
                                  onTap: () async {
                                    final picked = await showDatePicker(
                                      context: context,
                                      initialDate: _manufacturingDate ??
                                          DateTime.now().subtract(const Duration(days: 30)),
                                      firstDate: DateTime(2020),
                                      lastDate: DateTime(2035),
                                    );
                                    if (picked != null) {
                                      setState(() => _manufacturingDate = picked);
                                    }
                                  },
                                  child: Container(
                                    padding:
                                        const EdgeInsets.symmetric(horizontal: 12, vertical: 11),
                                    decoration: BoxDecoration(
                                      color: Colors.white.withValues(alpha: 0.85),
                                      borderRadius: BorderRadius.circular(12),
                                      border: Border.all(color: Colors.white),
                                    ),
                                    child: Row(
                                      children: [
                                        const Icon(
                                          Icons.calendar_today_outlined,
                                          size: 17,
                                          color: AppTheme.textSecondary,
                                        ),
                                        const SizedBox(width: 10),
                                        Expanded(
                                          child: Text(
                                            _manufacturingDate != null
                                                ? 'Ngày SX: ${DateFormat('dd/MM/yyyy').format(_manufacturingDate!)}'
                                                : 'Chọn ngày sản xuất (NSX - Tùy chọn)',
                                            style: TextStyle(
                                              fontSize: 13,
                                              color: _manufacturingDate != null
                                                  ? AppTheme.textPrimary
                                                  : AppTheme.textTertiary,
                                            ),
                                          ),
                                        ),
                                        if (_manufacturingDate != null)
                                          InkWell(
                                            onTap: () => setState(() => _manufacturingDate = null),
                                            child: const Icon(
                                              Icons.clear,
                                              size: 16,
                                              color: AppTheme.textSecondary,
                                            ),
                                          ),
                                      ],
                                    ),
                                  ),
                                ),
                                const SizedBox(height: 8),
                                InkWell(
                                  borderRadius: BorderRadius.circular(12),
                                  onTap: () async {
                                    final picked = await showDatePicker(
                                      context: context,
                                      initialDate: _expiryDate ??
                                          DateTime.now().add(const Duration(days: 180)),
                                      firstDate: DateTime(2020),
                                      lastDate: DateTime(2035),
                                    );
                                    if (picked != null) {
                                      setState(() => _expiryDate = picked);
                                    }
                                  },
                                  child: Container(
                                    padding:
                                        const EdgeInsets.symmetric(horizontal: 12, vertical: 11),
                                    decoration: BoxDecoration(
                                      color: Colors.white.withValues(alpha: 0.85),
                                      borderRadius: BorderRadius.circular(12),
                                      border: Border.all(
                                        color: _expiryDate != null
                                            ? AppTheme.obsidian
                                            : AppTheme.error,
                                      ),
                                    ),
                                    child: Row(
                                      children: [
                                        Icon(
                                          Icons.event_busy_rounded,
                                          size: 17,
                                          color: _expiryDate != null
                                              ? AppTheme.obsidian
                                              : AppTheme.error,
                                        ),
                                        const SizedBox(width: 10),
                                        Expanded(
                                          child: Text(
                                            _expiryDate != null
                                                ? 'Hạn sử dụng: ${DateFormat('dd/MM/yyyy').format(_expiryDate!)}'
                                                : 'Chọn Hạn sử dụng (HSD) * (Bắt buộc)',
                                            style: TextStyle(
                                              fontSize: 13,
                                              fontWeight: FontWeight.w600,
                                              color: _expiryDate != null
                                                  ? AppTheme.textPrimary
                                                  : AppTheme.error,
                                            ),
                                          ),
                                        ),
                                        const Icon(
                                          Icons.arrow_drop_down,
                                          color: AppTheme.textSecondary,
                                        ),
                                      ],
                                    ),
                                  ),
                                ),
                              ],
                            ),
                          ),
                        ],
                      ],
                    ),
                  ),
                  const SizedBox(height: 14),
                  GlassCard(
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
                            if ((_imageUrl != null && _imageUrl!.isNotEmpty) ||
                                _localPreviewPath != null)
                              TextButton.icon(
                                onPressed: _isUploadingImage
                                    ? null
                                    : () => setState(() {
                                          _imageUrl = null;
                                          _localPreviewPath = null;
                                        }),
                                icon: const Icon(Icons.delete_outline_rounded,
                                    size: 16, color: AppTheme.error),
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
                        if (_localPreviewPath != null ||
                            (_imageUrl != null && _imageUrl!.isNotEmpty))
                          ClipRRect(
                            borderRadius: BorderRadius.circular(14),
                            child: Stack(
                              alignment: Alignment.center,
                              children: [
                                SizedBox(
                                  width: double.infinity,
                                  height: 150,
                                  child: _localPreviewPath != null
                                      ? Image.file(
                                          File(_localPreviewPath!),
                                          fit: BoxFit.cover,
                                        )
                                      : Image.network(
                                          ApiConstants.resolveImageUrl(_imageUrl),
                                          fit: BoxFit.cover,
                                          errorBuilder: (_, _, _) => Container(
                                            color: AppTheme.surfaceVariant,
                                            child: const Center(
                                              child: Icon(Icons.broken_image_outlined,
                                                  color: AppTheme.textTertiary),
                                            ),
                                          ),
                                        ),
                                ),
                                if (_isUploadingImage)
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
                        if (_localPreviewPath != null ||
                            (_imageUrl != null && _imageUrl!.isNotEmpty))
                          const SizedBox(height: 10),
                        Row(
                          children: [
                            Expanded(
                              child: OutlinedButton.icon(
                                onPressed: _isUploadingImage
                                    ? null
                                    : () => _pickAndUploadImage(ImageSource.gallery),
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
                                onPressed: _isUploadingImage
                                    ? null
                                    : () => _pickAndUploadImage(ImageSource.camera),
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
                  ),
                  const SizedBox(height: 20),
                  SizedBox(
                    width: double.infinity,
                    child: ElevatedButton.icon(
                      onPressed: _isUploadingImage ? null : _submitForm,
                      style: ElevatedButton.styleFrom(
                        padding: const EdgeInsets.symmetric(vertical: 15),
                      ),
                      icon: const Icon(Icons.check_circle_rounded, color: AppTheme.solarGold),
                      label: Text(
                        isUpdating ? 'Cập Nhật Sản Phẩm' : 'Lưu Sản Phẩm Vào Kho',
                        style: const TextStyle(fontSize: 15, fontWeight: FontWeight.w700),
                      ),
                    ),
                  ),
                ],
              ),
            ),
          ),
        ),
      ),
    );
  }
}
