class LowStockItemModel {
  final int id;
  final String sku;
  final String name;
  final int stockQuantity;
  final int minStockLevel;
  final double price;

  LowStockItemModel({
    required this.id,
    required this.sku,
    required this.name,
    required this.stockQuantity,
    required this.minStockLevel,
    required this.price,
  });

  factory LowStockItemModel.fromMap(Map<String, dynamic> map) {
    return LowStockItemModel(
      id: map['id'] as int? ?? 0,
      sku: map['sku'] as String? ?? '',
      name: map['name'] as String? ?? '',
      stockQuantity: map['stockQuantity'] as int? ?? 0,
      minStockLevel: map['minStockLevel'] as int? ?? 0,
      price: (map['price'] as num?)?.toDouble() ?? 0.0,
    );
  }
}

class TopSellingItemModel {
  final int productId;
  final String productName;
  final String productSku;
  final int totalSold;
  final double totalRevenue;

  TopSellingItemModel({
    required this.productId,
    required this.productName,
    required this.productSku,
    required this.totalSold,
    required this.totalRevenue,
  });

  factory TopSellingItemModel.fromMap(Map<String, dynamic> map) {
    return TopSellingItemModel(
      productId: map['productId'] as int? ?? 0,
      productName: map['productName'] as String? ?? '',
      productSku: map['productSku'] as String? ?? '',
      totalSold: map['totalSold'] as int? ?? 0,
      totalRevenue: (map['totalRevenue'] as num?)?.toDouble() ?? 0.0,
    );
  }
}

class DailyRevenueModel {
  final String date;
  final String dayOfWeek;
  final double revenue;
  final int orderCount;

  DailyRevenueModel({
    required this.date,
    required this.dayOfWeek,
    required this.revenue,
    required this.orderCount,
  });

  factory DailyRevenueModel.fromMap(Map<String, dynamic> map) {
    return DailyRevenueModel(
      date: map['date'] as String? ?? '',
      dayOfWeek: map['dayOfWeek'] as String? ?? '',
      revenue: (map['revenue'] as num?)?.toDouble() ?? 0.0,
      orderCount: map['orderCount'] as int? ?? 0,
    );
  }
}

class OverviewReportModel {
  final double totalRevenue;
  final double totalCostOfGoodsSold;
  final double grossProfit;
  final double profitMargin;
  final int totalOrders;
  final int completedOrders;
  final int pendingOrders;
  final int totalProducts;
  final int totalCustomers;
  final int totalStockQuantity;
  final double totalInventoryValue;
  final double totalInventoryCostValue;
  final double totalCustomerDebt;
  final int debtOrdersCount;
  final List<LowStockItemModel> lowStockProducts;
  final List<TopSellingItemModel> topSellingProducts;
  final List<DailyRevenueModel> dailyRevenueLast7Days;

  OverviewReportModel({
    required this.totalRevenue,
    this.totalCostOfGoodsSold = 0.0,
    this.grossProfit = 0.0,
    this.profitMargin = 0.0,
    required this.totalOrders,
    required this.completedOrders,
    required this.pendingOrders,
    required this.totalProducts,
    required this.totalCustomers,
    required this.totalStockQuantity,
    required this.totalInventoryValue,
    this.totalInventoryCostValue = 0.0,
    this.totalCustomerDebt = 0.0,
    this.debtOrdersCount = 0,
    required this.lowStockProducts,
    required this.topSellingProducts,
    required this.dailyRevenueLast7Days,
  });

  factory OverviewReportModel.fromMap(Map<String, dynamic> map) {
    final rev = (map['totalRevenue'] as num?)?.toDouble() ?? 0.0;
    final cogs = (map['totalCostOfGoodsSold'] as num?)?.toDouble() ?? 0.0;
    final profit = (map['grossProfit'] as num?)?.toDouble() ?? (rev - cogs);
    final margin = (map['profitMargin'] as num?)?.toDouble() ?? (rev > 0 ? (profit / rev) * 100 : 0.0);
    final invVal = (map['totalInventoryValue'] as num?)?.toDouble() ?? 0.0;

    return OverviewReportModel(
      totalRevenue: rev,
      totalCostOfGoodsSold: cogs,
      grossProfit: profit,
      profitMargin: margin,
      totalOrders: (map['totalOrders'] as num?)?.toInt() ?? 0,
      completedOrders: (map['completedOrders'] as num?)?.toInt() ?? 0,
      pendingOrders: (map['pendingOrders'] as num?)?.toInt() ?? 0,
      totalProducts: (map['totalProducts'] as num?)?.toInt() ?? 0,
      totalCustomers: (map['totalCustomers'] as num?)?.toInt() ?? 0,
      totalStockQuantity: (map['totalStockQuantity'] as num?)?.toInt() ?? 0,
      totalInventoryValue: invVal,
      totalInventoryCostValue: (map['totalInventoryCostValue'] as num?)?.toDouble() ?? 0.0,
      totalCustomerDebt: (map['totalCustomerDebt'] as num?)?.toDouble() ?? 0.0,
      debtOrdersCount: map['debtOrdersCount'] as int? ?? 0,
      lowStockProducts: (map['lowStockProducts'] as List<dynamic>?)
              ?.map((item) => LowStockItemModel.fromMap(item as Map<String, dynamic>))
              .toList() ??
          [],
      topSellingProducts: (map['topSellingProducts'] as List<dynamic>?)
              ?.map((item) => TopSellingItemModel.fromMap(item as Map<String, dynamic>))
              .toList() ??
          [],
      dailyRevenueLast7Days: (map['dailyRevenueLast7Days'] as List<dynamic>?)
              ?.map((item) => DailyRevenueModel.fromMap(item as Map<String, dynamic>))
              .toList() ??
          [],
    );
  }
}
