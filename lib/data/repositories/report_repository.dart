import 'dart:convert';
import '../../core/api/api_client.dart' as http;
import '../../core/constants/api_constants.dart';
import '../models/report_model.dart';

class ReportRepository {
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
}
