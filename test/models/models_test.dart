import 'package:flutter_test/flutter_test.dart';
import 'package:kho/data/models/inventory_voucher_model.dart';
import 'package:kho/data/models/order_model.dart';
import 'package:kho/data/models/product_model.dart';
import 'package:kho/data/models/report_model.dart';

void main() {
  group('ProductModel JSON serialization', () {
    test('fromMap and toMap round-trip preserves fields', () {
      final json = {
        'id': 10,
        'sku': 'TECH-001',
        'name': 'Màn hình 4K',
        'categoryId': 2,
        'price': 5000000,
        'costPrice': 3800000,
        'imageUrl': '/uploads/p1.jpg',
        'stockQuantity': 15,
        'minStockLevel': 3,
        'expiryDate': null,
        'manufacturingDate': null,
        'createdAt': '2026-11-01T00:00:00Z',
      };

      final product = ProductModel.fromMap(json);
      expect(product.id, 10);
      expect(product.sku, 'TECH-001');
      expect(product.price, 5000000.0);
      expect(product.costPrice, 3800000.0);

      final out = product.toMap();
      expect(out['id'], 10);
      expect(out['sku'], 'TECH-001');
      expect(out['stockQuantity'], 15);
    });

    test('fromMap falls back costPrice when missing or zero', () {
      final product = ProductModel.fromMap({
        'sku': 'SKU-FALLBACK',
        'name': 'Sản phẩm A',
        'categoryId': 1,
        'price': 100000,
        'costPrice': 0,
        'stockQuantity': 5,
        'minStockLevel': 1,
        'createdAt': '2026-11-01T00:00:00Z',
      });

      expect(product.costPrice, 78000.0);
    });
  });

  group('OrderModel JSON serialization & business getters', () {
    test('fromMap parses nested customer and items and computes debt', () {
      final order = OrderModel.fromMap({
        'id': 25,
        'customerId': 4,
        'customer': {'name': 'Nguyễn Văn A', 'phone': '0909111222'},
        'orderDate': '2026-11-10T10:00:00Z',
        'status': 'COMPLETED',
        'totalAmount': 1000000,
        'paidAmount': 600000,
        'orderItems': [
          {
            'id': 1,
            'orderId': 25,
            'productId': 7,
            'quantity': 2,
            'price': 500000,
            'costPrice': 350000,
          },
        ],
      });

      expect(order.customerName, 'Nguyễn Văn A');
      expect(order.items.length, 1);
      expect(order.debtAmount, 400000.0);
      expect(order.isFullyPaid, isFalse);

      final mapped = order.toMap();
      expect(mapped['customerId'], 4);
      expect(mapped['orderItems'], isA<List>());
    });

    test('cancelled order defaults paidAmount and debtAmount to 0', () {
      final order = OrderModel.fromMap({
        'customerId': 1,
        'orderDate': '2026-11-10T10:00:00Z',
        'status': 'CANCELLED',
        'totalAmount': 500000,
      });

      expect(order.paidAmount, 0.0);
      expect(order.debtAmount, 0.0);
      expect(order.paymentStatusText, 'Đã hủy');
    });
  });

  group('InventoryVoucherModel JSON parsing', () {
    test('fromMap handles nested supplier and nullable fields', () {
      final voucher = InventoryVoucherModel.fromMap({
        'id': 9,
        'voucherNumber': '',
        'type': 'IN',
        'voucherDate': '2026-11-12T08:00:00Z',
        'supplier': {'name': 'NCC DigiPro'},
        'totalQuantity': 20,
        'totalAmount': 4000000,
        'items': [],
      });

      expect(voucher.displayNumber, '0000009');
      expect(voucher.displayPartner, 'NCC DigiPro');
      expect(voucher.totalQuantity, 20);
    });
  });

  group('OverviewReportModel JSON parsing', () {
    test('fromMap handles empty lists and computes fallback profit', () {
      final report = OverviewReportModel.fromMap({
        'totalRevenue': 10000000,
        'totalOrders': 5,
        'completedOrders': 4,
        'pendingOrders': 1,
        'totalProducts': 20,
        'totalCustomers': 10,
        'totalStockQuantity': 100,
        'totalInventoryValue': 50000000,
      });

      expect(report.totalRevenue, 10000000.0);
      expect(report.totalCostOfGoodsSold, 7800000.0);
      expect(report.grossProfit, 2200000.0);
      expect(report.lowStockProducts, isEmpty);
      expect(report.dailyRevenueLast7Days, isEmpty);
    });
  });
}
