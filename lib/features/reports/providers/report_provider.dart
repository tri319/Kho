import 'package:flutter_riverpod/flutter_riverpod.dart';
import '../../../core/providers/repository_providers.dart';
import '../../../data/models/report_model.dart';

class ReportNotifier extends AsyncNotifier<OverviewReportModel> {
  @override
  Future<OverviewReportModel> build() async {
    return ref.read(reportRepositoryProvider).getOverviewReport();
  }

  Future<void> refresh({DateTime? fromDate, DateTime? toDate}) async {
    state = const AsyncLoading();
    state = AsyncData(
      await ref.read(reportRepositoryProvider).getOverviewReport(
            fromDate: fromDate,
            toDate: toDate,
          ),
    );
  }
}

final reportProvider = AsyncNotifierProvider<ReportNotifier, OverviewReportModel>(() {
  return ReportNotifier();
});
