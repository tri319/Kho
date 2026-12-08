import 'dart:convert';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:google_sign_in/google_sign_in.dart';
import 'package:shared_preferences/shared_preferences.dart';
import '../../../core/constants/api_constants.dart';
import '../../../core/providers/repository_providers.dart';
import '../../../core/services/biometric_service.dart';
import '../../../core/services/secure_token_storage.dart';
import '../../../data/repositories/auth_repository.dart';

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
  bool get isManager => (user?['role'] ?? '').toString().toLowerCase() == 'manager';
  bool get canManageEmailReports => isAdmin || isManager;
  bool get isEmployee => !isAdmin;
  bool get hasPassword => user?['hasPassword'] != false;
}

class AuthNotifier extends Notifier<AuthState> {
  static const String _userKey = 'user_data';
  static const String _biometricEnabledKey = 'biometric_enabled';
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
    await SecureTokenStorage.saveBiometricToken(token);
    await prefs.setString(_biometricSavedUserKey, jsonEncode(user));
  }

  Future<void> _checkLoginStatus() async {
    try {
      final prefs = await SharedPreferences.getInstance();
      final token = await SecureTokenStorage.getToken();
      final userStr = prefs.getString(_userKey);
      final bioSupported = await BiometricService.isAvailable();
      final bioEnabled = prefs.getBool(_biometricEnabledKey) ?? false;
      final savedBioToken = await SecureTokenStorage.getBiometricToken();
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
      final updatedUser = await ref.read(authRepositoryProvider).getCurrentUser(token);
      if (updatedUser != null) {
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
    } on UnauthorizedException {
      await logout(forgetBiometric: true);
    } catch (_) {
      // Bỏ qua lỗi mạng khi verify nền
    }
  }

  Future<bool> loginWithEmail(String email, String password) async {
    state = state.copyWith(isLoading: true, clearError: true);
    try {
      final data = await ref.read(authRepositoryProvider).loginWithEmail(email, password);
      final token = data['token'] as String;
      final user = data['user'] as Map<String, dynamic>;

      final prefs = await SharedPreferences.getInstance();
      await SecureTokenStorage.saveToken(token);
      final refreshToken = data['refreshToken'] as String?;
      if (refreshToken != null && refreshToken.isNotEmpty) {
        await SecureTokenStorage.saveRefreshToken(refreshToken);
      }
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
    } catch (e) {
      final msg = e.toString().replaceFirst('Exception: ', '');
      state = state.copyWith(
        isLoading: false,
        error: msg.isNotEmpty
            ? msg
            : 'Không thể kết nối đến máy chủ. Vui lòng kiểm tra lại kết nối mạng.',
      );
      return false;
    }
  }

  Future<bool> register(String name, String email, String password) async {
    state = state.copyWith(isLoading: true, clearError: true);
    try {
      final data = await ref.read(authRepositoryProvider).register(name, email, password);
      final token = data['token'] as String;
      final user = data['user'] as Map<String, dynamic>;

      final prefs = await SharedPreferences.getInstance();
      await SecureTokenStorage.saveToken(token);
      final refreshToken = data['refreshToken'] as String?;
      if (refreshToken != null && refreshToken.isNotEmpty) {
        await SecureTokenStorage.saveRefreshToken(refreshToken);
      }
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
    } catch (e) {
      state = state.copyWith(
        isLoading: false,
        error: e.toString().replaceFirst('Exception: ', ''),
      );
      return false;
    }
  }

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

      final data = await ref.read(authRepositoryProvider).googleLogin(idToken);
      final token = data['token'] as String;
      final user = data['user'] as Map<String, dynamic>;

      final prefs = await SharedPreferences.getInstance();
      await SecureTokenStorage.saveToken(token);
      final refreshToken = data['refreshToken'] as String?;
      if (refreshToken != null && refreshToken.isNotEmpty) {
        await SecureTokenStorage.saveRefreshToken(refreshToken);
      }
      await prefs.setString(_userKey, jsonEncode(user));

      final bioSupported = await BiometricService.isAvailable();
      bool bioEnabled = prefs.getBool(_biometricEnabledKey) ?? false;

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
    } catch (e) {
      await _googleSignIn.signOut();
      state = state.copyWith(
        isLoading: false,
        error: e.toString().replaceFirst('Exception: ', ''),
      );
    }
  }

  Future<BiometricAuthResult> unlockWithBiometrics() async {
    final result = await BiometricService.authenticate(
      reason: 'Xác nhận vân tay để mở khóa tài khoản KhoXR',
    );
    if (!result.success) return result;

    if (state.isAuthenticated && state.isBiometricLocked) {
      state = state.copyWith(isBiometricLocked: false, clearError: true);
      return result;
    }

    final prefs = await SharedPreferences.getInstance();
    final savedToken = await SecureTokenStorage.getBiometricToken();
    final savedUserStr = prefs.getString(_biometricSavedUserKey);

    if (savedToken != null && savedUserStr != null) {
      final userMap = jsonDecode(savedUserStr) as Map<String, dynamic>;
      await SecureTokenStorage.saveToken(savedToken);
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
      await SecureTokenStorage.deleteBiometricToken();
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

  Future<String> uploadAvatar(String filePath) {
    return ref.read(authRepositoryProvider).uploadAvatar(filePath);
  }

  Future<void> updateProfile({
    required String name,
    String? pictureUrl,
  }) async {
    final data = await ref.read(authRepositoryProvider).updateProfile(
          name: name,
          pictureUrl: pictureUrl,
        );
    final newToken = (data['token'] ?? state.token) as String?;
    final updatedUser = data['user'] as Map<String, dynamic>;
    final prefs = await SharedPreferences.getInstance();
    if (newToken != null) {
      await SecureTokenStorage.saveToken(newToken);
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
  }

  Future<void> changePassword({
    String? currentPassword,
    required String newPassword,
  }) async {
    final data = await ref.read(authRepositoryProvider).changePassword(
          currentPassword: currentPassword,
          newPassword: newPassword,
        );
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
  }

  Future<void> logout({bool forgetBiometric = false}) async {
    try {
      final refreshToken = await SecureTokenStorage.getRefreshToken();
      await ref.read(authRepositoryProvider).logout(refreshToken: refreshToken);
    } catch (_) {}

    try {
      await _googleSignIn.signOut();
    } catch (_) {}

    final prefs = await SharedPreferences.getInstance();
    await SecureTokenStorage.clearTokens();
    await prefs.remove(_userKey);

    if (forgetBiometric) {
      await prefs.setBool(_biometricEnabledKey, false);
      await SecureTokenStorage.deleteBiometricToken();
      await prefs.remove(_biometricSavedUserKey);
    }

    final bioSupported = await BiometricService.isAvailable();
    final bioEnabled = prefs.getBool(_biometricEnabledKey) ?? false;
    final savedToken = await SecureTokenStorage.getBiometricToken();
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
