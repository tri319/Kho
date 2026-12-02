import 'dart:convert';
import '../../core/api/api_client.dart' as http;
import '../../core/constants/api_constants.dart';

class ChatRepository {
  Future<Map<String, dynamic>?> getConfig() async {
    final resp = await http.get(
      Uri.parse(ApiConstants.chatConfigUrl),
      timeout: const Duration(seconds: 12),
    );
    if (resp.statusCode == 200) {
      return jsonDecode(resp.body) as Map<String, dynamic>;
    }
    return null;
  }

  Future<Map<String, dynamic>> updateConfig({
    required bool isEnabled,
    String? apiKey,
    required String modelName,
    String? systemPrompt,
  }) async {
    final resp = await http.put(
      Uri.parse(ApiConstants.chatConfigUrl),
      body: jsonEncode({
        'isEnabled': isEnabled,
        'apiKey': (apiKey != null && apiKey.trim().isNotEmpty) ? apiKey.trim() : null,
        'modelName': modelName,
        'systemPrompt': systemPrompt?.trim(),
      }),
      timeout: const Duration(seconds: 15),
    );
    final data = jsonDecode(resp.body) as Map<String, dynamic>;
    if (resp.statusCode == 200) {
      return data;
    }
    throw Exception(data['message'] ?? 'Không thể lưu cấu hình AI.');
  }

  Future<Map<String, dynamic>> testConnection({
    String? apiKey,
    required String modelName,
    bool pingGenerate = true,
  }) async {
    final resp = await http.post(
      Uri.parse(ApiConstants.chatTestConnectionUrl),
      body: jsonEncode({
        'apiKey': (apiKey != null && apiKey.trim().isNotEmpty) ? apiKey.trim() : null,
        'modelName': modelName,
        'pingGenerate': pingGenerate,
      }),
      timeout: const Duration(seconds: 20),
    );
    final data = jsonDecode(resp.body) as Map<String, dynamic>;
    if (resp.statusCode == 200) {
      return data;
    }
    throw Exception(data['message'] ?? 'Kiểm tra kết nối thất bại.');
  }

  Future<Map<String, dynamic>> ask({
    required String message,
    required List<Map<String, String>> history,
  }) async {
    final resp = await http.post(
      Uri.parse(ApiConstants.chatAskUrl),
      body: jsonEncode({
        'message': message,
        'history': history.length > 6 ? history.sublist(history.length - 6) : history,
      }),
      timeout: const Duration(seconds: 22),
    );
    final data = jsonDecode(resp.body) as Map<String, dynamic>;
    if (resp.statusCode == 200) {
      return data;
    }
    throw Exception(data['message'] ?? 'HTTP ${resp.statusCode}');
  }

  Future<Map<String, dynamic>> adviseProducts({
    required List<int> productIds,
    required String taskType,
    String? filterContextSummary,
    String? customPrompt,
  }) async {
    final resp = await http.post(
      Uri.parse(ApiConstants.chatProductAdvisorUrl),
      body: jsonEncode({
        'productIds': productIds,
        'taskType': taskType,
        'filterContextSummary': filterContextSummary,
        'customPrompt': customPrompt?.trim().isEmpty == true ? null : customPrompt?.trim(),
      }),
      timeout: const Duration(seconds: 30),
    );
    final data = jsonDecode(resp.body) as Map<String, dynamic>;
    if (resp.statusCode == 200) {
      return data;
    }
    throw Exception(data['message'] ?? 'HTTP ${resp.statusCode}');
  }
}
