import 'dart:convert';
import 'package:flutter_test/flutter_test.dart';
import 'package:kho/core/services/pdf/inventory_voucher_pdf_builder.dart';
import 'package:kho/core/services/pdf/order_invoice_pdf_builder.dart';
import 'package:kho/core/services/pdf/report_pdf_builder.dart';
import 'package:kho/core/services/pdf_invoice_service.dart';
import 'package:kho/data/models/inventory_transaction_model.dart';
import 'package:kho/data/models/inventory_voucher_model.dart';
import 'package:kho/data/models/order_model.dart';
import 'package:kho/data/models/product_model.dart';
import 'package:kho/data/models/report_model.dart';

void main() {
  TestWidgetsFlutterBinding.ensureInitialized();

  void expectValidPdfBytes(List<int> bytes, {int minLength = 1000}) {
    expect(bytes, isNotEmpty);
    expect(bytes.length, greaterThan(minLength));
    final header = ascii.decode(bytes.sublist(0, 5), allowInvalid: true);
    expect(header, equals('%PDF-'));
  }

  group('PdfInvoiceService & Modular PDF Builders', () {
    test('generateOrderInvoicePdf renders partial OrderPayments & MultiPage 35 items cleanly', () async {
      final items = List.generate(
        35,
        (i) => OrderItemModel(
          id: i + 1,
          orderId: 901,
          productId: 100 + i,
          productName: 'Trà Ô Long Hạt Chia Đóng Chai Vị Đào #${i + 1}',
          productSku: 'TEA-OOLONG-${(i + 1).toString().padLeft(3, '0')}',
          unit: 'Thùng',
          quantity: 2,
          price: 150000,
          costPrice: 110000,
        ),
      );

      final payments = [
        const OrderPaymentModel(
          id: 1,
          orderId: 901,
          amount: 5000000,
          paymentMethod: 'BankTransfer',
          referenceCode: 'FT263419901',
          note: 'Đặt cọc đợt 1 qua Vietcombank',
          collectedByUsername: 'Nguyễn Minh Thu',
          createdAt: '2026-12-06T09:30:00Z',
        ),
        const OrderPaymentModel(
          id: 2,
          orderId: 901,
          amount: 2500000,
          paymentMethod: 'Cash',
          note: 'Thanh toán tiền mặt tại quầy',
          collectedByUsername: 'Trần Hữu Lộc',
          createdAt: '2026-12-07T14:15:00Z',
        ),
      ];

      final order = OrderModel(
        id: 901,
        customerId: 12,
        customerName: 'Công Ty TNHH Thương Mại Dịch Vụ Đại Việt',
        customerPhone: '0909888777',
        orderDate: '2026-12-07T10:00:00Z',
        status: 'SHIPPED',
        totalAmount: 10500000,
        paidAmount: 7500000,
        returnedAmount: 300000,
        shippingAddress: 'Số 125 Đường Cách Mạng Tháng Tám, Phường Bến Thành, Quận 1, TP. Hồ Chí Minh',
        createdByName: 'Nguyễn Quản Lý',
        items: items,
        payments: payments,
      );

      final facadeBytes = await PdfInvoiceService.generateOrderInvoicePdf(order: order);
      final builderBytes = await OrderInvoicePdfBuilder.build(order: order);

      expectValidPdfBytes(facadeBytes, minLength: 3000);
      expectValidPdfBytes(builderBytes, minLength: 3000);

      // Verify MultiPage automatically split 35 line items + payment ledger across >= 2 PDF pages
      final pdfText = latin1.decode(facadeBytes, allowInvalid: true);
      final pageMatches = RegExp(r'/Type\s*/Page(?![sA-Za-z])').allMatches(pdfText).length;
      expect(pageMatches, greaterThanOrEqualTo(2));
    });

    test('generateInventoryVoucherPdf produces valid %PDF- for both IN and OUT vouchers', () async {
      final inVoucher = InventoryVoucherModel(
        id: 10,
        voucherNumber: 'PN-20261207-01',
        type: 'IN',
        voucherDate: '2026-12-07T08:00:00Z',
        warehouseName: 'Kho Trung Tâm Thủ Đức',
        supplierId: 3,
        supplierName: 'Nhà Phân Phối Thực Phẩm Sạch Á Châu',
        delivererName: 'Lê Văn Giao',
        warehouseKeeperName: 'Phạm Thủ Kho',
        receiverName: 'Phạm Thủ Kho',
        accountantName: 'Hoàng Kế Toán',
        managerName: 'Trần Giám Đốc',
        note: 'Nhập lô hàng Tết Nguyên Đán (Lô LOT-TET-01, HSD 12/2027)',
        totalQuantity: 120,
        totalAmount: 18000000,
        items: [
          InventoryTransactionModel(
            id: 1,
            productId: 55,
            productName: 'Bánh Quy Bơ Đan Mạch Hộp Thiếc',
            productSku: 'CAKE-DANISH-900G',
            type: 'IN',
            quantity: 120,
            transactionDate: '2026-12-07T08:00:00Z',
            unit: 'Hộp',
            unitPrice: 150000,
            lineTotal: 18000000,
            note: 'LOT-TET-01 • HSD: 15/12/2027',
          ),
        ],
      );

      final outVoucher = InventoryVoucherModel(
        id: 11,
        voucherNumber: 'PX-20261207-02',
        type: 'OUT',
        voucherDate: '2026-12-07T11:30:00Z',
        warehouseName: 'Kho Trung Tâm Thủ Đức',
        customerId: 7,
        customerName: 'Siêu Thị Mini Mart Bình Thạnh',
        receiverName: 'Võ Thị Nhận',
        warehouseKeeperName: 'Phạm Thủ Kho',
        createdByName: 'Phạm Thủ Kho',
        note: 'Xuất kho chuẩn FEFO',
        totalQuantity: 25,
        totalAmount: 4375000,
        items: [
          InventoryTransactionModel(
            id: 2,
            productId: 55,
            productName: 'Bánh Quy Bơ Đan Mạch Hộp Thiếc',
            productSku: 'CAKE-DANISH-900G',
            type: 'OUT',
            quantity: 25,
            transactionDate: '2026-12-07T11:30:00Z',
            unit: 'Hộp',
            unitPrice: 175000,
            lineTotal: 4375000,
            note: 'Xuất lô sớm nhất',
          ),
        ],
      );

      final inBytes = await PdfInvoiceService.generateInventoryVoucherPdf(voucher: inVoucher);
      final outBytes = await InventoryVoucherPdfBuilder.build(voucher: outVoucher);

      expectValidPdfBytes(inBytes);
      expectValidPdfBytes(outBytes);
    });

    test('generateOverviewReportPdf and generateProductBarcodeLabelsPdf produce valid %PDF- outputs', () async {
      final report = OverviewReportModel(
        totalRevenue: 254000000,
        totalCostOfGoodsSold: 182000000,
        grossProfit: 72000000,
        profitMargin: 28.3,
        totalOrders: 142,
        completedOrders: 128,
        pendingOrders: 14,
        totalProducts: 85,
        totalCustomers: 64,
        totalStockQuantity: 2450,
        totalInventoryValue: 410000000,
        totalInventoryCostValue: 315000000,
        totalCustomerDebt: 18500000,
        debtOrdersCount: 9,
        topSellingProducts: [
          TopSellingItemModel(
            productId: 1,
            productName: 'Nước Ép Táo Hữu Cơ 1L',
            productSku: 'JUICE-APPLE-1L',
            totalSold: 310,
            totalRevenue: 27900000,
          ),
        ],
        lowStockProducts: [
          LowStockItemModel(
            id: 2,
            sku: 'MILK-TH-180',
            name: 'Sữa Tươi Thanh Trùng 180ml',
            stockQuantity: 3,
            minStockLevel: 15,
            price: 12000,
          ),
        ],
        dailyRevenueLast7Days: [
          DailyRevenueModel(
            date: '2026-12-07',
            dayOfWeek: 'T2',
            revenue: 36000000,
            orderCount: 18,
          ),
        ],
      );

      final reportBytes = await PdfInvoiceService.generateOverviewReportPdf(overview: report);
      expectValidPdfBytes(reportBytes);

      final products = List.generate(
        2,
        (idx) => ProductModel(
          id: idx + 1,
          sku: 'LBL-00${idx + 1}',
          name: 'Sản Phẩm In Tem Mã Vạch Tiếng Việt Số ${idx + 1}',
          categoryId: 1,
          price: 99000 + (idx * 10000),
          costPrice: 70000,
          stockQuantity: 50,
          minStockLevel: 5,
          createdAt: '2026-12-01T00:00:00Z',
        ),
      );

      final labelBytes = await ReportPdfBuilder.buildBarcodeLabels(
        products: products,
        copiesPerProduct: 10,
      );
      expectValidPdfBytes(labelBytes, minLength: 2000);
    });
  });
}
