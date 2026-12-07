import 'dart:convert';
import '../../core/api/api_client.dart' as http;
import '../../core/constants/api_constants.dart';
import '../models/order_model.dart';
import '../models/paged_result_model.dart';

class OrderRepository {
  static const String baseUrl = '${ApiConstants.baseUrl}/Orders';

  /// Tạo đơn hàng (Backend tự động kiểm tra tồn kho, trừ tồn kho, ghi nhận phiếu xuất kho và cập nhật khách hàng)
  Future<int> insertOrder(
    OrderModel order,
    List<OrderItemModel> items, {
    String? idempotencyKey,
  }) async {
    final orderMap = order.toMap();
    orderMap['orderItems'] = items.map((i) => i.toMap()).toList();
    final key = idempotencyKey ?? http.generateIdempotencyKey();

    final response = await http.post(
      Uri.parse(baseUrl),
      headers: {
        'Content-Type': 'application/json',
        'Idempotency-Key': key,
      },
      body: jsonEncode(orderMap),
    );

    if (response.statusCode == 201) {
      final data = jsonDecode(response.body);
      return data['id'] as int;
    } else {
      try {
        final errorData = jsonDecode(response.body);
        throw Exception(errorData['message'] ?? 'Không thể tạo đơn hàng');
      } catch (e) {
        if (e is Exception && !e.toString().contains('FormatException')) {
          rethrow;
        }
        throw Exception('Lỗi khi tạo đơn hàng (Mã lỗi: ${response.statusCode})');
      }
    }
  }

  Future<List<OrderModel>> getAllOrders() async {
    final response = await http.get(Uri.parse(baseUrl));
    if (response.statusCode == 200) {
      Iterable l = jsonDecode(response.body);
      return List<OrderModel>.from(l.map((model) => OrderModel.fromMap(model)));
    } else {
      throw Exception('Không thể tải danh sách đơn hàng');
    }
  }

  Future<PagedResult<OrderModel>> getOrdersPaged({
    int page = 1,
    int pageSize = 20,
    String? search,
    String? status,
    int? customerId,
    DateTime? fromDate,
    DateTime? toDate,
    String? sortBy,
  }) async {
    final queryParams = <String, String>{
      'page': page.toString(),
      'pageSize': pageSize.toString(),
      if (search != null && search.trim().isNotEmpty) 'search': search.trim(),
      if (status != null && status.isNotEmpty) 'status': status,
      if (customerId != null && customerId > 0) 'customerId': customerId.toString(),
      if (fromDate != null) 'fromDate': fromDate.toIso8601String().split('T').first,
      if (toDate != null) 'toDate': toDate.toIso8601String().split('T').first,
      if (sortBy != null && sortBy.isNotEmpty) 'sortBy': sortBy,
    };

    final uri = Uri.parse(ApiConstants.ordersPagedUrl).replace(queryParameters: queryParams);
    final response = await http.get(uri);
    if (response.statusCode == 200) {
      final data = jsonDecode(response.body) as Map<String, dynamic>;
      return PagedResult.fromMap(data, OrderModel.fromMap);
    }
    throw Exception('Không thể tải danh sách đơn hàng phân trang (${response.statusCode})');
  }

  Future<OrderModel> getOrderById(int orderId) async {
    final response = await http.get(Uri.parse('$baseUrl/$orderId'));
    if (response.statusCode == 200) {
      final data = jsonDecode(response.body);
      return OrderModel.fromMap(data);
    } else {
      throw Exception('Không thể tải thông tin đơn hàng');
    }
  }

  Future<List<OrderItemModel>> getOrderItems(int orderId) async {
    final response = await http.get(Uri.parse('$baseUrl/$orderId'));
    if (response.statusCode == 200) {
      final data = jsonDecode(response.body);
      final items = data['orderItems'] as Iterable;
      return List<OrderItemModel>.from(items.map((i) => OrderItemModel.fromMap(i)));
    } else {
      throw Exception('Không thể tải chi tiết sản phẩm của đơn hàng');
    }
  }

  Future<String> uploadDeliveryProofImage(String filePath) async {
    final response = await http.uploadFile(
      Uri.parse('${ApiConstants.uploadUrl}?folder=deliveries'),
      filePath,
    );
    if (response.statusCode == 200) {
      final data = jsonDecode(response.body);
      final url = data['url']?.toString() ?? '';
      if (url.isEmpty) {
        throw Exception('Máy chủ không trả về đường dẫn ảnh bàn giao');
      }
      return url;
    } else {
      try {
        final err = jsonDecode(response.body);
        throw Exception(err['message'] ?? 'Không thể tải ảnh bàn giao lên máy chủ');
      } catch (e) {
        if (e is Exception && !e.toString().contains('FormatException')) {
          rethrow;
        }
        throw Exception('Lỗi tải ảnh bàn giao (Mã: ${response.statusCode})');
      }
    }
  }

  /// Lấy lịch sử sổ cái thanh toán (OrderPayments) của đơn hàng
  Future<List<OrderPaymentModel>> getOrderPayments(int orderId) async {
    final response = await http.get(Uri.parse('$baseUrl/$orderId/payments'));
    if (response.statusCode == 200) {
      final list = jsonDecode(response.body) as Iterable;
      return List<OrderPaymentModel>.from(
        list.map((item) => OrderPaymentModel.fromMap(item as Map<String, dynamic>)),
      );
    } else {
      throw Exception('Không thể tải lịch sử thanh toán (${response.statusCode})');
    }
  }

  /// Ghi nhận phiếu thu tiền mới vào sổ cái thanh toán (POST /api/Orders/{id}/payments)
  Future<OrderPaymentModel> addOrderPayment(
    int orderId, {
    required double amount,
    required String paymentMethod,
    String? referenceCode,
    String? note,
    String? idempotencyKey,
  }) async {
    final payload = <String, dynamic>{
      'amount': amount,
      'paymentMethod': paymentMethod,
      if (referenceCode != null && referenceCode.trim().isNotEmpty)
        'referenceCode': referenceCode.trim(),
      if (note != null && note.trim().isNotEmpty) 'note': note.trim(),
    };
    final key = idempotencyKey ?? http.generateIdempotencyKey();

    final response = await http.post(
      Uri.parse('$baseUrl/$orderId/payments'),
      headers: {
        'Content-Type': 'application/json',
        'Idempotency-Key': key,
      },
      body: jsonEncode(payload),
    );

    if (response.statusCode == 201 || response.statusCode == 200) {
      final data = jsonDecode(response.body) as Map<String, dynamic>;
      return OrderPaymentModel.fromMap(data);
    } else {
      try {
        final errorData = jsonDecode(response.body);
        throw Exception(errorData['message'] ?? 'Không thể ghi nhận thu tiền');
      } catch (e) {
        if (e is Exception && !e.toString().contains('FormatException')) {
          rethrow;
        }
        throw Exception('Lỗi ghi nhận thu tiền (Mã lỗi: ${response.statusCode})');
      }
    }
  }

  /// Lấy danh sách phiếu hoàn trả hàng của đơn
  Future<List<OrderReturnModel>> getOrderReturns(int orderId) async {
    final response = await http.get(Uri.parse('$baseUrl/$orderId/returns'));
    if (response.statusCode == 200) {
      final list = jsonDecode(response.body) as Iterable;
      return List<OrderReturnModel>.from(
        list.map((item) => OrderReturnModel.fromMap(item as Map<String, dynamic>)),
      );
    } else {
      throw Exception('Không thể tải lịch sử hoàn trả (${response.statusCode})');
    }
  }

  /// Tạo phiếu hoàn trả hàng từng phần (POST /api/Orders/{id}/returns)
  Future<OrderReturnModel> createOrderReturn(
    int orderId, {
    required String reason,
    required List<Map<String, dynamic>> items,
    String? idempotencyKey,
  }) async {
    final key = idempotencyKey ?? http.generateIdempotencyKey();
    final response = await http.post(
      Uri.parse('$baseUrl/$orderId/returns'),
      headers: {
        'Content-Type': 'application/json',
        'Idempotency-Key': key,
      },
      body: jsonEncode({
        'reason': reason.trim(),
        'items': items,
      }),
    );

    if (response.statusCode == 201 || response.statusCode == 200) {
      final data = jsonDecode(response.body) as Map<String, dynamic>;
      return OrderReturnModel.fromMap(data);
    } else {
      try {
        final errorData = jsonDecode(response.body);
        throw Exception(errorData['message'] ?? 'Không thể tạo phiếu hoàn trả hàng');
      } catch (e) {
        if (e is Exception && !e.toString().contains('FormatException')) {
          rethrow;
        }
        throw Exception('Lỗi tạo phiếu hoàn trả (Mã lỗi: ${response.statusCode})');
      }
    }
  }

  /// Cập nhật trạng thái đơn hàng & Xác thực giao hàng (POD)
  Future<OrderModel> updateOrderPayment(
    int orderId,
    double? paidAmount, {
    String? status,
    String? deliveryProofImageUrl,
    double? deliveryLatitude,
    double? deliveryLongitude,
    double? deliveryAccuracyMeters,
    String? deliveryAddressNote,
  }) async {
    final payload = <String, dynamic>{
      'paidAmount': ?paidAmount,
      'status': ?status,
      if (deliveryProofImageUrl != null && deliveryProofImageUrl.isNotEmpty)
        'deliveryProofImageUrl': deliveryProofImageUrl,
      if (deliveryLatitude != null && deliveryLongitude != null) ...{
        'deliveryLatitude': deliveryLatitude,
        'deliveryLongitude': deliveryLongitude,
        'deliveryAccuracyMeters': ?deliveryAccuracyMeters,
      },
      if (deliveryAddressNote != null && deliveryAddressNote.isNotEmpty)
        'deliveryAddressNote': deliveryAddressNote,
    };

    final response = await http.put(
      Uri.parse('$baseUrl/$orderId/Payment'),
      headers: {'Content-Type': 'application/json'},
      body: jsonEncode(payload),
    );

    if (response.statusCode == 200) {
      final data = jsonDecode(response.body);
      return OrderModel.fromMap(data);
    } else {
      try {
        final errorData = jsonDecode(response.body);
        throw Exception(errorData['message'] ?? 'Không thể cập nhật thanh toán');
      } catch (e) {
        if (e is Exception && !e.toString().contains('FormatException')) {
          rethrow;
        }
        throw Exception('Lỗi cập nhật thanh toán (Mã lỗi: ${response.statusCode})');
      }
    }
  }

  /// Hủy/Xóa đơn hàng (Backend tự động hoàn trả tồn kho và giảm doanh số khách hàng)
  Future<bool> deleteOrder(int orderId) async {
    final response = await http.delete(Uri.parse('$baseUrl/$orderId'));
    if (response.statusCode == 200 || response.statusCode == 204) {
      return true;
    } else {
      try {
        final errorData = jsonDecode(response.body);
        throw Exception(errorData['message'] ?? 'Không thể hủy đơn hàng');
      } catch (e) {
        if (e is Exception && !e.toString().contains('FormatException')) {
          rethrow;
        }
        throw Exception('Lỗi khi hủy đơn hàng (Mã lỗi: ${response.statusCode})');
      }
    }
  }
}
