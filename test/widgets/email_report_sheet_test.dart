import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:google_fonts/google_fonts.dart';
import 'package:kho/core/providers/repository_providers.dart';
import 'package:kho/core/widgets/ai_and_automation_hub_sheet.dart';
import 'package:kho/core/widgets/navigation/glass_nav_drawer.dart';
import 'package:kho/data/models/email_report_model.dart';
import 'package:kho/data/models/facebook_post_model.dart';
import 'package:kho/data/models/product_model.dart';
import 'package:kho/data/models/report_model.dart';
import 'package:kho/data/repositories/chat_repository.dart';
import 'package:kho/data/repositories/facebook_repository.dart';
import 'package:kho/data/repositories/report_repository.dart';
import 'package:kho/features/auth/providers/auth_provider.dart';
import 'package:kho/features/products/widgets/product_card.dart';
import 'package:kho/features/products/widgets/product_facebook_post_sheet.dart';
import 'package:kho/features/reports/screens/reports_screen.dart';
import 'package:kho/features/reports/widgets/email_report_config_sheet.dart';
import 'package:intl/intl.dart';
import 'package:shared_preferences/shared_preferences.dart';

class _FakeAuthNotifier extends AuthNotifier {
  final AuthState _initial;
  _FakeAuthNotifier(this._initial);

  @override
  AuthState build() => _initial;
}

class _FakeChatRepository extends ChatRepository {
  Map<String, dynamic> configData;
  int testCalls = 0;
  int updateCalls = 0;

  _FakeChatRepository({
    Map<String, dynamic>? initialConfig,
  }) : configData = initialConfig ??
            {
              'providerName': 'Gemini',
              'hasApiKey': true,
              'maskedApiKey': 'AIzaSy***9988',
              'modelName': 'gemini-3.5-flash',
              'isEnabled': true,
              'systemPrompt': 'Bạn là Trợ lý KhoXR',
              'isAdmin': true,
            };

  @override
  Future<Map<String, dynamic>?> getConfig() async => configData;

  @override
  Future<Map<String, dynamic>> testConnection({
    String? apiKey,
    required String modelName,
    bool pingGenerate = true,
  }) async {
    testCalls++;
    return {
      'ok': true,
      'message': 'Kết nối API Gemini thành công! (25ms)',
    };
  }

  @override
  Future<Map<String, dynamic>> updateConfig({
    required bool isEnabled,
    String? apiKey,
    required String modelName,
    String? systemPrompt,
  }) async {
    updateCalls++;
    configData = {
      ...configData,
      'isEnabled': isEnabled,
      'modelName': modelName,
      'systemPrompt': systemPrompt ?? '',
      if (apiKey != null && apiKey.isNotEmpty) 'maskedApiKey': 'AIzaSy***NEW1',
    };
    return {'ok': true, 'message': 'Đã lưu cấu hình API Gemini!'};
  }
}

class _FakeReportRepository extends ReportRepository {
  EmailReportConfigModel config;
  List<EmailReportLogModel> logs;
  int sendNowCallCount = 0;
  String? lastOverrideRecipients;
  Map<String, dynamic>? lastSavedPayload;

  _FakeReportRepository({
    required this.config,
    required this.logs,
  });

  @override
  Future<OverviewReportModel> getOverviewReport({
    DateTime? fromDate,
    DateTime? toDate,
  }) async {
    return OverviewReportModel(
      totalRevenue: 15000000,
      totalCostOfGoodsSold: 10000000,
      grossProfit: 5000000,
      profitMargin: 33.3,
      totalOrders: 12,
      completedOrders: 10,
      pendingOrders: 2,
      totalProducts: 45,
      totalCustomers: 18,
      totalStockQuantity: 320,
      totalInventoryValue: 85000000,
      totalInventoryCostValue: 62000000,
      totalCustomerDebt: 1200000,
      debtOrdersCount: 2,
      lowStockProducts: [
        LowStockItemModel(
          id: 1,
          sku: 'SKU-01',
          name: 'Cà phê Arabica',
          stockQuantity: 2,
          minStockLevel: 10,
          price: 180000,
        ),
      ],
      topSellingProducts: [
        TopSellingItemModel(
          productId: 1,
          productName: 'Cà phê Arabica',
          productSku: 'SKU-01',
          totalSold: 30,
          totalRevenue: 5400000,
        ),
      ],
      dailyRevenueLast7Days: [
        DailyRevenueModel(
          date: '08/12',
          dayOfWeek: 'T3',
          revenue: 3500000,
          orderCount: 4,
        ),
      ],
    );
  }

  @override
  Future<EmailReportConfigModel> getEmailReportConfig() async => config;

  @override
  Future<EmailReportConfigModel> updateEmailReportConfig(
    Map<String, dynamic> payload,
  ) async {
    lastSavedPayload = payload;
    config = EmailReportConfigModel(
      id: config.id,
      isEnabled: payload['isEnabled'] as bool? ?? config.isEnabled,
      smtpHost: payload['smtpHost'] as String? ?? config.smtpHost,
      smtpPort: payload['smtpPort'] as int? ?? config.smtpPort,
      useSsl: payload['useSsl'] as bool? ?? config.useSsl,
      senderEmail: payload['senderEmail'] as String? ?? config.senderEmail,
      senderName: payload['senderName'] as String? ?? config.senderName,
      hasAppPassword: config.hasAppPassword ||
          ((payload['appPassword'] as String?)?.trim().isNotEmpty ?? false),
      recipientEmails:
          payload['recipientEmails'] as String? ?? config.recipientEmails,
      scheduleFrequency:
          payload['scheduleFrequency'] as String? ?? config.scheduleFrequency,
      sendHourLocal: payload['sendHourLocal'] as int? ?? config.sendHourLocal,
      sendMinuteLocal:
          payload['sendMinuteLocal'] as int? ?? config.sendMinuteLocal,
      timeZoneId: payload['timeZoneId'] as String? ?? config.timeZoneId,
      includeAiExecutiveSummary:
          payload['includeAiExecutiveSummary'] as bool? ??
              config.includeAiExecutiveSummary,
      lastRunStatus: config.lastRunStatus,
      lastRunMessage: config.lastRunMessage,
      canEditSmtpCredentials: config.canEditSmtpCredentials,
    );
    return config;
  }

  @override
  Future<SendEmailReportNowResultModel> sendEmailReportNow({
    String? overrideRecipientEmails,
  }) async {
    sendNowCallCount++;
    lastOverrideRecipients = overrideRecipientEmails;
    final nextLog = EmailReportLogModel(
      id: 99,
      triggerType: 'ManualTest',
      recipients: overrideRecipientEmails ?? config.recipientEmails,
      subject: '[KhoXR] Báo cáo Ngày 09/12/2026',
      usedAiSummary: config.includeAiExecutiveSummary,
      isSuccess: true,
      createdAtUtc: DateTime.utc(2026, 12, 9, 1, 0),
    );
    logs = [nextLog, ...logs];
    config = EmailReportConfigModel(
      id: config.id,
      isEnabled: config.isEnabled,
      senderEmail: config.senderEmail,
      senderName: config.senderName,
      hasAppPassword: config.hasAppPassword,
      recipientEmails: config.recipientEmails,
      scheduleFrequency: config.scheduleFrequency,
      sendHourLocal: config.sendHourLocal,
      sendMinuteLocal: config.sendMinuteLocal,
      includeAiExecutiveSummary: config.includeAiExecutiveSummary,
      lastRunStatus: 'Success',
      lastRunMessage: 'Đã gửi báo cáo thành công tới 1 người nhận.',
      canEditSmtpCredentials: config.canEditSmtpCredentials,
    );

    return SendEmailReportNowResultModel(
      success: true,
      message: 'Đã gửi báo cáo thành công tới 1 người nhận.',
      subject: nextLog.subject,
      recipients: nextLog.recipients,
      usedAiSummary: nextLog.usedAiSummary,
      modelUsed: 'gemini-3.5-flash',
      logId: 99,
    );
  }

  @override
  Future<List<EmailReportLogModel>> getEmailReportLogs({int limit = 10}) async {
    return logs.take(limit).toList();
  }
}

class _FakeFacebookRepository extends FacebookRepository {
  FacebookPageConfigModel config;
  List<FacebookPostLogModel> logs;
  List<MessengerConversationModel> conversations;
  int verifyCalls = 0;
  int draftCalls = 0;
  int publishCalls = 0;
  int toggleBotCalls = 0;
  int simulateCalls = 0;
  String? lastPublishedCaption;
  bool? lastAttachPhoto;
  Map<String, dynamic>? lastUpdatedPayload;

  _FakeFacebookRepository({
    FacebookPageConfigModel? initialConfig,
    List<FacebookPostLogModel>? initialLogs,
    List<MessengerConversationModel>? initialConversations,
  })  : config = initialConfig ??
            const FacebookPageConfigModel(
              id: 1,
              isAutoPostEnabled: true,
              graphApiVersion: 'v22.0',
              pageId: '109876543210987',
              pageName: 'KhoXR Official Store',
              hasPageAccessToken: true,
              autoPostTriggerType: 'NearExpiryAndNew',
              scheduleHourLocal: 10,
              scheduleMinuteLocal: 0,
              defaultCallToAction: 'Inbox ngay để giữ hàng!',
              canEditPageCredentials: true,
              isMessengerBotEnabled: true,
              hasWebhookVerifyToken: true,
              hasAppSecret: true,
              messengerOrderHoldMinutes: 120,
              autoCreateOrderOnCheckoutIntent: true,
              messengerSalesPolicyNote: 'Freeship đơn từ 500k',
              webhookPath: '/api/messenger/webhook',
            ),
        logs = initialLogs ??
            [
              FacebookPostLogModel(
                id: 1,
                productId: 5,
                productName: 'Sữa tươi Meiji',
                triggerType: 'ScheduledAutoPost',
                caption: '🔥 Xả kho giá tốt!',
                hasPhoto: true,
                facebookPostId: '109876543210987_777',
                isSuccess: true,
                createdAtUtc: DateTime.utc(2026, 12, 9, 3, 0),
              ),
            ],
        conversations = initialConversations ??
            [
              MessengerConversationModel(
                id: 1,
                senderPsid: 'psid_888',
                senderName: 'Nguyễn Văn Khách',
                linkedCustomerId: 10,
                linkedCustomerName: 'Nguyễn Văn Khách',
                linkedCustomerPhone: '0909123456',
                isBotPausedForHuman: false,
                lastOrderId: 77,
                lastMessagePreview: 'Cho mình đặt 1 gói cà phê nhé!',
                lastMessageAtUtc: DateTime.utc(2026, 12, 10, 9, 0),
                createdAtUtc: DateTime.utc(2026, 12, 10, 8, 50),
              ),
            ];

  @override
  Future<FacebookPageConfigModel> getConfig() async => config;

  @override
  Future<FacebookPageConfigModel> updateConfig(
    Map<String, dynamic> payload,
  ) async {
    lastUpdatedPayload = payload;
    config = FacebookPageConfigModel(
      id: config.id,
      isAutoPostEnabled:
          payload['isAutoPostEnabled'] as bool? ?? config.isAutoPostEnabled,
      graphApiVersion:
          payload['graphApiVersion'] as String? ?? config.graphApiVersion,
      pageId: payload['pageId'] as String? ?? config.pageId,
      pageName: payload['pageName'] as String? ?? config.pageName,
      hasPageAccessToken: config.hasPageAccessToken ||
          ((payload['pageAccessToken'] as String?)?.trim().isNotEmpty ?? false),
      autoPostTriggerType:
          payload['autoPostTriggerType'] as String? ??
              config.autoPostTriggerType,
      scheduleHourLocal:
          payload['scheduleHourLocal'] as int? ?? config.scheduleHourLocal,
      scheduleMinuteLocal:
          payload['scheduleMinuteLocal'] as int? ?? config.scheduleMinuteLocal,
      defaultCallToAction:
          payload['defaultCallToAction'] as String? ??
              config.defaultCallToAction,
      canEditPageCredentials: config.canEditPageCredentials,
      isMessengerBotEnabled:
          payload['isMessengerBotEnabled'] as bool? ??
              config.isMessengerBotEnabled,
      hasWebhookVerifyToken: config.hasWebhookVerifyToken ||
          ((payload['webhookVerifyToken'] as String?)?.trim().isNotEmpty ??
              false),
      hasAppSecret: config.hasAppSecret ||
          ((payload['appSecret'] as String?)?.trim().isNotEmpty ?? false),
      messengerOrderHoldMinutes:
          payload['messengerOrderHoldMinutes'] as int? ??
              config.messengerOrderHoldMinutes,
      autoCreateOrderOnCheckoutIntent:
          payload['autoCreateOrderOnCheckoutIntent'] as bool? ??
              config.autoCreateOrderOnCheckoutIntent,
      messengerSalesPolicyNote:
          payload['messengerSalesPolicyNote'] as String? ??
              config.messengerSalesPolicyNote,
      webhookPath: config.webhookPath,
    );
    return config;
  }

  @override
  Future<VerifyFacebookConnectionResultModel> verifyConnection({
    String? graphApiVersion,
    String? pageId,
    String? pageAccessToken,
  }) async {
    verifyCalls++;
    final upgraded = (pageAccessToken ?? '').startsWith('USER_TOKEN_');
    return VerifyFacebookConnectionResultModel(
      success: true,
      pageId: pageId ?? config.pageId,
      pageName: config.pageName ?? 'KhoXR Official Store',
      tokenAutoUpgraded: upgraded,
      message: upgraded
          ? 'Đã tự quy đổi sang Page Access Token chính thức!'
          : 'Đã kết nối Fanpage "${config.pageName}" thành công.',
    );
  }

  @override
  Future<FacebookPostDraftModel> generateDraft({
    required int productId,
    String? campaignGoal,
  }) async {
    draftCalls++;
    return FacebookPostDraftModel(
      productId: productId,
      productName: 'Trà Ô Long Nhật Bản',
      campaignGoal: campaignGoal ?? 'Xả hàng cận hạn',
      caption: '🔥 DEAL HỜI: Trà Ô Long Nhật Bản chỉ 45.000đ!\n#KhoXR',
      usedAi: true,
      modelUsed: 'gemini-3.5-flash',
      hasProductImage: true,
    );
  }

  @override
  Future<PublishFacebookPostResultModel> publishPost({
    required int productId,
    String? customCaption,
    bool attachPhoto = true,
    String? campaignGoal,
  }) async {
    publishCalls++;
    lastPublishedCaption = customCaption;
    lastAttachPhoto = attachPhoto;
    return PublishFacebookPostResultModel(
      success: true,
      message: 'Đã đăng bài lên Fanpage Facebook thành công!',
      facebookPostId: '109876543210987_888999',
      hasPhoto: attachPhoto,
      usedAi: false,
      modelUsed: 'ManualEdit',
      caption: customCaption ?? '',
      publishedAtUtc: DateTime.utc(2026, 12, 9, 4, 0),
      logId: 2,
    );
  }

  @override
  Future<List<FacebookPostLogModel>> getLogs({int limit = 10}) async =>
      logs.take(limit).toList();

  @override
  Future<List<MessengerConversationModel>> getMessengerConversations({
    int limit = 20,
  }) async =>
      conversations.take(limit).toList();

  @override
  Future<List<MessengerMessageLogModel>> getMessengerConversationMessages(
    int conversationId, {
    int limit = 50,
  }) async =>
      [
        MessengerMessageLogModel(
          id: 1,
          conversationId: conversationId,
          direction: 'Inbound',
          messageText: 'Cho mình đặt 1 gói cà phê nhé!',
          detectedIntent: 'CHECKOUT',
          createdOrderId: 77,
          createdAtUtc: DateTime.utc(2026, 12, 10, 9, 0),
        ),
      ];

  @override
  Future<ToggleMessengerBotResultModel> toggleMessengerConversationBot({
    required int conversationId,
    bool? isPaused,
  }) async {
    toggleBotCalls++;
    var nextPaused = isPaused ?? true;
    conversations = conversations.map((c) {
      if (c.id != conversationId) return c;
      nextPaused = isPaused ?? !c.isBotPausedForHuman;
      return MessengerConversationModel(
        id: c.id,
        senderPsid: c.senderPsid,
        senderName: c.senderName,
        linkedCustomerId: c.linkedCustomerId,
        linkedCustomerName: c.linkedCustomerName,
        linkedCustomerPhone: c.linkedCustomerPhone,
        isBotPausedForHuman: nextPaused,
        lastOrderId: c.lastOrderId,
        lastMessagePreview: c.lastMessagePreview,
        lastMessageAtUtc: c.lastMessageAtUtc,
        createdAtUtc: c.createdAtUtc,
      );
    }).toList();

    return ToggleMessengerBotResultModel(
      conversationId: conversationId,
      isBotPausedForHuman: nextPaused,
      message: nextPaused
          ? 'Đã tạm dừng AI cho hội thoại.'
          : 'Đã bật lại AI cho hội thoại.',
    );
  }

  @override
  Future<SimulateMessengerResultModel> simulateMessenger({
    String? senderPsid,
    String? senderName,
    required String messageText,
  }) async {
    simulateCalls++;
    return const SimulateMessengerResultModel(
      processed: true,
      conversationId: 1,
      senderPsid: 'flutter-sim-01',
      detectedIntent: 'CHECKOUT',
      replyText: 'Shop đã giữ đơn #88 cho bạn trong 120 phút!',
      createdOrderId: 88,
      orderTotalAmount: 150000,
      usedAi: true,
      modelUsed: 'gemini-3.5-flash',
    );
  }
}

void main() {
  setUpAll(() {
    GoogleFonts.config.allowRuntimeFetching = false;
  });

  EmailReportConfigModel sampleConfig({bool canEditSmtp = true}) {
    return EmailReportConfigModel(
      id: 1,
      isEnabled: true,
      senderEmail: 'mailer.khoxr@gmail.com',
      senderName: 'KhoXR Báo Cáo Tự Động',
      hasAppPassword: true,
      recipientEmails: 'ceo@kho.vn, ops@kho.vn',
      scheduleFrequency: 'Daily',
      sendHourLocal: 21,
      sendMinuteLocal: 30,
      includeAiExecutiveSummary: true,
      lastRunStatus: 'Success',
      lastRunMessage: 'Đã gửi thành công lúc 21:30 hôm qua.',
      canEditSmtpCredentials: canEditSmtp,
    );
  }

  List<EmailReportLogModel> sampleLogs() {
    return [
      EmailReportLogModel(
        id: 10,
        triggerType: 'Scheduled',
        recipients: 'ceo@kho.vn',
        subject: '[KhoXR] Báo cáo Kinh doanh Ngày 08/12/2026',
        usedAiSummary: true,
        isSuccess: true,
        createdAtUtc: DateTime.utc(2026, 12, 8, 14, 30),
      ),
    ];
  }

  testWidgets(
      'Admin sees saved config, encrypted password badge, unlocked SMTP fields, and can tap Gửi báo cáo ngay on 360x800',
      (tester) async {
    SharedPreferences.setMockInitialValues({});
    tester.view.physicalSize = const Size(360, 800);
    tester.view.devicePixelRatio = 1.0;
    addTearDown(() {
      tester.view.resetPhysicalSize();
      tester.view.resetDevicePixelRatio();
    });

    final fakeRepo = _FakeReportRepository(
      config: sampleConfig(canEditSmtp: true),
      logs: sampleLogs(),
    );

    await tester.pumpWidget(
      ProviderScope(
        overrides: [
          reportRepositoryProvider.overrideWithValue(fakeRepo),
          chatRepositoryProvider.overrideWithValue(_FakeChatRepository()),
          facebookRepositoryProvider.overrideWithValue(_FakeFacebookRepository()),
          authProvider.overrideWith(
            () => _FakeAuthNotifier(
              AuthState(
                isAuthenticated: true,
                user: {'id': 1, 'role': 'Admin', 'email': 'admin@kho.vn'},
              ),
            ),
          ),
        ],
        child: const MaterialApp(
          home: Scaffold(
            body: EmailReportConfigSheet(),
          ),
        ),
      ),
    );
    await tester.pumpAndSettle();

    expect(find.text('Trung tâm Cấu hình AI & Tự động hóa'), findsOneWidget);
    expect(find.text('2. Báo cáo Email'), findsOneWidget);
    expect(find.text('Đã lưu mật khẩu mã hóa'), findsOneWidget);
    expect(find.text('Giờ gửi 21:30'), findsOneWidget);
    expect(find.text('[KhoXR] Báo cáo Kinh doanh Ngày 08/12/2026'), findsOneWidget);

    final senderField = tester.widget<TextField>(
      find.byKey(const Key('email_rep_sender_email_field')),
    );
    final passField = tester.widget<TextField>(
      find.byKey(const Key('email_rep_app_password_field')),
    );
    expect(senderField.enabled, isTrue);
    expect(senderField.controller?.text, 'mailer.khoxr@gmail.com');
    expect(passField.enabled, isTrue);

    final sendBtnFinder = find.byKey(const Key('email_rep_send_now_btn'));
    await tester.ensureVisible(sendBtnFinder);
    await tester.tap(sendBtnFinder);
    await tester.pumpAndSettle();

    expect(fakeRepo.sendNowCallCount, 1);
    expect(fakeRepo.lastOverrideRecipients, 'ceo@kho.vn, ops@kho.vn');
    expect(find.text('Đã gửi báo cáo thành công tới 1 người nhận.'), findsWidgets);
    expect(tester.takeException(), isNull);
  });

  testWidgets(
      'Manager has SMTP & App Password fields locked but can still trigger Gửi báo cáo ngay',
      (tester) async {
    SharedPreferences.setMockInitialValues({});
    tester.view.physicalSize = const Size(420, 860);
    tester.view.devicePixelRatio = 1.0;
    addTearDown(() {
      tester.view.resetPhysicalSize();
      tester.view.resetDevicePixelRatio();
    });

    final fakeRepo = _FakeReportRepository(
      config: sampleConfig(canEditSmtp: false),
      logs: sampleLogs(),
    );

    await tester.pumpWidget(
      ProviderScope(
        overrides: [
          reportRepositoryProvider.overrideWithValue(fakeRepo),
          chatRepositoryProvider.overrideWithValue(_FakeChatRepository()),
          facebookRepositoryProvider.overrideWithValue(_FakeFacebookRepository()),
          authProvider.overrideWith(
            () => _FakeAuthNotifier(
              AuthState(
                isAuthenticated: true,
                user: {'id': 2, 'role': 'Manager', 'email': 'mgr@kho.vn'},
              ),
            ),
          ),
        ],
        child: const MaterialApp(
          home: Scaffold(
            body: EmailReportConfigSheet(),
          ),
        ),
      ),
    );
    await tester.pumpAndSettle();

    expect(find.textContaining('Vai trò Manager: Chỉ Admin được thay đổi Gmail gửi'), findsOneWidget);

    final senderField = tester.widget<TextField>(
      find.byKey(const Key('email_rep_sender_email_field')),
    );
    final passField = tester.widget<TextField>(
      find.byKey(const Key('email_rep_app_password_field')),
    );
    final recipientsField = tester.widget<TextField>(
      find.byKey(const Key('email_rep_recipients_field')),
    );
    expect(senderField.enabled, isFalse);
    expect(passField.enabled, isFalse);
    expect(recipientsField.enabled, isNot(isFalse));

    final sendBtnFinder = find.byKey(const Key('email_rep_send_now_btn'));
    await tester.ensureVisible(sendBtnFinder);
    await tester.tap(sendBtnFinder);
    await tester.pumpAndSettle();

    expect(fakeRepo.sendNowCallCount, 1);
    expect(tester.takeException(), isNull);
  });

  testWidgets(
      'ReportsScreen shows email automation card for Admin/Manager and hides for Employee without overflow',
      (tester) async {
    SharedPreferences.setMockInitialValues({});
    tester.view.physicalSize = const Size(360, 800);
    tester.view.devicePixelRatio = 1.0;
    addTearDown(() {
      tester.view.resetPhysicalSize();
      tester.view.resetDevicePixelRatio();
    });

    final fakeRepo = _FakeReportRepository(
      config: sampleConfig(canEditSmtp: true),
      logs: sampleLogs(),
    );

    // 1. Employee role -> hidden
    await tester.pumpWidget(
      ProviderScope(
        key: const ValueKey('scope-employee'),
        overrides: [
          reportRepositoryProvider.overrideWithValue(fakeRepo),
          authProvider.overrideWith(
            () => _FakeAuthNotifier(
              AuthState(
                isAuthenticated: true,
                user: {'id': 3, 'role': 'Employee', 'email': 'emp@kho.vn'},
              ),
            ),
          ),
        ],
        child: const MaterialApp(home: ReportsScreen()),
      ),
    );
    await tester.pumpAndSettle();
    expect(find.text('Báo cáo Email tự động (AI + Gmail)'), findsNothing);
    expect(tester.takeException(), isNull);

    // 2. Manager role -> visible and opens AiAndAutomationHubSheet (Email tab)
    await tester.pumpWidget(
      ProviderScope(
        key: const ValueKey('scope-manager'),
        overrides: [
          reportRepositoryProvider.overrideWithValue(fakeRepo),
          chatRepositoryProvider.overrideWithValue(_FakeChatRepository()),
          facebookRepositoryProvider.overrideWithValue(_FakeFacebookRepository()),
          authProvider.overrideWith(
            () => _FakeAuthNotifier(
              AuthState(
                isAuthenticated: true,
                user: {'id': 2, 'role': 'Manager', 'email': 'mgr@kho.vn'},
              ),
            ),
          ),
        ],
        child: const MaterialApp(home: ReportsScreen()),
      ),
    );
    await tester.pumpAndSettle();

    expect(find.text('Báo cáo Email tự động (AI + Gmail)'), findsOneWidget);
    await tester.tap(find.text('Cấu hình'));
    await tester.pumpAndSettle();

    expect(find.byType(AiAndAutomationHubSheet), findsOneWidget);
    expect(find.text('Trung tâm Cấu hình AI & Tự động hóa'), findsOneWidget);
    expect(find.text('Đã lưu mật khẩu mã hóa'), findsOneWidget);
    expect(tester.takeException(), isNull);
  });

  testWidgets(
      'AiAndAutomationHubSheet switches between Gemini API tab and Email tab, tests Gemini API, and hides Email tab for Employee',
      (tester) async {
    SharedPreferences.setMockInitialValues({});
    tester.view.physicalSize = const Size(360, 800);
    tester.view.devicePixelRatio = 1.0;
    addTearDown(() {
      tester.view.resetPhysicalSize();
      tester.view.resetDevicePixelRatio();
    });

    final fakeRepo = _FakeReportRepository(
      config: sampleConfig(canEditSmtp: true),
      logs: sampleLogs(),
    );
    final fakeChatRepo = _FakeChatRepository();
    final fakeFbRepo = _FakeFacebookRepository();

    // 1. Admin sees all 3 tabs, can test Gemini API & switch to Email & Facebook tabs
    await tester.pumpWidget(
      ProviderScope(
        key: const ValueKey('hub-admin'),
        overrides: [
          reportRepositoryProvider.overrideWithValue(fakeRepo),
          chatRepositoryProvider.overrideWithValue(fakeChatRepo),
          facebookRepositoryProvider.overrideWithValue(fakeFbRepo),
          authProvider.overrideWith(
            () => _FakeAuthNotifier(
              AuthState(
                isAuthenticated: true,
                user: {'id': 1, 'role': 'Admin', 'email': 'admin@kho.vn'},
              ),
            ),
          ),
        ],
        child: const MaterialApp(
          home: Scaffold(
            body: AiAndAutomationHubSheet(initialTabIndex: 0),
          ),
        ),
      ),
    );
    await tester.pumpAndSettle();

    expect(find.text('Trung tâm Cấu hình AI & Tự động hóa'), findsOneWidget);
    expect(find.byKey(const Key('hub_tab_gemini')), findsOneWidget);
    expect(find.byKey(const Key('hub_tab_email')), findsOneWidget);
    expect(find.text('Khóa hiện tại: AIzaSy***9988'), findsOneWidget);

    await tester.ensureVisible(find.byKey(const Key('hub_gemini_test_btn')));
    await tester.tap(find.byKey(const Key('hub_gemini_test_btn')));
    await tester.pumpAndSettle();
    expect(fakeChatRepo.testCalls, 1);
    expect(find.textContaining('Kết nối API Gemini thành công'), findsOneWidget);

    // Switch to Tab 2 (Báo cáo Email)
    await tester.tap(find.byKey(const Key('hub_tab_email')));
    await tester.pumpAndSettle();
    expect(find.text('Đã lưu mật khẩu mã hóa'), findsOneWidget);
    expect(tester.takeException(), isNull);

    // Switch to Tab 3 (Fanpage Facebook - Manual publishing mode only)
    await tester.tap(find.byKey(const Key('hub_tab_facebook')));
    await tester.pumpAndSettle();
    expect(find.text('📘 Chế độ đăng bài chủ động'), findsOneWidget);
    expect(find.text('Tự động đăng Fanpage hằng ngày'), findsNothing);
    expect(find.text('Đã lưu Token mã hóa'), findsOneWidget);
    expect(find.text('Sữa tươi Meiji'), findsOneWidget);

    await tester.ensureVisible(find.byKey(const Key('fb_cfg_page_token_field')));
    await tester.enterText(
      find.byKey(const Key('fb_cfg_page_token_field')),
      'USER_TOKEN_TO_UPGRADE',
    );
    await tester.pumpAndSettle();

    await tester.ensureVisible(find.byKey(const Key('fb_cfg_verify_btn')));
    await tester.tap(find.byKey(const Key('fb_cfg_verify_btn')));
    await tester.pumpAndSettle();
    expect(fakeFbRepo.verifyCalls, 1);
    final tokenField = tester.widget<TextField>(
      find.byKey(const Key('fb_cfg_page_token_field')),
    );
    expect(tokenField.controller?.text, isEmpty);
    expect(tester.takeException(), isNull);

    // 2. Employee sees only Tab 1 in read-only mode (Email & Facebook tabs hidden)
    await tester.pumpWidget(
      ProviderScope(
        key: const ValueKey('hub-employee'),
        overrides: [
          reportRepositoryProvider.overrideWithValue(fakeRepo),
          chatRepositoryProvider.overrideWithValue(fakeChatRepo),
          facebookRepositoryProvider.overrideWithValue(fakeFbRepo),
          authProvider.overrideWith(
            () => _FakeAuthNotifier(
              AuthState(
                isAuthenticated: true,
                user: {'id': 3, 'role': 'Employee', 'email': 'emp@kho.vn'},
              ),
            ),
          ),
        ],
        child: const MaterialApp(
          home: Scaffold(
            body: AiAndAutomationHubSheet(initialTabIndex: 1),
          ),
        ),
      ),
    );
    await tester.pumpAndSettle();

    expect(find.byKey(const Key('hub_tab_gemini')), findsOneWidget);
    expect(find.byKey(const Key('hub_tab_email')), findsNothing);
    expect(find.byKey(const Key('hub_tab_facebook')), findsNothing);
    expect(find.byKey(const Key('hub_gemini_save_btn')), findsNothing);
    expect(tester.takeException(), isNull);
  });

  testWidgets(
      'ProductFacebookPostSheet auto-generates AI draft and publishes post cleanly on 360x800',
      (tester) async {
    SharedPreferences.setMockInitialValues({});
    tester.view.physicalSize = const Size(360, 800);
    tester.view.devicePixelRatio = 1.0;
    addTearDown(() {
      tester.view.resetPhysicalSize();
      tester.view.resetDevicePixelRatio();
    });

    final fakeFbRepo = _FakeFacebookRepository();
    final product = ProductModel(
      id: 9,
      sku: 'TEA-009',
      name: 'Trà Ô Long Nhật Bản',
      categoryId: 1,
      price: 45000,
      costPrice: 30000,
      stockQuantity: 25,
      minStockLevel: 5,
      createdAt: DateTime.now().toIso8601String(),
    );

    await tester.pumpWidget(
      ProviderScope(
        overrides: [
          facebookRepositoryProvider.overrideWithValue(fakeFbRepo),
        ],
        child: MaterialApp(
          home: Scaffold(
            body: ProductFacebookPostSheet(product: product),
          ),
        ),
      ),
    );
    await tester.pumpAndSettle();

    expect(find.text('AI Soạn & Đăng Facebook'), findsOneWidget);
    expect(fakeFbRepo.draftCalls, 1);
    expect(find.textContaining('DEAL HỜI'), findsOneWidget);

    await tester.ensureVisible(find.byKey(const Key('fb_post_publish_btn')));
    await tester.tap(find.byKey(const Key('fb_post_publish_btn')));
    await tester.pumpAndSettle();

    expect(fakeFbRepo.publishCalls, 1);
    expect(tester.takeException(), isNull);
  });

  testWidgets(
      'ProductCard renders AI Soạn & Đăng Facebook button for Admin/Manager and hides for Employee on 360x800',
      (tester) async {
    tester.view.physicalSize = const Size(360, 800);
    tester.view.devicePixelRatio = 1.0;
    addTearDown(() {
      tester.view.resetPhysicalSize();
      tester.view.resetDevicePixelRatio();
    });

    final product = ProductModel(
      id: 7,
      sku: 'MILK-07',
      name: 'Sữa tươi hữu cơ',
      categoryId: 1,
      price: 38000,
      costPrice: 28000,
      stockQuantity: 40,
      minStockLevel: 5,
      createdAt: DateTime.now().toIso8601String(),
    );
    final fmt = NumberFormat('#,###', 'vi_VN');

    await tester.pumpWidget(
      MaterialApp(
        home: Scaffold(
          body: ProductCard(
            key: const ValueKey('card-admin'),
            product: product,
            isAdmin: true,
            currencyFormat: fmt,
            onTap: () {},
            onPrintBarcode: () {},
            onDelete: () {},
            onFacebookPost: () {},
          ),
        ),
      ),
    );
    await tester.pumpAndSettle();
    expect(find.text('AI Soạn & Đăng Facebook'), findsOneWidget);
    expect(tester.takeException(), isNull);

    await tester.pumpWidget(
      MaterialApp(
        home: Scaffold(
          body: ProductCard(
            key: const ValueKey('card-emp'),
            product: product,
            isAdmin: false,
            currencyFormat: fmt,
            onTap: () {},
            onPrintBarcode: () {},
            onDelete: () {},
            onFacebookPost: null,
          ),
        ),
      ),
    );
    await tester.pumpAndSettle();
    expect(find.text('AI Soạn & Đăng Facebook'), findsNothing);
    expect(tester.takeException(), isNull);
  });

  testWidgets(
      'GlassNavDrawer shows Cấu hình AI & Tự động hóa for Manager/Admin and hides for Employee',
      (tester) async {
    SharedPreferences.setMockInitialValues({});
    tester.view.physicalSize = const Size(420, 860);
    tester.view.devicePixelRatio = 1.0;
    addTearDown(() {
      tester.view.resetPhysicalSize();
      tester.view.resetDevicePixelRatio();
    });

    Widget buildDrawerForRole(String role, Key key) {
      return ProviderScope(
        key: key,
        overrides: [
          authProvider.overrideWith(
            () => _FakeAuthNotifier(
              AuthState(
                isAuthenticated: true,
                user: {'id': 1, 'role': role, 'email': 'u@kho.vn', 'name': 'User'},
              ),
            ),
          ),
        ],
        child: MaterialApp(
          home: Scaffold(
            body: GlassNavDrawer(
              selectedIndex: 0,
              navLabels: const ['Tổng quan'],
              navIcons: const [Icons.dashboard_rounded],
              onSelectTab: (_) {},
              onServerConnected: () {},
            ),
          ),
        ),
      );
    }

    await tester.pumpWidget(buildDrawerForRole('Manager', const ValueKey('drawer-mgr')));
    await tester.pumpAndSettle();
    expect(find.text('Cấu hình AI & Tự động hóa'), findsOneWidget);
    expect(tester.takeException(), isNull);

    await tester.pumpWidget(buildDrawerForRole('Employee', const ValueKey('drawer-emp')));
    await tester.pumpAndSettle();
    expect(find.text('Cấu hình AI & Tự động hóa'), findsNothing);
    expect(tester.takeException(), isNull);
  });

  testWidgets(
      'AiAndAutomationHubSheet Tab 3 displays Messenger AI Bot config, simulation and conversation toggle on 360x800',
      (tester) async {
    SharedPreferences.setMockInitialValues({});
    tester.view.physicalSize = const Size(360, 800);
    tester.view.devicePixelRatio = 1.0;
    addTearDown(() {
      tester.view.resetPhysicalSize();
      tester.view.resetDevicePixelRatio();
    });

    final fakeFbRepo = _FakeFacebookRepository();

    await tester.pumpWidget(
      ProviderScope(
        overrides: [
          reportRepositoryProvider.overrideWithValue(
            _FakeReportRepository(config: sampleConfig(), logs: sampleLogs()),
          ),
          chatRepositoryProvider.overrideWithValue(_FakeChatRepository()),
          facebookRepositoryProvider.overrideWithValue(fakeFbRepo),
          authProvider.overrideWith(
            () => _FakeAuthNotifier(
              AuthState(
                isAuthenticated: true,
                user: {'id': 1, 'role': 'Admin', 'email': 'admin@kho.vn'},
              ),
            ),
          ),
        ],
        child: const MaterialApp(
          home: Scaffold(
            body: AiAndAutomationHubSheet(initialTabIndex: 2),
          ),
        ),
      ),
    );
    await tester.pumpAndSettle();

    final listScrollable = find.byType(Scrollable).first;
    final messengerHeading = find.text('💬 AI Trợ lý Chốt đơn Messenger');
    await tester.scrollUntilVisible(messengerHeading, 250, scrollable: listScrollable);
    expect(messengerHeading, findsOneWidget);
    expect(find.text('/api/messenger/webhook'), findsOneWidget);
    expect(find.text('Đã lưu Verify Token'), findsOneWidget);

    final convToggleBtn = find.byKey(const Key('msg_conv_toggle_1'));
    await tester.scrollUntilVisible(convToggleBtn, 250, scrollable: listScrollable);
    expect(find.text('Nguyễn Văn Khách'), findsOneWidget);
    expect(find.text('Đơn #77'), findsOneWidget);
    expect(find.text('Tạm dừng AI'), findsOneWidget);

    await tester.tap(convToggleBtn);
    await tester.pumpAndSettle();
    expect(fakeFbRepo.toggleBotCalls, 1);
    expect(find.text('Bật lại AI'), findsOneWidget);

    final simField = find.byKey(const Key('msg_sim_text_field'));
    await tester.scrollUntilVisible(simField, -200, scrollable: listScrollable);
    await tester.enterText(simField, 'Cho mình 1 cà phê giao 12 Nguyễn Huệ SĐT 0909123456');
    final simBtn = find.byKey(const Key('msg_sim_send_btn'));
    await tester.ensureVisible(simBtn);
    await tester.tap(simBtn);
    await tester.pumpAndSettle();

    expect(fakeFbRepo.simulateCalls, 1);
    expect(find.text('✅ Đã chốt đơn #88'), findsOneWidget);
    expect(tester.takeException(), isNull);
  });
}
