import 'package:flutter_riverpod/flutter_riverpod.dart';
import '../../../core/providers/repository_providers.dart';
import '../../../data/models/dashboard_summary_model.dart';

final dashboardSummaryProvider =
    AsyncNotifierProvider<DashboardSummaryNotifier, DashboardSummaryModel>(
  () => DashboardSummaryNotifier(),
  retry: (retryCount, error) => null,
);

class DashboardSummaryNotifier extends AsyncNotifier<DashboardSummaryModel> {
  @override
  Future<DashboardSummaryModel> build() async {
    return _fetchSummary();
  }

  Future<DashboardSummaryModel> _fetchSummary() async {
    final repo = ref.read(dashboardRepositoryProvider);
    return repo.getSummary();
  }

  /// Làm mới dữ liệu mà vẫn giữ nguyên dữ liệu cũ (previous) trên màn hình
  /// để tránh nháy trắng hay xóa số liệu đang xem khi người dùng kéo RefreshIndicator.
  Future<void> refreshSummary() async {
    final prev = state;
    // ignore: invalid_use_of_internal_member
    state = const AsyncValue<DashboardSummaryModel>.loading().copyWithPrevious(prev);
    try {
      final fresh = await _fetchSummary();
      state = AsyncValue.data(fresh);
    } catch (e, st) {
      // ignore: invalid_use_of_internal_member
      state = AsyncValue<DashboardSummaryModel>.error(e, st).copyWithPrevious(prev);
    }
  }
}
