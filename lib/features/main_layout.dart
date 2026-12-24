import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import '../core/providers/repository_providers.dart';
import '../core/services/pdf_invoice_service.dart';
import '../core/widgets/glass_widgets.dart';
import '../core/widgets/navigation/glass_nav_drawer.dart';
import '../core/widgets/navigation/spatial_top_bar.dart';
import '../core/widgets/pdf_preview_screen.dart';
import '../core/widgets/server_connection_dialog.dart';
import '../data/models/order_model.dart';
import '../data/models/product_model.dart';
import 'auth/providers/auth_provider.dart';
import 'chat/screens/ai_chat_screen.dart';
import 'customers/providers/customer_provider.dart';
import 'customers/screens/customer_list_screen.dart';
import 'dashboard/providers/dashboard_provider.dart';
import 'dashboard/screens/dashboard_screen.dart';
import 'inventory/providers/inventory_provider.dart';
import 'inventory/screens/inventory_screen.dart';
import 'orders/providers/order_provider.dart';
import 'orders/screens/order_list_screen.dart';
import 'products/providers/category_provider.dart';
import 'products/providers/product_provider.dart';
import 'products/screens/product_list_screen.dart';
import 'reports/providers/report_provider.dart';
import 'reports/screens/reports_screen.dart';
import 'suppliers/providers/supplier_provider.dart';
import 'suppliers/screens/supplier_list_screen.dart';

class MainLayout extends ConsumerStatefulWidget {
  const MainLayout({super.key});

  @override
  ConsumerState<MainLayout> createState() => _MainLayoutState();
}

class _MainLayoutState extends ConsumerState<MainLayout> {
  final GlobalKey<ScaffoldState> _scaffoldKey = GlobalKey<ScaffoldState>();
  int _selectedIndex = 0;

  static const List<String> _navLabels = [
    'Dashboard',
    'Sản phẩm',
    'Kho hàng',
    'Đơn hàng',
    'Khách hàng',
    'Nhà cung cấp',
    'Báo cáo',
  ];

  static const List<IconData> _navIcons = [
    Icons.space_dashboard_rounded,
    Icons.inventory_2_rounded,
    Icons.warehouse_rounded,
    Icons.receipt_long_rounded,
    Icons.people_alt_rounded,
    Icons.local_shipping_rounded,
    Icons.insights_rounded,
  ];

  List<Widget> get _screens => [
        DashboardScreen(
          key: const ValueKey('tab_dashboard'),
          onNavigateTab: (index) => setState(() => _selectedIndex = index),
        ),
        const ProductListScreen(key: ValueKey('tab_products')),
        const InventoryScreen(key: ValueKey('tab_inventory')),
        const OrderListScreen(key: ValueKey('tab_orders')),
        const CustomerListScreen(key: ValueKey('tab_customers')),
        const SupplierListScreen(key: ValueKey('tab_suppliers')),
        const ReportsScreen(key: ValueKey('tab_reports')),
      ];

  void _refreshAllData() {
    ref.invalidate(dashboardSummaryProvider);
    ref.invalidate(categoryListProvider);
    ref.invalidate(productListProvider);
    ref.invalidate(pagedProductListProvider);
    ref.invalidate(orderListProvider);
    ref.invalidate(pagedOrderListProvider);
    ref.invalidate(reportProvider);
    ref.invalidate(inventoryListProvider);
    ref.invalidate(voucherListProvider);
    ref.invalidate(pagedVoucherListProvider);
    ref.invalidate(customerListProvider);
    ref.invalidate(pagedCustomerListProvider);
    ref.invalidate(supplierListProvider);
    ref.invalidate(pagedSupplierListProvider);
  }

  Future<List<ProductModel>> _fetchAllProductsForExport() async {
    final repo = ref.read(productRepositoryProvider);
    final all = <ProductModel>[];
    for (int page = 1; page <= 100; page++) {
      final res = await repo.getProductsPaged(page: page, pageSize: 100);
      all.addAll(res.items);
      if (!res.hasNextPage || res.items.isEmpty) break;
    }
    return all;
  }

  Future<List<OrderModel>> _fetchAllOrdersForExport() async {
    final repo = ref.read(orderRepositoryProvider);
    final all = <OrderModel>[];
    for (int page = 1; page <= 100; page++) {
      final res = await repo.getOrdersPaged(page: page, pageSize: 100);
      all.addAll(res.items);
      if (!res.hasNextPage || res.items.isEmpty) break;
    }
    return all;
  }

  List<Widget> _buildTopActions(int activeIndex) {
    switch (activeIndex) {
      case 0:
        return [
          GlassCircleButton(
            size: 34,
            icon: Icons.refresh_rounded,
            tooltip: 'Làm mới',
            onTap: () {
              ref.invalidate(dashboardSummaryProvider);
              ref.invalidate(productListProvider);
              ref.invalidate(pagedProductListProvider);
              ref.invalidate(orderListProvider);
              ref.invalidate(pagedOrderListProvider);
              ref.invalidate(reportProvider);
            },
          ),
        ];
      case 1:
        return [
          GlassCircleButton(
            size: 34,
            icon: Icons.qr_code_2_rounded,
            tooltip: 'In tem mã vạch danh mục (PDF)',
            onTap: () {
              final products = ref.read(productListProvider).value ?? [];
              if (products.isEmpty) {
                ScaffoldMessenger.of(context).showSnackBar(
                  const SnackBar(content: Text('Không có dữ liệu sản phẩm để in tem mã vạch!')),
                );
                return;
              }
              Navigator.push(
                context,
                MaterialPageRoute(
                  builder: (_) => PdfPreviewScreen(
                    title: 'Tem Mã Vạch (${products.length} SP)',
                    pdfFileName: 'Bang_tem_ma_vach_${DateTime.now().millisecondsSinceEpoch}.pdf',
                    buildPdf: () => PdfInvoiceService.generateProductBarcodeLabelsPdf(
                      products: products,
                      copiesPerProduct: 2,
                    ),
                  ),
                ),
              );
            },
          ),
          const SizedBox(width: 5),
          GlassCircleButton(
            size: 34,
            icon: Icons.file_download_outlined,
            tooltip: 'Xuất Excel (CSV)',
            onTap: () async {
              try {
                final products = await _fetchAllProductsForExport();
                if (products.isEmpty) {
                  if (mounted) {
                    ScaffoldMessenger.of(context).showSnackBar(
                      const SnackBar(content: Text('Không có dữ liệu sản phẩm để xuất!')),
                    );
                  }
                  return;
                }
                final file = await PdfInvoiceService.exportProductsToCsv(products);
                await PdfInvoiceService.shareCsvFile(file, 'Báo cáo Danh mục Sản phẩm KhoXR');
              } catch (e) {
                if (mounted) {
                  ScaffoldMessenger.of(context).showSnackBar(SnackBar(content: Text('Lỗi xuất file: $e')));
                }
              }
            },
          ),
          const SizedBox(width: 5),
          GlassCircleButton(
            size: 34,
            icon: Icons.refresh_rounded,
            tooltip: 'Làm mới',
            onTap: () => ref.invalidate(productListProvider),
          ),
        ];
      case 2:
        return [
          GlassCircleButton(
            size: 34,
            icon: Icons.refresh_rounded,
            tooltip: 'Làm mới',
            onTap: () {
              ref.invalidate(inventoryListProvider);
              ref.invalidate(voucherListProvider);
              ref.invalidate(productListProvider);
            },
          ),
        ];
      case 3:
        return [
          GlassCircleButton(
            size: 34,
            icon: Icons.file_download_outlined,
            tooltip: 'Xuất đơn hàng (CSV)',
            onTap: () async {
              try {
                final orders = await _fetchAllOrdersForExport();
                if (orders.isEmpty) {
                  if (mounted) {
                    ScaffoldMessenger.of(context).showSnackBar(
                      const SnackBar(content: Text('Chưa có đơn hàng nào để xuất!')),
                    );
                  }
                  return;
                }
                final file = await PdfInvoiceService.exportOrdersToCsv(orders);
                await PdfInvoiceService.shareCsvFile(file, 'Danh sách Đơn hàng KhoXR');
              } catch (e) {
                if (mounted) {
                  ScaffoldMessenger.of(context).showSnackBar(SnackBar(content: Text('Lỗi xuất file: $e')));
                }
              }
            },
          ),
          const SizedBox(width: 5),
          GlassCircleButton(
            size: 34,
            icon: Icons.refresh_rounded,
            tooltip: 'Làm mới',
            onTap: () => ref.invalidate(orderListProvider),
          ),
        ];
      case 4:
        return [
          GlassCircleButton(
            size: 34,
            icon: Icons.refresh_rounded,
            tooltip: 'Làm mới',
            onTap: () => ref.read(customerListProvider.notifier).refresh(),
          ),
        ];
      case 5:
        return [
          GlassCircleButton(
            size: 34,
            icon: Icons.refresh_rounded,
            tooltip: 'Làm mới',
            onTap: () => ref.read(supplierListProvider.notifier).refresh(),
          ),
        ];
      case 6:
        return [
          GlassCircleButton(
            size: 34,
            icon: Icons.picture_as_pdf_outlined,
            tooltip: 'Xuất Báo cáo PDF',
            onTap: () {
              final report = ref.read(reportProvider).value;
              if (report == null) {
                ScaffoldMessenger.of(context).showSnackBar(
                  const SnackBar(content: Text('Đang tải dữ liệu báo cáo, vui lòng đợi...')),
                );
                return;
              }
              Navigator.push(
                context,
                MaterialPageRoute(
                  builder: (_) => PdfPreviewScreen(
                    title: 'Báo cáo Hoạt động Kho & Doanh thu',
                    pdfFileName: 'Bao_cao_tong_quan_kho_${DateTime.now().millisecondsSinceEpoch}.pdf',
                    buildPdf: () => PdfInvoiceService.generateOverviewReportPdf(overview: report),
                  ),
                ),
              );
            },
          ),
          const SizedBox(width: 5),
          GlassCircleButton(
            size: 34,
            icon: Icons.file_download_outlined,
            tooltip: 'Xuất tồn kho (CSV)',
            onTap: () async {
              try {
                final products = await _fetchAllProductsForExport();
                if (products.isEmpty) {
                  if (mounted) {
                    ScaffoldMessenger.of(context).showSnackBar(
                      const SnackBar(content: Text('Không có dữ liệu sản phẩm để xuất!')),
                    );
                  }
                  return;
                }
                final file = await PdfInvoiceService.exportProductsToCsv(products);
                await PdfInvoiceService.shareCsvFile(file, 'Báo cáo Danh mục Sản phẩm & Tồn kho');
              } catch (e) {
                if (mounted) {
                  ScaffoldMessenger.of(context).showSnackBar(SnackBar(content: Text('Lỗi xuất file: $e')));
                }
              }
            },
          ),
          const SizedBox(width: 5),
          GlassCircleButton(
            size: 34,
            icon: Icons.refresh_rounded,
            tooltip: 'Làm mới dữ liệu',
            onTap: () => ref.read(reportProvider.notifier).refresh(),
          ),
        ];
      default:
        return const [];
    }
  }

  @override
  Widget build(BuildContext context) {
    final authState = ref.watch(authProvider);
    final canViewReports = authState.user != null && authState.canManageEmailReports;
    final visibleLabels = canViewReports ? _navLabels : _navLabels.sublist(0, 6);
    final visibleIcons = canViewReports ? _navIcons : _navIcons.sublist(0, 6);
    final allScreens = _screens;
    final visibleScreens = canViewReports ? allScreens : allScreens.sublist(0, 6);
    final activeIndex = _selectedIndex >= visibleScreens.length ? 0 : _selectedIndex;

    return GlassSpatialBackground(
      child: Scaffold(
        key: _scaffoldKey,
        backgroundColor: Colors.transparent,
        drawer: GlassNavDrawer(
          selectedIndex: activeIndex,
          navLabels: visibleLabels,
          navIcons: visibleIcons,
          onSelectTab: (idx) => setState(() => _selectedIndex = idx.clamp(0, visibleScreens.length - 1)),
          onServerConnected: _refreshAllData,
        ),
        body: SafeArea(
          bottom: false,
          child: Column(
            children: [
              SpatialTopBar(
                topActions: _buildTopActions(activeIndex),
                user: authState.user,
                onOpenDrawer: () => _scaffoldKey.currentState?.openDrawer(),
                onOpenAiChat: () {
                  Navigator.push(context, MaterialPageRoute(builder: (_) => const AiChatScreen()));
                },
                onOpenServerDialog: () => ServerConnectionDialog.show(context, onConnected: _refreshAllData),
              ),
              Padding(
                padding: const EdgeInsets.fromLTRB(16, 8, 16, 8),
                child: Align(
                  alignment: Alignment.centerLeft,
                  child: GlassPillTabs<int>(
                    selectedValue: activeIndex,
                    onSelected: (idx) => setState(() => _selectedIndex = idx.clamp(0, visibleScreens.length - 1)),
                    items: List.generate(
                      visibleLabels.length,
                      (i) => GlassTabItem<int>(value: i, label: visibleLabels[i]),
                    ),
                  ),
                ),
              ),
              Expanded(
                child: AnimatedSwitcher(
                  duration: const Duration(milliseconds: 220),
                  switchInCurve: Curves.easeOutCubic,
                  switchOutCurve: Curves.easeInCubic,
                  transitionBuilder: (child, animation) {
                    final slide = Tween<Offset>(
                      begin: const Offset(0, 0.015),
                      end: Offset.zero,
                    ).animate(animation);
                    return FadeTransition(
                      opacity: animation,
                      child: SlideTransition(position: slide, child: child),
                    );
                  },
                  child: visibleScreens[activeIndex],
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }
}
