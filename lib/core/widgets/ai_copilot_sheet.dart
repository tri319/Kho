import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:intl/intl.dart';
import '../../data/models/copilot_model.dart';
import '../../data/repositories/chat_repository.dart';
import '../../features/auth/providers/auth_provider.dart';
import '../../features/chat/widgets/ai_config_dialog.dart';
import '../theme/app_theme.dart';
import 'glass_widgets.dart';

Future<void> showAiCopilotSheet({
  required BuildContext context,
  required String module,
  required String title,
  required List<CopilotChipOption> chips,
  List<int>? entityIds,
  DateTimeRange? initialDateRange,
  String? filterSummary,
  void Function(CopilotQuickAction action)? onQuickAction,
}) {
  return showModalBottomSheet(
    context: context,
    isScrollControlled: true,
    backgroundColor: Colors.transparent,
    builder: (_) => AiCopilotSheet(
      module: module,
      title: title,
      chips: chips,
      entityIds: entityIds,
      initialDateRange: initialDateRange,
      filterSummary: filterSummary,
      onQuickAction: onQuickAction,
    ),
  );
}

class AiCopilotSheet extends ConsumerStatefulWidget {
  final String module;
  final String title;
  final List<CopilotChipOption> chips;
  final List<int>? entityIds;
  final DateTimeRange? initialDateRange;
  final String? filterSummary;
  final void Function(CopilotQuickAction action)? onQuickAction;

  const AiCopilotSheet({
    super.key,
    required this.module,
    required this.title,
    required this.chips,
    this.entityIds,
    this.initialDateRange,
    this.filterSummary,
    this.onQuickAction,
  });

  @override
  ConsumerState<AiCopilotSheet> createState() => _AiCopilotSheetState();
}

class _AiCopilotSheetState extends ConsumerState<AiCopilotSheet> {
  final TextEditingController _promptController = TextEditingController();
  final ChatRepository _chatRepository = ChatRepository();

  late String _selectedTask;
  DateTimeRange? _dateRange;
  bool _isLoading = false;
  CopilotResponseModel? _response;
  String? _errorMessage;

  @override
  void initState() {
    super.initState();
    _selectedTask =
        widget.chips.isNotEmpty ? widget.chips.first.taskType : 'overview';
    _dateRange = widget.initialDateRange;
  }

  @override
  void dispose() {
    _promptController.dispose();
    super.dispose();
  }

  Future<void> _pickDateRange() async {
    final picked = await showDateRangePicker(
      context: context,
      firstDate: DateTime(2020),
      lastDate: DateTime(2035),
      initialDateRange: _dateRange,
    );
    if (picked != null && mounted) {
      setState(() => _dateRange = picked);
    }
  }

  Future<void> _runAnalysis() async {
    setState(() {
      _isLoading = true;
      _errorMessage = null;
    });

    try {
      final res = await _chatRepository.analyzeModuleCopilot(
        module: widget.module,
        taskType: _selectedTask,
        entityIds: widget.entityIds,
        dateFrom: _dateRange?.start,
        dateTo: _dateRange?.end,
        filterSummary: widget.filterSummary,
        customPrompt: _promptController.text,
      );
      if (!mounted) return;
      setState(() => _response = res);
    } catch (e) {
      if (!mounted) return;
      setState(() {
        _errorMessage = e.toString().replaceFirst('Exception: ', '');
      });
    } finally {
      if (mounted) {
        setState(() => _isLoading = false);
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    final isAdmin = ref.watch(authProvider).isAdmin;
    final df = DateFormat('dd/MM/yyyy');

    return Container(
      constraints: BoxConstraints(
        maxHeight: MediaQuery.of(context).size.height * 0.9,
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
              padding: const EdgeInsets.fromLTRB(18, 12, 10, 8),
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
                  Expanded(
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(
                          widget.title,
                          style: const TextStyle(
                            fontSize: 16,
                            fontWeight: FontWeight.w800,
                            color: AppTheme.obsidian,
                          ),
                        ),
                        Text(
                          widget.filterSummary ??
                              'Phân tích dữ liệu trực tiếp từ SQL Server',
                          maxLines: 1,
                          overflow: TextOverflow.ellipsis,
                          style: const TextStyle(
                            fontSize: 11.5,
                            color: AppTheme.textSecondary,
                          ),
                        ),
                      ],
                    ),
                  ),
                  IconButton(
                    tooltip: 'Cấu hình API AI',
                    icon: const Icon(Icons.key_rounded, size: 20),
                    onPressed: () => showAiConfigDialog(
                      context: context,
                      ref: ref,
                      isAdmin: isAdmin,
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
                padding: EdgeInsets.fromLTRB(
                  16,
                  4,
                  16,
                  MediaQuery.of(context).viewInsets.bottom + 20,
                ),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    if (widget.chips.isNotEmpty) ...[
                      Wrap(
                        spacing: 8,
                        runSpacing: 8,
                        children: widget.chips.map((c) {
                          final isSelected = _selectedTask == c.taskType;
                          return ChoiceChip(
                            label: Text(c.label),
                            selected: isSelected,
                            onSelected: (_) {
                              setState(() => _selectedTask = c.taskType);
                            },
                            selectedColor: AppTheme.obsidian,
                            backgroundColor:
                                Colors.white.withValues(alpha: 0.85),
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
                      const SizedBox(height: 10),
                    ],
                    Row(
                      children: [
                        OutlinedButton.icon(
                          style: OutlinedButton.styleFrom(
                            padding: const EdgeInsets.symmetric(
                              horizontal: 12,
                              vertical: 8,
                            ),
                            backgroundColor:
                                Colors.white.withValues(alpha: 0.8),
                            shape: RoundedRectangleBorder(
                              borderRadius: BorderRadius.circular(999),
                            ),
                          ),
                          onPressed: _pickDateRange,
                          icon: const Icon(Icons.date_range_rounded, size: 16),
                          label: Text(
                            _dateRange == null
                                ? 'Chọn khoảng ngày'
                                : '${df.format(_dateRange!.start)} - ${df.format(_dateRange!.end)}',
                            style: const TextStyle(fontSize: 12),
                          ),
                        ),
                        if (_dateRange != null) ...[
                          const SizedBox(width: 6),
                          IconButton(
                            tooltip: 'Xóa khoảng ngày',
                            icon: const Icon(Icons.clear_rounded, size: 18),
                            onPressed: () => setState(() => _dateRange = null),
                          ),
                        ],
                      ],
                    ),
                    const SizedBox(height: 10),
                    TextField(
                      controller: _promptController,
                      maxLines: 2,
                      decoration: InputDecoration(
                        labelText: 'Yêu cầu riêng cho AI (tùy chọn)',
                        hintText: 'Nhập câu hỏi hoặc mục tiêu phân tích...',
                        filled: true,
                        fillColor: Colors.white.withValues(alpha: 0.88),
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
                        onPressed: _isLoading ? null : _runAnalysis,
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
                    if (_response != null) ...[
                      const SizedBox(height: 14),
                      if (_response!.notice != null &&
                          _response!.notice!.isNotEmpty)
                        Container(
                          width: double.infinity,
                          padding: const EdgeInsets.all(10),
                          margin: const EdgeInsets.only(bottom: 8),
                          decoration: BoxDecoration(
                            color: AppTheme.solarGold.withValues(alpha: 0.2),
                            borderRadius: BorderRadius.circular(10),
                          ),
                          child: Text(
                            _response!.notice!,
                            style: const TextStyle(
                              fontSize: 12,
                              fontWeight: FontWeight.w600,
                              color: AppTheme.obsidian,
                            ),
                          ),
                        ),
                      GlassCard(
                        padding: const EdgeInsets.all(14),
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Row(
                              mainAxisAlignment: MainAxisAlignment.spaceBetween,
                              children: [
                                Expanded(
                                  child: Text(
                                    '${_response!.modelUsed} • ${_response!.usedLiveAi ? 'Live AI' : 'SQL Fallback'}',
                                    style: const TextStyle(
                                      fontSize: 11.5,
                                      fontWeight: FontWeight.w700,
                                      color: AppTheme.textSecondary,
                                    ),
                                  ),
                                ),
                                TextButton.icon(
                                  onPressed: () {
                                    Clipboard.setData(
                                      ClipboardData(
                                        text: _response!.analysisMarkdown,
                                      ),
                                    );
                                    ScaffoldMessenger.of(context).showSnackBar(
                                      const SnackBar(
                                        content: Text('Đã sao chép kết quả AI!'),
                                      ),
                                    );
                                  },
                                  icon: const Icon(Icons.copy_rounded, size: 16),
                                  label: const Text('Sao chép'),
                                ),
                              ],
                            ),
                            if (_response!.contextMetricsSummary.isNotEmpty) ...[
                              Text(
                                _response!.contextMetricsSummary,
                                style: const TextStyle(
                                  fontSize: 12,
                                  fontWeight: FontWeight.w600,
                                  color: AppTheme.solarGoldDeep,
                                ),
                              ),
                              const SizedBox(height: 6),
                            ],
                            const Divider(height: 12),
                            SelectableText(
                              _response!.analysisMarkdown,
                              style: const TextStyle(
                                fontSize: 13,
                                height: 1.5,
                                color: AppTheme.obsidian,
                              ),
                            ),
                            if (_response!.quickActions.isNotEmpty) ...[
                              const SizedBox(height: 12),
                              Wrap(
                                spacing: 8,
                                runSpacing: 8,
                                children: _response!.quickActions.map((qa) {
                                  return ActionChip(
                                    label: Text(qa.label),
                                    backgroundColor: AppTheme.solarGoldSoft,
                                    labelStyle: const TextStyle(
                                      fontSize: 12,
                                      fontWeight: FontWeight.w700,
                                      color: AppTheme.obsidian,
                                    ),
                                    onPressed: () {
                                      if (widget.onQuickAction != null) {
                                        Navigator.pop(context);
                                        widget.onQuickAction!(qa);
                                      }
                                    },
                                  );
                                }).toList(),
                              ),
                            ],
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
