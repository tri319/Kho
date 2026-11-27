import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import '../../../core/theme/app_theme.dart';
import '../providers/chat_provider.dart';

Future<void> showAiConfigDialog({
  required BuildContext context,
  required WidgetRef ref,
  required bool isAdmin,
}) async {
  final chatNotifier = ref.read(chatProvider.notifier);
  final chatState = ref.read(chatProvider);
  final config = await chatNotifier.loadConfigSummary() ?? chatState.config;

  final keyController = TextEditingController();
  final promptController = TextEditingController(
    text: (config?['systemPrompt'] ?? '').toString(),
  );
  bool enabled = config?['isEnabled'] ?? chatState.isEnabled;
  String selectedModel = (config?['modelName'] ?? chatState.activeModel).toString();
  final modelOptions = [
    'gemini-2.5-flash',
    'gemini-2.5-pro',
    'gemini-2.0-flash',
    'gemini-flash-latest',
  ];
  if (!modelOptions.contains(selectedModel)) {
    modelOptions.insert(0, selectedModel);
  }

  bool obscureKey = true;
  bool isTesting = false;
  bool isSaving = false;
  String? testMsg;
  bool testOk = false;

  if (!context.mounted) {
    keyController.dispose();
    promptController.dispose();
    return;
  }

  await showDialog(
    context: context,
    builder: (ctx) => StatefulBuilder(
      builder: (ctx, setDialogState) {
        return AlertDialog(
          title: const Text('Quản lý API Gemini (Server)'),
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
                        obscureKey
                            ? Icons.visibility_rounded
                            : Icons.visibility_off_rounded,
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
                            final result = await chatNotifier.testConnection(
                              apiKey: keyController.text.trim().isEmpty
                                  ? null
                                  : keyController.text.trim(),
                              modelName: selectedModel,
                            );
                            if (ctx.mounted) {
                              setDialogState(() {
                                isTesting = false;
                                testOk = result['ok'] == true;
                                testMsg = (result['message'] ?? '').toString();
                              });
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
                          final res = await chatNotifier.saveConfig(
                            isEnabled: enabled,
                            apiKey: keyController.text.trim().isEmpty
                                ? null
                                : keyController.text.trim(),
                            modelName: selectedModel,
                            systemPrompt: promptController.text.trim(),
                          );
                          if (res['ok'] == true) {
                            if (ctx.mounted) Navigator.pop(ctx);
                            if (context.mounted) {
                              ScaffoldMessenger.of(context).showSnackBar(
                                const SnackBar(
                                  content: Text('Đã lưu cấu hình API Gemini!'),
                                ),
                              );
                            }
                          } else if (ctx.mounted) {
                            setDialogState(() {
                              isSaving = false;
                              testOk = false;
                              testMsg = (res['message'] ?? 'Lưu thất bại').toString();
                            });
                          }
                        } catch (e) {
                          if (ctx.mounted) {
                            setDialogState(() {
                              isSaving = false;
                              testOk = false;
                              testMsg = 'Lỗi lưu cấu hình: $e';
                            });
                          }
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
