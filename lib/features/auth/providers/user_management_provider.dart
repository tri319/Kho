import 'dart:convert';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import '../../../core/api/api_client.dart' as http;
import '../../../core/constants/api_constants.dart';
import '../../../data/models/user_model.dart';

class UserManagementNotifier extends AsyncNotifier<List<UserModel>> {
  @override
  Future<List<UserModel>> build() async {
    return _fetchUsers();
  }

  Future<List<UserModel>> _fetchUsers() async {
    final response = await http.get(Uri.parse(ApiConstants.usersUrl));
    if (response.statusCode == 200) {
      final List<dynamic> data = jsonDecode(response.body);
      return data.map((json) => UserModel.fromMap(json)).toList();
    } else {
      throw Exception('Không thể tải danh sách người dùng: ${response.body}');
    }
  }

  Future<bool> updateUserRole(int userId, String newRole) async {
    try {
      final response = await http.put(
        Uri.parse('${ApiConstants.usersUrl}/$userId/role'),
        headers: {'Content-Type': 'application/json'},
        body: jsonEncode({'role': newRole}),
      );

      if (response.statusCode == 200) {
        state = AsyncData(await _fetchUsers());
        return true;
      }
      return false;
    } catch (_) {
      return false;
    }
  }

  Future<bool> deleteUser(int userId) async {
    try {
      final response = await http.delete(Uri.parse('${ApiConstants.usersUrl}/$userId'));
      if (response.statusCode == 200) {
        state = AsyncData(await _fetchUsers());
        return true;
      }
      return false;
    } catch (_) {
      return false;
    }
  }

  Future<void> refresh() async {
    state = const AsyncLoading();
    state = AsyncData(await _fetchUsers());
  }
}

final userManagementProvider = AsyncNotifierProvider<UserManagementNotifier, List<UserModel>>(() {
  return UserManagementNotifier();
});
