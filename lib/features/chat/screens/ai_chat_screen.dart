import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/ai_and_automation_hub_sheet.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../../../features/auth/providers/auth_provider.dart';
import '../providers/chat_provider.dart';
import '../widgets/chat_input_bar.dart';
import '../widgets/chat_message_bubble.dart';
import '../widgets/chat_suggestion_chips.dart';

class AiChatScreen extends ConsumerStatefulWidget {
  final bool openConfigOnStart;

  const AiChatScreen({super.key, this.openConfigOnStart = false});

  @override
  ConsumerState<AiChatScreen> createState() => _AiChatScreenState();
}

class _AiChatScreenState extends ConsumerState<AiChatScreen> {
  final TextEditingController _inputController = TextEditingController();
  final ScrollController _scrollController = ScrollController();

  static const List<String> _quickPrompts = [
    'Thống kê tồn kho thấp cần nhập thêm?',
    'Có sản phẩm nào sắp hết hạn hoặc quá hạn?',
    'Tóm tắt doanh thu, lợi nhuận và công nợ?',
    'Các đơn hàng đang chờ xử lý?',
  ];

  @override
  void initState() {
    super.initState();
    Future.microtask(() async {
      await ref.read(chatProvider.notifier).loadConfigSummary();
      if (widget.openConfigOnStart &&
          mounted &&
          ref.read(authProvider).canManageEmailReports) {
        _openConfig();
      }
    });
  }

  @override
  void dispose() {
    _inputController.dispose();
    _scrollController.dispose();
    super.dispose();
  }

  void _scrollToBottom() {
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (_scrollController.hasClients) {
        _scrollController.animateTo(
          _scrollController.position.maxScrollExtent,
          duration: const Duration(milliseconds: 240),
          curve: Curves.easeOutCubic,
        );
      }
    });
  }

  Future<void> _sendMessage(String rawText) async {
    final text = rawText.trim();
    if (text.isEmpty || ref.read(chatProvider).isSending) return;
    _inputController.clear();
    _scrollToBottom();
    await ref.read(chatProvider.notifier).sendMessage(text);
    _scrollToBottom();
  }

  Future<void> _openConfig() async {
    await showAiAndAutomationHubSheet(context: context, initialTabIndex: 0);
  }

  @override
  Widget build(BuildContext context) {
    final chatState = ref.watch(chatProvider);
    final canManageAiConfig = ref.watch(authProvider).canManageEmailReports;

    return GlassSpatialBackground(
      child: Scaffold(
        backgroundColor: Colors.transparent,
        appBar: AppBar(
          backgroundColor: Colors.transparent,
          elevation: 0,
          titleSpacing: 0,
          title: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              const Text(
                'Trợ lý AI KhoXR',
                style: TextStyle(
                  fontSize: 16.5,
                  fontWeight: FontWeight.w800,
                  color: AppTheme.obsidian,
                ),
              ),
              Text(
                chatState.isEnabled && chatState.hasApiKey
                    ? '${chatState.activeModel} • Dữ liệu máy chủ trực tiếp'
                    : 'Cần kiểm tra cấu hình API Gemini',
                style: const TextStyle(
                  fontSize: 11,
                  fontWeight: FontWeight.w600,
                  color: AppTheme.textSecondary,
                ),
              ),
            ],
          ),
          actions: canManageAiConfig
              ? [
                  Padding(
                    padding: const EdgeInsets.only(right: 12),
                    child: GlassCircleButton(
                      size: 36,
                      icon: Icons.tune_rounded,
                      tooltip: 'Quản lý API Gemini',
                      onTap: _openConfig,
                    ),
                  ),
                ]
              : const [],
        ),
        body: Column(
          children: [
            ChatSuggestionChips(
              prompts: _quickPrompts,
              isSending: chatState.isSending,
              onSelect: _sendMessage,
            ),
            Expanded(
              child: ListView.builder(
                controller: _scrollController,
                padding: const EdgeInsets.fromLTRB(14, 10, 14, 12),
                itemCount: chatState.messages.length + (chatState.isSending ? 1 : 0),
                itemBuilder: (context, index) {
                  if (chatState.isSending && index == chatState.messages.length) {
                    return const ChatTypingIndicator();
                  }
                  return ChatMessageBubble(message: chatState.messages[index]);
                },
              ),
            ),
            ChatInputBar(
              controller: _inputController,
              isSending: chatState.isSending,
              onSend: _sendMessage,
            ),
          ],
        ),
      ),
    );
  }
}
