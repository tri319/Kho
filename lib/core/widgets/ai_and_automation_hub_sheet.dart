import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:intl/intl.dart';
import '../../data/models/email_report_model.dart';
import '../../data/models/facebook_post_model.dart';
import '../../features/auth/providers/auth_provider.dart';
import '../../features/chat/providers/chat_provider.dart';
import '../../features/reports/providers/report_provider.dart';
import '../../features/social/providers/facebook_provider.dart';
import '../theme/app_theme.dart';
import 'glass_widgets.dart';

Future<void> showAiAndAutomationHubSheet({
  required BuildContext context,
  int initialTabIndex = 0,
}) {
  return showModalBottomSheet(
    context: context,
    isScrollControlled: true,
    backgroundColor: Colors.transparent,
    builder: (_) => AiAndAutomationHubSheet(initialTabIndex: initialTabIndex),
  );
}

class AiAndAutomationHubSheet extends ConsumerStatefulWidget {
  final int initialTabIndex;

  const AiAndAutomationHubSheet({
    super.key,
    this.initialTabIndex = 0,
  });

  @override
  ConsumerState<AiAndAutomationHubSheet> createState() =>
      _AiAndAutomationHubSheetState();
}

class _AiAndAutomationHubSheetState
    extends ConsumerState<AiAndAutomationHubSheet> {
  // Tab index: 0 = Gemini API, 1 = Automated Email Reports, 2 = Facebook Fanpage
  late int _activeTabIndex;

  // --- Tab 1: Gemini API Controllers & State ---
  final _geminiKeyController = TextEditingController();
  final _geminiPromptController = TextEditingController();
  bool _geminiEnabled = true;
  String _selectedGeminiModel = 'gemini-3.5-flash';
  bool _obscureGeminiKey = true;
  bool _isTestingGemini = false;
  bool _isSavingGemini = false;
  String? _geminiFeedbackMsg;
  bool _geminiFeedbackOk = false;
  bool _geminiHydrated = false;

  // --- Tab 2: Email Report Controllers & State ---
  final _senderEmailController = TextEditingController();
  final _senderNameController = TextEditingController();
  final _appPasswordController = TextEditingController();
  final _recipientsController = TextEditingController();
  bool _emailEnabled = false;
  String _scheduleFrequency = 'Daily';
  TimeOfDay _sendTime = const TimeOfDay(hour: 21, minute: 0);
  bool _includeAi = true;
  bool _emailHydrated = false;

  // --- Tab 3: Facebook Fanpage Auto-Post & Messenger AI Controllers & State ---
  final _fbPageIdController = TextEditingController();
  final _fbPageNameController = TextEditingController();
  final _fbGraphVersionController = TextEditingController(text: 'v22.0');
  final _fbTokenController = TextEditingController();
  final _fbCtaController = TextEditingController();
  bool _fbAutoPostEnabled = false;
  String _fbTriggerType = 'NearExpiryAndNew';
  TimeOfDay _fbScheduleTime = const TimeOfDay(hour: 10, minute: 0);
  bool _obscureFbToken = true;
  bool _fbHydrated = false;

  // Messenger AI Sales Closing controls
  final _msgVerifyTokenController = TextEditingController();
  final _msgAppSecretController = TextEditingController();
  final _msgHoldMinutesController = TextEditingController(text: '120');
  final _msgPolicyNoteController = TextEditingController();
  final _msgSimTextController = TextEditingController();
  bool _msgBotEnabled = false;
  bool _msgAutoOrder = true;
  bool _obscureMsgVerifyToken = true;
  bool _obscureMsgAppSecret = true;
  SimulateMessengerResultModel? _lastSimResult;

  static const List<String> _defaultGeminiModels = [
    'gemini-3.5-flash',
    'gemini-3.5-flash-lite',
    'gemini-2.5-flash',
    'gemini-2.5-pro',
    'gemini-flash-latest',
  ];

  @override
  void initState() {
    super.initState();
    _activeTabIndex = widget.initialTabIndex.clamp(0, 2);
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (!mounted) return;
      _loadBothConfigs();
    });
  }

  Future<void> _loadBothConfigs() async {
    final canManageAutomation = ref.read(authProvider).canManageEmailReports;
    if (!canManageAutomation && _activeTabIndex != 0) {
      setState(() => _activeTabIndex = 0);
    }

    final cfg = await ref.read(chatProvider.notifier).loadConfigSummary();
    if (mounted && cfg != null && !_geminiHydrated) {
      _hydrateGeminiFromMap(cfg);
    }

    if (canManageAutomation) {
      await Future.wait([
        ref.read(emailReportProvider.notifier).load(logLimit: 5),
        ref.read(facebookConfigProvider.notifier).load(logLimit: 10),
      ]);
    }
  }

  @override
  void dispose() {
    _geminiKeyController.dispose();
    _geminiPromptController.dispose();
    _senderEmailController.dispose();
    _senderNameController.dispose();
    _appPasswordController.dispose();
    _recipientsController.dispose();
    _fbPageIdController.dispose();
    _fbPageNameController.dispose();
    _fbGraphVersionController.dispose();
    _fbTokenController.dispose();
    _fbCtaController.dispose();
    _msgVerifyTokenController.dispose();
    _msgAppSecretController.dispose();
    _msgHoldMinutesController.dispose();
    _msgPolicyNoteController.dispose();
    _msgSimTextController.dispose();
    super.dispose();
  }

  void _hydrateGeminiFromMap(Map<String, dynamic> cfg) {
    _geminiHydrated = true;
    setState(() {
      _geminiEnabled = cfg['isEnabled'] != false;
      final model = (cfg['modelName'] ?? '').toString().trim();
      if (model.isNotEmpty) {
        _selectedGeminiModel = model;
      }
      _geminiPromptController.text = (cfg['systemPrompt'] ?? '').toString();
      _geminiKeyController.clear();
    });
  }

  void _syncEmailFromConfig(EmailReportConfigModel cfg, {bool force = false}) {
    if (_emailHydrated && !force) return;
    _emailHydrated = true;
    _emailEnabled = cfg.isEnabled;
    _senderEmailController.text = cfg.senderEmail;
    _senderNameController.text = cfg.senderName;
    _appPasswordController.clear();
    _recipientsController.text = cfg.recipientEmails;
    _scheduleFrequency = cfg.scheduleFrequency.toLowerCase() == 'weekly'
        ? 'Weekly'
        : 'Daily';
    _sendTime = TimeOfDay(
      hour: cfg.sendHourLocal.clamp(0, 23),
      minute: cfg.sendMinuteLocal.clamp(0, 59),
    );
    _includeAi = cfg.includeAiExecutiveSummary;
  }

  void _syncFacebookFromConfig(FacebookPageConfigModel cfg, {bool force = false}) {
    if (_fbHydrated && !force) return;
    _fbHydrated = true;
    _fbAutoPostEnabled = cfg.isAutoPostEnabled;
    _fbPageIdController.text = cfg.pageId;
    _fbPageNameController.text = cfg.pageName ?? '';
    _fbGraphVersionController.text = cfg.graphApiVersion;
    _fbTokenController.clear();
    _fbTriggerType = cfg.autoPostTriggerType;
    _fbScheduleTime = TimeOfDay(
      hour: cfg.scheduleHourLocal.clamp(0, 23),
      minute: cfg.scheduleMinuteLocal.clamp(0, 59),
    );
    _fbCtaController.text = cfg.defaultCallToAction;

    _msgBotEnabled = cfg.isMessengerBotEnabled;
    _msgAutoOrder = cfg.autoCreateOrderOnCheckoutIntent;
    _msgHoldMinutesController.text =
        cfg.messengerOrderHoldMinutes.clamp(5, 10080).toString();
    _msgPolicyNoteController.text = cfg.messengerSalesPolicyNote;
    _msgVerifyTokenController.clear();
    _msgAppSecretController.clear();
  }

  Future<void> _pickFacebookScheduleTime() async {
    final picked = await showTimePicker(
      context: context,
      initialTime: _fbScheduleTime,
    );
    if (picked != null && mounted) {
      setState(() => _fbScheduleTime = picked);
    }
  }

  bool _canEditFbCredentials(FacebookPageConfigModel? cfg) {
    final authState = ref.read(authProvider);
    final isManagerOnly = authState.user != null && !authState.isAdmin;
    return (cfg?.canEditPageCredentials ?? true) && !isManagerOnly;
  }

  Future<void> _verifyFacebookConnection() async {
    final cfg = ref.read(facebookConfigProvider).config;
    final canEdit = _canEditFbCredentials(cfg);
    try {
      final res = await ref.read(facebookConfigProvider.notifier).verifyConnection(
            graphApiVersion: canEdit ? _fbGraphVersionController.text.trim() : null,
            pageId: canEdit ? _fbPageIdController.text.trim() : null,
            pageAccessToken: canEdit && _fbTokenController.text.trim().isNotEmpty
                ? _fbTokenController.text.trim()
                : null,
          );
      if (mounted) {
        setState(() {
          if (res.pageName.isNotEmpty) {
            _fbPageNameController.text = res.pageName;
          }
          if (res.tokenAutoUpgraded) {
            _fbTokenController.clear();
          }
        });
      }
      _showSnack(res.message.isNotEmpty ? res.message : 'Kết nối Fanpage thành công!');
    } catch (e) {
      _showSnack(e.toString().replaceFirst('Exception: ', ''), isError: true);
    }
  }

  Future<void> _saveFacebookConfig() async {
    final cfg = ref.read(facebookConfigProvider).config;
    final canEdit = _canEditFbCredentials(cfg);
    final holdParsed =
        int.tryParse(_msgHoldMinutesController.text.trim()) ?? 120;
    final holdMinutes = holdParsed.clamp(5, 10080);

    final payload = <String, dynamic>{
      'isAutoPostEnabled': _fbAutoPostEnabled,
      'autoPostTriggerType': _fbTriggerType,
      'scheduleHourLocal': _fbScheduleTime.hour,
      'scheduleMinuteLocal': _fbScheduleTime.minute,
      'timeZoneId': 'Asia/Ho_Chi_Minh',
      'defaultCallToAction': _fbCtaController.text.trim(),
      'isMessengerBotEnabled': _msgBotEnabled,
      'messengerOrderHoldMinutes': holdMinutes,
      'autoCreateOrderOnCheckoutIntent': _msgAutoOrder,
      'messengerSalesPolicyNote': _msgPolicyNoteController.text.trim(),
    };
    if (canEdit) {
      payload['pageId'] = _fbPageIdController.text.trim();
      payload['pageName'] = _fbPageNameController.text.trim();
      payload['graphApiVersion'] = _fbGraphVersionController.text.trim().isEmpty
          ? 'v22.0'
          : _fbGraphVersionController.text.trim();
      final token = _fbTokenController.text.trim();
      if (token.isNotEmpty) {
        payload['pageAccessToken'] = token;
      }
      final verifyToken = _msgVerifyTokenController.text.trim();
      if (verifyToken.isNotEmpty) {
        payload['webhookVerifyToken'] = verifyToken;
      }
      final appSecret = _msgAppSecretController.text.trim();
      if (appSecret.isNotEmpty) {
        payload['appSecret'] = appSecret;
      }
    }

    try {
      final updated = await ref.read(facebookConfigProvider.notifier).updateConfig(payload);
      if (mounted) {
        setState(() => _syncFacebookFromConfig(updated, force: true));
      }
      _showSnack('Đã lưu cấu hình Fanpage Facebook & AI Messenger!');
    } catch (e) {
      _showSnack(e.toString().replaceFirst('Exception: ', ''), isError: true);
    }
  }

  Future<void> _copyWebhookPath(String webhookPath) async {
    await Clipboard.setData(ClipboardData(text: webhookPath));
    _showSnack('Đã sao chép đường dẫn Webhook ($webhookPath)');
  }

  Future<void> _toggleMessengerConversationBot(
    MessengerConversationModel conv,
  ) async {
    try {
      final res = await ref
          .read(facebookConfigProvider.notifier)
          .toggleConversationBot(
            conversationId: conv.id,
            isPaused: !conv.isBotPausedForHuman,
          );
      _showSnack(res.message);
    } catch (e) {
      _showSnack(e.toString().replaceFirst('Exception: ', ''), isError: true);
    }
  }

  Future<void> _openConversationMessagesDialog(
    MessengerConversationModel conv,
  ) async {
    showDialog<void>(
      context: context,
      builder: (ctx) => FutureBuilder<List<MessengerMessageLogModel>>(
        future: ref
            .read(facebookConfigProvider.notifier)
            .getConversationMessages(conv.id, limit: 30),
        builder: (ctx, snap) {
          final title = conv.senderName?.isNotEmpty == true
              ? conv.senderName!
              : conv.senderPsid;
          Widget content;
          if (snap.connectionState == ConnectionState.waiting) {
            content = const SizedBox(
              height: 120,
              child: Center(child: CircularProgressIndicator(strokeWidth: 2)),
            );
          } else if (snap.hasError) {
            content = Text(
              snap.error.toString().replaceFirst('Exception: ', ''),
              style: const TextStyle(color: AppTheme.error, fontSize: 13),
            );
          } else {
            final msgs = snap.data ?? const [];
            if (msgs.isEmpty) {
              content = const Text('Chưa có lịch sử tin nhắn nào.');
            } else {
              content = SizedBox(
                width: double.maxFinite,
                height: 300,
                child: ListView.separated(
                  itemCount: msgs.length,
                  separatorBuilder: (_, _) => const SizedBox(height: 8),
                  itemBuilder: (_, i) {
                    final m = msgs[i];
                    final isInbound = m.direction == 'Inbound';
                    final isHuman = m.direction == 'OutboundHumanEcho';
                    final speaker = isInbound
                        ? 'Khách hàng'
                        : (isHuman ? 'Nhân viên' : 'AI KhoXR');
                    return Container(
                      padding: const EdgeInsets.all(10),
                      decoration: BoxDecoration(
                        color: isInbound
                            ? Colors.grey.shade100
                            : (isHuman
                                ? AppTheme.solarGoldSoft
                                : AppTheme.emeraldLight),
                        borderRadius: BorderRadius.circular(10),
                      ),
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Text(
                            '$speaker • ${DateFormat('HH:mm dd/MM').format(m.createdAtUtc.toLocal())}',
                            style: const TextStyle(
                              fontSize: 11,
                              fontWeight: FontWeight.w700,
                              color: AppTheme.textSecondary,
                            ),
                          ),
                          const SizedBox(height: 4),
                          Text(
                            m.messageText,
                            style: const TextStyle(fontSize: 12.5),
                          ),
                          if (m.createdOrderId != null) ...[
                            const SizedBox(height: 4),
                            Text(
                              '✅ Chốt đơn #${m.createdOrderId}',
                              style: const TextStyle(
                                fontSize: 11.5,
                                fontWeight: FontWeight.w700,
                                color: AppTheme.emerald,
                              ),
                            ),
                          ],
                        ],
                      ),
                    );
                  },
                ),
              );
            }
          }
          return AlertDialog(
            title: Text(
              'Hội thoại: $title',
              style: const TextStyle(fontSize: 15, fontWeight: FontWeight.w700),
            ),
            content: content,
            actions: [
              TextButton(
                onPressed: () => Navigator.of(ctx).pop(),
                child: const Text('Đóng'),
              ),
            ],
          );
        },
      ),
    );
  }

  Future<void> _runMessengerSimulation() async {
    final text = _msgSimTextController.text.trim();
    if (text.isEmpty) {
      _showSnack('Nhập nội dung tin nhắn khách hàng để test AI.', isError: true);
      return;
    }
    try {
      final res = await ref
          .read(facebookConfigProvider.notifier)
          .simulateMessenger(
            senderPsid: 'flutter-sim-01',
            senderName: 'Khách Test Mobile',
            messageText: text,
          );
      if (mounted) {
        setState(() => _lastSimResult = res);
      }
      if (res.createdOrderId != null) {
        _showSnack('AI Messenger đã chốt đơn #${res.createdOrderId}!');
      }
    } catch (e) {
      _showSnack(e.toString().replaceFirst('Exception: ', ''), isError: true);
    }
  }

  Widget _buildMessengerBotSection(
    FacebookConfigState fbState,
    bool canEditCreds,
    bool isAdmin,
  ) {
    final cfg = fbState.config;
    final hasVerifyToken = cfg?.hasWebhookVerifyToken ?? false;
    final hasAppSecret = cfg?.hasAppSecret ?? false;
    final webhookPath = cfg?.webhookPath ?? '/api/messenger/webhook';
    final conversations = fbState.conversations;

    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        const Divider(height: 24),
        Container(
          padding: const EdgeInsets.all(14),
          decoration: BoxDecoration(
            color: Colors.white.withValues(alpha: 0.86),
            borderRadius: BorderRadius.circular(18),
            border: Border.all(color: Colors.black.withValues(alpha: 0.07)),
          ),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Row(
                children: [
                  const Icon(
                    Icons.chat_bubble_outline_rounded,
                    color: Color(0xFF0084FF),
                    size: 18,
                  ),
                  const SizedBox(width: 8),
                  const Expanded(
                    child: Text(
                      '💬 AI Trợ lý Chốt đơn Messenger',
                      style: TextStyle(
                        fontSize: 13.5,
                        fontWeight: FontWeight.w800,
                        color: AppTheme.obsidian,
                      ),
                    ),
                  ),
                  Switch.adaptive(
                    key: const Key('msg_cfg_enabled_switch'),
                    value: _msgBotEnabled,
                    activeTrackColor: const Color(0xFF0084FF),
                    onChanged: (v) => setState(() => _msgBotEnabled = v),
                  ),
                ],
              ),
              const SizedBox(height: 4),
              Text(
                'Dùng chung Page ID & Token phía trên • Tự tư vấn tồn kho, xin SĐT/địa chỉ và giữ hàng.',
                style: TextStyle(
                  fontSize: 11.5,
                  color: AppTheme.textSecondary.withValues(alpha: 0.85),
                ),
              ),
              const SizedBox(height: 10),
              Row(
                children: [
                  const Expanded(
                    child: Text(
                      'Webhook Verify Token',
                      style: TextStyle(
                        fontSize: 12,
                        fontWeight: FontWeight.w700,
                        color: AppTheme.obsidian,
                      ),
                    ),
                  ),
                  Container(
                    padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 3),
                    decoration: BoxDecoration(
                      color: hasVerifyToken
                          ? AppTheme.emeraldLight
                          : AppTheme.solarGoldSoft,
                      borderRadius: BorderRadius.circular(10),
                    ),
                    child: Text(
                      hasVerifyToken
                          ? 'Đã lưu Verify Token'
                          : 'Chưa lưu Verify Token',
                      style: TextStyle(
                        fontSize: 10.5,
                        fontWeight: FontWeight.w700,
                        color: hasVerifyToken
                            ? AppTheme.emerald
                            : AppTheme.solarGoldDeep,
                      ),
                    ),
                  ),
                ],
              ),
              const SizedBox(height: 6),
              TextField(
                key: const Key('msg_cfg_verify_token_field'),
                controller: _msgVerifyTokenController,
                enabled: canEditCreds,
                obscureText: _obscureMsgVerifyToken,
                decoration: InputDecoration(
                  hintText: hasVerifyToken
                      ? 'Để trống nếu giữ Token cũ'
                      : 'VD: khoxr_verify_2026',
                  prefixIcon: const Icon(Icons.verified_outlined),
                  suffixIcon: IconButton(
                    icon: Icon(
                      _obscureMsgVerifyToken
                          ? Icons.visibility_rounded
                          : Icons.visibility_off_rounded,
                    ),
                    onPressed: () => setState(
                      () => _obscureMsgVerifyToken = !_obscureMsgVerifyToken,
                    ),
                  ),
                ),
              ),
              const SizedBox(height: 10),
              Row(
                children: [
                  const Expanded(
                    child: Text(
                      'Meta App Secret (tùy chọn)',
                      style: TextStyle(
                        fontSize: 12,
                        fontWeight: FontWeight.w700,
                        color: AppTheme.obsidian,
                      ),
                    ),
                  ),
                  Container(
                    padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 3),
                    decoration: BoxDecoration(
                      color: hasAppSecret
                          ? AppTheme.emeraldLight
                          : Colors.grey.shade200,
                      borderRadius: BorderRadius.circular(10),
                    ),
                    child: Text(
                      hasAppSecret ? 'Đã lưu Secret mã hóa' : 'Chưa cấu hình',
                      style: TextStyle(
                        fontSize: 10.5,
                        fontWeight: FontWeight.w700,
                        color: hasAppSecret
                            ? AppTheme.emerald
                            : AppTheme.textSecondary,
                      ),
                    ),
                  ),
                ],
              ),
              const SizedBox(height: 6),
              TextField(
                controller: _msgAppSecretController,
                enabled: canEditCreds,
                obscureText: _obscureMsgAppSecret,
                decoration: InputDecoration(
                  hintText: hasAppSecret
                      ? 'Để trống nếu giữ Secret cũ'
                      : 'App Secret kiểm tra X-Hub-Signature-256',
                  prefixIcon: const Icon(Icons.shield_outlined),
                  suffixIcon: IconButton(
                    icon: Icon(
                      _obscureMsgAppSecret
                          ? Icons.visibility_rounded
                          : Icons.visibility_off_rounded,
                    ),
                    onPressed: () => setState(
                      () => _obscureMsgAppSecret = !_obscureMsgAppSecret,
                    ),
                  ),
                ),
              ),
              const SizedBox(height: 10),
              Container(
                padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 8),
                decoration: BoxDecoration(
                  color: AppTheme.warmCanvas,
                  borderRadius: BorderRadius.circular(10),
                  border: Border.all(color: Colors.black.withValues(alpha: 0.08)),
                ),
                child: Row(
                  children: [
                    Expanded(
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          const Text(
                            'Webhook Path',
                            style: TextStyle(
                              fontSize: 10.5,
                              fontWeight: FontWeight.w700,
                              color: AppTheme.textSecondary,
                            ),
                          ),
                          Text(
                            webhookPath,
                            style: const TextStyle(
                              fontSize: 12,
                              fontWeight: FontWeight.w600,
                              color: AppTheme.obsidian,
                            ),
                            overflow: TextOverflow.ellipsis,
                          ),
                        ],
                      ),
                    ),
                    IconButton(
                      tooltip: 'Sao chép Webhook Path',
                      icon: const Icon(Icons.copy_rounded, size: 18),
                      onPressed: () => _copyWebhookPath(webhookPath),
                    ),
                  ],
                ),
              ),
              const SizedBox(height: 10),
              TextField(
                key: const Key('msg_cfg_hold_minutes_field'),
                controller: _msgHoldMinutesController,
                keyboardType: TextInputType.number,
                decoration: const InputDecoration(
                  labelText: 'Thời gian giữ hàng đơn Messenger (phút)',
                  hintText: '120',
                  prefixIcon: Icon(Icons.timer_outlined),
                ),
              ),
              const SizedBox(height: 6),
              Row(
                children: [
                  const Expanded(
                    child: Text(
                      'Tự động tạo đơn khi đủ SĐT & địa chỉ',
                      style: TextStyle(
                        fontSize: 12.5,
                        fontWeight: FontWeight.w600,
                      ),
                    ),
                  ),
                  Switch.adaptive(
                    value: _msgAutoOrder,
                    activeTrackColor: AppTheme.emerald,
                    onChanged: (v) => setState(() => _msgAutoOrder = v),
                  ),
                ],
              ),
              const SizedBox(height: 6),
              TextField(
                controller: _msgPolicyNoteController,
                maxLines: 2,
                minLines: 1,
                decoration: const InputDecoration(
                  labelText: 'Chính sách bán hàng cho AI Messenger',
                  hintText: 'VD: Freeship đơn >= 500k, giữ đơn 120 phút...',
                  prefixIcon: Icon(Icons.policy_outlined),
                ),
              ),
              const SizedBox(height: 10),
              SizedBox(
                width: double.infinity,
                child: ElevatedButton.icon(
                  key: const Key('msg_cfg_save_btn'),
                  style: ElevatedButton.styleFrom(
                    backgroundColor: const Color(0xFF0084FF),
                    foregroundColor: Colors.white,
                    shape: RoundedRectangleBorder(
                      borderRadius: BorderRadius.circular(12),
                    ),
                  ),
                  onPressed: fbState.isSubmitting ? null : _saveFacebookConfig,
                  icon: fbState.isSaving
                      ? const SizedBox(
                          width: 14,
                          height: 14,
                          child: CircularProgressIndicator(
                            strokeWidth: 2,
                            color: Colors.white,
                          ),
                        )
                      : const Icon(Icons.save_rounded, size: 16),
                  label: const FittedBox(
                    fit: BoxFit.scaleDown,
                    child: Text('Lưu cấu hình Messenger & Fanpage', maxLines: 1),
                  ),
                ),
              ),
            ],
          ),
        ),
        if (isAdmin) ...[
          const SizedBox(height: 12),
          Container(
            padding: const EdgeInsets.all(12),
            decoration: BoxDecoration(
              color: Colors.white.withValues(alpha: 0.82),
              borderRadius: BorderRadius.circular(16),
              border: Border.all(color: Colors.black.withValues(alpha: 0.07)),
            ),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                const Text(
                  '🧪 Test thử AI Chốt đơn Messenger',
                  style: TextStyle(
                    fontSize: 13,
                    fontWeight: FontWeight.w800,
                    color: AppTheme.obsidian,
                  ),
                ),
                const SizedBox(height: 8),
                TextField(
                  key: const Key('msg_sim_text_field'),
                  controller: _msgSimTextController,
                  maxLines: 2,
                  minLines: 1,
                  decoration: const InputDecoration(
                    hintText:
                        'VD: Cho mình 1 cà phê Arabica về 123 Nguyễn Huệ Q1, SĐT 0909123456',
                    prefixIcon: Icon(Icons.send_and_archive_outlined),
                  ),
                ),
                const SizedBox(height: 8),
                SizedBox(
                  width: double.infinity,
                  child: OutlinedButton.icon(
                    key: const Key('msg_sim_send_btn'),
                    onPressed: fbState.isSubmitting ? null : _runMessengerSimulation,
                    icon: fbState.isSimulating
                        ? const SizedBox(
                            width: 14,
                            height: 14,
                            child: CircularProgressIndicator(strokeWidth: 2),
                          )
                        : const Icon(Icons.smart_toy_outlined, size: 16),
                    label: const Text('Chạy thử AI Chốt đơn'),
                  ),
                ),
                if (_lastSimResult != null) ...[
                  const SizedBox(height: 8),
                  Container(
                    width: double.infinity,
                    padding: const EdgeInsets.all(10),
                    decoration: BoxDecoration(
                      color: AppTheme.warmCanvas,
                      borderRadius: BorderRadius.circular(10),
                    ),
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(
                          'Intent: ${_lastSimResult!.detectedIntent} • ${_lastSimResult!.usedAi ? _lastSimResult!.modelUsed : 'Fallback'}',
                          style: const TextStyle(
                            fontSize: 11,
                            fontWeight: FontWeight.w700,
                            color: AppTheme.textSecondary,
                          ),
                        ),
                        const SizedBox(height: 4),
                        Text(
                          _lastSimResult!.replyText,
                          style: const TextStyle(fontSize: 12.5),
                        ),
                        if (_lastSimResult!.createdOrderId != null) ...[
                          const SizedBox(height: 4),
                          Text(
                            '✅ Đã chốt đơn #${_lastSimResult!.createdOrderId}',
                            style: const TextStyle(
                              fontSize: 12,
                              fontWeight: FontWeight.w800,
                              color: AppTheme.emerald,
                            ),
                          ),
                        ],
                      ],
                    ),
                  ),
                ],
              ],
            ),
          ),
        ],
        const SizedBox(height: 12),
        const Text(
          'Hội thoại Messenger gần nhất (10 khách)',
          style: TextStyle(
            fontSize: 13.5,
            fontWeight: FontWeight.w800,
            color: AppTheme.obsidian,
          ),
        ),
        const SizedBox(height: 8),
        if (conversations.isEmpty)
          Container(
            width: double.infinity,
            padding: const EdgeInsets.all(12),
            decoration: BoxDecoration(
              color: Colors.white.withValues(alpha: 0.65),
              borderRadius: BorderRadius.circular(12),
            ),
            child: const Text(
              'Chưa có hội thoại Messenger nào.',
              style: TextStyle(fontSize: 12.5, color: AppTheme.textSecondary),
            ),
          )
        else
          ...conversations.map((conv) {
            final paused = conv.isBotPausedForHuman;
            final displayName = conv.senderName?.isNotEmpty == true
                ? conv.senderName!
                : (conv.linkedCustomerName?.isNotEmpty == true
                    ? conv.linkedCustomerName!
                    : 'Khách ${conv.senderPsid}');
            return Container(
              margin: const EdgeInsets.only(bottom: 8),
              padding: const EdgeInsets.all(12),
              decoration: BoxDecoration(
                color: Colors.white.withValues(alpha: 0.78),
                borderRadius: BorderRadius.circular(12),
                border: Border.all(color: Colors.black.withValues(alpha: 0.06)),
              ),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Row(
                    children: [
                      Expanded(
                        child: Text(
                          displayName,
                          style: const TextStyle(
                            fontSize: 13,
                            fontWeight: FontWeight.w700,
                            color: AppTheme.obsidian,
                          ),
                          overflow: TextOverflow.ellipsis,
                        ),
                      ),
                      const SizedBox(width: 6),
                      Container(
                        padding: const EdgeInsets.symmetric(
                          horizontal: 7,
                          vertical: 2,
                        ),
                        decoration: BoxDecoration(
                          color: paused
                              ? Colors.orange.shade100
                              : AppTheme.emeraldLight,
                          borderRadius: BorderRadius.circular(8),
                        ),
                        child: Text(
                          paused ? 'Nhân viên trực' : 'AI đang bật',
                          style: TextStyle(
                            fontSize: 10.5,
                            fontWeight: FontWeight.w700,
                            color: paused
                                ? Colors.orange.shade900
                                : AppTheme.emerald,
                          ),
                        ),
                      ),
                    ],
                  ),
                  if (conv.lastMessagePreview?.isNotEmpty == true) ...[
                    const SizedBox(height: 4),
                    Text(
                      conv.lastMessagePreview!,
                      maxLines: 2,
                      overflow: TextOverflow.ellipsis,
                      style: const TextStyle(
                        fontSize: 12,
                        color: AppTheme.textSecondary,
                      ),
                    ),
                  ],
                  const SizedBox(height: 6),
                  Wrap(
                    spacing: 8,
                    runSpacing: 4,
                    crossAxisAlignment: WrapCrossAlignment.center,
                    children: [
                      if (conv.lastOrderId != null)
                        Text(
                          'Đơn #${conv.lastOrderId}',
                          style: const TextStyle(
                            fontSize: 11.5,
                            fontWeight: FontWeight.w700,
                            color: AppTheme.emerald,
                          ),
                        ),
                      TextButton.icon(
                        style: TextButton.styleFrom(
                          padding: const EdgeInsets.symmetric(horizontal: 8),
                          minimumSize: const Size(0, 30),
                          tapTargetSize: MaterialTapTargetSize.shrinkWrap,
                        ),
                        onPressed: () => _openConversationMessagesDialog(conv),
                        icon: const Icon(Icons.forum_outlined, size: 15),
                        label: const Text('Xem tin', style: TextStyle(fontSize: 12)),
                      ),
                      OutlinedButton(
                        key: Key('msg_conv_toggle_${conv.id}'),
                        style: OutlinedButton.styleFrom(
                          padding: const EdgeInsets.symmetric(horizontal: 10),
                          minimumSize: const Size(0, 30),
                          tapTargetSize: MaterialTapTargetSize.shrinkWrap,
                        ),
                        onPressed: () => _toggleMessengerConversationBot(conv),
                        child: Text(
                          paused ? 'Bật lại AI' : 'Tạm dừng AI',
                          style: const TextStyle(fontSize: 12),
                        ),
                      ),
                    ],
                  ),
                ],
              ),
            );
          }),
      ],
    );
  }

  void _showSnack(String message, {bool isError = false}) {
    if (!mounted) return;
    final messenger = ScaffoldMessenger.maybeOf(context);
    messenger?.showSnackBar(
      SnackBar(
        content: Text(message),
        backgroundColor: isError ? AppTheme.error : AppTheme.emerald,
        behavior: SnackBarBehavior.floating,
      ),
    );
  }

  Future<void> _testGeminiConnection() async {
    setState(() {
      _isTestingGemini = true;
      _geminiFeedbackMsg = null;
    });
    final result = await ref.read(chatProvider.notifier).testConnection(
          apiKey: _geminiKeyController.text.trim().isEmpty
              ? null
              : _geminiKeyController.text.trim(),
          modelName: _selectedGeminiModel,
        );
    if (!mounted) return;
    setState(() {
      _isTestingGemini = false;
      _geminiFeedbackOk = result['ok'] == true;
      _geminiFeedbackMsg = (result['message'] ?? '').toString();
    });
  }

  Future<void> _saveGeminiConfig() async {
    setState(() {
      _isSavingGemini = true;
      _geminiFeedbackMsg = null;
    });
    try {
      final res = await ref.read(chatProvider.notifier).saveConfig(
            isEnabled: _geminiEnabled,
            apiKey: _geminiKeyController.text.trim().isEmpty
                ? null
                : _geminiKeyController.text.trim(),
            modelName: _selectedGeminiModel,
            systemPrompt: _geminiPromptController.text.trim(),
          );
      if (!mounted) return;
      final ok = res['ok'] == true;
      setState(() {
        _isSavingGemini = false;
        _geminiFeedbackOk = ok;
        _geminiFeedbackMsg = ok
            ? (res['message'] ?? 'Đã lưu cấu hình API Gemini!').toString()
            : (res['message'] ?? 'Lưu cấu hình thất bại').toString();
        if (ok) _geminiKeyController.clear();
      });
      if (ok) {
        _showSnack('Đã lưu cấu hình API Gemini!');
      }
    } catch (e) {
      if (!mounted) return;
      setState(() {
        _isSavingGemini = false;
        _geminiFeedbackOk = false;
        _geminiFeedbackMsg = 'Lỗi lưu cấu hình: $e';
      });
    }
  }

  Future<void> _pickSendTime() async {
    final picked = await showTimePicker(
      context: context,
      initialTime: _sendTime,
    );
    if (picked != null && mounted) {
      setState(() => _sendTime = picked);
    }
  }

  bool _canEditSmtpCredentials(EmailReportConfigModel? cfg) {
    final authState = ref.read(authProvider);
    final isManagerOnly = authState.user != null && !authState.isAdmin;
    return (cfg?.canEditSmtpCredentials ?? true) && !isManagerOnly;
  }

  Map<String, dynamic> _buildEmailPayload(EmailReportConfigModel? cfg) {
    final canEditSmtp = _canEditSmtpCredentials(cfg);
    final payload = <String, dynamic>{
      'isEnabled': _emailEnabled,
      'recipientEmails': _recipientsController.text.trim(),
      'scheduleFrequency': _scheduleFrequency,
      'sendHourLocal': _sendTime.hour,
      'sendMinuteLocal': _sendTime.minute,
      'timeZoneId': 'Asia/Ho_Chi_Minh',
      'includeAiExecutiveSummary': _includeAi,
    };

    if (canEditSmtp) {
      payload['smtpHost'] = 'smtp.gmail.com';
      payload['smtpPort'] = 587;
      payload['useSsl'] = true;
      payload['senderEmail'] = _senderEmailController.text.trim();
      payload['senderName'] = _senderNameController.text.trim().isEmpty
          ? 'KhoXR Báo Cáo Tự Động'
          : _senderNameController.text.trim();
      final rawPass = _appPasswordController.text.trim();
      if (rawPass.isNotEmpty) {
        payload['appPassword'] = _appPasswordController.text;
      }
    }
    return payload;
  }

  Future<bool> _saveEmailConfig({bool silent = false}) async {
    final cfg = ref.read(emailReportProvider).config;
    try {
      final updated = await ref
          .read(emailReportProvider.notifier)
          .updateConfig(_buildEmailPayload(cfg));
      if (mounted) {
        setState(() => _syncEmailFromConfig(updated, force: true));
      }
      if (!silent) {
        _showSnack('Đã lưu cấu hình Báo cáo Email tự động!');
      }
      return true;
    } catch (e) {
      _showSnack(e.toString().replaceFirst('Exception: ', ''), isError: true);
      return false;
    }
  }

  Future<void> _sendEmailNow() async {
    final cfg = ref.read(emailReportProvider).config;
    final canEditSmtp = _canEditSmtpCredentials(cfg);
    final hasTypedPassword = _appPasswordController.text.trim().isNotEmpty;
    final senderChanged =
        _senderEmailController.text.trim() != (cfg?.senderEmail ?? '');

    if (canEditSmtp && (hasTypedPassword || senderChanged)) {
      final saved = await _saveEmailConfig(silent: true);
      if (!saved) return;
    }

    try {
      final typedRecipients = _recipientsController.text.trim();
      final result = await ref.read(emailReportProvider.notifier).sendNow(
            overrideRecipientEmails:
                typedRecipients.isNotEmpty ? typedRecipients : null,
          );
      _showSnack(
        result.message.isNotEmpty
            ? result.message
            : 'Đã gửi báo cáo Email thành công!',
      );
    } catch (e) {
      _showSnack(e.toString().replaceFirst('Exception: ', ''), isError: true);
    }
  }

  @override
  Widget build(BuildContext context) {
    final authState = ref.watch(authProvider);
    final chatState = ref.watch(chatProvider);
    final emailState = ref.watch(emailReportProvider);
    final fbState = ref.watch(facebookConfigProvider);

    final isAdmin = authState.isAdmin;
    final canAccessAutomationTabs =
        authState.user == null || authState.canManageEmailReports;
    final effectiveTab = canAccessAutomationTabs ? _activeTabIndex : 0;

    if (chatState.config != null && !_geminiHydrated) {
      _geminiEnabled = chatState.config!['isEnabled'] != false;
      final m = (chatState.config!['modelName'] ?? '').toString().trim();
      if (m.isNotEmpty) _selectedGeminiModel = m;
      _geminiPromptController.text =
          (chatState.config!['systemPrompt'] ?? '').toString();
      _geminiHydrated = true;
    }

    final cfg = emailState.config;
    if (cfg != null && !_emailHydrated) {
      _syncEmailFromConfig(cfg);
    }

    final fbCfg = fbState.config;
    if (fbCfg != null && !_fbHydrated) {
      _syncFacebookFromConfig(fbCfg);
    }

    final bottomInset = MediaQuery.of(context).viewInsets.bottom;

    return Container(
      constraints: BoxConstraints(
        maxHeight: MediaQuery.of(context).size.height * 0.92,
      ),
      decoration: const BoxDecoration(
        color: AppTheme.warmCanvas,
        borderRadius: BorderRadius.vertical(top: Radius.circular(24)),
      ),
      padding: EdgeInsets.fromLTRB(14, 10, 14, 16 + bottomInset),
      child: Column(
        mainAxisSize: MainAxisSize.min,
        children: [
          Container(
            width: 42,
            height: 4,
            margin: const EdgeInsets.only(bottom: 10),
            decoration: BoxDecoration(
              color: AppTheme.textTertiary.withValues(alpha: 0.4),
              borderRadius: BorderRadius.circular(999),
            ),
          ),
          Row(
            children: [
              Container(
                width: 38,
                height: 38,
                decoration: BoxDecoration(
                  gradient: AppTheme.primaryGradient,
                  borderRadius: BorderRadius.circular(11),
                ),
                child: const Icon(
                  Icons.tune_rounded,
                  color: AppTheme.solarGold,
                  size: 20,
                ),
              ),
              const SizedBox(width: 10),
              const Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      'Trung tâm Cấu hình AI & Tự động hóa',
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: TextStyle(
                        fontSize: 15,
                        fontWeight: FontWeight.w800,
                        color: AppTheme.obsidian,
                      ),
                    ),
                    Text(
                      'API Gemini • Báo cáo Email • Fanpage Facebook',
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: TextStyle(
                        fontSize: 11.5,
                        color: AppTheme.textSecondary,
                      ),
                    ),
                  ],
                ),
              ),
              IconButton(
                onPressed: () => Navigator.of(context).pop(),
                icon: const Icon(Icons.close_rounded),
              ),
            ],
          ),
          const SizedBox(height: 10),
          Container(
            padding: const EdgeInsets.all(4),
            decoration: BoxDecoration(
              color: AppTheme.surfaceVariant,
              borderRadius: BorderRadius.circular(999),
              border: Border.all(color: AppTheme.border),
            ),
            child: Row(
              children: [
                Expanded(
                  child: _HubTabPill(
                    key: const Key('hub_tab_gemini'),
                    label: '1. API Gemini',
                    icon: Icons.auto_awesome_rounded,
                    isSelected: effectiveTab == 0,
                    onTap: () => setState(() => _activeTabIndex = 0),
                  ),
                ),
                if (canAccessAutomationTabs) ...[
                  const SizedBox(width: 4),
                  Expanded(
                    child: _HubTabPill(
                      key: const Key('hub_tab_email'),
                      label: '2. Báo cáo Email',
                      icon: Icons.mark_email_read_rounded,
                      isSelected: effectiveTab == 1,
                      onTap: () => setState(() => _activeTabIndex = 1),
                    ),
                  ),
                  const SizedBox(width: 4),
                  Expanded(
                    child: _HubTabPill(
                      key: const Key('hub_tab_facebook'),
                      label: '3. Fanpage FB',
                      icon: Icons.facebook_rounded,
                      isSelected: effectiveTab == 2,
                      onTap: () => setState(() => _activeTabIndex = 2),
                    ),
                  ),
                ],
              ],
            ),
          ),
          const SizedBox(height: 10),
          Flexible(
            child: SingleChildScrollView(
              child: switch (effectiveTab) {
                0 => _buildGeminiTab(chatState, isAdmin),
                1 => _buildEmailReportTab(emailState, authState, cfg),
                _ => _buildFacebookTab(fbState, authState, fbCfg),
              },
            ),
          ),
        ],
      ),
    );
  }

  Widget _buildGeminiTab(ChatState chatState, bool isAdmin) {
    final modelOptions = List<String>.from(_defaultGeminiModels);
    if (_selectedGeminiModel.isNotEmpty &&
        !modelOptions.contains(_selectedGeminiModel)) {
      modelOptions.insert(0, _selectedGeminiModel);
    }
    final maskedKey = (chatState.config?['maskedApiKey'] ?? '').toString();

    return GlassCard(
      padding: const EdgeInsets.all(14),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          SwitchListTile(
            contentPadding: EdgeInsets.zero,
            activeThumbColor: AppTheme.solarGold,
            activeTrackColor: AppTheme.obsidian,
            title: const Text(
              'Kích hoạt Chatbot AI trên hệ thống',
              style: TextStyle(
                fontSize: 13.5,
                fontWeight: FontWeight.w700,
                color: AppTheme.obsidian,
              ),
            ),
            value: _geminiEnabled,
            onChanged: isAdmin
                ? (val) => setState(() => _geminiEnabled = val)
                : null,
          ),
          if (!isAdmin)
            Container(
              width: double.infinity,
              margin: const EdgeInsets.only(bottom: 10),
              padding: const EdgeInsets.all(10),
              decoration: BoxDecoration(
                color: AppTheme.amberSoft,
                borderRadius: BorderRadius.circular(10),
              ),
              child: const Text(
                'Chỉ tài khoản Quản trị viên (Admin) mới có quyền sửa cấu hình API Key Gemini.',
                style: TextStyle(
                  fontSize: 11.5,
                  color: AppTheme.warning,
                  fontWeight: FontWeight.w600,
                ),
              ),
            ),
          Wrap(
            spacing: 8,
            runSpacing: 4,
            crossAxisAlignment: WrapCrossAlignment.center,
            children: [
              const Text(
                'Gemini API Key',
                style: TextStyle(
                  fontSize: 12,
                  fontWeight: FontWeight.w700,
                  color: AppTheme.textSecondary,
                ),
              ),
              if (maskedKey.isNotEmpty)
                Container(
                  padding: const EdgeInsets.symmetric(
                    horizontal: 8,
                    vertical: 3,
                  ),
                  decoration: BoxDecoration(
                    color: AppTheme.emeraldLight,
                    borderRadius: BorderRadius.circular(999),
                  ),
                  child: Text(
                    'Khóa hiện tại: $maskedKey',
                    style: const TextStyle(
                      fontSize: 10.5,
                      fontWeight: FontWeight.w700,
                      color: AppTheme.emerald,
                    ),
                  ),
                ),
            ],
          ),
          const SizedBox(height: 6),
          TextField(
            key: const Key('hub_gemini_apikey_field'),
            controller: _geminiKeyController,
            enabled: isAdmin,
            obscureText: _obscureGeminiKey,
            decoration: InputDecoration(
              hintText: 'AQ... hoặc AIza... (để trống nếu giữ khóa cũ)',
              prefixIcon: const Icon(Icons.key_rounded),
              suffixIcon: IconButton(
                icon: Icon(
                  _obscureGeminiKey
                      ? Icons.visibility_rounded
                      : Icons.visibility_off_rounded,
                ),
                onPressed: () =>
                    setState(() => _obscureGeminiKey = !_obscureGeminiKey),
              ),
            ),
          ),
          const SizedBox(height: 12),
          DropdownButtonFormField<String>(
            key: const Key('hub_gemini_model_dropdown'),
            initialValue: _selectedGeminiModel,
            isExpanded: true,
            decoration: const InputDecoration(
              labelText: 'Model Gemini sử dụng',
              prefixIcon: Icon(Icons.memory_rounded),
            ),
            items: modelOptions
                .map(
                  (m) => DropdownMenuItem(
                    value: m,
                    child: Text(
                      m,
                      overflow: TextOverflow.ellipsis,
                    ),
                  ),
                )
                .toList(),
            onChanged: isAdmin
                ? (val) {
                    if (val != null) {
                      setState(() => _selectedGeminiModel = val);
                    }
                  }
                : null,
          ),
          const SizedBox(height: 12),
          TextField(
            key: const Key('hub_gemini_prompt_field'),
            controller: _geminiPromptController,
            enabled: isAdmin,
            maxLines: 3,
            decoration: const InputDecoration(
              labelText: 'Chỉ dẫn hệ thống (System Prompt)',
            ),
          ),
          if (_geminiFeedbackMsg != null) ...[
            const SizedBox(height: 10),
            Container(
              width: double.infinity,
              padding: const EdgeInsets.all(10),
              decoration: BoxDecoration(
                color: _geminiFeedbackOk
                    ? AppTheme.successLight
                    : AppTheme.errorLight,
                borderRadius: BorderRadius.circular(12),
              ),
              child: Text(
                _geminiFeedbackMsg!,
                style: TextStyle(
                  fontSize: 12,
                  fontWeight: FontWeight.w600,
                  color:
                      _geminiFeedbackOk ? AppTheme.success : AppTheme.error,
                ),
              ),
            ),
          ],
          if (isAdmin) ...[
            const SizedBox(height: 12),
            LayoutBuilder(
              builder: (context, constraints) {
                final isNarrow = constraints.maxWidth < 340;
                final testBtn = OutlinedButton.icon(
                  key: const Key('hub_gemini_test_btn'),
                  onPressed: _isTestingGemini || _isSavingGemini
                      ? null
                      : _testGeminiConnection,
                  icon: _isTestingGemini
                      ? const SizedBox(
                          width: 14,
                          height: 14,
                          child: CircularProgressIndicator(strokeWidth: 2),
                        )
                      : const Icon(Icons.network_check_rounded, size: 17),
                  label: const FittedBox(
                    fit: BoxFit.scaleDown,
                    child: Text('Kiểm tra API', maxLines: 1),
                  ),
                );

                final saveBtn = ElevatedButton.icon(
                  key: const Key('hub_gemini_save_btn'),
                  style: ElevatedButton.styleFrom(
                    backgroundColor: AppTheme.obsidian,
                    foregroundColor: Colors.white,
                    padding: const EdgeInsets.symmetric(
                      horizontal: 12,
                      vertical: 12,
                    ),
                    shape: RoundedRectangleBorder(
                      borderRadius: BorderRadius.circular(12),
                    ),
                  ),
                  onPressed: _isSavingGemini || _isTestingGemini
                      ? null
                      : _saveGeminiConfig,
                  icon: _isSavingGemini
                      ? const SizedBox(
                          width: 15,
                          height: 15,
                          child: CircularProgressIndicator(
                            strokeWidth: 2,
                            color: Colors.white,
                          ),
                        )
                      : const Icon(Icons.save_rounded, size: 16),
                  label: const FittedBox(
                    fit: BoxFit.scaleDown,
                    child: Text('Lưu cấu hình', maxLines: 1),
                  ),
                );

                if (isNarrow) {
                  return Column(
                    crossAxisAlignment: CrossAxisAlignment.stretch,
                    children: [
                      testBtn,
                      const SizedBox(height: 8),
                      saveBtn,
                    ],
                  );
                }

                return Row(
                  children: [
                    Expanded(child: testBtn),
                    const SizedBox(width: 8),
                    Expanded(child: saveBtn),
                  ],
                );
              },
            ),
          ],
        ],
      ),
    );
  }

  Widget _buildEmailReportTab(
    EmailReportConfigState emailState,
    AuthState authState,
    EmailReportConfigModel? cfg,
  ) {
    if (emailState.isLoading && cfg == null) {
      return const Center(
        child: Padding(
          padding: EdgeInsets.all(28),
          child: CircularProgressIndicator(),
        ),
      );
    }

    final isManagerOnly = authState.user != null && !authState.isAdmin;
    final canEditSmtp =
        (cfg?.canEditSmtpCredentials ?? true) && !isManagerOnly;
    final hasAppPass = cfg?.hasAppPassword ?? false;
    final timeStr =
        '${_sendTime.hour.toString().padLeft(2, '0')}:${_sendTime.minute.toString().padLeft(2, '0')}';

    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        if (emailState.errorMessage != null)
          Container(
            width: double.infinity,
            margin: const EdgeInsets.only(bottom: 10),
            padding: const EdgeInsets.all(10),
            decoration: BoxDecoration(
              color: AppTheme.errorLight,
              borderRadius: BorderRadius.circular(12),
            ),
            child: Text(
              emailState.errorMessage!,
              style: const TextStyle(
                color: AppTheme.error,
                fontSize: 12,
                fontWeight: FontWeight.w600,
              ),
            ),
          ),
        GlassCard(
          padding: const EdgeInsets.all(14),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              SwitchListTile(
                contentPadding: EdgeInsets.zero,
                activeThumbColor: AppTheme.solarGold,
                activeTrackColor: AppTheme.obsidian,
                title: const Text(
                  'Bật gửi báo cáo tự động',
                  style: TextStyle(
                    fontSize: 13.5,
                    fontWeight: FontWeight.w700,
                    color: AppTheme.obsidian,
                  ),
                ),
                subtitle: Text(
                  _emailEnabled
                      ? 'Sẽ gửi lúc $timeStr (${_scheduleFrequency == 'Weekly' ? 'Hàng tuần - Chủ nhật' : 'Hàng ngày'})'
                      : 'Đang tạm tắt lịch gửi tự động',
                  style: const TextStyle(
                    fontSize: 11.5,
                    color: AppTheme.textSecondary,
                  ),
                ),
                value: _emailEnabled,
                onChanged: (val) => setState(() => _emailEnabled = val),
              ),
              if (!canEditSmtp)
                Container(
                  width: double.infinity,
                  margin: const EdgeInsets.only(bottom: 10),
                  padding: const EdgeInsets.all(10),
                  decoration: BoxDecoration(
                    color: AppTheme.amberSoft,
                    borderRadius: BorderRadius.circular(10),
                  ),
                  child: const Text(
                    'Vai trò Manager: Chỉ Admin được thay đổi Gmail gửi & App Password. Bạn vẫn có thể chỉnh email nhận, giờ gửi và bấm Gửi báo cáo ngay.',
                    style: TextStyle(
                      fontSize: 11.5,
                      color: AppTheme.warning,
                      fontWeight: FontWeight.w600,
                    ),
                  ),
                ),
              const SizedBox(height: 4),
              TextField(
                key: const Key('email_rep_sender_email_field'),
                controller: _senderEmailController,
                enabled: canEditSmtp,
                keyboardType: TextInputType.emailAddress,
                decoration: const InputDecoration(
                  labelText: 'Gmail gửi',
                  hintText: 'baocao.khoxr@gmail.com',
                  prefixIcon: Icon(Icons.alternate_email_rounded),
                ),
              ),
              const SizedBox(height: 10),
              Wrap(
                spacing: 8,
                runSpacing: 4,
                crossAxisAlignment: WrapCrossAlignment.center,
                children: [
                  const Text(
                    'App Password 16 ký tự',
                    style: TextStyle(
                      fontSize: 12,
                      fontWeight: FontWeight.w700,
                      color: AppTheme.textSecondary,
                    ),
                  ),
                  Container(
                    padding: const EdgeInsets.symmetric(
                      horizontal: 8,
                      vertical: 3,
                    ),
                    decoration: BoxDecoration(
                      color: hasAppPass
                          ? AppTheme.emeraldLight
                          : AppTheme.surfaceVariant,
                      borderRadius: BorderRadius.circular(999),
                    ),
                    child: Text(
                      hasAppPass
                          ? 'Đã lưu mật khẩu mã hóa'
                          : 'Chưa lưu mật khẩu',
                      style: TextStyle(
                        fontSize: 10.5,
                        fontWeight: FontWeight.w700,
                        color: hasAppPass
                            ? AppTheme.emerald
                            : AppTheme.textSecondary,
                      ),
                    ),
                  ),
                ],
              ),
              const SizedBox(height: 6),
              TextField(
                key: const Key('email_rep_app_password_field'),
                controller: _appPasswordController,
                enabled: canEditSmtp,
                obscureText: true,
                decoration: InputDecoration(
                  hintText: hasAppPass
                      ? 'Để trống để giữ mật khẩu cũ'
                      : 'xxxx xxxx xxxx xxxx',
                  prefixIcon: const Icon(Icons.key_rounded),
                ),
              ),
              const SizedBox(height: 10),
              TextField(
                key: const Key('email_rep_sender_name_field'),
                controller: _senderNameController,
                enabled: canEditSmtp,
                decoration: const InputDecoration(
                  labelText: 'Tên hiển thị người gửi',
                  hintText: 'KhoXR Báo Cáo Tự Động',
                  prefixIcon: Icon(Icons.badge_outlined),
                ),
              ),
              const SizedBox(height: 10),
              TextField(
                key: const Key('email_rep_recipients_field'),
                controller: _recipientsController,
                maxLines: 2,
                minLines: 1,
                keyboardType: TextInputType.emailAddress,
                decoration: const InputDecoration(
                  labelText: 'Danh sách Email nhận (cách nhau dấu phẩy)',
                  hintText: 'giamdoc@congty.vn, quanly@congty.vn',
                  prefixIcon: Icon(Icons.group_outlined),
                ),
              ),
              const SizedBox(height: 12),
              Wrap(
                spacing: 8,
                runSpacing: 8,
                crossAxisAlignment: WrapCrossAlignment.center,
                children: [
                  ChoiceChip(
                    label: const Text('Hàng ngày'),
                    selected: _scheduleFrequency == 'Daily',
                    onSelected: (_) =>
                        setState(() => _scheduleFrequency = 'Daily'),
                  ),
                  ChoiceChip(
                    label: const Text('Hàng tuần'),
                    selected: _scheduleFrequency == 'Weekly',
                    onSelected: (_) =>
                        setState(() => _scheduleFrequency = 'Weekly'),
                  ),
                  OutlinedButton.icon(
                    onPressed: _pickSendTime,
                    icon: const Icon(Icons.schedule_rounded, size: 16),
                    label: Text(
                      'Giờ gửi $timeStr',
                      style: const TextStyle(
                        fontSize: 12.5,
                        fontWeight: FontWeight.w700,
                      ),
                    ),
                  ),
                ],
              ),
              SwitchListTile(
                contentPadding: EdgeInsets.zero,
                activeThumbColor: AppTheme.solarGold,
                activeTrackColor: AppTheme.obsidian,
                title: const Text(
                  'Kèm AI phân tích & đề xuất',
                  style: TextStyle(fontSize: 13, fontWeight: FontWeight.w600),
                ),
                value: _includeAi,
                onChanged: (val) => setState(() => _includeAi = val),
              ),
              const SizedBox(height: 8),
              LayoutBuilder(
                builder: (context, constraints) {
                  final isNarrow = constraints.maxWidth < 340;
                  final saveButton = ElevatedButton.icon(
                    key: const Key('email_rep_save_btn'),
                    style: ElevatedButton.styleFrom(
                      backgroundColor: AppTheme.obsidian,
                      foregroundColor: Colors.white,
                      padding: const EdgeInsets.symmetric(
                        horizontal: 12,
                        vertical: 12,
                      ),
                      shape: RoundedRectangleBorder(
                        borderRadius: BorderRadius.circular(12),
                      ),
                    ),
                    onPressed: emailState.isSubmitting
                        ? null
                        : () => _saveEmailConfig(),
                    icon: emailState.isSaving
                        ? const SizedBox(
                            width: 15,
                            height: 15,
                            child: CircularProgressIndicator(
                              strokeWidth: 2,
                              color: Colors.white,
                            ),
                          )
                        : const Icon(Icons.save_rounded, size: 16),
                    label: const FittedBox(
                      fit: BoxFit.scaleDown,
                      child: Text('Lưu cấu hình', maxLines: 1),
                    ),
                  );

                  final sendNowButton = ElevatedButton(
                    key: const Key('email_rep_send_now_btn'),
                    style: ElevatedButton.styleFrom(
                      backgroundColor: AppTheme.solarGold,
                      foregroundColor: AppTheme.obsidian,
                      padding: const EdgeInsets.symmetric(
                        horizontal: 12,
                        vertical: 12,
                      ),
                      shape: RoundedRectangleBorder(
                        borderRadius: BorderRadius.circular(12),
                      ),
                    ),
                    onPressed:
                        emailState.isSubmitting ? null : _sendEmailNow,
                    child: emailState.isSending
                        ? const SizedBox(
                            width: 16,
                            height: 16,
                            child: CircularProgressIndicator(
                              strokeWidth: 2,
                              color: AppTheme.obsidian,
                            ),
                          )
                        : const FittedBox(
                            fit: BoxFit.scaleDown,
                            child: Text(
                              '🚀 Gửi báo cáo ngay',
                              maxLines: 1,
                              style: TextStyle(fontWeight: FontWeight.w800),
                            ),
                          ),
                  );

                  if (isNarrow) {
                    return Column(
                      crossAxisAlignment: CrossAxisAlignment.stretch,
                      children: [
                        saveButton,
                        const SizedBox(height: 8),
                        sendNowButton,
                      ],
                    );
                  }

                  return Row(
                    children: [
                      Expanded(child: saveButton),
                      const SizedBox(width: 8),
                      Expanded(child: sendNowButton),
                    ],
                  );
                },
              ),
            ],
          ),
        ),
        if (cfg?.lastRunMessage != null && cfg!.lastRunMessage!.isNotEmpty) ...[
          const SizedBox(height: 10),
          GlassCard(
            padding: const EdgeInsets.all(12),
            variant: GlassCardVariant.milky,
            child: Row(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Icon(
                  cfg.lastRunStatus?.toLowerCase() == 'success'
                      ? Icons.check_circle_rounded
                      : Icons.error_outline_rounded,
                  color: cfg.lastRunStatus?.toLowerCase() == 'success'
                      ? AppTheme.emerald
                      : AppTheme.error,
                  size: 18,
                ),
                const SizedBox(width: 8),
                Expanded(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      if (cfg.lastRunStatus != null)
                        Text(
                          'Trạng thái gần nhất: ${cfg.lastRunStatus}',
                          style: const TextStyle(
                            fontSize: 11.5,
                            fontWeight: FontWeight.w700,
                            color: AppTheme.obsidian,
                          ),
                        ),
                      Text(
                        cfg.lastRunMessage!,
                        style: const TextStyle(
                          fontSize: 12,
                          color: AppTheme.textPrimary,
                        ),
                      ),
                    ],
                  ),
                ),
              ],
            ),
          ),
        ],
        const SizedBox(height: 12),
        const Text(
          'Lịch sử 5 lần gửi gần nhất',
          style: TextStyle(
            fontSize: 13.5,
            fontWeight: FontWeight.w800,
            color: AppTheme.obsidian,
          ),
        ),
        const SizedBox(height: 8),
        if (emailState.logs.isEmpty)
          const GlassCard(
            padding: EdgeInsets.all(14),
            child: Text(
              'Chưa có lịch sử gửi email báo cáo.',
              style: TextStyle(
                fontSize: 12,
                color: AppTheme.textSecondary,
              ),
            ),
          )
        else
          ...emailState.logs.take(5).map((log) {
            final df = DateFormat('dd/MM HH:mm');
            final localTime = log.createdAtUtc?.toLocal();
            final timeLabel = localTime != null ? df.format(localTime) : '--';
            return Padding(
              padding: const EdgeInsets.only(bottom: 8),
              child: GlassCard(
                padding: const EdgeInsets.all(11),
                child: Row(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Icon(
                      log.isSuccess
                          ? Icons.mark_email_read_rounded
                          : Icons.mail_lock_rounded,
                      color: log.isSuccess ? AppTheme.emerald : AppTheme.error,
                      size: 18,
                    ),
                    const SizedBox(width: 10),
                    Expanded(
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Text(
                            log.subject,
                            maxLines: 1,
                            overflow: TextOverflow.ellipsis,
                            style: const TextStyle(
                              fontSize: 12.5,
                              fontWeight: FontWeight.w700,
                              color: AppTheme.obsidian,
                            ),
                          ),
                          const SizedBox(height: 2),
                          Text(
                            '${log.triggerType == 'Scheduled' ? 'Định kỳ' : 'Gửi ngay'} • $timeLabel • ${log.recipients}',
                            maxLines: 2,
                            overflow: TextOverflow.ellipsis,
                            style: const TextStyle(
                              fontSize: 11,
                              color: AppTheme.textSecondary,
                            ),
                          ),
                          if (log.errorSummary != null &&
                              log.errorSummary!.isNotEmpty)
                            Padding(
                              padding: const EdgeInsets.only(top: 3),
                              child: Text(
                                log.errorSummary!,
                                style: const TextStyle(
                                  fontSize: 11,
                                  color: AppTheme.error,
                                ),
                              ),
                            ),
                        ],
                      ),
                    ),
                  ],
                ),
              ),
            );
          }),
      ],
    );
  }

  Widget _buildFacebookTab(
    FacebookConfigState fbState,
    AuthState authState,
    FacebookPageConfigModel? cfg,
  ) {
    if (fbState.isLoading && cfg == null) {
      return const Center(
        child: Padding(
          padding: EdgeInsets.all(28),
          child: CircularProgressIndicator(),
        ),
      );
    }

    final isManagerOnly = authState.user != null && !authState.isAdmin;
    final canEditCreds =
        (cfg?.canEditPageCredentials ?? true) && !isManagerOnly;
    final hasToken = cfg?.hasPageAccessToken ?? false;
    final timeStr =
        '${_fbScheduleTime.hour.toString().padLeft(2, '0')}:${_fbScheduleTime.minute.toString().padLeft(2, '0')}';

    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        if (fbState.errorMessage != null)
          Container(
            width: double.infinity,
            margin: const EdgeInsets.only(bottom: 10),
            padding: const EdgeInsets.all(10),
            decoration: BoxDecoration(
              color: AppTheme.errorLight,
              borderRadius: BorderRadius.circular(12),
            ),
            child: Text(
              fbState.errorMessage!,
              style: const TextStyle(
                color: AppTheme.error,
                fontSize: 12,
                fontWeight: FontWeight.w600,
              ),
            ),
          ),
        GlassCard(
          padding: const EdgeInsets.all(14),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              SwitchListTile(
                contentPadding: EdgeInsets.zero,
                activeThumbColor: AppTheme.solarGold,
                activeTrackColor: AppTheme.obsidian,
                title: const Text(
                  'Tự động đăng Fanpage hằng ngày',
                  style: TextStyle(
                    fontSize: 13.5,
                    fontWeight: FontWeight.w700,
                    color: AppTheme.obsidian,
                  ),
                ),
                subtitle: Text(
                  _fbAutoPostEnabled
                      ? 'AI tự chọn hàng và đăng lúc $timeStr hằng ngày'
                      : 'Đang tạm tắt tự động đăng bài',
                  style: const TextStyle(
                    fontSize: 11.5,
                    color: AppTheme.textSecondary,
                  ),
                ),
                value: _fbAutoPostEnabled,
                onChanged: (val) => setState(() => _fbAutoPostEnabled = val),
              ),
              if (!canEditCreds)
                Container(
                  width: double.infinity,
                  margin: const EdgeInsets.only(bottom: 10),
                  padding: const EdgeInsets.all(10),
                  decoration: BoxDecoration(
                    color: AppTheme.amberSoft,
                    borderRadius: BorderRadius.circular(10),
                  ),
                  child: const Text(
                    'Vai trò Manager: Chỉ Admin được đổi Page ID & Page Access Token. Bạn vẫn có thể chỉnh lịch đăng, điều kiện hàng, CTA và kiểm tra kết nối.',
                    style: TextStyle(
                      fontSize: 11.5,
                      color: AppTheme.warning,
                      fontWeight: FontWeight.w600,
                    ),
                  ),
                ),
              const SizedBox(height: 4),
              TextField(
                key: const Key('fb_cfg_page_id_field'),
                controller: _fbPageIdController,
                enabled: canEditCreds,
                decoration: const InputDecoration(
                  labelText: 'Facebook Page ID',
                  hintText: 'VD: 109876543210987',
                  prefixIcon: Icon(Icons.facebook_rounded),
                ),
              ),
              const SizedBox(height: 10),
              TextField(
                key: const Key('fb_cfg_page_name_field'),
                controller: _fbPageNameController,
                enabled: canEditCreds,
                decoration: const InputDecoration(
                  labelText: 'Tên Fanpage hiển thị',
                  hintText: 'KhoXR Official Store',
                  prefixIcon: Icon(Icons.storefront_rounded),
                ),
              ),
              const SizedBox(height: 10),
              Wrap(
                spacing: 8,
                runSpacing: 4,
                crossAxisAlignment: WrapCrossAlignment.center,
                children: [
                  const Text(
                    'Page Access Token',
                    style: TextStyle(
                      fontSize: 12,
                      fontWeight: FontWeight.w700,
                      color: AppTheme.textSecondary,
                    ),
                  ),
                  Container(
                    padding: const EdgeInsets.symmetric(
                      horizontal: 8,
                      vertical: 3,
                    ),
                    decoration: BoxDecoration(
                      color: hasToken
                          ? AppTheme.emeraldLight
                          : AppTheme.surfaceVariant,
                      borderRadius: BorderRadius.circular(999),
                    ),
                    child: Text(
                      hasToken ? 'Đã lưu Token mã hóa' : 'Chưa lưu Token',
                      style: TextStyle(
                        fontSize: 10.5,
                        fontWeight: FontWeight.w700,
                        color: hasToken
                            ? AppTheme.emerald
                            : AppTheme.textSecondary,
                      ),
                    ),
                  ),
                ],
              ),
              const SizedBox(height: 6),
              TextField(
                key: const Key('fb_cfg_page_token_field'),
                controller: _fbTokenController,
                enabled: canEditCreds,
                obscureText: _obscureFbToken,
                decoration: InputDecoration(
                  hintText: hasToken
                      ? 'Để trống nếu giữ Token cũ'
                      : 'EAA... (copy access_token từ me/accounts)',
                  helperText:
                      'Dùng access_token của Trang trong Edge me/accounts (hoặc bấm Kiểm tra Page để tự quy đổi nếu lỡ nhập Mã người dùng).',
                  helperMaxLines: 2,
                  prefixIcon: const Icon(Icons.key_rounded),
                  suffixIcon: IconButton(
                    icon: Icon(
                      _obscureFbToken
                          ? Icons.visibility_rounded
                          : Icons.visibility_off_rounded,
                    ),
                    onPressed: () =>
                        setState(() => _obscureFbToken = !_obscureFbToken),
                  ),
                ),
              ),
              const SizedBox(height: 10),
              TextField(
                controller: _fbGraphVersionController,
                enabled: canEditCreds,
                decoration: const InputDecoration(
                  labelText: 'Meta Graph API Version',
                  hintText: 'v22.0',
                  prefixIcon: Icon(Icons.api_rounded),
                ),
              ),
              const SizedBox(height: 10),
              DropdownButtonFormField<String>(
                key: const Key('fb_cfg_trigger_dropdown'),
                initialValue: _fbTriggerType,
                isExpanded: true,
                decoration: const InputDecoration(
                  labelText: 'Điều kiện chọn hàng tự động',
                  prefixIcon: Icon(Icons.filter_alt_outlined),
                ),
                items: const [
                  DropdownMenuItem(
                    value: 'NearExpiryAndNew',
                    child: Text(
                      'Hàng cận hạn & Hàng mới về',
                      overflow: TextOverflow.ellipsis,
                    ),
                  ),
                  DropdownMenuItem(
                    value: 'NearExpiry',
                    child: Text(
                      'Chỉ hàng cận hạn (<= 30 ngày)',
                      overflow: TextOverflow.ellipsis,
                    ),
                  ),
                  DropdownMenuItem(
                    value: 'NewArrival',
                    child: Text(
                      'Chỉ hàng mới nhập (3 ngày)',
                      overflow: TextOverflow.ellipsis,
                    ),
                  ),
                ],
                onChanged: (val) {
                  if (val != null) setState(() => _fbTriggerType = val);
                },
              ),
              const SizedBox(height: 10),
              OutlinedButton.icon(
                onPressed: _pickFacebookScheduleTime,
                icon: const Icon(Icons.schedule_rounded, size: 16),
                label: Text(
                  'Giờ đăng $timeStr',
                  style: const TextStyle(
                    fontSize: 12.5,
                    fontWeight: FontWeight.w700,
                  ),
                ),
              ),
              const SizedBox(height: 10),
              TextField(
                controller: _fbCtaController,
                maxLines: 2,
                minLines: 1,
                decoration: const InputDecoration(
                  labelText: 'Lời kêu gọi hành động mặc định (CTA)',
                  prefixIcon: Icon(Icons.campaign_outlined),
                ),
              ),
              if (fbState.verifyResult != null) ...[
                const SizedBox(height: 10),
                Container(
                  width: double.infinity,
                  padding: const EdgeInsets.all(10),
                  decoration: BoxDecoration(
                    color: fbState.verifyResult!.success
                        ? AppTheme.successLight
                        : AppTheme.errorLight,
                    borderRadius: BorderRadius.circular(12),
                  ),
                  child: Text(
                    fbState.verifyResult!.message,
                    style: TextStyle(
                      fontSize: 12,
                      fontWeight: FontWeight.w600,
                      color: fbState.verifyResult!.success
                          ? AppTheme.success
                          : AppTheme.error,
                    ),
                  ),
                ),
              ],
              const SizedBox(height: 12),
              LayoutBuilder(
                builder: (context, constraints) {
                  final isNarrow = constraints.maxWidth < 340;
                  final verifyBtn = OutlinedButton.icon(
                    key: const Key('fb_cfg_verify_btn'),
                    onPressed:
                        fbState.isSubmitting ? null : _verifyFacebookConnection,
                    icon: fbState.isVerifying
                        ? const SizedBox(
                            width: 14,
                            height: 14,
                            child: CircularProgressIndicator(strokeWidth: 2),
                          )
                        : const Icon(Icons.verified_user_outlined, size: 17),
                    label: const FittedBox(
                      fit: BoxFit.scaleDown,
                      child: Text('Kiểm tra Page', maxLines: 1),
                    ),
                  );

                  final saveBtn = ElevatedButton.icon(
                    key: const Key('fb_cfg_save_btn'),
                    style: ElevatedButton.styleFrom(
                      backgroundColor: AppTheme.obsidian,
                      foregroundColor: Colors.white,
                      padding: const EdgeInsets.symmetric(
                        horizontal: 12,
                        vertical: 12,
                      ),
                      shape: RoundedRectangleBorder(
                        borderRadius: BorderRadius.circular(12),
                      ),
                    ),
                    onPressed: fbState.isSubmitting ? null : _saveFacebookConfig,
                    icon: fbState.isSaving
                        ? const SizedBox(
                            width: 15,
                            height: 15,
                            child: CircularProgressIndicator(
                              strokeWidth: 2,
                              color: Colors.white,
                            ),
                          )
                        : const Icon(Icons.save_rounded, size: 16),
                    label: const FittedBox(
                      fit: BoxFit.scaleDown,
                      child: Text('Lưu cấu hình', maxLines: 1),
                    ),
                  );

                  if (isNarrow) {
                    return Column(
                      crossAxisAlignment: CrossAxisAlignment.stretch,
                      children: [
                        verifyBtn,
                        const SizedBox(height: 8),
                        saveBtn,
                      ],
                    );
                  }

                  return Row(
                    children: [
                      Expanded(child: verifyBtn),
                      const SizedBox(width: 8),
                      Expanded(child: saveBtn),
                    ],
                  );
                },
              ),
            ],
          ),
        ),
        _buildMessengerBotSection(fbState, canEditCreds, ref.watch(authProvider).isAdmin),
        if (cfg?.lastRunMessage != null && cfg!.lastRunMessage!.isNotEmpty) ...[
          const SizedBox(height: 10),
          GlassCard(
            padding: const EdgeInsets.all(12),
            variant: GlassCardVariant.milky,
            child: Row(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Icon(
                  cfg.lastRunStatus?.toLowerCase() == 'success'
                      ? Icons.check_circle_rounded
                      : Icons.error_outline_rounded,
                  color: cfg.lastRunStatus?.toLowerCase() == 'success'
                      ? AppTheme.emerald
                      : AppTheme.error,
                  size: 18,
                ),
                const SizedBox(width: 8),
                Expanded(
                  child: Text(
                    cfg.lastRunMessage!,
                    style: const TextStyle(
                      fontSize: 12,
                      color: AppTheme.textPrimary,
                    ),
                  ),
                ),
              ],
            ),
          ),
        ],
        const SizedBox(height: 12),
        const Text(
          'Lịch sử 10 bài đã đăng Fanpage gần nhất',
          style: TextStyle(
            fontSize: 13.5,
            fontWeight: FontWeight.w800,
            color: AppTheme.obsidian,
          ),
        ),
        const SizedBox(height: 8),
        if (fbState.logs.isEmpty)
          const GlassCard(
            padding: EdgeInsets.all(14),
            child: Text(
              'Chưa có lịch sử đăng bài Fanpage.',
              style: TextStyle(fontSize: 12, color: AppTheme.textSecondary),
            ),
          )
        else
          ...fbState.logs.take(10).map((log) {
            final df = DateFormat('dd/MM HH:mm');
            final localTime = log.createdAtUtc?.toLocal();
            final timeLabel = localTime != null ? df.format(localTime) : '--';
            return Padding(
              padding: const EdgeInsets.only(bottom: 8),
              child: GlassCard(
                padding: const EdgeInsets.all(11),
                child: Row(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Icon(
                      log.isSuccess
                          ? Icons.facebook_rounded
                          : Icons.error_outline_rounded,
                      color: log.isSuccess
                          ? const Color(0xFF1877F2)
                          : AppTheme.error,
                      size: 18,
                    ),
                    const SizedBox(width: 10),
                    Expanded(
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Text(
                            log.productName ?? 'Bài đăng Fanpage',
                            maxLines: 1,
                            overflow: TextOverflow.ellipsis,
                            style: const TextStyle(
                              fontSize: 12.5,
                              fontWeight: FontWeight.w700,
                              color: AppTheme.obsidian,
                            ),
                          ),
                          const SizedBox(height: 2),
                          Text(
                            '${log.triggerType == 'ScheduledAutoPost' ? 'Tự động AI' : 'Đăng tay'} • $timeLabel • ${log.hasPhoto ? 'Kèm ảnh' : 'Chỉ chữ'}',
                            maxLines: 1,
                            overflow: TextOverflow.ellipsis,
                            style: const TextStyle(
                              fontSize: 11,
                              color: AppTheme.textSecondary,
                            ),
                          ),
                          if (log.facebookPostId != null &&
                              log.facebookPostId!.isNotEmpty)
                            Text(
                              'Post ID: ${log.facebookPostId}',
                              maxLines: 1,
                              overflow: TextOverflow.ellipsis,
                              style: const TextStyle(
                                fontSize: 11,
                                color: AppTheme.emerald,
                                fontWeight: FontWeight.w600,
                              ),
                            ),
                          if (log.errorSummary != null &&
                              log.errorSummary!.isNotEmpty)
                            Padding(
                              padding: const EdgeInsets.only(top: 3),
                              child: Text(
                                log.errorSummary!,
                                style: const TextStyle(
                                  fontSize: 11,
                                  color: AppTheme.error,
                                ),
                              ),
                            ),
                        ],
                      ),
                    ),
                  ],
                ),
              ),
            );
          }),
      ],
    );
  }
}

class _HubTabPill extends StatelessWidget {
  final String label;
  final IconData icon;
  final bool isSelected;
  final VoidCallback onTap;

  const _HubTabPill({
    super.key,
    required this.label,
    required this.icon,
    required this.isSelected,
    required this.onTap,
  });

  @override
  Widget build(BuildContext context) {
    return InkWell(
      borderRadius: BorderRadius.circular(999),
      onTap: onTap,
      child: AnimatedContainer(
        duration: const Duration(milliseconds: 180),
        padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 8),
        decoration: BoxDecoration(
          color: isSelected ? AppTheme.obsidian : Colors.transparent,
          borderRadius: BorderRadius.circular(999),
        ),
        child: Row(
          mainAxisAlignment: MainAxisAlignment.center,
          children: [
            Icon(
              icon,
              size: 15,
              color: isSelected ? AppTheme.solarGold : AppTheme.textSecondary,
            ),
            const SizedBox(width: 5),
            Flexible(
              child: FittedBox(
                fit: BoxFit.scaleDown,
                child: Text(
                  label,
                  maxLines: 1,
                  style: TextStyle(
                    fontSize: 12,
                    fontWeight: FontWeight.w700,
                    color: isSelected ? AppTheme.solarGold : AppTheme.obsidian,
                  ),
                ),
              ),
            ),
          ],
        ),
      ),
    );
  }
}
