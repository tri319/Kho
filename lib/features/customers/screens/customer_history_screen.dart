import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:intl/intl.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/ai_copilot_sheet.dart';
import '../../../core/widgets/common_error_widget.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../../../data/models/copilot_model.dart';
import '../../../data/models/customer_model.dart';
import '../../orders/screens/order_detail_screen.dart';
import '../providers/customer_provider.dart';

class CustomerHistoryScreen extends ConsumerWidget {
  final CustomerModel customer;

  const CustomerHistoryScreen({super.key, required this.customer});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final ordersAsync = ref.watch(customerOrdersProvider(customer.id!));
    final currencyFormat = NumberFormat('#,###', 'vi_VN');

    return GlassSubPageScaffold(
      title: customer.name,
      subtitle: 'Lịch sử đơn hàng & đối soát công nợ (${customer.phone})',
      actions: [
        GlassCircleButton(
          size: 38,
          isDark: true,
          icon: Icons.auto_awesome_rounded,
          iconColor: AppTheme.solarGold,
          tooltip: 'AI Gợi ý CSKH riêng cho khách này',
          onTap: () => showAiCopilotSheet(
            context: context,
            module: 'customers',
            title: 'AI CSKH: ${customer.name}',
            entityIds: customer.id != null ? [customer.id!] : null,
            filterSummary: 'Khách hàng: ${customer.name} (${customer.phone})',
            chips: const [
              CopilotChipOption(
                taskType: 'single_customer_pitch',
                label: '✨ Tin nhắn chào hàng hôm nay',
              ),
              CopilotChipOption(
                taskType: 'winback_campaign',
                label: '💌 Kịch bản chăm sóc lại',
              ),
              CopilotChipOption(
                taskType: 'vip_care',
                label: '🎁 Ưu đãi giữ chân',
              ),
            ],
          ),
        ),
      ],
      body: ordersAsync.when(
        loading: () => const Center(child: CircularProgressIndicator()),
        error: (err, _) => CommonErrorWidget(
          error: err,
          onRetry: () => ref.invalidate(customerOrdersProvider(customer.id!)),
        ),
        data: (orders) {
          final totalDebt = orders.fold<double>(0.0, (sum, o) => sum + o.debtAmount);
          final totalPaid = orders
              .where((o) => o.status != 'CANCELLED')
              .fold<double>(0.0, (sum, o) => sum + o.paidAmount);

          return Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              // 1. PAID VS DEBT SPLIT CARDS
              Padding(
                padding: const EdgeInsets.fromLTRB(14, 6, 14, 12),
                child: Row(
                  children: [
                    Expanded(
                      child: GlassCard(
                        padding: const EdgeInsets.all(14),
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            const Text(
                              'Đã thanh toán',
                              style: TextStyle(
                                fontSize: 11.5,
                                color: AppTheme.textSecondary,
                                fontWeight: FontWeight.w600,
                              ),
                            ),
                            const SizedBox(height: 6),
                            FittedBox(
                              fit: BoxFit.scaleDown,
                              alignment: Alignment.centerLeft,
                              child: Text(
                                '${currencyFormat.format(totalPaid)}đ',
                                style: const TextStyle(
                                  fontSize: 18,
                                  fontWeight: FontWeight.w800,
                                  color: AppTheme.success,
                                ),
                              ),
                            ),
                          ],
                        ),
                      ),
                    ),
                    const SizedBox(width: 10),
                    Expanded(
                      child: GlassCard(
                        variant: GlassCardVariant.obsidian,
                        padding: const EdgeInsets.all(14),
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            const Text(
                              'Công nợ còn lại',
                              style: TextStyle(
                                fontSize: 11.5,
                                color: AppTheme.textOnDarkMuted,
                                fontWeight: FontWeight.w600,
                              ),
                            ),
                            const SizedBox(height: 6),
                            FittedBox(
                              fit: BoxFit.scaleDown,
                              alignment: Alignment.centerLeft,
                              child: Text(
                                '${currencyFormat.format(totalDebt)}đ',
                                style: TextStyle(
                                  fontSize: 18,
                                  fontWeight: FontWeight.w800,
                                  color: totalDebt > 0
                                      ? AppTheme.solarGold
                                      : AppTheme.textOnDark,
                                ),
                              ),
                            ),
                          ],
                        ),
                      ),
                    ),
                  ],
                ),
              ),

              const Padding(
                padding: EdgeInsets.symmetric(horizontal: 16.0, vertical: 4.0),
                child: Text(
                  'Danh sách đơn hàng (Chạm để xem chi tiết / Thu nợ)',
                  style: TextStyle(
                    fontSize: 14,
                    fontWeight: FontWeight.w700,
                    color: AppTheme.textPrimary,
                  ),
                ),
              ),

              Expanded(
                child: orders.isEmpty
                    ? Center(
                        child: Padding(
                          padding: const EdgeInsets.all(24.0),
                          child: GlassCard(
                            padding: const EdgeInsets.all(24),
                            child: const Text(
                              'Khách hàng chưa có đơn hàng nào.',
                              style: TextStyle(color: AppTheme.textSecondary),
                            ),
                          ),
                        ),
                      )
                    : ListView.separated(
                        padding: const EdgeInsets.fromLTRB(14, 8, 14, 24),
                        itemCount: orders.length,
                        separatorBuilder: (_, _) => const SizedBox(height: 8),
                        itemBuilder: (context, index) {
                          final order = orders[index];
                          final hasDebt = order.debtAmount > 0;
                          return GlassCard(
                            padding: const EdgeInsets.all(14),
                            onTap: () {
                              Navigator.push(
                                context,
                                MaterialPageRoute(
                                  builder: (_) => OrderDetailScreen(order: order),
                                ),
                              );
                            },
                            child: Row(
                              children: [
                                Container(
                                  width: 40,
                                  height: 40,
                                  decoration: BoxDecoration(
                                    color: hasDebt ? AppTheme.solarGold : AppTheme.obsidian,
                                    borderRadius: BorderRadius.circular(12),
                                  ),
                                  child: Icon(
                                    Icons.receipt_long_rounded,
                                    size: 20,
                                    color: hasDebt ? AppTheme.obsidian : AppTheme.solarGold,
                                  ),
                                ),
                                const SizedBox(width: 12),
                                Expanded(
                                  child: Column(
                                    crossAxisAlignment: CrossAxisAlignment.start,
                                    children: [
                                      Text(
                                        'Đơn #${order.id} • ${order.orderDate.split('T').first}',
                                        style: const TextStyle(
                                          fontWeight: FontWeight.w700,
                                          fontSize: 14,
                                          color: AppTheme.textPrimary,
                                        ),
                                      ),
                                      const SizedBox(height: 2),
                                      Text(
                                        hasDebt
                                            ? 'Còn nợ: ${currencyFormat.format(order.debtAmount)}đ'
                                            : 'Đã thanh toán đủ • NV: ${order.createdByName ?? "Hệ thống"}',
                                        style: TextStyle(
                                          fontSize: 12,
                                          color: hasDebt ? AppTheme.error : AppTheme.success,
                                          fontWeight: FontWeight.w600,
                                        ),
                                        maxLines: 1,
                                        overflow: TextOverflow.ellipsis,
                                      ),
                                    ],
                                  ),
                                ),
                                const SizedBox(width: 8),
                                Text(
                                  '${currencyFormat.format(order.totalAmount)}đ',
                                  style: const TextStyle(
                                    fontWeight: FontWeight.w800,
                                    fontSize: 14.5,
                                    color: AppTheme.textPrimary,
                                  ),
                                ),
                              ],
                            ),
                          );
                        },
                      ),
              ),
            ],
          );
        },
      ),
    );
  }
}
