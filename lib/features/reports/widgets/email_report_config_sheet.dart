import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:intl/intl.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../../../data/models/email_report_model.dart';
import '../../auth/providers/auth_provider.dart';
import '../providers/report_provider.dart';

Future<void> showEmailReportConfigSheet(BuildContext context) {
  return showModalBottomSheet(
    context: context,
    isScrollControlled: true,
    backgroundColor: Colors.transparent,
    builder: (_) => const EmailReportConfigSheet(),
  );
}

class EmailReportConfigSheet extends ConsumerStatefulWidget {
  const EmailReportConfigSheet({super.key});

  @override
  ConsumerState<EmailReportConfigSheet> createState() =>
      _EmailReportConfigSheetState();
}

class _EmailReportConfigSheetState
    extends ConsumerState<EmailReportConfigSheet> {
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
      ref.read(emailReportProvider.notifier).load(logLimit: 5);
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

  bool _canEditSmtpCredentials(EmailReportConfigModel? cfg) {
    final authState = ref.read(authProvider);
    final isManagerOnly = authState.user != null && !authState.isAdmin;
    return (cfg?.canEditSmtpCredentials ?? true) && !isManagerOnly;
  }

  Map<String, dynamic> _buildPayload(EmailReportConfigModel? cfg) {
    final canEditSmtp = _canEditSmtpCredentials(cfg);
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
    final messenger = ScaffoldMessenger.maybeOf(context);
    messenger?.showSnackBar(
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
          .updateConfig(_buildPayload(cfg));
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
    final canEditSmtp = _canEditSmtpCredentials(cfg);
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
    final authState = ref.watch(authProvider);
    final cfg = emailState.config;
    if (cfg != null && !_hydratedOnce) {
      _syncFromConfig(cfg);
    }

    final isManagerOnly = authState.user != null && !authState.isAdmin;
    final canEditSmtp = (cfg?.canEditSmtpCredentials ?? true) && !isManagerOnly;
    final hasAppPass = cfg?.hasAppPassword ?? false;
    final bottomInset = MediaQuery.of(context).viewInsets.bottom;
    final timeStr =
        '${_sendTime.hour.toString().padLeft(2, '0')}:${_sendTime.minute.toString().padLeft(2, '0')}';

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
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: TextStyle(
                        fontSize: 15,
                        fontWeight: FontWeight.w800,
                        color: AppTheme.obsidian,
                      ),
                    ),
                    Text(
                      'Tổng hợp số liệu & nhận định AI gửi qua Gmail SMTP',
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
          const SizedBox(height: 8),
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
                                  'Bật gửi báo cáo tự động',
                                  style: TextStyle(
                                    fontSize: 13.5,
                                    fontWeight: FontWeight.w700,
                                    color: AppTheme.obsidian,
                                  ),
                                ),
                                subtitle: Text(
                                  _isEnabled
                                      ? 'Sẽ gửi lúc $timeStr (${_scheduleFrequency == 'Weekly' ? 'Hàng tuần - Chủ nhật' : 'Hàng ngày'})'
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
                                    onSelected: (_) => setState(
                                      () => _scheduleFrequency = 'Daily',
                                    ),
                                  ),
                                  ChoiceChip(
                                    label: const Text('Hàng tuần'),
                                    selected: _scheduleFrequency == 'Weekly',
                                    onSelected: (_) => setState(
                                      () => _scheduleFrequency = 'Weekly',
                                    ),
                                  ),
                                  OutlinedButton.icon(
                                    onPressed: _pickSendTime,
                                    icon: const Icon(
                                      Icons.schedule_rounded,
                                      size: 16,
                                    ),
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
                              LayoutBuilder(
                                builder: (context, constraints) {
                                  final isNarrow = constraints.maxWidth < 360;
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
                                            size: 16,
                                          ),
                                    label: const Text(
                                      'Lưu cấu hình',
                                      maxLines: 1,
                                      overflow: TextOverflow.ellipsis,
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
                                    onPressed: emailState.isSubmitting
                                        ? null
                                        : _handleSendNow,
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
                                              style: TextStyle(
                                                fontWeight: FontWeight.w800,
                                              ),
                                            ),
                                          ),
                                  );

                                  if (isNarrow) {
                                    return Column(
                                      crossAxisAlignment:
                                          CrossAxisAlignment.stretch,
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
                        if (cfg?.lastRunMessage != null &&
                            cfg!.lastRunMessage!.isNotEmpty) ...[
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
                                  color: cfg.lastRunStatus?.toLowerCase() ==
                                          'success'
                                      ? AppTheme.emerald
                                      : AppTheme.error,
                                  size: 18,
                                ),
                                const SizedBox(width: 8),
                                Expanded(
                                  child: Column(
                                    crossAxisAlignment:
                                        CrossAxisAlignment.start,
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
