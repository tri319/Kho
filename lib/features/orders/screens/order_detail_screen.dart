import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:intl/intl.dart';
import 'package:printing/printing.dart';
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
              decoration: const BoxDecoration(color: AppTheme.obsidian, shape: BoxShape.circle),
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
          TextButton(onPressed: () => Navigator.pop(ctx), child: const Text('Hủy')),
          ElevatedButton.icon(
            onPressed: () async {
              final addPaid = double.tryParse(amountCtrl.text.trim()) ?? 0;
              if (addPaid <= 0) return;
              Navigator.pop(ctx);
              final newPaid = (_currentOrder.paidAmount + addPaid).clamp(0.0, _currentOrder.totalAmount);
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
                    const SnackBar(content: Text('Đã cập nhật thanh toán công nợ thành công!')),
                  );
                }
              } catch (e) {
                if (mounted) {
                  setState(() => _isLoading = false);
                  ScaffoldMessenger.of(context).showSnackBar(SnackBar(content: Text('Lỗi: $e')));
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

  Future<void> _openPodSheet() async {
    final updated = await showProofOfDeliverySheet(
      context: context,
      ref: ref,
      order: _currentOrder,
      currencyFormat: _currencyFormat,
    );
    if (updated != null && mounted) {
      setState(() => _currentOrder = updated);
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(content: Text('Đã xác nhận hoàn tất giao hàng kèm tọa độ & ảnh!')),
      );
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
                  ),
                  const SizedBox(height: 12),
                  OrderStatusBanner(
                    order: _currentOrder,
                    dateFormat: _dateFormat,
                    onMarkShipped: _markAsShipped,
                    onOpenPodSheet: _openPodSheet,
                  ),
                  OrderCustomerInfoCard(order: _currentOrder),
                  const SizedBox(height: 12),
                  OrderItemsSection(order: _currentOrder, currencyFormat: _currencyFormat),
                  const SizedBox(height: 18),
                  OrderActionBottomBar(
                    isAdmin: ref.read(authProvider).isAdmin,
                    isCancelled: _currentOrder.status == 'CANCELLED',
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
