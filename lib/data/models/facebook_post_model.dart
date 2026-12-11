class FacebookPageConfigModel {
  final int id;
  final bool isAutoPostEnabled;
  final String graphApiVersion;
  final String pageId;
  final String? pageName;
  final bool hasPageAccessToken;
  final String autoPostTriggerType;
  final int scheduleHourLocal;
  final int scheduleMinuteLocal;
  final String timeZoneId;
  final String defaultCallToAction;
  final String? lastAutoPostDateLocal;
  final String? lastRunStatus;
  final String? lastRunMessage;
  final DateTime? updatedAtUtc;
  final bool canEditPageCredentials;
  final bool isMessengerBotEnabled;
  final bool hasWebhookVerifyToken;
  final bool hasAppSecret;
  final int messengerOrderHoldMinutes;
  final bool autoCreateOrderOnCheckoutIntent;
  final String messengerSalesPolicyNote;
  final String webhookPath;

  const FacebookPageConfigModel({
    this.id = 0,
    this.isAutoPostEnabled = false,
    this.graphApiVersion = 'v22.0',
    this.pageId = '',
    this.pageName,
    this.hasPageAccessToken = false,
    this.autoPostTriggerType = 'NearExpiryAndNew',
    this.scheduleHourLocal = 10,
    this.scheduleMinuteLocal = 0,
    this.timeZoneId = 'Asia/Ho_Chi_Minh',
    this.defaultCallToAction =
        'Inbox ngay hoặc ghé cửa hàng để được tư vấn và giữ hàng!',
    this.lastAutoPostDateLocal,
    this.lastRunStatus,
    this.lastRunMessage,
    this.updatedAtUtc,
    this.canEditPageCredentials = true,
    this.isMessengerBotEnabled = false,
    this.hasWebhookVerifyToken = false,
    this.hasAppSecret = false,
    this.messengerOrderHoldMinutes = 120,
    this.autoCreateOrderOnCheckoutIntent = true,
    this.messengerSalesPolicyNote = '',
    this.webhookPath = '/api/messenger/webhook',
  });

  String get formattedTime {
    final hh = scheduleHourLocal.toString().padLeft(2, '0');
    final mm = scheduleMinuteLocal.toString().padLeft(2, '0');
    return '$hh:$mm';
  }

  factory FacebookPageConfigModel.fromMap(Map<String, dynamic> map) {
    return FacebookPageConfigModel(
      id: (map['id'] as num?)?.toInt() ?? 0,
      isAutoPostEnabled: map['isAutoPostEnabled'] as bool? ?? false,
      graphApiVersion: (map['graphApiVersion'] ?? 'v22.0').toString(),
      pageId: (map['pageId'] ?? '').toString(),
      pageName: map['pageName']?.toString(),
      hasPageAccessToken: map['hasPageAccessToken'] as bool? ?? false,
      autoPostTriggerType:
          (map['autoPostTriggerType'] ?? 'NearExpiryAndNew').toString(),
      scheduleHourLocal: (map['scheduleHourLocal'] as num?)?.toInt() ?? 10,
      scheduleMinuteLocal: (map['scheduleMinuteLocal'] as num?)?.toInt() ?? 0,
      timeZoneId: (map['timeZoneId'] ?? 'Asia/Ho_Chi_Minh').toString(),
      defaultCallToAction: (map['defaultCallToAction'] ??
              'Inbox ngay hoặc ghé cửa hàng để được tư vấn và giữ hàng!')
          .toString(),
      lastAutoPostDateLocal: map['lastAutoPostDateLocal']?.toString(),
      lastRunStatus: map['lastRunStatus']?.toString(),
      lastRunMessage: map['lastRunMessage']?.toString(),
      updatedAtUtc: map['updatedAtUtc'] != null
          ? DateTime.tryParse(map['updatedAtUtc'].toString())
          : null,
      canEditPageCredentials: map['canEditPageCredentials'] as bool? ?? true,
      isMessengerBotEnabled: map['isMessengerBotEnabled'] as bool? ?? false,
      hasWebhookVerifyToken: map['hasWebhookVerifyToken'] as bool? ?? false,
      hasAppSecret: map['hasAppSecret'] as bool? ?? false,
      messengerOrderHoldMinutes:
          (map['messengerOrderHoldMinutes'] as num?)?.toInt() ?? 120,
      autoCreateOrderOnCheckoutIntent:
          map['autoCreateOrderOnCheckoutIntent'] as bool? ?? true,
      messengerSalesPolicyNote:
          (map['messengerSalesPolicyNote'] ?? '').toString(),
      webhookPath:
          (map['webhookPath'] ?? '/api/messenger/webhook').toString(),
    );
  }
}

class VerifyFacebookConnectionResultModel {
  final bool success;
  final String message;
  final String pageId;
  final String pageName;
  final bool tokenAutoUpgraded;

  const VerifyFacebookConnectionResultModel({
    required this.success,
    required this.message,
    this.pageId = '',
    this.pageName = '',
    this.tokenAutoUpgraded = false,
  });

  factory VerifyFacebookConnectionResultModel.fromMap(
    Map<String, dynamic> map,
  ) {
    return VerifyFacebookConnectionResultModel(
      success: map['success'] as bool? ?? false,
      message: (map['message'] ?? '').toString(),
      pageId: (map['pageId'] ?? '').toString(),
      pageName: (map['pageName'] ?? '').toString(),
      tokenAutoUpgraded: map['tokenAutoUpgraded'] as bool? ?? false,
    );
  }
}

class FacebookPostDraftModel {
  final int productId;
  final String productName;
  final String campaignGoal;
  final String caption;
  final bool usedAi;
  final String modelUsed;
  final bool hasProductImage;
  final String? imageUrl;

  const FacebookPostDraftModel({
    required this.productId,
    required this.productName,
    required this.campaignGoal,
    required this.caption,
    required this.usedAi,
    required this.modelUsed,
    this.hasProductImage = false,
    this.imageUrl,
  });

  factory FacebookPostDraftModel.fromMap(Map<String, dynamic> map) {
    return FacebookPostDraftModel(
      productId: (map['productId'] as num?)?.toInt() ?? 0,
      productName: (map['productName'] ?? '').toString(),
      campaignGoal: (map['campaignGoal'] ?? '').toString(),
      caption: (map['caption'] ?? '').toString(),
      usedAi: map['usedAi'] as bool? ?? false,
      modelUsed: (map['modelUsed'] ?? '').toString(),
      hasProductImage: map['hasProductImage'] as bool? ?? false,
      imageUrl: map['imageUrl']?.toString(),
    );
  }
}

class PublishFacebookPostResultModel {
  final bool success;
  final String message;
  final String? facebookPostId;
  final bool hasPhoto;
  final bool usedAi;
  final String modelUsed;
  final String caption;
  final DateTime? publishedAtUtc;
  final int? logId;

  const PublishFacebookPostResultModel({
    required this.success,
    required this.message,
    this.facebookPostId,
    this.hasPhoto = false,
    this.usedAi = false,
    this.modelUsed = '',
    this.caption = '',
    this.publishedAtUtc,
    this.logId,
  });

  factory PublishFacebookPostResultModel.fromMap(Map<String, dynamic> map) {
    return PublishFacebookPostResultModel(
      success: map['success'] as bool? ?? false,
      message: (map['message'] ?? '').toString(),
      facebookPostId: map['facebookPostId']?.toString(),
      hasPhoto: map['hasPhoto'] as bool? ?? false,
      usedAi: map['usedAi'] as bool? ?? false,
      modelUsed: (map['modelUsed'] ?? '').toString(),
      caption: (map['caption'] ?? '').toString(),
      publishedAtUtc: map['publishedAtUtc'] != null
          ? DateTime.tryParse(map['publishedAtUtc'].toString())
          : null,
      logId: (map['logId'] as num?)?.toInt(),
    );
  }
}

class FacebookPostLogModel {
  final int id;
  final int? productId;
  final String? productName;
  final String triggerType;
  final String caption;
  final bool hasPhoto;
  final String? facebookPostId;
  final bool isSuccess;
  final String? errorSummary;
  final String? createdByUsername;
  final DateTime? createdAtUtc;

  const FacebookPostLogModel({
    required this.id,
    this.productId,
    this.productName,
    required this.triggerType,
    required this.caption,
    required this.hasPhoto,
    this.facebookPostId,
    required this.isSuccess,
    this.errorSummary,
    this.createdByUsername,
    this.createdAtUtc,
  });

  factory FacebookPostLogModel.fromMap(Map<String, dynamic> map) {
    return FacebookPostLogModel(
      id: (map['id'] as num?)?.toInt() ?? 0,
      productId: (map['productId'] as num?)?.toInt(),
      productName: map['productName']?.toString(),
      triggerType: (map['triggerType'] ?? '').toString(),
      caption: (map['caption'] ?? '').toString(),
      hasPhoto: map['hasPhoto'] as bool? ?? false,
      facebookPostId: map['facebookPostId']?.toString(),
      isSuccess: map['isSuccess'] as bool? ?? false,
      errorSummary: map['errorSummary']?.toString(),
      createdByUsername: map['createdByUsername']?.toString(),
      createdAtUtc: map['createdAtUtc'] != null
          ? DateTime.tryParse(map['createdAtUtc'].toString())
          : null,
    );
  }
}

class MessengerConversationModel {
  final int id;
  final String senderPsid;
  final String? senderName;
  final int? linkedCustomerId;
  final String? linkedCustomerName;
  final String? linkedCustomerPhone;
  final bool isBotPausedForHuman;
  final int? lastOrderId;
  final String? lastMessagePreview;
  final DateTime lastMessageAtUtc;
  final DateTime createdAtUtc;

  const MessengerConversationModel({
    required this.id,
    required this.senderPsid,
    this.senderName,
    this.linkedCustomerId,
    this.linkedCustomerName,
    this.linkedCustomerPhone,
    this.isBotPausedForHuman = false,
    this.lastOrderId,
    this.lastMessagePreview,
    required this.lastMessageAtUtc,
    required this.createdAtUtc,
  });

  factory MessengerConversationModel.fromMap(Map<String, dynamic> map) {
    return MessengerConversationModel(
      id: (map['id'] as num?)?.toInt() ?? 0,
      senderPsid: (map['senderPsid'] ?? '').toString(),
      senderName: map['senderName']?.toString(),
      linkedCustomerId: (map['linkedCustomerId'] as num?)?.toInt(),
      linkedCustomerName: map['linkedCustomerName']?.toString(),
      linkedCustomerPhone: map['linkedCustomerPhone']?.toString(),
      isBotPausedForHuman: map['isBotPausedForHuman'] as bool? ?? false,
      lastOrderId: (map['lastOrderId'] as num?)?.toInt(),
      lastMessagePreview: map['lastMessagePreview']?.toString(),
      lastMessageAtUtc: DateTime.tryParse(
            (map['lastMessageAtUtc'] ?? '').toString(),
          ) ??
          DateTime.now().toUtc(),
      createdAtUtc: DateTime.tryParse(
            (map['createdAtUtc'] ?? '').toString(),
          ) ??
          DateTime.now().toUtc(),
    );
  }
}

class MessengerMessageLogModel {
  final int id;
  final int conversationId;
  final String? facebookMid;
  final String direction;
  final String messageText;
  final String? detectedIntent;
  final int? createdOrderId;
  final bool isSuccess;
  final String? errorSummary;
  final DateTime createdAtUtc;

  const MessengerMessageLogModel({
    required this.id,
    required this.conversationId,
    this.facebookMid,
    required this.direction,
    required this.messageText,
    this.detectedIntent,
    this.createdOrderId,
    this.isSuccess = true,
    this.errorSummary,
    required this.createdAtUtc,
  });

  factory MessengerMessageLogModel.fromMap(Map<String, dynamic> map) {
    return MessengerMessageLogModel(
      id: (map['id'] as num?)?.toInt() ?? 0,
      conversationId: (map['conversationId'] as num?)?.toInt() ?? 0,
      facebookMid: map['facebookMid']?.toString(),
      direction: (map['direction'] ?? 'Inbound').toString(),
      messageText: (map['messageText'] ?? '').toString(),
      detectedIntent: map['detectedIntent']?.toString(),
      createdOrderId: (map['createdOrderId'] as num?)?.toInt(),
      isSuccess: map['isSuccess'] as bool? ?? true,
      errorSummary: map['errorSummary']?.toString(),
      createdAtUtc: DateTime.tryParse(
            (map['createdAtUtc'] ?? '').toString(),
          ) ??
          DateTime.now().toUtc(),
    );
  }
}

class ToggleMessengerBotResultModel {
  final int conversationId;
  final bool isBotPausedForHuman;
  final String message;

  const ToggleMessengerBotResultModel({
    required this.conversationId,
    required this.isBotPausedForHuman,
    required this.message,
  });

  factory ToggleMessengerBotResultModel.fromMap(Map<String, dynamic> map) {
    return ToggleMessengerBotResultModel(
      conversationId: (map['conversationId'] as num?)?.toInt() ?? 0,
      isBotPausedForHuman: map['isBotPausedForHuman'] as bool? ?? false,
      message: (map['message'] ?? '').toString(),
    );
  }
}

class SimulateMessengerResultModel {
  final bool processed;
  final bool duplicateSkipped;
  final int? conversationId;
  final String senderPsid;
  final String detectedIntent;
  final String replyText;
  final int? createdOrderId;
  final double? orderTotalAmount;
  final DateTime? orderHoldExpiresAtUtc;
  final int? customerId;
  final bool isBotPausedForHuman;
  final bool usedAi;
  final String modelUsed;

  const SimulateMessengerResultModel({
    this.processed = false,
    this.duplicateSkipped = false,
    this.conversationId,
    this.senderPsid = '',
    this.detectedIntent = '',
    this.replyText = '',
    this.createdOrderId,
    this.orderTotalAmount,
    this.orderHoldExpiresAtUtc,
    this.customerId,
    this.isBotPausedForHuman = false,
    this.usedAi = false,
    this.modelUsed = '',
  });

  factory SimulateMessengerResultModel.fromMap(Map<String, dynamic> map) {
    return SimulateMessengerResultModel(
      processed: map['processed'] as bool? ?? false,
      duplicateSkipped: map['duplicateSkipped'] as bool? ?? false,
      conversationId: (map['conversationId'] as num?)?.toInt(),
      senderPsid: (map['senderPsid'] ?? '').toString(),
      detectedIntent: (map['detectedIntent'] ?? '').toString(),
      replyText: (map['replyText'] ?? '').toString(),
      createdOrderId: (map['createdOrderId'] as num?)?.toInt(),
      orderTotalAmount: (map['orderTotalAmount'] as num?)?.toDouble(),
      orderHoldExpiresAtUtc: map['orderHoldExpiresAtUtc'] != null
          ? DateTime.tryParse(map['orderHoldExpiresAtUtc'].toString())
          : null,
      customerId: (map['customerId'] as num?)?.toInt(),
      isBotPausedForHuman: map['isBotPausedForHuman'] as bool? ?? false,
      usedAi: map['usedAi'] as bool? ?? false,
      modelUsed: (map['modelUsed'] ?? '').toString(),
    );
  }
}
