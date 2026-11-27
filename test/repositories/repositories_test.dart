import 'dart:convert';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:kho/core/api/api_client.dart';
import 'package:kho/data/models/order_model.dart';
import 'package:kho/data/repositories/auth_repository.dart';
import 'package:kho/data/repositories/inventory_repository.dart';
import 'package:kho/data/repositories/order_repository.dart';
import 'package:shared_preferences/shared_preferences.dart';

void main() {
  TestWidgetsFlutterBinding.ensureInitialized();

  setUp(() {
    SharedPreferences.setMockInitialValues({});
    FlutterSecureStorage.setMockInitialValues({});
  });

  tearDown(() {
    resetHttpClientForTest();
  });

  group('OrderRepository', () {
    test('getAllOrders returns parsed list on 200', () async {
      setHttpClientForTest(MockClient((request) async {
        return http.Response.bytes(
          utf8.encode(jsonEncode([
            {
              'id': 1,
              'customerId': 2,
              'orderDate': '2026-11-10T00:00:00Z',
              'status': 'COMPLETED',
              'totalAmount': 250000,
              'paidAmount': 250000,
              'orderItems': [],
            },
          ])),
          200,
          headers: {'content-type': 'application/json; charset=utf-8'},
        );
      }));

      final repo = OrderRepository();
      final orders = await repo.getAllOrders();
      expect(orders.length, 1);
      expect(orders.first.id, 1);
      expect(orders.first.totalAmount, 250000.0);
    });

    test('insertOrder throws server message on 400', () async {
      setHttpClientForTest(MockClient((request) async {
        return http.Response.bytes(
          utf8.encode(jsonEncode({'message': 'Không đủ tồn kho'})),
          400,
          headers: {'content-type': 'application/json; charset=utf-8'},
        );
      }));

      final repo = OrderRepository();
      final order = OrderModel(
        customerId: 1,
        orderDate: '2026-11-10T00:00:00Z',
        status: 'COMPLETED',
        totalAmount: 100000,
      );

      expect(
        () => repo.insertOrder(order, []),
        throwsA(predicate((e) => e.toString().contains('Không đủ tồn kho'))),
      );
    });
  });

  group('InventoryRepository', () {
    test('createVoucher returns InventoryVoucherModel on 201', () async {
      setHttpClientForTest(MockClient((request) async {
        return http.Response.bytes(
          utf8.encode(jsonEncode({
            'id': 5,
            'voucherNumber': '0000005',
            'type': 'IN',
            'voucherDate': '2026-11-10T00:00:00Z',
            'totalQuantity': 10,
            'totalAmount': 500000,
            'items': [],
          })),
          201,
          headers: {'content-type': 'application/json; charset=utf-8'},
        );
      }));

      final repo = InventoryRepository();
      final voucher = await repo.createVoucher({'type': 'IN', 'items': []});
      expect(voucher.id, 5);
      expect(voucher.displayNumber, '0000005');
    });

    test('createVoucher throws exception on 400 error', () async {
      setHttpClientForTest(MockClient((request) async {
        return http.Response.bytes(
          utf8.encode(jsonEncode({'message': 'Số lượng xuất vượt tồn kho'})),
          400,
          headers: {'content-type': 'application/json; charset=utf-8'},
        );
      }));

      final repo = InventoryRepository();
      expect(
        () => repo.createVoucher({'type': 'OUT', 'items': []}),
        throwsA(predicate((e) => e.toString().contains('vượt tồn kho'))),
      );
    });
  });

  group('AuthRepository', () {
    test('loginWithEmail returns payload on 200', () async {
      setHttpClientForTest(MockClient((request) async {
        return http.Response.bytes(
          utf8.encode(jsonEncode({
            'token': 'jwt-token-abc',
            'user': {'id': 1, 'email': 'admin@kho.com', 'role': 'Admin'},
          })),
          200,
          headers: {'content-type': 'application/json; charset=utf-8'},
        );
      }));

      final repo = AuthRepository();
      final res = await repo.loginWithEmail('admin@kho.com', 'admin123');
      expect(res['token'], 'jwt-token-abc');
    });

    test('getCurrentUser throws UnauthorizedException on 401', () async {
      setHttpClientForTest(MockClient((request) async {
        return http.Response('Unauthorized', 401);
      }));

      final repo = AuthRepository();
      expect(
        () => repo.getCurrentUser('expired-token'),
        throwsA(isA<UnauthorizedException>()),
      );
    });
  });
}
