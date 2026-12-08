import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:intl/intl.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/ai_copilot_banner.dart';
import '../../../core/widgets/common_error_widget.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../../../data/models/copilot_model.dart';
import '../../auth/providers/auth_provider.dart';
import '../providers/report_provider.dart';
import '../widgets/email_report_settings_sheet.dart';
import '../widgets/report_charts_view.dart';
import '../widgets/report_summary_cards.dart';
import '../widgets/top_products_ranking_list.dart';

class ReportsScreen extends ConsumerStatefulWidget {
  const ReportsScreen({super.key});

  @override
  ConsumerState<ReportsScreen> createState() => _ReportsScreenState();
}

class _ReportsScreenState extends ConsumerState<ReportsScreen> {
  String _selectedPeriod = '30d';
  DateTimeRange? _dateRange;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (!mounted) return;
      final role =
          (ref.read(authProvider).user?['role'] ?? '').toString().toLowerCase();
      if (role == 'admin' || role == 'manager') {
        ref.read(emailReportProvider.notifier).load(silent: true);
      }
    });
  }

  String _formatCurrency(double amount) {
    final formatter = NumberFormat('#,###', 'vi_VN');
    return '${formatter.format(amount)} đ';
  }

  String _formatCompact(double amount) {
    if (amount >= 1000000000) return '${(amount / 1000000000).toStringAsFixed(1)}B';
    if (amount >= 1000000) return '${(amount / 1000000).toStringAsFixed(1)}tr';
    if (amount >= 1000) return '${(amount / 1000).toStringAsFixed(0)}k';
    return amount.toStringAsFixed(0);
  }

  void _applyPreset(String preset) {
    final now = DateTime.now();
    final end = DateTime(now.year, now.month, now.day);
    late DateTime start;
    if (preset == '7d') {
      start = end.subtract(const Duration(days: 6));
    } else if (preset == 'month') {
      start = DateTime(now.year, now.month, 1);
    } else {
      start = end.subtract(const Duration(days: 29));
    }
    setState(() {
      _selectedPeriod = preset;
      _dateRange = DateTimeRange(start: start, end: end);
    });
    ref.read(reportProvider.notifier).refresh(fromDate: start, toDate: end);
  }

  Future<void> _pickCustomRange() async {
    final picked = await showDateRangePicker(
      context: context,
      firstDate: DateTime(2020),
      lastDate: DateTime(2035),
      initialDateRange: _dateRange,
    );
    if (picked != null && mounted) {
      setState(() {
        _selectedPeriod = 'custom';
        _dateRange = picked;
      });
      ref.read(reportProvider.notifier).refresh(
            fromDate: picked.start,
            toDate: picked.end,
          );
    }
  }

  Widget _buildEmailAutomationCard(BuildContext context) {
    final emailState = ref.watch(emailReportProvider);
    final cfg = emailState.config;
    final isEnabled = cfg?.isEnabled ?? false;
    final statusText = cfg == null
        ? 'Nhấn để cấu hình Gmail SMTP & AI gửi báo cáo định kỳ'
        : isEnabled
            ? 'Đang bật • ${cfg.formattedTime} (${cfg.scheduleFrequency == 'Weekly' ? 'Chủ nhật' : 'Hàng ngày'})'
            : 'Đang tạm tắt • Nhấn để cấu hình hoặc gửi ngay';

    return GlassCard(
      onTap: () => showEmailReportSettingsSheet(context),
      padding: const EdgeInsets.fromLTRB(14, 12, 14, 12),
      child: Row(
        children: [
          Container(
            width: 38,
            height: 38,
            decoration: BoxDecoration(
              gradient: isEnabled
                  ? AppTheme.goldGradient
                  : AppTheme.primaryGradient,
              borderRadius: BorderRadius.circular(11),
            ),
            child: Icon(
              Icons.mark_email_read_rounded,
              color: isEnabled ? AppTheme.obsidian : AppTheme.solarGold,
              size: 19,
            ),
          ),
          const SizedBox(width: 10),
          Expanded(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Row(
                  children: [
                    const Flexible(
                      child: Text(
                        'Báo cáo Email tự động',
                        maxLines: 1,
                        overflow: TextOverflow.ellipsis,
                        style: TextStyle(
                          fontSize: 13.5,
                          fontWeight: FontWeight.w800,
                          color: AppTheme.obsidian,
                        ),
                      ),
                    ),
                    const SizedBox(width: 6),
                    Container(
                      padding: const EdgeInsets.symmetric(
                        horizontal: 7,
                        vertical: 2,
                      ),
                      decoration: BoxDecoration(
                        color: isEnabled
                            ? AppTheme.emeraldLight
                            : AppTheme.surfaceVariant,
                        borderRadius: BorderRadius.circular(999),
                      ),
                      child: Text(
                        isEnabled ? 'BẬT' : 'TẮT',
                        style: TextStyle(
                          fontSize: 10,
                          fontWeight: FontWeight.w800,
                          color: isEnabled
                              ? AppTheme.emerald
                              : AppTheme.textSecondary,
                        ),
                      ),
                    ),
                  ],
                ),
                const SizedBox(height: 2),
                Text(
                  statusText,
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
          const SizedBox(width: 8),
          ElevatedButton(
            style: ElevatedButton.styleFrom(
              backgroundColor: AppTheme.obsidian,
              foregroundColor: AppTheme.solarGold,
              minimumSize: const Size(0, 34),
              padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 6),
              shape: RoundedRectangleBorder(
                borderRadius: BorderRadius.circular(999),
              ),
            ),
            onPressed: () => showEmailReportSettingsSheet(context),
            child: const Text(
              'Cấu hình',
              style: TextStyle(fontSize: 12, fontWeight: FontWeight.w700),
            ),
          ),
        ],
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final reportAsync = ref.watch(reportProvider);
    final authState = ref.watch(authProvider);
    final role = (authState.user?['role'] ?? '').toString().toLowerCase();
    final canManageEmailReports = role == 'admin' || role == 'manager';
    final df = DateFormat('dd/MM');

    return Scaffold(
      backgroundColor: Colors.transparent,
      body: reportAsync.when(
        loading: () => const Center(child: CircularProgressIndicator()),
        error: (err, _) => CommonErrorWidget(
          error: err,
          onRetry: () => ref.read(reportProvider.notifier).refresh(
                fromDate: _dateRange?.start,
                toDate: _dateRange?.end,
              ),
        ),
        data: (report) {
          return RefreshIndicator(
            color: AppTheme.obsidian,
            backgroundColor: AppTheme.warmSurface,
            onRefresh: () => ref.read(reportProvider.notifier).refresh(
                  fromDate: _dateRange?.start,
                  toDate: _dateRange?.end,
                ),
            child: SingleChildScrollView(
              physics: const AlwaysScrollableScrollPhysics(),
              padding: const EdgeInsets.fromLTRB(14, 6, 14, 28),
              child: GlassAppear(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    const Text(
                      'Phân tích Doanh thu & Tài chính Kho',
                      style: TextStyle(
                        fontSize: 21,
                        fontWeight: FontWeight.w700,
                        color: AppTheme.textPrimary,
                        letterSpacing: -0.5,
                      ),
                    ),
                    const SizedBox(height: 3),
                    const Text(
                      'Tổng hợp hiệu suất kinh doanh, lợi nhuận gộp, công nợ và luân chuyển tồn kho',
                      style: TextStyle(fontSize: 12.5, color: AppTheme.textSecondary),
                    ),
                    const SizedBox(height: 10),
                    SingleChildScrollView(
                      scrollDirection: Axis.horizontal,
                      child: Row(
                        children: [
                          ChoiceChip(
                            label: const Text('7 ngày'),
                            selected: _selectedPeriod == '7d',
                            onSelected: (_) => _applyPreset('7d'),
                          ),
                          const SizedBox(width: 6),
                          ChoiceChip(
                            label: const Text('30 ngày'),
                            selected: _selectedPeriod == '30d',
                            onSelected: (_) => _applyPreset('30d'),
                          ),
                          const SizedBox(width: 6),
                          ChoiceChip(
                            label: const Text('Tháng này'),
                            selected: _selectedPeriod == 'month',
                            onSelected: (_) => _applyPreset('month'),
                          ),
                          const SizedBox(width: 8),
                          OutlinedButton.icon(
                            style: OutlinedButton.styleFrom(
                              backgroundColor: Colors.white.withValues(alpha: 0.8),
                              shape: RoundedRectangleBorder(
                                borderRadius: BorderRadius.circular(999),
                              ),
                            ),
                            onPressed: _pickCustomRange,
                            icon: const Icon(Icons.date_range_rounded, size: 16),
                            label: Text(
                              _dateRange == null
                                  ? 'Chọn lịch'
                                  : '${df.format(_dateRange!.start)} - ${df.format(_dateRange!.end)}',
                              style: const TextStyle(fontSize: 12),
                            ),
                          ),
                        ],
                      ),
                    ),
                    const SizedBox(height: 10),
                    AiCopilotBanner(
                      module: 'reports',
                      title: '✨ AI Đọc biểu đồ & Dự báo Tài chính',
                      subtitle: 'Giải thích biến động doanh thu & dự báo 30 ngày',
                      initialDateRange: _dateRange,
                      filterSummary: _dateRange == null
                          ? 'Kỳ $_selectedPeriod'
                          : '${df.format(_dateRange!.start)} - ${df.format(_dateRange!.end)}',
                      chips: const [
                        CopilotChipOption(taskType: 'chart_narrative', label: '📊 Đọc biểu đồ'),
                        CopilotChipOption(taskType: 'revenue_forecast', label: '🔮 Dự báo 30 ngày'),
                        CopilotChipOption(taskType: 'profit_optimization', label: '💰 Tối ưu lợi nhuận'),
                        CopilotChipOption(taskType: 'executive_report', label: '📑 Báo cáo Giám đốc'),
                      ],
                    ),
                    if (canManageEmailReports) ...[
                      const SizedBox(height: 10),
                      _buildEmailAutomationCard(context),
                    ],
                    const SizedBox(height: 14),
                    ReportSummaryCards(
                      report: report,
                      formatCurrency: _formatCurrency,
                      formatCompact: _formatCompact,
                    ),
                    const SizedBox(height: 14),
                    ReportChartsView(
                      report: report,
                      formatCompact: _formatCompact,
                    ),
                    const SizedBox(height: 14),
                    TopProductsRankingList(
                      topSelling: report.topSellingProducts,
                      lowStock: report.lowStockProducts,
                      formatCompact: _formatCompact,
                    ),
                  ],
                ),
              ),
            ),
          );
        },
      ),
    );
  }
}
