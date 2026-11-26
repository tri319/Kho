import 'inventory_transaction_model.dart';

class InventoryVoucherModel {
  final int? id;
  final String voucherNumber;
  final String type; // 'IN', 'OUT', 'ADJUST'
  final String voucherDate;
  final String? warehouseName;
  final int? supplierId;
  final String? supplierName;
  final int? customerId;
  final String? customerName;
  final String? partnerName;
  final String? delivererName;
  final String? warehouseKeeperName;
  final String? receiverName;
  final String? accountantName;
  final String? managerName;
  final String? createdByName;
  final String? note;
  final int totalQuantity;
  final double totalAmount;
  final List<InventoryTransactionModel> items;

  InventoryVoucherModel({
    this.id,
    this.voucherNumber = '',
    required this.type,
    required this.voucherDate,
    this.warehouseName,
    this.supplierId,
    this.supplierName,
    this.customerId,
    this.customerName,
    this.partnerName,
    this.delivererName,
    this.warehouseKeeperName,
    this.receiverName,
    this.accountantName,
    this.managerName,
    this.createdByName,
    this.note,
    this.totalQuantity = 0,
    this.totalAmount = 0,
    this.items = const [],
  });

  String get displayNumber =>
      voucherNumber.isNotEmpty ? voucherNumber : (id ?? 0).toString().padLeft(7, '0');

  String get displayPartner =>
      (partnerName != null && partnerName!.isNotEmpty)
          ? partnerName!
          : (supplierName ?? customerName ?? '');

  factory InventoryVoucherModel.fromMap(Map<String, dynamic> map) {
    String? supName;
    if (map['supplier'] != null && map['supplier'] is Map) {
      supName = map['supplier']['name'] as String?;
    }
    String? custName;
    if (map['customer'] != null && map['customer'] is Map) {
      custName = map['customer']['name'] as String?;
    }

    final rawItems = map['items'] as List<dynamic>? ?? [];
    final parsedItems = rawItems
        .map((e) => InventoryTransactionModel.fromMap(Map<String, dynamic>.from(e as Map)))
        .toList();

    return InventoryVoucherModel(
      id: map['id'] as int?,
      voucherNumber: (map['voucherNumber'] as String?) ?? '',
      type: (map['type'] as String?) ?? 'IN',
      voucherDate: (map['voucherDate'] as String?) ?? DateTime.now().toIso8601String(),
      warehouseName: map['warehouseName'] as String?,
      supplierId: map['supplierId'] as int?,
      supplierName: supName,
      customerId: map['customerId'] as int?,
      customerName: custName,
      partnerName: map['partnerName'] as String?,
      delivererName: map['delivererName'] as String?,
      warehouseKeeperName: map['warehouseKeeperName'] as String?,
      receiverName: map['receiverName'] as String?,
      accountantName: map['accountantName'] as String?,
      managerName: map['managerName'] as String?,
      createdByName: map['createdByName'] as String?,
      note: map['note'] as String?,
      totalQuantity: (map['totalQuantity'] as num?)?.toInt() ?? 0,
      totalAmount: (map['totalAmount'] as num?)?.toDouble() ?? 0.0,
      items: parsedItems,
    );
  }
}
