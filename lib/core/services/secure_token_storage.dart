import 'package:flutter_secure_storage/flutter_secure_storage.dart';

class SecureTokenStorage {
  static const String _tokenKey = 'jwt_token';
  static const String _biometricTokenKey = 'biometric_saved_token';

  static const FlutterSecureStorage _storage = FlutterSecureStorage(
    aOptions: AndroidOptions(),
  );

  static Future<String?> getToken() => _storage.read(key: _tokenKey);

  static Future<void> saveToken(String token) =>
      _storage.write(key: _tokenKey, value: token);

  static Future<void> deleteToken() => _storage.delete(key: _tokenKey);

  static Future<String?> getBiometricToken() =>
      _storage.read(key: _biometricTokenKey);

  static Future<void> saveBiometricToken(String token) =>
      _storage.write(key: _biometricTokenKey, value: token);

  static Future<void> deleteBiometricToken() =>
      _storage.delete(key: _biometricTokenKey);
}
