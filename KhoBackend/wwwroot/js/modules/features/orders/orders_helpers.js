import { formatCurrency, formatDate, escapeHtml } from '../../core/utils.js';

export const ORDER_STATUS_LABELS = {
  PENDING: 'Chờ Xử Lý (PENDING)',
  PROCESSING: 'Đang Chuẩn Bị (PROCESSING)',
  SHIPPED: 'Đang Giao Hàng (SHIPPED)',
  COMPLETED: 'Hoàn Thành (COMPLETED)',
  CANCELLED: 'Đã Hủy (CANCELLED)'
};

export const PAYMENT_METHOD_LABELS = {
  Cash: 'Tiền mặt',
  BankTransfer: 'Chuyển khoản',
  Card: 'Thẻ',
  Refund: 'Hoàn tiền',
  Other: 'Khác'
};

export function normalizeOrderStatus(status) {
  return String(status || 'PENDING').trim().toUpperCase();
}

export function isOrderTerminalStatus(status) {
  const s = normalizeOrderStatus(status);
  return s === 'COMPLETED' || s === 'CANCELLED';
}

export function canReturnOrderStatus(status) {
  const s = normalizeOrderStatus(status);
  return s === 'COMPLETED' || s === 'SHIPPED';
}

export function getAllowedOrderTransitions(currentStatus, actorRole) {
  const from = normalizeOrderStatus(currentStatus);
  const isPrivileged = actorRole === 'Admin' || actorRole === 'Manager';
  if (from === 'PENDING') return ['PENDING', 'PROCESSING', 'SHIPPED', 'COMPLETED', 'CANCELLED'];
  if (from === 'PROCESSING') return ['PROCESSING', 'SHIPPED', 'COMPLETED', 'CANCELLED'];
  if (from === 'SHIPPED') return isPrivileged ? ['SHIPPED', 'COMPLETED', 'CANCELLED'] : ['SHIPPED', 'COMPLETED'];
  if (from === 'COMPLETED') return ['COMPLETED'];
  if (from === 'CANCELLED') return ['CANCELLED'];
  return [from];
}

export function computeOrderDebtMetrics(order, returns = null) {
  const totalAmount = Number(order?.totalAmount || 0);
  const returnedSum = Array.isArray(returns) && returns.length > 0
    ? returns.reduce((sum, r) => sum + Number(r?.totalRefundAmount || 0), 0)
    : Number(order?.returnedAmount || 0);
  const netTotal = Math.max(0, totalAmount - returnedSum);
  const status = normalizeOrderStatus(order?.status);
  const paid = order?.paidAmount != null
    ? Number(order.paidAmount)
    : (status === 'COMPLETED' ? netTotal : 0);
  const debt = status === 'CANCELLED' ? 0 : Math.max(0, netTotal - paid);

  return { totalAmount, returnedSum, netTotal, paid, debt };
}

export function validateNewOrderPaymentAmount(rawAmount, maxDebt) {
  const amount = Number(rawAmount);
  if (!Number.isFinite(amount) || amount <= 0) {
    return { ok: false, error: 'Vui lòng nhập số tiền thu hợp lệ lớn hơn 0.', amount: 0 };
  }
  if (Number.isFinite(maxDebt) && maxDebt > 0 && amount > maxDebt + 0.01) {
    return {
      ok: false,
      error: `Số tiền thu (${formatCurrency(amount)}) không được vượt quá công nợ còn lại (${formatCurrency(maxDebt)}).`,
      amount
    };
  }
  return { ok: true, error: null, amount };
}

export function buildOrdersPagedQuery({
  page = 1,
  pageSize = 20,
  status = 'ALL',
  debtFilter = 'ALL',
  search = '',
  dateFrom = '',
  dateTo = '',
  afterId = null,
  cursorDate = ''
} = {}) {
  const normStatus = status || 'ALL';
  const normDebt = debtFilter || 'ALL';
  const effectiveStatus = normStatus === 'ALL' && normDebt === 'DEBT' ? 'DEBT' : normStatus;

  const params = new URLSearchParams({
    page: String(Math.max(1, Number(page) || 1)),
    pageSize: String(Math.max(1, Number(pageSize) || 20)),
    status: effectiveStatus
  });

  const q = String(search || '').trim();
  if (q) params.set('search', q);
  if (dateFrom) params.set('fromDate', `${dateFrom}T00:00:00`);
  if (dateTo) params.set('toDate', `${dateTo}T23:59:59`);
  if (afterId != null && Number.isFinite(Number(afterId))) params.set('afterId', String(afterId));
  if (cursorDate) params.set('cursorDate', String(cursorDate));

  return {
    queryString: params.toString(),
    debtFilter: normDebt,
    status: normStatus
  };
}

export function buildPaymentLedgerRowHtml(p) {
  const isRefund = Number(p.amount) < 0;
  const methodText = PAYMENT_METHOD_LABELS[p.paymentMethod] || p.paymentMethod || '--';
  const refNote = [p.referenceCode ? `Mã: ${p.referenceCode}` : '', p.note || ''].filter(Boolean).join(' • ') || '--';

  return `
    <tr>
      <td style="font-size: 12px; color: var(--text-muted); white-space: nowrap;">${formatDate(p.createdAt)}</td>
      <td style="font-weight: 700; font-variant-numeric: tabular-nums; color: ${isRefund ? 'var(--danger)' : 'var(--success)'}; white-space: nowrap;">${isRefund ? '' : '+'}${formatCurrency(p.amount)}</td>
      <td style="font-size: 12.5px;"><span class="badge badge-info">${escapeHtml(methodText)}</span></td>
      <td style="font-size: 12.5px;">${escapeHtml(refNote)}</td>
      <td style="font-size: 12.5px; font-weight: 600;">${escapeHtml(p.collectedByUsername || '--')}</td>
    </tr>
  `;
}

export function buildOrderReturnRowHtml(r) {
  const itemsText = (r.items || [])
    .map(i => `${escapeHtml(i.productName)} x${i.quantity}${i.restockToInventory ? '' : ' (Hư hỏng)'}`)
    .join(', ');

  return `
    <tr>
      <td style="font-size: 12px; white-space: nowrap;"><span class="mono-tag">${escapeHtml(r.returnCode)}</span><br><small style="color: var(--text-muted);">${formatDate(r.createdAt)}</small></td>
      <td style="font-size: 12.5px;">${itemsText}<br><small style="color: var(--text-muted);">Lý do: ${escapeHtml(r.reason)}</small></td>
      <td style="font-weight: 700; font-variant-numeric: tabular-nums; color: var(--danger); white-space: nowrap;">-${formatCurrency(r.totalRefundAmount)}${r.refundedCashAmount > 0 ? `<br><small style="color: var(--warning);">Hoàn ví/tiền: ${formatCurrency(r.refundedCashAmount)}</small>` : ''}</td>
      <td style="font-size: 12px;">${escapeHtml(r.processedByUsername || '--')}</td>
    </tr>
  `;
}

export function buildOrderInvoiceHtml(order) {
  const custName = order.customer ? order.customer.name : `Khách #${order.customerId}`;
  const custPhone = order.customer ? order.customer.phone : '--';
  const custAddress = order.shippingAddress || (order.customer ? order.customer.address : 'Nhận tại kho');
  const { paid, debt } = computeOrderDebtMetrics(order);

  const itemsRows = (order.orderItems || []).map((it, idx) => {
    const pName = it.product ? it.product.name : `Sản phẩm #${it.productId}`;
    const pSku = it.product ? it.product.sku : '';
    const lineTotal = it.price * it.quantity;
    return `
      <tr>
        <td style="text-align: center; border: 1px solid #CCC; padding: 8px;">${idx + 1}</td>
        <td style="border: 1px solid #CCC; padding: 8px;">
          <div style="font-weight: 700;">${escapeHtml(pName)}</div>
          <small style="font-family: monospace; color: #666;">Mã SKU: ${escapeHtml(pSku)}</small>
        </td>
        <td style="text-align: center; border: 1px solid #CCC; padding: 8px;">Đơn vị</td>
        <td style="text-align: center; font-weight: 700; border: 1px solid #CCC; padding: 8px;">${it.quantity}</td>
        <td style="text-align: right; border: 1px solid #CCC; padding: 8px;">${formatCurrency(it.price)}</td>
        <td style="text-align: right; font-weight: 700; border: 1px solid #CCC; padding: 8px;">${formatCurrency(lineTotal)}</td>
      </tr>
    `;
  }).join('');

  return `
    <div class="invoice-print-sheet" style="font-family: 'Inter', -apple-system, sans-serif; color: #111; padding: 24px; max-width: 800px; margin: 0 auto; background: white;">
      <div style="display: flex; justify-content: space-between; border-bottom: 2px solid #1E1D1B; padding-bottom: 16px; margin-bottom: 20px;">
        <div>
          <h1 style="font-size: 22px; font-weight: 900; margin: 0; color: #1E1D1B; letter-spacing: -0.5px;">KHO VẬT TƯ & PHÂN PHỐI PRO</h1>
          <div style="font-size: 12px; color: #555; margin-top: 4px;">Địa chỉ: 123 Đại Lộ Doanh Nghiệp, Quận 1, TP. Hồ Chí Minh</div>
          <div style="font-size: 12px; color: #555;">Hotline: 0987.654.321 • Email: contact@khohangpro.vn</div>
          <div style="font-size: 12px; color: #555;">Mã số thuế: 0314988721</div>
        </div>
        <div style="text-align: right;">
          <h2 style="font-size: 20px; font-weight: 800; color: #111; margin: 0;">HÓA ĐƠN BÁN HÀNG</h2>
          <div style="font-size: 14px; font-weight: 700; margin-top: 4px;">Mã số: #HD-${order.id}</div>
          <div style="font-size: 12px; color: #555; margin-top: 2px;">Ngày: ${formatDate(order.orderDate)}</div>
          <div style="font-size: 12px; margin-top: 4px;"><span style="display: inline-block; padding: 2px 8px; border-radius: 4px; background: #EEE; font-weight: 700;">${escapeHtml(order.status)}</span></div>
        </div>
      </div>

      <div style="display: grid; grid-template-columns: 1fr 1fr; gap: 20px; margin-bottom: 24px; padding: 14px; border: 1px solid #DDD; border-radius: 8px; background: #FAFAFA;">
        <div>
          <div style="font-size: 11px; text-transform: uppercase; font-weight: 700; color: #777;">Thông tin khách hàng:</div>
          <div style="font-size: 15px; font-weight: 800; color: #111; margin-top: 4px;">${escapeHtml(custName)}</div>
          <div style="font-size: 13px; color: #444; margin-top: 2px;">Điện thoại: ${escapeHtml(custPhone)}</div>
          <div style="font-size: 13px; color: #444;">Địa chỉ: ${escapeHtml(custAddress)}</div>
        </div>
        <div>
          <div style="font-size: 11px; text-transform: uppercase; font-weight: 700; color: #777;">Chi tiết lập phiếu:</div>
          <div style="font-size: 13px; color: #444; margin-top: 4px;">Người lập đơn: <strong>${escapeHtml(order.createdByName || 'Quản trị viên')}</strong></div>
          <div style="font-size: 13px; color: #444;">Phương thức: Bán lẻ / Xuất kho trực tiếp</div>
          <div style="font-size: 13px; color: #444;">Thời gian in: ${new Date().toLocaleString('vi-VN')}</div>
        </div>
      </div>

      <table style="width: 100%; border-collapse: collapse; margin-bottom: 20px; font-size: 13px;">
        <thead>
          <tr style="background: #2A2015; color: white;">
            <th style="padding: 10px 8px; text-align: center; border: 1px solid #2A2015; width: 40px;">STT</th>
            <th style="padding: 10px 8px; text-align: left; border: 1px solid #2A2015;">Tên Hàng Hóa / Quy Cách</th>
            <th style="padding: 10px 8px; text-align: center; border: 1px solid #2A2015; width: 90px;">ĐVT</th>
            <th style="padding: 10px 8px; text-align: center; border: 1px solid #2A2015; width: 70px;">SL</th>
            <th style="padding: 10px 8px; text-align: right; border: 1px solid #2A2015; width: 120px;">Đơn Giá</th>
            <th style="padding: 10px 8px; text-align: right; border: 1px solid #2A2015; width: 130px;">Thành Tiền</th>
          </tr>
        </thead>
        <tbody>${itemsRows}</tbody>
      </table>

      <div style="display: flex; justify-content: flex-end; margin-bottom: 30px;">
        <div style="width: 320px; border: 1px solid #DDD; border-radius: 8px; padding: 14px; background: #FAFAFA;">
          <div style="display: flex; justify-content: space-between; font-size: 14px; margin-bottom: 8px;">
            <span>Tổng cộng tiền hàng:</span>
            <strong style="font-size: 16px;">${formatCurrency(order.totalAmount)}</strong>
          </div>
          <div style="display: flex; justify-content: space-between; font-size: 13px; color: #111; margin-bottom: 8px;">
            <span>Tiền đã thanh toán:</span>
            <strong style="font-size: 15px;">${formatCurrency(paid)}</strong>
          </div>
          <div style="display: flex; justify-content: space-between; font-size: 14px; color: #111; border-top: 1px dashed #CCC; padding-top: 8px;">
            <span>Còn nợ lại:</span>
            <strong style="font-size: 16px;">${formatCurrency(debt)}</strong>
          </div>
        </div>
      </div>

      <div style="display: grid; grid-template-columns: repeat(3, 1fr); text-align: center; margin-top: 40px; page-break-inside: avoid;">
        <div><div style="font-weight: 700; font-size: 13px;">NGƯỜI MUA HÀNG</div><div style="font-size: 11px; color: #777; font-style: italic;">(Ký & ghi rõ họ tên)</div></div>
        <div><div style="font-weight: 700; font-size: 13px;">THỦ KHO XUẤT</div><div style="font-size: 11px; color: #777; font-style: italic;">(Ký & ghi rõ họ tên)</div></div>
        <div><div style="font-weight: 700; font-size: 13px;">NGƯỜI LẬP PHIẾU</div><div style="font-size: 11px; color: #777; font-style: italic;">(Ký & ghi rõ họ tên)</div><div style="margin-top: 45px; font-weight: 700; font-size: 13px;">${escapeHtml(order.createdByName || 'Quản trị viên')}</div></div>
      </div>
    </div>
  `;
}
