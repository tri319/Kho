import 'package:flutter_test/flutter_test.dart';
import 'package:kho/core/constants/api_constants.dart';
import 'package:kho/data/models/email_report_model.dart';
import 'package:kho/data/models/facebook_post_model.dart';
import 'package:kho/data/models/inventory_voucher_model.dart';
import 'package:kho/data/models/order_model.dart';
import 'package:kho/data/models/product_model.dart';
import 'package:kho/data/models/report_model.dart';
import 'package:kho/data/models/user_model.dart';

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

    test('fromMap keeps costPrice as 0 when missing or zero without fabricating 0.78', () {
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

      expect(product.costPrice, 0.0);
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

    test('parses payments ledger, holdExpiresAt and computes remaining debt', () {
      final order = OrderModel.fromMap({
        'id': 88,
        'customerId': 3,
        'orderDate': '2026-12-03T08:00:00Z',
        'status': 'PENDING',
        'totalAmount': 1500000,
        'paidAmount': 900000,
        'holdExpiresAt': '2026-12-04T08:00:00Z',
        'payments': [
          {
            'id': 1,
            'orderId': 88,
            'amount': 500000,
            'paymentMethod': 'Cash',
            'collectedByUsername': 'sales01',
            'createdAt': '2026-12-03T08:05:00Z',
          },
          {
            'id': 2,
            'orderId': 88,
            'amount': 400000,
            'paymentMethod': 'BankTransfer',
            'referenceCode': 'FT26337001',
            'note': 'Đợt 2',
            'collectedByUsername': 'admin',
            'createdAt': '2026-12-03T09:10:00Z',
          },
        ],
      });

      expect(order.holdExpiresAt, '2026-12-04T08:00:00Z');
      expect(order.payments.length, 2);
      expect(order.payments[1].paymentMethod, 'BankTransfer');
      expect(order.payments[1].referenceCode, 'FT26337001');
      expect(order.debtAmount, 600000.0);
      expect(order.isFullyPaid, isFalse);

      final out = order.toMap();
      expect(out['holdExpiresAt'], '2026-12-04T08:00:00Z');
      expect(out['payments'], isA<List>());
      expect((out['payments'] as List).length, 2);
    });

    test('parses OrderReturnModel and adjusts netTotalAmount and debtAmount after returns', () {
      final order = OrderModel.fromMap({
        'id': 91,
        'customerId': 5,
        'orderDate': '2026-12-08T00:00:00Z',
        'status': 'COMPLETED',
        'totalAmount': 250000,
        'returnedAmount': 100000,
        'paidAmount': 50000,
      });

      expect(order.returnedAmount, 100000.0);
      expect(order.netTotalAmount, 150000.0);
      expect(order.debtAmount, 100000.0);

      final ret = OrderReturnModel.fromMap({
        'id': 3,
        'returnCode': 'RET-20261208-AB12CD',
        'orderId': 91,
        'reason': 'Đổi trả lỗi vỏ hộp',
        'totalRefundAmount': 100000,
        'refundedCashAmount': 0,
        'processedByUsername': 'admin',
        'createdAt': '2026-12-08T01:00:00Z',
        'items': [
          {
            'id': 8,
            'orderReturnId': 3,
            'productId': 12,
            'productName': 'Hộp Sữa 1L',
            'productSku': 'MILK-1L',
            'quantity': 2,
            'unitPrice': 50000,
            'restockToInventory': true,
          },
        ],
      });

      expect(ret.returnCode, 'RET-20261208-AB12CD');
      expect(ret.items.length, 1);
      expect(ret.items.first.lineTotal, 100000.0);
      expect(
        const OrderPaymentModel(
          id: 9,
          orderId: 91,
          amount: -50000,
          paymentMethod: 'Refund',
          collectedByUsername: 'admin',
          createdAt: '',
        ).paymentMethodLabel,
        'Hoàn tiền',
      );
    });
  });

  group('OrderPaymentModel JSON serialization', () {
    test('fromJson and toJson round-trip preserves ledger fields and labels', () {
      final rawJson = {
        'id': 12,
        'orderId': 99,
        'amount': 750000.0,
        'paymentMethod': 'BankTransfer',
        'referenceCode': 'VCB-998877',
        'note': 'Thu tiền chuyển khoản đợt 1',
        'collectedByUserId': 5,
        'collectedByUsername': 'ketoan@kho.vn',
        'createdAt': '2026-12-03T10:15:30Z',
      };

      final payment = OrderPaymentModel.fromJson(rawJson);
      expect(payment.id, 12);
      expect(payment.orderId, 99);
      expect(payment.amount, 750000.0);
      expect(payment.paymentMethod, 'BankTransfer');
      expect(payment.paymentMethodLabel, 'Chuyển khoản');
      expect(payment.referenceCode, 'VCB-998877');
      expect(payment.note, 'Thu tiền chuyển khoản đợt 1');
      expect(payment.collectedByUserId, 5);
      expect(payment.collectedByUsername, 'ketoan@kho.vn');
      expect(payment.createdAt, '2026-12-03T10:15:30Z');

      final serialized = payment.toJson();
      expect(serialized['id'], 12);
      expect(serialized['orderId'], 99);
      expect(serialized['amount'], 750000.0);
      expect(serialized['paymentMethod'], 'BankTransfer');
      expect(serialized['referenceCode'], 'VCB-998877');
      expect(serialized['collectedByUsername'], 'ketoan@kho.vn');
      expect(serialized['createdAt'], '2026-12-03T10:15:30Z');

      expect(
        const OrderPaymentModel(
          id: 1,
          orderId: 1,
          amount: 100,
          paymentMethod: 'Card',
          collectedByUsername: 'a',
          createdAt: '',
        ).paymentMethodLabel,
        'Thẻ',
      );
      expect(
        const OrderPaymentModel(
          id: 2,
          orderId: 1,
          amount: 100,
          paymentMethod: 'Cash',
          collectedByUsername: 'a',
          createdAt: '',
        ).paymentMethodLabel,
        'Tiền mặt',
      );
    });
  });

  group('UserModel JSON serialization & isActive', () {
    test('fromMap and toMap preserve isActive true and false', () {
      final activeUser = UserModel.fromMap({
        'id': 1,
        'email': 'manager@kho.vn',
        'name': 'Quản lý Kho',
        'role': 'Manager',
        'isActive': true,
        'createdAt': '2026-12-01T00:00:00Z',
      });
      expect(activeUser.isActive, isTrue);
      expect(activeUser.isAdmin, isFalse);
      expect(activeUser.toMap()['isActive'], isTrue);

      final lockedUser = UserModel.fromMap({
        'id': 2,
        'email': 'locked@kho.vn',
        'name': 'Đã khóa',
        'role': 'SalesStaff',
        'isActive': false,
      });
      expect(lockedUser.isActive, isFalse);
      expect(lockedUser.toMap()['isActive'], isFalse);
    });
  });

  group('ApiConstants security defaults', () {
    test('defaults do not contain hardcoded private LAN IPs', () {
      final privateLanIpRegex = RegExp(
        r'\b(?:10\.\d{1,3}\.\d{1,3}\.\d{1,3}|192\.168\.\d{1,3}\.\d{1,3}|172\.(?:1[6-9]|2\d|3[01])\.\d{1,3}\.\d{1,3})\b',
      );

      final defaults = [
        ApiConstants.defaultBaseUrl,
        ApiConstants.defaultUsbHost,
        ApiConstants.defaultLanHost,
        ApiConstants.host,
        ApiConstants.baseUrl,
      ];

      for (final value in defaults) {
        final uri = Uri.parse(value);
        expect(uri.host, equals('khoxr.runasp.net'));
        expect(uri.scheme, anyOf('https', 'http'));
        expect(privateLanIpRegex.hasMatch(value), isFalse,
            reason: 'Không được hardcode IP LAN riêng trong $value');
      }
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
    test('fromMap handles empty lists and defaults missing COGS to 0 without fabricating 0.78', () {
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
      expect(report.totalCostOfGoodsSold, 0.0);
      expect(report.grossProfit, 10000000.0);
      expect(report.totalInventoryCostValue, 0.0);
      expect(report.lowStockProducts, isEmpty);
      expect(report.dailyRevenueLast7Days, isEmpty);
    });
  });

  group('EmailReportModel JSON parsing', () {
    test('EmailReportConfigModel.fromMap parses schedule, security flags and formattedTime', () {
      final cfg = EmailReportConfigModel.fromMap({
        'id': 3,
        'isEnabled': true,
        'smtpHost': 'smtp.gmail.com',
        'smtpPort': 587,
        'useSsl': true,
        'senderEmail': 'bot@gmail.com',
        'senderName': 'KhoXR Auto',
        'hasAppPassword': true,
        'recipientEmails': 'ceo@kho.vn, ops@kho.vn',
        'scheduleFrequency': 'Weekly',
        'sendHourLocal': 8,
        'sendMinuteLocal': 5,
        'timeZoneId': 'Asia/Ho_Chi_Minh',
        'includeAiExecutiveSummary': true,
        'lastSentDateLocal': '2026-12-08',
        'lastSentAtUtc': '2026-12-08T01:05:00Z',
        'lastRunStatus': 'Success',
        'lastRunMessage': 'Đã gửi thành công tới 2 người nhận.',
        'updatedAtUtc': '2026-12-08T01:05:00Z',
        'canEditSmtpCredentials': false,
      });

      expect(cfg.id, 3);
      expect(cfg.isEnabled, isTrue);
      expect(cfg.hasAppPassword, isTrue);
      expect(cfg.canEditSmtpCredentials, isFalse);
      expect(cfg.scheduleFrequency, 'Weekly');
      expect(cfg.formattedTime, '08:05');
      expect(cfg.lastRunStatus, 'Success');
      expect(cfg.lastSentAtUtc, isNotNull);
    });

    test('EmailReportLogModel and SendEmailReportNowResultModel parse cleanly', () {
      final log = EmailReportLogModel.fromMap({
        'id': 21,
        'triggerType': 'Scheduled',
        'recipients': 'ceo@kho.vn',
        'subject': '[KhoXR] Báo cáo Ngày 08/12/2026',
        'usedAiSummary': true,
        'isSuccess': false,
        'errorSummary': 'Xác thực SMTP thất bại.',
        'createdAtUtc': '2026-12-08T14:00:00Z',
      });

      expect(log.id, 21);
      expect(log.triggerType, 'Scheduled');
      expect(log.usedAiSummary, isTrue);
      expect(log.isSuccess, isFalse);
      expect(log.errorSummary, 'Xác thực SMTP thất bại.');
      expect(log.createdAtUtc, isNotNull);

      final sendRes = SendEmailReportNowResultModel.fromMap({
        'success': true,
        'message': 'Đã gửi thành công',
        'subject': '[KhoXR] Test',
        'recipients': 'ceo@kho.vn',
        'usedAiSummary': true,
        'modelUsed': 'gemini-3.5-flash',
        'sentAtUtc': '2026-12-08T14:05:00Z',
        'logId': 22,
      });

      expect(sendRes.success, isTrue);
      expect(sendRes.modelUsed, 'gemini-3.5-flash');
      expect(sendRes.logId, 22);
      expect(sendRes.sentAtUtc, isNotNull);
    });
  });

  group('FacebookPostModel JSON parsing', () {
    test('FacebookPageConfigModel parses schedule, token flag and credentials permission', () {
      final cfg = FacebookPageConfigModel.fromMap({
        'id': 2,
        'isAutoPostEnabled': true,
        'graphApiVersion': 'v22.0',
        'pageId': '109876543210987',
        'pageName': 'KhoXR Store',
        'hasPageAccessToken': true,
        'autoPostTriggerType': 'NearExpiry',
        'scheduleHourLocal': 9,
        'scheduleMinuteLocal': 5,
        'timeZoneId': 'Asia/Ho_Chi_Minh',
        'defaultCallToAction': 'Inbox ngay!',
        'lastAutoPostDateLocal': '2026-12-09',
        'lastRunStatus': 'Success',
        'lastRunMessage': 'Đã đăng thành công',
        'canEditPageCredentials': false,
      });

      expect(cfg.id, 2);
      expect(cfg.isAutoPostEnabled, isTrue);
      expect(cfg.pageId, '109876543210987');
      expect(cfg.pageName, 'KhoXR Store');
      expect(cfg.hasPageAccessToken, isTrue);
      expect(cfg.formattedTime, '09:05');
      expect(cfg.canEditPageCredentials, isFalse);
    });

    test('FacebookPostDraftModel and PublishFacebookPostResultModel parse cleanly', () {
      final draft = FacebookPostDraftModel.fromMap({
        'productId': 12,
        'productName': 'Sữa tươi hữu cơ',
        'campaignGoal': 'Xả hàng cận hạn',
        'caption': '🔥 Deal sốc hôm nay!',
        'usedAi': true,
        'modelUsed': 'gemini-3.5-flash',
        'hasProductImage': true,
        'imageUrl': '/uploads/products/milk.jpg',
      });

      expect(draft.productId, 12);
      expect(draft.usedAi, isTrue);
      expect(draft.hasProductImage, isTrue);

      final pub = PublishFacebookPostResultModel.fromMap({
        'success': true,
        'message': 'Đã đăng thành công',
        'facebookPostId': '109876_555666',
        'hasPhoto': true,
        'usedAi': true,
        'modelUsed': 'gemini-3.5-flash',
        'caption': '🔥 Deal sốc hôm nay!',
        'publishedAtUtc': '2026-12-09T03:00:00Z',
        'logId': 44,
      });

      expect(pub.success, isTrue);
      expect(pub.facebookPostId, '109876_555666');
      expect(pub.hasPhoto, isTrue);
      expect(pub.logId, 44);
      expect(pub.publishedAtUtc, isNotNull);
    });

    test('Messenger AI Bot config, conversation, message log and simulate models parse cleanly', () {
      final cfg = FacebookPageConfigModel.fromMap({
        'id': 1,
        'pageId': '1611658945360197',
        'hasPageAccessToken': true,
        'isMessengerBotEnabled': true,
        'hasWebhookVerifyToken': true,
        'hasAppSecret': true,
        'messengerOrderHoldMinutes': 90,
        'autoCreateOrderOnCheckoutIntent': true,
        'messengerSalesPolicyNote': 'Freeship đơn từ 500k',
        'webhookPath': '/api/messenger/webhook',
      });

      expect(cfg.isMessengerBotEnabled, isTrue);
      expect(cfg.hasWebhookVerifyToken, isTrue);
      expect(cfg.hasAppSecret, isTrue);
      expect(cfg.messengerOrderHoldMinutes, 90);
      expect(cfg.autoCreateOrderOnCheckoutIntent, isTrue);
      expect(cfg.messengerSalesPolicyNote, 'Freeship đơn từ 500k');
      expect(cfg.webhookPath, '/api/messenger/webhook');

      final conv = MessengerConversationModel.fromMap({
        'id': 15,
        'senderPsid': 'psid_9988',
        'senderName': 'Trần Bình',
        'linkedCustomerId': 42,
        'linkedCustomerName': 'Trần Bình',
        'linkedCustomerPhone': '0909123456',
        'isBotPausedForHuman': true,
        'lastOrderId': 108,
        'lastMessagePreview': 'Cho mình 2 hộp trà',
        'lastMessageAtUtc': '2026-12-10T10:15:00Z',
        'createdAtUtc': '2026-12-10T10:00:00Z',
      });
      expect(conv.id, 15);
      expect(conv.isBotPausedForHuman, isTrue);
      expect(conv.lastOrderId, 108);
      expect(conv.linkedCustomerPhone, '0909123456');

      final msg = MessengerMessageLogModel.fromMap({
        'id': 33,
        'conversationId': 15,
        'facebookMid': 'mid.xyz.1',
        'direction': 'OutboundAi',
        'messageText': 'Shop đã giữ đơn #108',
        'detectedIntent': 'CHECKOUT',
        'createdOrderId': 108,
        'isSuccess': true,
        'createdAtUtc': '2026-12-10T10:16:00Z',
      });
      expect(msg.direction, 'OutboundAi');
      expect(msg.createdOrderId, 108);

      final sim = SimulateMessengerResultModel.fromMap({
        'processed': true,
        'conversationId': 15,
        'senderPsid': 'sim-local',
        'detectedIntent': 'CHECKOUT',
        'replyText': 'Xác nhận đơn #109',
        'createdOrderId': 109,
        'orderTotalAmount': 250000,
        'usedAi': true,
        'modelUsed': 'gemini-3.5-flash',
      });
      expect(sim.processed, isTrue);
      expect(sim.createdOrderId, 109);
      expect(sim.orderTotalAmount, 250000.0);
      expect(sim.usedAi, isTrue);
    });
  });
}
