class OrderModel {
  final int? id;
  final int customerId;
  final String? customerName;
  final String? customerPhone;
  final String orderDate;
  final String status; // 'PENDING', 'CONFIRMED', 'SHIPPED', 'COMPLETED', 'CANCELLED'
  final double totalAmount;
  final double paidAmount;
  final String? shippingAddress;
  final String? createdByName;
  final String? deliveryProofImageUrl;
  final double? deliveryLatitude;
  final double? deliveryLongitude;
  final double? deliveryAccuracyMeters;
  final String? deliveryAddressNote;
  final String? deliveredAt;
  final String? deliveredByName;
  final String? holdExpiresAt;
  final double returnedAmount;
  final List<OrderItemModel> items;
  final List<OrderPaymentModel> payments;

  OrderModel({
    this.id,
    required this.customerId,
    this.customerName,
    this.customerPhone,
    required this.orderDate,
    required this.status,
    required this.totalAmount,
    double? paidAmount,
    this.shippingAddress,
    this.createdByName,
    this.deliveryProofImageUrl,
    this.deliveryLatitude,
    this.deliveryLongitude,
    this.deliveryAccuracyMeters,
    this.deliveryAddressNote,
    this.deliveredAt,
    this.deliveredByName,
    this.holdExpiresAt,
    this.returnedAmount = 0.0,
    this.items = const [],
    this.payments = const [],
  }) : paidAmount = paidAmount ?? (status == 'CANCELLED' ? 0.0 : totalAmount);

  bool get hasDeliveryProof =>
      (deliveryProofImageUrl != null && deliveryProofImageUrl!.isNotEmpty) ||
      (deliveryLatitude != null && deliveryLongitude != null);

  double get netTotalAmount {
    final net = totalAmount - returnedAmount;
    return net > 0.0 ? net : 0.0;
  }

  double get debtAmount {
    if (status == 'CANCELLED') return 0.0;
    final diff = netTotalAmount - paidAmount;
    return diff > 0.01 ? diff : 0.0;
  }

  bool get isFullyPaid => debtAmount <= 0.01;

  String get paymentStatusText {
    if (status == 'CANCELLED') return 'Đã hủy';
    if (isFullyPaid) return 'Đã thanh toán đủ';
    if (paidAmount > 0) return 'Thanh toán 1 phần (Còn nợ)';
    return 'Chưa thanh toán (Ghi nợ)';
  }

  Map<String, dynamic> toMap() {
    return {
      if (id != null) 'id': id,
      'customerId': customerId,
      'orderDate': orderDate,
      'status': status,
      'totalAmount': totalAmount,
      'paidAmount': paidAmount,
      'shippingAddress': shippingAddress,
      'createdByName': createdByName,
      if (holdExpiresAt != null) 'holdExpiresAt': holdExpiresAt,
      if (items.isNotEmpty) 'orderItems': items.map((i) => i.toMap()).toList(),
      if (payments.isNotEmpty) 'payments': payments.map((p) => p.toMap()).toList(),
    };
  }

  factory OrderModel.fromMap(Map<String, dynamic> map) {
    String? cName;
    String? cPhone;
    if (map['customer'] != null && map['customer'] is Map) {
      cName = map['customer']['name'] as String?;
      cPhone = map['customer']['phone'] as String?;
    }

    List<OrderItemModel> itemsList = [];
    if (map['orderItems'] != null && map['orderItems'] is List) {
      itemsList = (map['orderItems'] as List)
          .map((item) => OrderItemModel.fromMap(item as Map<String, dynamic>))
          .toList();
    }

    List<OrderPaymentModel> paymentsList = [];
    final rawPayments = map['payments'] ?? map['orderPayments'];
    if (rawPayments != null && rawPayments is List) {
      paymentsList = rawPayments
          .map((p) => OrderPaymentModel.fromMap(p as Map<String, dynamic>))
          .toList();
    }

    final total = (map['totalAmount'] as num?)?.toDouble() ?? 0.0;
    final statusStr = map['status'] as String? ?? 'PENDING';
    final rawPaid = (map['paidAmount'] as num?)?.toDouble();

    return OrderModel(
      id: (map['id'] as num?)?.toInt(),
      customerId: (map['customerId'] as num?)?.toInt() ?? 0,
      customerName: cName,
      customerPhone: cPhone,
      orderDate: map['orderDate'] as String? ?? '',
      status: statusStr,
      totalAmount: total,
      paidAmount: rawPaid ?? (statusStr == 'CANCELLED' ? 0.0 : total),
      shippingAddress: map['shippingAddress'] as String?,
      createdByName: map['createdByName'] as String?,
      deliveryProofImageUrl: map['deliveryProofImageUrl'] as String?,
      deliveryLatitude: (map['deliveryLatitude'] as num?)?.toDouble(),
      deliveryLongitude: (map['deliveryLongitude'] as num?)?.toDouble(),
      deliveryAccuracyMeters: (map['deliveryAccuracyMeters'] as num?)?.toDouble(),
      deliveryAddressNote: map['deliveryAddressNote'] as String?,
      deliveredAt: map['deliveredAt'] as String?,
      deliveredByName: map['deliveredByName'] as String?,
      holdExpiresAt: map['holdExpiresAt'] as String?,
      returnedAmount: (map['returnedAmount'] as num?)?.toDouble() ?? 0.0,
      items: itemsList,
      payments: paymentsList,
    );
  }

  OrderModel copyWith({
    int? id,
    int? customerId,
    String? customerName,
    String? customerPhone,
    String? orderDate,
    String? status,
    double? totalAmount,
    double? paidAmount,
    String? shippingAddress,
    String? createdByName,
    String? deliveryProofImageUrl,
    double? deliveryLatitude,
    double? deliveryLongitude,
    double? deliveryAccuracyMeters,
    String? deliveryAddressNote,
    String? deliveredAt,
    String? deliveredByName,
    String? holdExpiresAt,
    double? returnedAmount,
    List<OrderItemModel>? items,
    List<OrderPaymentModel>? payments,
  }) {
    return OrderModel(
      id: id ?? this.id,
      customerId: customerId ?? this.customerId,
      customerName: customerName ?? this.customerName,
      customerPhone: customerPhone ?? this.customerPhone,
      orderDate: orderDate ?? this.orderDate,
      status: status ?? this.status,
      totalAmount: totalAmount ?? this.totalAmount,
      paidAmount: paidAmount ?? this.paidAmount,
      shippingAddress: shippingAddress ?? this.shippingAddress,
      createdByName: createdByName ?? this.createdByName,
      deliveryProofImageUrl: deliveryProofImageUrl ?? this.deliveryProofImageUrl,
      deliveryLatitude: deliveryLatitude ?? this.deliveryLatitude,
      deliveryLongitude: deliveryLongitude ?? this.deliveryLongitude,
      deliveryAccuracyMeters: deliveryAccuracyMeters ?? this.deliveryAccuracyMeters,
      deliveryAddressNote: deliveryAddressNote ?? this.deliveryAddressNote,
      deliveredAt: deliveredAt ?? this.deliveredAt,
      deliveredByName: deliveredByName ?? this.deliveredByName,
      holdExpiresAt: holdExpiresAt ?? this.holdExpiresAt,
      returnedAmount: returnedAmount ?? this.returnedAmount,
      items: items ?? this.items,
      payments: payments ?? this.payments,
    );
  }
}

class OrderItemModel {
  final int? id;
  final int orderId;
  final int productId;
  final String? productName;
  final String? productSku;
  final String? unit;
  final int quantity;
  final double price;
  final double costPrice;

  OrderItemModel({
    this.id,
    required this.orderId,
    required this.productId,
    this.productName,
    this.productSku,
    this.unit,
    required this.quantity,
    required this.price,
    this.costPrice = 0,
  });

  Map<String, dynamic> toMap() {
    return {
      if (id != null) 'id': id,
      'orderId': orderId,
      'productId': productId,
      'quantity': quantity,
      'price': price,
      'costPrice': costPrice,
    };
  }

  factory OrderItemModel.fromMap(Map<String, dynamic> map) {
    String? pName;
    String? pSku;
    String? pUnit;
    double pCost = 0;
    if (map['product'] != null && map['product'] is Map) {
      pName = map['product']['name'] as String?;
      pSku = map['product']['sku'] as String?;
      pUnit = map['product']['unit'] as String?;
      pCost = (map['product']['costPrice'] as num?)?.toDouble() ?? 0.0;
    }

    final itemPrice = (map['price'] as num?)?.toDouble() ?? 0.0;
    final rawCost = (map['costPrice'] as num?)?.toDouble() ?? 0.0;

    return OrderItemModel(
      id: (map['id'] as num?)?.toInt(),
      orderId: (map['orderId'] as num?)?.toInt() ?? 0,
      productId: (map['productId'] as num?)?.toInt() ?? 0,
      productName: pName,
      productSku: pSku,
      unit: pUnit,
      quantity: (map['quantity'] as num?)?.toInt() ?? 0,
      price: itemPrice,
      costPrice: rawCost > 0 ? rawCost : pCost,
    );
  }
}

class OrderPaymentModel {
  final int id;
  final int orderId;
  final double amount;
  final String paymentMethod;
  final String? referenceCode;
  final String? note;
  final int? collectedByUserId;
  final String collectedByUsername;
  final String createdAt;

  const OrderPaymentModel({
    required this.id,
    required this.orderId,
    required this.amount,
    required this.paymentMethod,
    this.referenceCode,
    this.note,
    this.collectedByUserId,
    required this.collectedByUsername,
    required this.createdAt,
  });

  String get paymentMethodLabel {
    switch (paymentMethod) {
      case 'BankTransfer':
        return 'Chuyển khoản';
      case 'Card':
        return 'Thẻ';
      case 'Refund':
        return 'Hoàn tiền';
      case 'Other':
        return 'Khác';
      case 'Cash':
      default:
        return 'Tiền mặt';
    }
  }

  factory OrderPaymentModel.fromMap(Map<String, dynamic> map) {
    return OrderPaymentModel(
      id: (map['id'] as num?)?.toInt() ?? 0,
      orderId: (map['orderId'] as num?)?.toInt() ?? 0,
      amount: (map['amount'] as num?)?.toDouble() ?? 0.0,
      paymentMethod: (map['paymentMethod'] as String?) ?? 'Cash',
      referenceCode: map['referenceCode'] as String?,
      note: map['note'] as String?,
      collectedByUserId: (map['collectedByUserId'] as num?)?.toInt(),
      collectedByUsername: (map['collectedByUsername'] as String?) ?? 'Nhân viên',
      createdAt: (map['createdAt'] as String?) ?? '',
    );
  }

  factory OrderPaymentModel.fromJson(Map<String, dynamic> json) =>
      OrderPaymentModel.fromMap(json);

  Map<String, dynamic> toMap() {
    return {
      'id': id,
      'orderId': orderId,
      'amount': amount,
      'paymentMethod': paymentMethod,
      if (referenceCode != null) 'referenceCode': referenceCode,
      if (note != null) 'note': note,
      if (collectedByUserId != null) 'collectedByUserId': collectedByUserId,
      'collectedByUsername': collectedByUsername,
      'createdAt': createdAt,
    };
  }

  Map<String, dynamic> toJson() => toMap();
}

class OrderReturnItemModel {
  final int id;
  final int orderReturnId;
  final int productId;
  final String productName;
  final String productSku;
  final int quantity;
  final double unitPrice;
  final double lineTotal;
  final bool restockToInventory;

  const OrderReturnItemModel({
    required this.id,
    required this.orderReturnId,
    required this.productId,
    required this.productName,
    required this.productSku,
    required this.quantity,
    required this.unitPrice,
    required this.lineTotal,
    required this.restockToInventory,
  });

  factory OrderReturnItemModel.fromMap(Map<String, dynamic> map) {
    final qty = (map['quantity'] as num?)?.toInt() ?? 0;
    final price = (map['unitPrice'] as num?)?.toDouble() ?? 0.0;
    return OrderReturnItemModel(
      id: (map['id'] as num?)?.toInt() ?? 0,
      orderReturnId: (map['orderReturnId'] as num?)?.toInt() ?? 0,
      productId: (map['productId'] as num?)?.toInt() ?? 0,
      productName: (map['productName'] as String?) ?? 'Sản phẩm',
      productSku: (map['productSku'] as String?) ?? '',
      quantity: qty,
      unitPrice: price,
      lineTotal: (map['lineTotal'] as num?)?.toDouble() ?? (price * qty),
      restockToInventory: map['restockToInventory'] as bool? ?? true,
    );
  }
}

class OrderReturnModel {
  final int id;
  final String returnCode;
  final int orderId;
  final String reason;
  final double totalRefundAmount;
  final double refundedCashAmount;
  final String processedByUsername;
  final String createdAt;
  final List<OrderReturnItemModel> items;

  const OrderReturnModel({
    required this.id,
    required this.returnCode,
    required this.orderId,
    required this.reason,
    required this.totalRefundAmount,
    required this.refundedCashAmount,
    required this.processedByUsername,
    required this.createdAt,
    this.items = const [],
  });

  factory OrderReturnModel.fromMap(Map<String, dynamic> map) {
    final rawItems = map['items'] as List<dynamic>? ?? const [];
    return OrderReturnModel(
      id: (map['id'] as num?)?.toInt() ?? 0,
      returnCode: (map['returnCode'] as String?) ?? '',
      orderId: (map['orderId'] as num?)?.toInt() ?? 0,
      reason: (map['reason'] as String?) ?? '',
      totalRefundAmount: (map['totalRefundAmount'] as num?)?.toDouble() ?? 0.0,
      refundedCashAmount: (map['refundedCashAmount'] as num?)?.toDouble() ?? 0.0,
      processedByUsername: (map['processedByUsername'] as String?) ?? 'Nhân viên',
      createdAt: (map['createdAt'] as String?) ?? '',
      items: rawItems
          .map((e) => OrderReturnItemModel.fromMap(Map<String, dynamic>.from(e as Map)))
          .toList(),
    );
  }
}
