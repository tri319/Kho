import 'package:flutter_riverpod/flutter_riverpod.dart';
import '../../../core/providers/repository_providers.dart';
import '../../../data/models/facebook_post_model.dart';

class FacebookConfigState {
  final FacebookPageConfigModel? config;
  final List<FacebookPostLogModel> logs;
  final bool isLoading;
  final bool isSubmitting;
  final String? submittingAction; // 'save' | 'verify' | 'publish'
  final String? errorMessage;
  final VerifyFacebookConnectionResultModel? verifyResult;

  const FacebookConfigState({
    this.config,
    this.logs = const [],
    this.isLoading = false,
    this.isSubmitting = false,
    this.submittingAction,
    this.errorMessage,
    this.verifyResult,
  });

  bool get isSaving => isSubmitting && submittingAction == 'save';
  bool get isVerifying => isSubmitting && submittingAction == 'verify';
  bool get isPublishing => isSubmitting && submittingAction == 'publish';

  FacebookConfigState copyWith({
    FacebookPageConfigModel? config,
    List<FacebookPostLogModel>? logs,
    bool? isLoading,
    bool? isSubmitting,
    String? submittingAction,
    bool clearSubmittingAction = false,
    String? errorMessage,
    bool clearError = false,
    VerifyFacebookConnectionResultModel? verifyResult,
    bool clearVerifyResult = false,
  }) {
    return FacebookConfigState(
      config: config ?? this.config,
      logs: logs ?? this.logs,
      isLoading: isLoading ?? this.isLoading,
      isSubmitting: isSubmitting ?? this.isSubmitting,
      submittingAction: clearSubmittingAction
          ? null
          : (submittingAction ?? this.submittingAction),
      errorMessage: clearError ? null : (errorMessage ?? this.errorMessage),
      verifyResult:
          clearVerifyResult ? null : (verifyResult ?? this.verifyResult),
    );
  }
}

class FacebookConfigNotifier extends Notifier<FacebookConfigState> {
  @override
  FacebookConfigState build() {
    return const FacebookConfigState();
  }

  Future<void> load({bool silent = false, int logLimit = 10}) async {
    if (!silent) {
      state = state.copyWith(isLoading: true, clearError: true);
    }
    try {
      final repo = ref.read(facebookRepositoryProvider);
      final results = await Future.wait([
        repo.getConfig(),
        repo.getLogs(limit: logLimit),
      ]);
      state = state.copyWith(
        config: results[0] as FacebookPageConfigModel,
        logs: results[1] as List<FacebookPostLogModel>,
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

  Future<FacebookPageConfigModel> updateConfig(
    Map<String, dynamic> payload,
  ) async {
    state = state.copyWith(
      isSubmitting: true,
      submittingAction: 'save',
      clearError: true,
    );
    try {
      final repo = ref.read(facebookRepositoryProvider);
      final updated = await repo.updateConfig(payload);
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

  Future<VerifyFacebookConnectionResultModel> verifyConnection({
    String? graphApiVersion,
    String? pageId,
    String? pageAccessToken,
  }) async {
    state = state.copyWith(
      isSubmitting: true,
      submittingAction: 'verify',
      clearError: true,
      clearVerifyResult: true,
    );
    try {
      final repo = ref.read(facebookRepositoryProvider);
      final result = await repo.verifyConnection(
        graphApiVersion: graphApiVersion,
        pageId: pageId,
        pageAccessToken: pageAccessToken,
      );
      if (result.tokenAutoUpgraded) {
        await load(silent: true);
      }
      state = state.copyWith(
        isSubmitting: false,
        clearSubmittingAction: true,
        verifyResult: result,
      );
      return result;
    } catch (e) {
      final msg = e.toString().replaceFirst('Exception: ', '');
      state = state.copyWith(
        isSubmitting: false,
        clearSubmittingAction: true,
        verifyResult: VerifyFacebookConnectionResultModel(
          success: false,
          message: msg,
        ),
        errorMessage: msg,
      );
      rethrow;
    }
  }

  Future<FacebookPostDraftModel> generateDraft({
    required int productId,
    String? campaignGoal,
  }) {
    return ref.read(facebookRepositoryProvider).generateDraft(
          productId: productId,
          campaignGoal: campaignGoal,
        );
  }

  Future<PublishFacebookPostResultModel> publishPost({
    required int productId,
    String? customCaption,
    bool attachPhoto = true,
    String? campaignGoal,
  }) async {
    state = state.copyWith(
      isSubmitting: true,
      submittingAction: 'publish',
      clearError: true,
    );
    try {
      final repo = ref.read(facebookRepositoryProvider);
      final res = await repo.publishPost(
        productId: productId,
        customCaption: customCaption,
        attachPhoto: attachPhoto,
        campaignGoal: campaignGoal,
      );
      await load(silent: true);
      state = state.copyWith(
        isSubmitting: false,
        clearSubmittingAction: true,
      );
      return res;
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

final facebookConfigProvider =
    NotifierProvider<FacebookConfigNotifier, FacebookConfigState>(() {
  return FacebookConfigNotifier();
});
