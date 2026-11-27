import 'package:flutter/material.dart';
import '../../../core/widgets/glass_widgets.dart';

class VoucherSignaturesCard extends StatelessWidget {
  final TextEditingController delivererCtrl;
  final TextEditingController keeperCtrl;
  final TextEditingController receiverCtrl;
  final TextEditingController accountantCtrl;
  final TextEditingController managerCtrl;
  final TextEditingController noteCtrl;

  const VoucherSignaturesCard({
    super.key,
    required this.delivererCtrl,
    required this.keeperCtrl,
    required this.receiverCtrl,
    required this.accountantCtrl,
    required this.managerCtrl,
    required this.noteCtrl,
  });

  @override
  Widget build(BuildContext context) {
    return GlassCard(
      padding: const EdgeInsets.all(16),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          const Text('Nhân sự ký nhận (In trên phiếu)', style: TextStyle(fontSize: 15, fontWeight: FontWeight.w800)),
          const SizedBox(height: 12),
          Row(
            children: [
              Expanded(
                child: TextFormField(
                  controller: delivererCtrl,
                  decoration: const InputDecoration(labelText: 'Người giao', isDense: true),
                ),
              ),
              const SizedBox(width: 10),
              Expanded(
                child: TextFormField(
                  controller: keeperCtrl,
                  decoration: const InputDecoration(labelText: 'Thủ kho', isDense: true),
                ),
              ),
            ],
          ),
          const SizedBox(height: 10),
          Row(
            children: [
              Expanded(
                child: TextFormField(
                  controller: receiverCtrl,
                  decoration: const InputDecoration(labelText: 'Người nhận', isDense: true),
                ),
              ),
              const SizedBox(width: 10),
              Expanded(
                child: TextFormField(
                  controller: accountantCtrl,
                  decoration: const InputDecoration(labelText: 'Kế toán', isDense: true),
                ),
              ),
            ],
          ),
          const SizedBox(height: 10),
          TextFormField(
            controller: managerCtrl,
            decoration: const InputDecoration(labelText: 'Quản lý kho / Giám đốc', isDense: true),
          ),
          const SizedBox(height: 12),
          TextFormField(
            controller: noteCtrl,
            maxLines: 2,
            decoration: const InputDecoration(
              labelText: 'Ghi chú / Lý do chứng từ',
              prefixIcon: Icon(Icons.notes_rounded),
            ),
          ),
        ],
      ),
    );
  }
}
