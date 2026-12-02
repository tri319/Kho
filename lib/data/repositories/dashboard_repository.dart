import 'dart:convert';
import '../../core/api/api_client.dart' as http;
import '../../core/constants/api_constants.dart';
import '../models/dashboard_summary_model.dart';

class DashboardRepository {
  Future<DashboardSummaryModel> getSummary({
    DateTime? fromDate,
    DateTime? toDate,
  }) async {
    final query = <String, String>{};
    if (fromDate != null) {
      query['fromDate'] = fromDate.toIso8601String().split('T').first;
    }
    if (toDate != null) {
      query['toDate'] = toDate.toIso8601String().split('T').first;
    }

    final uri = Uri.parse(ApiConstants.dashboardSummaryUrl).replace(
      queryParameters: query.isEmpty ? null : query,
    );
    final response = await http.get(uri);
    if (response.statusCode == 200) {
      final Map<String, dynamic> data = jsonDecode(response.body) as Map<String, dynamic>;
      return DashboardSummaryModel.fromMap(data);
    }
    throw Exception('Không thể tải dữ liệu tổng quan (${response.statusCode}): ${response.body}');
  }
}
