class PagedSummaryModel {
  final int? totalStockUnits;
  final double? totalStockValue;
  final double? totalStockRetailValue;
  final int? lowStockCount;
  final int? expiringCount;
  final double? totalRevenue;
  final double? totalPaidAmount;
  final double? totalDebtAmount;
  final int? pendingCount;
  final double? totalAmount;
  final int? totalQuantity;

  const PagedSummaryModel({
    this.totalStockUnits,
    this.totalStockValue,
    this.totalStockRetailValue,
    this.lowStockCount,
    this.expiringCount,
    this.totalRevenue,
    this.totalPaidAmount,
    this.totalDebtAmount,
    this.pendingCount,
    this.totalAmount,
    this.totalQuantity,
  });

  factory PagedSummaryModel.fromMap(Map<String, dynamic> map) {
    return PagedSummaryModel(
      totalStockUnits: (map['totalStockUnits'] as num?)?.toInt(),
      totalStockValue: (map['totalStockValue'] as num?)?.toDouble(),
      totalStockRetailValue: (map['totalStockRetailValue'] as num?)?.toDouble(),
      lowStockCount: (map['lowStockCount'] as num?)?.toInt(),
      expiringCount: (map['expiringCount'] as num?)?.toInt(),
      totalRevenue: (map['totalRevenue'] as num?)?.toDouble(),
      totalPaidAmount: (map['totalPaidAmount'] as num?)?.toDouble(),
      totalDebtAmount: (map['totalDebtAmount'] as num?)?.toDouble(),
      pendingCount: (map['pendingCount'] as num?)?.toInt(),
      totalAmount: (map['totalAmount'] as num?)?.toDouble(),
      totalQuantity: (map['totalQuantity'] as num?)?.toInt(),
    );
  }
}

class PagedResult<T> {
  final List<T> items;
  final int page;
  final int pageSize;
  final int totalCount;
  final int totalPages;
  final bool hasPreviousPage;
  final bool hasNextPage;
  final PagedSummaryModel? summary;

  const PagedResult({
    this.items = const [],
    this.page = 1,
    this.pageSize = 20,
    this.totalCount = 0,
    this.totalPages = 0,
    this.hasPreviousPage = false,
    this.hasNextPage = false,
    this.summary,
  });

  factory PagedResult.fromMap(
    Map<String, dynamic> map,
    T Function(Map<String, dynamic>) itemFromMap,
  ) {
    final rawItems = map['items'] as List? ?? const [];
    final items = rawItems
        .map((e) => itemFromMap(Map<String, dynamic>.from(e as Map)))
        .toList();

    final summaryRaw = map['summary'];
    final summary = summaryRaw is Map
        ? PagedSummaryModel.fromMap(Map<String, dynamic>.from(summaryRaw))
        : null;

    return PagedResult<T>(
      items: items,
      page: (map['page'] as num?)?.toInt() ?? 1,
      pageSize: (map['pageSize'] as num?)?.toInt() ?? 20,
      totalCount: (map['totalCount'] as num?)?.toInt() ?? items.length,
      totalPages: (map['totalPages'] as num?)?.toInt() ?? 0,
      hasPreviousPage: map['hasPreviousPage'] as bool? ?? false,
      hasNextPage: map['hasNextPage'] as bool? ?? false,
      summary: summary,
    );
  }

  /// Nối trang tiếp theo và khử trùng theo ID để danh sách cuộn vô tận không bị lặp item.
  PagedResult<T> appendPage(
    PagedResult<T> nextPage,
    int? Function(T item) idSelector,
  ) {
    final seenIds = <int>{};
    final merged = <T>[];

    for (final item in items) {
      final id = idSelector(item);
      if (id == null || seenIds.add(id)) {
        merged.add(item);
      }
    }
    for (final item in nextPage.items) {
      final id = idSelector(item);
      if (id == null || seenIds.add(id)) {
        merged.add(item);
      }
    }

    return PagedResult<T>(
      items: merged,
      page: nextPage.page,
      pageSize: nextPage.pageSize,
      totalCount: nextPage.totalCount,
      totalPages: nextPage.totalPages,
      hasPreviousPage: nextPage.hasPreviousPage,
      hasNextPage: nextPage.hasNextPage,
      summary: nextPage.summary ?? summary,
    );
  }
}
