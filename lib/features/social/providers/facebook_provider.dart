import 'package:flutter_riverpod/flutter_riverpod.dart';
import '../../../core/providers/repository_providers.dart';
import '../../../data/models/facebook_post_model.dart';

class FacebookConfigState {
  final FacebookPageConfigModel? config;
  final List<FacebookPostLogModel> logs;
  final List<MessengerConversationModel> conversations;
  final bool isLoading;
  final bool isSubmitting;
  final String? submittingAction; // 'save' | 'verify' | 'publish' | 'simulate'
  final String? errorMessage;
  final VerifyFacebookConnectionResultModel? verifyResult;

  const FacebookConfigState({
    this.config,
    this.logs = const [],
    this.conversations = const [],
    this.isLoading = false,
    this.isSubmitting = false,
    this.submittingAction,
    this.errorMessage,
    this.verifyResult,
  });

  bool get isSaving => isSubmitting && submittingAction == 'save';
  bool get isVerifying => isSubmitting && submittingAction == 'verify';
  bool get isPublishing => isSubmitting && submittingAction == 'publish';
  bool get isSimulating => isSubmitting && submittingAction == 'simulate';

  FacebookConfigState copyWith({
    FacebookPageConfigModel? config,
    List<FacebookPostLogModel>? logs,
    List<MessengerConversationModel>? conversations,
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
      conversations: conversations ?? this.conversations,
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

  Future<void> load({
    bool silent = false,
    int logLimit = 10,
    int conversationLimit = 10,
  }) async {
    if (!silent) {
      state = state.copyWith(isLoading: true, clearError: true);
    }
    try {
      final repo = ref.read(facebookRepositoryProvider);
      final results = await Future.wait([
        repo.getConfig(),
        repo.getLogs(limit: logLimit),
        repo.getMessengerConversations(limit: conversationLimit),
      ]);
      state = state.copyWith(
        config: results[0] as FacebookPageConfigModel,
        logs: results[1] as List<FacebookPostLogModel>,
        conversations: results[2] as List<MessengerConversationModel>,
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

  Future<List<MessengerMessageLogModel>> getConversationMessages(
    int conversationId, {
    int limit = 30,
  }) {
    return ref
        .read(facebookRepositoryProvider)
        .getMessengerConversationMessages(conversationId, limit: limit);
  }

  Future<ToggleMessengerBotResultModel> toggleConversationBot({
    required int conversationId,
    bool? isPaused,
  }) async {
    final res = await ref
        .read(facebookRepositoryProvider)
        .toggleMessengerConversationBot(
          conversationId: conversationId,
          isPaused: isPaused,
        );
    final updatedConvs = state.conversations.map((c) {
      if (c.id != conversationId) return c;
      return MessengerConversationModel(
        id: c.id,
        senderPsid: c.senderPsid,
        senderName: c.senderName,
        linkedCustomerId: c.linkedCustomerId,
        linkedCustomerName: c.linkedCustomerName,
        linkedCustomerPhone: c.linkedCustomerPhone,
        isBotPausedForHuman: res.isBotPausedForHuman,
        lastOrderId: c.lastOrderId,
        lastMessagePreview: c.lastMessagePreview,
        lastMessageAtUtc: c.lastMessageAtUtc,
        createdAtUtc: c.createdAtUtc,
      );
    }).toList();
    state = state.copyWith(conversations: updatedConvs);
    return res;
  }

  Future<SimulateMessengerResultModel> simulateMessenger({
    String? senderPsid,
    String? senderName,
    required String messageText,
  }) async {
    state = state.copyWith(
      isSubmitting: true,
      submittingAction: 'simulate',
      clearError: true,
    );
    try {
      final repo = ref.read(facebookRepositoryProvider);
      final res = await repo.simulateMessenger(
        senderPsid: senderPsid,
        senderName: senderName,
        messageText: messageText,
      );
      await load(silent: true);
      state = state.copyWith(
        isSubmitting: false,
        clearSubmittingAction: true,
      );
      return res;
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
}

final facebookConfigProvider =
    NotifierProvider<FacebookConfigNotifier, FacebookConfigState>(() {
  return FacebookConfigNotifier();
});
