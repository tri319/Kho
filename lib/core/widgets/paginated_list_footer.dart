import 'package:flutter/material.dart';
import '../theme/app_theme.dart';

class PaginatedListFooter extends StatelessWidget {
  final bool isLoadingMore;
  final bool hasNextPage;
  final int loadedCount;
  final int totalCount;
  final String? errorMessage;
  final VoidCallback? onRetry;

  const PaginatedListFooter({
    super.key,
    required this.isLoadingMore,
    required this.hasNextPage,
    required this.loadedCount,
    required this.totalCount,
    this.errorMessage,
    this.onRetry,
  });

  @override
  Widget build(BuildContext context) {
    if (isLoadingMore) {
      return const Padding(
        padding: EdgeInsets.symmetric(vertical: 16),
        child: Row(
          mainAxisAlignment: MainAxisAlignment.center,
          children: [
            SizedBox(
              width: 18,
              height: 18,
              child: CircularProgressIndicator(strokeWidth: 2.2, color: AppTheme.obsidian),
            ),
            SizedBox(width: 10),
            Text(
              'Đang tải thêm dữ liệu...',
              style: TextStyle(fontSize: 12.5, fontWeight: FontWeight.w600, color: AppTheme.textSecondary),
            ),
          ],
        ),
      );
    }

    if (errorMessage != null && errorMessage!.isNotEmpty) {
      return Padding(
        padding: const EdgeInsets.symmetric(vertical: 12, horizontal: 8),
        child: Row(
          mainAxisAlignment: MainAxisAlignment.center,
          children: [
            Flexible(
              child: Text(
                'Lỗi tải thêm: $errorMessage',
                style: const TextStyle(fontSize: 12, color: AppTheme.error, fontWeight: FontWeight.w600),
                maxLines: 2,
                overflow: TextOverflow.ellipsis,
              ),
            ),
            if (onRetry != null) ...[
              const SizedBox(width: 8),
              TextButton(
                onPressed: onRetry,
                child: const Text('Thử lại'),
              ),
            ],
          ],
        ),
      );
    }

    if (!hasNextPage && loadedCount > 0) {
      return Padding(
        padding: const EdgeInsets.symmetric(vertical: 14),
        child: Center(
          child: Container(
            padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 5),
            decoration: BoxDecoration(
              color: Colors.white.withValues(alpha: 0.72),
              borderRadius: BorderRadius.circular(999),
              border: Border.all(color: Colors.white),
            ),
            child: Text(
              'Đã hiển thị tất cả $loadedCount / $totalCount mục',
              style: const TextStyle(fontSize: 11.5, fontWeight: FontWeight.w600, color: AppTheme.textSecondary),
            ),
          ),
        ),
      );
    }

    return const SizedBox(height: 12);
  }
}
