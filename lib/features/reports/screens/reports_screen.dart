import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:intl/intl.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/common_error_widget.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../providers/report_provider.dart';
import '../widgets/report_charts_view.dart';
import '../widgets/report_summary_cards.dart';
import '../widgets/top_products_ranking_list.dart';

class ReportsScreen extends ConsumerWidget {
  const ReportsScreen({super.key});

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

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final reportAsync = ref.watch(reportProvider);

    return Scaffold(
      backgroundColor: Colors.transparent,
      body: reportAsync.when(
        loading: () => const Center(child: CircularProgressIndicator()),
        error: (err, _) => CommonErrorWidget(
          error: err,
          onRetry: () => ref.read(reportProvider.notifier).refresh(),
        ),
        data: (report) {
          return RefreshIndicator(
            color: AppTheme.obsidian,
            backgroundColor: AppTheme.warmSurface,
            onRefresh: () => ref.read(reportProvider.notifier).refresh(),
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
