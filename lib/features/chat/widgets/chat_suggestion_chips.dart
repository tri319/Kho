import 'package:flutter/material.dart';
import '../../../core/theme/app_theme.dart';

class ChatSuggestionChips extends StatelessWidget {
  final List<String> prompts;
  final bool isSending;
  final ValueChanged<String> onSelect;

  const ChatSuggestionChips({
    super.key,
    required this.prompts,
    required this.isSending,
    required this.onSelect,
  });

  @override
  Widget build(BuildContext context) {
    return SizedBox(
      height: 42,
      child: ListView.separated(
        scrollDirection: Axis.horizontal,
        padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 4),
        itemCount: prompts.length,
        separatorBuilder: (_, _) => const SizedBox(width: 8),
        itemBuilder: (context, index) {
          final prompt = prompts[index];
          return ActionChip(
            backgroundColor: Colors.white.withValues(alpha: 0.84),
            side: const BorderSide(color: Colors.white),
            shape: const StadiumBorder(),
            label: Text(
              prompt,
              style: const TextStyle(
                fontSize: 11.5,
                fontWeight: FontWeight.w700,
                color: AppTheme.obsidian,
              ),
            ),
            onPressed: isSending ? null : () => onSelect(prompt),
          );
        },
      ),
    );
  }
}
