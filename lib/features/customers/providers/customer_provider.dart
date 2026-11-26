import 'package:flutter_riverpod/flutter_riverpod.dart';
import '../../../core/providers/repository_providers.dart';
import '../../../data/models/customer_model.dart';
import '../../../data/models/order_model.dart';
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
      final customers = await _loadCustomers();
      state = AsyncValue.data(customers);
    } catch (e, st) {
      state = AsyncValue.error(e, st);
    }
  }
  
  Future<void> updateCustomer(CustomerModel customer) async {
    state = const AsyncValue.loading();
    try {
      await _repository.update(customer);
      final customers = await _loadCustomers();
      state = AsyncValue.data(customers);
    } catch (e, st) {
      state = AsyncValue.error(e, st);
    }
  }

  Future<void> deleteCustomer(int id) async {
    state = const AsyncValue.loading();
    try {
      await _repository.delete(id);
      final customers = await _loadCustomers();
      state = AsyncValue.data(customers);
    } catch (e, st) {
      state = AsyncValue.error(e, st);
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

// Provider để lấy danh sách đơn hàng của một khách hàng cụ thể
final customerOrdersProvider = FutureProvider.family<List<OrderModel>, int>((ref, customerId) async {
  final orderRepo = ref.read(orderRepositoryProvider);
  final allOrders = await orderRepo.getAllOrders();
  return allOrders.where((order) => order.customerId == customerId).toList();
});
