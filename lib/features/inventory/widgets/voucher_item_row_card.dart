import 'package:flutter/material.dart';
import 'package:intl/intl.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../../../data/models/product_model.dart';

class VoucherItemDraft {
  ProductModel? product;
  final TextEditingController unitCtrl = TextEditingController(text: 'Cái');
  final TextEditingController qtyCtrl = TextEditingController(text: '1');
  final TextEditingController priceCtrl = TextEditingController(text: '0');
  final TextEditingController noteCtrl = TextEditingController();

  void dispose() {
    unitCtrl.dispose();
    qtyCtrl.dispose();
    priceCtrl.dispose();
    noteCtrl.dispose();
  }

  int get quantity => int.tryParse(qtyCtrl.text.trim()) ?? 0;
  double get unitPrice => double.tryParse(priceCtrl.text.trim().replaceAll(',', '')) ?? 0;
  double get lineTotal => quantity.abs() * unitPrice;
}

class VoucherItemRowCard extends StatelessWidget {
  final int index;
  final bool canRemove;
  final VoucherItemDraft draft;
  final List<ProductModel> products;
  final String txType;
  final NumberFormat currencyFormat;
  final VoidCallback onRemove;
  final ValueChanged<ProductModel?> onProductChanged;
  final VoidCallback onScanBarcode;
  final VoidCallback onValuesChanged;

  const VoucherItemRowCard({
    super.key,
    required this.index,
    required this.canRemove,
    required this.draft,
    required this.products,
    required this.txType,
    required this.currencyFormat,
    required this.onRemove,
    required this.onProductChanged,
    required this.onScanBarcode,
    required this.onValuesChanged,
  });

  @override
  Widget build(BuildContext context) {
    return Container(
      margin: const EdgeInsets.only(bottom: 12),
      padding: const EdgeInsets.all(12),
      decoration: BoxDecoration(
        color: Colors.white.withValues(alpha: 0.72),
        borderRadius: BorderRadius.circular(16),
        border: Border.all(color: Colors.white),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            mainAxisAlignment: MainAxisAlignment.spaceBetween,
            children: [
              Text(
                'Mặt hàng #${index + 1}',
                style: const TextStyle(fontWeight: FontWeight.w800, fontSize: 12.5, color: AppTheme.textSecondary),
              ),
              if (canRemove)
                InkWell(
                  onTap: onRemove,
                  child: const Icon(Icons.delete_outline_rounded, size: 19, color: AppTheme.error),
                ),
            ],
          ),
          const SizedBox(height: 8),
          Row(
            children: [
              Expanded(
                child: DropdownButtonFormField<ProductModel>(
                  key: ValueKey('${index}_${draft.product?.id}'),
                  isExpanded: true,
                  initialValue: draft.product,
                  decoration: const InputDecoration(labelText: 'Tên hàng *', isDense: true),
                  items: products
                      .map((p) => DropdownMenuItem(
                            value: p,
                            child: Text('${p.sku} - ${p.name} (Tồn: ${p.stockQuantity})', overflow: TextOverflow.ellipsis),
                          ))
                      .toList(),
                  onChanged: onProductChanged,
                ),
              ),
              const SizedBox(width: 8),
              GlassCircleButton(
                size: 40,
                isDark: true,
                icon: Icons.qr_code_scanner_rounded,
                iconColor: AppTheme.solarGold,
                tooltip: 'Quét mã vạch',
                onTap: onScanBarcode,
              ),
            ],
          ),
          const SizedBox(height: 10),
          Row(
            children: [
              Expanded(
                flex: 2,
                child: TextFormField(
                  controller: draft.unitCtrl,
                  decoration: const InputDecoration(labelText: 'ĐVT', isDense: true),
                ),
              ),
              const SizedBox(width: 8),
              Expanded(
                flex: 2,
                child: TextFormField(
                  controller: draft.qtyCtrl,
                  keyboardType: const TextInputType.numberWithOptions(signed: true),
                  onChanged: (_) => onValuesChanged(),
                  decoration: const InputDecoration(labelText: 'SL *', isDense: true),
                ),
              ),
              const SizedBox(width: 8),
              Expanded(
                flex: 3,
                child: TextFormField(
                  controller: draft.priceCtrl,
                  keyboardType: TextInputType.number,
                  onChanged: (_) => onValuesChanged(),
                  decoration: const InputDecoration(labelText: 'Đơn giá', isDense: true),
                ),
              ),
            ],
          ),
          const SizedBox(height: 8),
          Row(
            children: [
              Expanded(
                child: TextFormField(
                  controller: draft.noteCtrl,
                  decoration: const InputDecoration(labelText: 'Ghi chú dòng', isDense: true),
                ),
              ),
              const SizedBox(width: 10),
              Column(
                crossAxisAlignment: CrossAxisAlignment.end,
                children: [
                  const Text('Thành tiền', style: TextStyle(fontSize: 10.5, color: AppTheme.textSecondary)),
                  Text(
                    '${currencyFormat.format(draft.lineTotal)} đ',
                    style: const TextStyle(fontWeight: FontWeight.w800, fontSize: 13.5, color: AppTheme.obsidian),
                  ),
                ],
              ),
            ],
          ),
        ],
      ),
    );
  }
}
