import 'dart:convert';
import '../../core/api/api_client.dart' as http;
import '../../core/constants/api_constants.dart';
import '../models/email_report_model.dart';
import '../models/report_model.dart';

class ReportRepository {
  String _extractErrorMessage(String body, String fallback) {
    try {
      final decoded = jsonDecode(body);
      if (decoded is Map<String, dynamic> && decoded['message'] != null) {
        return decoded['message'].toString();
      }
    } catch (_) {
      // Ignore invalid JSON body
    }
    return fallback;
  }

  Future<OverviewReportModel> getOverviewReport({
    DateTime? fromDate,
    DateTime? toDate,
  }) async {
    final uri = Uri.parse(ApiConstants.reportsOverviewUrl).replace(
      queryParameters: {
        if (fromDate != null) 'fromDate': fromDate.toIso8601String().split('T').first,
        if (toDate != null) 'toDate': toDate.toIso8601String().split('T').first,
      },
    );
    final response = await http.get(uri);
    if (response.statusCode == 200) {
      final Map<String, dynamic> data = jsonDecode(response.body);
      return OverviewReportModel.fromMap(data);
    }
    throw Exception('Không thể tải báo cáo từ máy chủ: ${response.body}');
  }

  Future<EmailReportConfigModel> getEmailReportConfig() async {
    final uri = Uri.parse(ApiConstants.emailReportsConfigUrl);
    final response = await http.get(uri, timeout: const Duration(seconds: 8));
    if (response.statusCode == 200) {
      final Map<String, dynamic> data = jsonDecode(response.body);
      return EmailReportConfigModel.fromMap(data);
    }
    throw Exception(
      _extractErrorMessage(response.body, 'Không thể tải cấu hình báo cáo Email (${response.statusCode}).'),
    );
  }

  Future<EmailReportConfigModel> updateEmailReportConfig(
    Map<String, dynamic> payload,
  ) async {
    final uri = Uri.parse(ApiConstants.emailReportsConfigUrl);
    final response = await http.put(
      uri,
      body: jsonEncode(payload),
      timeout: const Duration(seconds: 10),
    );
    if (response.statusCode == 200) {
      final Map<String, dynamic> data = jsonDecode(response.body);
      return EmailReportConfigModel.fromMap(data);
    }
    throw Exception(
      _extractErrorMessage(response.body, 'Không thể lưu cấu hình báo cáo Email (${response.statusCode}).'),
    );
  }

  Future<SendEmailReportNowResultModel> sendEmailReportNow({
    String? overrideRecipientEmails,
  }) async {
    final uri = Uri.parse(ApiConstants.emailReportsSendNowUrl);
    final body = <String, dynamic>{};
    if (overrideRecipientEmails != null && overrideRecipientEmails.trim().isNotEmpty) {
      body['overrideRecipientEmails'] = overrideRecipientEmails.trim();
    }

    final response = await http.post(
      uri,
      body: jsonEncode(body),
      timeout: const Duration(seconds: 30),
    );
    if (response.statusCode == 200) {
      final Map<String, dynamic> data = jsonDecode(response.body);
      return SendEmailReportNowResultModel.fromMap(data);
    }
    throw Exception(
      _extractErrorMessage(response.body, 'Gửi báo cáo Email thất bại (${response.statusCode}).'),
    );
  }

  Future<List<EmailReportLogModel>> getEmailReportLogs({int limit = 10}) async {
    final uri = Uri.parse(ApiConstants.emailReportsLogsUrl).replace(
      queryParameters: {'limit': '$limit'},
    );
    final response = await http.get(uri, timeout: const Duration(seconds: 8));
    if (response.statusCode == 200) {
      final List<dynamic> list = jsonDecode(response.body);
      return list
          .map((item) => EmailReportLogModel.fromMap(item as Map<String, dynamic>))
          .toList();
    }
    throw Exception(
      _extractErrorMessage(response.body, 'Không thể tải lịch sử gửi Email (${response.statusCode}).'),
    );
  }
}
