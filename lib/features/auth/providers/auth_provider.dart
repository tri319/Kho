import 'dart:convert';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:google_sign_in/google_sign_in.dart';
import 'package:shared_preferences/shared_preferences.dart';
import '../../../core/api/api_client.dart' as http;
import '../../../core/constants/api_constants.dart';
import '../../../core/services/biometric_service.dart';

class AuthState {
  final bool isAuthenticated;
  final String? token;
  final Map<String, dynamic>? user;
  final bool isLoading;
  final String? error;
  final bool isBiometricLocked;
  final bool isBiometricEnabled;
  final bool isBiometricSupported;
  final bool hasSavedBiometricAccount;
  final Map<String, dynamic>? savedBiometricUser;

  AuthState({
    this.isAuthenticated = false,
    this.token,
    this.user,
    this.isLoading = false,
    this.error,
    this.isBiometricLocked = false,
    this.isBiometricEnabled = false,
    this.isBiometricSupported = false,
    this.hasSavedBiometricAccount = false,
    this.savedBiometricUser,
  });

  AuthState copyWith({
    bool? isAuthenticated,
    String? token,
    Map<String, dynamic>? user,
    bool? isLoading,
    String? error,
    bool clearError = false,
    bool? isBiometricLocked,
    bool? isBiometricEnabled,
    bool? isBiometricSupported,
    bool? hasSavedBiometricAccount,
    Map<String, dynamic>? savedBiometricUser,
    bool clearSavedBiometricUser = false,
  }) {
    return AuthState(
      isAuthenticated: isAuthenticated ?? this.isAuthenticated,
      token: token ?? this.token,
      user: user ?? this.user,
      isLoading: isLoading ?? this.isLoading,
      error: clearError ? null : (error ?? this.error),
      isBiometricLocked: isBiometricLocked ?? this.isBiometricLocked,
      isBiometricEnabled: isBiometricEnabled ?? this.isBiometricEnabled,
      isBiometricSupported: isBiometricSupported ?? this.isBiometricSupported,
      hasSavedBiometricAccount:
          hasSavedBiometricAccount ?? this.hasSavedBiometricAccount,
      savedBiometricUser: clearSavedBiometricUser
          ? null
          : (savedBiometricUser ?? this.savedBiometricUser),
    );
  }

  bool get isAdmin => (user?['role'] ?? '').toString().toLowerCase() == 'admin';
  bool get isEmployee => !isAdmin;
  bool get hasPassword => user?['hasPassword'] != false;
}

class AuthNotifier extends Notifier<AuthState> {
  static const String _tokenKey = 'jwt_token';
  static const String _userKey = 'user_data';
  static const String _biometricEnabledKey = 'biometric_enabled';
  static const String _biometricSavedTokenKey = 'biometric_saved_token';
  static const String _biometricSavedUserKey = 'biometric_saved_user';

  final GoogleSignIn _googleSignIn = GoogleSignIn(
    serverClientId: ApiConstants.googleServerClientId,
    scopes: ['email', 'profile'],
  );

  @override
  AuthState build() {
    _checkLoginStatus();
    return AuthState(isLoading: true);
  }

  void clearError() {
    state = state.copyWith(clearError: true);
  }

  Future<void> _saveBiometricSnapshot(
    SharedPreferences prefs,
    String token,
    Map<String, dynamic> user,
  ) async {
    await prefs.setString(_biometricSavedTokenKey, token);
    await prefs.setString(_biometricSavedUserKey, jsonEncode(user));
  }

  Future<void> _checkLoginStatus() async {
    try {
      final prefs = await SharedPreferences.getInstance();
      final token = prefs.getString(_tokenKey);
      final userStr = prefs.getString(_userKey);
      final bioSupported = await BiometricService.isAvailable();
      final bioEnabled = prefs.getBool(_biometricEnabledKey) ?? false;
      final savedBioToken = prefs.getString(_biometricSavedTokenKey);
      final savedBioUserStr = prefs.getString(_biometricSavedUserKey);

      Map<String, dynamic>? savedBioUser;
      if (savedBioUserStr != null && savedBioUserStr.isNotEmpty) {
        try {
          savedBioUser = jsonDecode(savedBioUserStr) as Map<String, dynamic>;
        } catch (_) {}
      }

      if (token != null && userStr != null) {
        final userMap = jsonDecode(userStr) as Map<String, dynamic>;
        final shouldLock = bioEnabled && bioSupported;

        if (bioEnabled) {
          await _saveBiometricSnapshot(prefs, token, userMap);
        }

        state = state.copyWith(
          isAuthenticated: true,
          token: token,
          user: userMap,
          isLoading: false,
          clearError: true,
          isBiometricSupported: bioSupported,
          isBiometricEnabled: bioEnabled,
          isBiometricLocked: shouldLock,
          hasSavedBiometricAccount:
              bioEnabled && savedBioToken != null && savedBioUser != null,
          savedBiometricUser: savedBioUser ?? userMap,
        );

        _verifyTokenAsync(token);
      } else {
        state = state.copyWith(
          isLoading: false,
          isAuthenticated: false,
          clearError: true,
          isBiometricSupported: bioSupported,
          isBiometricEnabled: bioEnabled,
          isBiometricLocked: false,
          hasSavedBiometricAccount:
              bioEnabled && bioSupported && savedBioToken != null && savedBioUser != null,
          savedBiometricUser: savedBioUser,
        );
      }
    } catch (_) {
      state = state.copyWith(
        isLoading: false,
        isAuthenticated: false,
        clearError: true,
      );
    }
  }

  Future<void> _verifyTokenAsync(String token) async {
    try {
      final response = await http.get(
        Uri.parse(ApiConstants.currentUserUrl),
        headers: {
          'Content-Type': 'application/json',
          'Authorization': 'Bearer $token',
        },
      );

      if (response.statusCode == 401) {
        await logout(forgetBiometric: true);
      } else if (response.statusCode == 200) {
        final data = jsonDecode(response.body);
        if (data['user'] != null) {
          final updatedUser = data['user'] as Map<String, dynamic>;
          final prefs = await SharedPreferences.getInstance();
          await prefs.setString(_userKey, jsonEncode(updatedUser));
          if (prefs.getBool(_biometricEnabledKey) == true) {
            await _saveBiometricSnapshot(prefs, token, updatedUser);
          }
          state = state.copyWith(
            user: updatedUser,
            savedBiometricUser: updatedUser,
          );
        }
      }
    } catch (_) {
      // Bỏ qua lỗi mạng khi verify nền
    }
  }

  /// Đăng nhập bằng Email & Mật khẩu
  Future<bool> loginWithEmail(String email, String password) async {
    state = state.copyWith(isLoading: true, clearError: true);
    try {
      final response = await http.post(
        Uri.parse(ApiConstants.loginUrl),
        headers: {'Content-Type': 'application/json'},
        body: jsonEncode({
          'email': email.trim(),
          'password': password,
        }),
      );

      final Map<String, dynamic> data = jsonDecode(response.body);

      if (response.statusCode == 200) {
        final token = data['token'] as String;
        final user = data['user'] as Map<String, dynamic>;

        final prefs = await SharedPreferences.getInstance();
        await prefs.setString(_tokenKey, token);
        await prefs.setString(_userKey, jsonEncode(user));

        final bioSupported = await BiometricService.isAvailable();
        final bioEnabled = prefs.getBool(_biometricEnabledKey) ?? false;
        if (bioEnabled) {
          await _saveBiometricSnapshot(prefs, token, user);
        }

        state = state.copyWith(
          isAuthenticated: true,
          token: token,
          user: user,
          isLoading: false,
          clearError: true,
          isBiometricLocked: false,
          isBiometricSupported: bioSupported,
          isBiometricEnabled: bioEnabled,
          hasSavedBiometricAccount: bioEnabled,
          savedBiometricUser: user,
        );
        return true;
      } else {
        final errorMsg = data['message'] ?? 'Đăng nhập không thành công.';
        state = state.copyWith(isLoading: false, error: errorMsg.toString());
        return false;
      }
    } catch (e) {
      state = state.copyWith(
        isLoading: false,
        error: 'Không thể kết nối đến máy chủ. Vui lòng kiểm tra lại kết nối mạng.',
      );
      return false;
    }
  }

  /// Đăng ký tài khoản mới bằng Email & Mật khẩu
  Future<bool> register(String name, String email, String password) async {
    state = state.copyWith(isLoading: true, clearError: true);
    try {
      final response = await http.post(
        Uri.parse(ApiConstants.registerUrl),
        headers: {'Content-Type': 'application/json'},
        body: jsonEncode({
          'name': name.trim(),
          'email': email.trim(),
          'password': password,
        }),
      );

      final Map<String, dynamic> data = jsonDecode(response.body);

      if (response.statusCode == 200) {
        final token = data['token'] as String;
        final user = data['user'] as Map<String, dynamic>;

        final prefs = await SharedPreferences.getInstance();
        await prefs.setString(_tokenKey, token);
        await prefs.setString(_userKey, jsonEncode(user));

        state = state.copyWith(
          isAuthenticated: true,
          token: token,
          user: user,
          isLoading: false,
          clearError: true,
          isBiometricLocked: false,
        );
        return true;
      } else {
        final errorMsg = data['message'] ?? 'Đăng ký không thành công.';
        state = state.copyWith(isLoading: false, error: errorMsg.toString());
        return false;
      }
    } catch (e) {
      state = state.copyWith(
        isLoading: false,
        error: 'Không thể kết nối đến máy chủ. Vui lòng kiểm tra lại kết nối mạng.',
      );
      return false;
    }
  }

  /// Đăng nhập bằng Google (tự động lưu & bật xác thực vân tay lần sau nếu máy hỗ trợ)
  Future<void> loginWithGoogle() async {
    state = state.copyWith(isLoading: true, clearError: true);
    try {
      final GoogleSignInAccount? googleUser = await _googleSignIn.signIn();
      if (googleUser == null) {
        state = state.copyWith(isLoading: false);
        return;
      }

      final googleAuth = await googleUser.authentication;
      final idToken = googleAuth.idToken;

      if (idToken == null) {
        throw Exception('Không thể lấy ID Token từ Google.');
      }

      final response = await http.post(
        Uri.parse(ApiConstants.googleLoginUrl),
        headers: {'Content-Type': 'application/json'},
        body: jsonEncode({'idToken': idToken}),
      );

      final data = jsonDecode(response.body);

      if (response.statusCode == 200) {
        final token = data['token'] as String;
        final user = data['user'] as Map<String, dynamic>;

        final prefs = await SharedPreferences.getInstance();
        await prefs.setString(_tokenKey, token);
        await prefs.setString(_userKey, jsonEncode(user));

        final bioSupported = await BiometricService.isAvailable();
        bool bioEnabled = prefs.getBool(_biometricEnabledKey) ?? false;

        // Khi đăng nhập Google lần đầu trên thiết bị có vân tay -> tự động kích hoạt lưu tài khoản vân tay
        if (!prefs.containsKey(_biometricEnabledKey) && bioSupported) {
          bioEnabled = true;
          await prefs.setBool(_biometricEnabledKey, true);
        }

        if (bioEnabled) {
          await _saveBiometricSnapshot(prefs, token, user);
        }

        state = state.copyWith(
          isAuthenticated: true,
          token: token,
          user: user,
          isLoading: false,
          clearError: true,
          isBiometricLocked: false,
          isBiometricSupported: bioSupported,
          isBiometricEnabled: bioEnabled,
          hasSavedBiometricAccount: bioEnabled,
          savedBiometricUser: user,
        );
      } else {
        final errorMsg = data['message'] ?? 'Lỗi xác thực từ Server.';
        throw Exception(errorMsg.toString());
      }
    } catch (e) {
      await _googleSignIn.signOut();
      state = state.copyWith(
        isLoading: false,
        error: e.toString().replaceFirst('Exception: ', ''),
      );
    }
  }

  /// Mở khóa app (hoặc đăng nhập nhanh từ tài khoản đã lưu) bằng vân tay
  Future<BiometricAuthResult> unlockWithBiometrics() async {
    final result = await BiometricService.authenticate(
      reason: 'Xác nhận vân tay để mở khóa tài khoản KhoXR',
    );
    if (!result.success) return result;

    if (state.isAuthenticated && state.isBiometricLocked) {
      state = state.copyWith(isBiometricLocked: false, clearError: true);
      return result;
    }

    // Nếu đang ở màn hình Login -> khôi phục phiên đã lưu từ sinh trắc học
    final prefs = await SharedPreferences.getInstance();
    final savedToken = prefs.getString(_biometricSavedTokenKey);
    final savedUserStr = prefs.getString(_biometricSavedUserKey);

    if (savedToken != null && savedUserStr != null) {
      final userMap = jsonDecode(savedUserStr) as Map<String, dynamic>;
      await prefs.setString(_tokenKey, savedToken);
      await prefs.setString(_userKey, savedUserStr);
      state = state.copyWith(
        isAuthenticated: true,
        token: savedToken,
        user: userMap,
        isBiometricLocked: false,
        clearError: true,
      );
      _verifyTokenAsync(savedToken);
      return const BiometricAuthResult(success: true);
    }

    return const BiometricAuthResult(
      success: false,
      errorMessage: 'Không tìm thấy tài khoản đã lưu trên thiết bị.',
    );
  }

  /// Bật / Tắt xác thực vân tay cho tài khoản hiện tại
  Future<BiometricAuthResult> setBiometricEnabled(bool enabled) async {
    final prefs = await SharedPreferences.getInstance();

    if (enabled) {
      final supported = await BiometricService.isAvailable();
      if (!supported) {
        return const BiometricAuthResult(
          success: false,
          errorMessage: 'Thiết bị chưa bật hoặc chưa cài đặt vân tay / khóa màn hình.',
        );
      }

      final authRes = await BiometricService.authenticate(
        reason: 'Xác nhận vân tay để bật bảo mật mở khóa ứng dụng',
      );
      if (!authRes.success) return authRes;

      await prefs.setBool(_biometricEnabledKey, true);
      if (state.token != null && state.user != null) {
        await _saveBiometricSnapshot(prefs, state.token!, state.user!);
      }

      state = state.copyWith(
        isBiometricEnabled: true,
        isBiometricSupported: true,
        hasSavedBiometricAccount: true,
        savedBiometricUser: state.user,
      );
      return const BiometricAuthResult(success: true);
    } else {
      await prefs.setBool(_biometricEnabledKey, false);
      await prefs.remove(_biometricSavedTokenKey);
      await prefs.remove(_biometricSavedUserKey);
      state = state.copyWith(
        isBiometricEnabled: false,
        isBiometricLocked: false,
        hasSavedBiometricAccount: false,
        clearSavedBiometricUser: true,
      );
      return const BiometricAuthResult(success: true);
    }
  }

  void lockAppNow() {
    if (state.isAuthenticated && state.isBiometricEnabled) {
      state = state.copyWith(isBiometricLocked: true);
    }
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

  Future<void> updateProfile({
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
      final newToken = (data['token'] ?? state.token) as String?;
      final updatedUser = data['user'] as Map<String, dynamic>;
      final prefs = await SharedPreferences.getInstance();
      if (newToken != null) {
        await prefs.setString(_tokenKey, newToken);
      }
      await prefs.setString(_userKey, jsonEncode(updatedUser));
      if (state.isBiometricEnabled && newToken != null) {
        await _saveBiometricSnapshot(prefs, newToken, updatedUser);
      }
      state = state.copyWith(
        token: newToken,
        user: updatedUser,
        savedBiometricUser: updatedUser,
      );
    } else {
      throw Exception(data['message'] ?? 'Cập nhật thông tin thất bại.');
    }
  }

  Future<void> changePassword({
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
      if (data['user'] != null) {
        final updatedUser = data['user'] as Map<String, dynamic>;
        final prefs = await SharedPreferences.getInstance();
        await prefs.setString(_userKey, jsonEncode(updatedUser));
        if (state.isBiometricEnabled && state.token != null) {
          await _saveBiometricSnapshot(prefs, state.token!, updatedUser);
        }
        state = state.copyWith(
          user: updatedUser,
          savedBiometricUser: updatedUser,
        );
      }
    } else {
      throw Exception(data['message'] ?? 'Đổi mật khẩu thất bại.');
    }
  }

  Future<void> logout({bool forgetBiometric = false}) async {
    try {
      await _googleSignIn.signOut();
    } catch (_) {}

    final prefs = await SharedPreferences.getInstance();
    await prefs.remove(_tokenKey);
    await prefs.remove(_userKey);

    if (forgetBiometric) {
      await prefs.setBool(_biometricEnabledKey, false);
      await prefs.remove(_biometricSavedTokenKey);
      await prefs.remove(_biometricSavedUserKey);
    }

    final bioSupported = await BiometricService.isAvailable();
    final bioEnabled = prefs.getBool(_biometricEnabledKey) ?? false;
    final savedToken = prefs.getString(_biometricSavedTokenKey);
    final savedUserStr = prefs.getString(_biometricSavedUserKey);
    Map<String, dynamic>? savedUser;
    if (savedUserStr != null) {
      try {
        savedUser = jsonDecode(savedUserStr) as Map<String, dynamic>;
      } catch (_) {}
    }

    state = AuthState(
      isAuthenticated: false,
      isBiometricLocked: false,
      isBiometricSupported: bioSupported,
      isBiometricEnabled: bioEnabled,
      hasSavedBiometricAccount:
          !forgetBiometric && bioEnabled && bioSupported && savedToken != null && savedUser != null,
      savedBiometricUser: forgetBiometric ? null : savedUser,
    );
  }
}

final authProvider = NotifierProvider<AuthNotifier, AuthState>(() {
  return AuthNotifier();
});
