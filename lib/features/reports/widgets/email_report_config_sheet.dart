import 'package:flutter/material.dart';
import '../../../core/widgets/ai_and_automation_hub_sheet.dart';

Future<void> showEmailReportConfigSheet(BuildContext context) {
  return showAiAndAutomationHubSheet(context: context, initialTabIndex: 1);
}

class EmailReportConfigSheet extends StatelessWidget {
  const EmailReportConfigSheet({super.key});

  @override
  Widget build(BuildContext context) {
    return const AiAndAutomationHubSheet(initialTabIndex: 1);
  }
}
