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
      ]);
      if (mounted) {
        setState(() {
          _currentOrder = results[0] as OrderModel;
          _payments = results[1] as List<OrderPaymentModel>;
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
                  const SizedBox(height: 18),
                  OrderActionBottomBar(
                    isAdmin: ref.read(authProvider).isAdmin,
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
