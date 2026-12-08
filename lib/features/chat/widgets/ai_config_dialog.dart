import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import '../../../core/widgets/ai_and_automation_hub_sheet.dart';

Future<void> showAiConfigDialog({
  required BuildContext context,
  required WidgetRef ref,
  required bool isAdmin,
}) {
  return showAiAndAutomationHubSheet(context: context, initialTabIndex: 0);
}
