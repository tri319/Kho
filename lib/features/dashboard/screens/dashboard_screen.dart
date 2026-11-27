 import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:intl/intl.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/barcode_scanner_screen.dart';
import '../../../core/widgets/common_error_widget.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../../auth/providers/auth_provider.dart';
import '../../inventory/screens/add_transaction_screen.dart';
import '../../orders/providers/order_provider.dart';
import '../../orders/screens/create_order_screen.dart';
import '../../orders/screens/order_detail_screen.dart';
import '../../products/providers/product_provider.dart';

class DashboardScreen extends ConsumerWidget {
  final void Function(int tabIndex)? onNavigateTab;

  const DashboardScreen({super.key, this.onNavigateTab});

  String _formatHeaderDate(DateTime dt) {
    const weekdays = [
      'Thứ Hai',
      'Thứ Ba',
      'Thứ Tư',
      'Thứ Năm',
      'Thứ Sáu',
      'Thứ Bảy',
      'Chủ Nhật',
    ];
    final weekday = weekdays[(dt.weekday - 1) % 7];
    final day = dt.day.toString().padLeft(2, '0');
    final month = dt.month.toString().padLeft(2, '0');
    return '$weekday, $day/$month/${dt.year}';
  }

  String _formatCompactVnd(double amount) {
    if (amount >= 1000000000) {
      return '${(amount / 1000000000).toStringAsFixed(1)} tỷ';
    }
    if (amount >= 1000000) {
      return '${(amount / 1000000).toStringAsFixed(1)}tr';
    }
    if (amount >= 1000) {
      return '${(amount / 1000).toStringAsFixed(0)}k';
    }
    return '${amount.toStringAsFixed(0)}đ';
  }

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final asyncProducts = ref.watch(productListProvider);
    final asyncOrders = ref.watch(orderListProvider);
    final authState = ref.watch(authProvider);

    int totalProducts = 0;
    int lowStock = 0;
    int expiringCount = 0;
    int pendingOrders = 0;
    int completedOrders = 0;
    double revenue = 0.0;
    double totalPaid = 0.0;
    double totalBilled = 0.0;

    // 6-day velocity buckets for the signature capsule chart
    final now = DateTime.now();
    final List<double> last6Buckets = List.filled(6, 0.0);
    final List<String> bucketLabels = List.generate(6, (i) {
      final d = now.subtract(Duration(days: 5 - i));
      return '${d.day}/${d.month}';
    });

    asyncProducts.whenData((products) {
      totalProducts = products.length;
      lowStock = products.where((p) => p.stockQuantity <= p.minStockLevel).length;
      expiringCount = products.where((p) => p.isExpired || p.isExpiringSoon).length;
    });

    asyncOrders.whenData((orders) {
      pendingOrders = orders.where((o) => o.status == 'PENDING').length;
      completedOrders = orders.where((o) => o.status == 'COMPLETED').length;
      for (final o in orders) {
        if (o.status != 'CANCELLED') {
          totalBilled += o.totalAmount;
          totalPaid += o.paidAmount;
        }
        if (o.status == 'COMPLETED') {
          revenue += o.totalAmount;
        }
        try {
          final dt = DateTime.parse(o.orderDate).toLocal();
          final diff = DateTime(now.year, now.month, now.day)
              .difference(DateTime(dt.year, dt.month, dt.day))
              .inDays;
          if (diff >= 0 && diff < 6 && o.status != 'CANCELLED') {
            last6Buckets[5 - diff] += o.totalAmount;
          }
        } catch (_) {}
      }
    });

    final currencyFormat = NumberFormat('#,###', 'vi_VN');
    final greeting = now.hour < 12
        ? 'Chào buổi sáng'
        : (now.hour < 18 ? 'Chào buổi chiều' : 'Chào buổi tối');
    final userName =
        (authState.user?['fullName'] ?? authState.user?['name'] ?? 'Quản lý').toString();

    final safeStockCount = (totalProducts - lowStock).clamp(0, 999999);
    final stockHealthRatio =
        totalProducts > 0 ? (safeStockCount / totalProducts).clamp(0.0, 1.0) : 1.0;
    final paidRatio = totalBilled > 0 ? (totalPaid / totalBilled).clamp(0.0, 1.0) : 1.0;
    final orderDoneRatio = (completedOrders + pendingOrders) > 0
        ? (completedOrders / (completedOrders + pendingOrders)).clamp(0.0, 1.0)
        : 1.0;

    return RefreshIndicator(
      color: AppTheme.obsidian,
      backgroundColor: AppTheme.warmSurface,
      onRefresh: () async {
        ref.invalidate(productListProvider);
        ref.invalidate(orderListProvider);
      },
      child: SingleChildScrollView(
        physics: const AlwaysScrollableScrollPhysics(),
        padding: const EdgeInsets.fromLTRB(14, 6, 14, 28),
        child: GlassAppear(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              // 1. EDITORIAL HEADER + GOLD/OBSIDIAN CTA (Matches `Welcome in, CodeXR` + `[ (+) New CRM Deal ]`)
              Row(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Expanded(
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(
                          '$greeting, $userName',
                          style: const TextStyle(
                            fontSize: 22,
                            fontWeight: FontWeight.w700,
                            color: AppTheme.textPrimary,
                            letterSpacing: -0.6,
                            height: 1.15,
                          ),
                          maxLines: 2,
                          overflow: TextOverflow.ellipsis,
                        ),
                        const SizedBox(height: 3),
                        Text(
                          _formatHeaderDate(now),
                          style: const TextStyle(
                            fontSize: 12.5,
                            color: AppTheme.textSecondary,
                            fontWeight: FontWeight.w500,
                          ),
                        ),
                      ],
                    ),
                  ),
                  const SizedBox(width: 10),
                  GlassGoldActionButton(
                    label: 'Bán hàng',
                    icon: Icons.add_rounded,
                    compact: true,
                    onTap: () {
                      Navigator.push(
                        context,
                        MaterialPageRoute(builder: (_) => const CreateOrderScreen()),
                      );
                    },
                  ),
                ],
              ),

              const SizedBox(height: 16),

              // 2. LARGE EDITORIAL KPI STRIP (Matches `• 1,228   • 87   • $306k` in frame_1400.png)
              GlassCard(
                padding: const EdgeInsets.fromLTRB(16, 14, 16, 14),
                child: Column(
                  children: [
                    Row(
                      children: [
                        Expanded(
                          child: _buildTopHeadlineStat(
                            dotColor: AppTheme.success,
                            value: '$totalProducts',
                            label: 'DANH MỤC SP',
                            onTap: () => onNavigateTab?.call(1),
                          ),
                        ),
                        Container(width: 1, height: 34, color: AppTheme.warmDivider),
                        Expanded(
                          child: _buildTopHeadlineStat(
                            dotColor: AppTheme.solarGold,
                            value: '$pendingOrders',
                            label: 'ĐƠN CHỜ XỬ LÝ',
                            onTap: () => onNavigateTab?.call(3),
                          ),
                        ),
                        Container(width: 1, height: 34, color: AppTheme.warmDivider),
                        Expanded(
                          child: _buildTopHeadlineStat(
                            dotColor: AppTheme.obsidian,
                            value: _formatCompactVnd(revenue),
                            label: 'DOANH THU',
                            onTap: () => onNavigateTab?.call(6),
                          ),
                        ),
                      ],
                    ),
                    const SizedBox(height: 14),
                    // Segmented Pill Progress Bar (Matches `[28% Obsidian] [22% Gold] [38% Glass]` in frame_1400.png)
                    _buildSegmentedOverviewBar(
                      donePercent: (orderDoneRatio * 100).round(),
                      safeStockPercent: (stockHealthRatio * 100).round(),
                      paidPercent: (paidRatio * 100).round(),
                    ),
                  ],
                ),
              ),

              const SizedBox(height: 14),

              // 3. PIPELINE / REVENUE VELOCITY CAPSULE BAR CARD (Matches `PIPELINE STAGES $395,920` in frame_1400.png)
              GlassCard(
                onTap: () => onNavigateTab?.call(6),
                padding: const EdgeInsets.all(18),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Row(
                      children: [
                        const Expanded(
                          child: Text(
                            'DOANH THU HOÀN TẤT',
                            style: TextStyle(
                              fontSize: 11,
                              fontWeight: FontWeight.w700,
                              letterSpacing: 0.7,
                              color: AppTheme.textSecondary,
                            ),
                          ),
                        ),
                        GlassStatusPill(
                          label: '$completedOrders đơn hoàn tất',
                          tone: GlassPillTone.mint,
                          icon: Icons.trending_up_rounded,
                        ),
                      ],
                    ),
                    const SizedBox(height: 4),
                    FittedBox(
                      fit: BoxFit.scaleDown,
                      alignment: Alignment.centerLeft,
                      child: Text(
                        '${currencyFormat.format(revenue)}đ',
                        style: const TextStyle(
                          fontSize: 27,
                          fontWeight: FontWeight.w800,
                          color: AppTheme.textPrimary,
                          letterSpacing: -0.8,
                        ),
                      ),
                    ),
                    const SizedBox(height: 16),
                    _buildCapsuleBarChart(last6Buckets, bucketLabels),
                    const SizedBox(height: 14),
                    // Inner Milky Sub-card (Matches `Closed Won ... [$112k]` pill at bottom of Pipeline card)
                    GlassCard(
                      variant: GlassCardVariant.milky,
                      borderRadius: 16,
                      padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 10),
                      child: Row(
                        children: [
                          Expanded(
                            child: Column(
                              crossAxisAlignment: CrossAxisAlignment.start,
                              children: [
                                const Text(
                                  'Tình trạng tồn kho & hạn dùng',
                                  style: TextStyle(
                                    fontSize: 12.5,
                                    fontWeight: FontWeight.w700,
                                    color: AppTheme.textPrimary,
                                  ),
                                  maxLines: 1,
                                  overflow: TextOverflow.ellipsis,
                                ),
                                Text(
                                  lowStock > 0
                                      ? '$lowStock mặt hàng chạm mức tối thiểu • $expiringCount cận/quá hạn'
                                      : 'Toàn bộ danh mục đang ở ngưỡng an toàn',
                                  style: const TextStyle(
                                    fontSize: 11,
                                    color: AppTheme.textSecondary,
                                  ),
                                  maxLines: 1,
                                  overflow: TextOverflow.ellipsis,
                                ),
                              ],
                            ),
                          ),
                          const SizedBox(width: 8),
                          GlassStatusPill(
                            label: lowStock > 0 ? '$lowStock cần nhập' : 'Ổn định',
                            tone: lowStock > 0 ? GlassPillTone.gold : GlassPillTone.obsidian,
                          ),
                        ],
                      ),
                    ),
                  ],
                ),
              ),

              const SizedBox(height: 14),

              // 4. TWO-COLUMN BENTO ROW: RADIAL GAUGE + STOCK CONVERSION
              Row(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  // Left: Radial Gauge Card (Matches `Sales Dialer 02:35` in frame_1400.png)
                  Expanded(
                    child: GlassCard(
                      onTap: () => onNavigateTab?.call(3),
                      padding: const EdgeInsets.all(15),
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Row(
                            children: [
                              const Expanded(
                                child: Text(
                                  'Tỷ lệ Thu tiền',
                                  style: TextStyle(
                                    fontSize: 13.5,
                                    fontWeight: FontWeight.w700,
                                    color: AppTheme.textPrimary,
                                  ),
                                  maxLines: 1,
                                  overflow: TextOverflow.ellipsis,
                                ),
                              ),
                              Container(
                                width: 24,
                                height: 24,
                                decoration: BoxDecoration(
                                  color: Colors.white.withValues(alpha: 0.8),
                                  shape: BoxShape.circle,
                                ),
                                child: const Icon(
                                  Icons.north_east_rounded,
                                  size: 13,
                                  color: AppTheme.obsidian,
                                ),
                              ),
                            ],
                          ),
                          const SizedBox(height: 12),
                          Center(
                            child: GlassRadialGauge(
                              size: 108,
                              progress: paidRatio,
                              centerTitle: '${(paidRatio * 100).round()}%',
                              centerSubtitle: 'ĐÃ THANH TOÁN',
                            ),
                          ),
                          const SizedBox(height: 10),
                          Center(
                            child: Text(
                              'Đã thu ${_formatCompactVnd(totalPaid)}',
                              style: const TextStyle(
                                fontSize: 11.5,
                                fontWeight: FontWeight.w600,
                                color: AppTheme.textSecondary,
                              ),
                              maxLines: 1,
                              overflow: TextOverflow.ellipsis,
                            ),
                          ),
                        ],
                      ),
                    ),
                  ),
                  const SizedBox(width: 12),
                  // Right: Stock Health Card (Matches `Win Conversion 60%` in frame_1400.png)
                  Expanded(
                    child: GlassCard(
                      onTap: () => onNavigateTab?.call(1),
                      padding: const EdgeInsets.all(15),
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Row(
                            children: [
                              const Expanded(
                                child: Text(
                                  'Sức khỏe Kho',
                                  style: TextStyle(
                                    fontSize: 13.5,
                                    fontWeight: FontWeight.w700,
                                    color: AppTheme.textPrimary,
                                  ),
                                  maxLines: 1,
                                  overflow: TextOverflow.ellipsis,
                                ),
                              ),
                              Text(
                                '${(stockHealthRatio * 100).round()}%',
                                style: const TextStyle(
                                  fontSize: 18,
                                  fontWeight: FontWeight.w800,
                                  color: AppTheme.textPrimary,
                                ),
                              ),
                            ],
                          ),
                          const SizedBox(height: 12),
                          _buildMiniConversionBar(
                            label: 'Đủ tồn kho',
                            valueText: '$safeStockCount SP',
                            tone: GlassPillTone.gold,
                          ),
                          const SizedBox(height: 8),
                          _buildMiniConversionBar(
                            label: 'Tồn kho thấp',
                            valueText: '$lowStock SP',
                            tone: GlassPillTone.obsidian,
                          ),
                          const SizedBox(height: 8),
                          _buildMiniConversionBar(
                            label: 'Cận / Quá hạn',
                            valueText: '$expiringCount SP',
                            tone: expiringCount > 0 ? GlassPillTone.coral : GlassPillTone.frosted,
                          ),
                        ],
                      ),
                    ),
                  ),
                ],
              ),

              const SizedBox(height: 14),

              // 5. SIGNATURE OBSIDIAN DARK CARD: QUICK WAREHOUSE TASKS (Matches `CRM Deal Tasks` dark card in frame_1400.png!)
              GlassCard(
                variant: GlassCardVariant.obsidian,
                padding: const EdgeInsets.all(18),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Row(
                      mainAxisAlignment: MainAxisAlignment.spaceBetween,
                      children: [
                        const Expanded(
                          child: Text(
                            'Thao tác nhanh & Tác vụ Kho',
                            style: TextStyle(
                              color: AppTheme.textOnDark,
                              fontSize: 15.5,
                              fontWeight: FontWeight.w700,
                            ),
                            maxLines: 1,
                            overflow: TextOverflow.ellipsis,
                          ),
                        ),
                        Container(
                          padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 4),
                          decoration: BoxDecoration(
                            color: Colors.white.withValues(alpha: 0.1),
                            borderRadius: BorderRadius.circular(999),
                          ),
                          child: const Text(
                            '4 nghiệp vụ',
                            style: TextStyle(
                              color: AppTheme.solarGold,
                              fontSize: 11.5,
                              fontWeight: FontWeight.w700,
                            ),
                          ),
                        ),
                      ],
                    ),
                    const SizedBox(height: 14),
                    _buildDarkTaskItem(
                      title: 'Tạo đơn Bán hàng & Xuất hóa đơn',
                      subtitle: pendingOrders > 0
                          ? 'Đang có $pendingOrders đơn chờ xử lý xuất kho'
                          : 'Tạo đơn mới, trừ tồn kho & theo dõi công nợ',
                      icon: Icons.shopping_cart_checkout_rounded,
                      highlightGold: true,
                      onTap: () {
                        Navigator.push(
                          context,
                          MaterialPageRoute(builder: (_) => const CreateOrderScreen()),
                        );
                      },
                    ),
                    _buildDarkTaskDivider(),
                    _buildDarkTaskItem(
                      title: 'Lập phiếu Nhập kho hàng hóa',
                      subtitle: lowStock > 0
                          ? 'Cảnh báo: $lowStock mặt hàng cần nhập bổ sung ngay'
                          : 'Nhập hàng từ nhà cung cấp vào kho',
                      icon: Icons.south_west_rounded,
                      highlightGold: lowStock > 0,
                      onTap: () {
                        Navigator.push(
                          context,
                          MaterialPageRoute(builder: (_) => const AddTransactionScreen(type: 'IN')),
                        );
                      },
                    ),
                    _buildDarkTaskDivider(),
                    _buildDarkTaskItem(
                      title: 'Quét mã vạch Barcode / QR Code',
                      subtitle: 'Tra cứu nhanh mã SKU hoặc kiểm tra thông tin hàng',
                      icon: Icons.qr_code_scanner_rounded,
                      highlightGold: false,
                      onTap: () async {
                        await Navigator.push<String>(
                          context,
                          MaterialPageRoute(
                            builder: (_) => const BarcodeScannerScreen(
                              title: 'Quét Barcode Sản phẩm',
                            ),
                          ),
                        );
                      },
                    ),
                    _buildDarkTaskDivider(),
                    _buildDarkTaskItem(
                      title: 'Kiểm kê & Cân đối tồn kho thực tế',
                      subtitle: 'Điều chỉnh chênh lệch sổ sách và kho bãi',
                      icon: Icons.fact_check_outlined,
                      highlightGold: false,
                      onTap: () {
                        Navigator.push(
                          context,
                          MaterialPageRoute(
                            builder: (_) => const AddTransactionScreen(type: 'ADJUST'),
                          ),
                        );
                      },
                    ),
                  ],
                ),
              ),

              const SizedBox(height: 18),

              // 6. RECENT ORDERS SECTION
              Row(
                mainAxisAlignment: MainAxisAlignment.spaceBetween,
                children: [
                  const Text(
                    'Đơn hàng gần đây',
                    style: TextStyle(
                      fontSize: 16,
                      fontWeight: FontWeight.w700,
                      color: AppTheme.textPrimary,
                      letterSpacing: -0.3,
                    ),
                  ),
                  GestureDetector(
                    onTap: () => onNavigateTab?.call(3),
                    child: Container(
                      padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 6),
                      decoration: BoxDecoration(
                        color: Colors.white.withValues(alpha: 0.72),
                        borderRadius: BorderRadius.circular(999),
                        border: Border.all(color: Colors.white),
                      ),
                      child: const Row(
                        mainAxisSize: MainAxisSize.min,
                        children: [
                          Text(
                            'Xem tất cả',
                            style: TextStyle(
                              fontSize: 12,
                              fontWeight: FontWeight.w700,
                              color: AppTheme.obsidian,
                            ),
                          ),
                          SizedBox(width: 4),
                          Icon(Icons.arrow_forward_rounded, size: 13, color: AppTheme.obsidian),
                        ],
                      ),
                    ),
                  ),
                ],
              ),
              const SizedBox(height: 10),

              asyncOrders.when(
                loading: () => const Padding(
                  padding: EdgeInsets.all(28.0),
                  child: Center(child: CircularProgressIndicator()),
                ),
                error: (err, _) => CommonErrorWidget(
                  error: err,
                  onRetry: () => ref.invalidate(orderListProvider),
                ),
                data: (orders) {
                  if (orders.isEmpty) {
                    return GlassCard(
                      padding: const EdgeInsets.all(28),
                      child: const Center(
                        child: Column(
                          children: [
                            Icon(Icons.receipt_long_outlined, size: 42, color: AppTheme.textTertiary),
                            SizedBox(height: 8),
                            Text(
                              'Chưa có đơn hàng nào',
                              style: TextStyle(
                                fontWeight: FontWeight.w600,
                                color: AppTheme.textSecondary,
                              ),
                            ),
                          ],
                        ),
                      ),
                    );
                  }

                  final recentOrders = List.of(orders)
                    ..sort((a, b) => (b.id ?? 0).compareTo(a.id ?? 0));
                  final displayOrders = recentOrders.take(5).toList();

                  return ListView.separated(
                    shrinkWrap: true,
                    physics: const NeverScrollableScrollPhysics(),
                    itemCount: displayOrders.length,
                    separatorBuilder: (_, _) => const SizedBox(height: 10),
                    itemBuilder: (context, index) {
                      final order = displayOrders[index];

                      GlassPillTone pillTone;
                      String statusText;
                      if (order.status == 'COMPLETED') {
                        pillTone = GlassPillTone.mint;
                        statusText = 'Hoàn thành';
                      } else if (order.status == 'PENDING') {
                        pillTone = GlassPillTone.gold;
                        statusText = 'Chờ xử lý';
                      } else {
                        pillTone = GlassPillTone.coral;
                        statusText = 'Đã hủy';
                      }

                      return GlassCard(
                        padding: const EdgeInsets.symmetric(horizontal: 15, vertical: 13),
                        onTap: () {
                          Navigator.push(
                            context,
                            MaterialPageRoute(
                              builder: (_) => OrderDetailScreen(order: order),
                            ),
                          );
                        },
                        child: Row(
                          children: [
                            Container(
                              width: 42,
                              height: 42,
                              decoration: BoxDecoration(
                                color: AppTheme.obsidian,
                                borderRadius: BorderRadius.circular(13),
                              ),
                              child: const Icon(
                                Icons.receipt_long_rounded,
                                color: AppTheme.solarGold,
                                size: 20,
                              ),
                            ),
                            const SizedBox(width: 12),
                            Expanded(
                              child: Column(
                                crossAxisAlignment: CrossAxisAlignment.start,
                                children: [
                                  Row(
                                    children: [
                                      Flexible(
                                        child: Text(
                                          'Đơn #${order.id}',
                                          style: const TextStyle(
                                            fontWeight: FontWeight.w700,
                                            fontSize: 14.5,
                                            color: AppTheme.textPrimary,
                                          ),
                                          maxLines: 1,
                                          overflow: TextOverflow.ellipsis,
                                        ),
                                      ),
                                      const SizedBox(width: 8),
                                      GlassStatusPill(label: statusText, tone: pillTone),
                                    ],
                                  ),
                                  const SizedBox(height: 3),
                                  Text(
                                    order.customerName ?? 'Khách #${order.customerId}',
                                    style: const TextStyle(
                                      color: AppTheme.textSecondary,
                                      fontSize: 12.5,
                                    ),
                                    maxLines: 1,
                                    overflow: TextOverflow.ellipsis,
                                  ),
                                ],
                              ),
                            ),
                            const SizedBox(width: 8),
                            Column(
                              crossAxisAlignment: CrossAxisAlignment.end,
                              children: [
                                Text(
                                  '${currencyFormat.format(order.totalAmount)}đ',
                                  style: const TextStyle(
                                    fontWeight: FontWeight.w800,
                                    fontSize: 14.5,
                                    color: AppTheme.textPrimary,
                                  ),
                                ),
                                const SizedBox(height: 3),
                                Text(
                                  order.orderDate.split('T').first,
                                  style: const TextStyle(
                                    color: AppTheme.textTertiary,
                                    fontSize: 11,
                                  ),
                                ),
                              ],
                            ),
                          ],
                        ),
                      );
                    },
                  );
                },
              ),
            ],
          ),
        ),
      ),
    );
  }

  Widget _buildTopHeadlineStat({
    required Color dotColor,
    required String value,
    required String label,
    VoidCallback? onTap,
  }) {
    return InkWell(
      borderRadius: BorderRadius.circular(12),
      onTap: onTap,
      child: Padding(
        padding: const EdgeInsets.symmetric(horizontal: 6, vertical: 2),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Row(
              children: [
                Container(
                  width: 7,
                  height: 7,
                  decoration: BoxDecoration(color: dotColor, shape: BoxShape.circle),
                ),
                const SizedBox(width: 6),
                Expanded(
                  child: FittedBox(
                    fit: BoxFit.scaleDown,
                    alignment: Alignment.centerLeft,
                    child: Text(
                      value,
                      style: const TextStyle(
                        fontSize: 22,
                        fontWeight: FontWeight.w700,
                        color: AppTheme.textPrimary,
                        letterSpacing: -0.6,
                      ),
                    ),
                  ),
                ),
              ],
            ),
            const SizedBox(height: 2),
            Text(
              label,
              style: const TextStyle(
                fontSize: 9.5,
                fontWeight: FontWeight.w700,
                letterSpacing: 0.4,
                color: AppTheme.textSecondary,
              ),
              maxLines: 1,
              overflow: TextOverflow.ellipsis,
            ),
          ],
        ),
      ),
    );
  }

  Widget _buildSegmentedOverviewBar({
    required int donePercent,
    required int safeStockPercent,
    required int paidPercent,
  }) {
    return Column(
      children: [
        const Row(
          children: [
            Expanded(
              flex: 3,
              child: Text(
                'Đơn hoàn tất',
                style: TextStyle(fontSize: 10, color: AppTheme.textSecondary, fontWeight: FontWeight.w600),
                maxLines: 1,
                overflow: TextOverflow.ellipsis,
              ),
            ),
            SizedBox(width: 6),
            Expanded(
              flex: 3,
              child: Text(
                'Kho an toàn',
                style: TextStyle(fontSize: 10, color: AppTheme.textSecondary, fontWeight: FontWeight.w600),
                maxLines: 1,
                overflow: TextOverflow.ellipsis,
              ),
            ),
            SizedBox(width: 6),
            Expanded(
              flex: 4,
              child: Text(
                'Tỷ lệ thu tiền',
                style: TextStyle(fontSize: 10, color: AppTheme.textSecondary, fontWeight: FontWeight.w600),
                maxLines: 1,
                overflow: TextOverflow.ellipsis,
              ),
            ),
          ],
        ),
        const SizedBox(height: 5),
        Row(
          children: [
            Expanded(
              flex: 3,
              child: Container(
                height: 26,
                padding: const EdgeInsets.symmetric(horizontal: 10),
                alignment: Alignment.centerLeft,
                decoration: BoxDecoration(
                  color: AppTheme.obsidian,
                  borderRadius: BorderRadius.circular(999),
                ),
                child: Text(
                  '$donePercent%',
                  style: const TextStyle(
                    fontSize: 11,
                    fontWeight: FontWeight.w700,
                    color: AppTheme.textOnDark,
                  ),
                ),
              ),
            ),
            const SizedBox(width: 6),
            Expanded(
              flex: 3,
              child: Container(
                height: 26,
                padding: const EdgeInsets.symmetric(horizontal: 10),
                alignment: Alignment.centerLeft,
                decoration: BoxDecoration(
                  color: AppTheme.solarGold,
                  borderRadius: BorderRadius.circular(999),
                ),
                child: Text(
                  '$safeStockPercent%',
                  style: const TextStyle(
                    fontSize: 11,
                    fontWeight: FontWeight.w800,
                    color: AppTheme.obsidian,
                  ),
                ),
              ),
            ),
            const SizedBox(width: 6),
            Expanded(
              flex: 4,
              child: Container(
                height: 26,
                padding: const EdgeInsets.symmetric(horizontal: 10),
                alignment: Alignment.centerLeft,
                decoration: BoxDecoration(
                  color: Colors.white.withValues(alpha: 0.78),
                  borderRadius: BorderRadius.circular(999),
                  border: Border.all(color: Colors.white),
                ),
                child: Text(
                  '$paidPercent% thanh toán',
                  style: const TextStyle(
                    fontSize: 11,
                    fontWeight: FontWeight.w700,
                    color: AppTheme.textPrimary,
                  ),
                  maxLines: 1,
                  overflow: TextOverflow.ellipsis,
                ),
              ),
            ),
          ],
        ),
      ],
    );
  }

  Widget _buildCapsuleBarChart(List<double> values, List<String> labels) {
    double maxVal = 0;
    int maxIdx = values.length - 1;
    for (int i = 0; i < values.length; i++) {
      if (values[i] >= maxVal) {
        maxVal = values[i];
        maxIdx = i;
      }
    }

    // Fallback visual heights if all 6 days are 0 so the capsule chart still looks sleek
    final hasData = maxVal > 0;
    const fallbackRatios = [0.42, 0.56, 0.48, 0.72, 0.62, 0.92];

    return SizedBox(
      height: 116,
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.end,
        children: List.generate(values.length, (i) {
          final isHighlight = i == maxIdx;
          final ratio = hasData
              ? (values[i] / maxVal).clamp(0.18, 1.0)
              : fallbackRatios[i % fallbackRatios.length];

          return Expanded(
            child: Column(
              mainAxisAlignment: MainAxisAlignment.end,
              children: [
                if (isHighlight && hasData)
                  Container(
                    margin: const EdgeInsets.only(bottom: 4),
                    padding: const EdgeInsets.symmetric(horizontal: 6, vertical: 2),
                    decoration: BoxDecoration(
                      color: AppTheme.solarGold,
                      borderRadius: BorderRadius.circular(999),
                    ),
                    child: FittedBox(
                      fit: BoxFit.scaleDown,
                      child: Text(
                        _formatCompactVnd(values[i]),
                        style: const TextStyle(
                          fontSize: 9.5,
                          fontWeight: FontWeight.w800,
                          color: AppTheme.obsidian,
                        ),
                      ),
                    ),
                  )
                else
                  const SizedBox(height: 18),
                Container(
                  width: 18,
                  height: 70 * ratio,
                  decoration: BoxDecoration(
                    gradient: isHighlight
                        ? const LinearGradient(
                            begin: Alignment.topCenter,
                            end: Alignment.bottomCenter,
                            colors: [Color(0xFFF9DE5B), Color(0xFFE5B81B)],
                          )
                        : const LinearGradient(
                            begin: Alignment.topCenter,
                            end: Alignment.bottomCenter,
                            colors: [Color(0xFF383531), Color(0xFF1F1E1C)],
                          ),
                    borderRadius: BorderRadius.circular(999),
                    boxShadow: isHighlight
                        ? [
                            BoxShadow(
                              color: AppTheme.solarGold.withValues(alpha: 0.45),
                              blurRadius: 12,
                              offset: const Offset(0, 4),
                            ),
                          ]
                        : null,
                  ),
                ),
                const SizedBox(height: 6),
                Text(
                  labels[i],
                  style: TextStyle(
                    fontSize: 10,
                    fontWeight: isHighlight ? FontWeight.w800 : FontWeight.w500,
                    color: isHighlight ? AppTheme.textPrimary : AppTheme.textSecondary,
                  ),
                  maxLines: 1,
                  overflow: TextOverflow.ellipsis,
                ),
              ],
            ),
          );
        }),
      ),
    );
  }

  Widget _buildMiniConversionBar({
    required String label,
    required String valueText,
    required GlassPillTone tone,
  }) {
    Color bg;
    Color fg;
    if (tone == GlassPillTone.gold) {
      bg = AppTheme.solarGold;
      fg = AppTheme.obsidian;
    } else if (tone == GlassPillTone.obsidian) {
      bg = AppTheme.obsidian;
      fg = AppTheme.textOnDark;
    } else if (tone == GlassPillTone.coral) {
      bg = AppTheme.errorLight;
      fg = AppTheme.error;
    } else {
      bg = Colors.white.withValues(alpha: 0.78);
      fg = AppTheme.textPrimary;
    }

    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 7),
      decoration: BoxDecoration(
        color: bg,
        borderRadius: BorderRadius.circular(11),
      ),
      child: Row(
        mainAxisAlignment: MainAxisAlignment.spaceBetween,
        children: [
          Flexible(
            child: Text(
              label,
              style: TextStyle(fontSize: 11, fontWeight: FontWeight.w600, color: fg),
              maxLines: 1,
              overflow: TextOverflow.ellipsis,
            ),
          ),
          const SizedBox(width: 4),
          Text(
            valueText,
            style: TextStyle(fontSize: 11, fontWeight: FontWeight.w800, color: fg),
          ),
        ],
      ),
    );
  }

  Widget _buildDarkTaskItem({
    required String title,
    required String subtitle,
    required IconData icon,
    required bool highlightGold,
    required VoidCallback onTap,
  }) {
    return InkWell(
      onTap: onTap,
      borderRadius: BorderRadius.circular(14),
      child: Padding(
        padding: const EdgeInsets.symmetric(vertical: 8),
        child: Row(
          children: [
            Container(
              width: 36,
              height: 36,
              decoration: BoxDecoration(
                color: Colors.white.withValues(alpha: 0.08),
                borderRadius: BorderRadius.circular(11),
                border: Border.all(color: Colors.white.withValues(alpha: 0.1)),
              ),
              child: Icon(icon, color: AppTheme.textOnDark, size: 18),
            ),
            const SizedBox(width: 12),
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(
                    title,
                    style: const TextStyle(
                      color: AppTheme.textOnDark,
                      fontSize: 13.5,
                      fontWeight: FontWeight.w600,
                    ),
                    maxLines: 1,
                    overflow: TextOverflow.ellipsis,
                  ),
                  const SizedBox(height: 2),
                  Text(
                    subtitle,
                    style: const TextStyle(
                      color: AppTheme.textOnDarkMuted,
                      fontSize: 11.5,
                    ),
                    maxLines: 1,
                    overflow: TextOverflow.ellipsis,
                  ),
                ],
              ),
            ),
            const SizedBox(width: 10),
            Container(
              width: 24,
              height: 24,
              decoration: BoxDecoration(
                color: highlightGold ? AppTheme.solarGold : Colors.white.withValues(alpha: 0.12),
                shape: BoxShape.circle,
              ),
              child: Icon(
                Icons.arrow_forward_rounded,
                size: 14,
                color: highlightGold ? AppTheme.obsidian : AppTheme.textOnDark,
              ),
            ),
          ],
        ),
      ),
    );
  }

  Widget _buildDarkTaskDivider() {
    return Divider(
      height: 10,
      color: Colors.white.withValues(alpha: 0.08),
    );
  }
}
