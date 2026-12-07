import 'dart:convert';
import '../../core/api/api_client.dart' as http;
import '../../core/constants/api_constants.dart';
import '../models/inventory_transaction_model.dart';
import '../models/inventory_voucher_model.dart';
import '../models/paged_result_model.dart';

class InventoryRepository {
  static const String baseUrl = '${ApiConstants.baseUrl}/InventoryTransactions';
  static const String vouchersUrl = '${ApiConstants.baseUrl}/InventoryVouchers';

  /// Thêm phiếu kho đơn lẻ (tương thích ngược)
  Future<int> insertTransaction(InventoryTransactionModel transaction) async {
    final response = await http.post(
      Uri.parse(baseUrl),
      headers: {'Content-Type': 'application/json'},
      body: jsonEncode(transaction.toMap()),
    );

    if (response.statusCode == 201) {
      final data = jsonDecode(response.body);
      return data['id'] as int;
    } else {
      throw _extractException(response.body, response.statusCode, 'Thao tác giao dịch kho thất bại');
    }
  }

  /// Tạo Phiếu Nhập / Xuất Kho đầy đủ (hỗ trợ nhiều mặt hàng)
  Future<InventoryVoucherModel> createVoucher(
    Map<String, dynamic> payload, {
    String? idempotencyKey,
  }) async {
    final key = idempotencyKey ?? http.generateIdempotencyKey();
    final response = await http.post(
      Uri.parse(vouchersUrl),
      headers: {
        'Content-Type': 'application/json',
        'Idempotency-Key': key,
      },
      body: jsonEncode(payload),
    );

    if (response.statusCode == 201 || response.statusCode == 200) {
      final data = jsonDecode(response.body) as Map<String, dynamic>;
      return InventoryVoucherModel.fromMap(data);
    } else {
      throw _extractException(response.body, response.statusCode, 'Lập phiếu kho thất bại');
    }
  }

  Future<String?> getNextVoucherNumber() async {
    try {
      final response = await http.get(Uri.parse('$vouchersUrl/NextNumber'));
      if (response.statusCode == 200) {
        final data = jsonDecode(response.body);
        return data['voucherNumber'] as String?;
      }
    } catch (_) {}
    return null;
  }

  Future<List<InventoryVoucherModel>> getAllVouchers() async {
    final response = await http.get(Uri.parse(vouchersUrl));
    if (response.statusCode == 200) {
      final List<dynamic> l = jsonDecode(response.body);
      return l
          .map((model) => InventoryVoucherModel.fromMap(Map<String, dynamic>.from(model as Map)))
          .toList();
    } else {
      throw Exception('Không thể tải danh sách phiếu nhập/xuất kho');
    }
  }

  Future<List<InventoryTransactionModel>> getAllTransactions() async {
    final response = await http.get(Uri.parse(baseUrl));
    if (response.statusCode == 200) {
      Iterable l = jsonDecode(response.body);
      return List<InventoryTransactionModel>.from(
        l.map((model) => InventoryTransactionModel.fromMap(model)),
      );
    } else {
      throw Exception('Không thể tải lịch sử giao dịch kho');
    }
  }

  Future<PagedResult<InventoryVoucherModel>> getVouchersPaged({
    int page = 1,
    int pageSize = 20,
    String? search,
    String? type,
    int? productId,
    int? supplierId,
    DateTime? fromDate,
    DateTime? toDate,
  }) async {
    final queryParams = <String, String>{
      'page': page.toString(),
      'pageSize': pageSize.toString(),
      if (search != null && search.trim().isNotEmpty) 'search': search.trim(),
      if (type != null && type.isNotEmpty) 'type': type,
      if (productId != null && productId > 0) 'productId': productId.toString(),
      if (supplierId != null && supplierId > 0) 'supplierId': supplierId.toString(),
      if (fromDate != null) 'fromDate': fromDate.toIso8601String().split('T').first,
      if (toDate != null) 'toDate': toDate.toIso8601String().split('T').first,
    };

    final uri = Uri.parse(ApiConstants.inventoryVouchersPagedUrl).replace(queryParameters: queryParams);
    final response = await http.get(uri);
    if (response.statusCode == 200) {
      final data = jsonDecode(response.body) as Map<String, dynamic>;
      return PagedResult.fromMap(data, InventoryVoucherModel.fromMap);
    }
    throw Exception('Không thể tải danh sách phiếu kho phân trang (${response.statusCode})');
  }

  Future<PagedResult<InventoryTransactionModel>> getTransactionsPaged({
    int page = 1,
    int pageSize = 20,
    String? search,
    String? type,
    int? productId,
    int? supplierId,
    DateTime? fromDate,
    DateTime? toDate,
  }) async {
    final queryParams = <String, String>{
      'page': page.toString(),
      'pageSize': pageSize.toString(),
      if (search != null && search.trim().isNotEmpty) 'search': search.trim(),
      if (type != null && type.isNotEmpty) 'type': type,
      if (productId != null && productId > 0) 'productId': productId.toString(),
      if (supplierId != null && supplierId > 0) 'supplierId': supplierId.toString(),
      if (fromDate != null) 'fromDate': fromDate.toIso8601String().split('T').first,
      if (toDate != null) 'toDate': toDate.toIso8601String().split('T').first,
    };

    final uri = Uri.parse(ApiConstants.inventoryTransactionsPagedUrl).replace(queryParameters: queryParams);
    final response = await http.get(uri);
    if (response.statusCode == 200) {
      final data = jsonDecode(response.body) as Map<String, dynamic>;
      return PagedResult.fromMap(data, InventoryTransactionModel.fromMap);
    }
    throw Exception('Không thể tải giao dịch kho phân trang (${response.statusCode})');
  }

  Future<List<InventoryTransactionModel>> getTransactionsByProduct(int productId) async {
    final all = await getAllTransactions();
    return all.where((t) => t.productId == productId).toList();
  }

  Exception _extractException(String body, int statusCode, String fallbackMsg) {
    try {
      final errorData = jsonDecode(body);
      return Exception(errorData['message'] ?? fallbackMsg);
    } catch (e) {
      return Exception('$fallbackMsg (Mã lỗi: $statusCode)');
    }
  }
}
