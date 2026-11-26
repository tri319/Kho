import 'dart:ui';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:intl/intl.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/barcode_scanner_screen.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../../../data/models/customer_model.dart';
import '../../../data/models/order_model.dart';
import '../../../data/models/product_model.dart';
import '../../auth/providers/auth_provider.dart';
import '../../customers/providers/customer_provider.dart';
import '../../products/providers/product_provider.dart';
import '../providers/order_provider.dart';
import 'order_detail_screen.dart';

class CreateOrderScreen extends ConsumerStatefulWidget {
  const CreateOrderScreen({super.key});

  @override
  ConsumerState<CreateOrderScreen> createState() => _CreateOrderScreenState();
}

class _CreateOrderScreenState extends ConsumerState<CreateOrderScreen> {
  final _formKey = GlobalKey<FormState>();
  CustomerModel? _selectedCustomer;
  final Map<ProductModel, int> _cart = {};

  String _selectedStatus = 'COMPLETED';
  bool _payInFull = true;
  final TextEditingController _paidAmountController = TextEditingController();
  final TextEditingController _addressController = TextEditingController();
  final _currencyFormat = NumberFormat('#,###', 'vi_VN');

  @override
  void dispose() {
    _paidAmountController.dispose();
    _addressController.dispose();
    super.dispose();
  }

  double get _totalAmount {
    double total = 0;
    _cart.forEach((product, qty) {
      total += product.price * qty;
    });
    return total;
  }

  void _showAddProductModal() {
    showModalBottomSheet(
      context: context,
      isScrollControlled: true,
      backgroundColor: Colors.transparent,
      builder: (ctx) {
        return DraggableScrollableSheet(
          expand: false,
          initialChildSize: 0.65,
          maxChildSize: 0.9,
          builder: (_, controller) {
            final asyncProducts = ref.watch(productListProvider);

            return ClipRRect(
              borderRadius: const BorderRadius.vertical(top: Radius.circular(28)),
              child: BackdropFilter(
                filter: ImageFilter.blur(sigmaX: 20, sigmaY: 20),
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
                    border: Border.all(color: Colors.white, width: 1.2),
                  ),
                  child: asyncProducts.when(
                    loading: () => const Center(child: CircularProgressIndicator()),
                    error: (_, _) => Padding(
                      padding: const EdgeInsets.all(24.0),
                      child: Center(
                        child: Column(
                          mainAxisSize: MainAxisSize.min,
                          children: [
                            const Icon(Icons.wifi_off_rounded, color: AppTheme.error, size: 36),
                            const SizedBox(height: 8),
                            const Text(
                              'Lỗi kết nối máy chủ khi tải sản phẩm',
                              textAlign: TextAlign.center,
                              style: TextStyle(color: AppTheme.error),
                            ),
                            const SizedBox(height: 8),
                            ElevatedButton(
                              onPressed: () => ref.invalidate(productListProvider),
                              child: const Text('Thử lại'),
                            ),
                          ],
                        ),
                      ),
                    ),
                    data: (products) {
                      final availableProducts =
                          products.where((p) => p.stockQuantity > 0).toList();
                      if (availableProducts.isEmpty) {
                        return const Center(child: Text('Không có sản phẩm nào còn hàng.'));
                      }

                      return Column(
                        children: [
                          const SizedBox(height: 12),
                          Container(
                            width: 40,
                            height: 4,
                            decoration: BoxDecoration(
                              color: AppTheme.textTertiary.withValues(alpha: 0.5),
                              borderRadius: BorderRadius.circular(999),
                            ),
                          ),
                          const Padding(
                            padding: EdgeInsets.all(16.0),
                            child: Text(
                              'Chọn sản phẩm thêm vào đơn',
                              style: TextStyle(
                                fontSize: 17,
                                fontWeight: FontWeight.w800,
                                color: AppTheme.textPrimary,
                              ),
                            ),
                          ),
                          Expanded(
                            child: ListView.separated(
                              controller: controller,
                              padding: const EdgeInsets.fromLTRB(14, 0, 14, 24),
                              itemCount: availableProducts.length,
                              separatorBuilder: (_, _) => const SizedBox(height: 8),
                              itemBuilder: (context, index) {
                                final p = availableProducts[index];
                                return GlassCard(
                                  variant: GlassCardVariant.milky,
                                  borderRadius: 16,
                                  padding: const EdgeInsets.symmetric(
                                    horizontal: 12,
                                    vertical: 10,
                                  ),
                                  onTap: () {
                                    setState(() {
                                      if (_cart.containsKey(p)) {
                                        if (_cart[p]! < p.stockQuantity) {
                                          _cart[p] = _cart[p]! + 1;
                                        } else {
                                          ScaffoldMessenger.of(context).showSnackBar(
                                            const SnackBar(content: Text('Không đủ tồn kho')),
                                          );
                                        }
                                      } else {
                                        _cart[p] = 1;
                                      }
                                    });
                                    Navigator.pop(ctx);
                                  },
                                  child: Row(
                                    children: [
                                      Container(
                                        width: 40,
                                        height: 40,
                                        decoration: const BoxDecoration(
                                          color: AppTheme.obsidian,
                                          shape: BoxShape.circle,
                                        ),
                                        child: Center(
                                          child: Text(
                                            p.name.isNotEmpty
                                                ? p.name.substring(0, 1).toUpperCase()
                                                : 'P',
                                            style: const TextStyle(
                                              color: AppTheme.solarGold,
                                              fontWeight: FontWeight.w800,
                                            ),
                                          ),
                                        ),
                                      ),
                                      const SizedBox(width: 12),
                                      Expanded(
                                        child: Column(
                                          crossAxisAlignment: CrossAxisAlignment.start,
                                          children: [
                                            Text(
                                              p.name,
                                              style: const TextStyle(
                                                fontWeight: FontWeight.w700,
                                                fontSize: 14,
                                                color: AppTheme.textPrimary,
                                              ),
                                              maxLines: 1,
                                              overflow: TextOverflow.ellipsis,
                                            ),
                                            Text(
                                              '${_currencyFormat.format(p.price)}đ • Tồn: ${p.stockQuantity}',
                                              style: const TextStyle(
                                                fontSize: 12,
                                                color: AppTheme.textSecondary,
                                              ),
                                            ),
                                          ],
                                        ),
                                      ),
                                      Container(
                                        width: 32,
                                        height: 32,
                                        decoration: const BoxDecoration(
                                          color: AppTheme.solarGold,
                                          shape: BoxShape.circle,
                                        ),
                                        child: const Icon(
                                          Icons.add_rounded,
                                          color: AppTheme.obsidian,
                                          size: 18,
                                        ),
                                      ),
                                    ],
                                  ),
                                );
                              },
                            ),
                          ),
                        ],
                      );
                    },
                  ),
                ),
              ),
            );
          },
        );
      },
    );
  }

  Future<void> _scanBarcodeAndAddToCart() async {
    final scannedCode = await Navigator.push<String>(
      context,
      MaterialPageRoute(
        builder: (_) => const BarcodeScannerScreen(
          title: 'Quét mã vạch thêm vào đơn',
        ),
      ),
    );

    if (scannedCode == null || scannedCode.isEmpty || !mounted) return;

    final products = ref.read(productListProvider).value ?? [];
    final matched = products
        .where(
          (p) =>
              p.sku.toLowerCase() == scannedCode.toLowerCase() ||
              p.id.toString() == scannedCode,
        )
        .toList();

    if (matched.isNotEmpty) {
      final product = matched.first;
      final currentQty = _cart[product] ?? 0;
      if (currentQty < product.stockQuantity) {
        setState(() {
          _cart[product] = currentQty + 1;
        });
        ScaffoldMessenger.of(context).showSnackBar(
          SnackBar(
            content: Text('Đã thêm 1 "${product.name}" (SKU: ${product.sku}) vào đơn'),
            duration: const Duration(seconds: 2),
          ),
        );
      } else {
        ScaffoldMessenger.of(context).showSnackBar(
          SnackBar(
            content: Text(
              'Sản phẩm "${product.name}" đã đạt mức tồn kho tối đa (${product.stockQuantity})',
            ),
          ),
        );
      }
    } else {
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(
          content: Text('Không tìm thấy sản phẩm có mã "$scannedCode"'),
        ),
      );
    }
  }

  void _submitOrder() async {
    if (_selectedCustomer == null) {
      ScaffoldMessenger.of(context)
          .showSnackBar(const SnackBar(content: Text('Vui lòng chọn khách hàng')));
      return;
    }

    if (_cart.isEmpty) {
      ScaffoldMessenger.of(context)
          .showSnackBar(const SnackBar(content: Text('Giỏ hàng trống')));
      return;
    }

    if (_formKey.currentState!.validate()) {
      final paidVal = _payInFull
          ? _totalAmount
          : (double.tryParse(_paidAmountController.text.trim()) ?? 0.0)
              .clamp(0.0, _totalAmount);
      final staffName = (ref.read(authProvider).user?['name'] ?? 'Nhân viên kho').toString();

      final order = OrderModel(
        customerId: _selectedCustomer!.id!,
        orderDate: DateTime.now().toUtc().toIso8601String(),
        status: _selectedStatus,
        totalAmount: _totalAmount,
        paidAmount: paidVal,
        createdByName: staffName,
        shippingAddress:
            _addressController.text.trim().isEmpty ? null : _addressController.text.trim(),
      );

      final List<OrderItemModel> orderItems = [];
      _cart.forEach((product, qty) {
        orderItems.add(
          OrderItemModel(
            orderId: 0,
            productId: product.id!,
            quantity: qty,
            price: product.price,
            costPrice: product.costPrice,
          ),
        );
      });

      try {
        final newOrderId =
            await ref.read(orderListProvider.notifier).createOrder(order, orderItems);
        if (mounted) {
          final completeOrder = order.copyWith(
            id: newOrderId,
            customerName: _selectedCustomer?.name,
            customerPhone: _selectedCustomer?.phone,
            items: orderItems.map((i) {
              final prod = _cart.keys.firstWhere((p) => p.id == i.productId);
              return OrderItemModel(
                orderId: newOrderId,
                productId: i.productId,
                productName: prod.name,
                productSku: prod.sku,
                quantity: i.quantity,
                price: i.price,
              );
            }).toList(),
          );

          showDialog(
            context: context,
            barrierDismissible: false,
            builder: (ctx) => AlertDialog(
              icon: Container(
                width: 56,
                height: 56,
                decoration: const BoxDecoration(
                  color: AppTheme.solarGold,
                  shape: BoxShape.circle,
                ),
                child: const Icon(Icons.check_rounded, color: AppTheme.obsidian, size: 32),
              ),
              title: const Text('Tạo đơn hàng thành công!'),
              content: Text(
                'Đơn hàng #$newOrderId đã được lưu vào hệ thống.\n\n'
                'Bạn có muốn In hóa đơn hoặc Chia sẻ ngay cho khách hàng không?',
              ),
              actions: [
                TextButton(
                  onPressed: () {
                    Navigator.pop(ctx);
                    Navigator.pop(context);
                  },
                  child: const Text('Đóng'),
                ),
                ElevatedButton.icon(
                  onPressed: () {
                    Navigator.pop(ctx);
                    Navigator.pushReplacement(
                      context,
                      MaterialPageRoute(
                        builder: (_) => OrderDetailScreen(order: completeOrder),
                      ),
                    );
                  },
                  icon: const Icon(Icons.print_rounded, color: AppTheme.solarGold, size: 18),
                  label: const Text('In / Xem Hóa Đơn'),
                ),
              ],
            ),
          );
        }
      } catch (e) {
        if (mounted) {
          ScaffoldMessenger.of(context).showSnackBar(SnackBar(content: Text('Có lỗi: $e')));
        }
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    final asyncCustomers = ref.watch(customerListProvider);

    return GlassSubPageScaffold(
      title: 'Tạo đơn bán hàng',
      subtitle: 'Xuất kho & hạch toán doanh thu / công nợ',
      bottomBar: SafeArea(
        top: false,
        child: Padding(
          padding: const EdgeInsets.fromLTRB(14, 6, 14, 12),
          child: GlassCard(
            variant: GlassCardVariant.obsidian,
            borderRadius: 24,
            padding: const EdgeInsets.symmetric(horizontal: 18, vertical: 14),
            child: Row(
              children: [
                Expanded(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    mainAxisSize: MainAxisSize.min,
                    children: [
                      const Text(
                        'Tổng thanh toán',
                        style: TextStyle(fontSize: 11.5, color: AppTheme.textOnDarkMuted),
                      ),
                      const SizedBox(height: 2),
                      FittedBox(
                        fit: BoxFit.scaleDown,
                        alignment: Alignment.centerLeft,
                        child: Text(
                          '${_currencyFormat.format(_totalAmount)} đ',
                          style: const TextStyle(
                            fontSize: 22,
                            fontWeight: FontWeight.w800,
                            color: AppTheme.solarGold,
                          ),
                        ),
                      ),
                    ],
                  ),
                ),
                const SizedBox(width: 12),
                ElevatedButton.icon(
                  style: ElevatedButton.styleFrom(
                    backgroundColor: AppTheme.solarGold,
                    foregroundColor: AppTheme.obsidian,
                    padding: const EdgeInsets.symmetric(horizontal: 22, vertical: 14),
                  ),
                  onPressed: _submitOrder,
                  icon: const Icon(Icons.check_circle_rounded, size: 18),
                  label: const Text(
                    'Tạo đơn',
                    style: TextStyle(fontWeight: FontWeight.w800, fontSize: 15),
                  ),
                ),
              ],
            ),
          ),
        ),
      ),
      body: Form(
        key: _formKey,
        child: SingleChildScrollView(
          padding: const EdgeInsets.fromLTRB(14, 6, 14, 16),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              // 1. CUSTOMER & PAYMENT SETTINGS CARD
              GlassCard(
                padding: const EdgeInsets.all(16),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.stretch,
                  children: [
                    asyncCustomers.when(
                      loading: () => const LinearProgressIndicator(),
                      error: (_, _) => Row(
                        children: [
                          const Icon(Icons.wifi_off_rounded, color: AppTheme.error, size: 18),
                          const SizedBox(width: 6),
                          const Expanded(
                            child: Text(
                              'Không thể tải khách hàng (lỗi kết nối máy chủ)',
                              style: TextStyle(color: AppTheme.error, fontSize: 13),
                            ),
                          ),
                          TextButton(
                            onPressed: () => ref.invalidate(customerListProvider),
                            child: const Text('Thử lại'),
                          ),
                        ],
                      ),
                      data: (customers) {
                        return DropdownButtonFormField<CustomerModel>(
                          key: ValueKey(_selectedCustomer?.id),
                          isExpanded: true,
                          decoration: const InputDecoration(
                            labelText: 'Chọn khách hàng *',
                            prefixIcon: Icon(Icons.person_outline_rounded),
                          ),
                          initialValue: _selectedCustomer,
                          items: customers.map((c) {
                            return DropdownMenuItem(
                              value: c,
                              child: Text(
                                '${c.name} - ${c.phone}',
                                overflow: TextOverflow.ellipsis,
                                maxLines: 1,
                              ),
                            );
                          }).toList(),
                          onChanged: (val) {
                            setState(() {
                              _selectedCustomer = val;
                              if (val?.address != null) {
                                _addressController.text = val!.address!;
                              }
                            });
                          },
                        );
                      },
                    ),
                    const SizedBox(height: 12),
                    TextFormField(
                      controller: _addressController,
                      maxLines: 2,
                      decoration: const InputDecoration(
                        labelText: 'Địa chỉ giao hàng',
                        prefixIcon: Icon(Icons.local_shipping_outlined),
                      ),
                    ),
                    const SizedBox(height: 12),
                    DropdownButtonFormField<String>(
                      key: ValueKey(_selectedStatus),
                      isExpanded: true,
                      decoration: const InputDecoration(
                        labelText: 'Trạng thái đơn',
                        prefixIcon: Icon(Icons.flag_outlined),
                      ),
                      initialValue: _selectedStatus,
                      items: const [
                        DropdownMenuItem(
                          value: 'PENDING',
                          child: Text('Chờ xử lý (PENDING)'),
                        ),
                        DropdownMenuItem(
                          value: 'COMPLETED',
                          child: Text('Hoàn thành (COMPLETED)'),
                        ),
                      ],
                      onChanged: (val) {
                        if (val != null) setState(() => _selectedStatus = val);
                      },
                    ),
                    const SizedBox(height: 12),
                    GlassCard(
                      variant: GlassCardVariant.milky,
                      borderRadius: 16,
                      padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 6),
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          SwitchListTile(
                            contentPadding: EdgeInsets.zero,
                            title: const Text(
                              'Khách thanh toán đủ 100%',
                              style: TextStyle(
                                fontWeight: FontWeight.w700,
                                fontSize: 13.5,
                                color: AppTheme.textPrimary,
                              ),
                            ),
                            subtitle: Text(
                              _payInFull
                                  ? 'Không phát sinh công nợ'
                                  : 'Cho phép trả trước một phần hoặc ghi nợ',
                              style: const TextStyle(fontSize: 11.5, color: AppTheme.textSecondary),
                            ),
                            value: _payInFull,
                            activeThumbColor: AppTheme.solarGold,
                            activeTrackColor: AppTheme.obsidian,
                            onChanged: (val) {
                              setState(() {
                                _payInFull = val;
                                if (!val && _paidAmountController.text.isEmpty) {
                                  _paidAmountController.text = '0';
                                }
                              });
                            },
                          ),
                          if (!_payInFull) ...[
                            const SizedBox(height: 6),
                            TextFormField(
                              controller: _paidAmountController,
                              keyboardType: TextInputType.number,
                              decoration: const InputDecoration(
                                labelText: 'Số tiền khách trả trước (đ)',
                                prefixIcon: Icon(Icons.payments_outlined),
                              ),
                              onChanged: (_) => setState(() {}),
                            ),
                            const SizedBox(height: 8),
                            Builder(
                              builder: (context) {
                                final paid =
                                    (double.tryParse(_paidAmountController.text.trim()) ?? 0.0)
                                        .clamp(0.0, _totalAmount);
                                final debt = (_totalAmount - paid).clamp(0.0, double.infinity);
                                return Padding(
                                  padding: const EdgeInsets.only(bottom: 6),
                                  child: Text(
                                    'Ghi nhận công nợ khách hàng: ${_currencyFormat.format(debt)}đ',
                                    style: const TextStyle(
                                      color: AppTheme.error,
                                      fontWeight: FontWeight.w700,
                                      fontSize: 12.5,
                                    ),
                                  ),
                                );
                              },
                            ),
                          ],
                        ],
                      ),
                    ),
                  ],
                ),
              ),

              const SizedBox(height: 16),

              // 2. CART HEADER & QUICK ADD BUTTONS
              Row(
                children: [
                  const Expanded(
                    child: Text(
                      'Giỏ hàng xuất kho',
                      style: TextStyle(
                        fontSize: 16.5,
                        fontWeight: FontWeight.w700,
                        color: AppTheme.textPrimary,
                      ),
                      overflow: TextOverflow.ellipsis,
                    ),
                  ),
                  GlassCircleButton(
                    size: 38,
                    isDark: true,
                    icon: Icons.qr_code_scanner_rounded,
                    iconColor: AppTheme.solarGold,
                    tooltip: 'Quét mã vạch thêm nhanh',
                    onTap: _scanBarcodeAndAddToCart,
                  ),
                  const SizedBox(width: 8),
                  GlassGoldActionButton(
                    label: 'Thêm món',
                    icon: Icons.add_rounded,
                    compact: true,
                    onTap: _showAddProductModal,
                  ),
                ],
              ),
              const SizedBox(height: 10),

              if (_cart.isEmpty)
                GlassCard(
                  padding: const EdgeInsets.all(28),
                  child: const Center(
                    child: Column(
                      children: [
                        Icon(
                          Icons.shopping_bag_outlined,
                          size: 38,
                          color: AppTheme.textTertiary,
                        ),
                        SizedBox(height: 8),
                        Text(
                          'Giỏ hàng trống. Hãy quét mã hoặc chọn Thêm món.',
                          textAlign: TextAlign.center,
                          style: TextStyle(color: AppTheme.textSecondary, fontSize: 13),
                        ),
                      ],
                    ),
                  ),
                )
              else
                ..._cart.entries.map((entry) {
                  final product = entry.key;
                  final qty = entry.value;
                  return Padding(
                    padding: const EdgeInsets.only(bottom: 8),
                    child: GlassCard(
                      padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 12),
                      child: Row(
                        children: [
                          Expanded(
                            child: Column(
                              crossAxisAlignment: CrossAxisAlignment.start,
                              children: [
                                Text(
                                  product.name,
                                  style: const TextStyle(
                                    fontWeight: FontWeight.w700,
                                    fontSize: 14,
                                    color: AppTheme.textPrimary,
                                  ),
                                  maxLines: 1,
                                  overflow: TextOverflow.ellipsis,
                                ),
                                const SizedBox(height: 2),
                                Text(
                                  '${_currencyFormat.format(product.price)}đ × $qty = ${_currencyFormat.format(product.price * qty)}đ',
                                  style: const TextStyle(
                                    fontSize: 12,
                                    color: AppTheme.textSecondary,
                                  ),
                                ),
                              ],
                            ),
                          ),
                          const SizedBox(width: 8),
                          Container(
                            padding: const EdgeInsets.all(4),
                            decoration: BoxDecoration(
                              color: Colors.white.withValues(alpha: 0.8),
                              borderRadius: BorderRadius.circular(999),
                            ),
                            child: Row(
                              mainAxisSize: MainAxisSize.min,
                              children: [
                                GestureDetector(
                                  onTap: () {
                                    setState(() {
                                      if (qty > 1) {
                                        _cart[product] = qty - 1;
                                      } else {
                                        _cart.remove(product);
                                      }
                                    });
                                  },
                                  child: Container(
                                    width: 28,
                                    height: 28,
                                    decoration: const BoxDecoration(
                                      color: AppTheme.surfaceVariant,
                                      shape: BoxShape.circle,
                                    ),
                                    child: const Icon(Icons.remove_rounded, size: 16),
                                  ),
                                ),
                                Padding(
                                  padding: const EdgeInsets.symmetric(horizontal: 10),
                                  child: Text(
                                    '$qty',
                                    style: const TextStyle(
                                      fontSize: 14.5,
                                      fontWeight: FontWeight.w800,
                                      color: AppTheme.textPrimary,
                                    ),
                                  ),
                                ),
                                GestureDetector(
                                  onTap: () {
                                    setState(() {
                                      if (qty < product.stockQuantity) {
                                        _cart[product] = qty + 1;
                                      } else {
                                        ScaffoldMessenger.of(context).showSnackBar(
                                          const SnackBar(content: Text('Vượt quá tồn kho')),
                                        );
                                      }
                                    });
                                  },
                                  child: Container(
                                    width: 28,
                                    height: 28,
                                    decoration: const BoxDecoration(
                                      color: AppTheme.obsidian,
                                      shape: BoxShape.circle,
                                    ),
                                    child: const Icon(
                                      Icons.add_rounded,
                                      size: 16,
                                      color: AppTheme.solarGold,
                                    ),
                                  ),
                                ),
                              ],
                            ),
                          ),
                        ],
                      ),
                    ),
                  );
                }),
            ],
          ),
        ),
      ),
    );
  }
}
