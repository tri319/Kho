class EmailReportConfigModel {
  final int id;
  final bool isEnabled;
  final String smtpHost;
  final int smtpPort;
  final bool useSsl;
  final String senderEmail;
  final String senderName;
  final bool hasAppPassword;
  final String recipientEmails;
  final String scheduleFrequency;
  final int sendHourLocal;
  final int sendMinuteLocal;
  final String timeZoneId;
  final bool includeAiExecutiveSummary;
  final String? lastSentDateLocal;
  final DateTime? lastSentAtUtc;
  final String? lastRunStatus;
  final String? lastRunMessage;
  final DateTime? updatedAtUtc;
  final bool canEditSmtpCredentials;

  const EmailReportConfigModel({
    this.id = 0,
    this.isEnabled = false,
    this.smtpHost = 'smtp.gmail.com',
    this.smtpPort = 587,
    this.useSsl = true,
    this.senderEmail = '',
    this.senderName = 'KhoXR Báo Cáo Tự Động',
    this.hasAppPassword = false,
    this.recipientEmails = '',
    this.scheduleFrequency = 'Daily',
    this.sendHourLocal = 21,
    this.sendMinuteLocal = 0,
    this.timeZoneId = 'Asia/Ho_Chi_Minh',
    this.includeAiExecutiveSummary = true,
    this.lastSentDateLocal,
    this.lastSentAtUtc,
    this.lastRunStatus,
    this.lastRunMessage,
    this.updatedAtUtc,
    this.canEditSmtpCredentials = true,
  });

  String get formattedTime =>
      '${sendHourLocal.toString().padLeft(2, '0')}:${sendMinuteLocal.toString().padLeft(2, '0')}';

  factory EmailReportConfigModel.fromMap(Map<String, dynamic> map) {
    return EmailReportConfigModel(
      id: map['id'] as int? ?? 0,
      isEnabled: map['isEnabled'] as bool? ?? false,
      smtpHost: map['smtpHost'] as String? ?? 'smtp.gmail.com',
      smtpPort: map['smtpPort'] as int? ?? 587,
      useSsl: map['useSsl'] as bool? ?? true,
      senderEmail: map['senderEmail'] as String? ?? '',
      senderName: map['senderName'] as String? ?? 'KhoXR Báo Cáo Tự Động',
      hasAppPassword: map['hasAppPassword'] as bool? ?? false,
      recipientEmails: map['recipientEmails'] as String? ?? '',
      scheduleFrequency: map['scheduleFrequency'] as String? ?? 'Daily',
      sendHourLocal: map['sendHourLocal'] as int? ?? 21,
      sendMinuteLocal: map['sendMinuteLocal'] as int? ?? 0,
      timeZoneId: map['timeZoneId'] as String? ?? 'Asia/Ho_Chi_Minh',
      includeAiExecutiveSummary:
          map['includeAiExecutiveSummary'] as bool? ?? true,
      lastSentDateLocal: map['lastSentDateLocal'] as String?,
      lastSentAtUtc: map['lastSentAtUtc'] != null
          ? DateTime.tryParse(map['lastSentAtUtc'].toString())
          : null,
      lastRunStatus: map['lastRunStatus'] as String?,
      lastRunMessage: map['lastRunMessage'] as String?,
      updatedAtUtc: map['updatedAtUtc'] != null
          ? DateTime.tryParse(map['updatedAtUtc'].toString())
          : null,
      canEditSmtpCredentials: map['canEditSmtpCredentials'] as bool? ?? true,
    );
  }
}

class EmailReportLogModel {
  final int id;
  final String triggerType;
  final String recipients;
  final String subject;
  final bool usedAiSummary;
  final bool isSuccess;
  final String? errorSummary;
  final DateTime? createdAtUtc;

  const EmailReportLogModel({
    required this.id,
    required this.triggerType,
    required this.recipients,
    required this.subject,
    required this.usedAiSummary,
    required this.isSuccess,
    this.errorSummary,
    this.createdAtUtc,
  });

  factory EmailReportLogModel.fromMap(Map<String, dynamic> map) {
    return EmailReportLogModel(
      id: map['id'] as int? ?? 0,
      triggerType: map['triggerType'] as String? ?? 'Scheduled',
      recipients: map['recipients'] as String? ?? '',
      subject: map['subject'] as String? ?? '',
      usedAiSummary: map['usedAiSummary'] as bool? ?? false,
      isSuccess: map['isSuccess'] as bool? ?? false,
      errorSummary: map['errorSummary'] as String?,
      createdAtUtc: map['createdAtUtc'] != null
          ? DateTime.tryParse(map['createdAtUtc'].toString())
          : null,
    );
  }
}

class SendEmailReportNowResultModel {
  final bool success;
  final String message;
  final String subject;
  final String recipients;
  final bool usedAiSummary;
  final String modelUsed;
  final DateTime? sentAtUtc;
  final int? logId;

  const SendEmailReportNowResultModel({
    required this.success,
    required this.message,
    required this.subject,
    required this.recipients,
    required this.usedAiSummary,
    required this.modelUsed,
    this.sentAtUtc,
    this.logId,
  });

  factory SendEmailReportNowResultModel.fromMap(Map<String, dynamic> map) {
    return SendEmailReportNowResultModel(
      success: map['success'] as bool? ?? true,
      message: map['message'] as String? ?? '',
      subject: map['subject'] as String? ?? '',
      recipients: map['recipients'] as String? ?? '',
      usedAiSummary: map['usedAiSummary'] as bool? ?? false,
      modelUsed: map['modelUsed'] as String? ?? '',
      sentAtUtc: map['sentAtUtc'] != null
          ? DateTime.tryParse(map['sentAtUtc'].toString())
          : null,
      logId: map['logId'] as int?,
    );
  }
}
