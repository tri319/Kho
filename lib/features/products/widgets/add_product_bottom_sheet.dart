import 'dart:ui';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:image_picker/image_picker.dart';
import 'package:intl/intl.dart';
import '../../../core/providers/repository_providers.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../../../data/models/product_model.dart';
import '../../../data/repositories/chat_repository.dart';
import '../providers/category_provider.dart';
import '../providers/product_provider.dart';
import 'product_image_picker.dart';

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
  bool _isAutoFilling = false;
  String? _aiHintText;
  final ImagePicker _imagePicker = ImagePicker();
  ChatRepository get _chatRepository => ref.read(chatRepositoryProvider);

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

  Future<void> _autoFillWithAi() async {
    final name = _nameController.text.trim();
    if (name.isEmpty) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text('Vui lòng nhập Tên sản phẩm trước khi bấm AI Điền nhanh!'),
        ),
      );
      return;
    }

    setState(() => _isAutoFilling = true);
    try {
      final cats = ref.read(categoryListProvider).value ?? [];
      final currentCat = cats.where((c) => c.id == _selectedCategoryId).firstOrNull;
      final importPrice = double.tryParse(_costPriceController.text.trim());

      final res = await _chatRepository.autoFillProduct(
        productName: name,
        currentCategoryName: currentCat?.name,
        importPrice: importPrice,
      );

      if (!mounted) return;
      setState(() {
        if (res.suggestedSku.isNotEmpty) {
          _skuController.text = res.suggestedSku;
        }
        if (cats.any((c) => c.id == res.suggestedCategoryId)) {
          _selectedCategoryId = res.suggestedCategoryId;
        }
        if (res.suggestedPrice > 0) {
          _priceController.text = res.suggestedPrice.toStringAsFixed(0);
        }
        if (res.suggestedShelfLifeDays != null && res.suggestedShelfLifeDays! > 0) {
          _hasExpiry = true;
          _manufacturingDate = DateTime.now();
          _expiryDate =
              DateTime.now().add(Duration(days: res.suggestedShelfLifeDays!));
        }
        _aiHintText =
            'Đơn vị gợi ý: ${res.suggestedUnit} • ${res.suggestedDescription}';
      });

      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(
          content: Text('AI (${res.modelUsed}) đã tự điền gợi ý sản phẩm!'),
        ),
      );
    } catch (e) {
      if (!mounted) return;
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(
          content: Text(
            'Lỗi AI Điền nhanh: ${e.toString().replaceFirst("Exception: ", "")}',
          ),
        ),
      );
    } finally {
      if (mounted) setState(() => _isAutoFilling = false);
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
      final salePrice = double.tryParse(_priceController.text.trim()) ?? 0.0;
      final parsedCost = double.tryParse(_costPriceController.text.trim()) ?? 0.0;
      final stockQty = isUpdating
          ? widget.existingProduct!.stockQuantity
          : (int.tryParse(_stockController.text.trim()) ?? 0);

      final product = ProductModel(
        id: widget.existingProduct?.id,
        name: _nameController.text.trim(),
        sku: _skuController.text.trim(),
        categoryId: _selectedCategoryId ?? widget.existingProduct?.categoryId ?? 1,
        price: salePrice,
        costPrice: parsedCost,
        stockQuantity: stockQty,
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
                  Row(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Expanded(
                        child: TextFormField(
                          controller: _nameController,
                          decoration: const InputDecoration(
                            labelText: 'Tên sản phẩm',
                            prefixIcon: Icon(Icons.inventory_2_outlined),
                          ),
                          validator: (value) =>
                              value!.isEmpty ? 'Vui lòng nhập tên' : null,
                        ),
                      ),
                      const SizedBox(width: 8),
                      Padding(
                        padding: const EdgeInsets.only(top: 4),
                        child: ElevatedButton.icon(
                          style: ElevatedButton.styleFrom(
                            backgroundColor: AppTheme.obsidian,
                            foregroundColor: AppTheme.solarGold,
                            padding: const EdgeInsets.symmetric(
                              horizontal: 10,
                              vertical: 14,
                            ),
                            shape: RoundedRectangleBorder(
                              borderRadius: BorderRadius.circular(14),
                            ),
                          ),
                          onPressed: _isAutoFilling ? null : _autoFillWithAi,
                          icon: _isAutoFilling
                              ? const SizedBox(
                                  width: 14,
                                  height: 14,
                                  child: CircularProgressIndicator(
                                    strokeWidth: 2,
                                    color: AppTheme.solarGold,
                                  ),
                                )
                              : const Icon(Icons.auto_awesome_rounded, size: 16),
                          label: const Text(
                            'AI Điền nhanh',
                            style: TextStyle(
                              fontSize: 11.5,
                              fontWeight: FontWeight.w700,
                            ),
                          ),
                        ),
                      ),
                    ],
                  ),
                  if (_aiHintText != null) ...[
                    const SizedBox(height: 8),
                    Container(
                      width: double.infinity,
                      padding: const EdgeInsets.symmetric(
                        horizontal: 12,
                        vertical: 8,
                      ),
                      decoration: BoxDecoration(
                        color: AppTheme.solarGoldSoft,
                        borderRadius: BorderRadius.circular(12),
                      ),
                      child: Text(
                        _aiHintText!,
                        style: const TextStyle(
                          fontSize: 11.5,
                          fontWeight: FontWeight.w600,
                          color: AppTheme.obsidian,
                        ),
                      ),
                    ),
                  ],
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
                        isExpanded: true,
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
                                child: Text(
                                  c.name,
                                  maxLines: 1,
                                  overflow: TextOverflow.ellipsis,
                                ),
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
                          readOnly: isUpdating,
                          decoration: InputDecoration(
                            labelText: isUpdating ? 'Tồn kho (Chỉ sửa qua Phiếu kho)' : 'Tồn kho hiện tại',
                          ),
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
                  ProductImagePicker(
                    imageUrl: _imageUrl,
                    localPreviewPath: _localPreviewPath,
                    isUploading: _isUploadingImage,
                    onClearImage: () => setState(() {
                      _imageUrl = null;
                      _localPreviewPath = null;
                    }),
                    onPickImage: _pickAndUploadImage,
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
