import 'dart:async';
import 'dart:convert';
import 'dart:io';
import 'dart:math';
import 'package:flutter/foundation.dart';
import 'package:http/http.dart' as standard_http;
import 'package:shared_preferences/shared_preferences.dart';
import '../constants/api_constants.dart';
import '../services/secure_token_storage.dart';

export 'package:http/http.dart' show Response;

const String _prefHostKey = 'preferred_server_host';

// Dùng chung 1 HTTP Client (Keep-Alive) và cache SharedPreferences để giảm độ trễ kết nối trên app
standard_http.Client _sharedHttpClient = standard_http.Client();
SharedPreferences? _cachedPrefs;
Completer<bool>? _refreshCompleter;
final Random _secureRandom = Random.secure();

void setHttpClientForTest(standard_http.Client client) {
  _sharedHttpClient = client;
  _refreshCompleter = null;
}

void resetHttpClientForTest() {
  _sharedHttpClient = standard_http.Client();
  _refreshCompleter = null;
}

/// Tạo mã Idempotency-Key ngẫu nhiên chuẩn UUID v4 cho mỗi thao tác ghi đơn/thu tiền/phiếu kho.
String generateIdempotencyKey() {
  final bytes = List<int>.generate(16, (_) => _secureRandom.nextInt(256));
  bytes[6] = (bytes[6] & 0x0f) | 0x40;
  bytes[8] = (bytes[8] & 0x3f) | 0x80;
  final hex = bytes.map((b) => b.toRadixString(16).padLeft(2, '0')).join();
  return '${hex.substring(0, 8)}-${hex.substring(8, 12)}-${hex.substring(12, 16)}-${hex.substring(16, 20)}-${hex.substring(20, 32)}';
}

Future<SharedPreferences> _getPrefs() async {
  return _cachedPrefs ??= await SharedPreferences.getInstance();
}

class BackendConnectionException implements Exception {
  final String message;
  final String details;
  BackendConnectionException(this.message, {this.details = ''});

  @override
  String toString() => message;
}

Future<Map<String, String>> _getHeaders(Map<String, String>? additionalHeaders) async {
  final token = await SecureTokenStorage.getToken();
  final headers = <String, String>{
    'Content-Type': 'application/json',
    'Accept-Encoding': 'gzip',
  };
  if (token != null && token.isNotEmpty) {
    headers['Authorization'] = 'Bearer $token';
  }
  if (additionalHeaders != null) {
    headers.addAll(additionalHeaders);
  }
  return headers;
}

bool _isAuthBypassPath(String path) {
  final lower = path.toLowerCase();
  return lower.endsWith('/auth/login') ||
      lower.endsWith('/auth/googlelogin') ||
      lower.endsWith('/auth/refresh') ||
      lower.endsWith('/auth/logout') ||
      lower.endsWith('/auth/register');
}

/// Chuyển đổi URL sang host đang hoạt động
Uri _resolveUrl(Uri originalUri) {
  Uri resolved = originalUri;
  if (ApiConstants.activeHost.isNotEmpty) {
    try {
      final active = Uri.parse(ApiConstants.activeHost);
      if (originalUri.host == '127.0.0.1' || originalUri.host == 'localhost') {
        resolved = originalUri.replace(
          scheme: active.scheme,
          host: active.host,
          port: active.hasPort ? active.port : (active.scheme == 'https' ? 443 : (active.scheme == 'http' ? 80 : null)),
        );
      }
    } catch (_) {
      // Bỏ qua nếu activeHost không hợp lệ
    }
  }
  if (kReleaseMode && resolved.scheme == 'http') {
    throw BackendConnectionException('Bản phát hành yêu cầu kết nối HTTPS an toàn.');
  }
  return resolved;
}

/// Thay đổi host dự phòng khi kết nối gặp sự cố (USB <-> Wi-Fi LAN)
Uri _getAlternateUrl(Uri currentUri) {
  final lan = Uri.parse(ApiConstants.defaultLanHost);
  final usb = Uri.parse(ApiConstants.defaultUsbHost);

  if (currentUri.host == '127.0.0.1' || currentUri.host == 'localhost') {
    return currentUri.replace(
      scheme: lan.scheme,
      host: lan.host,
      port: lan.hasPort ? lan.port : (lan.scheme == 'https' ? 443 : (lan.scheme == 'http' ? 80 : null)),
    );
  } else {
    return currentUri.replace(
      scheme: usb.scheme,
      host: usb.host,
      port: usb.hasPort ? usb.port : (usb.scheme == 'https' ? 443 : (usb.scheme == 'http' ? 80 : null)),
    );
  }
}

bool _isNetworkConnectionError(Object e) {
  if (e is TimeoutException) return true;
  if (e is SocketException) return true;
  final msg = e.toString().toLowerCase();
  return msg.contains('connection refused') ||
      msg.contains('socketexception') ||
      msg.contains('failed host lookup') ||
      msg.contains('network is unreachable') ||
      msg.contains('connection timed out') ||
      msg.contains('clientexception') ||
      msg.contains('errno = 111');
}

Future<standard_http.Response> _executeWithFallback(
  Uri originalUrl,
  Future<standard_http.Response> Function(Uri targetUrl) executor, {
  Duration timeout = const Duration(seconds: 3),
  bool allowFallbackOnTimeout = true,
}) async {
  final targetUrl = _resolveUrl(originalUrl);
  try {
    return await executor(targetUrl).timeout(timeout);
  } catch (e) {
    final isLocalLoopback = targetUrl.host == '127.0.0.1' || targetUrl.host == 'localhost';
    final isRemoteHost = targetUrl.scheme == 'https' || !isLocalLoopback;
    final shouldFallback = !isRemoteHost &&
        (e is TimeoutException ? allowFallbackOnTimeout : _isNetworkConnectionError(e));

    if (isRemoteHost && (e is TimeoutException || _isNetworkConnectionError(e))) {
      throw BackendConnectionException(
        'Không thể kết nối đến máy chủ (${targetUrl.host}). Vui lòng kiểm tra kết nối Internet và thử lại.',
        details: e.toString(),
      );
    }

    if (shouldFallback) {
      final alternateUrl = _getAlternateUrl(targetUrl);
      try {
        final fallbackResponse = await executor(alternateUrl).timeout(const Duration(seconds: 3));
        final newActive = '${alternateUrl.scheme}://${alternateUrl.host}:${alternateUrl.port}';
        ApiConstants.activeHost = newActive;
        final prefs = await _getPrefs();
        await prefs.setString(_prefHostKey, newActive);
        return fallbackResponse;
      } catch (_) {
        // Cả 2 đều lỗi -> ném lỗi mô tả rõ ràng, thân thiện với người dùng
      }
      throw BackendConnectionException(
        'Không thể kết nối đến máy chủ (${targetUrl.host}:${targetUrl.port} hoặc ${_getAlternateUrl(targetUrl).host}:${_getAlternateUrl(targetUrl).port}). Vui lòng kiểm tra lại cáp USB hoặc Wi-Fi.',
        details: e.toString(),
      );
    }
    rethrow;
  }
}

/// Khóa single-flight dùng Completer đảm bảo nhiều request 401 đồng thời chỉ gọi /api/Auth/refresh đúng 1 lần.
Future<bool> _tryRefreshTokenSingleFlight() async {
  if (_refreshCompleter != null) {
    return _refreshCompleter!.future;
  }

  // Gán _refreshCompleter đồng bộ trước mọi await để khóa mọi request song song khác.
  final completer = Completer<bool>();
  _refreshCompleter = completer;

  try {
    final refreshToken = await SecureTokenStorage.getRefreshToken();
    if (refreshToken == null || refreshToken.isEmpty) {
      completer.complete(false);
      return false;
    }

    final refreshUri = Uri.parse(ApiConstants.refreshUrl);
    final response = await _executeWithFallback(
      refreshUri,
      (target) => _sharedHttpClient.post(
        target,
        headers: const {
          'Content-Type': 'application/json',
          'Accept-Encoding': 'gzip',
        },
        body: jsonEncode({'refreshToken': refreshToken}),
      ),
      timeout: const Duration(seconds: 6),
      allowFallbackOnTimeout: true,
    );

    if (response.statusCode == 200) {
      final data = jsonDecode(response.body) as Map<String, dynamic>;
      final newAccess = data['token'] as String?;
      final newRefresh = data['refreshToken'] as String?;
      if (newAccess != null && newAccess.isNotEmpty) {
        await SecureTokenStorage.saveToken(newAccess);
        if (newRefresh != null && newRefresh.isNotEmpty) {
          await SecureTokenStorage.saveRefreshToken(newRefresh);
        }
        completer.complete(true);
        return true;
      }
    }

    // Only clear stored session on definitive auth rejection; preserve tokens during transient 429/5xx outages.
    if (response.statusCode == 401 || response.statusCode == 403) {
      await SecureTokenStorage.clearTokens();
    }
    completer.complete(false);
    return false;
  } catch (_) {
    completer.complete(false);
    return false;
  } finally {
    if (identical(_refreshCompleter, completer)) {
      _refreshCompleter = null;
    }
  }
}

Future<standard_http.Response> _withAutoRefresh(
  Uri url,
  Future<standard_http.Response> Function() sender,
) async {
  final firstResponse = await sender();
  if (firstResponse.statusCode != 401 || _isAuthBypassPath(url.path)) {
    return firstResponse;
  }

  final refreshed = await _tryRefreshTokenSingleFlight();
  if (!refreshed) {
    return firstResponse;
  }

  return sender();
}

Future<standard_http.Response> get(
  Uri url, {
  Map<String, String>? headers,
  Duration timeout = const Duration(seconds: 10),
}) async {
  return _withAutoRefresh(url, () async {
    final reqHeaders = await _getHeaders(headers);
    return _executeWithFallback(
      url,
      (target) => _sharedHttpClient.get(target, headers: reqHeaders),
      timeout: timeout,
      allowFallbackOnTimeout: timeout <= const Duration(seconds: 6),
    );
  });
}

Future<standard_http.Response> post(
  Uri url, {
  Map<String, String>? headers,
  Object? body,
  Encoding? encoding,
  Duration timeout = const Duration(seconds: 15),
  bool allowFallbackOnTimeout = false,
}) async {
  return _withAutoRefresh(url, () async {
    final reqHeaders = await _getHeaders(headers);
    final hasIdempotencyKey = reqHeaders.keys.any((k) => k.toLowerCase() == 'idempotency-key');
    return _executeWithFallback(
      url,
      (target) => _sharedHttpClient.post(target, headers: reqHeaders, body: body, encoding: encoding),
      timeout: timeout,
      allowFallbackOnTimeout: allowFallbackOnTimeout || hasIdempotencyKey,
    );
  });
}

Future<standard_http.Response> put(
  Uri url, {
  Map<String, String>? headers,
  Object? body,
  Encoding? encoding,
  Duration timeout = const Duration(seconds: 15),
  bool allowFallbackOnTimeout = false,
}) async {
  return _withAutoRefresh(url, () async {
    final reqHeaders = await _getHeaders(headers);
    final hasIdempotencyKey = reqHeaders.keys.any((k) => k.toLowerCase() == 'idempotency-key');
    return _executeWithFallback(
      url,
      (target) => _sharedHttpClient.put(target, headers: reqHeaders, body: body, encoding: encoding),
      timeout: timeout,
      allowFallbackOnTimeout: allowFallbackOnTimeout || hasIdempotencyKey,
    );
  });
}

Future<standard_http.Response> delete(
  Uri url, {
  Map<String, String>? headers,
  Object? body,
  Encoding? encoding,
  Duration timeout = const Duration(seconds: 12),
}) async {
  return _withAutoRefresh(url, () async {
    final reqHeaders = await _getHeaders(headers);
    return _executeWithFallback(
      url,
      (target) => _sharedHttpClient.delete(target, headers: reqHeaders, body: body, encoding: encoding),
      timeout: timeout,
      allowFallbackOnTimeout: false,
    );
  });
}

Future<standard_http.Response> uploadFile(
  Uri url,
  String filePath, {
  String fieldName = 'file',
  Duration timeout = const Duration(seconds: 25),
}) async {
  return _withAutoRefresh(url, () async {
    final token = await SecureTokenStorage.getToken();

    return _executeWithFallback(
      url,
      (target) async {
        final request = standard_http.MultipartRequest('POST', target);
        if (token != null && token.isNotEmpty) {
          request.headers['Authorization'] = 'Bearer $token';
        }
        request.files.add(await standard_http.MultipartFile.fromPath(fieldName, filePath));
        final streamed = await _sharedHttpClient.send(request);
        return standard_http.Response.fromStream(streamed);
      },
      timeout: timeout,
      allowFallbackOnTimeout: false,
    );
  });
}
