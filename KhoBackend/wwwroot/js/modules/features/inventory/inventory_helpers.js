export function normalizeVoucherType(rawType) {
  const t = String(rawType || 'IN').trim().toUpperCase();
  if (t === 'OUT' || t === 'ADJUST') return t;
  return 'IN';
}

export function buildInventoryPagedQuery({
  page = 1,
  pageSize = 20,
  type = 'ALL',
  search = '',
  dateFrom = '',
  dateTo = ''
} = {}) {
  const params = new URLSearchParams({
    page: String(Math.max(1, Number(page) || 1)),
    pageSize: String(Math.max(1, Number(pageSize) || 20)),
    type: type || 'ALL'
  });

  const q = String(search || '').trim();
  if (q) params.set('search', q);
  if (dateFrom) params.set('fromDate', `${dateFrom}T00:00:00`);
  if (dateTo) params.set('toDate', `${dateTo}T23:59:59`);

  return params.toString();
}

export function normalizeAndValidateVoucherPayload({
  type,
  voucherNumber,
  warehouseName,
  supplierId,
  customerId,
  partnerName,
  delivererName,
  warehouseKeeperName,
  receiverName,
  accountantName,
  managerName,
  note,
  items
} = {}) {
  const normType = normalizeVoucherType(type);
  const cleanItems = [];

  for (const rawItem of Array.isArray(items) ? items : []) {
    const productId = parseInt(rawItem?.productId, 10);
    const quantity = parseInt(rawItem?.quantity, 10) || 0;
    const unitPrice = Number(rawItem?.unitPrice) || 0;
    const unit = String(rawItem?.unit || '').trim() || 'Cái';
    const itemNote = rawItem?.note ? String(rawItem.note).trim() : null;
    const batchNumber = rawItem?.batchNumber ? String(rawItem.batchNumber).trim() : null;
    const expiryDate = rawItem?.expiryDate || null;

    if (!Number.isFinite(productId) || productId <= 0 || quantity === 0) {
      continue;
    }

    if (normType !== 'ADJUST' && quantity < 0) {
      return {
        ok: false,
        error: 'Số lượng nhập/xuất kho phải lớn hơn 0 (chỉ phiếu Kiểm Kê ADJUST mới được nhập âm).',
        payload: null
      };
    }

    if (unitPrice < 0) {
      return {
        ok: false,
        error: 'Đơn giá hàng hóa trong phiếu không được âm.',
        payload: null
      };
    }

    const rowObj = { productId, quantity, unit, unitPrice, note: itemNote };
    if (batchNumber) rowObj.batchNumber = batchNumber;
    if (expiryDate) rowObj.expiryDate = expiryDate;
    cleanItems.push(rowObj);
  }

  if (cleanItems.length === 0) {
    return {
      ok: false,
      error: 'Vui lòng chọn ít nhất 1 mặt hàng hợp lệ!',
      payload: null
    };
  }

  const parsedSupplierId = normType === 'IN' && supplierId ? parseInt(supplierId, 10) : null;
  const parsedCustomerId = normType === 'OUT' && customerId ? parseInt(customerId, 10) : null;

  return {
    ok: true,
    error: null,
    payload: {
      voucherNumber: String(voucherNumber || '').trim() || null,
      type: normType,
      warehouseName: String(warehouseName || '').trim() || 'Kho chính',
      supplierId: Number.isFinite(parsedSupplierId) ? parsedSupplierId : null,
      customerId: Number.isFinite(parsedCustomerId) ? parsedCustomerId : null,
      partnerName: String(partnerName || '').trim() || null,
      delivererName: String(delivererName || '').trim() || null,
      warehouseKeeperName: String(warehouseKeeperName || '').trim() || null,
      receiverName: String(receiverName || '').trim() || null,
      accountantName: String(accountantName || '').trim() || null,
      managerName: String(managerName || '').trim() || null,
      note: String(note || '').trim() || null,
      items: cleanItems
    }
  };
}
