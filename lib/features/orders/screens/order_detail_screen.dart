import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:intl/intl.dart';
import 'package:printing/printing.dart';
import '../../../core/providers/repository_providers.dart';
import '../../../core/services/pdf_invoice_service.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../../../core/widgets/pdf_preview_screen.dart';
import '../../../data/models/order_model.dart';
import '../../auth/providers/auth_provider.dart';
import '../providers/order_provider.dart';
import '../widgets/order_action_bottom_bar.dart';
import '../widgets/order_customer_info_card.dart';
import '../widgets/order_items_section.dart';
import '../widgets/order_payment_summary_card.dart';
import '../widgets/order_status_banner.dart';
import '../widgets/proof_of_delivery_sheet.dart';

class OrderDetailScreen extends ConsumerStatefulWidget {
  final OrderModel order;

  const OrderDetailScreen({super.key, required this.order});

  @override
  ConsumerState<OrderDetailScreen> createState() => _OrderDetailScreenState();
}

class _OrderDetailScreenState extends ConsumerState<OrderDetailScreen> {
  late OrderModel _currentOrder;
  List<OrderPaymentModel> _payments = const [];
  List<OrderReturnModel> _returns = const [];
  bool _isLoading = false;
  bool _isLoadingPayments = false;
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
    setState(() {
      _isLoading = true;
      _isLoadingPayments = true;
    });
    try {
      final orderId = _currentOrder.id!;
      final repo = ref.read(orderRepositoryProvider);
      final results = await Future.wait<dynamic>([
        repo.getOrderById(orderId),
        repo.getOrderPayments(orderId).catchError((_) => <OrderPaymentModel>[]),
        repo.getOrderReturns(orderId).catchError((_) => <OrderReturnModel>[]),
      ]);
      if (mounted) {
        setState(() {
          _currentOrder = results[0] as OrderModel;
          _payments = results[1] as List<OrderPaymentModel>;
          _returns = results[2] as List<OrderReturnModel>;
          _isLoading = false;
          _isLoadingPayments = false;
        });
      }
    } catch (_) {
      if (mounted) {
        setState(() {
          _isLoading = false;
          _isLoadingPayments = false;
        });
      }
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
    if (_currentOrder.id == null || _currentOrder.status == 'CANCELLED') return;
    final remainingDebt = _currentOrder.debtAmount;
    final amountCtrl = TextEditingController(
      text: remainingDebt > 0 ? remainingDebt.toStringAsFixed(0) : '',
    );
    final refCtrl = TextEditingController();
    final noteCtrl = TextEditingController();
    String selectedMethod = 'Cash';
    bool isSubmitting = false;

    const methodOptions = [
      ('Cash', 'Tiền mặt'),
      ('BankTransfer', 'Chuyển khoản'),
      ('Card', 'Thẻ'),
      ('Other', 'Khác'),
    ];

    showModalBottomSheet(
      context: context,
      isScrollControlled: true,
      backgroundColor: Colors.transparent,
      builder: (ctx) => StatefulBuilder(
        builder: (ctx, setSheetState) {
          final bottomInset = MediaQuery.of(ctx).viewInsets.bottom;
          return Container(
            padding: EdgeInsets.fromLTRB(18, 16, 18, 18 + bottomInset),
            decoration: const BoxDecoration(
              color: Color(0xFFFBF9F5),
              borderRadius: BorderRadius.vertical(top: Radius.circular(24)),
            ),
            child: SingleChildScrollView(
              child: Column(
                mainAxisSize: MainAxisSize.min,
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  Row(
                    children: [
                      Container(
                        width: 36,
                        height: 36,
                        decoration: const BoxDecoration(color: AppTheme.obsidian, shape: BoxShape.circle),
                        child: const Icon(Icons.payments_rounded, color: AppTheme.solarGold, size: 19),
                      ),
                      const SizedBox(width: 10),
                      const Expanded(
                        child: Text(
                          'Thu thêm tiền đơn hàng',
                          style: TextStyle(fontSize: 17, fontWeight: FontWeight.w800),
                        ),
                      ),
                      IconButton(
                        icon: const Icon(Icons.close_rounded),
                        onPressed: isSubmitting ? null : () => Navigator.pop(ctx),
                      ),
                    ],
                  ),
                  const SizedBox(height: 8),
                  GlassCard(
                    padding: const EdgeInsets.all(12),
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text('Tổng đơn: ${_currencyFormat.format(_currentOrder.totalAmount)}đ'),
                        const SizedBox(height: 2),
                        Text(
                          'Đã thu: ${_currencyFormat.format(_currentOrder.paidAmount)}đ',
                          style: const TextStyle(color: AppTheme.success, fontWeight: FontWeight.w700),
                        ),
                        const SizedBox(height: 2),
                        Text(
                          'Còn nợ: ${_currencyFormat.format(remainingDebt)}đ',
                          style: const TextStyle(color: AppTheme.error, fontWeight: FontWeight.w800),
                        ),
                      ],
                    ),
                  ),
                  const SizedBox(height: 12),
                  TextField(
                    controller: amountCtrl,
                    keyboardType: TextInputType.number,
                    decoration: const InputDecoration(
                      labelText: 'Số tiền thu (đ) *',
                      prefixIcon: Icon(Icons.attach_money_rounded),
                    ),
                  ),
                  const SizedBox(height: 12),
                  const Text(
                    'Phương thức thanh toán',
                    style: TextStyle(fontSize: 12.5, fontWeight: FontWeight.w700, color: AppTheme.textSecondary),
                  ),
                  const SizedBox(height: 6),
                  Wrap(
                    spacing: 8,
                    runSpacing: 6,
                    children: methodOptions.map((opt) {
                      final selected = selectedMethod == opt.$1;
                      return ChoiceChip(
                        label: Text(opt.$2),
                        selected: selected,
                        onSelected: isSubmitting
                            ? null
                            : (_) => setSheetState(() => selectedMethod = opt.$1),
                      );
                    }).toList(),
                  ),
                  const SizedBox(height: 10),
                  TextField(
                    controller: refCtrl,
                    decoration: const InputDecoration(
                      labelText: 'Mã tham chiếu ngân hàng (Tùy chọn)',
                      prefixIcon: Icon(Icons.tag_rounded),
                    ),
                  ),
                  const SizedBox(height: 10),
                  TextField(
                    controller: noteCtrl,
                    decoration: const InputDecoration(
                      labelText: 'Ghi chú (Tùy chọn)',
                      prefixIcon: Icon(Icons.edit_note_rounded),
                    ),
                  ),
                  const SizedBox(height: 16),
                  ElevatedButton.icon(
                    onPressed: isSubmitting
                        ? null
                        : () async {
                            final addPaid = double.tryParse(amountCtrl.text.trim()) ?? 0;
                            if (addPaid == 0) {
                              ScaffoldMessenger.of(context).showSnackBar(
                                const SnackBar(content: Text('Vui lòng nhập số tiền khác 0.')),
                              );
                              return;
                            }
                            setSheetState(() => isSubmitting = true);
                            try {
                              await ref.read(orderListProvider.notifier).addOrderPayment(
                                    _currentOrder.id!,
                                    amount: addPaid,
                                    paymentMethod: selectedMethod,
                                    referenceCode: refCtrl.text.trim(),
                                    note: noteCtrl.text.trim(),
                                  );
                              if (ctx.mounted) Navigator.pop(ctx);
                              await _refreshOrder();
                              if (mounted) {
                                ScaffoldMessenger.of(context).showSnackBar(
                                  const SnackBar(content: Text('Đã ghi nhận phiếu thu tiền vào sổ cái!')),
                                );
                              }
                            } catch (e) {
                              setSheetState(() => isSubmitting = false);
                              if (mounted) {
                                ScaffoldMessenger.of(context).showSnackBar(
                                  SnackBar(content: Text('Lỗi: ${e.toString().replaceFirst("Exception: ", "")}')),
                                );
                              }
                            }
                          },
                    style: ElevatedButton.styleFrom(padding: const EdgeInsets.symmetric(vertical: 14)),
                    icon: isSubmitting
                        ? const SizedBox(
                            width: 17,
                            height: 17,
                            child: CircularProgressIndicator(strokeWidth: 2, color: AppTheme.solarGold),
                          )
                        : const Icon(Icons.check_circle_rounded, size: 18, color: AppTheme.solarGold),
                    label: Text(
                      isSubmitting ? 'Đang lưu...' : 'Xác nhận thu tiền',
                      style: const TextStyle(fontWeight: FontWeight.w800),
                    ),
                  ),
                ],
              ),
            ),
          );
        },
      ),
    ).whenComplete(() {
      amountCtrl.dispose();
      refCtrl.dispose();
      noteCtrl.dispose();
    });
  }

  void _confirmDeleteOrder() {
    if (!ref.read(authProvider).isAdmin) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(content: Text('Chỉ Quản trị viên (Admin) mới có quyền hủy đơn hàng.')),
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
          TextButton(onPressed: () => Navigator.pop(ctx), child: const Text('Đóng')),
          ElevatedButton(
            style: ElevatedButton.styleFrom(backgroundColor: AppTheme.error, foregroundColor: Colors.white),
            onPressed: () async {
              Navigator.pop(ctx);
              try {
                await ref.read(orderListProvider.notifier).deleteOrder(_currentOrder.id!);
                if (mounted) {
                  ScaffoldMessenger.of(context).showSnackBar(
                    SnackBar(content: Text('Đã hủy Đơn hàng #${_currentOrder.id} và hoàn trả kho!')),
                  );
                  Navigator.pop(context);
                }
              } catch (e) {
                if (mounted) {
                  ScaffoldMessenger.of(context).showSnackBar(SnackBar(content: Text('Lỗi: $e')));
                }
              }
            },
            child: const Text('Hủy đơn & Hoàn kho'),
          ),
        ],
      ),
    );
  }

  Future<void> _markAsProcessing() async {
    if (_currentOrder.id == null) return;
    setState(() => _isLoading = true);
    try {
      final updated = await ref.read(orderListProvider.notifier).updateOrderPayment(
            _currentOrder.id!,
            null,
            status: 'PROCESSING',
          );
      if (mounted) {
        setState(() {
          _currentOrder = updated;
          _isLoading = false;
        });
        ScaffoldMessenger.of(context).showSnackBar(
          const SnackBar(content: Text('Đã chuyển đơn sang trạng thái Đang chuẩn bị (PROCESSING)!')),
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

  Future<void> _markAsShipped() async {
    if (_currentOrder.id == null) return;
    setState(() => _isLoading = true);
    try {
      final updated = await ref.read(orderListProvider.notifier).updateOrderPayment(
            _currentOrder.id!,
            null,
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

  Future<void> _openPodSheet() async {
    final updated = await showProofOfDeliverySheet(
      context: context,
      ref: ref,
      order: _currentOrder,
      currencyFormat: _currencyFormat,
    );
    if (updated != null && mounted) {
      setState(() => _currentOrder = updated);
      await _refreshOrder();
      if (mounted) {
        ScaffoldMessenger.of(context).showSnackBar(
          const SnackBar(content: Text('Đã xác nhận hoàn tất giao hàng kèm tọa độ & ảnh!')),
        );
      }
    }
  }

  void _showCreateReturnSheet() {
    if (_currentOrder.id == null) return;
    final returnedQtyByProduct = <int, int>{};
    for (final ret in _returns) {
      for (final item in ret.items) {
        returnedQtyByProduct[item.productId] =
            (returnedQtyByProduct[item.productId] ?? 0) + item.quantity;
      }
    }

    final orderedQtyByProduct = <int, int>{};
    final metaByProduct = <int, OrderItemModel>{};
    for (final oi in _currentOrder.items) {
      orderedQtyByProduct[oi.productId] = (orderedQtyByProduct[oi.productId] ?? 0) + oi.quantity;
      metaByProduct.putIfAbsent(oi.productId, () => oi);
    }

    final qtyDraft = <int, int>{};
    final restockDraft = <int, bool>{};
    final maxReturnableByProduct = <int, int>{};
    for (final pid in orderedQtyByProduct.keys) {
      final rem = (orderedQtyByProduct[pid]! - (returnedQtyByProduct[pid] ?? 0)).clamp(0, 999999);
      maxReturnableByProduct[pid] = rem;
      qtyDraft[pid] = 0;
      restockDraft[pid] = true;
    }

    final reasonCtrl = TextEditingController();
    bool isSubmitting = false;

    showModalBottomSheet(
      context: context,
      isScrollControlled: true,
      backgroundColor: Colors.transparent,
      builder: (ctx) => StatefulBuilder(
        builder: (ctx, setSheetState) {
          final bottomInset = MediaQuery.of(ctx).viewInsets.bottom;
          return Container(
            padding: EdgeInsets.fromLTRB(18, 16, 18, 18 + bottomInset),
            decoration: const BoxDecoration(
              color: Color(0xFFFBF9F5),
              borderRadius: BorderRadius.vertical(top: Radius.circular(24)),
            ),
            child: SingleChildScrollView(
              child: Column(
                mainAxisSize: MainAxisSize.min,
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  Row(
                    children: [
                      Container(
                        width: 36,
                        height: 36,
                        decoration: const BoxDecoration(color: AppTheme.obsidian, shape: BoxShape.circle),
                        child: const Icon(Icons.assignment_return_rounded, color: AppTheme.solarGold, size: 19),
                      ),
                      const SizedBox(width: 10),
                      const Expanded(
                        child: Text(
                          'Hoàn trả hàng một phần',
                          style: TextStyle(fontSize: 17, fontWeight: FontWeight.w800),
                        ),
                      ),
                      IconButton(
                        icon: const Icon(Icons.close_rounded),
                        onPressed: isSubmitting ? null : () => Navigator.pop(ctx),
                      ),
                    ],
                  ),
                  const SizedBox(height: 8),
                  ...orderedQtyByProduct.keys.map((pid) {
                    final item = metaByProduct[pid]!;
                    final maxQty = maxReturnableByProduct[pid] ?? 0;
                    final currQty = qtyDraft[pid] ?? 0;
                    return GlassCard(
                      padding: const EdgeInsets.all(10),
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Row(
                            children: [
                              Expanded(
                                child: Column(
                                  crossAxisAlignment: CrossAxisAlignment.start,
                                  children: [
                                    Text(
                                      item.productName ?? 'Sản phẩm #$pid',
                                      style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 13.5),
                                    ),
                                    Text(
                                      'Đã mua: ${orderedQtyByProduct[pid]} • Còn trả tối đa: $maxQty',
                                      style: const TextStyle(fontSize: 11.5, color: AppTheme.textSecondary),
                                    ),
                                  ],
                                ),
                              ),
                              Row(
                                mainAxisSize: MainAxisSize.min,
                                children: [
                                  IconButton(
                                    icon: const Icon(Icons.remove_circle_outline),
                                    onPressed: isSubmitting || currQty <= 0
                                        ? null
                                        : () => setSheetState(() => qtyDraft[pid] = currQty - 1),
                                  ),
                                  Text(
                                    '$currQty',
                                    style: const TextStyle(fontWeight: FontWeight.w800, fontSize: 15),
                                  ),
                                  IconButton(
                                    icon: const Icon(Icons.add_circle_outline),
                                    onPressed: isSubmitting || currQty >= maxQty
                                        ? null
                                        : () => setSheetState(() => qtyDraft[pid] = currQty + 1),
                                  ),
                                ],
                              ),
                            ],
                          ),
                          if (currQty > 0)
                            CheckboxListTile(
                              contentPadding: EdgeInsets.zero,
                              dense: true,
                              title: const Text('Nhập lại tồn kho bán được', style: TextStyle(fontSize: 12.5)),
                              value: restockDraft[pid] ?? true,
                              onChanged: isSubmitting
                                  ? null
                                  : (v) => setSheetState(() => restockDraft[pid] = v ?? true),
                            ),
                        ],
                      ),
                    );
                  }),
                  const SizedBox(height: 10),
                  TextField(
                    controller: reasonCtrl,
                    decoration: const InputDecoration(
                      labelText: 'Lý do hoàn trả (Bắt buộc) *',
                      prefixIcon: Icon(Icons.edit_note_rounded),
                    ),
                  ),
                  const SizedBox(height: 14),
                  ElevatedButton.icon(
                    onPressed: isSubmitting
                        ? null
                        : () async {
                            final reason = reasonCtrl.text.trim();
                            if (reason.isEmpty) {
                              ScaffoldMessenger.of(context).showSnackBar(
                                const SnackBar(content: Text('Vui lòng nhập lý do hoàn trả.')),
                              );
                              return;
                            }
                            final itemsPayload = qtyDraft.entries
                                .where((e) => e.value > 0)
                                .map((e) => {
                                      'productId': e.key,
                                      'quantity': e.value,
                                      'restockToInventory': restockDraft[e.key] ?? true,
                                    })
                                .toList();
                            if (itemsPayload.isEmpty) {
                              ScaffoldMessenger.of(context).showSnackBar(
                                const SnackBar(content: Text('Vui lòng chọn ít nhất 1 sản phẩm cần trả.')),
                              );
                              return;
                            }

                            setSheetState(() => isSubmitting = true);
                            try {
                              final created = await ref.read(orderListProvider.notifier).createOrderReturn(
                                    _currentOrder.id!,
                                    reason: reason,
                                    items: itemsPayload,
                                  );
                              if (ctx.mounted) Navigator.pop(ctx);
                              await _refreshOrder();
                              if (mounted) {
                                ScaffoldMessenger.of(context).showSnackBar(
                                  SnackBar(content: Text('Đã tạo phiếu hoàn trả ${created.returnCode}!')),
                                );
                              }
                            } catch (e) {
                              setSheetState(() => isSubmitting = false);
                              if (mounted) {
                                ScaffoldMessenger.of(context).showSnackBar(
                                  SnackBar(content: Text('Lỗi: ${e.toString().replaceFirst("Exception: ", "")}')),
                                );
                              }
                            }
                          },
                    style: ElevatedButton.styleFrom(padding: const EdgeInsets.symmetric(vertical: 14)),
                    icon: isSubmitting
                        ? const SizedBox(
                            width: 17,
                            height: 17,
                            child: CircularProgressIndicator(strokeWidth: 2, color: AppTheme.solarGold),
                          )
                        : const Icon(Icons.assignment_return_rounded, size: 18, color: AppTheme.solarGold),
                    label: Text(
                      isSubmitting ? 'Đang xử lý...' : 'Xác nhận hoàn trả hàng',
                      style: const TextStyle(fontWeight: FontWeight.w800),
                    ),
                  ),
                ],
              ),
            ),
          );
        },
      ),
    ).whenComplete(() {
      reasonCtrl.dispose();
    });
  }

  Widget _buildReturnsSection() {
    final canReturn = _currentOrder.status == 'COMPLETED' || _currentOrder.status == 'SHIPPED';
    if (!canReturn && _returns.isEmpty) return const SizedBox.shrink();

    return GlassCard(
      padding: const EdgeInsets.all(14),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Row(
            children: [
              const Icon(Icons.assignment_return_rounded, size: 18, color: AppTheme.error),
              const SizedBox(width: 8),
              Expanded(
                child: Text(
                  'Hoàn trả hàng (${_returns.length} phiếu)',
                  style: const TextStyle(fontSize: 14, fontWeight: FontWeight.w800, color: AppTheme.obsidian),
                ),
              ),
              if (canReturn)
                OutlinedButton(
                  onPressed: _showCreateReturnSheet,
                  child: const Text('↩ Hoàn trả một phần', style: TextStyle(fontSize: 12, fontWeight: FontWeight.w700)),
                ),
            ],
          ),
          if (_returns.isEmpty)
            const Padding(
              padding: EdgeInsets.only(top: 8),
              child: Text(
                'Chưa có yêu cầu hoàn trả nào cho đơn hàng này.',
                style: TextStyle(fontSize: 12, color: AppTheme.textSecondary),
              ),
            )
          else
            ..._returns.map((ret) {
              final itemsSummary = ret.items
                  .map((i) => '${i.productName} x${i.quantity}${i.restockToInventory ? '' : ' (Hỏng)'}')
                  .join(', ');
              return Container(
                margin: const EdgeInsets.only(top: 8),
                padding: const EdgeInsets.all(10),
                decoration: BoxDecoration(
                  color: Colors.black.withValues(alpha: 0.03),
                  borderRadius: BorderRadius.circular(10),
                  border: Border.all(color: Colors.black.withValues(alpha: 0.08)),
                ),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Row(
                      mainAxisAlignment: MainAxisAlignment.spaceBetween,
                      children: [
                        Text(ret.returnCode, style: const TextStyle(fontWeight: FontWeight.w800, fontSize: 12.5)),
                        Text(
                          '-${_currencyFormat.format(ret.totalRefundAmount)}đ',
                          style: const TextStyle(fontWeight: FontWeight.w800, color: AppTheme.error, fontSize: 12.5),
                        ),
                      ],
                    ),
                    const SizedBox(height: 3),
                    Text(itemsSummary, style: const TextStyle(fontSize: 12)),
                    Text('Lý do: ${ret.reason}', style: const TextStyle(fontSize: 11.5, color: AppTheme.textSecondary)),
                    if (ret.refundedCashAmount > 0)
                      Text(
                        'Đã ghi hoàn tiền sổ cái: -${_currencyFormat.format(ret.refundedCashAmount)}đ',
                        style: const TextStyle(fontSize: 11.5, fontWeight: FontWeight.w700, color: AppTheme.warning),
                      ),
                  ],
                ),
              );
            }),
        ],
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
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
                  OrderPaymentSummaryCard(
                    order: _currentOrder,
                    currencyFormat: _currencyFormat,
                    onCollectDebt: _showCollectDebtDialog,
                    payments: _payments,
                    isLoadingPayments: _isLoadingPayments,
                    dateFormat: _dateFormat,
                  ),
                  const SizedBox(height: 12),
                  OrderStatusBanner(
                    order: _currentOrder,
                    dateFormat: _dateFormat,
                    onMarkProcessing: _markAsProcessing,
                    onMarkShipped: _markAsShipped,
                    onOpenPodSheet: _openPodSheet,
                  ),
                  OrderCustomerInfoCard(order: _currentOrder),
                  const SizedBox(height: 12),
                  OrderItemsSection(order: _currentOrder, currencyFormat: _currencyFormat),
                  const SizedBox(height: 12),
                  _buildReturnsSection(),
                  const SizedBox(height: 18),
                  OrderActionBottomBar(
                    isAdmin: ref.watch(authProvider).isAdmin,
                    isCancelled: _currentOrder.status == 'CANCELLED' || _currentOrder.status == 'COMPLETED',
                    onSharePdf: _sharePdfInvoice,
                    onPrint: _openPrintPreview,
                    onCancelOrder: _confirmDeleteOrder,
                  ),
                ],
              ),
            ),
    );
  }
}
