import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:intl/intl.dart';
import '../../../core/providers/repository_providers.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/barcode_scanner_screen.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../../../data/models/customer_model.dart';
import '../../../data/models/product_model.dart';
import '../../../data/models/supplier_model.dart';
import '../../auth/providers/auth_provider.dart';
import '../../customers/providers/customer_provider.dart';
import '../../products/providers/product_provider.dart';
import '../../suppliers/providers/supplier_provider.dart';
import '../providers/inventory_provider.dart';
import 'voucher_detail_screen.dart';

class _VoucherItemDraft {
  ProductModel? product;
  final TextEditingController unitCtrl = TextEditingController(text: 'Cái');
  final TextEditingController qtyCtrl = TextEditingController(text: '1');
  final TextEditingController priceCtrl = TextEditingController(text: '0');
  final TextEditingController noteCtrl = TextEditingController();

  void dispose() {
    unitCtrl.dispose();
    qtyCtrl.dispose();
    priceCtrl.dispose();
    noteCtrl.dispose();
  }

  int get quantity => int.tryParse(qtyCtrl.text.trim()) ?? 0;
  double get unitPrice => double.tryParse(priceCtrl.text.trim().replaceAll(',', '')) ?? 0;
  double get lineTotal => quantity.abs() * unitPrice;
}

class AddTransactionScreen extends ConsumerStatefulWidget {
  final String type; // 'IN', 'OUT', 'ADJUST'

  const AddTransactionScreen({super.key, required this.type});

  @override
  ConsumerState<AddTransactionScreen> createState() => _AddTransactionScreenState();
}

class _AddTransactionScreenState extends ConsumerState<AddTransactionScreen> {
  final _formKey = GlobalKey<FormState>();
  late String _txType;

  final _voucherNumberCtrl = TextEditingController();
  final _warehouseCtrl = TextEditingController(text: 'Kho chính');
  final _partnerCtrl = TextEditingController();
  final _delivererCtrl = TextEditingController();
  final _keeperCtrl = TextEditingController();
  final _receiverCtrl = TextEditingController();
  final _accountantCtrl = TextEditingController();
  final _managerCtrl = TextEditingController(text: 'Trần Ngọc Trí');
  final _noteCtrl = TextEditingController();

  SupplierModel? _selectedSupplier;
  CustomerModel? _selectedCustomer;
  final List<_VoucherItemDraft> _items = [];
  bool _isSubmitting = false;

  final _currencyFmt = NumberFormat('#,###', 'vi_VN');

  @override
  void initState() {
    super.initState();
    _txType = widget.type;
    _items.add(_VoucherItemDraft());
    _loadDefaults();
  }

  Future<void> _loadDefaults() async {
    final user = ref.read(authProvider).user;
    final userName = (user?['name'] ?? user?['fullName'] ?? '').toString();
    if (userName.isNotEmpty && _keeperCtrl.text.isEmpty) {
      _keeperCtrl.text = userName;
    }
    final nextNum = await ref.read(inventoryRepositoryProvider).getNextVoucherNumber();
    if (mounted && nextNum != null && _voucherNumberCtrl.text.isEmpty) {
      setState(() {
        _voucherNumberCtrl.text = nextNum;
      });
    }
  }

  @override
  void dispose() {
    _voucherNumberCtrl.dispose();
    _warehouseCtrl.dispose();
    _partnerCtrl.dispose();
    _delivererCtrl.dispose();
    _keeperCtrl.dispose();
    _receiverCtrl.dispose();
    _accountantCtrl.dispose();
    _managerCtrl.dispose();
    _noteCtrl.dispose();
    for (final it in _items) {
      it.dispose();
    }
    super.dispose();
  }

  String get typeLabel {
    if (_txType == 'IN') return 'Phiếu Nhập Kho';
    if (_txType == 'OUT') return 'Phiếu Xuất Kho';
    return 'Phiếu Kiểm Kê Kho';
  }

  void _onTypeChanged(String newType) {
    setState(() {
      _txType = newType;
      for (final item in _items) {
        if (item.product != null) {
          final p = item.product!;
          final suggested = _txType == 'IN'
              ? (p.costPrice > 0 ? p.costPrice : p.price)
              : p.price;
          item.priceCtrl.text = suggested.toStringAsFixed(0);
        }
      }
    });
  }

  void _addItemRow() {
    setState(() {
      _items.add(_VoucherItemDraft());
    });
  }

  void _removeItemRow(int index) {
    if (_items.length <= 1) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(content: Text('Phiếu phải có ít nhất 1 mặt hàng!')),
      );
      return;
    }
    setState(() {
      _items[index].dispose();
      _items.removeAt(index);
    });
  }

  Future<void> _scanBarcodeForItem(int index) async {
    final scannedCode = await Navigator.push<String>(
      context,
      MaterialPageRoute(
        builder: (_) => const BarcodeScannerScreen(title: 'Quét mã sản phẩm'),
      ),
    );
    if (scannedCode == null || scannedCode.isEmpty || !mounted) return;

    final products = ref.read(productListProvider).value ?? [];
    final matched = products.where(
      (p) =>
          p.sku.toLowerCase() == scannedCode.toLowerCase() ||
          p.id.toString() == scannedCode,
    );

    if (matched.isNotEmpty) {
      final p = matched.first;
      setState(() {
        _items[index].product = p;
        final suggested = _txType == 'IN'
            ? (p.costPrice > 0 ? p.costPrice : p.price)
            : p.price;
        _items[index].priceCtrl.text = suggested.toStringAsFixed(0);
      });
    } else {
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(content: Text('Không tìm thấy sản phẩm mã "$scannedCode"')),
      );
    }
  }

  int get _totalQuantity => _items.fold(0, (sum, i) => sum + i.quantity);
  double get _totalAmount => _items.fold(0.0, (sum, i) => sum + i.lineTotal);

  Future<void> _submit() async {
    if (!_formKey.currentState!.validate()) return;

    for (int i = 0; i < _items.length; i++) {
      final it = _items[i];
      if (it.product == null) {
        ScaffoldMessenger.of(context).showSnackBar(
          SnackBar(content: Text('Vui lòng chọn sản phẩm cho dòng #${i + 1}')),
        );
        return;
      }
      if (it.quantity == 0 || (_txType != 'ADJUST' && it.quantity < 0)) {
        ScaffoldMessenger.of(context).showSnackBar(
          SnackBar(content: Text('Số lượng dòng #${i + 1} không hợp lệ')),
        );
        return;
      }
    }

    setState(() => _isSubmitting = true);

    final payload = {
      'voucherNumber': _voucherNumberCtrl.text.trim().isEmpty
          ? null
          : _voucherNumberCtrl.text.trim(),
      'type': _txType,
      'warehouseName': _warehouseCtrl.text.trim().isEmpty
          ? 'Kho chính'
          : _warehouseCtrl.text.trim(),
      'supplierId': _txType == 'IN' ? _selectedSupplier?.id : null,
      'customerId': _txType == 'OUT' ? _selectedCustomer?.id : null,
      'partnerName': _partnerCtrl.text.trim().isEmpty ? null : _partnerCtrl.text.trim(),
      'delivererName': _delivererCtrl.text.trim().isEmpty ? null : _delivererCtrl.text.trim(),
      'warehouseKeeperName': _keeperCtrl.text.trim().isEmpty ? null : _keeperCtrl.text.trim(),
      'receiverName': _receiverCtrl.text.trim().isEmpty ? null : _receiverCtrl.text.trim(),
      'accountantName': _accountantCtrl.text.trim().isEmpty ? null : _accountantCtrl.text.trim(),
      'managerName': _managerCtrl.text.trim().isEmpty ? null : _managerCtrl.text.trim(),
      'note': _noteCtrl.text.trim().isEmpty ? null : _noteCtrl.text.trim(),
      'items': _items.map((it) {
        return {
          'productId': it.product!.id!,
          'quantity': it.quantity,
          'unit': it.unitCtrl.text.trim().isEmpty ? 'Cái' : it.unitCtrl.text.trim(),
          'unitPrice': it.unitPrice,
          'note': it.noteCtrl.text.trim().isEmpty ? null : it.noteCtrl.text.trim(),
        };
      }).toList(),
    };

    try {
      final createdVoucher =
          await ref.read(voucherListProvider.notifier).createVoucher(payload);
      if (!mounted) return;
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(
          content: Text(
            'Đã lưu $typeLabel số ${createdVoucher.displayNumber} thành công!',
          ),
        ),
      );
      Navigator.pushReplacement(
        context,
        MaterialPageRoute(
          builder: (_) => VoucherDetailScreen(voucher: createdVoucher),
        ),
      );
    } catch (e) {
      if (mounted) {
        setState(() => _isSubmitting = false);
        ScaffoldMessenger.of(context).showSnackBar(
          SnackBar(content: Text('Lỗi lập phiếu: $e')),
        );
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    final productsAsync = ref.watch(productListProvider);
    final suppliersAsync = ref.watch(supplierListProvider);
    final customersAsync = ref.watch(customerListProvider);

    return GlassSubPageScaffold(
      title: 'Lập $typeLabel',
      subtitle: 'Đầy đủ thông tin chứng từ & in PDF theo mẫu',
      body: Form(
        key: _formKey,
        child: SingleChildScrollView(
          padding: const EdgeInsets.fromLTRB(14, 8, 14, 32),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              // 1. CHỌN LOẠI PHIẾU NHANH
              GlassPillTabs<String>(
                wrapInTrack: true,
                selectedValue: _txType,
                onSelected: _onTypeChanged,
                items: const [
                  GlassTabItem(value: 'IN', label: 'Nhập Kho', dotColor: AppTheme.success),
                  GlassTabItem(value: 'OUT', label: 'Xuất Kho', dotColor: AppTheme.solarGoldDeep),
                  GlassTabItem(value: 'ADJUST', label: 'Kiểm Kê', dotColor: AppTheme.obsidian),
                ],
              ),
              const SizedBox(height: 12),

              // 2. THÔNG TIN CHUNG CỦA PHIẾU
              GlassCard(
                padding: const EdgeInsets.all(16),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    const Text(
                      'Thông tin chứng từ',
                      style: TextStyle(fontSize: 15, fontWeight: FontWeight.w800),
                    ),
                    const SizedBox(height: 12),
                    Row(
                      children: [
                        Expanded(
                          child: TextFormField(
                            controller: _voucherNumberCtrl,
                            style: const TextStyle(
                              fontWeight: FontWeight.w800,
                              color: Color(0xFFD92D20),
                            ),
                            decoration: const InputDecoration(
                              labelText: 'Số phiếu',
                              hintText: '0000001',
                              prefixIcon: Icon(Icons.tag_rounded),
                            ),
                          ),
                        ),
                        const SizedBox(width: 10),
                        Expanded(
                          child: TextFormField(
                            controller: _warehouseCtrl,
                            decoration: InputDecoration(
                              labelText: _txType == 'IN'
                                  ? 'Nhập tại kho *'
                                  : (_txType == 'OUT' ? 'Xuất tại kho *' : 'Kho kiểm kê *'),
                              prefixIcon: const Icon(Icons.warehouse_outlined),
                            ),
                            validator: (v) =>
                                (v == null || v.trim().isEmpty) ? 'Nhập tên kho' : null,
                          ),
                        ),
                      ],
                    ),
                    const SizedBox(height: 12),

                    if (_txType == 'IN') ...[
                      suppliersAsync.when(
                        loading: () => const LinearProgressIndicator(),
                        error: (_, _) => const SizedBox.shrink(),
                        data: (suppliers) => DropdownButtonFormField<SupplierModel>(
                          isExpanded: true,
                          initialValue: _selectedSupplier,
                          decoration: const InputDecoration(
                            labelText: 'Chọn Nhà cung cấp',
                            prefixIcon: Icon(Icons.storefront_outlined),
                          ),
                          items: suppliers
                              .map((s) => DropdownMenuItem(
                                    value: s,
                                    child: Text(s.name, overflow: TextOverflow.ellipsis),
                                  ))
                              .toList(),
                          onChanged: (val) {
                            setState(() {
                              _selectedSupplier = val;
                              if (val != null) {
                                _partnerCtrl.text = val.name;
                                if (_delivererCtrl.text.isEmpty) {
                                  _delivererCtrl.text = val.name;
                                }
                              }
                            });
                          },
                        ),
                      ),
                      const SizedBox(height: 12),
                    ],

                    if (_txType == 'OUT') ...[
                      customersAsync.when(
                        loading: () => const LinearProgressIndicator(),
                        error: (_, _) => const SizedBox.shrink(),
                        data: (customers) => DropdownButtonFormField<CustomerModel>(
                          isExpanded: true,
                          initialValue: _selectedCustomer,
                          decoration: const InputDecoration(
                            labelText: 'Chọn Khách hàng / Nơi nhận',
                            prefixIcon: Icon(Icons.person_outline_rounded),
                          ),
                          items: customers
                              .map((c) => DropdownMenuItem(
                                    value: c,
                                    child: Text('${c.name} (${c.phone})', overflow: TextOverflow.ellipsis),
                                  ))
                              .toList(),
                          onChanged: (val) {
                            setState(() {
                              _selectedCustomer = val;
                              if (val != null) {
                                _partnerCtrl.text = val.name;
                                if (_receiverCtrl.text.isEmpty) {
                                  _receiverCtrl.text = val.name;
                                }
                              }
                            });
                          },
                        ),
                      ),
                      const SizedBox(height: 12),
                    ],

                    TextFormField(
                      controller: _partnerCtrl,
                      decoration: InputDecoration(
                        labelText: _txType == 'IN'
                            ? 'Tên Nhà cung cấp (hoặc nhập tay)'
                            : (_txType == 'OUT'
                                ? 'Tên Khách hàng / Nơi nhận'
                                : 'Bộ phận / Đối tượng kiểm kê'),
                        prefixIcon: const Icon(Icons.business_outlined),
                      ),
                    ),
                  ],
                ),
              ),
              const SizedBox(height: 12),

              // 3. DANH SÁCH HÀNG HÓA (NHIỀU DÒNG)
              GlassCard(
                padding: const EdgeInsets.all(16),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Row(
                      mainAxisAlignment: MainAxisAlignment.spaceBetween,
                      children: [
                        Text(
                          'Chi tiết hàng hóa (${_items.length} dòng)',
                          style: const TextStyle(fontSize: 15, fontWeight: FontWeight.w800),
                        ),
                        TextButton.icon(
                          onPressed: _addItemRow,
                          icon: const Icon(Icons.add_circle_outline_rounded, size: 18),
                          label: const Text('Thêm hàng'),
                        ),
                      ],
                    ),
                    const SizedBox(height: 8),
                    productsAsync.when(
                      loading: () => const LinearProgressIndicator(),
                      error: (_, _) => const Text(
                        'Không thể tải danh sách sản phẩm',
                        style: TextStyle(color: AppTheme.error),
                      ),
                      data: (products) => Column(
                        children: List.generate(_items.length, (idx) {
                          final draft = _items[idx];
                          return Container(
                            margin: const EdgeInsets.only(bottom: 12),
                            padding: const EdgeInsets.all(12),
                            decoration: BoxDecoration(
                              color: Colors.white.withValues(alpha: 0.72),
                              borderRadius: BorderRadius.circular(16),
                              border: Border.all(color: Colors.white),
                            ),
                            child: Column(
                              crossAxisAlignment: CrossAxisAlignment.start,
                              children: [
                                Row(
                                  mainAxisAlignment: MainAxisAlignment.spaceBetween,
                                  children: [
                                    Text(
                                      'Mặt hàng #${idx + 1}',
                                      style: const TextStyle(
                                        fontWeight: FontWeight.w800,
                                        fontSize: 12.5,
                                        color: AppTheme.textSecondary,
                                      ),
                                    ),
                                    if (_items.length > 1)
                                      InkWell(
                                        onTap: () => _removeItemRow(idx),
                                        child: const Icon(
                                          Icons.delete_outline_rounded,
                                          size: 19,
                                          color: AppTheme.error,
                                        ),
                                      ),
                                  ],
                                ),
                                const SizedBox(height: 8),
                                Row(
                                  children: [
                                    Expanded(
                                      child: DropdownButtonFormField<ProductModel>(
                                        key: ValueKey('${idx}_${draft.product?.id}'),
                                        isExpanded: true,
                                        initialValue: draft.product,
                                        decoration: const InputDecoration(
                                          labelText: 'Tên hàng *',
                                          isDense: true,
                                        ),
                                        items: products
                                            .map((p) => DropdownMenuItem(
                                                  value: p,
                                                  child: Text(
                                                    '${p.sku} - ${p.name} (Tồn: ${p.stockQuantity})',
                                                    overflow: TextOverflow.ellipsis,
                                                  ),
                                                ))
                                            .toList(),
                                        onChanged: (val) {
                                          setState(() {
                                            draft.product = val;
                                            if (val != null) {
                                              final p = _txType == 'IN'
                                                  ? (val.costPrice > 0 ? val.costPrice : val.price)
                                                  : val.price;
                                              draft.priceCtrl.text = p.toStringAsFixed(0);
                                            }
                                          });
                                        },
                                      ),
                                    ),
                                    const SizedBox(width: 8),
                                    GlassCircleButton(
                                      size: 40,
                                      isDark: true,
                                      icon: Icons.qr_code_scanner_rounded,
                                      iconColor: AppTheme.solarGold,
                                      tooltip: 'Quét mã vạch',
                                      onTap: () => _scanBarcodeForItem(idx),
                                    ),
                                  ],
                                ),
                                const SizedBox(height: 10),
                                Row(
                                  children: [
                                    Expanded(
                                      flex: 2,
                                      child: TextFormField(
                                        controller: draft.unitCtrl,
                                        decoration: const InputDecoration(
                                          labelText: 'ĐVT',
                                          isDense: true,
                                        ),
                                      ),
                                    ),
                                    const SizedBox(width: 8),
                                    Expanded(
                                      flex: 2,
                                      child: TextFormField(
                                        controller: draft.qtyCtrl,
                                        keyboardType: const TextInputType.numberWithOptions(signed: true),
                                        onChanged: (_) => setState(() {}),
                                        decoration: const InputDecoration(
                                          labelText: 'SL *',
                                          isDense: true,
                                        ),
                                      ),
                                    ),
                                    const SizedBox(width: 8),
                                    Expanded(
                                      flex: 3,
                                      child: TextFormField(
                                        controller: draft.priceCtrl,
                                        keyboardType: TextInputType.number,
                                        onChanged: (_) => setState(() {}),
                                        decoration: const InputDecoration(
                                          labelText: 'Đơn giá',
                                          isDense: true,
                                        ),
                                      ),
                                    ),
                                  ],
                                ),
                                const SizedBox(height: 8),
                                Row(
                                  children: [
                                    Expanded(
                                      child: TextFormField(
                                        controller: draft.noteCtrl,
                                        decoration: const InputDecoration(
                                          labelText: 'Ghi chú dòng',
                                          isDense: true,
                                        ),
                                      ),
                                    ),
                                    const SizedBox(width: 10),
                                    Column(
                                      crossAxisAlignment: CrossAxisAlignment.end,
                                      children: [
                                        const Text(
                                          'Thành tiền',
                                          style: TextStyle(fontSize: 10.5, color: AppTheme.textSecondary),
                                        ),
                                        Text(
                                          '${_currencyFmt.format(draft.lineTotal)} đ',
                                          style: const TextStyle(
                                            fontWeight: FontWeight.w800,
                                            fontSize: 13.5,
                                            color: AppTheme.obsidian,
                                          ),
                                        ),
                                      ],
                                    ),
                                  ],
                                ),
                              ],
                            ),
                          );
                        }),
                      ),
                    ),
                    const Divider(),
                    Row(
                      mainAxisAlignment: MainAxisAlignment.spaceBetween,
                      children: [
                        Text(
                          'TỔNG SL: $_totalQuantity',
                          style: const TextStyle(fontWeight: FontWeight.w800, fontSize: 14),
                        ),
                        Text(
                          'TỔNG TIỀN: ${_currencyFmt.format(_totalAmount)} đ',
                          style: const TextStyle(
                            fontWeight: FontWeight.w900,
                            fontSize: 16,
                            color: Color(0xFFD92D20),
                          ),
                        ),
                      ],
                    ),
                  ],
                ),
              ),
              const SizedBox(height: 12),

              // 4. THÔNG TIN KÝ NHẬN 5 VAI TRÒ & GHI CHÚ
              GlassCard(
                padding: const EdgeInsets.all(16),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    const Text(
                      'Nhân sự ký nhận (In trên phiếu)',
                      style: TextStyle(fontSize: 15, fontWeight: FontWeight.w800),
                    ),
                    const SizedBox(height: 12),
                    Row(
                      children: [
                        Expanded(
                          child: TextFormField(
                            controller: _delivererCtrl,
                            decoration: const InputDecoration(labelText: 'Người giao', isDense: true),
                          ),
                        ),
                        const SizedBox(width: 10),
                        Expanded(
                          child: TextFormField(
                            controller: _keeperCtrl,
                            decoration: const InputDecoration(labelText: 'Thủ kho', isDense: true),
                          ),
                        ),
                      ],
                    ),
                    const SizedBox(height: 10),
                    Row(
                      children: [
                        Expanded(
                          child: TextFormField(
                            controller: _receiverCtrl,
                            decoration: const InputDecoration(labelText: 'Người nhận', isDense: true),
                          ),
                        ),
                        const SizedBox(width: 10),
                        Expanded(
                          child: TextFormField(
                            controller: _accountantCtrl,
                            decoration: const InputDecoration(labelText: 'Kế toán', isDense: true),
                          ),
                        ),
                      ],
                    ),
                    const SizedBox(height: 10),
                    TextFormField(
                      controller: _managerCtrl,
                      decoration: const InputDecoration(labelText: 'Quản lý kho / Giám đốc', isDense: true),
                    ),
                    const SizedBox(height: 12),
                    TextFormField(
                      controller: _noteCtrl,
                      maxLines: 2,
                      decoration: const InputDecoration(
                        labelText: 'Ghi chú / Lý do chứng từ',
                        prefixIcon: Icon(Icons.notes_rounded),
                      ),
                    ),
                  ],
                ),
              ),
              const SizedBox(height: 20),

              ElevatedButton.icon(
                onPressed: _isSubmitting ? null : _submit,
                style: ElevatedButton.styleFrom(
                  padding: const EdgeInsets.symmetric(vertical: 15),
                ),
                icon: _isSubmitting
                    ? const SizedBox(
                        width: 18,
                        height: 18,
                        child: CircularProgressIndicator(strokeWidth: 2),
                      )
                    : const Icon(Icons.check_circle_rounded, color: AppTheme.solarGold),
                label: Text(
                  _isSubmitting ? 'Đang lưu phiếu...' : 'Lưu $typeLabel & Xem Bản In',
                  style: const TextStyle(fontSize: 15, fontWeight: FontWeight.w700),
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }
}
