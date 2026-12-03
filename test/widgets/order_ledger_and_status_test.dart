import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:google_fonts/google_fonts.dart';
import 'package:intl/intl.dart';
import 'package:kho/core/theme/app_theme.dart';
import 'package:kho/data/models/order_model.dart';
import 'package:kho/features/orders/widgets/order_payment_summary_card.dart';
import 'package:kho/features/orders/widgets/order_status_banner.dart';

Widget _wrapTestWidget(Widget child) {
  return MaterialApp(
    theme: AppTheme.lightTheme,
    home: Scaffold(
      body: SingleChildScrollView(
        padding: const EdgeInsets.all(16),
        child: child,
      ),
    ),
  );
}

void main() {
  setUpAll(() {
    GoogleFonts.config.allowRuntimeFetching = false;
  });

  final currencyFormat = NumberFormat('#,###', 'vi_VN');
  final dateFormat = DateFormat('dd/MM/yyyy HH:mm');

  group('OrderPaymentSummaryCard Widget Tests', () {
    testWidgets('displays total, paid, debt and payment ledger entries accurately', (tester) async {
      bool collectPressed = false;
      final order = OrderModel(
        id: 105,
        customerId: 7,
        customerName: 'Công ty ABC',
        orderDate: '2026-12-03T08:00:00Z',
        status: 'PROCESSING',
        totalAmount: 1500000,
        paidAmount: 900000,
      );

      final payments = [
        const OrderPaymentModel(
          id: 1,
          orderId: 105,
          amount: 500000,
          paymentMethod: 'Cash',
          note: 'Thu tiền cọc đợt 1',
          collectedByUsername: 'staff01',
          createdAt: '2026-12-03T08:05:00Z',
        ),
        const OrderPaymentModel(
          id: 2,
          orderId: 105,
          amount: 400000,
          paymentMethod: 'BankTransfer',
          referenceCode: 'FT26337001',
          collectedByUsername: 'admin@kho.vn',
          createdAt: '2026-12-03T09:15:00Z',
        ),
      ];

      await tester.pumpWidget(_wrapTestWidget(
        OrderPaymentSummaryCard(
          order: order,
          currencyFormat: currencyFormat,
          dateFormat: dateFormat,
          payments: payments,
          onCollectDebt: () => collectPressed = true,
        ),
      ));

      expect(find.text('TỔNG GIÁ TRỊ ĐƠN #105'), findsOneWidget);
      expect(find.text('${currencyFormat.format(1500000)} đ'), findsOneWidget);
      expect(find.text('${currencyFormat.format(900000)}đ'), findsOneWidget);
      expect(find.text('${currencyFormat.format(600000)}đ'), findsOneWidget);
      expect(find.text('60%'), findsOneWidget);

      expect(find.text('Lịch sử Thu tiền (2 bút toán)'), findsOneWidget);
      expect(find.text('+${currencyFormat.format(500000)}đ'), findsOneWidget);
      expect(find.text('+${currencyFormat.format(400000)}đ'), findsOneWidget);
      expect(find.text('Thu tiền cọc đợt 1'), findsOneWidget);
      expect(find.textContaining('Tiền mặt • staff01'), findsOneWidget);
      expect(find.textContaining('Chuyển khoản • Mã: FT26337001 • admin@kho.vn'), findsOneWidget);

      final collectBtn = find.text('Thu thêm tiền đơn hàng');
      expect(collectBtn, findsOneWidget);
      await tester.ensureVisible(collectBtn);
      await tester.tap(collectBtn);
      expect(collectPressed, isTrue);
    });

    testWidgets('hides collect debt button when order is fully paid or cancelled', (tester) async {
      final paidOrder = OrderModel(
        id: 106,
        customerId: 7,
        orderDate: '2026-12-03T08:00:00Z',
        status: 'COMPLETED',
        totalAmount: 1000000,
        paidAmount: 1000000,
      );

      await tester.pumpWidget(_wrapTestWidget(
        OrderPaymentSummaryCard(
          order: paidOrder,
          currencyFormat: currencyFormat,
          onCollectDebt: () {},
        ),
      ));

      expect(find.text('Thu thêm tiền đơn hàng'), findsNothing);
      expect(find.text('100%'), findsOneWidget);

      final cancelledOrder = OrderModel(
        id: 107,
        customerId: 7,
        orderDate: '2026-12-03T08:00:00Z',
        status: 'CANCELLED',
        totalAmount: 1000000,
        paidAmount: 0,
      );

      await tester.pumpWidget(_wrapTestWidget(
        OrderPaymentSummaryCard(
          order: cancelledOrder,
          currencyFormat: currencyFormat,
          onCollectDebt: () {},
        ),
      ));

      expect(find.text('Thu thêm tiền đơn hàng'), findsNothing);
    });
  });

  group('OrderStatusBanner State Machine & Hold Expiry Tests', () {
    testWidgets('PENDING order displays holdExpiresAt badge and forward transitions', (tester) async {
      final futureHold = DateTime.now().add(const Duration(hours: 12)).toUtc().toIso8601String();
      final pendingOrder = OrderModel(
        id: 201,
        customerId: 1,
        orderDate: DateTime.now().toUtc().toIso8601String(),
        status: 'PENDING',
        totalAmount: 500000,
        paidAmount: 0,
        holdExpiresAt: futureHold,
      );

      await tester.pumpWidget(_wrapTestWidget(
        OrderStatusBanner(
          order: pendingOrder,
          dateFormat: dateFormat,
          onMarkProcessing: () {},
          onMarkShipped: () {},
          onOpenPodSheet: () {},
        ),
      ));

      expect(find.textContaining('Hạn giữ tồn đến:'), findsOneWidget);
      expect(find.text('Xác nhận & Soạn hàng (PROCESSING)'), findsOneWidget);
      expect(find.text('Bắt đầu đi giao (SHIPPED)'), findsOneWidget);
      expect(find.text('Xác nhận đã giao (Chụp ảnh + GPS)'), findsOneWidget);
    });

    testWidgets('PENDING order with expired hold shows overdue warning badge', (tester) async {
      final pastHold = DateTime.now().subtract(const Duration(hours: 2)).toUtc().toIso8601String();
      final expiredPendingOrder = OrderModel(
        id: 202,
        customerId: 1,
        orderDate: DateTime.now().subtract(const Duration(days: 2)).toUtc().toIso8601String(),
        status: 'PENDING',
        totalAmount: 500000,
        paidAmount: 0,
        holdExpiresAt: pastHold,
      );

      await tester.pumpWidget(_wrapTestWidget(
        OrderStatusBanner(
          order: expiredPendingOrder,
          dateFormat: dateFormat,
          onMarkProcessing: () {},
          onMarkShipped: () {},
          onOpenPodSheet: () {},
        ),
      ));

      expect(find.textContaining('Quá hạn giữ hàng:'), findsOneWidget);
    });

    testWidgets('COMPLETED order locks transitions and hides action buttons', (tester) async {
      final completedOrder = OrderModel(
        id: 203,
        customerId: 1,
        orderDate: '2026-12-03T08:00:00Z',
        status: 'COMPLETED',
        totalAmount: 500000,
        paidAmount: 500000,
      );

      await tester.pumpWidget(_wrapTestWidget(
        OrderStatusBanner(
          order: completedOrder,
          dateFormat: dateFormat,
          onMarkProcessing: () {},
          onMarkShipped: () {},
          onOpenPodSheet: () {},
        ),
      ));

      expect(find.text('Xác nhận & Soạn hàng (PROCESSING)'), findsNothing);
      expect(find.text('Bắt đầu đi giao (SHIPPED)'), findsNothing);
      expect(find.text('Xác nhận đã giao (Chụp ảnh + GPS)'), findsNothing);
      expect(
        find.text('Đơn hàng đã hoàn thành (COMPLETED) — Trạng thái kết thúc, khóa chuyển lùi.'),
        findsOneWidget,
      );
    });

    testWidgets('CANCELLED order locks transitions and hides action buttons', (tester) async {
      final cancelledOrder = OrderModel(
        id: 204,
        customerId: 1,
        orderDate: '2026-12-03T08:00:00Z',
        status: 'CANCELLED',
        totalAmount: 500000,
        paidAmount: 0,
      );

      await tester.pumpWidget(_wrapTestWidget(
        OrderStatusBanner(
          order: cancelledOrder,
          dateFormat: dateFormat,
          onMarkProcessing: () {},
          onMarkShipped: () {},
          onOpenPodSheet: () {},
        ),
      ));

      expect(find.text('Xác nhận & Soạn hàng (PROCESSING)'), findsNothing);
      expect(find.text('Bắt đầu đi giao (SHIPPED)'), findsNothing);
      expect(find.text('Xác nhận đã giao (Chụp ảnh + GPS)'), findsNothing);
      expect(
        find.text('Đơn hàng đã hủy (CANCELLED) — Trạng thái kết thúc.'),
        findsOneWidget,
      );
    });
  });
}
