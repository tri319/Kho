import 'dart:convert';
import '../../core/api/api_client.dart' as http;
import '../../core/constants/api_constants.dart';
import '../models/paged_result_model.dart';
import '../models/user_model.dart';

class UserRepository {
  Future<List<UserModel>> getUsers() async {
    final response = await http.get(Uri.parse(ApiConstants.usersUrl));
    if (response.statusCode == 200) {
      final List<dynamic> data = jsonDecode(response.body);
      return data.map((json) => UserModel.fromMap(json as Map<String, dynamic>)).toList();
    }
    throw Exception('Không thể tải danh sách người dùng: ${response.body}');
  }

  Future<UserModel> createUser({
    required String name,
    required String email,
    required String password,
    required String role,
  }) async {
    final response = await http.post(
      Uri.parse(ApiConstants.usersUrl),
      headers: {'Content-Type': 'application/json'},
      body: jsonEncode({
        'name': name.trim(),
        'email': email.trim(),
        'password': password,
        'role': role,
      }),
    );
    final data = jsonDecode(response.body) as Map<String, dynamic>;
    if (response.statusCode == 200 && data['user'] != null) {
      return UserModel.fromMap(data['user'] as Map<String, dynamic>);
    }
    throw Exception(data['message'] ?? 'Không thể tạo người dùng mới.');
  }

  Future<bool> updateUserRole(int userId, String newRole) async {
    final response = await http.put(
      Uri.parse('${ApiConstants.usersUrl}/$userId/role'),
      headers: {'Content-Type': 'application/json'},
      body: jsonEncode({'role': newRole}),
    );
    return response.statusCode == 200;
  }

  Future<bool> deleteUser(int userId) async {
    final response = await http.delete(Uri.parse('${ApiConstants.usersUrl}/$userId'));
    return response.statusCode == 200;
  }

  Future<List<Map<String, dynamic>>> getAuditLogs({int limit = 50}) async {
    final response = await http.get(
      Uri.parse('${ApiConstants.baseUrl}/AuditLogs?limit=$limit'),
    );
    if (response.statusCode == 200) {
      final List<dynamic> data = jsonDecode(response.body);
      return data.cast<Map<String, dynamic>>();
    }
    throw Exception('Không thể tải nhật ký kiểm toán.');
  }

  Future<PagedResult<Map<String, dynamic>>> getAuditLogsPaged({
    int page = 1,
    int pageSize = 20,
    String? search,
    String? action,
    int? userId,
    DateTime? fromDate,
    DateTime? toDate,
  }) async {
    final queryParams = <String, String>{
      'page': page.toString(),
      'pageSize': pageSize.toString(),
      if (search != null && search.trim().isNotEmpty) 'search': search.trim(),
      if (action != null && action.isNotEmpty) 'action': action,
      if (userId != null && userId > 0) 'userId': userId.toString(),
      if (fromDate != null) 'fromDate': fromDate.toIso8601String().split('T').first,
      if (toDate != null) 'toDate': toDate.toIso8601String().split('T').first,
    };

    final uri = Uri.parse(ApiConstants.auditLogsPagedUrl).replace(queryParameters: queryParams);
    final response = await http.get(uri);
    if (response.statusCode == 200) {
      final data = jsonDecode(response.body) as Map<String, dynamic>;
      return PagedResult.fromMap(data, (m) => m);
    }
    throw Exception('Không thể tải nhật ký kiểm toán phân trang (${response.statusCode}).');
  }
}
