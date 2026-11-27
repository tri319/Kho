import 'dart:convert';
import '../../core/api/api_client.dart' as http;
import '../../core/constants/api_constants.dart';
import '../models/report_model.dart';

class ReportRepository {
  Future<OverviewReportModel> getOverviewReport() async {
    final response = await http.get(Uri.parse(ApiConstants.reportsOverviewUrl));
    if (response.statusCode == 200) {
      final Map<String, dynamic> data = jsonDecode(response.body);
      return OverviewReportModel.fromMap(data);
    }
    throw Exception('Không thể tải báo cáo từ máy chủ: ${response.body}');
  }
}
