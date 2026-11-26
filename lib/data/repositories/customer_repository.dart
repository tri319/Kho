import 'dart:convert';
import '../../core/api/api_client.dart' as http;
import '../../core/constants/api_constants.dart';
import '../models/customer_model.dart';

class CustomerRepository {
  static const String baseUrl = '${ApiConstants.baseUrl}/Customers';

  Future<int> insert(CustomerModel customer) async {
    final response = await http.post(
      Uri.parse(baseUrl),
      headers: {'Content-Type': 'application/json'},
      body: jsonEncode(customer.toMap()),
    );
    if (response.statusCode == 201) {
      final data = jsonDecode(response.body);
      return data['id'] as int;
    } else {
      throw Exception('Failed to insert customer');
    }
  }

  Future<List<CustomerModel>> getAllCustomers() async {
    final response = await http.get(Uri.parse(baseUrl));
    if (response.statusCode == 200) {
      Iterable l = jsonDecode(response.body);
      return List<CustomerModel>.from(l.map((model) => CustomerModel.fromMap(model)));
    } else {
      throw Exception('Failed to load customers');
    }
  }

  Future<CustomerModel?> getCustomerById(int id) async {
    final response = await http.get(Uri.parse('$baseUrl/$id'));
    if (response.statusCode == 200) {
      return CustomerModel.fromMap(jsonDecode(response.body));
    } else if (response.statusCode == 404) {
      return null;
    } else {
      throw Exception('Failed to load customer');
    }
  }

  Future<int> update(CustomerModel customer) async {
    final response = await http.put(
      Uri.parse('$baseUrl/${customer.id}'),
      headers: {'Content-Type': 'application/json'},
      body: jsonEncode(customer.toMap()),
    );
    if (response.statusCode == 204) {
      return 1;
    } else {
      throw Exception('Failed to update customer');
    }
  }

  Future<int> updatePurchasedAmount(int customerId, double amount) async {
    final customer = await getCustomerById(customerId);
    if (customer != null) {
      final updatedCustomer = customer.copyWith(totalPurchased: customer.totalPurchased + amount);
      return await update(updatedCustomer);
    }
    return 0;
  }

  Future<int> delete(int id) async {
    final response = await http.delete(Uri.parse('$baseUrl/$id'));
    if (response.statusCode == 204) {
      return 1;
    } else {
      throw Exception('Failed to delete customer');
    }
  }
}
