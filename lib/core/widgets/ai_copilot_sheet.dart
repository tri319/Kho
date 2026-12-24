import 'dart:ui';
import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:intl/intl.dart';
import '../../data/models/copilot_model.dart';
import '../../data/repositories/chat_repository.dart';
import '../../features/auth/providers/auth_provider.dart';
import '../providers/repository_providers.dart';
import '../theme/app_theme.dart';
import 'ai_and_automation_hub_sheet.dart';
import 'glass_widgets.dart';

Future<void> showAiCopilotSheet({
  required BuildContext context,
  required String module,
  required String title,
  required List<CopilotChipOption> chips,
  String? initialTaskType,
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
      initialTaskType: initialTaskType,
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
  final String? initialTaskType;
  final List<int>? entityIds;
  final DateTimeRange? initialDateRange;
  final String? filterSummary;
  final void Function(CopilotQuickAction action)? onQuickAction;

  const AiCopilotSheet({
    super.key,
    required this.module,
    required this.title,
    required this.chips,
    this.initialTaskType,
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
  ChatRepository get _chatRepository => ref.read(chatRepositoryProvider);

  late String _selectedTask;
  DateTimeRange? _dateRange;
  bool _isLoading = false;
  CopilotResponseModel? _response;
  String? _errorMessage;

  @override
  void initState() {
    super.initState();
    _selectedTask = widget.initialTaskType ??
        (widget.chips.isNotEmpty ? widget.chips.first.taskType : 'overview');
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
    final df = DateFormat('dd/MM/yyyy');

    return ClipRRect(
      borderRadius: const BorderRadius.vertical(
        top: Radius.circular(AppTheme.sheetRadius),
      ),
      child: BackdropFilter(
        filter: ImageFilter.blur(sigmaX: 20, sigmaY: 20),
        child: Container(
          constraints: BoxConstraints(
            maxHeight: MediaQuery.of(context).size.height * 0.9,
          ),
          decoration: BoxDecoration(
            gradient: LinearGradient(
              begin: Alignment.topCenter,
              end: Alignment.bottomCenter,
              colors: [
                AppTheme.warmSurface.withValues(alpha: 0.96),
                AppTheme.warmCanvas.withValues(alpha: 0.94),
              ],
            ),
            borderRadius: const BorderRadius.vertical(
              top: Radius.circular(AppTheme.sheetRadius),
            ),
            border: Border.all(
              color: Colors.white.withValues(alpha: 0.92),
              width: 1.1,
            ),
          ),
          child: SafeArea(
            top: false,
            child: Column(
              mainAxisSize: MainAxisSize.min,
              children: [
                const SizedBox(height: 10),
                Container(
                  width: 40,
                  height: 4,
                  decoration: BoxDecoration(
                    color: AppTheme.textTertiary.withValues(alpha: 0.45),
                    borderRadius: BorderRadius.circular(999),
                  ),
                ),
                Padding(
                  padding: const EdgeInsets.fromLTRB(16, 12, 8, 10),
                  child: Row(
                    children: [
                      Container(
                        width: 36,
                        height: 36,
                        decoration: BoxDecoration(
                          gradient: AppTheme.primaryGradient,
                          shape: BoxShape.circle,
                          border: Border.all(
                            color: AppTheme.solarGold.withValues(alpha: 0.55),
                          ),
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
                              maxLines: 1,
                              overflow: TextOverflow.ellipsis,
                              style: const TextStyle(
                                fontSize: 15.5,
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
                      if (ref.watch(authProvider).canManageEmailReports)
                        IconButton(
                          tooltip: 'Cấu hình AI & Tự động hóa',
                          icon: const Icon(Icons.key_rounded, size: 20),
                          onPressed: () => showAiAndAutomationHubSheet(
                            context: context,
                            initialTabIndex: 0,
                          ),
                        ),
                      IconButton(
                        icon: const Icon(Icons.close_rounded),
                        onPressed: () => Navigator.pop(context),
                      ),
                    ],
                  ),
                ),
                const Divider(height: 1),
                Flexible(
                  child: SingleChildScrollView(
                    padding: EdgeInsets.fromLTRB(
                      16,
                      12,
                      16,
                      MediaQuery.of(context).viewInsets.bottom + 24,
                    ),
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        if (widget.chips.isNotEmpty) ...[
                          SingleChildScrollView(
                            scrollDirection: Axis.horizontal,
                            child: Row(
                              children: widget.chips.map((c) {
                                final isSelected = _selectedTask == c.taskType;
                                return Padding(
                                  padding: const EdgeInsets.only(right: 8),
                                  child: ChoiceChip(
                                    label: Text(c.label),
                                    selected: isSelected,
                                    showCheckmark: false,
                                    onSelected: (_) {
                                      setState(() => _selectedTask = c.taskType);
                                    },
                                    selectedColor: AppTheme.obsidian,
                                    backgroundColor: Colors.white,
                                    side: BorderSide(
                                      color: isSelected
                                          ? AppTheme.amberAccent
                                          : AppTheme.border,
                                    ),
                                    shape: RoundedRectangleBorder(
                                      borderRadius: BorderRadius.circular(999),
                                    ),
                                    labelStyle: TextStyle(
                                      fontSize: 12,
                                      fontWeight: FontWeight.w700,
                                      color: isSelected
                                          ? AppTheme.solarGold
                                          : AppTheme.obsidian,
                                    ),
                                  ),
                                );
                              }).toList(),
                            ),
                          ),
                          const SizedBox(height: 12),
                        ],
                        Row(
                          children: [
                            OutlinedButton.icon(
                              style: OutlinedButton.styleFrom(
                                padding: const EdgeInsets.symmetric(
                                  horizontal: 12,
                                  vertical: 8,
                                ),
                                backgroundColor: Colors.white,
                                shape: RoundedRectangleBorder(
                                  borderRadius: BorderRadius.circular(999),
                                ),
                              ),
                              onPressed: _pickDateRange,
                              icon: const Icon(
                                Icons.date_range_rounded,
                                size: 16,
                                color: AppTheme.amberAccent,
                              ),
                              label: Text(
                                _dateRange == null
                                    ? 'Chọn khoảng ngày'
                                    : '${df.format(_dateRange!.start)} - ${df.format(_dateRange!.end)}',
                                style: AppTheme.numericStyle(
                                  fontSize: 12,
                                  fontWeight: FontWeight.w600,
                                  color: AppTheme.obsidian,
                                ),
                              ),
                            ),
                            if (_dateRange != null) ...[
                              const SizedBox(width: 6),
                              IconButton(
                                tooltip: 'Xóa khoảng ngày',
                                icon: const Icon(Icons.clear_rounded, size: 18),
                                onPressed: () =>
                                    setState(() => _dateRange = null),
                              ),
                            ],
                          ],
                        ),
                        const SizedBox(height: 12),
                        TextField(
                          controller: _promptController,
                          maxLines: 2,
                          decoration: const InputDecoration(
                            labelText: 'Yêu cầu riêng cho AI (tùy chọn)',
                            hintText: 'Nhập câu hỏi hoặc mục tiêu phân tích...',
                          ),
                        ),
                        const SizedBox(height: 12),
                        SizedBox(
                          width: double.infinity,
                          height: 48,
                          child: ElevatedButton.icon(
                            style: ElevatedButton.styleFrom(
                              backgroundColor: AppTheme.obsidian,
                              foregroundColor: AppTheme.solarGold,
                              shape: RoundedRectangleBorder(
                                borderRadius: BorderRadius.circular(14),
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
                              _isLoading
                                  ? 'Đang phân tích...'
                                  : 'Phân tích với AI',
                              style: const TextStyle(
                                fontWeight: FontWeight.w700,
                                fontSize: 14.5,
                              ),
                            ),
                          ),
                        ),
                        if (_errorMessage != null) ...[
                          const SizedBox(height: 12),
                          Container(
                            width: double.infinity,
                            padding: const EdgeInsets.all(12),
                            decoration: BoxDecoration(
                              color: AppTheme.errorLight,
                              borderRadius:
                                  BorderRadius.circular(AppTheme.inputRadius),
                              border: Border.all(
                                color: AppTheme.error.withValues(alpha: 0.3),
                              ),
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
                          const SizedBox(height: 16),
                          if (_response!.notice != null &&
                              _response!.notice!.isNotEmpty)
                            Container(
                              width: double.infinity,
                              padding: const EdgeInsets.all(10),
                              margin: const EdgeInsets.only(bottom: 10),
                              decoration: BoxDecoration(
                                color: AppTheme.amberSoft,
                                borderRadius:
                                    BorderRadius.circular(AppTheme.inputRadius),
                                border: Border.all(
                                  color: AppTheme.amberAccent
                                      .withValues(alpha: 0.4),
                                ),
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
                            variant: GlassCardVariant.milky,
                            borderRadius: AppTheme.cardRadius,
                            customBorderColor:
                                AppTheme.amberAccent.withValues(alpha: 0.35),
                            padding: const EdgeInsets.all(16),
                            child: Column(
                              crossAxisAlignment: CrossAxisAlignment.start,
                              children: [
                                Row(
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
                                      style: TextButton.styleFrom(
                                        padding: const EdgeInsets.symmetric(
                                          horizontal: 10,
                                          vertical: 4,
                                        ),
                                      ),
                                      onPressed: () {
                                        Clipboard.setData(
                                          ClipboardData(
                                            text: _response!.analysisMarkdown,
                                          ),
                                        );
                                        ScaffoldMessenger.of(context)
                                            .showSnackBar(
                                          const SnackBar(
                                            content: Text(
                                              'Đã sao chép kết quả AI!',
                                            ),
                                          ),
                                        );
                                      },
                                      icon: const Icon(
                                        Icons.copy_rounded,
                                        size: 16,
                                      ),
                                      label: const Text('Sao chép'),
                                    ),
                                  ],
                                ),
                                if (_response!
                                    .contextMetricsSummary.isNotEmpty) ...[
                                  Container(
                                    width: double.infinity,
                                    padding: const EdgeInsets.symmetric(
                                      horizontal: 10,
                                      vertical: 7,
                                    ),
                                    decoration: BoxDecoration(
                                      color: AppTheme.amberSoft
                                          .withValues(alpha: 0.55),
                                      borderRadius: BorderRadius.circular(8),
                                    ),
                                    child: Text(
                                      _response!.contextMetricsSummary,
                                      style: AppTheme.numericStyle(
                                        fontSize: 12,
                                        fontWeight: FontWeight.w700,
                                        color: AppTheme.warning,
                                      ),
                                    ),
                                  ),
                                  const SizedBox(height: 8),
                                ],
                                const Divider(height: 14),
                                SelectableText(
                                  _response!.analysisMarkdown,
                                  style: const TextStyle(
                                    fontSize: 13.5,
                                    height: 1.58,
                                    color: AppTheme.obsidian,
                                    fontFeatures: AppTheme.tabularFigures,
                                  ),
                                ),
                                if (_response!.quickActions.isNotEmpty) ...[
                                  const SizedBox(height: 14),
                                  Wrap(
                                    spacing: 8,
                                    runSpacing: 8,
                                    children: _response!.quickActions.map((qa) {
                                      return ActionChip(
                                        label: Text(qa.label),
                                        backgroundColor: AppTheme.amberSoft,
                                        side: BorderSide(
                                          color: AppTheme.amberAccent
                                              .withValues(alpha: 0.38),
                                        ),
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
        ),
      ),
    );
  }
}
