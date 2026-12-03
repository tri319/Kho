import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import '../core/services/pdf_invoice_service.dart';
import '../core/widgets/glass_widgets.dart';
import '../core/widgets/navigation/glass_nav_drawer.dart';
import '../core/widgets/navigation/spatial_top_bar.dart';
import '../core/widgets/pdf_preview_screen.dart';
import '../core/widgets/server_connection_dialog.dart';
import 'auth/providers/auth_provider.dart';
import 'chat/screens/ai_chat_screen.dart';
import 'customers/providers/customer_provider.dart';
import 'customers/screens/customer_list_screen.dart';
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
    ref.invalidate(categoryListProvider);
    ref.invalidate(productListProvider);
    ref.invalidate(orderListProvider);
    ref.invalidate(reportProvider);
    ref.invalidate(inventoryListProvider);
    ref.invalidate(voucherListProvider);
    ref.invalidate(customerListProvider);
    ref.invalidate(supplierListProvider);
  }

  List<Widget> _buildTopActions() {
    switch (_selectedIndex) {
      case 0:
        return [
          GlassCircleButton(
            size: 34,
            icon: Icons.refresh_rounded,
            tooltip: 'Làm mới',
            onTap: () {
              ref.invalidate(productListProvider);
              ref.invalidate(orderListProvider);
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
              final products = ref.read(productListProvider).value ?? [];
              if (products.isEmpty) {
                ScaffoldMessenger.of(context).showSnackBar(
                  const SnackBar(content: Text('Không có dữ liệu sản phẩm để xuất!')),
                );
                return;
              }
              try {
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
              final orders = ref.read(orderListProvider).value ?? [];
              if (orders.isEmpty) {
                ScaffoldMessenger.of(context).showSnackBar(
                  const SnackBar(content: Text('Chưa có đơn hàng nào để xuất!')),
                );
                return;
              }
              try {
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
              final products = ref.read(productListProvider).value ?? [];
              if (products.isEmpty) {
                ScaffoldMessenger.of(context).showSnackBar(
                  const SnackBar(content: Text('Không có dữ liệu sản phẩm để xuất!')),
                );
                return;
              }
              try {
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

    return GlassSpatialBackground(
      child: Scaffold(
        key: _scaffoldKey,
        backgroundColor: Colors.transparent,
        drawer: GlassNavDrawer(
          selectedIndex: _selectedIndex,
          navLabels: _navLabels,
          navIcons: _navIcons,
          onSelectTab: (idx) => setState(() => _selectedIndex = idx),
          onServerConnected: _refreshAllData,
        ),
        body: SafeArea(
          bottom: false,
          child: Column(
            children: [
              SpatialTopBar(
                topActions: _buildTopActions(),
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
                    selectedValue: _selectedIndex,
                    onSelected: (idx) => setState(() => _selectedIndex = idx),
                    items: List.generate(
                      _navLabels.length,
                      (i) => GlassTabItem<int>(value: i, label: _navLabels[i]),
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
                  child: _screens[_selectedIndex],
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }
}
