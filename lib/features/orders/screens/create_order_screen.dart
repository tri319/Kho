import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:intl/intl.dart';
import '../../../core/providers/repository_providers.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/barcode_scanner_screen.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../../../data/models/copilot_model.dart';
import '../../../data/models/customer_model.dart';
import '../../../data/models/order_model.dart';
import '../../../data/models/product_model.dart';
import '../../../data/repositories/chat_repository.dart';
import '../../auth/providers/auth_provider.dart';
import '../../customers/providers/customer_provider.dart';
import '../../products/providers/product_provider.dart';
import '../providers/order_provider.dart';
import '../widgets/checkout_summary_bar.dart';
import '../widgets/customer_selector_sheet.dart';
import '../widgets/order_cart_item_tile.dart';
import '../widgets/product_picker_sheet.dart';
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
  ChatRepository get _chatRepository => ref.read(chatRepositoryProvider);
  List<OrderUpsellItemModel> _upsellItems = [];
  bool _loadingUpsell = false;

  @override
  void dispose() {
    _paidAmountController.dispose();
    _addressController.dispose();
    super.dispose();
  }

  Future<void> _refreshUpsell() async {
    if (_selectedCustomer == null && _cart.isEmpty) {
      if (mounted) setState(() => _upsellItems = []);
      return;
    }
    setState(() => _loadingUpsell = true);
    try {
      final cartIds = _cart.keys.map((p) => p.id).whereType<int>().toList();
      final res = await _chatRepository.suggestOrderUpsell(
        customerId: _selectedCustomer?.id,
        cartProductIds: cartIds,
      );
      if (mounted) {
        setState(() => _upsellItems = res.suggestions);
      }
    } catch (_) {
      // keep silent in cart UI
    } finally {
      if (mounted) setState(() => _loadingUpsell = false);
    }
  }

  void _addUpsellProduct(OrderUpsellItemModel item) {
    final products = ref.read(productListProvider).value ?? [];
    final prod = products.where((p) => p.id == item.productId).firstOrNull;
    if (prod == null) return;
    setState(() {
      final cur = _cart[prod] ?? 0;
      if (cur < prod.stockQuantity) {
        _cart[prod] = cur + 1;
      }
    });
    _refreshUpsell();
  }

  double get _totalAmount {
    double total = 0;
    _cart.forEach((product, qty) {
      total += product.price * qty;
    });
    return total;
  }

  void _showAddProductModal() {
    showProductPickerSheet(
      context: context,
      currencyFormat: _currencyFormat,
      onProductSelected: (p) {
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
        _refreshUpsell();
      },
    );
  }

  Future<void> _scanBarcodeAndAddToCart() async {
    final scannedCode = await Navigator.push<String>(
      context,
      MaterialPageRoute(
        builder: (_) => const BarcodeScannerScreen(title: 'Quét mã vạch thêm vào đơn'),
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
        setState(() => _cart[product] = currentQty + 1);
        ScaffoldMessenger.of(context).showSnackBar(
          SnackBar(
            content: Text('Đã thêm 1 "${product.name}" (SKU: ${product.sku}) vào đơn'),
            duration: const Duration(seconds: 2),
          ),
        );
      } else {
        ScaffoldMessenger.of(context).showSnackBar(
          SnackBar(
            content: Text('Sản phẩm "${product.name}" đã đạt mức tồn kho tối đa (${product.stockQuantity})'),
          ),
        );
      }
    } else {
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(content: Text('Không tìm thấy sản phẩm có mã "$scannedCode"')),
      );
    }
  }

  Future<void> _submitOrder() async {
    if (_selectedCustomer == null) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(content: Text('Vui lòng chọn khách hàng')),
      );
      return;
    }

    if (_cart.isEmpty) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(content: Text('Giỏ hàng trống')),
      );
      return;
    }

    if (_formKey.currentState!.validate()) {
      final paidVal = _payInFull
          ? _totalAmount
          : (double.tryParse(_paidAmountController.text.trim()) ?? 0.0).clamp(0.0, _totalAmount);
      final staffName = (ref.read(authProvider).user?['name'] ?? 'Nhân viên kho').toString();

      final order = OrderModel(
        customerId: _selectedCustomer!.id!,
        orderDate: DateTime.now().toUtc().toIso8601String(),
        status: _selectedStatus,
        totalAmount: _totalAmount,
        paidAmount: paidVal,
        createdByName: staffName,
        shippingAddress: _addressController.text.trim().isEmpty ? null : _addressController.text.trim(),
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
        final newOrderId = await ref.read(orderListProvider.notifier).createOrder(order, orderItems);
        if (!mounted) return;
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
              decoration: const BoxDecoration(color: AppTheme.solarGold, shape: BoxShape.circle),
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
                    MaterialPageRoute(builder: (_) => OrderDetailScreen(order: completeOrder)),
                  );
                },
                icon: const Icon(Icons.print_rounded, color: AppTheme.solarGold, size: 18),
                label: const Text('In / Xem Hóa Đơn'),
              ),
            ],
          ),
        );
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
      bottomBar: CheckoutSummaryBar(
        totalAmount: _totalAmount,
        currencyFormat: _currencyFormat,
        onSubmit: _submitOrder,
      ),
      body: Form(
        key: _formKey,
        child: SingleChildScrollView(
          padding: const EdgeInsets.fromLTRB(14, 6, 14, 16),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              CustomerSelectorCard(
                asyncCustomers: asyncCustomers,
                selectedCustomer: _selectedCustomer,
                addressController: _addressController,
                paidAmountController: _paidAmountController,
                selectedStatus: _selectedStatus,
                payInFull: _payInFull,
                totalAmount: _totalAmount,
                currencyFormat: _currencyFormat,
                onRetryCustomers: () => ref.invalidate(customerListProvider),
                onCustomerChanged: (val) {
                  setState(() {
                    _selectedCustomer = val;
                    if (val?.address != null) {
                      _addressController.text = val!.address!;
                    }
                  });
                  _refreshUpsell();
                },
                onStatusChanged: (val) => setState(() => _selectedStatus = val),
                onPayInFullChanged: (val) {
                  setState(() {
                    _payInFull = val;
                    if (!val && _paidAmountController.text.isEmpty) {
                      _paidAmountController.text = '0';
                    }
                  });
                },
                onPaidAmountChanged: () => setState(() {}),
              ),
              const SizedBox(height: 16),
              Row(
                children: [
                  const Expanded(
                    child: Text(
                      'Giỏ hàng xuất kho',
                      style: TextStyle(fontSize: 16.5, fontWeight: FontWeight.w700, color: AppTheme.textPrimary),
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
                        Icon(Icons.shopping_bag_outlined, size: 38, color: AppTheme.textTertiary),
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
                  return OrderCartItemTile(
                    product: product,
                    quantity: qty,
                    currencyFormat: _currencyFormat,
                    onDecrement: () {
                      setState(() {
                        if (qty > 1) {
                          _cart[product] = qty - 1;
                        } else {
                          _cart.remove(product);
                        }
                      });
                    },
                    onIncrement: () {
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
                  );
                }),
              const SizedBox(height: 14),
              GlassCard(
                padding: const EdgeInsets.all(12),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Row(
                      mainAxisAlignment: MainAxisAlignment.spaceBetween,
                      children: [
                        const Text(
                          '✨ AI Gợi ý bán kèm',
                          style: TextStyle(
                            fontSize: 13.5,
                            fontWeight: FontWeight.w800,
                            color: AppTheme.obsidian,
                          ),
                        ),
                        IconButton(
                          tooltip: 'Làm mới gợi ý',
                          onPressed: _loadingUpsell ? null : _refreshUpsell,
                          icon: _loadingUpsell
                              ? const SizedBox(
                                  width: 15,
                                  height: 15,
                                  child: CircularProgressIndicator(strokeWidth: 2),
                                )
                              : const Icon(Icons.refresh_rounded, size: 18),
                        ),
                      ],
                    ),
                    if (_upsellItems.isEmpty)
                      const Text(
                        'Chọn khách hàng hoặc thêm món vào giỏ để xem gợi ý bán kèm.',
                        style: TextStyle(fontSize: 12, color: AppTheme.textSecondary),
                      )
                    else
                      SizedBox(
                        height: 108,
                        child: ListView.separated(
                          scrollDirection: Axis.horizontal,
                          itemCount: _upsellItems.length,
                          separatorBuilder: (_, _) => const SizedBox(width: 8),
                          itemBuilder: (_, idx) {
                            final it = _upsellItems[idx];
                            return Container(
                              width: 210,
                              padding: const EdgeInsets.all(10),
                              decoration: BoxDecoration(
                                color: Colors.white.withValues(alpha: 0.9),
                                borderRadius: BorderRadius.circular(14),
                                border: Border.all(color: AppTheme.solarGoldSoft),
                              ),
                              child: Column(
                                crossAxisAlignment: CrossAxisAlignment.start,
                                mainAxisAlignment: MainAxisAlignment.spaceBetween,
                                children: [
                                  Text(
                                    it.productName,
                                    maxLines: 1,
                                    overflow: TextOverflow.ellipsis,
                                    style: const TextStyle(
                                      fontSize: 12.5,
                                      fontWeight: FontWeight.w700,
                                      color: AppTheme.obsidian,
                                    ),
                                  ),
                                  Text(
                                    it.shortPitch,
                                    maxLines: 1,
                                    overflow: TextOverflow.ellipsis,
                                    style: const TextStyle(
                                      fontSize: 11,
                                      color: AppTheme.textSecondary,
                                    ),
                                  ),
                                  Row(
                                    mainAxisAlignment: MainAxisAlignment.spaceBetween,
                                    children: [
                                      Text(
                                        '${_currencyFormat.format(it.price)} đ',
                                        style: const TextStyle(
                                          fontSize: 12,
                                          fontWeight: FontWeight.w800,
                                          color: AppTheme.solarGoldDeep,
                                        ),
                                      ),
                                      InkWell(
                                        onTap: () => _addUpsellProduct(it),
                                        child: Container(
                                          padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 4),
                                          decoration: BoxDecoration(
                                            color: AppTheme.obsidian,
                                            borderRadius: BorderRadius.circular(999),
                                          ),
                                          child: const Text(
                                            '+ Thêm',
                                            style: TextStyle(
                                              fontSize: 11,
                                              fontWeight: FontWeight.w700,
                                              color: AppTheme.solarGold,
                                            ),
                                          ),
                                        ),
                                      ),
                                    ],
                                  ),
                                ],
                              ),
                            );
                          },
                        ),
                      ),
                  ],
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }
}
