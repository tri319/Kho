import 'dart:ui';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import '../core/constants/api_constants.dart';
import '../core/services/pdf_invoice_service.dart';
import '../core/theme/app_theme.dart';
import '../core/widgets/glass_widgets.dart';
import '../core/widgets/pdf_preview_screen.dart';
import '../core/widgets/server_connection_dialog.dart';
import 'auth/providers/auth_provider.dart';
import 'auth/screens/profile_screen.dart';
import 'auth/screens/user_management_screen.dart';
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
import 'products/screens/category_list_screen.dart';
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

  void _onDrawerItemTapped(int index) {
    setState(() => _selectedIndex = index);
    Navigator.pop(context);
  }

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
      case 0: // Dashboard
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

      case 1: // Sản phẩm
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
                  ScaffoldMessenger.of(context).showSnackBar(
                    SnackBar(content: Text('Lỗi xuất file: $e')),
                  );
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

      case 2: // Kho hàng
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

      case 3: // Đơn hàng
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
                  ScaffoldMessenger.of(context).showSnackBar(
                    SnackBar(content: Text('Lỗi xuất file: $e')),
                  );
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

      case 4: // Khách hàng
        return [
          GlassCircleButton(
            size: 34,
            icon: Icons.refresh_rounded,
            tooltip: 'Làm mới',
            onTap: () => ref.read(customerListProvider.notifier).refresh(),
          ),
        ];

      case 5: // Nhà cung cấp
        return [
          GlassCircleButton(
            size: 34,
            icon: Icons.refresh_rounded,
            tooltip: 'Làm mới',
            onTap: () => ref.read(supplierListProvider.notifier).refresh(),
          ),
        ];

      case 6: // Báo cáo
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
                  ScaffoldMessenger.of(context).showSnackBar(
                    SnackBar(content: Text('Lỗi xuất file: $e')),
                  );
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
    final user = authState.user;
    final userName = (user?['name'] ?? user?['fullName'] ?? 'A').toString();
    final initial = userName.isNotEmpty ? userName.substring(0, 1).toUpperCase() : 'A';
    final resolvedAvatar = ApiConstants.resolveImageUrl(user?['pictureUrl']?.toString());
    final topActions = _buildTopActions();
    final compactServerButton = topActions.length > 1;

    return GlassSpatialBackground(
      child: Scaffold(
        key: _scaffoldKey,
        backgroundColor: Colors.transparent,
        drawer: _buildGlassDrawer(context),
        body: SafeArea(
          bottom: false,
          child: Column(
            children: [
              // 1. TOP SPATIAL BAR (Brand Pill + Context Actions + Setting + Profile Circle)
              Padding(
                padding: const EdgeInsets.fromLTRB(14, 8, 14, 6),
                child: Row(
                  children: [
                    // Frosted Brand Pill (matches `CodeXR` pill on top-left of Download.mp4)
                    GestureDetector(
                      onTap: () => _scaffoldKey.currentState?.openDrawer(),
                      child: Container(
                        height: 34,
                        padding: const EdgeInsets.symmetric(horizontal: 11),
                        decoration: BoxDecoration(
                          color: Colors.white.withValues(alpha: 0.78),
                          borderRadius: BorderRadius.circular(999),
                          border: Border.all(color: Colors.white.withValues(alpha: 0.92), width: 1.1),
                          boxShadow: [
                            BoxShadow(
                              color: const Color(0xFF2A2015).withValues(alpha: 0.06),
                              blurRadius: 10,
                              offset: const Offset(0, 3),
                            ),
                          ],
                        ),
                        child: Row(
                          mainAxisSize: MainAxisSize.min,
                          children: [
                            const Icon(Icons.menu_rounded, size: 17, color: AppTheme.obsidian),
                            const SizedBox(width: 6),
                            const Text(
                              'KhoXR',
                              style: TextStyle(
                                fontSize: 13,
                                fontWeight: FontWeight.w800,
                                color: AppTheme.obsidian,
                                letterSpacing: -0.3,
                              ),
                            ),
                            const SizedBox(width: 5),
                            Container(
                              width: 6,
                              height: 6,
                              decoration: const BoxDecoration(
                                color: AppTheme.solarGold,
                                shape: BoxShape.circle,
                              ),
                            ),
                          ],
                        ),
                      ),
                    ),
                    const SizedBox(width: 8),
                    // Overflow-proof right utility & profile cluster
                    Expanded(
                      child: Align(
                        alignment: Alignment.centerRight,
                        child: FittedBox(
                          fit: BoxFit.scaleDown,
                          alignment: Alignment.centerRight,
                          child: Row(
                            mainAxisSize: MainAxisSize.min,
                            children: [
                              ...topActions,
                              const SizedBox(width: 5),
                              GlassCircleButton(
                                size: 34,
                                icon: Icons.auto_awesome_rounded,
                                tooltip: 'Trợ lý AI dữ liệu kho',
                                onTap: () {
                                  Navigator.push(
                                    context,
                                    MaterialPageRoute(
                                      builder: (_) => const AiChatScreen(),
                                    ),
                                  );
                                },
                              ),
                              const SizedBox(width: 5),
                              if (compactServerButton)
                                GlassCircleButton(
                                  size: 34,
                                  icon: Icons.settings_outlined,
                                  tooltip: 'Cài đặt kết nối máy chủ',
                                  onTap: () => ServerConnectionDialog.show(
                                    context,
                                    onConnected: _refreshAllData,
                                  ),
                                )
                              else
                                GestureDetector(
                                  onTap: () => ServerConnectionDialog.show(
                                    context,
                                    onConnected: _refreshAllData,
                                  ),
                                  child: Container(
                                    height: 34,
                                    padding: const EdgeInsets.symmetric(horizontal: 10),
                                    decoration: BoxDecoration(
                                      color: Colors.white.withValues(alpha: 0.76),
                                      borderRadius: BorderRadius.circular(999),
                                      border: Border.all(
                                        color: Colors.white.withValues(alpha: 0.92),
                                      ),
                                    ),
                                    child: const Row(
                                      mainAxisSize: MainAxisSize.min,
                                      children: [
                                        Icon(
                                          Icons.settings_outlined,
                                          size: 14.5,
                                          color: AppTheme.obsidian,
                                        ),
                                        SizedBox(width: 4),
                                        Text(
                                          'Máy chủ',
                                          style: TextStyle(
                                            fontSize: 11.5,
                                            fontWeight: FontWeight.w700,
                                            color: AppTheme.obsidian,
                                          ),
                                        ),
                                      ],
                                    ),
                                  ),
                                ),
                              const SizedBox(width: 5),
                              // User Avatar Initial Circle (matches `[ A ]` circle in top-right of video)
                              GestureDetector(
                                onTap: () => _scaffoldKey.currentState?.openDrawer(),
                                child: Container(
                                  width: 34,
                                  height: 34,
                                  decoration: BoxDecoration(
                                    color: Colors.white.withValues(alpha: 0.85),
                                    shape: BoxShape.circle,
                                    border: Border.all(color: Colors.white, width: 1.2),
                                    boxShadow: [
                                      BoxShadow(
                                        color: const Color(0xFF2A2015).withValues(alpha: 0.08),
                                        blurRadius: 8,
                                        offset: const Offset(0, 2),
                                      ),
                                    ],
                                  ),
                                  child: ClipOval(
                                    child: resolvedAvatar.isNotEmpty
                                        ? Image.network(
                                            resolvedAvatar,
                                            width: 34,
                                            height: 34,
                                            fit: BoxFit.cover,
                                            errorBuilder: (_, _, _) => Center(
                                              child: Text(
                                                initial,
                                                style: const TextStyle(
                                                  fontSize: 13,
                                                  fontWeight: FontWeight.w800,
                                                  color: AppTheme.obsidian,
                                                ),
                                              ),
                                            ),
                                          )
                                        : Center(
                                            child: Text(
                                              initial,
                                              style: const TextStyle(
                                                fontSize: 13,
                                                fontWeight: FontWeight.w800,
                                                color: AppTheme.obsidian,
                                              ),
                                            ),
                                          ),
                                  ),
                                ),
                              ),
                            ],
                          ),
                        ),
                      ),
                    ),
                  ],
                ),
              ),

              // 2. FLOATING CAPSULE NAVIGATION BAR (exact match to top nav in Download.mp4)
              Padding(
                padding: const EdgeInsets.fromLTRB(14, 2, 14, 6),
                child: Align(
                  alignment: Alignment.centerLeft,
                  child: GlassPillTabs<int>(
                    selectedValue: _selectedIndex,
                    onSelected: (idx) => setState(() => _selectedIndex = idx),
                    items: List.generate(
                      _navLabels.length,
                      (i) => GlassTabItem<int>(
                        value: i,
                        label: _navLabels[i],
                      ),
                    ),
                  ),
                ),
              ),

              // 3. ACTIVE SCREEN WITH SMOOTH SPATIAL TRANSITION
              Expanded(
                child: AnimatedSwitcher(
                  duration: const Duration(milliseconds: 240),
                  switchInCurve: Curves.easeOutCubic,
                  switchOutCurve: Curves.easeInCubic,
                  transitionBuilder: (child, animation) {
                    final slide = Tween<Offset>(
                      begin: const Offset(0, 0.02),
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

  Widget _buildGlassDrawer(BuildContext context) {
    return Drawer(
      backgroundColor: Colors.transparent,
      elevation: 0,
      child: ClipRRect(
        borderRadius: const BorderRadius.horizontal(right: Radius.circular(28)),
        child: BackdropFilter(
          filter: ImageFilter.blur(sigmaX: 22, sigmaY: 22),
          child: Container(
            decoration: BoxDecoration(
              gradient: LinearGradient(
                begin: Alignment.topLeft,
                end: Alignment.bottomRight,
                colors: [
                  const Color(0xFFFAF6F0).withValues(alpha: 0.90),
                  const Color(0xFFEAE0D2).withValues(alpha: 0.84),
                ],
              ),
              border: Border(
                right: BorderSide(color: Colors.white.withValues(alpha: 0.85), width: 1.2),
              ),
            ),
            child: SafeArea(
              child: Column(
                children: [
                  // Obsidian Profile Card inside Drawer
                  Padding(
                    padding: const EdgeInsets.fromLTRB(14, 14, 14, 10),
                    child: Consumer(
                      builder: (context, ref, _) {
                        final authState = ref.watch(authProvider);
                        final user = authState.user;
                        final isAdmin = authState.isAdmin;
                        final name = (user?['name'] ?? user?['fullName'] ?? 'Quản Lý Kho').toString();
                        final resolvedAvatar = ApiConstants.resolveImageUrl(
                          user?['pictureUrl']?.toString(),
                        );

                        return GlassCard(
                          variant: GlassCardVariant.obsidian,
                          padding: const EdgeInsets.all(18),
                          onTap: () {
                            Navigator.pop(context);
                            Navigator.push(
                              context,
                              MaterialPageRoute(
                                builder: (_) => const ProfileScreen(),
                              ),
                            );
                          },
                          child: Column(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              Row(
                                children: [
                                  CircleAvatar(
                                    radius: 23,
                                    backgroundColor: AppTheme.solarGold,
                                    backgroundImage: resolvedAvatar.isNotEmpty
                                        ? NetworkImage(resolvedAvatar)
                                        : null,
                                    child: resolvedAvatar.isEmpty
                                        ? Text(
                                            name.isNotEmpty ? name.substring(0, 1).toUpperCase() : 'U',
                                            style: const TextStyle(
                                              fontSize: 20,
                                              fontWeight: FontWeight.w800,
                                              color: AppTheme.obsidian,
                                            ),
                                          )
                                        : null,
                                  ),
                                  const Spacer(),
                                  GlassStatusPill(
                                    label: isAdmin ? 'Admin' : 'Nhân viên',
                                    tone: isAdmin ? GlassPillTone.gold : GlassPillTone.frosted,
                                    icon: isAdmin ? Icons.shield_rounded : Icons.badge_outlined,
                                  ),
                                ],
                              ),
                              const SizedBox(height: 14),
                              Text(
                                name,
                                style: const TextStyle(
                                  color: AppTheme.textOnDark,
                                  fontSize: 17,
                                  fontWeight: FontWeight.w700,
                                ),
                                maxLines: 1,
                                overflow: TextOverflow.ellipsis,
                              ),
                              const SizedBox(height: 2),
                              Row(
                                children: [
                                  Expanded(
                                    child: Text(
                                      (user?['email'] ?? '').toString(),
                                      style: const TextStyle(
                                        color: AppTheme.textOnDarkMuted,
                                        fontSize: 12.5,
                                      ),
                                      maxLines: 1,
                                      overflow: TextOverflow.ellipsis,
                                    ),
                                  ),
                                  const Icon(
                                    Icons.chevron_right_rounded,
                                    color: AppTheme.solarGold,
                                    size: 18,
                                  ),
                                ],
                              ),
                            ],
                          ),
                        );
                      },
                    ),
                  ),

                  // Navigation List
                  Expanded(
                    child: ListView(
                      padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 6),
                      children: [
                        for (int i = 0; i < _navLabels.length; i++)
                          _buildDrawerNavTile(_navIcons[i], _navLabels[i], i),
                        ListTile(
                          dense: true,
                          shape: const StadiumBorder(),
                          leading: const Icon(
                            Icons.person_outline_rounded,
                            size: 20,
                            color: AppTheme.textSecondary,
                          ),
                          title: const Text(
                            'Tài khoản cá nhân',
                            style: TextStyle(
                              fontSize: 14,
                              fontWeight: FontWeight.w600,
                              color: AppTheme.textPrimary,
                            ),
                          ),
                          onTap: () {
                            Navigator.pop(context);
                            Navigator.push(
                              context,
                              MaterialPageRoute(
                                builder: (_) => const ProfileScreen(),
                              ),
                            );
                          },
                        ),
                        ListTile(
                          dense: true,
                          shape: const StadiumBorder(),
                          leading: const Icon(
                            Icons.category_rounded,
                            size: 20,
                            color: AppTheme.textSecondary,
                          ),
                          title: const Text(
                            'Quản lý danh mục',
                            style: TextStyle(
                              fontSize: 14,
                              fontWeight: FontWeight.w600,
                              color: AppTheme.textPrimary,
                            ),
                          ),
                          onTap: () {
                            Navigator.pop(context);
                            Navigator.push(
                              context,
                              MaterialPageRoute(
                                builder: (_) => const CategoryListScreen(),
                              ),
                            );
                          },
                        ),
                        Consumer(
                          builder: (context, ref, _) {
                            final isAdmin = ref.watch(authProvider).isAdmin;
                            if (!isAdmin) return const SizedBox.shrink();
                            return Column(
                              children: [
                                const Padding(
                                  padding: EdgeInsets.symmetric(vertical: 8),
                                  child: Divider(),
                                ),
                                ListTile(
                                  dense: true,
                                  shape: const StadiumBorder(),
                                  leading: Container(
                                    width: 32,
                                    height: 32,
                                    decoration: const BoxDecoration(
                                      color: AppTheme.solarGoldSoft,
                                      shape: BoxShape.circle,
                                    ),
                                    child: const Icon(
                                      Icons.manage_accounts_rounded,
                                      color: AppTheme.obsidian,
                                      size: 18,
                                    ),
                                  ),
                                  title: const Text(
                                    'Quản lý nhân viên',
                                    style: TextStyle(
                                      fontWeight: FontWeight.w700,
                                      fontSize: 14,
                                      color: AppTheme.textPrimary,
                                    ),
                                  ),
                                  onTap: () {
                                    Navigator.pop(context);
                                    Navigator.push(
                                      context,
                                      MaterialPageRoute(
                                        builder: (_) => const UserManagementScreen(),
                                      ),
                                    );
                                  },
                                ),
                              ],
                            );
                          },
                        ),
                      ],
                    ),
                  ),

                  const Divider(height: 1),
                  Padding(
                    padding: const EdgeInsets.fromLTRB(14, 8, 14, 0),
                    child: ListTile(
                      dense: true,
                      shape: const StadiumBorder(),
                      leading: Container(
                        width: 32,
                        height: 32,
                        decoration: const BoxDecoration(
                          color: AppTheme.obsidian,
                          shape: BoxShape.circle,
                        ),
                        child: const Icon(
                          Icons.auto_awesome_rounded,
                          color: AppTheme.solarGold,
                          size: 17,
                        ),
                      ),
                      title: const Text(
                        'Trợ lý AI & Quản lý API',
                        style: TextStyle(
                          fontWeight: FontWeight.w700,
                          fontSize: 13,
                          color: AppTheme.textPrimary,
                        ),
                      ),
                      onTap: () {
                        Navigator.pop(context);
                        Navigator.push(
                          context,
                          MaterialPageRoute(
                            builder: (_) => const AiChatScreen(),
                          ),
                        );
                      },
                    ),
                  ),
                  Padding(
                    padding: const EdgeInsets.fromLTRB(14, 4, 14, 4),
                    child: ListTile(
                      dense: true,
                      shape: const StadiumBorder(),
                      leading: Container(
                        width: 32,
                        height: 32,
                        decoration: BoxDecoration(
                          color: Colors.white.withValues(alpha: 0.8),
                          shape: BoxShape.circle,
                        ),
                        child: const Icon(
                          Icons.settings_ethernet_rounded,
                          color: AppTheme.obsidian,
                          size: 17,
                        ),
                      ),
                      title: const Text(
                        'Kết nối máy chủ (USB / Wi-Fi)',
                        style: TextStyle(
                          fontWeight: FontWeight.w600,
                          fontSize: 13,
                          color: AppTheme.textPrimary,
                        ),
                      ),
                      onTap: () {
                        Navigator.pop(context);
                        ServerConnectionDialog.show(
                          context,
                          onConnected: _refreshAllData,
                        );
                      },
                    ),
                  ),
                  Padding(
                    padding: const EdgeInsets.fromLTRB(14, 0, 14, 12),
                    child: ListTile(
                      dense: true,
                      shape: const StadiumBorder(),
                      leading: Container(
                        width: 32,
                        height: 32,
                        decoration: const BoxDecoration(
                          color: AppTheme.errorLight,
                          shape: BoxShape.circle,
                        ),
                        child: const Icon(
                          Icons.logout_rounded,
                          color: AppTheme.error,
                          size: 17,
                        ),
                      ),
                      title: const Text(
                        'Đăng xuất tài khoản',
                        style: TextStyle(
                          fontWeight: FontWeight.w700,
                          fontSize: 13.5,
                          color: AppTheme.error,
                        ),
                      ),
                      onTap: () {
                        final hasBiometric = ref.read(authProvider).isBiometricEnabled;
                        showDialog(
                          context: context,
                          builder: (ctx) => AlertDialog(
                            title: const Text('Xác nhận đăng xuất'),
                            content: Text(
                              hasBiometric
                                  ? 'Bạn muốn giữ tài khoản trên thiết bị để mở khóa nhanh bằng vân tay lần sau, hay xóa hoàn toàn khỏi máy?'
                                  : 'Bạn có chắc chắn muốn đăng xuất khỏi tài khoản không?',
                            ),
                            actions: [
                              TextButton(
                                onPressed: () => Navigator.pop(ctx),
                                child: const Text('Hủy'),
                              ),
                              if (hasBiometric)
                                TextButton(
                                  onPressed: () {
                                    Navigator.pop(ctx);
                                    ref.read(authProvider.notifier).logout(forgetBiometric: true);
                                  },
                                  child: const Text(
                                    'Xóa cả vân tay',
                                    style: TextStyle(color: AppTheme.error),
                                  ),
                                ),
                              ElevatedButton(
                                style: ElevatedButton.styleFrom(
                                  backgroundColor: AppTheme.error,
                                  foregroundColor: Colors.white,
                                ),
                                onPressed: () {
                                  Navigator.pop(ctx);
                                  ref.read(authProvider.notifier).logout();
                                },
                                child: Text(hasBiometric ? 'Đăng xuất (Giữ vân tay)' : 'Đăng xuất'),
                              ),
                            ],
                          ),
                        );
                      },
                    ),
                  ),
                ],
              ),
            ),
          ),
        ),
      ),
    );
  }

  Widget _buildDrawerNavTile(IconData icon, String title, int index) {
    final isSelected = _selectedIndex == index;
    return Padding(
      padding: const EdgeInsets.only(bottom: 4),
      child: Material(
        color: isSelected ? AppTheme.obsidian : Colors.transparent,
        shape: const StadiumBorder(),
        child: ListTile(
          dense: true,
          shape: const StadiumBorder(),
          leading: Icon(
            icon,
            size: 20,
            color: isSelected ? AppTheme.solarGold : AppTheme.textSecondary,
          ),
          title: Text(
            title,
            style: TextStyle(
              fontSize: 14,
              fontWeight: isSelected ? FontWeight.w700 : FontWeight.w600,
              color: isSelected ? AppTheme.textOnDark : AppTheme.textPrimary,
            ),
          ),
          onTap: () => _onDrawerItemTapped(index),
        ),
      ),
    );
  }
}
