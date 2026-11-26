import 'dart:convert';
import '../../core/api/api_client.dart' as http;
import '../../core/constants/api_constants.dart';
import '../models/category_model.dart';

class CategoryRepository {
  static const String baseUrl = '${ApiConstants.baseUrl}/Categories';

  String _extractError(String body, String fallback) {
    try {
      final data = jsonDecode(body);
      if (data is Map && data['message'] != null) {
        return data['message'].toString();
      }
    } catch (_) {}
    return fallback;
  }

  Future<int> insert(CategoryModel category) async {
    final response = await http.post(
      Uri.parse(baseUrl),
      headers: {'Content-Type': 'application/json'},
      body: jsonEncode(category.toMap()),
    );
    if (response.statusCode == 201) {
      final data = jsonDecode(response.body);
      return data['id'] as int;
    } else {
      throw Exception(_extractError(response.body, 'Không thể thêm danh mục'));
    }
  }

  Future<List<CategoryModel>> getAllCategories() async {
    final response = await http.get(Uri.parse(baseUrl));
    if (response.statusCode == 200) {
      Iterable l = jsonDecode(response.body);
      return List<CategoryModel>.from(l.map((model) => CategoryModel.fromMap(model)));
    } else {
      throw Exception(_extractError(response.body, 'Không thể tải danh mục'));
    }
  }

  Future<int> update(CategoryModel category) async {
    final response = await http.put(
      Uri.parse('$baseUrl/${category.id}'),
      headers: {'Content-Type': 'application/json'},
      body: jsonEncode(category.toMap()),
    );
    if (response.statusCode == 204) {
      return 1;
    } else {
      throw Exception(_extractError(response.body, 'Không thể cập nhật danh mục'));
    }
  }

  Future<int> delete(int id) async {
    final response = await http.delete(Uri.parse('$baseUrl/$id'));
    if (response.statusCode == 204) {
      return 1;
    } else {
      throw Exception(_extractError(response.body, 'Không thể xóa danh mục'));
    }
  }
}
