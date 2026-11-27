import 'package:flutter_riverpod/flutter_riverpod.dart';
import '../../../core/providers/repository_providers.dart';

class ChatMessage {
  final bool isUser;
  final String text;
  final String? meta;

  const ChatMessage({
    required this.isUser,
    required this.text,
    this.meta,
  });
}

class ChatState {
  final List<ChatMessage> messages;
  final bool isSending;
  final String activeModel;
  final bool isEnabled;
  final bool hasApiKey;
  final Map<String, dynamic>? config;

  const ChatState({
    required this.messages,
    this.isSending = false,
    this.activeModel = 'gemini-3.5-flash',
    this.isEnabled = true,
    this.hasApiKey = true,
    this.config,
  });

  ChatState copyWith({
    List<ChatMessage>? messages,
    bool? isSending,
    String? activeModel,
    bool? isEnabled,
    bool? hasApiKey,
    Map<String, dynamic>? config,
  }) {
    return ChatState(
      messages: messages ?? this.messages,
      isSending: isSending ?? this.isSending,
      activeModel: activeModel ?? this.activeModel,
      isEnabled: isEnabled ?? this.isEnabled,
      hasApiKey: hasApiKey ?? this.hasApiKey,
      config: config ?? this.config,
    );
  }
}

class ChatNotifier extends Notifier<ChatState> {
  static const ChatMessage _welcomeMessage = ChatMessage(
    isUser: false,
    text:
        'Xin chào! Tôi là Trợ lý AI KhoXR kết nối trực tiếp dữ liệu máy chủ.\n'
        'Bạn có thể hỏi về tồn kho thấp, hàng sắp hết hạn, đơn hàng, doanh thu, công nợ, khách hàng hoặc nhà cung cấp.',
  );

  @override
  ChatState build() {
    return const ChatState(messages: [_welcomeMessage]);
  }

  Future<Map<String, dynamic>?> loadConfigSummary() async {
    try {
      final data = await ref.read(chatRepositoryProvider).getConfig();
      if (data != null) {
        state = state.copyWith(
          activeModel: (data['modelName'] ?? 'gemini-3.5-flash').toString(),
          isEnabled: data['isEnabled'] != false,
          hasApiKey: data['hasApiKey'] == true,
          config: data,
        );
      }
      return data;
    } catch (_) {
      return null;
    }
  }

  Future<void> sendMessage(String rawText) async {
    final text = rawText.trim();
    if (text.isEmpty || state.isSending) return;

    final historyPayload = state.messages
        .skip(1)
        .map((m) => {'role': m.isUser ? 'user' : 'model', 'text': m.text})
        .toList();

    state = state.copyWith(
      messages: [...state.messages, ChatMessage(isUser: true, text: text)],
      isSending: true,
    );

    try {
      final data = await ref.read(chatRepositoryProvider).ask(
            message: text,
            history: historyPayload,
          );
      final reply = (data['reply'] ?? 'Không có phản hồi.').toString();
      final modelUsed = (data['modelUsed'] ?? state.activeModel).toString();

      state = state.copyWith(
        messages: [
          ...state.messages,
          ChatMessage(
            isUser: false,
            text: reply,
            meta: 'Model: $modelUsed • Dữ liệu máy chủ',
          ),
        ],
        isSending: false,
      );
    } catch (e) {
      state = state.copyWith(
        messages: [
          ...state.messages,
          ChatMessage(
            isUser: false,
            text: 'Lỗi: ${e.toString().replaceFirst('Exception: ', '')}',
          ),
        ],
        isSending: false,
      );
    }
  }

  void clearHistory() {
    state = state.copyWith(messages: const [_welcomeMessage]);
  }

  Future<Map<String, dynamic>> testConnection({
    String? apiKey,
    required String modelName,
  }) {
    return ref.read(chatRepositoryProvider).testConnection(
          apiKey: apiKey,
          modelName: modelName,
        );
  }

  Future<Map<String, dynamic>> saveConfig({
    required bool isEnabled,
    String? apiKey,
    required String modelName,
    String? systemPrompt,
  }) async {
    final res = await ref.read(chatRepositoryProvider).updateConfig(
          isEnabled: isEnabled,
          apiKey: apiKey,
          modelName: modelName,
          systemPrompt: systemPrompt,
        );
    await loadConfigSummary();
    return res;
  }
}

final chatProvider = NotifierProvider<ChatNotifier, ChatState>(() {
  return ChatNotifier();
});
