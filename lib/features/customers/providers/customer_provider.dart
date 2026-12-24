import 'package:flutter_riverpod/flutter_riverpod.dart';
import '../../../core/providers/paginated_list_state.dart';
import '../../../core/providers/repository_providers.dart';
import '../../../data/models/customer_model.dart';
import '../../../data/models/order_model.dart';
import '../../../data/models/paged_result_model.dart';
import '../../../data/repositories/customer_repository.dart';

class CustomerSearchQueryNotifier extends Notifier<String> {
  @override
  String build() => '';

  void updateQuery(String query) {
    state = query;
  }
}

final customerSearchQueryProvider = NotifierProvider<CustomerSearchQueryNotifier, String>(() {
  return CustomerSearchQueryNotifier();
});

final customerListProvider = AsyncNotifierProvider<CustomerListNotifier, List<CustomerModel>>(() {
  return CustomerListNotifier();
});

class CustomerListNotifier extends AsyncNotifier<List<CustomerModel>> {
  @override
  Future<List<CustomerModel>> build() async {
    return _loadCustomers();
  }
  
  CustomerRepository get _repository => ref.read(customerRepositoryProvider);

  Future<List<CustomerModel>> _loadCustomers() async {
    return await _repository.getAllCustomers();
  }

  Future<void> addCustomer(CustomerModel customer) async {
    state = const AsyncValue.loading();
    try {
      await _repository.insert(customer);
      ref.invalidate(pagedCustomerListProvider);
      final customers = await _loadCustomers();
      state = AsyncValue.data(customers);
    } catch (e, st) {
      state = AsyncValue.error(e, st);
      rethrow;
    }
  }
  
  Future<void> updateCustomer(CustomerModel customer) async {
    state = const AsyncValue.loading();
    try {
      await _repository.update(customer);
      ref.invalidate(pagedCustomerListProvider);
      final customers = await _loadCustomers();
      state = AsyncValue.data(customers);
    } catch (e, st) {
      state = AsyncValue.error(e, st);
      rethrow;
    }
  }

  Future<void> deleteCustomer(int id) async {
    state = const AsyncValue.loading();
    try {
      await _repository.delete(id);
      ref.invalidate(pagedCustomerListProvider);
      final customers = await _loadCustomers();
      state = AsyncValue.data(customers);
    } catch (e, st) {
      state = AsyncValue.error(e, st);
      rethrow;
    }
  }
  
  void refresh() {
    state = const AsyncValue.loading();
    ref.invalidateSelf();
  }
}

final filteredCustomersProvider = Provider<AsyncValue<List<CustomerModel>>>((ref) {
  final customersState = ref.watch(customerListProvider);
  final searchQuery = ref.watch(customerSearchQueryProvider).toLowerCase();

  return customersState.whenData((customers) {
    if (searchQuery.isEmpty) {
      return customers;
    }
    return customers.where((customer) {
      return customer.name.toLowerCase().contains(searchQuery) ||
             customer.phone.contains(searchQuery);
    }).toList();
  });
});

// Provider để lấy danh sách đơn hàng của một khách hàng cụ thể (Server-side filter & paging)
final customerOrdersProvider = FutureProvider.family<List<OrderModel>, int>((ref, customerId) async {
  final orderRepo = ref.read(orderRepositoryProvider);
  final paged = await orderRepo.getOrdersPaged(customerId: customerId, page: 1, pageSize: 50);
  return paged.items;
});

class CustomerListFilter {
  final String search;
  final String? segment;

  const CustomerListFilter({this.search = '', this.segment});
}

final pagedCustomerListProvider =
    AsyncNotifierProvider<PagedCustomerListNotifier, PaginatedListState<CustomerModel>>(
  () => PagedCustomerListNotifier(),
  retry: (_, _) => null,
);

class PagedCustomerListNotifier extends PaginatedNotifierBase<CustomerModel, CustomerListFilter> {
  @override
  CustomerListFilter createInitialFilter() => const CustomerListFilter();

  @override
  int? idOf(CustomerModel item) => item.id;

  @override
  Future<PagedResult<CustomerModel>> fetchPage(CustomerListFilter filter, int page, int pageSize) {
    return ref.read(customerRepositoryProvider).getCustomersPaged(
          page: page,
          pageSize: pageSize,
          search: filter.search,
          segment: filter.segment,
        );
  }
}
