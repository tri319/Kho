import 'package:flutter/material.dart';
import '../../data/models/copilot_model.dart';
import '../theme/app_theme.dart';
import 'ai_copilot_sheet.dart';
import 'glass_widgets.dart';

class AiCopilotBanner extends StatelessWidget {
  final String module;
  final String title;
  final String subtitle;
  final List<CopilotChipOption> chips;
  final List<int>? entityIds;
  final DateTimeRange? initialDateRange;
  final String? filterSummary;
  final void Function(CopilotQuickAction action)? onQuickAction;

  const AiCopilotBanner({
    super.key,
    required this.module,
    required this.title,
    required this.subtitle,
    required this.chips,
    this.entityIds,
    this.initialDateRange,
    this.filterSummary,
    this.onQuickAction,
  });

  @override
  Widget build(BuildContext context) {
    return GlassCard(
      padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 10),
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
                  title,
                  style: const TextStyle(
                    fontSize: 13.5,
                    fontWeight: FontWeight.w800,
                    color: AppTheme.obsidian,
                  ),
                ),
                Text(
                  subtitle,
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
          ElevatedButton.icon(
            style: ElevatedButton.styleFrom(
              backgroundColor: AppTheme.obsidian,
              foregroundColor: AppTheme.solarGold,
              padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 8),
              shape: RoundedRectangleBorder(
                borderRadius: BorderRadius.circular(999),
              ),
            ),
            onPressed: () => showAiCopilotSheet(
              context: context,
              module: module,
              title: title,
              chips: chips,
              entityIds: entityIds,
              initialDateRange: initialDateRange,
              filterSummary: filterSummary,
              onQuickAction: onQuickAction,
            ),
            icon: const Icon(Icons.auto_awesome_rounded, size: 15),
            label: const Text(
              'AI Copilot',
              style: TextStyle(fontSize: 12, fontWeight: FontWeight.w700),
            ),
          ),
        ],
      ),
    );
  }
}
