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

  void _openSheet(BuildContext context, {String? initialTaskType}) {
    showAiCopilotSheet(
      context: context,
      module: module,
      title: title,
      chips: chips,
      initialTaskType: initialTaskType,
      entityIds: entityIds,
      initialDateRange: initialDateRange,
      filterSummary: filterSummary,
      onQuickAction: onQuickAction,
    );
  }

  @override
  Widget build(BuildContext context) {
    return GlassCard(
      variant: GlassCardVariant.goldTint,
      borderRadius: AppTheme.cardRadius,
      customBorderColor: AppTheme.amberAccent.withValues(alpha: 0.45),
      padding: const EdgeInsets.fromLTRB(14, 12, 14, 12),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              Container(
                width: 36,
                height: 36,
                decoration: BoxDecoration(
                  gradient: AppTheme.primaryGradient,
                  shape: BoxShape.circle,
                  border: Border.all(
                    color: AppTheme.solarGold.withValues(alpha: 0.55),
                    width: 1.1,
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
                      title,
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: const TextStyle(
                        fontSize: 13.5,
                        fontWeight: FontWeight.w800,
                        color: AppTheme.obsidian,
                      ),
                    ),
                    const SizedBox(height: 1),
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
                  minimumSize: const Size(0, 34),
                  padding: const EdgeInsets.symmetric(
                    horizontal: 12,
                    vertical: 6,
                  ),
                  shape: RoundedRectangleBorder(
                    borderRadius: BorderRadius.circular(999),
                  ),
                ),
                onPressed: () => _openSheet(context),
                icon: const Icon(Icons.auto_awesome_rounded, size: 14),
                label: const Text(
                  'AI Copilot',
                  style: TextStyle(fontSize: 12, fontWeight: FontWeight.w700),
                ),
              ),
            ],
          ),
          if (chips.isNotEmpty) ...[
            const SizedBox(height: 10),
            SizedBox(
              height: 30,
              child: ListView.separated(
                scrollDirection: Axis.horizontal,
                itemCount: chips.length,
                separatorBuilder: (_, _) => const SizedBox(width: 6),
                itemBuilder: (context, idx) {
                  final c = chips[idx];
                  return Material(
                    color: Colors.transparent,
                    borderRadius: BorderRadius.circular(999),
                    child: InkWell(
                      borderRadius: BorderRadius.circular(999),
                      onTap: () => _openSheet(context, initialTaskType: c.taskType),
                      child: Ink(
                        padding: const EdgeInsets.symmetric(
                          horizontal: 10,
                          vertical: 5,
                        ),
                        decoration: BoxDecoration(
                          color: Colors.white.withValues(alpha: 0.92),
                          borderRadius: BorderRadius.circular(999),
                          border: Border.all(
                            color: AppTheme.amberAccent.withValues(alpha: 0.35),
                          ),
                        ),
                        child: Text(
                          c.label,
                          style: const TextStyle(
                            fontSize: 11.5,
                            fontWeight: FontWeight.w700,
                            color: AppTheme.obsidian,
                          ),
                        ),
                      ),
                    ),
                  );
                },
              ),
            ),
          ],
        ],
      ),
    );
  }
}
