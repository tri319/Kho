class CopilotChipOption {
  final String taskType;
  final String label;

  const CopilotChipOption({
    required this.taskType,
    required this.label,
  });
}

class CopilotQuickAction {
  final String actionType;
  final String label;
  final String payloadJson;

  const CopilotQuickAction({
    required this.actionType,
    required this.label,
    required this.payloadJson,
  });

  factory CopilotQuickAction.fromMap(Map<String, dynamic> map) {
    return CopilotQuickAction(
      actionType: (map['actionType'] ?? '').toString(),
      label: (map['label'] ?? '').toString(),
      payloadJson: (map['payloadJson'] ?? '{}').toString(),
    );
  }
}

class CopilotResponseModel {
  final String analysisMarkdown;
  final String contextMetricsSummary;
  final bool usedLiveAi;
  final String modelUsed;
  final String? notice;
  final DateTime? timestamp;
  final List<CopilotQuickAction> quickActions;

  const CopilotResponseModel({
    required this.analysisMarkdown,
    required this.contextMetricsSummary,
    required this.usedLiveAi,
    required this.modelUsed,
    this.notice,
    this.timestamp,
    this.quickActions = const [],
  });

  factory CopilotResponseModel.fromMap(Map<String, dynamic> map) {
    final rawActions = map['quickActions'] as List<dynamic>? ?? const [];
    return CopilotResponseModel(
      analysisMarkdown: (map['analysisMarkdown'] ?? '').toString(),
      contextMetricsSummary: (map['contextMetricsSummary'] ?? '').toString(),
      usedLiveAi: map['usedLiveAi'] == true,
      modelUsed: (map['modelUsed'] ?? '').toString(),
      notice: map['notice'] as String?,
      timestamp: map['timestamp'] != null
          ? DateTime.tryParse(map['timestamp'].toString())
          : null,
      quickActions: rawActions
          .whereType<Map<String, dynamic>>()
          .map(CopilotQuickAction.fromMap)
          .toList(),
    );
  }
}

class ProductAutoFillResponseModel {
  final String suggestedSku;
  final int suggestedCategoryId;
  final String suggestedCategoryName;
  final String suggestedUnit;
  final double suggestedPrice;
  final int? suggestedShelfLifeDays;
  final String suggestedDescription;
  final bool usedLiveAi;
  final String modelUsed;

  const ProductAutoFillResponseModel({
    required this.suggestedSku,
    required this.suggestedCategoryId,
    required this.suggestedCategoryName,
    required this.suggestedUnit,
    required this.suggestedPrice,
    this.suggestedShelfLifeDays,
    required this.suggestedDescription,
    required this.usedLiveAi,
    required this.modelUsed,
  });

  factory ProductAutoFillResponseModel.fromMap(Map<String, dynamic> map) {
    return ProductAutoFillResponseModel(
      suggestedSku: (map['suggestedSku'] ?? '').toString(),
      suggestedCategoryId: (map['suggestedCategoryId'] as num?)?.toInt() ?? 1,
      suggestedCategoryName: (map['suggestedCategoryName'] ?? '').toString(),
      suggestedUnit: (map['suggestedUnit'] ?? 'Cái').toString(),
      suggestedPrice: (map['suggestedPrice'] as num?)?.toDouble() ?? 0.0,
      suggestedShelfLifeDays:
          (map['suggestedShelfLifeDays'] as num?)?.toInt(),
      suggestedDescription: (map['suggestedDescription'] ?? '').toString(),
      usedLiveAi: map['usedLiveAi'] == true,
      modelUsed: (map['modelUsed'] ?? '').toString(),
    );
  }
}

class RestockDraftItemModel {
  final int productId;
  final String sku;
  final String productName;
  final int currentStock;
  final double avgDailySales;
  final int suggestedQuantity;
  final double suggestedUnitPrice;
  final int? preferredSupplierId;
  final String reason;

  const RestockDraftItemModel({
    required this.productId,
    required this.sku,
    required this.productName,
    required this.currentStock,
    required this.avgDailySales,
    required this.suggestedQuantity,
    required this.suggestedUnitPrice,
    this.preferredSupplierId,
    required this.reason,
  });

  factory RestockDraftItemModel.fromMap(Map<String, dynamic> map) {
    return RestockDraftItemModel(
      productId: (map['productId'] as num?)?.toInt() ?? 0,
      sku: (map['sku'] ?? '').toString(),
      productName: (map['productName'] ?? '').toString(),
      currentStock: (map['currentStock'] as num?)?.toInt() ?? 0,
      avgDailySales: (map['avgDailySales'] as num?)?.toDouble() ?? 0.0,
      suggestedQuantity: (map['suggestedQuantity'] as num?)?.toInt() ?? 1,
      suggestedUnitPrice:
          (map['suggestedUnitPrice'] as num?)?.toDouble() ?? 0.0,
      preferredSupplierId: (map['preferredSupplierId'] as num?)?.toInt(),
      reason: (map['reason'] ?? '').toString(),
    );
  }
}

class RestockDraftResponseModel {
  final String advice;
  final bool usedLiveAi;
  final String modelUsed;
  final List<RestockDraftItemModel> items;

  const RestockDraftResponseModel({
    required this.advice,
    required this.usedLiveAi,
    required this.modelUsed,
    required this.items,
  });

  factory RestockDraftResponseModel.fromMap(Map<String, dynamic> map) {
    final raw = map['items'] as List<dynamic>? ?? const [];
    return RestockDraftResponseModel(
      advice: (map['advice'] ?? '').toString(),
      usedLiveAi: map['usedLiveAi'] == true,
      modelUsed: (map['modelUsed'] ?? '').toString(),
      items: raw
          .whereType<Map<String, dynamic>>()
          .map(RestockDraftItemModel.fromMap)
          .toList(),
    );
  }
}

class OrderUpsellItemModel {
  final int productId;
  final String productName;
  final String sku;
  final double price;
  final int availableStock;
  final String shortPitch;

  const OrderUpsellItemModel({
    required this.productId,
    required this.productName,
    required this.sku,
    required this.price,
    required this.availableStock,
    required this.shortPitch,
  });

  factory OrderUpsellItemModel.fromMap(Map<String, dynamic> map) {
    return OrderUpsellItemModel(
      productId: (map['productId'] as num?)?.toInt() ?? 0,
      productName: (map['productName'] ?? '').toString(),
      sku: (map['sku'] ?? '').toString(),
      price: (map['price'] as num?)?.toDouble() ?? 0.0,
      availableStock: (map['availableStock'] as num?)?.toInt() ?? 0,
      shortPitch: (map['shortPitch'] ?? '').toString(),
    );
  }
}

class OrderUpsellResponseModel {
  final bool usedLiveAi;
  final String modelUsed;
  final List<OrderUpsellItemModel> suggestions;

  const OrderUpsellResponseModel({
    required this.usedLiveAi,
    required this.modelUsed,
    required this.suggestions,
  });

  factory OrderUpsellResponseModel.fromMap(Map<String, dynamic> map) {
    final raw = map['suggestions'] as List<dynamic>? ?? const [];
    return OrderUpsellResponseModel(
      usedLiveAi: map['usedLiveAi'] == true,
      modelUsed: (map['modelUsed'] ?? '').toString(),
      suggestions: raw
          .whereType<Map<String, dynamic>>()
          .map(OrderUpsellItemModel.fromMap)
          .toList(),
    );
  }
}
