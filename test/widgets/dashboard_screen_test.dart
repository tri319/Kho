import 'dart:async';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:google_fonts/google_fonts.dart';
import 'package:kho/core/providers/repository_providers.dart';
import 'package:kho/core/widgets/common_error_widget.dart';
import 'package:kho/data/models/dashboard_summary_model.dart';
import 'package:kho/data/repositories/dashboard_repository.dart';
import 'package:kho/features/dashboard/screens/dashboard_screen.dart';
import 'package:kho/features/dashboard/widgets/dashboard_shimmer_skeleton.dart';
import 'package:shared_preferences/shared_preferences.dart';

class _FakeDashboardRepository extends DashboardRepository {
  final Future<DashboardSummaryModel> Function(int attempt) handler;
  int callCount = 0;

  _FakeDashboardRepository(this.handler);

  @override
  Future<DashboardSummaryModel> getSummary({
    DateTime? fromDate,
    DateTime? toDate,
  }) {
    callCount++;
    return handler(callCount);
  }
}

void main() {
  setUpAll(() {
    GoogleFonts.config.allowRuntimeFetching = false;
  });

  DashboardSummaryModel sampleSummary() {
    return const DashboardSummaryModel(
      totalProducts: 51200,
      totalStockQuantity: 184500,
      totalInventoryValue: 925000000,
      totalInventoryCostValue: 640000000,
      lowStockCount: 3,
      expiringSoonCount: 1,
      expiredCount: 1,
      expiringOrExpiredCount: 2,
      totalOrders: 134,
      completedOrders: 120,
      pendingOrders: 14,
      cancelledOrders: 5,
      totalRevenue: 45500000,
      completedRevenue: 41000000,
      totalPaidAmount: 40000000,
      totalCustomerDebt: 5500000,
      revenueChartPoints: [
        DashboardRevenuePointModel(date: '2026-11-27', label: '27/11', dayOfWeek: 'T6', revenue: 4200000, orderCount: 12),
        DashboardRevenuePointModel(date: '2026-11-28', label: '28/11', dayOfWeek: 'T7', revenue: 6100000, orderCount: 18),
        DashboardRevenuePointModel(date: '2026-11-29', label: '29/11', dayOfWeek: 'CN', revenue: 5400000, orderCount: 15),
        DashboardRevenuePointModel(date: '2026-11-30', label: '30/11', dayOfWeek: 'T2', revenue: 7800000, orderCount: 22),
        DashboardRevenuePointModel(date: '2026-12-01', label: '01/12', dayOfWeek: 'T3', revenue: 6900000, orderCount: 19),
        DashboardRevenuePointModel(date: '2026-12-02', label: '02/12', dayOfWeek: 'T4', revenue: 9100000, orderCount: 25),
        DashboardRevenuePointModel(date: '2026-12-03', label: '03/12', dayOfWeek: 'T5', revenue: 6000000, orderCount: 23),
      ],
      lowStockUrgentProducts: [
        DashboardUrgentProductModel(
          id: 101,
          sku: 'SKU-FAST-01',
          name: 'Cà phê Arabica Cầu Đất',
          stockQuantity: 2,
          minStockLevel: 10,
          price: 185000,
          costPrice: 120000,
        ),
      ],
      recentOrders: [
        DashboardRecentOrderModel(
          id: 9001,
          customerId: 77,
          customerName: 'Khách VIP Test',
          orderDate: '2026-12-03T10:15:00',
          status: 'COMPLETED',
          totalAmount: 1250000,
          paidAmount: 1250000,
        ),
      ],
    );
  }

  Widget wrapDashboard(DashboardRepository fakeRepo) {
    return ProviderScope(
      overrides: [
        dashboardRepositoryProvider.overrideWithValue(fakeRepo),
      ],
      child: const MaterialApp(
        home: Scaffold(
          body: SafeArea(
            child: DashboardScreen(),
          ),
        ),
      ),
    );
  }

  testWidgets('(a) Initial loading shows DashboardShimmerSkeleton without fake 0đ values', (tester) async {
    SharedPreferences.setMockInitialValues({});
    tester.view.physicalSize = const Size(1080, 2400);
    tester.view.devicePixelRatio = 2.0;
    addTearDown(() => tester.view.resetPhysicalSize());

    final completer = Completer<DashboardSummaryModel>();
    final fakeRepo = _FakeDashboardRepository((_) => completer.future);

    await tester.pumpWidget(wrapDashboard(fakeRepo));
    await tester.pump();
    await tester.pump(const Duration(milliseconds: 200));

    expect(find.byType(DashboardShimmerSkeleton), findsOneWidget);
    expect(find.textContaining('0 ₫'), findsNothing);
    expect(find.text('0đ'), findsNothing);
    expect(tester.takeException(), isNull);
  });

  testWidgets('(b) Network error renders CommonErrorWidget and reload button refetches successfully', (tester) async {
    SharedPreferences.setMockInitialValues({});
    tester.view.physicalSize = const Size(1080, 2400);
    tester.view.devicePixelRatio = 2.0;
    addTearDown(() => tester.view.resetPhysicalSize());

    final fakeRepo = _FakeDashboardRepository((attempt) async {
      if (attempt == 1) {
        throw Exception('Connection refused: không thể kết nối máy chủ');
      }
      return sampleSummary();
    });

    await tester.pumpWidget(wrapDashboard(fakeRepo));
    await tester.pumpAndSettle();

    expect(find.byType(CommonErrorWidget), findsOneWidget);
    expect(find.text('Tải lại dữ liệu'), findsOneWidget);

    await tester.tap(find.text('Tải lại dữ liệu'));
    await tester.pumpAndSettle();

    expect(fakeRepo.callCount, 2);
    expect(find.byType(CommonErrorWidget), findsNothing);
    expect(find.text('51200'), findsOneWidget);
    expect(find.text('14'), findsOneWidget);
    expect(find.text('Đơn #9001'), findsOneWidget);
    expect(tester.takeException(), isNull);
  });

  testWidgets('(c) Loaded state renders exact metrics from DashboardSummaryModel', (tester) async {
    SharedPreferences.setMockInitialValues({});
    tester.view.physicalSize = const Size(1080, 2400);
    tester.view.devicePixelRatio = 2.0;
    addTearDown(() => tester.view.resetPhysicalSize());

    final fakeRepo = _FakeDashboardRepository((_) async => sampleSummary());

    await tester.pumpWidget(wrapDashboard(fakeRepo));
    await tester.pumpAndSettle();

    expect(find.byType(DashboardShimmerSkeleton), findsNothing);
    expect(find.byType(CommonErrorWidget), findsNothing);
    expect(find.text('51200'), findsOneWidget);
    expect(find.text('14'), findsOneWidget);
    expect(find.text('45.5tr'), findsOneWidget);
    expect(find.text('120 đơn hoàn tất'), findsOneWidget);
    expect(find.text('Đơn #9001'), findsOneWidget);
    expect(find.text('Khách VIP Test'), findsOneWidget);
    expect(tester.takeException(), isNull);
  });

  testWidgets('(d) Compact 360x800 viewport renders DashboardScreen without RenderFlex overflow', (tester) async {
    SharedPreferences.setMockInitialValues({});
    tester.view.physicalSize = const Size(360, 800);
    tester.view.devicePixelRatio = 1.0;
    addTearDown(() {
      tester.view.resetPhysicalSize();
      tester.view.resetDevicePixelRatio();
    });

    final fakeRepo = _FakeDashboardRepository((_) async => sampleSummary());

    await tester.pumpWidget(wrapDashboard(fakeRepo));
    await tester.pumpAndSettle();

    expect(find.text('51200'), findsOneWidget);
    expect(find.text('Đơn #9001'), findsOneWidget);
    expect(tester.takeException(), isNull);
  });
}
