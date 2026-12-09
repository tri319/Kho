import 'dart:convert';
import '../../core/api/api_client.dart' as http;
import '../../core/constants/api_constants.dart';
import '../models/facebook_post_model.dart';

class FacebookRepository {
  String _extractErrorMessage(String body, String fallback) {
    try {
      final decoded = jsonDecode(body);
      if (decoded is Map<String, dynamic> && decoded['message'] != null) {
        return decoded['message'].toString();
      }
    } catch (_) {
      // Ignore invalid JSON body
    }
    return fallback;
  }

  Future<FacebookPageConfigModel> getConfig() async {
    final uri = Uri.parse(ApiConstants.facebookConfigUrl);
    final response = await http.get(uri, timeout: const Duration(seconds: 8));
    if (response.statusCode == 200) {
      final Map<String, dynamic> data = jsonDecode(response.body);
      return FacebookPageConfigModel.fromMap(data);
    }
    throw Exception(
      _extractErrorMessage(
        response.body,
        'Không thể tải cấu hình Fanpage Facebook (${response.statusCode}).',
      ),
    );
  }

  Future<FacebookPageConfigModel> updateConfig(
    Map<String, dynamic> payload,
  ) async {
    final uri = Uri.parse(ApiConstants.facebookConfigUrl);
    final response = await http.put(
      uri,
      body: jsonEncode(payload),
      timeout: const Duration(seconds: 10),
    );
    if (response.statusCode == 200) {
      final Map<String, dynamic> data = jsonDecode(response.body);
      return FacebookPageConfigModel.fromMap(data);
    }
    throw Exception(
      _extractErrorMessage(
        response.body,
        'Không thể lưu cấu hình Fanpage Facebook (${response.statusCode}).',
      ),
    );
  }

  Future<VerifyFacebookConnectionResultModel> verifyConnection({
    String? graphApiVersion,
    String? pageId,
    String? pageAccessToken,
  }) async {
    final uri = Uri.parse(ApiConstants.facebookVerifyConnectionUrl);
    final body = <String, dynamic>{};
    if (graphApiVersion != null && graphApiVersion.trim().isNotEmpty) {
      body['graphApiVersion'] = graphApiVersion.trim();
    }
    if (pageId != null && pageId.trim().isNotEmpty) {
      body['pageId'] = pageId.trim();
    }
    if (pageAccessToken != null && pageAccessToken.trim().isNotEmpty) {
      body['pageAccessToken'] = pageAccessToken.trim();
    }

    final response = await http.post(
      uri,
      body: jsonEncode(body),
      timeout: const Duration(seconds: 15),
    );
    if (response.statusCode == 200) {
      final Map<String, dynamic> data = jsonDecode(response.body);
      return VerifyFacebookConnectionResultModel.fromMap(data);
    }
    throw Exception(
      _extractErrorMessage(
        response.body,
        'Kiểm tra kết nối Fanpage thất bại (${response.statusCode}).',
      ),
    );
  }

  Future<FacebookPostDraftModel> generateDraft({
    required int productId,
    String? campaignGoal,
  }) async {
    final uri = Uri.parse(ApiConstants.facebookGenerateDraftUrl);
    final body = <String, dynamic>{
      'productId': productId,
      if (campaignGoal != null && campaignGoal.trim().isNotEmpty)
        'campaignGoal': campaignGoal.trim(),
    };

    final response = await http.post(
      uri,
      body: jsonEncode(body),
      timeout: const Duration(seconds: 25),
    );
    if (response.statusCode == 200) {
      final Map<String, dynamic> data = jsonDecode(response.body);
      return FacebookPostDraftModel.fromMap(data);
    }
    throw Exception(
      _extractErrorMessage(
        response.body,
        'Không thể tạo bản nháp bài viết AI (${response.statusCode}).',
      ),
    );
  }

  Future<PublishFacebookPostResultModel> publishPost({
    required int productId,
    String? customCaption,
    bool attachPhoto = true,
    String? campaignGoal,
  }) async {
    final uri = Uri.parse(ApiConstants.facebookPublishUrl);
    final body = <String, dynamic>{
      'productId': productId,
      'attachPhoto': attachPhoto,
      if (customCaption != null && customCaption.trim().isNotEmpty)
        'customCaption': customCaption.trim(),
      if (campaignGoal != null && campaignGoal.trim().isNotEmpty)
        'campaignGoal': campaignGoal.trim(),
    };

    final response = await http.post(
      uri,
      body: jsonEncode(body),
      timeout: const Duration(seconds: 35),
    );
    if (response.statusCode == 200) {
      final Map<String, dynamic> data = jsonDecode(response.body);
      return PublishFacebookPostResultModel.fromMap(data);
    }
    throw Exception(
      _extractErrorMessage(
        response.body,
        'Đăng bài lên Fanpage thất bại (${response.statusCode}).',
      ),
    );
  }

  Future<List<FacebookPostLogModel>> getLogs({int limit = 10}) async {
    final uri = Uri.parse(ApiConstants.facebookLogsUrl).replace(
      queryParameters: {'limit': '$limit'},
    );
    final response = await http.get(uri, timeout: const Duration(seconds: 8));
    if (response.statusCode == 200) {
      final List<dynamic> list = jsonDecode(response.body);
      return list
          .map((e) => FacebookPostLogModel.fromMap(e as Map<String, dynamic>))
          .toList();
    }
    throw Exception(
      _extractErrorMessage(
        response.body,
        'Không thể tải lịch sử đăng bài Fanpage (${response.statusCode}).',
      ),
    );
  }
}
