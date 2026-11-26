import 'dart:convert';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import '../../../core/api/api_client.dart' as http;
import '../../../core/constants/api_constants.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../../auth/providers/auth_provider.dart';

class _ChatMessage {
  final bool isUser;
  final String text;
  final String? meta;

  _ChatMessage({
    required this.isUser,
    required this.text,
    this.meta,
  });
}

class AiChatScreen extends ConsumerStatefulWidget {
  final bool openConfigOnStart;

  const AiChatScreen({super.key, this.openConfigOnStart = false});

  @override
  ConsumerState<AiChatScreen> createState() => _AiChatScreenState();
}

class _AiChatScreenState extends ConsumerState<AiChatScreen> {
  final TextEditingController _inputController = TextEditingController();
  final ScrollController _scrollController = ScrollController();

  final List<_ChatMessage> _messages = [
    _ChatMessage(
      isUser: false,
      text:
          'Xin chào! Tôi là Trợ lý AI KhoXR kết nối trực tiếp dữ liệu máy chủ.\n'
          'Bạn có thể hỏi về tồn kho thấp, hàng sắp hết hạn, đơn hàng, doanh thu, công nợ, khách hàng hoặc nhà cung cấp.',
    ),
  ];

  bool _isSending = false;
  String _activeModel = 'gemini-3.5-flash';
  bool _isEnabled = true;
  bool _hasApiKey = true;

  static const List<String> _quickPrompts = [
    'Thống kê tồn kho thấp cần nhập thêm?',
    'Có sản phẩm nào sắp hết hạn hoặc quá hạn?',
    'Tóm tắt doanh thu, lợi nhuận và công nợ?',
    'Các đơn hàng đang chờ xử lý?',
  ];

  @override
  void initState() {
    super.initState();
    _loadConfigSummary().then((_) {
      if (widget.openConfigOnStart && mounted) {
        _showApiConfigDialog();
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

  Future<Map<String, dynamic>?> _loadConfigSummary() async {
    try {
      final resp = await http.get(
        Uri.parse(ApiConstants.chatConfigUrl),
        timeout: const Duration(seconds: 12),
      );
      if (resp.statusCode == 200) {
        final data = jsonDecode(resp.body) as Map<String, dynamic>;
        if (mounted) {
          setState(() {
            _activeModel = (data['modelName'] ?? 'gemini-3.5-flash').toString();
            _isEnabled = data['isEnabled'] != false;
            _hasApiKey = data['hasApiKey'] == true;
          });
        }
        return data;
      }
    } catch (_) {}
    return null;
  }

  Future<void> _sendMessage(String rawText) async {
    final text = rawText.trim();
    if (text.isEmpty || _isSending) return;

    _inputController.clear();
    final historyPayload = _messages
        .skip(1)
        .map((m) => {'role': m.isUser ? 'user' : 'model', 'text': m.text})
        .toList();

    setState(() {
      _messages.add(_ChatMessage(isUser: true, text: text));
      _isSending = true;
    });
    _scrollToBottom();

    try {
      final resp = await http.post(
        Uri.parse(ApiConstants.chatAskUrl),
        body: jsonEncode({
          'message': text,
          'history': historyPayload.length > 6
              ? historyPayload.sublist(historyPayload.length - 6)
              : historyPayload,
        }),
        timeout: const Duration(seconds: 22),
      );

      final data = jsonDecode(resp.body) as Map<String, dynamic>;
      if (!mounted) return;

      if (resp.statusCode == 200) {
        final reply = (data['reply'] ?? 'Không có phản hồi.').toString();
        final modelUsed = (data['modelUsed'] ?? _activeModel).toString();
        setState(() {
          _messages.add(
            _ChatMessage(
              isUser: false,
              text: reply,
              meta: 'Model: $modelUsed • Dữ liệu máy chủ',
            ),
          );
        });
      } else {
        setState(() {
          _messages.add(
            _ChatMessage(
              isUser: false,
              text: 'Lỗi: ${data['message'] ?? 'HTTP ${resp.statusCode}'}',
            ),
          );
        });
      }
    } catch (e) {
      if (!mounted) return;
      setState(() {
        _messages.add(
          _ChatMessage(
            isUser: false,
            text: 'Không thể kết nối tới Chatbot trên máy chủ: $e',
          ),
        );
      });
    } finally {
      if (mounted) {
        setState(() => _isSending = false);
        _scrollToBottom();
      }
    }
  }

  Future<void> _showApiConfigDialog() async {
    final config = await _loadConfigSummary();
    if (!mounted) return;

    final isAdmin = ref.read(authProvider).isAdmin;
    final keyController = TextEditingController(
      text: (config?['apiKey'] ?? '').toString(),
    );
    final promptController = TextEditingController(
      text: (config?['systemPrompt'] ?? '').toString(),
    );

    final List<String> modelOptions = [
      'gemini-3.5-flash',
      'gemini-3.5-flash-lite',
      'gemini-3.6-flash',
      'gemini-3.1-flash-lite',
      'gemini-flash-lite-latest',
      'gemini-3.7-flash',
      'gemini-3.8-flash',
      'gemini-flash-latest',
      'gemini-3-flash-preview',
      'gemini-3.1-pro-preview',
      'gemini-4-hydrogen',
    ];
    String selectedModel = (config?['modelName'] ?? _activeModel).toString();
    if (!modelOptions.contains(selectedModel)) {
      modelOptions.insert(0, selectedModel);
    }

    bool enabled = config?['isEnabled'] != false;
    bool obscureKey = true;
    bool isTesting = false;
    bool isSaving = false;
    String? testMsg;
    bool testOk = false;

    await showDialog(
      context: context,
      builder: (ctx) => StatefulBuilder(
        builder: (ctx, setDialogState) {
          return AlertDialog(
            title: Row(
              children: [
                Container(
                  width: 34,
                  height: 34,
                  decoration: const BoxDecoration(
                    color: AppTheme.obsidian,
                    shape: BoxShape.circle,
                  ),
                  child: const Icon(
                    Icons.vpn_key_rounded,
                    color: AppTheme.solarGold,
                    size: 18,
                  ),
                ),
                const SizedBox(width: 10),
                const Expanded(
                  child: Text(
                    'Quản lý API Gemini',
                    style: TextStyle(fontSize: 17, fontWeight: FontWeight.w700),
                  ),
                ),
              ],
            ),
            content: SingleChildScrollView(
              child: Column(
                mainAxisSize: MainAxisSize.min,
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  SwitchListTile(
                    contentPadding: EdgeInsets.zero,
                    title: const Text(
                      'Kích hoạt Chatbot AI',
                      style: TextStyle(fontSize: 13.5, fontWeight: FontWeight.w700),
                    ),
                    value: enabled,
                    onChanged: isAdmin
                        ? (val) => setDialogState(() => enabled = val)
                        : null,
                  ),
                  const SizedBox(height: 8),
                  if (config?['maskedApiKey'] != null &&
                      config!['maskedApiKey'].toString().isNotEmpty)
                    Padding(
                      padding: const EdgeInsets.only(bottom: 6),
                      child: Text(
                        'Khóa trên máy chủ: ${config['maskedApiKey']}',
                        style: const TextStyle(
                          fontSize: 11.5,
                          color: AppTheme.textSecondary,
                        ),
                      ),
                    ),
                  TextField(
                    controller: keyController,
                    enabled: isAdmin,
                    obscureText: obscureKey,
                    decoration: InputDecoration(
                      labelText: 'Gemini API Key',
                      hintText: 'AQ... hoặc AIza...',
                      suffixIcon: IconButton(
                        icon: Icon(
                          obscureKey ? Icons.visibility_rounded : Icons.visibility_off_rounded,
                        ),
                        onPressed: () =>
                            setDialogState(() => obscureKey = !obscureKey),
                      ),
                    ),
                  ),
                  const SizedBox(height: 12),
                  DropdownButtonFormField<String>(
                    initialValue: selectedModel,
                    decoration: const InputDecoration(
                      labelText: 'Model Gemini',
                    ),
                    items: modelOptions
                        .map((m) => DropdownMenuItem(value: m, child: Text(m)))
                        .toList(),
                    onChanged: isAdmin
                        ? (val) {
                            if (val != null) {
                              setDialogState(() => selectedModel = val);
                            }
                          }
                        : null,
                  ),
                  const SizedBox(height: 12),
                  TextField(
                    controller: promptController,
                    enabled: isAdmin,
                    maxLines: 3,
                    decoration: const InputDecoration(
                      labelText: 'Chỉ dẫn hệ thống (System Prompt)',
                    ),
                  ),
                  const SizedBox(height: 10),
                  if (isAdmin)
                    TextButton.icon(
                      onPressed: isTesting
                          ? null
                          : () async {
                              setDialogState(() {
                                isTesting = true;
                                testMsg = null;
                              });
                              try {
                                final resp = await http.post(
                                  Uri.parse(ApiConstants.chatTestConnectionUrl),
                                  body: jsonEncode({
                                    'apiKey': keyController.text.trim().isEmpty
                                        ? null
                                        : keyController.text.trim(),
                                    'modelName': selectedModel,
                                    'pingGenerate': true,
                                  }),
                                  timeout: const Duration(seconds: 25),
                                );
                                final data =
                                    jsonDecode(resp.body) as Map<String, dynamic>;
                                setDialogState(() {
                                  testOk = data['ok'] == true;
                                  testMsg = (data['message'] ?? '').toString();
                                });
                              } catch (e) {
                                setDialogState(() {
                                  testOk = false;
                                  testMsg = 'Lỗi kiểm tra: $e';
                                });
                              } finally {
                                setDialogState(() => isTesting = false);
                              }
                            },
                      icon: isTesting
                          ? const SizedBox(
                              width: 14,
                              height: 14,
                              child: CircularProgressIndicator(strokeWidth: 2),
                            )
                          : const Icon(Icons.network_check_rounded, size: 17),
                      label: const Text('Kiểm tra kết nối API'),
                    ),
                  if (!isAdmin)
                    const Text(
                      'Chỉ tài khoản Admin mới có quyền sửa cấu hình API Key.',
                      style: TextStyle(fontSize: 12, color: AppTheme.error),
                    ),
                  if (testMsg != null) ...[
                    const SizedBox(height: 6),
                    Container(
                      width: double.infinity,
                      padding: const EdgeInsets.all(10),
                      decoration: BoxDecoration(
                        color: testOk ? AppTheme.successLight : AppTheme.errorLight,
                        borderRadius: BorderRadius.circular(12),
                      ),
                      child: Text(
                        testMsg!,
                        style: TextStyle(
                          fontSize: 12,
                          fontWeight: FontWeight.w600,
                          color: testOk ? AppTheme.success : AppTheme.error,
                        ),
                      ),
                    ),
                  ],
                ],
              ),
            ),
            actions: [
              TextButton(
                onPressed: () => Navigator.pop(ctx),
                child: const Text('Đóng'),
              ),
              if (isAdmin)
                ElevatedButton(
                  onPressed: isSaving
                      ? null
                      : () async {
                          setDialogState(() => isSaving = true);
                          try {
                            final resp = await http.put(
                              Uri.parse(ApiConstants.chatConfigUrl),
                              body: jsonEncode({
                                'isEnabled': enabled,
                                'apiKey': keyController.text.trim().isEmpty
                                    ? null
                                    : keyController.text.trim(),
                                'modelName': selectedModel,
                                'systemPrompt': promptController.text.trim(),
                              }),
                              timeout: const Duration(seconds: 15),
                            );
                            if (resp.statusCode == 200) {
                              await _loadConfigSummary();
                              if (ctx.mounted) Navigator.pop(ctx);
                              if (mounted) {
                                ScaffoldMessenger.of(context).showSnackBar(
                                  const SnackBar(
                                    content: Text('Đã lưu cấu hình API Gemini!'),
                                  ),
                                );
                              }
                            } else {
                              final err = jsonDecode(resp.body);
                              setDialogState(() {
                                testOk = false;
                                testMsg =
                                    (err['message'] ?? 'Lưu thất bại').toString();
                              });
                            }
                          } catch (e) {
                            setDialogState(() {
                              testOk = false;
                              testMsg = 'Lỗi lưu cấu hình: $e';
                            });
                          } finally {
                            setDialogState(() => isSaving = false);
                          }
                        },
                  child: const Text('Lưu cấu hình'),
                ),
            ],
          );
        },
      ),
    );

    keyController.dispose();
    promptController.dispose();
  }

  @override
  Widget build(BuildContext context) {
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
                _isEnabled && _hasApiKey
                    ? '$_activeModel • Dữ liệu máy chủ trực tiếp'
                    : 'Cần kiểm tra cấu hình API Gemini',
                style: const TextStyle(
                  fontSize: 11,
                  fontWeight: FontWeight.w600,
                  color: AppTheme.textSecondary,
                ),
              ),
            ],
          ),
          actions: [
            Padding(
              padding: const EdgeInsets.only(right: 12),
              child: GlassCircleButton(
                size: 36,
                icon: Icons.tune_rounded,
                tooltip: 'Quản lý API Gemini',
                onTap: _showApiConfigDialog,
              ),
            ),
          ],
        ),
        body: Column(
          children: [
            // Quick suggestion chips
            SizedBox(
              height: 42,
              child: ListView.separated(
                scrollDirection: Axis.horizontal,
                padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 4),
                itemCount: _quickPrompts.length,
                separatorBuilder: (_, _) => const SizedBox(width: 8),
                itemBuilder: (context, index) {
                  final prompt = _quickPrompts[index];
                  return ActionChip(
                    backgroundColor: Colors.white.withValues(alpha: 0.84),
                    side: const BorderSide(color: Colors.white),
                    shape: const StadiumBorder(),
                    label: Text(
                      prompt,
                      style: const TextStyle(
                        fontSize: 11.5,
                        fontWeight: FontWeight.w700,
                        color: AppTheme.obsidian,
                      ),
                    ),
                    onPressed: _isSending ? null : () => _sendMessage(prompt),
                  );
                },
              ),
            ),

            // Message list
            Expanded(
              child: ListView.builder(
                controller: _scrollController,
                padding: const EdgeInsets.fromLTRB(14, 10, 14, 12),
                itemCount: _messages.length + (_isSending ? 1 : 0),
                itemBuilder: (context, index) {
                  if (_isSending && index == _messages.length) {
                    return Align(
                      alignment: Alignment.centerLeft,
                      child: Padding(
                        padding: const EdgeInsets.symmetric(vertical: 6),
                        child: GlassCard(
                          padding: const EdgeInsets.symmetric(
                            horizontal: 14,
                            vertical: 10,
                          ),
                          child: const Row(
                            mainAxisSize: MainAxisSize.min,
                            children: [
                              SizedBox(
                                width: 14,
                                height: 14,
                                child: CircularProgressIndicator(strokeWidth: 2),
                              ),
                              SizedBox(width: 10),
                              Text(
                                'Đang đọc dữ liệu máy chủ...',
                                style: TextStyle(
                                  fontSize: 12.5,
                                  color: AppTheme.textSecondary,
                                  fontWeight: FontWeight.w600,
                                ),
                              ),
                            ],
                          ),
                        ),
                      ),
                    );
                  }

                  final msg = _messages[index];
                  return Align(
                    alignment:
                        msg.isUser ? Alignment.centerRight : Alignment.centerLeft,
                    child: Container(
                      constraints: BoxConstraints(
                        maxWidth: MediaQuery.of(context).size.width * 0.82,
                      ),
                      margin: const EdgeInsets.symmetric(vertical: 5),
                      child: Column(
                        crossAxisAlignment: msg.isUser
                            ? CrossAxisAlignment.end
                            : CrossAxisAlignment.start,
                        children: [
                          Container(
                            padding: const EdgeInsets.symmetric(
                              horizontal: 14,
                              vertical: 11,
                            ),
                            decoration: BoxDecoration(
                              color: msg.isUser
                                  ? AppTheme.obsidian
                                  : Colors.white.withValues(alpha: 0.88),
                              borderRadius: BorderRadius.only(
                                topLeft: const Radius.circular(18),
                                topRight: const Radius.circular(18),
                                bottomLeft: Radius.circular(msg.isUser ? 18 : 4),
                                bottomRight: Radius.circular(msg.isUser ? 4 : 18),
                              ),
                              border: Border.all(
                                color: msg.isUser
                                    ? AppTheme.obsidian
                                    : Colors.white,
                              ),
                            ),
                            child: Text(
                              msg.text,
                              style: TextStyle(
                                fontSize: 13.5,
                                height: 1.45,
                                color: msg.isUser
                                    ? AppTheme.textOnDark
                                    : AppTheme.textPrimary,
                              ),
                            ),
                          ),
                          if (msg.meta != null)
                            Padding(
                              padding: const EdgeInsets.only(top: 3, left: 6),
                              child: Text(
                                msg.meta!,
                                style: const TextStyle(
                                  fontSize: 10,
                                  color: AppTheme.textTertiary,
                                ),
                              ),
                            ),
                        ],
                      ),
                    ),
                  );
                },
              ),
            ),

            // Input bar
            SafeArea(
              top: false,
              child: Padding(
                padding: const EdgeInsets.fromLTRB(14, 6, 14, 12),
                child: Row(
                  children: [
                    Expanded(
                      child: TextField(
                        controller: _inputController,
                        textInputAction: TextInputAction.send,
                        onSubmitted: _sendMessage,
                        decoration: InputDecoration(
                          hintText: 'Hỏi dữ liệu kho, đơn hàng, công nợ...',
                          filled: true,
                          fillColor: Colors.white.withValues(alpha: 0.9),
                          contentPadding: const EdgeInsets.symmetric(
                            horizontal: 16,
                            vertical: 12,
                          ),
                          border: OutlineInputBorder(
                            borderRadius: BorderRadius.circular(999),
                            borderSide: const BorderSide(color: Colors.white),
                          ),
                          enabledBorder: OutlineInputBorder(
                            borderRadius: BorderRadius.circular(999),
                            borderSide: const BorderSide(color: Colors.white),
                          ),
                        ),
                      ),
                    ),
                    const SizedBox(width: 8),
                    GestureDetector(
                      onTap: _isSending
                          ? null
                          : () => _sendMessage(_inputController.text),
                      child: Container(
                        width: 44,
                        height: 44,
                        decoration: BoxDecoration(
                          color: _isSending
                              ? AppTheme.textTertiary
                              : AppTheme.obsidian,
                          shape: BoxShape.circle,
                        ),
                        child: const Icon(
                          Icons.send_rounded,
                          color: AppTheme.solarGold,
                          size: 19,
                        ),
                      ),
                    ),
                  ],
                ),
              ),
            ),
          ],
        ),
      ),
    );
  }
}
