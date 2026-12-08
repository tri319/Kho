import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:intl/intl.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../../../data/models/email_report_model.dart';
import '../providers/report_provider.dart';

Future<void> showEmailReportSettingsSheet(BuildContext context) {
  return showModalBottomSheet(
    context: context,
    isScrollControlled: true,
    backgroundColor: Colors.transparent,
    builder: (_) => const EmailReportSettingsSheet(),
  );
}

class EmailReportSettingsSheet extends ConsumerStatefulWidget {
  const EmailReportSettingsSheet({super.key});

  @override
  ConsumerState<EmailReportSettingsSheet> createState() =>
      _EmailReportSettingsSheetState();
}

class _EmailReportSettingsSheetState
    extends ConsumerState<EmailReportSettingsSheet> {
  final _senderEmailController = TextEditingController();
  final _senderNameController = TextEditingController();
  final _appPasswordController = TextEditingController();
  final _recipientsController = TextEditingController();

  bool _isEnabled = false;
  String _scheduleFrequency = 'Daily';
  TimeOfDay _sendTime = const TimeOfDay(hour: 21, minute: 0);
  bool _includeAi = true;
  bool _hydratedOnce = false;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (!mounted) return;
      ref.read(emailReportProvider.notifier).load();
    });
  }

  @override
  void dispose() {
    _senderEmailController.dispose();
    _senderNameController.dispose();
    _appPasswordController.dispose();
    _recipientsController.dispose();
    super.dispose();
  }

  void _syncFromConfig(EmailReportConfigModel cfg, {bool force = false}) {
    if (_hydratedOnce && !force) return;
    _hydratedOnce = true;
    _isEnabled = cfg.isEnabled;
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

  Future<void> _pickSendTime() async {
    final picked = await showTimePicker(
      context: context,
      initialTime: _sendTime,
    );
    if (picked != null && mounted) {
      setState(() => _sendTime = picked);
    }
  }

  Map<String, dynamic> _buildPayload(EmailReportConfigModel? cfg) {
    final canEditSmtp = cfg?.canEditSmtpCredentials ?? true;
    final payload = <String, dynamic>{
      'isEnabled': _isEnabled,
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

  void _showSnack(String message, {bool isError = false}) {
    if (!mounted) return;
    ScaffoldMessenger.of(context).showSnackBar(
      SnackBar(
        content: Text(message),
        backgroundColor: isError ? AppTheme.error : AppTheme.emerald,
        behavior: SnackBarBehavior.floating,
      ),
    );
  }

  Future<bool> _handleSave({bool silent = false}) async {
    final cfg = ref.read(emailReportProvider).config;
    try {
      final updated = await ref
          .read(emailReportProvider.notifier)
          .saveConfig(_buildPayload(cfg));
      if (mounted) {
        setState(() => _syncFromConfig(updated, force: true));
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

  Future<void> _handleSendNow() async {
    final cfg = ref.read(emailReportProvider).config;
    final canEditSmtp = cfg?.canEditSmtpCredentials ?? true;
    final hasTypedPassword = _appPasswordController.text.trim().isNotEmpty;
    final senderChanged =
        _senderEmailController.text.trim() != (cfg?.senderEmail ?? '');

    if (canEditSmtp && (hasTypedPassword || senderChanged)) {
      final saved = await _handleSave(silent: true);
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
    final emailState = ref.watch(emailReportProvider);
    final cfg = emailState.config;
    if (cfg != null && !_hydratedOnce) {
      _syncFromConfig(cfg);
    }

    final canEditSmtp = cfg?.canEditSmtpCredentials ?? true;
    final hasAppPass = cfg?.hasAppPassword ?? false;
    final bottomInset = MediaQuery.of(context).viewInsets.bottom;
    final timeStr =
        '${_sendTime.hour.toString().padLeft(2, '0')}:${_sendTime.minute.toString().padLeft(2, '0')}';

    return Container(
      constraints: BoxConstraints(
        maxHeight: MediaQuery.of(context).size.height * 0.9,
      ),
      decoration: const BoxDecoration(
        color: AppTheme.warmCanvas,
        borderRadius: BorderRadius.vertical(top: Radius.circular(24)),
      ),
      padding: EdgeInsets.fromLTRB(16, 12, 16, 16 + bottomInset),
      child: Column(
        mainAxisSize: MainAxisSize.min,
        children: [
          Container(
            width: 42,
            height: 4,
            margin: const EdgeInsets.only(bottom: 12),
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
                  Icons.mark_email_read_rounded,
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
                      'Báo cáo Email tự động (AI + Gmail)',
                      style: TextStyle(
                        fontSize: 15.5,
                        fontWeight: FontWeight.w800,
                        color: AppTheme.obsidian,
                      ),
                    ),
                    Text(
                      'Tổng hợp số liệu & nhận định điều hành AI gửi qua Gmail SMTP',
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
          Flexible(
            child: emailState.isLoading && cfg == null
                ? const Center(
                    child: Padding(
                      padding: EdgeInsets.all(28),
                      child: CircularProgressIndicator(),
                    ),
                  )
                : SingleChildScrollView(
                    child: Column(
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
                                  'Bật tự động gửi định kỳ',
                                  style: TextStyle(
                                    fontSize: 13.5,
                                    fontWeight: FontWeight.w700,
                                    color: AppTheme.obsidian,
                                  ),
                                ),
                                subtitle: Text(
                                  _isEnabled
                                      ? 'Sẽ gửi lúc $timeStr (${_scheduleFrequency == 'Weekly' ? 'Chủ nhật hàng tuần' : 'Hàng ngày'})'
                                      : 'Đang tạm tắt lịch gửi tự động',
                                  style: const TextStyle(
                                    fontSize: 11.5,
                                    color: AppTheme.textSecondary,
                                  ),
                                ),
                                value: _isEnabled,
                                onChanged: (val) =>
                                    setState(() => _isEnabled = val),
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
                                    'Vai trò Manager: Chỉ Admin được đổi Gmail gửi & App Password. Bạn vẫn có thể sửa danh sách email nhận, giờ gửi và bấm Gửi ngay.',
                                    style: TextStyle(
                                      fontSize: 11.5,
                                      color: AppTheme.warning,
                                      fontWeight: FontWeight.w600,
                                    ),
                                  ),
                                ),
                              const SizedBox(height: 6),
                              TextField(
                                controller: _senderEmailController,
                                enabled: canEditSmtp,
                                keyboardType: TextInputType.emailAddress,
                                decoration: const InputDecoration(
                                  labelText: 'Gmail gửi báo cáo',
                                  hintText: 'baocao.khoxr@gmail.com',
                                  prefixIcon: Icon(Icons.alternate_email_rounded),
                                ),
                              ),
                              const SizedBox(height: 10),
                              TextField(
                                controller: _appPasswordController,
                                enabled: canEditSmtp,
                                obscureText: true,
                                decoration: InputDecoration(
                                  labelText: 'App Password Gmail (16 ký tự)',
                                  hintText: hasAppPass
                                      ? 'Đã lưu mã hóa (nhập mới để thay đổi)'
                                      : 'xxxx xxxx xxxx xxxx',
                                  prefixIcon: const Icon(Icons.key_rounded),
                                  suffixIcon: Container(
                                    margin: const EdgeInsets.symmetric(
                                      vertical: 8,
                                      horizontal: 8,
                                    ),
                                    padding: const EdgeInsets.symmetric(
                                      horizontal: 8,
                                      vertical: 4,
                                    ),
                                    decoration: BoxDecoration(
                                      color: hasAppPass
                                          ? AppTheme.emeraldLight
                                          : AppTheme.surfaceVariant,
                                      borderRadius: BorderRadius.circular(999),
                                    ),
                                    child: Text(
                                      hasAppPass ? 'Đã mã hóa' : 'Chưa lưu',
                                      style: TextStyle(
                                        fontSize: 10.5,
                                        fontWeight: FontWeight.w700,
                                        color: hasAppPass
                                            ? AppTheme.emerald
                                            : AppTheme.textSecondary,
                                      ),
                                    ),
                                  ),
                                ),
                              ),
                              const SizedBox(height: 10),
                              TextField(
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
                                controller: _recipientsController,
                                maxLines: 2,
                                minLines: 1,
                                keyboardType: TextInputType.emailAddress,
                                decoration: const InputDecoration(
                                  labelText: 'Email nhận (phân cách dấu phẩy)',
                                  hintText: 'giamdoc@congty.vn, quanly@congty.vn',
                                  prefixIcon: Icon(Icons.group_outlined),
                                ),
                              ),
                              const SizedBox(height: 12),
                              Row(
                                children: [
                                  Expanded(
                                    child: Wrap(
                                      spacing: 6,
                                      children: [
                                        ChoiceChip(
                                          label: const Text('Hàng ngày'),
                                          selected: _scheduleFrequency == 'Daily',
                                          onSelected: (_) => setState(
                                            () => _scheduleFrequency = 'Daily',
                                          ),
                                        ),
                                        ChoiceChip(
                                          label: const Text('Chủ nhật tuần'),
                                          selected:
                                              _scheduleFrequency == 'Weekly',
                                          onSelected: (_) => setState(
                                            () => _scheduleFrequency = 'Weekly',
                                          ),
                                        ),
                                      ],
                                    ),
                                  ),
                                  OutlinedButton.icon(
                                    onPressed: _pickSendTime,
                                    icon: const Icon(
                                      Icons.schedule_rounded,
                                      size: 17,
                                    ),
                                    label: Text(
                                      timeStr,
                                      style: const TextStyle(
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
                                  'Kèm AI phân tích & đề xuất hành động',
                                  style: TextStyle(
                                    fontSize: 13,
                                    fontWeight: FontWeight.w600,
                                  ),
                                ),
                                value: _includeAi,
                                onChanged: (val) =>
                                    setState(() => _includeAi = val),
                              ),
                              const SizedBox(height: 8),
                              Row(
                                children: [
                                  Expanded(
                                    child: ElevatedButton.icon(
                                      style: ElevatedButton.styleFrom(
                                        backgroundColor: AppTheme.obsidian,
                                        foregroundColor: Colors.white,
                                        padding: const EdgeInsets.symmetric(
                                          vertical: 12,
                                        ),
                                        shape: RoundedRectangleBorder(
                                          borderRadius:
                                              BorderRadius.circular(12),
                                        ),
                                      ),
                                      onPressed: emailState.isSaving ||
                                              emailState.isSending
                                          ? null
                                          : () => _handleSave(),
                                      icon: emailState.isSaving
                                          ? const SizedBox(
                                              width: 15,
                                              height: 15,
                                              child: CircularProgressIndicator(
                                                strokeWidth: 2,
                                                color: Colors.white,
                                              ),
                                            )
                                          : const Icon(
                                              Icons.save_rounded,
                                              size: 17,
                                            ),
                                      label: const Text('Lưu cấu hình'),
                                    ),
                                  ),
                                  const SizedBox(width: 10),
                                  Expanded(
                                    child: ElevatedButton.icon(
                                      style: ElevatedButton.styleFrom(
                                        backgroundColor: AppTheme.solarGold,
                                        foregroundColor: AppTheme.obsidian,
                                        padding: const EdgeInsets.symmetric(
                                          vertical: 12,
                                        ),
                                        shape: RoundedRectangleBorder(
                                          borderRadius:
                                              BorderRadius.circular(12),
                                        ),
                                      ),
                                      onPressed: emailState.isSending ||
                                              emailState.isSaving
                                          ? null
                                          : _handleSendNow,
                                      icon: emailState.isSending
                                          ? const SizedBox(
                                              width: 15,
                                              height: 15,
                                              child: CircularProgressIndicator(
                                                strokeWidth: 2,
                                                color: AppTheme.obsidian,
                                              ),
                                            )
                                          : const Icon(
                                              Icons.send_rounded,
                                              size: 17,
                                            ),
                                      label: Text(
                                        emailState.isSending
                                            ? 'Đang gửi...'
                                            : 'Gửi báo cáo ngay',
                                        style: const TextStyle(
                                          fontWeight: FontWeight.w800,
                                        ),
                                      ),
                                    ),
                                  ),
                                ],
                              ),
                            ],
                          ),
                        ),
                        if (cfg?.lastRunMessage != null &&
                            cfg!.lastRunMessage!.isNotEmpty) ...[
                          const SizedBox(height: 10),
                          GlassCard(
                            padding: const EdgeInsets.all(12),
                            variant: GlassCardVariant.milky,
                            child: Row(
                              children: [
                                Icon(
                                  cfg.lastRunStatus?.toLowerCase() == 'success'
                                      ? Icons.check_circle_rounded
                                      : Icons.error_outline_rounded,
                                  color: cfg.lastRunStatus?.toLowerCase() ==
                                          'success'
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
                          'Lịch sử gửi gần nhất',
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
                            final timeLabel = localTime != null
                                ? df.format(localTime)
                                : '--';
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
                                      color: log.isSuccess
                                          ? AppTheme.emerald
                                          : AppTheme.error,
                                      size: 18,
                                    ),
                                    const SizedBox(width: 10),
                                    Expanded(
                                      child: Column(
                                        crossAxisAlignment:
                                            CrossAxisAlignment.start,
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
                                              padding:
                                                  const EdgeInsets.only(top: 3),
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
                    ),
                  ),
          ),
        ],
      ),
    );
  }
}
