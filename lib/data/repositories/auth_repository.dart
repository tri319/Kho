import 'dart:convert';
import '../../core/api/api_client.dart' as http;
import '../../core/constants/api_constants.dart';

class UnauthorizedException implements Exception {
  final String message;
  UnauthorizedException([this.message = 'Phiên đăng nhập đã hết hạn.']);
  @override
  String toString() => message;
}

class AuthRepository {
  Future<Map<String, dynamic>> loginWithEmail(String email, String password) async {
    final response = await http.post(
      Uri.parse(ApiConstants.loginUrl),
      headers: {'Content-Type': 'application/json'},
      body: jsonEncode({
        'email': email.trim(),
        'password': password,
      }),
    );

    final data = jsonDecode(response.body) as Map<String, dynamic>;
    if (response.statusCode == 200) {
      return data;
    }
    throw Exception(data['message'] ?? 'Đăng nhập không thành công.');
  }

  Future<Map<String, dynamic>> register(String name, String email, String password) async {
    final response = await http.post(
      Uri.parse(ApiConstants.registerUrl),
      headers: {'Content-Type': 'application/json'},
      body: jsonEncode({
        'name': name.trim(),
        'email': email.trim(),
        'password': password,
      }),
    );

    final data = jsonDecode(response.body) as Map<String, dynamic>;
    if (response.statusCode == 200) {
      return data;
    }
    throw Exception(data['message'] ?? 'Đăng ký không thành công.');
  }

  Future<Map<String, dynamic>> googleLogin(String idToken) async {
    final response = await http.post(
      Uri.parse(ApiConstants.googleLoginUrl),
      headers: {'Content-Type': 'application/json'},
      body: jsonEncode({'idToken': idToken}),
    );

    final data = jsonDecode(response.body) as Map<String, dynamic>;
    if (response.statusCode == 200) {
      return data;
    }
    throw Exception(data['message'] ?? 'Lỗi xác thực từ Server.');
  }

  Future<Map<String, dynamic>?> getCurrentUser(String token) async {
    final response = await http.get(
      Uri.parse(ApiConstants.currentUserUrl),
      headers: {
        'Content-Type': 'application/json',
        'Authorization': 'Bearer $token',
      },
    );

    if (response.statusCode == 401) {
      throw UnauthorizedException();
    }
    if (response.statusCode == 200) {
      final data = jsonDecode(response.body) as Map<String, dynamic>;
      return data['user'] as Map<String, dynamic>?;
    }
    return null;
  }

  Future<String> uploadAvatar(String filePath) async {
    final response = await http.uploadFile(
      Uri.parse('${ApiConstants.uploadUrl}?folder=avatars'),
      filePath,
    );
    final data = jsonDecode(response.body) as Map<String, dynamic>;
    if (response.statusCode == 200 && data['url'] != null) {
      return data['url'].toString();
    }
    throw Exception(data['message'] ?? 'Không thể tải ảnh đại diện lên máy chủ.');
  }

  Future<Map<String, dynamic>> updateProfile({
    required String name,
    String? pictureUrl,
  }) async {
    final response = await http.put(
      Uri.parse(ApiConstants.profileUrl),
      body: jsonEncode({
        'name': name.trim(),
        'pictureUrl': ?pictureUrl,
      }),
      timeout: const Duration(seconds: 10),
    );
    final data = jsonDecode(response.body) as Map<String, dynamic>;
    if (response.statusCode == 200) {
      return data;
    }
    throw Exception(data['message'] ?? 'Cập nhật thông tin thất bại.');
  }

  Future<Map<String, dynamic>> changePassword({
    String? currentPassword,
    required String newPassword,
  }) async {
    final response = await http.put(
      Uri.parse(ApiConstants.changePasswordUrl),
      body: jsonEncode({
        'currentPassword': ?currentPassword,
        'newPassword': newPassword,
      }),
      timeout: const Duration(seconds: 10),
    );
    final data = jsonDecode(response.body) as Map<String, dynamic>;
    if (response.statusCode == 200) {
      return data;
    }
    throw Exception(data['message'] ?? 'Đổi mật khẩu thất bại.');
  }

  Future<void> logout({String? refreshToken}) async {
    try {
      await http.post(
        Uri.parse(ApiConstants.logoutUrl),
        headers: {'Content-Type': 'application/json'},
        body: jsonEncode({
          if (refreshToken != null && refreshToken.isNotEmpty)
            'refreshToken': refreshToken,
        }),
        timeout: const Duration(seconds: 3),
      );
    } catch (_) {
      // Best-effort revocation on logout
    }
  }
}
