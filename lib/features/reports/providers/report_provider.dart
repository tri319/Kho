import 'package:flutter_riverpod/flutter_riverpod.dart';
import '../../../core/providers/repository_providers.dart';
import '../../../data/models/email_report_model.dart';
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

class EmailReportConfigState {
  final EmailReportConfigModel? config;
  final List<EmailReportLogModel> logs;
  final bool isLoading;
  final bool isSaving;
  final bool isSending;
  final String? errorMessage;

  const EmailReportConfigState({
    this.config,
    this.logs = const [],
    this.isLoading = false,
    this.isSaving = false,
    this.isSending = false,
    this.errorMessage,
  });

  EmailReportConfigState copyWith({
    EmailReportConfigModel? config,
    List<EmailReportLogModel>? logs,
    bool? isLoading,
    bool? isSaving,
    bool? isSending,
    String? errorMessage,
    bool clearError = false,
  }) {
    return EmailReportConfigState(
      config: config ?? this.config,
      logs: logs ?? this.logs,
      isLoading: isLoading ?? this.isLoading,
      isSaving: isSaving ?? this.isSaving,
      isSending: isSending ?? this.isSending,
      errorMessage: clearError ? null : (errorMessage ?? this.errorMessage),
    );
  }
}

class EmailReportNotifier extends Notifier<EmailReportConfigState> {
  @override
  EmailReportConfigState build() {
    return const EmailReportConfigState();
  }

  Future<void> load({bool silent = false}) async {
    if (!silent) {
      state = state.copyWith(isLoading: true, clearError: true);
    }
    try {
      final repo = ref.read(reportRepositoryProvider);
      final results = await Future.wait([
        repo.getEmailReportConfig(),
        repo.getEmailReportLogs(limit: 10),
      ]);
      state = state.copyWith(
        config: results[0] as EmailReportConfigModel,
        logs: results[1] as List<EmailReportLogModel>,
        isLoading: false,
        clearError: true,
      );
    } catch (e) {
      state = state.copyWith(
        isLoading: false,
        errorMessage: e.toString().replaceFirst('Exception: ', ''),
      );
    }
  }

  Future<EmailReportConfigModel> saveConfig(Map<String, dynamic> payload) async {
    state = state.copyWith(isSaving: true, clearError: true);
    try {
      final repo = ref.read(reportRepositoryProvider);
      final updated = await repo.updateEmailReportConfig(payload);
      state = state.copyWith(config: updated, isSaving: false);
      return updated;
    } catch (e) {
      final msg = e.toString().replaceFirst('Exception: ', '');
      state = state.copyWith(isSaving: false, errorMessage: msg);
      rethrow;
    }
  }

  Future<SendEmailReportNowResultModel> sendNow({String? overrideRecipientEmails}) async {
    state = state.copyWith(isSending: true, clearError: true);
    try {
      final repo = ref.read(reportRepositoryProvider);
      final result = await repo.sendEmailReportNow(
        overrideRecipientEmails: overrideRecipientEmails,
      );
      await load(silent: true);
      state = state.copyWith(isSending: false);
      return result;
    } catch (e) {
      final msg = e.toString().replaceFirst('Exception: ', '');
      await load(silent: true);
      state = state.copyWith(isSending: false, errorMessage: msg);
      rethrow;
    }
  }
}

final emailReportProvider = NotifierProvider<EmailReportNotifier, EmailReportConfigState>(() {
  return EmailReportNotifier();
});
