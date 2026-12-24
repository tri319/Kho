class InventoryTransactionModel {
  final int? id;
  final int productId;
  final String? productName;
  final String? productSku;
  final String type; // 'IN', 'OUT', 'ADJUST'
  final int quantity;
  final String transactionDate;
  final int? referenceId; // orderId hoặc importId
  final int? supplierId; // Null nếu là xuất kho hoặc điều chỉnh
  final String? supplierName;
  final String? note;
  final String? createdByName;

  // Thông tin đầy đủ theo mẫu phiếu nhập / xuất
  final int? voucherId;
  final String? voucherNumber;
  final String? unit;
  final double unitPrice;
  final double lineTotal;
  final String? warehouseName;
  final String? partnerName;
  final String? delivererName;
  final String? warehouseKeeperName;
  final String? receiverName;
  final String? accountantName;
  final String? managerName;

  InventoryTransactionModel({
    this.id,
    required this.productId,
    this.productName,
    this.productSku,
    required this.type,
    required this.quantity,
    required this.transactionDate,
    this.referenceId,
    this.supplierId,
    this.supplierName,
    this.note,
    this.createdByName,
    this.voucherId,
    this.voucherNumber,
    this.unit = 'Cái',
    this.unitPrice = 0,
    this.lineTotal = 0,
    this.warehouseName,
    this.partnerName,
    this.delivererName,
    this.warehouseKeeperName,
    this.receiverName,
    this.accountantName,
    this.managerName,
  });

  Map<String, dynamic> toMap() {
    return {
      if (id != null) 'id': id,
      'productId': productId,
      'type': type,
      'quantity': quantity,
      'transactionDate': transactionDate,
      'referenceId': referenceId,
      'supplierId': supplierId,
      'note': note,
      'createdByName': createdByName,
      'voucherId': voucherId,
      'voucherNumber': voucherNumber,
      'unit': unit,
      'unitPrice': unitPrice,
      'lineTotal': lineTotal,
      'warehouseName': warehouseName,
      'partnerName': partnerName,
      'delivererName': delivererName,
      'warehouseKeeperName': warehouseKeeperName,
      'receiverName': receiverName,
      'accountantName': accountantName,
      'managerName': managerName,
    };
  }

  factory InventoryTransactionModel.fromMap(Map<String, dynamic> map) {
    String? pName;
    String? pSku;
    if (map['product'] != null && map['product'] is Map) {
      pName = map['product']['name'] as String?;
      pSku = map['product']['sku'] as String?;
    }

    String? sName;
    if (map['supplier'] != null && map['supplier'] is Map) {
      sName = map['supplier']['name'] as String?;
    }

    final qty = (map['quantity'] as num?)?.toInt() ?? 0;
    final uPrice = (map['unitPrice'] as num?)?.toDouble() ?? 0.0;
    final lTotal = (map['lineTotal'] as num?)?.toDouble() ?? (qty.abs() * uPrice);

    return InventoryTransactionModel(
      id: (map['id'] as num?)?.toInt(),
      productId: (map['productId'] as num?)?.toInt() ?? 0,
      productName: pName,
      productSku: pSku,
      type: map['type'] as String? ?? '',
      quantity: qty,
      transactionDate: map['transactionDate'] as String? ?? '',
      referenceId: (map['referenceId'] as num?)?.toInt(),
      supplierId: (map['supplierId'] as num?)?.toInt(),
      supplierName: sName,
      note: map['note'] as String?,
      createdByName: map['createdByName'] as String?,
      voucherId: map['voucherId'] as int?,
      voucherNumber: map['voucherNumber'] as String?,
      unit: (map['unit'] as String?) ?? 'Cái',
      unitPrice: uPrice,
      lineTotal: lTotal,
      warehouseName: map['warehouseName'] as String?,
      partnerName: map['partnerName'] as String?,
      delivererName: map['delivererName'] as String?,
      warehouseKeeperName: map['warehouseKeeperName'] as String?,
      receiverName: map['receiverName'] as String?,
      accountantName: map['accountantName'] as String?,
      managerName: map['managerName'] as String?,
    );
  }
}
