import 'package:flutter/services.dart';
import 'package:local_auth/local_auth.dart';

class BiometricAuthResult {
  final bool success;
  final String? errorMessage;

  const BiometricAuthResult({required this.success, this.errorMessage});
}

class BiometricService {
  static final LocalAuthentication _auth = LocalAuthentication();

  static Future<bool> isAvailable() async {
    try {
      final supported = await _auth.isDeviceSupported();
      if (!supported) return false;
      final canCheck = await _auth.canCheckBiometrics;
      final enrolled = await _auth.getAvailableBiometrics();
      return canCheck || enrolled.isNotEmpty;
    } catch (_) {
      return false;
    }
  }

  static Future<BiometricAuthResult> authenticate({
    String reason = 'Xác thực vân tay để tiếp tục vào KhoXR',
  }) async {
    try {
      final ok = await _auth.authenticate(
        localizedReason: reason,
        biometricOnly: false,
        persistAcrossBackgrounding: true,
      );
      return BiometricAuthResult(
        success: ok,
        errorMessage: ok ? null : 'Xác thực vân tay chưa hoàn tất.',
      );
    } on LocalAuthException catch (e) {
      return BiometricAuthResult(
        success: false,
        errorMessage: e.description ?? 'Không thể xác thực sinh trắc học (${e.code.name}).',
      );
    } on PlatformException catch (e) {
      return BiometricAuthResult(
        success: false,
        errorMessage: e.message ?? 'Lỗi phần cứng sinh trắc học.',
      );
    } catch (e) {
      return BiometricAuthResult(
        success: false,
        errorMessage: 'Lỗi xác thực vân tay: $e',
      );
    }
  }
}
