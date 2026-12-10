import 'dart:convert';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:kho/core/api/api_client.dart';
import 'package:kho/core/constants/api_constants.dart';
import 'package:kho/core/services/secure_token_storage.dart';
import 'package:kho/data/models/order_model.dart';
import 'package:kho/data/repositories/auth_repository.dart';
import 'package:kho/data/repositories/facebook_repository.dart';
import 'package:kho/data/repositories/inventory_repository.dart';
import 'package:kho/data/repositories/order_repository.dart';
import 'package:kho/data/repositories/report_repository.dart';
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

    test('getOrderPayments calls GET /Orders/{id}/payments and parses ledger', () async {
      late http.Request capturedRequest;
      setHttpClientForTest(MockClient((request) async {
        capturedRequest = request;
        return http.Response.bytes(
          utf8.encode(jsonEncode([
            {
              'id': 10,
              'orderId': 42,
              'amount': 300000,
              'paymentMethod': 'Cash',
              'note': 'Đợt 1',
              'collectedByUserId': 2,
              'collectedByUsername': 'staff01',
              'createdAt': '2026-12-03T08:00:00Z',
            },
            {
              'id': 11,
              'orderId': 42,
              'amount': 200000,
              'paymentMethod': 'BankTransfer',
              'referenceCode': 'VCB-8899',
              'collectedByUserId': 1,
              'collectedByUsername': 'admin',
              'createdAt': '2026-12-03T09:00:00Z',
            },
          ])),
          200,
          headers: {'content-type': 'application/json; charset=utf-8'},
        );
      }));

      final repo = OrderRepository();
      final payments = await repo.getOrderPayments(42);

      expect(capturedRequest.method, 'GET');
      expect(capturedRequest.url.path, endsWith('/api/Orders/42/payments'));
      expect(payments.length, 2);
      expect(payments[0].amount, 300000.0);
      expect(payments[1].paymentMethod, 'BankTransfer');
      expect(payments[1].referenceCode, 'VCB-8899');
    });

    test('addOrderPayment posts JSON payload and returns created OrderPaymentModel on 201', () async {
      late http.Request capturedRequest;
      setHttpClientForTest(MockClient((request) async {
        capturedRequest = request;
        return http.Response.bytes(
          utf8.encode(jsonEncode({
            'id': 15,
            'orderId': 42,
            'amount': 450000,
            'paymentMethod': 'BankTransfer',
            'referenceCode': 'FT-20261203',
            'note': 'Thanh toán phần còn lại',
            'collectedByUserId': 1,
            'collectedByUsername': 'admin',
            'createdAt': '2026-12-03T10:30:00Z',
          })),
          201,
          headers: {'content-type': 'application/json; charset=utf-8'},
        );
      }));

      final repo = OrderRepository();
      final created = await repo.addOrderPayment(
        42,
        amount: 450000,
        paymentMethod: 'BankTransfer',
        referenceCode: 'FT-20261203',
        note: 'Thanh toán phần còn lại',
      );

      expect(capturedRequest.method, 'POST');
      expect(capturedRequest.url.path, endsWith('/api/Orders/42/payments'));
      expect(capturedRequest.headers['Idempotency-Key'], isNotNull);
      expect(capturedRequest.headers['Idempotency-Key'], isNotEmpty);
      final sentBody = jsonDecode(capturedRequest.body) as Map<String, dynamic>;
      expect(sentBody['amount'], 450000);
      expect(sentBody['paymentMethod'], 'BankTransfer');
      expect(sentBody['referenceCode'], 'FT-20261203');
      expect(sentBody['note'], 'Thanh toán phần còn lại');

      expect(created.id, 15);
      expect(created.amount, 450000.0);
      expect(created.collectedByUsername, 'admin');
    });

    test('addOrderPayment throws server message on 400 overpay', () async {
      setHttpClientForTest(MockClient((request) async {
        return http.Response.bytes(
          utf8.encode(jsonEncode({
            'message': 'Số tiền thu vượt quá tổng giá trị đơn hàng (Còn phải thu: 100,000đ).',
          })),
          400,
          headers: {'content-type': 'application/json; charset=utf-8'},
        );
      }));

      final repo = OrderRepository();
      expect(
        () => repo.addOrderPayment(42, amount: 500000, paymentMethod: 'Cash'),
        throwsA(predicate((e) => e.toString().contains('vượt quá tổng giá trị đơn hàng'))),
      );
    });

    test('updateOrderPayment throws clear error on 400 and 409 invalid state transitions', () async {
      final repo = OrderRepository();

      setHttpClientForTest(MockClient((request) async {
        return http.Response.bytes(
          utf8.encode(jsonEncode({
            'message': "Đơn hàng đã hoàn thành (COMPLETED) là trạng thái kết thúc, không thể chuyển sang 'PENDING'.",
          })),
          400,
          headers: {'content-type': 'application/json; charset=utf-8'},
        );
      }));

      await expectLater(
        () => repo.updateOrderPayment(42, null, status: 'PENDING'),
        throwsA(predicate((e) => e.toString().contains('COMPLETED') && e.toString().contains('trạng thái kết thúc'))),
      );

      setHttpClientForTest(MockClient((request) async {
        return http.Response.bytes(
          utf8.encode(jsonEncode({
            'message': 'Xung đột trạng thái: Đơn hàng #42 đã ở trạng thái CANCELLED.',
          })),
          409,
          headers: {'content-type': 'application/json; charset=utf-8'},
        );
      }));

      await expectLater(
        () => repo.updateOrderPayment(42, null, status: 'PROCESSING'),
        throwsA(predicate((e) => e.toString().contains('Xung đột trạng thái') && e.toString().contains('CANCELLED'))),
      );
    });

    test('getOrderReturns and createOrderReturn work with Idempotency-Key and surface 400 errors', () async {
      late http.Request capturedReq;
      setHttpClientForTest(MockClient((request) async {
        capturedReq = request;
        if (request.method == 'GET') {
          return http.Response.bytes(
            utf8.encode(jsonEncode([
              {
                'id': 1,
                'returnCode': 'RET-20261208-001',
                'orderId': 42,
                'reason': 'Khách đổi size',
                'totalRefundAmount': 100000,
                'refundedCashAmount': 0,
                'processedByUsername': 'admin',
                'createdAt': '2026-12-08T00:00:00Z',
                'items': [],
              },
            ])),
            200,
            headers: {'content-type': 'application/json; charset=utf-8'},
          );
        }
        return http.Response.bytes(
          utf8.encode(jsonEncode({
            'id': 2,
            'returnCode': 'RET-20261208-002',
            'orderId': 42,
            'reason': 'Hư hỏng vận chuyển',
            'totalRefundAmount': 200000,
            'refundedCashAmount': 200000,
            'processedByUsername': 'admin',
            'createdAt': '2026-12-08T01:00:00Z',
            'items': [],
          })),
          201,
          headers: {'content-type': 'application/json; charset=utf-8'},
        );
      }));

      final repo = OrderRepository();
      final list = await repo.getOrderReturns(42);
      expect(list.length, 1);
      expect(list.first.returnCode, 'RET-20261208-001');

      final created = await repo.createOrderReturn(
        42,
        reason: 'Hư hỏng vận chuyển',
        items: [
          {'productId': 5, 'quantity': 2, 'restockToInventory': false},
        ],
      );
      expect(capturedReq.method, 'POST');
      expect(capturedReq.url.path, endsWith('/api/Orders/42/returns'));
      expect(capturedReq.headers['Idempotency-Key'], isNotNull);
      expect(created.refundedCashAmount, 200000.0);

      setHttpClientForTest(MockClient((request) async {
        return http.Response.bytes(
          utf8.encode(jsonEncode({'message': 'Số lượng hoàn trả vượt quá số lượng đã mua'})),
          400,
          headers: {'content-type': 'application/json; charset=utf-8'},
        );
      }));

      expect(
        () => repo.createOrderReturn(42, reason: 'Lố SL', items: [{'productId': 5, 'quantity': 99}]),
        throwsA(predicate((e) => e.toString().contains('vượt quá số lượng đã mua'))),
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

  group('ApiClient single-flight Auto-Refresh & Idempotency', () {
    test('concurrent 401 requests trigger /Auth/refresh only once and retry both requests', () async {
      await SecureTokenStorage.saveToken('expired-jwt');
      await SecureTokenStorage.saveRefreshToken('refresh-1');

      int refreshCalls = 0;
      int productsCalls = 0;

      setHttpClientForTest(MockClient((request) async {
        if (request.url.path.toLowerCase().endsWith('/auth/refresh')) {
          refreshCalls++;
          await Future<void>.delayed(const Duration(milliseconds: 30));
          return http.Response.bytes(
            utf8.encode(jsonEncode({
              'token': 'fresh-jwt',
              'refreshToken': 'refresh-2',
            })),
            200,
            headers: {'content-type': 'application/json; charset=utf-8'},
          );
        }

        productsCalls++;
        final auth = request.headers['Authorization'];
        if (auth == 'Bearer fresh-jwt') {
          return http.Response('[]', 200);
        }
        return http.Response('Unauthorized', 401);
      }));

      final responses = await Future.wait([
        get(Uri.parse('${ApiConstants.baseUrl}/Products')),
        get(Uri.parse('${ApiConstants.baseUrl}/Products')),
      ]);

      expect(responses[0].statusCode, 200);
      expect(responses[1].statusCode, 200);
      expect(refreshCalls, 1);
      expect(productsCalls, 4);
      expect(await SecureTokenStorage.getToken(), 'fresh-jwt');
      expect(await SecureTokenStorage.getRefreshToken(), 'refresh-2');
    });
  });

  group('ReportRepository Email Automation', () {
    test('getEmailReportConfig, updateEmailReportConfig, sendEmailReportNow and getEmailReportLogs work cleanly', () async {
      setHttpClientForTest(MockClient((request) async {
        if (request.url.path.endsWith('/api/email-reports/config') && request.method == 'GET') {
          return http.Response.bytes(
            utf8.encode(jsonEncode({
              'id': 1,
              'isEnabled': true,
              'senderEmail': 'mailer@gmail.com',
              'senderName': 'KhoXR',
              'hasAppPassword': true,
              'recipientEmails': 'ceo@kho.test',
              'scheduleFrequency': 'Daily',
              'sendHourLocal': 21,
              'sendMinuteLocal': 30,
              'includeAiExecutiveSummary': true,
              'canEditSmtpCredentials': true,
            })),
            200,
            headers: {'content-type': 'application/json; charset=utf-8'},
          );
        }

        if (request.url.path.endsWith('/api/email-reports/config') && request.method == 'PUT') {
          final body = jsonDecode(request.body) as Map<String, dynamic>;
          return http.Response.bytes(
            utf8.encode(jsonEncode({
              'id': 1,
              'isEnabled': body['isEnabled'] ?? false,
              'senderEmail': body['senderEmail'] ?? 'mailer@gmail.com',
              'hasAppPassword': true,
              'recipientEmails': body['recipientEmails'] ?? 'ceo@kho.test',
              'scheduleFrequency': body['scheduleFrequency'] ?? 'Weekly',
              'sendHourLocal': body['sendHourLocal'] ?? 22,
              'sendMinuteLocal': body['sendMinuteLocal'] ?? 0,
              'includeAiExecutiveSummary': true,
              'canEditSmtpCredentials': true,
            })),
            200,
            headers: {'content-type': 'application/json; charset=utf-8'},
          );
        }

        if (request.url.path.endsWith('/api/email-reports/send-now') && request.method == 'POST') {
          return http.Response.bytes(
            utf8.encode(jsonEncode({
              'success': true,
              'message': 'Đã gửi báo cáo thành công tới 1 người nhận.',
              'subject': '[KhoXR] Báo cáo Ngày',
              'recipients': 'ceo@kho.test',
              'usedAiSummary': true,
              'modelUsed': 'gemini-3.5-flash',
              'logId': 15,
            })),
            200,
            headers: {'content-type': 'application/json; charset=utf-8'},
          );
        }

        if (request.url.path.endsWith('/api/email-reports/logs') && request.method == 'GET') {
          return http.Response.bytes(
            utf8.encode(jsonEncode([
              {
                'id': 15,
                'triggerType': 'ManualTest',
                'recipients': 'ceo@kho.test',
                'subject': '[KhoXR] Báo cáo Ngày',
                'usedAiSummary': true,
                'isSuccess': true,
                'createdAtUtc': '2026-12-08T14:30:00Z',
              }
            ])),
            200,
            headers: {'content-type': 'application/json; charset=utf-8'},
          );
        }

        return http.Response('Not Found', 404);
      }));

      final repo = ReportRepository();
      final cfg = await repo.getEmailReportConfig();
      expect(cfg.isEnabled, true);
      expect(cfg.hasAppPassword, true);
      expect(cfg.formattedTime, '21:30');

      final updated = await repo.updateEmailReportConfig({
        'isEnabled': true,
        'scheduleFrequency': 'Weekly',
        'sendHourLocal': 22,
        'sendMinuteLocal': 0,
      });
      expect(updated.scheduleFrequency, 'Weekly');
      expect(updated.formattedTime, '22:00');

      final sent = await repo.sendEmailReportNow(overrideRecipientEmails: 'ceo@kho.test');
      expect(sent.success, true);
      expect(sent.usedAiSummary, true);
      expect(sent.logId, 15);

      final logs = await repo.getEmailReportLogs(limit: 5);
      expect(logs.length, 1);
      expect(logs.first.isSuccess, true);
      expect(logs.first.triggerType, 'ManualTest');
    });
  });

  group('FacebookRepository Auto-Posting', () {
    test('getConfig, verifyConnection, generateDraft, publishPost and getLogs work cleanly', () async {
      setHttpClientForTest(MockClient((request) async {
        if (request.url.path.endsWith('/api/facebook/config') && request.method == 'GET') {
          return http.Response.bytes(
            utf8.encode(jsonEncode({
              'id': 1,
              'isAutoPostEnabled': true,
              'graphApiVersion': 'v22.0',
              'pageId': '109876543210987',
              'pageName': 'KhoXR Official',
              'hasPageAccessToken': true,
              'autoPostTriggerType': 'NearExpiryAndNew',
              'scheduleHourLocal': 10,
              'scheduleMinuteLocal': 0,
              'defaultCallToAction': 'Inbox ngay!',
              'canEditPageCredentials': true,
            })),
            200,
            headers: {'content-type': 'application/json; charset=utf-8'},
          );
        }

        if (request.url.path.endsWith('/api/facebook/verify-connection') && request.method == 'POST') {
          return http.Response.bytes(
            utf8.encode(jsonEncode({
              'success': true,
              'pageId': '109876543210987',
              'pageName': 'KhoXR Official',
              'tokenAutoUpgraded': true,
              'message': 'Đã kết nối Fanpage KhoXR Official',
            })),
            200,
            headers: {'content-type': 'application/json; charset=utf-8'},
          );
        }

        if (request.url.path.endsWith('/api/facebook/generate-draft') && request.method == 'POST') {
          return http.Response.bytes(
            utf8.encode(jsonEncode({
              'productId': 5,
              'productName': 'Matcha Uji',
              'campaignGoal': 'Xả hàng cận hạn',
              'caption': '🔥 DEAL SỐC Matcha Uji 150.000đ',
              'usedAi': true,
              'modelUsed': 'gemini-3.5-flash',
              'hasProductImage': true,
            })),
            200,
            headers: {'content-type': 'application/json; charset=utf-8'},
          );
        }

        if (request.url.path.endsWith('/api/facebook/publish') && request.method == 'POST') {
          return http.Response.bytes(
            utf8.encode(jsonEncode({
              'success': true,
              'message': 'Đăng thành công!',
              'facebookPostId': '109876_999',
              'hasPhoto': true,
              'usedAi': true,
              'modelUsed': 'gemini-3.5-flash',
              'logId': 12,
            })),
            200,
            headers: {'content-type': 'application/json; charset=utf-8'},
          );
        }

        if (request.url.path.endsWith('/api/facebook/logs') && request.method == 'GET') {
          return http.Response.bytes(
            utf8.encode(jsonEncode([
              {
                'id': 12,
                'productId': 5,
                'productName': 'Matcha Uji',
                'triggerType': 'ManualAiPost',
                'caption': '🔥 DEAL SỐC',
                'hasPhoto': true,
                'facebookPostId': '109876_999',
                'isSuccess': true,
                'createdAtUtc': '2026-12-09T03:00:00Z',
              }
            ])),
            200,
            headers: {'content-type': 'application/json; charset=utf-8'},
          );
        }

        return http.Response('Not Found', 404);
      }));

      final repo = FacebookRepository();
      final cfg = await repo.getConfig();
      expect(cfg.isAutoPostEnabled, isTrue);
      expect(cfg.hasPageAccessToken, isTrue);

      final verified = await repo.verifyConnection(pageId: '109876543210987');
      expect(verified.success, isTrue);
      expect(verified.pageName, 'KhoXR Official');
      expect(verified.tokenAutoUpgraded, isTrue);

      final draft = await repo.generateDraft(productId: 5);
      expect(draft.usedAi, isTrue);
      expect(draft.caption, contains('Matcha Uji'));

      final published = await repo.publishPost(productId: 5, attachPhoto: true);
      expect(published.success, isTrue);
      expect(published.facebookPostId, '109876_999');

      final logs = await repo.getLogs(limit: 10);
      expect(logs.length, 1);
      expect(logs.first.facebookPostId, '109876_999');
    });
  });
}
