class ProductModel {
  final int? id;
  final String sku;
  final String name;
  final int categoryId;
  final double price;
  final double costPrice;
  final String? imageUrl;
  final int stockQuantity;
  final int minStockLevel;
  final String? expiryDate;
  final String? manufacturingDate;
  final String createdAt;

  ProductModel({
    this.id,
    required this.sku,
    required this.name,
    required this.categoryId,
    required this.price,
    this.costPrice = 0,
    this.imageUrl,
    this.stockQuantity = 0,
    this.minStockLevel = 0,
    this.expiryDate,
    this.manufacturingDate,
    required this.createdAt,
  });

  Map<String, dynamic> toMap() {
    return {
      if (id != null) 'id': id,
      'sku': sku,
      'name': name,
      'categoryId': categoryId,
      'price': price,
      'costPrice': costPrice,
      'imageUrl': imageUrl,
      'stockQuantity': stockQuantity,
      'minStockLevel': minStockLevel,
      'expiryDate': expiryDate,
      'manufacturingDate': manufacturingDate,
      'createdAt': createdAt,
    };
  }

  factory ProductModel.fromMap(Map<String, dynamic> map) {
    final priceVal = (map['price'] as num?)?.toDouble() ?? 0.0;
    final rawCost = (map['costPrice'] as num?)?.toDouble() ?? 0.0;
    return ProductModel(
      id: (map['id'] as num?)?.toInt(),
      sku: map['sku'] as String? ?? '',
      name: map['name'] as String? ?? '',
      categoryId: (map['categoryId'] as num?)?.toInt() ?? 0,
      price: priceVal,
      costPrice: rawCost,
      imageUrl: map['imageUrl'] as String?,
      stockQuantity: (map['stockQuantity'] as num?)?.toInt() ?? 0,
      minStockLevel: (map['minStockLevel'] as num?)?.toInt() ?? 0,
      expiryDate: map['expiryDate'] as String?,
      manufacturingDate: map['manufacturingDate'] as String?,
      createdAt: map['createdAt'] as String? ?? '',
    );
  }

  ProductModel copyWith({
    int? id,
    String? sku,
    String? name,
    int? categoryId,
    double? price,
    double? costPrice,
    String? imageUrl,
    int? stockQuantity,
    int? minStockLevel,
    String? expiryDate,
    String? manufacturingDate,
    String? createdAt,
  }) {
    return ProductModel(
      id: id ?? this.id,
      sku: sku ?? this.sku,
      name: name ?? this.name,
      categoryId: categoryId ?? this.categoryId,
      price: price ?? this.price,
      costPrice: costPrice ?? this.costPrice,
      imageUrl: imageUrl ?? this.imageUrl,
      stockQuantity: stockQuantity ?? this.stockQuantity,
      minStockLevel: minStockLevel ?? this.minStockLevel,
      expiryDate: expiryDate ?? this.expiryDate,
      manufacturingDate: manufacturingDate ?? this.manufacturingDate,
      createdAt: createdAt ?? this.createdAt,
    );
  }

  double get profitPerUnit => price - costPrice;
  double get profitMarginPercent => price > 0 ? ((price - costPrice) / price) * 100 : 0.0;

  // --- Date & Shelf Life Helper Getters ---
  bool get hasExpiry => expiryDate != null && expiryDate!.isNotEmpty;
  DateTime? get expiryDateTime => hasExpiry ? DateTime.tryParse(expiryDate!) : null;
  DateTime? get createdAtDateTime => DateTime.tryParse(createdAt);

  int? get remainingExpiryDays {
    if (expiryDateTime == null) return null;
    final exp = expiryDateTime!;
    final now = DateTime.now();
    final expDate = DateTime(exp.year, exp.month, exp.day);
    final today = DateTime(now.year, now.month, now.day);
    return expDate.difference(today).inDays;
  }

  int get daysInStock {
    final start = createdAtDateTime ?? DateTime.now();
    final now = DateTime.now();
    final startDate = DateTime(start.year, start.month, start.day);
    final today = DateTime(now.year, now.month, now.day);
    return today.difference(startDate).inDays;
  }

  bool get isExpired => remainingExpiryDays != null && remainingExpiryDays! < 0;
  bool get isExpiringSoon => remainingExpiryDays != null && remainingExpiryDays! >= 0 && remainingExpiryDays! <= 30;
  bool get isOldStock => !hasExpiry && daysInStock > 60;
}
