import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:intl/intl.dart';
import '../../../core/providers/repository_providers.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../../../data/models/product_model.dart';
import '../../../data/repositories/chat_repository.dart';

class ProductAiAdvisorBottomSheet extends ConsumerStatefulWidget {
  final List<ProductModel> filteredProducts;
  final String filterSummary;

  const ProductAiAdvisorBottomSheet({
    super.key,
    required this.filteredProducts,
    required this.filterSummary,
  });

  @override
  ConsumerState<ProductAiAdvisorBottomSheet> createState() =>
      _ProductAiAdvisorBottomSheetState();
}

class _ProductAiAdvisorBottomSheetState
    extends ConsumerState<ProductAiAdvisorBottomSheet> {
  final TextEditingController _customPromptController = TextEditingController();
  ChatRepository get _chatRepository => ref.read(chatRepositoryProvider);

  String _selectedTask = 'business_clearance';
  bool _isLoading = false;
  String? _adviceText;
  String? _noticeText;
  String? _modelUsed;
  String? _errorMessage;

  static const List<Map<String, String>> _tasks = [
    {'id': 'business_clearance', 'label': '📈 Chiến lược & Xả tồn'},
    {'id': 'combo_bundling', 'label': '🎁 Ghép Combo bán kèm'},
    {'id': 'marketing_campaign', 'label': '📣 Viết bài Quảng cáo'},
    {'id': 'inventory_capital', 'label': '💰 Tối ưu nhập & Vốn'},
    {'id': 'warehouse_tasks', 'label': '✅ Việc cần làm tại kho'},
    {'id': 'custom_task', 'label': '✍️ Yêu cầu tùy chỉnh'},
  ];

  @override
  void dispose() {
    _customPromptController.dispose();
    super.dispose();
  }

  Future<void> _runAdvisor() async {
    final ids = widget.filteredProducts
        .map((p) => p.id)
        .whereType<int>()
        .toList();
    if (ids.isEmpty) {
      setState(() {
        _errorMessage = 'Không có sản phẩm hợp lệ để phân tích.';
      });
      return;
    }

    setState(() {
      _isLoading = true;
      _errorMessage = null;
    });

    try {
      final res = await _chatRepository.adviseProducts(
        productIds: ids,
        taskType: _selectedTask,
        filterContextSummary: widget.filterSummary,
        customPrompt: _customPromptController.text,
      );
      if (!mounted) return;
      setState(() {
        _adviceText = res['advice'] as String? ?? '';
        _noticeText = res['notice'] as String?;
        _modelUsed = res['modelUsed'] as String?;
      });
    } catch (e) {
      if (!mounted) return;
      setState(() {
        _errorMessage = e.toString().replaceFirst('Exception: ', '');
      });
    } finally {
      if (mounted) {
        setState(() {
          _isLoading = false;
        });
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    final currencyFormat = NumberFormat('#,###', 'vi_VN');
    final totalCost = widget.filteredProducts.fold<double>(
      0,
      (sum, p) => sum + (p.costPrice * p.stockQuantity),
    );

    return Container(
      constraints: BoxConstraints(
        maxHeight: MediaQuery.of(context).size.height * 0.88,
      ),
      decoration: const BoxDecoration(
        color: AppTheme.warmSurface,
        borderRadius: BorderRadius.vertical(top: Radius.circular(28)),
      ),
      child: SafeArea(
        top: false,
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            const SizedBox(height: 10),
            Container(
              width: 44,
              height: 4,
              decoration: BoxDecoration(
                color: Colors.black26,
                borderRadius: BorderRadius.circular(99),
              ),
            ),
            Padding(
              padding: const EdgeInsets.fromLTRB(18, 12, 12, 8),
              child: Row(
                children: [
                  Container(
                    width: 34,
                    height: 34,
                    decoration: const BoxDecoration(
                      color: AppTheme.obsidian,
                      shape: BoxShape.circle,
                    ),
                    child: const Icon(
                      Icons.auto_awesome_rounded,
                      color: AppTheme.solarGold,
                      size: 18,
                    ),
                  ),
                  const SizedBox(width: 10),
                  const Expanded(
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(
                          'Cố vấn Chiến lược AI',
                          style: TextStyle(
                            fontSize: 16,
                            fontWeight: FontWeight.w800,
                            color: AppTheme.obsidian,
                          ),
                        ),
                        Text(
                          'Phân tích tập sản phẩm đang lọc từ SQL Server',
                          style: TextStyle(
                            fontSize: 11.5,
                            color: AppTheme.textSecondary,
                          ),
                        ),
                      ],
                    ),
                  ),
                  IconButton(
                    icon: const Icon(Icons.close_rounded),
                    onPressed: () => Navigator.pop(context),
                  ),
                ],
              ),
            ),
            Flexible(
              child: SingleChildScrollView(
                padding: const EdgeInsets.fromLTRB(16, 4, 16, 20),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    GlassCard(
                      padding: const EdgeInsets.all(12),
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Row(
                            mainAxisAlignment: MainAxisAlignment.spaceBetween,
                            children: [
                              Text(
                                'Đang phân tích: ${widget.filteredProducts.length} SP',
                                style: const TextStyle(
                                  fontWeight: FontWeight.w700,
                                  fontSize: 13,
                                  color: AppTheme.obsidian,
                                ),
                              ),
                              Text(
                                'Vốn tồn: ${currencyFormat.format(totalCost)} đ',
                                style: const TextStyle(
                                  fontWeight: FontWeight.w800,
                                  fontSize: 13,
                                  color: AppTheme.solarGoldDeep,
                                ),
                              ),
                            ],
                          ),
                          const SizedBox(height: 4),
                          Text(
                            'Bộ lọc: ${widget.filterSummary}',
                            style: const TextStyle(
                              fontSize: 12,
                              color: AppTheme.textSecondary,
                            ),
                          ),
                        ],
                      ),
                    ),
                    const SizedBox(height: 12),
                    const Text(
                      'Chọn chế độ tác vụ AI',
                      style: TextStyle(
                        fontSize: 12.5,
                        fontWeight: FontWeight.w700,
                        color: AppTheme.obsidian,
                      ),
                    ),
                    const SizedBox(height: 8),
                    Wrap(
                      spacing: 8,
                      runSpacing: 8,
                      children: _tasks.map((task) {
                        final isSelected = _selectedTask == task['id'];
                        return ChoiceChip(
                          label: Text(task['label']!),
                          selected: isSelected,
                          onSelected: (_) {
                            setState(() => _selectedTask = task['id']!);
                          },
                          selectedColor: AppTheme.obsidian,
                          backgroundColor: Colors.white.withValues(alpha: 0.85),
                          labelStyle: TextStyle(
                            fontSize: 12,
                            fontWeight: FontWeight.w600,
                            color: isSelected
                                ? AppTheme.solarGold
                                : AppTheme.obsidian,
                          ),
                        );
                      }).toList(),
                    ),
                    const SizedBox(height: 12),
                    TextField(
                      controller: _customPromptController,
                      maxLines: 2,
                      decoration: InputDecoration(
                        labelText: 'Yêu cầu riêng (tùy chọn)',
                        hintText:
                            'VD: Ưu tiên giữ biên lợi nhuận tối thiểu 10%...',
                        filled: true,
                        fillColor: Colors.white.withValues(alpha: 0.85),
                        border: OutlineInputBorder(
                          borderRadius: BorderRadius.circular(14),
                        ),
                      ),
                    ),
                    const SizedBox(height: 12),
                    SizedBox(
                      width: double.infinity,
                      child: ElevatedButton.icon(
                        style: ElevatedButton.styleFrom(
                          backgroundColor: AppTheme.obsidian,
                          foregroundColor: AppTheme.solarGold,
                          padding: const EdgeInsets.symmetric(vertical: 13),
                          shape: RoundedRectangleBorder(
                            borderRadius: BorderRadius.circular(999),
                          ),
                        ),
                        onPressed: _isLoading ? null : _runAdvisor,
                        icon: _isLoading
                            ? const SizedBox(
                                width: 18,
                                height: 18,
                                child: CircularProgressIndicator(
                                  strokeWidth: 2,
                                  color: AppTheme.solarGold,
                                ),
                              )
                            : const Icon(Icons.auto_awesome_rounded),
                        label: Text(
                          _isLoading ? 'Đang phân tích...' : 'Phân tích với AI',
                          style: const TextStyle(fontWeight: FontWeight.w700),
                        ),
                      ),
                    ),
                    if (_errorMessage != null) ...[
                      const SizedBox(height: 12),
                      Container(
                        width: double.infinity,
                        padding: const EdgeInsets.all(12),
                        decoration: BoxDecoration(
                          color: AppTheme.error.withValues(alpha: 0.12),
                          borderRadius: BorderRadius.circular(12),
                        ),
                        child: Text(
                          _errorMessage!,
                          style: const TextStyle(
                            color: AppTheme.error,
                            fontSize: 12.5,
                            fontWeight: FontWeight.w600,
                          ),
                        ),
                      ),
                    ],
                    if (_adviceText != null) ...[
                      const SizedBox(height: 14),
                      if (_noticeText != null) ...[
                        Container(
                          width: double.infinity,
                          padding: const EdgeInsets.all(10),
                          margin: const EdgeInsets.only(bottom: 8),
                          decoration: BoxDecoration(
                            color: AppTheme.solarGold.withValues(alpha: 0.2),
                            borderRadius: BorderRadius.circular(10),
                          ),
                          child: Text(
                            _noticeText!,
                            style: const TextStyle(
                              fontSize: 12,
                              fontWeight: FontWeight.w600,
                              color: AppTheme.obsidian,
                            ),
                          ),
                        ),
                      ],
                      GlassCard(
                        padding: const EdgeInsets.all(14),
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Row(
                              mainAxisAlignment: MainAxisAlignment.spaceBetween,
                              children: [
                                Text(
                                  'Model: ${_modelUsed ?? 'AI'}',
                                  style: const TextStyle(
                                    fontSize: 11.5,
                                    fontWeight: FontWeight.w700,
                                    color: AppTheme.textSecondary,
                                  ),
                                ),
                                TextButton.icon(
                                  onPressed: () {
                                    Clipboard.setData(
                                      ClipboardData(text: _adviceText!),
                                    );
                                    ScaffoldMessenger.of(context).showSnackBar(
                                      const SnackBar(
                                        content: Text('Đã sao chép kế hoạch!'),
                                      ),
                                    );
                                  },
                                  icon: const Icon(Icons.copy_rounded, size: 16),
                                  label: const Text('Sao chép'),
                                ),
                              ],
                            ),
                            const Divider(height: 12),
                            SelectableText(
                              _adviceText!,
                              style: const TextStyle(
                                fontSize: 13,
                                height: 1.5,
                                color: AppTheme.obsidian,
                              ),
                            ),
                          ],
                        ),
                      ),
                    ],
                  ],
                ),
              ),
            ),
          ],
        ),
      ),
    );
  }
}
