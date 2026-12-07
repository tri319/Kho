import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:kho/core/services/secure_token_storage.dart';

void main() {
  setUp(() {
    FlutterSecureStorage.setMockInitialValues({});
  });

  test('SecureTokenStorage saves, reads and deletes JWT token securely', () async {
    expect(await SecureTokenStorage.getToken(), isNull);
    expect(await SecureTokenStorage.getRefreshToken(), isNull);

    await SecureTokenStorage.saveToken('secure-jwt-123');
    await SecureTokenStorage.saveRefreshToken('refresh-token-abc');
    expect(await SecureTokenStorage.getToken(), 'secure-jwt-123');
    expect(await SecureTokenStorage.getRefreshToken(), 'refresh-token-abc');

    await SecureTokenStorage.saveBiometricToken('bio-jwt-456');
    expect(await SecureTokenStorage.getBiometricToken(), 'bio-jwt-456');

    await SecureTokenStorage.deleteToken();
    expect(await SecureTokenStorage.getToken(), isNull);
    expect(await SecureTokenStorage.getRefreshToken(), 'refresh-token-abc');
    expect(await SecureTokenStorage.getBiometricToken(), 'bio-jwt-456');

    await SecureTokenStorage.clearTokens();
    expect(await SecureTokenStorage.getRefreshToken(), isNull);

    await SecureTokenStorage.deleteBiometricToken();
    expect(await SecureTokenStorage.getBiometricToken(), isNull);
  });
}
