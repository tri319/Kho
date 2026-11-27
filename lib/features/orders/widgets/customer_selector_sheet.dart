import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:intl/intl.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../../../data/models/customer_model.dart';
import '../../customers/providers/customer_provider.dart';

class CustomerSelectorCard extends StatelessWidget {
  final AsyncValue<List<CustomerModel>> asyncCustomers;
  final CustomerModel? selectedCustomer;
  final TextEditingController addressController;
  final TextEditingController paidAmountController;
  final String selectedStatus;
  final bool payInFull;
  final double totalAmount;
  final NumberFormat currencyFormat;
  final VoidCallback onRetryCustomers;
  final ValueChanged<CustomerModel?> onCustomerChanged;
  final ValueChanged<String> onStatusChanged;
  final ValueChanged<bool> onPayInFullChanged;
  final VoidCallback onPaidAmountChanged;

  const CustomerSelectorCard({
    super.key,
    required this.asyncCustomers,
    required this.selectedCustomer,
    required this.addressController,
    required this.paidAmountController,
    required this.selectedStatus,
    required this.payInFull,
    required this.totalAmount,
    required this.currencyFormat,
    required this.onRetryCustomers,
    required this.onCustomerChanged,
    required this.onStatusChanged,
    required this.onPayInFullChanged,
    required this.onPaidAmountChanged,
  });

  @override
  Widget build(BuildContext context) {
    return GlassCard(
      padding: const EdgeInsets.all(16),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          asyncCustomers.when(
            loading: () => const LinearProgressIndicator(),
            error: (_, _) => Row(
              children: [
                const Icon(Icons.wifi_off_rounded, color: AppTheme.error, size: 18),
                const SizedBox(width: 6),
                const Expanded(
                  child: Text(
                    'Không thể tải khách hàng (lỗi kết nối máy chủ)',
                    style: TextStyle(color: AppTheme.error, fontSize: 13),
                  ),
                ),
                TextButton(
                  onPressed: onRetryCustomers,
                  child: const Text('Thử lại'),
                ),
              ],
            ),
            data: (customers) {
              return DropdownButtonFormField<CustomerModel>(
                key: ValueKey(selectedCustomer?.id),
                isExpanded: true,
                decoration: const InputDecoration(
                  labelText: 'Chọn khách hàng *',
                  prefixIcon: Icon(Icons.person_outline_rounded),
                ),
                initialValue: selectedCustomer,
                items: customers.map((c) {
                  return DropdownMenuItem(
                    value: c,
                    child: Text(
                      '${c.name} - ${c.phone}',
                      overflow: TextOverflow.ellipsis,
                      maxLines: 1,
                    ),
                  );
                }).toList(),
                onChanged: onCustomerChanged,
              );
            },
          ),
          const SizedBox(height: 12),
          TextFormField(
            controller: addressController,
            maxLines: 2,
            decoration: const InputDecoration(
              labelText: 'Địa chỉ giao hàng',
              prefixIcon: Icon(Icons.local_shipping_outlined),
            ),
          ),
          const SizedBox(height: 12),
          DropdownButtonFormField<String>(
            key: ValueKey(selectedStatus),
            isExpanded: true,
            decoration: const InputDecoration(
              labelText: 'Trạng thái đơn',
              prefixIcon: Icon(Icons.flag_outlined),
            ),
            initialValue: selectedStatus,
            items: const [
              DropdownMenuItem(value: 'PENDING', child: Text('Chờ xử lý (PENDING)')),
              DropdownMenuItem(value: 'COMPLETED', child: Text('Hoàn thành (COMPLETED)')),
            ],
            onChanged: (val) {
              if (val != null) onStatusChanged(val);
            },
          ),
          const SizedBox(height: 12),
          GlassCard(
            variant: GlassCardVariant.milky,
            borderRadius: 16,
            padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 6),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                SwitchListTile(
                  contentPadding: EdgeInsets.zero,
                  title: const Text(
                    'Khách thanh toán đủ 100%',
                    style: TextStyle(
                      fontWeight: FontWeight.w700,
                      fontSize: 13.5,
                      color: AppTheme.textPrimary,
                    ),
                  ),
                  subtitle: Text(
                    payInFull
                        ? 'Không phát sinh công nợ'
                        : 'Cho phép trả trước một phần hoặc ghi nợ',
                    style: const TextStyle(fontSize: 11.5, color: AppTheme.textSecondary),
                  ),
                  value: payInFull,
                  activeThumbColor: AppTheme.solarGold,
                  activeTrackColor: AppTheme.obsidian,
                  onChanged: onPayInFullChanged,
                ),
                if (!payInFull) ...[
                  const SizedBox(height: 6),
                  TextFormField(
                    controller: paidAmountController,
                    keyboardType: TextInputType.number,
                    decoration: const InputDecoration(
                      labelText: 'Số tiền khách trả trước (đ)',
                      prefixIcon: Icon(Icons.payments_outlined),
                    ),
                    onChanged: (_) => onPaidAmountChanged(),
                  ),
                  const SizedBox(height: 8),
                  Builder(
                    builder: (_) {
                      final paid = (double.tryParse(paidAmountController.text.trim()) ?? 0.0)
                          .clamp(0.0, totalAmount);
                      final debt = (totalAmount - paid).clamp(0.0, double.infinity);
                      return Padding(
                        padding: const EdgeInsets.only(bottom: 6),
                        child: Text(
                          'Ghi nhận công nợ khách hàng: ${currencyFormat.format(debt)}đ',
                          style: const TextStyle(
                            color: AppTheme.error,
                            fontWeight: FontWeight.w700,
                            fontSize: 12.5,
                          ),
                        ),
                      );
                    },
                  ),
                ],
              ],
            ),
          ),
        ],
      ),
    );
  }
}
