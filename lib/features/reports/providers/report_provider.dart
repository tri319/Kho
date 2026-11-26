import 'dart:convert';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import '../../../core/api/api_client.dart' as http;
import '../../../core/constants/api_constants.dart';
import '../../../data/models/report_model.dart';

class ReportNotifier extends AsyncNotifier<OverviewReportModel> {
  @override
  Future<OverviewReportModel> build() async {
    return _fetchOverviewReport();
  }

  Future<OverviewReportModel> _fetchOverviewReport() async {
    final response = await http.get(Uri.parse(ApiConstants.reportsOverviewUrl));
    if (response.statusCode == 200) {
      final Map<String, dynamic> data = jsonDecode(response.body);
      return OverviewReportModel.fromMap(data);
    } else {
      throw Exception('Không thể tải báo cáo từ máy chủ: ${response.body}');
    }
  }

  Future<void> refresh() async {
    state = const AsyncLoading();
    state = AsyncData(await _fetchOverviewReport());
  }
}

final reportProvider = AsyncNotifierProvider<ReportNotifier, OverviewReportModel>(() {
  return ReportNotifier();
});
