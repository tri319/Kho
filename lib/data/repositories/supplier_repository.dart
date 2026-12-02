import 'dart:convert';
import '../../core/api/api_client.dart' as http;
import '../../core/constants/api_constants.dart';
import '../models/paged_result_model.dart';
import '../models/supplier_model.dart';

class SupplierRepository {
  static const String baseUrl = '${ApiConstants.baseUrl}/Suppliers';

  Future<int> insert(SupplierModel supplier) async {
    final response = await http.post(
      Uri.parse(baseUrl),
      headers: {'Content-Type': 'application/json'},
      body: jsonEncode(supplier.toMap()),
    );
    if (response.statusCode == 201) {
      final data = jsonDecode(response.body);
      return data['id'] as int;
    } else {
      throw Exception('Failed to insert supplier');
    }
  }

  Future<List<SupplierModel>> getAllSuppliers() async {
    final response = await http.get(Uri.parse(baseUrl));
    if (response.statusCode == 200) {
      Iterable l = jsonDecode(response.body);
      return List<SupplierModel>.from(l.map((model) => SupplierModel.fromMap(model)));
    } else {
      throw Exception('Failed to load suppliers');
    }
  }

  Future<PagedResult<SupplierModel>> getSuppliersPaged({
    int page = 1,
    int pageSize = 20,
    String? search,
    String? sortBy,
  }) async {
    final queryParams = <String, String>{
      'page': page.toString(),
      'pageSize': pageSize.toString(),
      if (search != null && search.trim().isNotEmpty) 'search': search.trim(),
      if (sortBy != null && sortBy.isNotEmpty) 'sortBy': sortBy,
    };

    final uri = Uri.parse(ApiConstants.suppliersPagedUrl).replace(queryParameters: queryParams);
    final response = await http.get(uri);
    if (response.statusCode == 200) {
      final data = jsonDecode(response.body) as Map<String, dynamic>;
      return PagedResult.fromMap(data, SupplierModel.fromMap);
    }
    throw Exception('Không thể tải danh sách nhà cung cấp phân trang (${response.statusCode})');
  }

  Future<int> update(SupplierModel supplier) async {
    final response = await http.put(
      Uri.parse('$baseUrl/${supplier.id}'),
      headers: {'Content-Type': 'application/json'},
      body: jsonEncode(supplier.toMap()),
    );
    if (response.statusCode == 204) {
      return 1;
    } else {
      throw Exception('Failed to update supplier');
    }
  }

  Future<int> delete(int id) async {
    final response = await http.delete(Uri.parse('$baseUrl/$id'));
    if (response.statusCode == 204) {
      return 1;
    } else {
      throw Exception('Failed to delete supplier');
    }
  }
}
