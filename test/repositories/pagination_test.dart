import 'dart:convert';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:kho/core/api/api_client.dart';
import 'package:kho/core/providers/repository_providers.dart';
import 'package:kho/data/models/paged_result_model.dart';
import 'package:kho/data/models/product_model.dart';
import 'package:kho/data/repositories/product_repository.dart';
import 'package:kho/features/products/providers/product_provider.dart';
import 'package:shared_preferences/shared_preferences.dart';

class _FakePagedProductRepository extends ProductRepository {
  int fetchCalls = 0;

  @override
  Future<PagedResult<ProductModel>> getProductsPaged({
    int page = 1,
    int pageSize = 20,
    String? search,
    int? categoryId,
    String? stockStatus,
    int? expiryWithinDays,
    int? stockAgeOverDays,
    DateTime? expiryFrom,
    DateTime? expiryTo,
    DateTime? createdFrom,
    DateTime? createdTo,
    String? sortBy,
  }) async {
    fetchCalls++;
    if (page == 1) {
      final page1Items = List.generate(
        20,
        (idx) => ProductModel(
          id: idx + 1,
          sku: 'FAKE-${idx + 1}',
          name: 'San pham ${idx + 1}',
          categoryId: 1,
          price: 15000.0 + idx,
          stockQuantity: 10,
          createdAt: '2026-12-01T00:00:00Z',
        ),
      );
      return PagedResult<ProductModel>(
        items: page1Items,
        page: 1,
        pageSize: pageSize,
        totalCount: 25,
        totalPages: 2,
        hasPreviousPage: false,
        hasNextPage: true,
        summary: const PagedSummaryModel(
          totalStockUnits: 250,
          totalStockValue: 2500000.0,
        ),
      );
    }

    // Page 2 includes a duplicate id=20 to verify deduplication in appendPage
    final page2Items = [
      ProductModel(
        id: 20,
        sku: 'FAKE-20',
        name: 'San pham 20 (trung)',
        categoryId: 1,
        price: 15019.0,
        stockQuantity: 10,
        createdAt: '2026-12-01T00:00:00Z',
      ),
      ...List.generate(
        5,
        (idx) => ProductModel(
          id: 21 + idx,
          sku: 'FAKE-${21 + idx}',
          name: 'San pham ${21 + idx}',
          categoryId: 1,
          price: 20000.0 + idx,
          stockQuantity: 10,
          createdAt: '2026-12-01T00:00:00Z',
        ),
      ),
    ];

    return PagedResult<ProductModel>(
      items: page2Items,
      page: 2,
      pageSize: pageSize,
      totalCount: 25,
      totalPages: 2,
      hasPreviousPage: true,
      hasNextPage: false,
      summary: const PagedSummaryModel(
        totalStockUnits: 250,
        totalStockValue: 2500000.0,
      ),
    );
  }
}

void main() {
  TestWidgetsFlutterBinding.ensureInitialized();

  setUp(() {
    SharedPreferences.setMockInitialValues({});
    FlutterSecureStorage.setMockInitialValues({});
  });

  tearDown(() {
    resetHttpClientForTest();
  });

  group('PagedResult<T>', () {
    test('fromMap parses metadata and summary accurately', () {
      final result = PagedResult<ProductModel>.fromMap(
        {
          'items': [
            {
              'id': 10,
              'sku': 'SKU-10',
              'name': 'Cà phê hòa tan',
              'categoryId': 2,
              'price': 45000,
              'costPrice': 30000,
              'stockQuantity': 12,
              'minStockLevel': 5,
              'createdAt': '2026-12-01T00:00:00Z',
            },
          ],
          'page': 1,
          'pageSize': 20,
          'totalCount': 45,
          'totalPages': 3,
          'hasPreviousPage': false,
          'hasNextPage': true,
          'summary': {
            'totalStockUnits': 500,
            'totalStockValue': 12500000.5,
            'lowStockCount': 4,
          },
        },
        ProductModel.fromMap,
      );

      expect(result.items.length, 1);
      expect(result.items.first.id, 10);
      expect(result.page, 1);
      expect(result.pageSize, 20);
      expect(result.totalCount, 45);
      expect(result.totalPages, 3);
      expect(result.hasPreviousPage, false);
      expect(result.hasNextPage, true);
      expect(result.summary?.totalStockUnits, 500);
      expect(result.summary?.totalStockValue, 12500000.5);
      expect(result.summary?.lowStockCount, 4);
    });

    test('appendPage deduplicates items by ID across overlapping pages', () {
      final page1 = PagedResult<ProductModel>(
        items: [
          ProductModel(id: 1, sku: 'S1', name: 'One', categoryId: 1, price: 1000, createdAt: '2026-12-01T00:00:00Z'),
          ProductModel(id: 2, sku: 'S2', name: 'Two', categoryId: 1, price: 2000, createdAt: '2026-12-01T00:00:00Z'),
        ],
        page: 1,
        pageSize: 2,
        totalCount: 3,
        totalPages: 2,
        hasPreviousPage: false,
        hasNextPage: true,
      );

      final page2 = PagedResult<ProductModel>(
        items: [
          ProductModel(id: 2, sku: 'S2', name: 'Two dup', categoryId: 1, price: 2000, createdAt: '2026-12-01T00:00:00Z'),
          ProductModel(id: 3, sku: 'S3', name: 'Three', categoryId: 1, price: 3000, createdAt: '2026-12-01T00:00:00Z'),
        ],
        page: 2,
        pageSize: 2,
        totalCount: 3,
        totalPages: 2,
        hasPreviousPage: true,
        hasNextPage: false,
      );

      final merged = page1.appendPage(page2, (item) => item.id);
      expect(merged.items.map((e) => e.id).toList(), [1, 2, 3]);
      expect(merged.page, 2);
      expect(merged.hasNextPage, false);
    });
  });

  group('ProductRepository.getProductsPaged & PaginatedNotifierBase', () {
    test('getProductsPaged sends expected query parameters via HTTP', () async {
      Uri? capturedUri;
      setHttpClientForTest(MockClient((request) async {
        capturedUri = request.url;
        return http.Response.bytes(
          utf8.encode(jsonEncode({
            'items': [],
            'page': 2,
            'pageSize': 20,
            'totalCount': 20,
            'totalPages': 1,
            'hasPreviousPage': true,
            'hasNextPage': false,
          })),
          200,
          headers: {'content-type': 'application/json; charset=utf-8'},
        );
      }));

      final repo = ProductRepository();
      final res = await repo.getProductsPaged(
        page: 2,
        pageSize: 20,
        search: 'tra',
        stockStatus: 'expiring',
        expiryWithinDays: 14,
      );

      expect(capturedUri?.path, endsWith('/api/Products/paged'));
      expect(capturedUri?.queryParameters['page'], '2');
      expect(capturedUri?.queryParameters['pageSize'], '20');
      expect(capturedUri?.queryParameters['search'], 'tra');
      expect(capturedUri?.queryParameters['stockStatus'], 'expiring');
      expect(capturedUri?.queryParameters['expiryWithinDays'], '14');
      expect(res.hasPreviousPage, true);
      expect(res.hasNextPage, false);
    });

    test('pagedProductListProvider loads next page once and stops when hasNextPage is false', () async {
      final fakeRepo = _FakePagedProductRepository();
      final container = ProviderContainer(
        overrides: [
          productRepositoryProvider.overrideWithValue(fakeRepo),
        ],
      );
      addTearDown(container.dispose);

      final initialState = await container.read(pagedProductListProvider.future);
      expect(initialState.items.length, 20);
      expect(initialState.page, 1);
      expect(initialState.hasNextPage, true);
      expect(fakeRepo.fetchCalls, 1);

      final notifier = container.read(pagedProductListProvider.notifier);
      await notifier.loadMore();

      final afterPage2 = container.read(pagedProductListProvider).requireValue;
      expect(afterPage2.items.length, 25); // 20 + 5 (id=20 deduplicated)
      expect(afterPage2.page, 2);
      expect(afterPage2.hasNextPage, false);
      expect(fakeRepo.fetchCalls, 2);

      // Subsequent loadMore call must short-circuit because hasNextPage == false
      await notifier.loadMore();
      expect(fakeRepo.fetchCalls, 2);
    });
  });
}
