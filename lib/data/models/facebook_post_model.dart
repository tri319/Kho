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
