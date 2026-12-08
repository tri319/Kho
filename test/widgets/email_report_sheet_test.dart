import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:google_fonts/google_fonts.dart';
import 'package:kho/core/providers/repository_providers.dart';
import 'package:kho/data/models/email_report_model.dart';
import 'package:kho/data/models/report_model.dart';
import 'package:kho/data/repositories/report_repository.dart';
import 'package:kho/features/auth/providers/auth_provider.dart';
import 'package:kho/features/reports/screens/reports_screen.dart';
import 'package:kho/features/reports/widgets/email_report_config_sheet.dart';
import 'package:shared_preferences/shared_preferences.dart';

class _FakeAuthNotifier extends AuthNotifier {
  final AuthState _initial;
  _FakeAuthNotifier(this._initial);

  @override
  AuthState build() => _initial;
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

    expect(find.text('Báo cáo Email tự động (AI + Gmail)'), findsOneWidget);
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

    // 2. Manager role -> visible and opens EmailReportConfigSheet
    await tester.pumpWidget(
      ProviderScope(
        key: const ValueKey('scope-manager'),
        overrides: [
          reportRepositoryProvider.overrideWithValue(fakeRepo),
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

    expect(find.byType(EmailReportConfigSheet), findsOneWidget);
    expect(find.text('Đã lưu mật khẩu mã hóa'), findsOneWidget);
    expect(tester.takeException(), isNull);
  });
}
