using System.Data;
using KhoBackend.Data;
using KhoBackend.DTOs.Common;
using KhoBackend.DTOs.Orders;
using KhoBackend.Helpers;
using KhoBackend.Models;
using KhoBackend.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace KhoBackend.Services.Implementations.Orders
{
    public sealed class OrderPaymentService
    {
        private readonly AppDbContext _context;
        private readonly IAuditLogService _auditLogService;

        private static readonly HashSet<string> AllowedPaymentMethods = new(StringComparer.OrdinalIgnoreCase)
        {
            "Cash",
            "BankTransfer",
            "Card",
            "Other"
        };

        public OrderPaymentService(AppDbContext context, IAuditLogService auditLogService)
        {
            _context = context;
            _auditLogService = auditLogService;
        }

        public async Task<ServiceResult<List<OrderPaymentDto>>> GetOrderPaymentsAsync(int orderId)
        {
            var exists = await _context.Orders.AsNoTracking().AnyAsync(o => o.Id == orderId);
            if (!exists)
            {
                return ServiceResult<List<OrderPaymentDto>>.Fail(404, "Đơn hàng không tồn tại.");
            }

            var payments = await _context.OrderPayments
                .AsNoTracking()
                .Where(p => p.OrderId == orderId)
                .OrderBy(p => p.CreatedAt)
                .ThenBy(p => p.Id)
                .ToListAsync();

            return ServiceResult<List<OrderPaymentDto>>.Ok(payments.Select(DtoMapper.ToOrderPaymentDto).ToList());
        }

        public async Task<ServiceResult<OrderPaymentDto>> AddOrderPaymentAsync(
            int orderId,
            CreateOrderPaymentDto request,
            int? actorUserId,
            string actorEmail,
            string actorName,
            string actorRole)
        {
            if (request == null || request.Amount == 0m)
            {
                return ServiceResult<OrderPaymentDto>.Fail(400, "Số tiền thanh toán phải khác 0.");
            }

            if (!TryNormalizePaymentMethod(request.PaymentMethod, out var paymentMethod))
            {
                return ServiceResult<OrderPaymentDto>.Fail(400, "Phương thức thanh toán không hợp lệ (chỉ chấp nhận Cash, BankTransfer, Card, Other).");
            }

            if (request.Amount < 0m)
            {
                var isPrivileged = string.Equals(actorRole, "Admin", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(actorRole, "Manager", StringComparison.OrdinalIgnoreCase);
                if (!isPrivileged)
                {
                    return ServiceResult<OrderPaymentDto>.Fail(403, "Chỉ Quản trị viên (Admin) hoặc Quản lý (Manager) mới được ghi nhận bút toán điều chỉnh hoàn tiền âm.");
                }

                if (string.IsNullOrWhiteSpace(request.Note))
                {
                    return ServiceResult<OrderPaymentDto>.Fail(400, "Bút toán điều chỉnh hoàn tiền âm bắt buộc phải ghi rõ lý do trong Ghi chú.");
                }
            }

            var strategy = _context.Database.CreateExecutionStrategy();
            return await strategy.ExecuteAsync(async () =>
            {
                _context.ChangeTracker.Clear();
                await using var dbTransaction = await _context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
                try
                {
                    var order = await StockLockHelper.LockOrderWithItemsAsync(_context, orderId);
                    if (order == null)
                    {
                        await dbTransaction.RollbackAsync();
                        return ServiceResult<OrderPaymentDto>.Fail(404, "Đơn hàng không tồn tại.");
                    }

                    if (string.Equals(order.Status, "CANCELLED", StringComparison.OrdinalIgnoreCase))
                    {
                        await dbTransaction.RollbackAsync();
                        return ServiceResult<OrderPaymentDto>.Fail(400, "Đơn hàng đã hủy không thể ghi nhận thanh toán.");
                    }

                    var returnedTotal = await _context.OrderReturns
                        .Where(r => r.OrderId == order.Id)
                        .SumAsync(r => (decimal?)r.TotalRefundAmount) ?? 0m;
                    var netTotal = Math.Max(0m, order.TotalAmount - returnedTotal);

                    var currentPaid = await _context.OrderPayments
                        .Where(p => p.OrderId == order.Id)
                        .SumAsync(p => (decimal?)p.Amount) ?? 0m;

                    var newTotalPaid = currentPaid + request.Amount;
                    if (newTotalPaid < 0m)
                    {
                        await dbTransaction.RollbackAsync();
                        return ServiceResult<OrderPaymentDto>.Fail(400, $"Số tiền hoàn trả vượt quá số tiền đã thu ({currentPaid:N0}đ).");
                    }

                    if (newTotalPaid > netTotal)
                    {
                        await dbTransaction.RollbackAsync();
                        return ServiceResult<OrderPaymentDto>.Fail(400, $"Số tiền thu vượt quá tổng giá trị đơn hàng (Còn phải thu: {Math.Max(0m, netTotal - currentPaid):N0}đ).");
                    }

                    var collector = string.IsNullOrWhiteSpace(actorName) ? actorEmail : actorName.Trim();
                    if (collector.Length > 150) collector = collector[..150];

                    var payment = new OrderPayment
                    {
                        OrderId = order.Id,
                        Amount = request.Amount,
                        PaymentMethod = paymentMethod,
                        ReferenceCode = string.IsNullOrWhiteSpace(request.ReferenceCode) ? null : request.ReferenceCode.Trim(),
                        Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim(),
                        CollectedByUserId = actorUserId,
                        CollectedByUsername = collector,
                        CreatedAt = DateTime.UtcNow
                    };

                    _context.OrderPayments.Add(payment);
                    await _context.SaveChangesAsync();

                    order.PaidAmount = await _context.OrderPayments
                        .Where(p => p.OrderId == order.Id)
                        .SumAsync(p => (decimal?)p.Amount) ?? 0m;

                    if (order.PaidAmount > 0m && order.HoldExpiresAt.HasValue)
                    {
                        order.HoldExpiresAt = null;
                    }

                    var actionName = request.Amount < 0m ? "REFUND_ORDER_PAYMENT" : "ADD_ORDER_PAYMENT";
                    var refInfo = string.IsNullOrWhiteSpace(payment.ReferenceCode) ? string.Empty : $" | Mã GD: {payment.ReferenceCode}";
                    var noteInfo = string.IsNullOrWhiteSpace(payment.Note) ? string.Empty : $" | Lý do: {payment.Note}";

                    _auditLogService.AddLog(
                        actorEmail,
                        actorName,
                        actionName,
                        "Order",
                        order.Id,
                        $"Đơn #{order.Id}: {(request.Amount > 0m ? "+" : "")}{request.Amount:N0}đ ({paymentMethod}){refInfo}{noteInfo} | Tổng đã thu: {order.PaidAmount:N0}/{order.TotalAmount:N0}đ");

                    await _context.SaveChangesAsync();
                    await dbTransaction.CommitAsync();

                    return ServiceResult<OrderPaymentDto>.Created(DtoMapper.ToOrderPaymentDto(payment));
                }
                catch (DbUpdateException)
                {
                    await dbTransaction.RollbackAsync();
                    return ServiceResult<OrderPaymentDto>.Fail(400, "Không thể ghi nhận giao dịch thanh toán do dữ liệu không hợp lệ.");
                }
                catch (Exception)
                {
                    await dbTransaction.RollbackAsync();
                    throw;
                }
            });
        }

        public static string NormalizePaymentMethod(string? method)
            => TryNormalizePaymentMethod(method, out var normalized) ? normalized : "Cash";

        private static bool TryNormalizePaymentMethod(string? method, out string normalized)
        {
            if (string.IsNullOrWhiteSpace(method))
            {
                normalized = "Cash";
                return true;
            }

            var trimmed = method.Trim();
            foreach (var allowed in AllowedPaymentMethods)
            {
                if (string.Equals(trimmed, allowed, StringComparison.OrdinalIgnoreCase))
                {
                    normalized = allowed;
                    return true;
                }
            }

            normalized = string.Empty;
            return false;
        }
    }
}
