import 'dart:convert';
import '../../core/api/api_client.dart' as http;
import '../../core/constants/api_constants.dart';
import '../models/paged_result_model.dart';
import '../models/product_model.dart';

class ProductRepository {
  static const String baseUrl = '${ApiConstants.baseUrl}/Products';

  String _extractError(String body, String fallback) {
    try {
      final data = jsonDecode(body);
      if (data is Map && data['message'] != null) {
        return data['message'].toString();
      }
    } catch (_) {}
    return fallback;
  }

  Future<int> insert(ProductModel product) async {
    final response = await http.post(
      Uri.parse(baseUrl),
      headers: {'Content-Type': 'application/json'},
      body: jsonEncode(product.toMap()),
    );
    if (response.statusCode == 201) {
      final data = jsonDecode(response.body);
      return data['id'] as int;
    } else {
      throw Exception(_extractError(response.body, 'Không thể thêm sản phẩm'));
    }
  }

  Future<List<ProductModel>> getAllProducts() async {
    final response = await http.get(Uri.parse(baseUrl));
    if (response.statusCode == 200) {
      Iterable l = jsonDecode(response.body);
      return List<ProductModel>.from(l.map((model) => ProductModel.fromMap(model)));
    } else {
      throw Exception('Failed to load products');
    }
  }

  Future<PagedResult<ProductModel>> getProductsPaged({
    int page = 1,
    int pageSize = 20,
    String? search,
    int? categoryId,
    String? stockStatus,
    int? expiryWithinDays,
    int? stockAgeOverDays,
    DateTime? expiryFrom,
    DateTime? expiryTo,
    DateTime? createdFrom,
    DateTime? createdTo,
    String? sortBy,
  }) async {
    final queryParams = <String, String>{
      'page': page.toString(),
      'pageSize': pageSize.toString(),
      if (search != null && search.trim().isNotEmpty) 'search': search.trim(),
      if (categoryId != null && categoryId > 0) 'categoryId': categoryId.toString(),
      if (stockStatus != null && stockStatus.isNotEmpty) 'stockStatus': stockStatus,
      if (expiryWithinDays != null) 'expiryWithinDays': expiryWithinDays.toString(),
      if (stockAgeOverDays != null) 'stockAgeOverDays': stockAgeOverDays.toString(),
      if (expiryFrom != null) 'expiryFrom': expiryFrom.toIso8601String().split('T').first,
      if (expiryTo != null) 'expiryTo': expiryTo.toIso8601String().split('T').first,
      if (createdFrom != null) 'createdFrom': createdFrom.toIso8601String().split('T').first,
      if (createdTo != null) 'createdTo': createdTo.toIso8601String().split('T').first,
      if (sortBy != null && sortBy.isNotEmpty) 'sortBy': sortBy,
    };

    final uri = Uri.parse(ApiConstants.productsPagedUrl).replace(queryParameters: queryParams);
    final response = await http.get(uri);
    if (response.statusCode == 200) {
      final data = jsonDecode(response.body) as Map<String, dynamic>;
      return PagedResult.fromMap(data, ProductModel.fromMap);
    }
    throw Exception(_extractError(response.body, 'Không thể tải danh sách sản phẩm phân trang'));
  }

  Future<List<ProductModel>> getProductsByCategory(int categoryId) async {
    // Để tối ưu, backend nên có endpoint lọc theo category, hoặc lọc tại client
    final allProducts = await getAllProducts();
    return allProducts.where((p) => p.categoryId == categoryId).toList();
  }

  Future<ProductModel?> getProductById(int id) async {
    final response = await http.get(Uri.parse('$baseUrl/$id'));
    if (response.statusCode == 200) {
      return ProductModel.fromMap(jsonDecode(response.body));
    } else if (response.statusCode == 404) {
      return null;
    } else {
      throw Exception('Failed to load product');
    }
  }

  Future<int> update(ProductModel product) async {
    final response = await http.put(
      Uri.parse('$baseUrl/${product.id}'),
      headers: {'Content-Type': 'application/json'},
      body: jsonEncode(product.toMap()),
    );
    if (response.statusCode == 204) {
      return 1;
    } else {
      throw Exception(_extractError(response.body, 'Không thể cập nhật sản phẩm'));
    }
  }

  Future<int> updateStock(int productId, int quantityChange) async {
    // Với API, thường sẽ cập nhật toàn bộ Product hoặc gọi endpoint riêng để cập nhật stock
    final product = await getProductById(productId);
    if (product != null) {
      final updatedProduct = product.copyWith(stockQuantity: product.stockQuantity + quantityChange);
      return await update(updatedProduct);
    }
    return 0;
  }

  Future<int> delete(int id) async {
    final response = await http.delete(Uri.parse('$baseUrl/$id'));
    if (response.statusCode == 204) {
      return 1;
    } else {
      throw Exception(_extractError(response.body, 'Không thể xóa sản phẩm'));
    }
  }

  Future<String> uploadProductImage(String filePath) async {
    final response = await http.uploadFile(
      Uri.parse(ApiConstants.uploadUrl),
      filePath,
    );
    if (response.statusCode == 200) {
      final data = jsonDecode(response.body);
      final url = data['url']?.toString() ?? '';
      if (url.isEmpty) {
        throw Exception('Máy chủ không trả về đường dẫn ảnh');
      }
      return url;
    } else {
      throw Exception(_extractError(response.body, 'Không thể tải ảnh lên máy chủ'));
    }
  }
}
