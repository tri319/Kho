import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import '../../data/models/paged_result_model.dart';

class PaginatedListState<T> {
  final PagedResult<T> result;
  final bool isLoadingMore;
  final String? loadMoreError;

  const PaginatedListState({
    required this.result,
    this.isLoadingMore = false,
    this.loadMoreError,
  });

  List<T> get items => result.items;
  int get page => result.page;
  int get pageSize => result.pageSize;
  int get totalCount => result.totalCount;
  int get totalPages => result.totalPages;
  bool get hasNextPage => result.hasNextPage;
  PagedSummaryModel? get summary => result.summary;

  PaginatedListState<T> copyWith({
    PagedResult<T>? result,
    bool? isLoadingMore,
    String? loadMoreError,
    bool clearLoadMoreError = false,
  }) {
    return PaginatedListState<T>(
      result: result ?? this.result,
      isLoadingMore: isLoadingMore ?? this.isLoadingMore,
      loadMoreError: clearLoadMoreError ? null : (loadMoreError ?? this.loadMoreError),
    );
  }
}

/// Lớp nền tảng dùng chung cho các Notifier danh sách phân trang Server-side & Infinite Scroll:
/// chuẩn hóa khóa chống gọi trùng trang (isLoadingMore), khử trùng theo ID và giữ danh sách khi Refresh.
abstract class PaginatedNotifierBase<T, F> extends AsyncNotifier<PaginatedListState<T>> {
  static const int defaultPageSize = 20;

  late F _filter;
  bool _isFetchingMore = false;

  F get currentFilter => _filter;
  F createInitialFilter();
  int? idOf(T item);
  Future<PagedResult<T>> fetchPage(F filter, int page, int pageSize);

  @override
  Future<PaginatedListState<T>> build() async {
    _filter = createInitialFilter();
    _isFetchingMore = false;
    final first = await fetchPage(_filter, 1, defaultPageSize);
    return PaginatedListState<T>(result: first);
  }

  Future<void> applyFilter(F nextFilter) async {
    _filter = nextFilter;
    _isFetchingMore = false;
    state = const AsyncValue.loading();
    try {
      final first = await fetchPage(_filter, 1, defaultPageSize);
      state = AsyncValue.data(PaginatedListState<T>(result: first));
    } catch (e, st) {
      state = AsyncValue.error(e, st);
    }
  }

  Future<void> refreshList() async {
    final prev = state;
    _isFetchingMore = false;
    try {
      final first = await fetchPage(_filter, 1, defaultPageSize);
      state = AsyncValue.data(PaginatedListState<T>(result: first));
    } catch (e, st) {
      if (prev.hasValue) {
        state = AsyncValue.data(
          prev.requireValue.copyWith(
            isLoadingMore: false,
            loadMoreError: e.toString().replaceFirst('Exception: ', ''),
          ),
        );
      } else {
        state = AsyncValue.error(e, st);
      }
    }
  }

  Future<void> loadMore() async {
    final current = state.value;
    if (current == null || _isFetchingMore || current.isLoadingMore || !current.hasNextPage) {
      return;
    }

    _isFetchingMore = true;
    state = AsyncValue.data(
      current.copyWith(isLoadingMore: true, clearLoadMoreError: true),
    );

    try {
      final next = await fetchPage(_filter, current.page + 1, current.pageSize);
      final merged = current.result.appendPage(next, idOf);
      state = AsyncValue.data(
        PaginatedListState<T>(result: merged, isLoadingMore: false),
      );
    } catch (e) {
      state = AsyncValue.data(
        current.copyWith(
          isLoadingMore: false,
          loadMoreError: e.toString().replaceFirst('Exception: ', ''),
        ),
      );
    } finally {
      _isFetchingMore = false;
    }
  }
}

void handleInfiniteScrollNotification(
  ScrollController controller,
  VoidCallback onThresholdReached,
) {
  if (!controller.hasClients) return;
  final maxExtent = controller.position.maxScrollExtent;
  if (maxExtent <= 0) return;
  if (controller.position.pixels >= maxExtent * 0.85) {
    onThresholdReached();
  }
}
