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
  int _requestSeq = 0;

  F get currentFilter => _filter;
  F createInitialFilter();
  int? idOf(T item);
  Future<PagedResult<T>> fetchPage(F filter, int page, int pageSize);

  @override
  Future<PaginatedListState<T>> build() async {
    final seq = ++_requestSeq;
    _filter = createInitialFilter();
    _isFetchingMore = false;
    final first = await fetchPage(_filter, 1, defaultPageSize);
    if (seq != _requestSeq) {
      return state.value ?? PaginatedListState<T>(result: first);
    }
    return PaginatedListState<T>(result: first);
  }

  Future<void> applyFilter(F nextFilter) async {
    final seq = ++_requestSeq;
    _filter = nextFilter;
    _isFetchingMore = false;
    state = const AsyncValue.loading();
    try {
      final first = await fetchPage(_filter, 1, defaultPageSize);
      if (seq != _requestSeq) return;
      state = AsyncValue.data(PaginatedListState<T>(result: first));
    } catch (e, st) {
      if (seq != _requestSeq) return;
      state = AsyncValue.error(e, st);
    }
  }

  Future<void> refreshList() async {
    final seq = ++_requestSeq;
    final prev = state;
    _isFetchingMore = false;
    try {
      final first = await fetchPage(_filter, 1, defaultPageSize);
      if (seq != _requestSeq) return;
      state = AsyncValue.data(PaginatedListState<T>(result: first));
    } catch (e, st) {
      if (seq != _requestSeq) return;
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

    final seq = _requestSeq;
    _isFetchingMore = true;
    state = AsyncValue.data(
      current.copyWith(isLoadingMore: true, clearLoadMoreError: true),
    );

    try {
      final next = await fetchPage(_filter, current.page + 1, current.pageSize);
      if (seq != _requestSeq) return;
      final merged = current.result.appendPage(next, idOf);
      state = AsyncValue.data(
        PaginatedListState<T>(result: merged, isLoadingMore: false),
      );
    } catch (e) {
      if (seq != _requestSeq) return;
      state = AsyncValue.data(
        current.copyWith(
          isLoadingMore: false,
          loadMoreError: e.toString().replaceFirst('Exception: ', ''),
        ),
      );
    } finally {
      if (seq == _requestSeq) {
        _isFetchingMore = false;
      }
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
