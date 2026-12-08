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
  final bool isSubmitting;
  final String? submittingAction; // 'save' | 'send'
  final String? errorMessage;

  const EmailReportConfigState({
    this.config,
    this.logs = const [],
    this.isLoading = false,
    this.isSubmitting = false,
    this.submittingAction,
    this.errorMessage,
  });

  bool get isSaving => isSubmitting && submittingAction == 'save';
  bool get isSending => isSubmitting && submittingAction == 'send';

  EmailReportConfigState copyWith({
    EmailReportConfigModel? config,
    List<EmailReportLogModel>? logs,
    bool? isLoading,
    bool? isSubmitting,
    String? submittingAction,
    bool clearSubmittingAction = false,
    String? errorMessage,
    bool clearError = false,
  }) {
    return EmailReportConfigState(
      config: config ?? this.config,
      logs: logs ?? this.logs,
      isLoading: isLoading ?? this.isLoading,
      isSubmitting: isSubmitting ?? this.isSubmitting,
      submittingAction: clearSubmittingAction
          ? null
          : (submittingAction ?? this.submittingAction),
      errorMessage: clearError ? null : (errorMessage ?? this.errorMessage),
    );
  }
}

class EmailReportNotifier extends Notifier<EmailReportConfigState> {
  @override
  EmailReportConfigState build() {
    return const EmailReportConfigState();
  }

  void clearError() {
    state = state.copyWith(clearError: true);
  }

  Future<EmailReportConfigModel?> getConfig({bool silent = false}) async {
    if (!silent) {
      state = state.copyWith(isLoading: true, clearError: true);
    }
    try {
      final repo = ref.read(reportRepositoryProvider);
      final cfg = await repo.getEmailReportConfig();
      state = state.copyWith(
        config: cfg,
        isLoading: false,
        clearError: true,
      );
      return cfg;
    } catch (e) {
      state = state.copyWith(
        isLoading: false,
        errorMessage: e.toString().replaceFirst('Exception: ', ''),
      );
      return null;
    }
  }

  Future<List<EmailReportLogModel>> getLogs({int limit = 5}) async {
    try {
      final repo = ref.read(reportRepositoryProvider);
      final logs = await repo.getEmailReportLogs(limit: limit);
      state = state.copyWith(logs: logs);
      return logs;
    } catch (e) {
      state = state.copyWith(
        errorMessage: e.toString().replaceFirst('Exception: ', ''),
      );
      return state.logs;
    }
  }

  Future<void> load({bool silent = false, int logLimit = 5}) async {
    if (!silent) {
      state = state.copyWith(isLoading: true, clearError: true);
    }
    try {
      final repo = ref.read(reportRepositoryProvider);
      final results = await Future.wait([
        repo.getEmailReportConfig(),
        repo.getEmailReportLogs(limit: logLimit),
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

  Future<EmailReportConfigModel> updateConfig(Map<String, dynamic> payload) async {
    state = state.copyWith(
      isSubmitting: true,
      submittingAction: 'save',
      clearError: true,
    );
    try {
      final repo = ref.read(reportRepositoryProvider);
      final updated = await repo.updateEmailReportConfig(payload);
      state = state.copyWith(
        config: updated,
        isSubmitting: false,
        clearSubmittingAction: true,
      );
      return updated;
    } catch (e) {
      final msg = e.toString().replaceFirst('Exception: ', '');
      state = state.copyWith(
        isSubmitting: false,
        clearSubmittingAction: true,
        errorMessage: msg,
      );
      rethrow;
    }
  }

  Future<SendEmailReportNowResultModel> sendNow({String? overrideRecipientEmails}) async {
    state = state.copyWith(
      isSubmitting: true,
      submittingAction: 'send',
      clearError: true,
    );
    try {
      final repo = ref.read(reportRepositoryProvider);
      final result = await repo.sendEmailReportNow(
        overrideRecipientEmails: overrideRecipientEmails,
      );
      await load(silent: true);
      state = state.copyWith(
        isSubmitting: false,
        clearSubmittingAction: true,
      );
      return result;
    } catch (e) {
      final msg = e.toString().replaceFirst('Exception: ', '');
      await load(silent: true);
      state = state.copyWith(
        isSubmitting: false,
        clearSubmittingAction: true,
        errorMessage: msg,
      );
      rethrow;
    }
  }
}

final emailReportProvider = NotifierProvider<EmailReportNotifier, EmailReportConfigState>(() {
  return EmailReportNotifier();
});
