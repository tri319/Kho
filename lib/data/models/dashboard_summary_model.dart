import 'order_model.dart';

class DashboardRevenuePointModel {
  final String date;
  final String label;
  final String dayOfWeek;
  final double revenue;
  final int orderCount;

  const DashboardRevenuePointModel({
    required this.date,
    required this.label,
    required this.dayOfWeek,
    required this.revenue,
    required this.orderCount,
  });

  factory DashboardRevenuePointModel.fromMap(Map<String, dynamic> map) {
    return DashboardRevenuePointModel(
      date: map['date']?.toString() ?? '',
      label: map['label']?.toString() ?? '',
      dayOfWeek: map['dayOfWeek']?.toString() ?? '',
      revenue: (map['revenue'] as num?)?.toDouble() ?? 0.0,
      orderCount: (map['orderCount'] as num?)?.toInt() ?? 0,
    );
  }
}

class DashboardUrgentProductModel {
  final int id;
  final String sku;
  final String name;
  final int stockQuantity;
  final int minStockLevel;
  final double price;
  final double costPrice;
  final String? expiryDate;
  final String? createdAt;
  final int? remainingDays;
  final bool isExpired;
  final bool isExpiringSoon;
  final int daysInStock;

  const DashboardUrgentProductModel({
    required this.id,
    required this.sku,
    required this.name,
    required this.stockQuantity,
    required this.minStockLevel,
    required this.price,
    required this.costPrice,
    this.expiryDate,
    this.createdAt,
    this.remainingDays,
    this.isExpired = false,
    this.isExpiringSoon = false,
    this.daysInStock = 0,
  });

  factory DashboardUrgentProductModel.fromMap(Map<String, dynamic> map) {
    return DashboardUrgentProductModel(
      id: (map['id'] as num?)?.toInt() ?? 0,
      sku: map['sku']?.toString() ?? '',
      name: map['name']?.toString() ?? '',
      stockQuantity: (map['stockQuantity'] as num?)?.toInt() ?? 0,
      minStockLevel: (map['minStockLevel'] as num?)?.toInt() ?? 0,
      price: (map['price'] as num?)?.toDouble() ?? 0.0,
      costPrice: (map['costPrice'] as num?)?.toDouble() ?? 0.0,
      expiryDate: map['expiryDate']?.toString(),
      createdAt: map['createdAt']?.toString(),
      remainingDays: (map['remainingDays'] as num?)?.toInt(),
      isExpired: map['isExpired'] as bool? ?? false,
      isExpiringSoon: map['isExpiringSoon'] as bool? ?? false,
      daysInStock: (map['daysInStock'] as num?)?.toInt() ?? 0,
    );
  }
}

class DashboardRecentOrderModel {
  final int id;
  final int customerId;
  final String customerName;
  final String? customerPhone;
  final String orderDate;
  final String status;
  final double totalAmount;
  final double paidAmount;
  final double returnedAmount;

  const DashboardRecentOrderModel({
    required this.id,
    required this.customerId,
    required this.customerName,
    this.customerPhone,
    required this.orderDate,
    required this.status,
    required this.totalAmount,
    required this.paidAmount,
    this.returnedAmount = 0.0,
  });

  factory DashboardRecentOrderModel.fromMap(Map<String, dynamic> map) {
    return DashboardRecentOrderModel(
      id: (map['id'] as num?)?.toInt() ?? 0,
      customerId: (map['customerId'] as num?)?.toInt() ?? 0,
      customerName: map['customerName']?.toString() ?? 'Khách lẻ',
      customerPhone: map['customerPhone']?.toString(),
      orderDate: map['orderDate']?.toString() ?? '',
      status: map['status']?.toString() ?? 'COMPLETED',
      totalAmount: (map['totalAmount'] as num?)?.toDouble() ?? 0.0,
      paidAmount: (map['paidAmount'] as num?)?.toDouble() ?? 0.0,
      returnedAmount: (map['returnedAmount'] as num?)?.toDouble() ?? 0.0,
    );
  }

  OrderModel toOrderModel() {
    return OrderModel(
      id: id,
      customerId: customerId,
      customerName: customerName,
      customerPhone: customerPhone,
      orderDate: orderDate,
      status: status,
      totalAmount: totalAmount,
      paidAmount: paidAmount,
      returnedAmount: returnedAmount,
    );
  }
}

class DashboardSummaryModel {
  final int totalProducts;
  final int totalStockQuantity;
  final double totalInventoryValue;
  final double totalInventoryCostValue;
  final int lowStockCount;
  final int expiringSoonCount;
  final int expiredCount;
  final int expiringOrExpiredCount;
  final int agingStockCount;

  final int totalOrders;
  final int completedOrders;
  final int pendingOrders;
  final int cancelledOrders;
  final int totalCustomers;

  final double totalRevenue;
  final double completedRevenue;
  final double totalPaidAmount;
  final double totalCustomerDebt;
  final int debtOrdersCount;
  final double totalCostOfGoodsSold;
  final double grossProfit;
  final double profitMargin;

  final List<DashboardRevenuePointModel> revenueChartPoints;
  final List<DashboardUrgentProductModel> lowStockUrgentProducts;
  final List<DashboardRecentOrderModel> recentOrders;

  const DashboardSummaryModel({
    this.totalProducts = 0,
    this.totalStockQuantity = 0,
    this.totalInventoryValue = 0.0,
    this.totalInventoryCostValue = 0.0,
    this.lowStockCount = 0,
    this.expiringSoonCount = 0,
    this.expiredCount = 0,
    this.expiringOrExpiredCount = 0,
    this.agingStockCount = 0,
    this.totalOrders = 0,
    this.completedOrders = 0,
    this.pendingOrders = 0,
    this.cancelledOrders = 0,
    this.totalCustomers = 0,
    this.totalRevenue = 0.0,
    this.completedRevenue = 0.0,
    this.totalPaidAmount = 0.0,
    this.totalCustomerDebt = 0.0,
    this.debtOrdersCount = 0,
    this.totalCostOfGoodsSold = 0.0,
    this.grossProfit = 0.0,
    this.profitMargin = 0.0,
    this.revenueChartPoints = const [],
    this.lowStockUrgentProducts = const [],
    this.recentOrders = const [],
  });

  int get safeStockCount => (totalProducts - lowStockCount).clamp(0, 99999999);

  double get stockHealthRatio =>
      totalProducts > 0 ? (safeStockCount / totalProducts).clamp(0.0, 1.0) : 1.0;

  double get paidRatio =>
      totalRevenue > 0 ? (totalPaidAmount / totalRevenue).clamp(0.0, 1.0) : 1.0;

  double get orderDoneRatio => (completedOrders + pendingOrders) > 0
      ? (completedOrders / (completedOrders + pendingOrders)).clamp(0.0, 1.0)
      : 1.0;

  factory DashboardSummaryModel.fromMap(Map<String, dynamic> map) {
    final chartList = (map['revenueChartPoints'] as List?)
            ?.map((e) => DashboardRevenuePointModel.fromMap(Map<String, dynamic>.from(e as Map)))
            .toList() ??
        const <DashboardRevenuePointModel>[];

    final urgentList = (map['lowStockUrgentProducts'] as List?)
            ?.map((e) => DashboardUrgentProductModel.fromMap(Map<String, dynamic>.from(e as Map)))
            .toList() ??
        const <DashboardUrgentProductModel>[];

    final recentList = (map['recentOrders'] as List?)
            ?.map((e) => DashboardRecentOrderModel.fromMap(Map<String, dynamic>.from(e as Map)))
            .toList() ??
        const <DashboardRecentOrderModel>[];

    final expSoon = (map['expiringSoonCount'] as num?)?.toInt() ?? 0;
    final expDone = (map['expiredCount'] as num?)?.toInt() ?? 0;
    final expOrExpired = (map['expiringOrExpiredCount'] as num?)?.toInt() ?? (expSoon + expDone);

    return DashboardSummaryModel(
      totalProducts: (map['totalProducts'] as num?)?.toInt() ?? 0,
      totalStockQuantity: (map['totalStockQuantity'] as num?)?.toInt() ?? 0,
      totalInventoryValue: (map['totalInventoryValue'] as num?)?.toDouble() ?? 0.0,
      totalInventoryCostValue: (map['totalInventoryCostValue'] as num?)?.toDouble() ?? 0.0,
      lowStockCount: (map['lowStockCount'] as num?)?.toInt() ?? 0,
      expiringSoonCount: expSoon,
      expiredCount: expDone,
      expiringOrExpiredCount: expOrExpired,
      agingStockCount: (map['agingStockCount'] as num?)?.toInt() ?? 0,
      totalOrders: (map['totalOrders'] as num?)?.toInt() ?? 0,
      completedOrders: (map['completedOrders'] as num?)?.toInt() ?? 0,
      pendingOrders: (map['pendingOrders'] as num?)?.toInt() ?? 0,
      cancelledOrders: (map['cancelledOrders'] as num?)?.toInt() ?? 0,
      totalCustomers: (map['totalCustomers'] as num?)?.toInt() ?? 0,
      totalRevenue: (map['totalRevenue'] as num?)?.toDouble() ?? 0.0,
      completedRevenue: (map['completedRevenue'] as num?)?.toDouble() ?? 0.0,
      totalPaidAmount: (map['totalPaidAmount'] as num?)?.toDouble() ?? 0.0,
      totalCustomerDebt: (map['totalCustomerDebt'] as num?)?.toDouble() ?? 0.0,
      debtOrdersCount: (map['debtOrdersCount'] as num?)?.toInt() ?? 0,
      totalCostOfGoodsSold: (map['totalCostOfGoodsSold'] as num?)?.toDouble() ?? 0.0,
      grossProfit: (map['grossProfit'] as num?)?.toDouble() ?? 0.0,
      profitMargin: (map['profitMargin'] as num?)?.toDouble() ?? 0.0,
      revenueChartPoints: chartList,
      lowStockUrgentProducts: urgentList,
      recentOrders: recentList,
    );
  }
}
