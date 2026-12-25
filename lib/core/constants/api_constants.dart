import 'package:flutter/foundation.dart';

class ApiConstants {
  static const String _envBaseUrl = String.fromEnvironment('API_BASE_URL');

  // Tạm thời dùng HTTP ở bản debug khi chờ MonsterASP bật HTTPS; bản profile/release luôn bắt buộc HTTPS.
  static const String defaultBaseUrl = _envBaseUrl != ''
      ? _envBaseUrl
      : (kDebugMode ? 'http://khoxr.runasp.net' : 'https://khoxr.runasp.net');

  static const String defaultUsbHost = defaultBaseUrl;
  static const String defaultLanHost = String.fromEnvironment(
    'API_LAN_URL',
    defaultValue: defaultBaseUrl,
  );

  // Máy chủ web mặc định của hệ thống
  static String activeHost = defaultBaseUrl;

  static const String host = defaultBaseUrl;
  static const String baseUrl = '$defaultBaseUrl/api';

  // Auth endpoints
  static const String loginUrl = '$baseUrl/Auth/Login';
  static const String registerUrl = '$baseUrl/Auth/Register';
  static const String googleLoginUrl = '$baseUrl/Auth/GoogleLogin';
  static const String refreshUrl = '$baseUrl/Auth/refresh';
  static const String logoutUrl = '$baseUrl/Auth/Logout';
  static const String currentUserUrl = '$baseUrl/Auth/Me';
  static const String profileUrl = '$baseUrl/Auth/Profile';
  static const String changePasswordUrl = '$baseUrl/Auth/Password';

  // Users endpoint (Admin only)
  static const String usersUrl = '$baseUrl/Users';

  // Reports & Dashboard summary endpoints
  static const String reportsOverviewUrl = '$baseUrl/Reports/Overview';
  static const String dashboardSummaryUrl = '$baseUrl/dashboard/summary';
  static const String emailReportsConfigUrl = '$baseUrl/email-reports/config';
  static const String emailReportsSendNowUrl = '$baseUrl/email-reports/send-now';
  static const String emailReportsLogsUrl = '$baseUrl/email-reports/logs';

  // Facebook Fanpage AI Auto-Posting & Messenger Sales endpoints
  static const String facebookConfigUrl = '$baseUrl/facebook/config';
  static const String facebookVerifyConnectionUrl = '$baseUrl/facebook/verify-connection';
  static const String facebookGenerateDraftUrl = '$baseUrl/facebook/generate-draft';
  static const String facebookPublishUrl = '$baseUrl/facebook/publish';
  static const String facebookLogsUrl = '$baseUrl/facebook/logs';
  static const String messengerConversationsUrl = '$baseUrl/messenger/conversations';
  static const String messengerSimulateUrl = '$baseUrl/messenger/simulate';

  // Server-side Paged endpoints
  static const String productsPagedUrl = '$baseUrl/Products/paged';
  static const String ordersPagedUrl = '$baseUrl/Orders/paged';
  static const String inventoryVouchersPagedUrl = '$baseUrl/InventoryVouchers/paged';
  static const String inventoryTransactionsPagedUrl = '$baseUrl/InventoryTransactions/paged';
  static const String customersPagedUrl = '$baseUrl/Customers/paged';
  static const String suppliersPagedUrl = '$baseUrl/Suppliers/paged';
  static const String auditLogsPagedUrl = '$baseUrl/AuditLogs/paged';

  // AI Chatbot & Gemini API Config endpoints
  static const String chatAskUrl = '$baseUrl/Chat/Ask';
  static const String chatConfigUrl = '$baseUrl/Chat/Config';
  static const String chatTestConnectionUrl = '$baseUrl/Chat/TestConnection';
  static const String chatProductAdvisorUrl = '$baseUrl/chat/product-advisor';
  static const String chatCopilotUrl = '$baseUrl/chat/copilot';
  static const String chatAutofillProductUrl = '$baseUrl/chat/autofill-product';
  static const String chatSuggestRestockDraftUrl = '$baseUrl/chat/suggest-restock-draft';
  static const String chatSuggestOrderUpsellUrl = '$baseUrl/chat/suggest-order-upsell';

  // Upload endpoint
  static const String uploadUrl = '$baseUrl/Upload';

  // Google Sign-In Server Client ID (Web Client ID)
  static const String googleServerClientId = '859134073878-kr4krund30dmhbv4q5oaepjegvt3fgu7.apps.googleusercontent.com';

  /// Chuẩn hóa đường dẫn hình ảnh (local uploads hoặc URL ngoài)
  static String resolveImageUrl(String? url) {
    if (url == null || url.isEmpty) return '';
    final trimmed = url.trim();
    final parsed = Uri.tryParse(trimmed);
    if (parsed != null && parsed.hasScheme) {
      final scheme = parsed.scheme.toLowerCase();
      if (scheme == 'http' && kReleaseMode) return '';
      if (scheme == 'http' || scheme == 'https') return trimmed;
      return '';
    }
    final currentHost = activeHost;
    if (trimmed.startsWith('/')) return '$currentHost$trimmed';
    return '$currentHost/$trimmed';
  }
}
