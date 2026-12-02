import 'dart:convert';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:kho/core/api/api_client.dart';
import 'package:kho/data/models/copilot_model.dart';
import 'package:kho/data/repositories/chat_repository.dart';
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

  group('ChatRepository Copilot APIs', () {
    test('analyzeModuleCopilot parses CopilotResponseModel and QuickActions on 200', () async {
      setHttpClientForTest(MockClient((request) async {
        expect(request.url.path, contains('/api/chat/copilot'));
        return http.Response.bytes(
          utf8.encode(jsonEncode({
            'analysisMarkdown': '### Báo cáo\n- Doanh thu tăng 12%',
            'contextMetricsSummary': 'Doanh thu: 10.000.000 ₫',
            'usedLiveAi': true,
            'modelUsed': 'gemini-3.5-flash',
            'notice': null,
            'timestamp': '2026-12-02T10:00:00Z',
            'quickActions': [
              {
                'actionType': 'navigate_pending_orders',
                'label': 'Xem đơn PENDING',
                'payloadJson': '{"view":"orders","status":"PENDING"}',
              }
            ],
          })),
          200,
          headers: {'content-type': 'application/json; charset=utf-8'},
        );
      }));

      final repo = ChatRepository();
      final res = await repo.analyzeModuleCopilot(
        module: 'dashboard',
        taskType: 'daily_briefing',
      );
      expect(res, isA<CopilotResponseModel>());
      expect(res.usedLiveAi, isTrue);
      expect(res.modelUsed, 'gemini-3.5-flash');
      expect(res.quickActions.length, 1);
      expect(res.quickActions.first.actionType, 'navigate_pending_orders');
    });

    test('analyzeModuleCopilot throws server message on 403 Forbidden', () async {
      setHttpClientForTest(MockClient((request) async {
        return http.Response.bytes(
          utf8.encode(jsonEncode({
            'message': 'Chỉ Quản trị viên (Admin) mới có quyền phân tích phân hệ Bảo mật.',
          })),
          403,
          headers: {'content-type': 'application/json; charset=utf-8'},
        );
      }));

      final repo = ChatRepository();
      expect(
        () => repo.analyzeModuleCopilot(
          module: 'security_audit',
          taskType: 'anomaly_scan',
        ),
        throwsA(predicate((e) => e.toString().contains('Admin'))),
      );
    });

    test('autoFillProduct parses ProductAutoFillResponseModel on 200', () async {
      setHttpClientForTest(MockClient((request) async {
        return http.Response.bytes(
          utf8.encode(jsonEncode({
            'suggestedSku': 'FOOD-TRA-OLONG',
            'suggestedCategoryId': 2,
            'suggestedCategoryName': 'Đồ uống',
            'suggestedUnit': 'Chai',
            'suggestedPrice': 18000,
            'suggestedShelfLifeDays': 180,
            'suggestedDescription': 'Trà Ô Long thanh mát.',
            'usedLiveAi': false,
            'modelUsed': 'SQL-Rule-AutoFill',
          })),
          200,
          headers: {'content-type': 'application/json; charset=utf-8'},
        );
      }));

      final repo = ChatRepository();
      final res = await repo.autoFillProduct(
        productName: 'Trà Ô Long 450ml',
        importPrice: 12000,
      );
      expect(res.suggestedSku, 'FOOD-TRA-OLONG');
      expect(res.suggestedCategoryId, 2);
      expect(res.suggestedUnit, 'Chai');
      expect(res.suggestedPrice, 18000.0);
      expect(res.suggestedShelfLifeDays, 180);
    });

    test('suggestRestockDraft parses RestockDraftResponseModel on 200', () async {
      setHttpClientForTest(MockClient((request) async {
        return http.Response.bytes(
          utf8.encode(jsonEncode({
            'advice': 'Ưu tiên nhập 1 mặt hàng sắp hết.',
            'usedLiveAi': false,
            'modelUsed': 'SQL-Restock-Engine',
            'items': [
              {
                'productId': 11,
                'sku': 'LOW-01',
                'productName': 'Sữa tươi',
                'currentStock': 2,
                'avgDailySales': 3.5,
                'suggestedQuantity': 47,
                'suggestedUnitPrice': 22000,
                'preferredSupplierId': 4,
                'reason': 'Đủ bán 0.6 ngày',
              }
            ],
          })),
          200,
          headers: {'content-type': 'application/json; charset=utf-8'},
        );
      }));

      final repo = ChatRepository();
      final res = await repo.suggestRestockDraft();
      expect(res.items.length, 1);
      expect(res.items.first.sku, 'LOW-01');
      expect(res.items.first.suggestedQuantity, 47);
      expect(res.items.first.suggestedUnitPrice, 22000.0);
    });

    test('suggestOrderUpsell parses OrderUpsellResponseModel on 200', () async {
      setHttpClientForTest(MockClient((request) async {
        return http.Response.bytes(
          utf8.encode(jsonEncode({
            'usedLiveAi': false,
            'modelUsed': 'SQL-Basket-Affinity',
            'suggestions': [
              {
                'productId': 25,
                'productName': 'Bánh quy bơ',
                'sku': 'FOOD-BQB',
                'price': 45000,
                'availableStock': 18,
                'shortPitch': 'Khách thường mua kèm sản phẩm này',
              }
            ],
          })),
          200,
          headers: {'content-type': 'application/json; charset=utf-8'},
        );
      }));

      final repo = ChatRepository();
      final res = await repo.suggestOrderUpsell(
        customerId: 1,
        cartProductIds: [10],
      );
      expect(res.suggestions.length, 1);
      expect(res.suggestions.first.productId, 25);
      expect(res.suggestions.first.availableStock, 18);
    });
  });
}
