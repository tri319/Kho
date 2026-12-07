export function buildProductsPagedQuery({
  page = 1,
  pageSize = 12,
  search = '',
  categoryId = 'ALL',
  categoryName = '',
  shelf = 'ALL',
  shelfLabel = '',
  customDaysRaw = '',
  dateField = 'expiry',
  dateFrom = '',
  dateTo = '',
  sortBy = 'default',
  afterId = null,
  cursorDate = ''
} = {}) {
  const q = String(search || '').trim();
  const cat = categoryId || 'ALL';
  const normShelf = shelf || 'ALL';
  const customDays = customDaysRaw !== '' && customDaysRaw != null
    ? Math.max(0, parseInt(customDaysRaw, 10))
    : null;
  const hasCustomDays = customDays !== null && !Number.isNaN(customDays);

  let stockStatus = 'all';
  if (normShelf === 'EXPIRED') stockStatus = 'expired';
  else if (normShelf === 'EXPIRING') stockStatus = 'expiring';
  else if (normShelf === 'OLD_STOCK') stockStatus = 'old_stock';
  else if (normShelf === 'LOW_STOCK') stockStatus = 'low_stock';
  else if (normShelf === 'OUT_OF_STOCK') stockStatus = 'out_of_stock';

  const params = new URLSearchParams({
    page: String(Math.max(1, Number(page) || 1)),
    pageSize: String(Math.max(1, Number(pageSize) || 12)),
    stockStatus,
    sortBy: sortBy || 'default'
  });

  if (q) params.set('search', q);
  if (cat !== 'ALL') params.set('categoryId', String(cat));
  if (normShelf === 'EXPIRING') params.set('expiryWithinDays', String(hasCustomDays ? customDays : 30));
  if (normShelf === 'OLD_STOCK') params.set('stockAgeOverDays', String(hasCustomDays ? customDays : 90));
  if (dateField === 'expiry') {
    if (dateFrom) params.set('expiryFrom', `${dateFrom}T00:00:00`);
    if (dateTo) params.set('expiryTo', `${dateTo}T23:59:59`);
  } else {
    if (dateFrom) params.set('createdFrom', `${dateFrom}T00:00:00`);
    if (dateTo) params.set('createdTo', `${dateTo}T23:59:59`);
  }

  if (afterId != null && Number.isFinite(Number(afterId))) params.set('afterId', String(afterId));
  if (cursorDate) params.set('cursorDate', String(cursorDate));

  const summaryParts = [];
  if (q) summaryParts.push(`Từ khóa "${q}"`);
  if (cat !== 'ALL' && categoryName) summaryParts.push(`Danh mục ${categoryName}`);
  if (normShelf === 'EXPIRING') {
    summaryParts.push(`Sắp hết hạn ≤ ${hasCustomDays ? customDays : 30} ngày`);
  } else if (normShelf === 'OLD_STOCK') {
    summaryParts.push(`Tồn kho lâu > ${hasCustomDays ? customDays : 90} ngày`);
  } else if (normShelf !== 'ALL') {
    summaryParts.push(shelfLabel || normShelf);
  }
  if (dateFrom || dateTo) {
    const fieldLabel = dateField === 'expiry' ? 'HSD' : 'Ngày nhập';
    summaryParts.push(`${fieldLabel}: ${dateFrom || '...'} → ${dateTo || '...'}`);
  }

  const hasActiveFilters = Boolean(q || cat !== 'ALL' || normShelf !== 'ALL' || dateFrom || dateTo);

  return {
    queryString: params.toString(),
    filterSummary: summaryParts.length ? summaryParts.join(' • ') : 'Tất cả sản phẩm',
    hasActiveFilters
  };
}

export function getProductExpiryOrAgeBadge(p, referenceNow = new Date()) {
  if (p.expiryDate) {
    const today = new Date(referenceNow);
    today.setHours(0, 0, 0, 0);
    const exp = new Date(p.expiryDate);
    exp.setHours(0, 0, 0, 0);
    const diffDays = Math.round((exp - today) / (1000 * 60 * 60 * 24));

    if (diffDays < 0) {
      return `<span class="badge badge-danger" style="font-weight:700;"><i class="fa-solid fa-ban"></i> ĐÃ HẾT HẠN (${Math.abs(diffDays)} ngày trước)</span>`;
    }
    if (diffDays <= 30) {
      return `<span class="badge badge-warning" style="font-weight:700;"><i class="fa-solid fa-clock"></i> Sắp hết hạn (Còn ${diffDays} ngày)</span>`;
    }
    return `<span class="badge badge-success"><i class="fa-solid fa-calendar-check"></i> HSD: ${exp.toLocaleDateString('vi-VN')} (Còn ${diffDays} ngày)</span>`;
  }

  const start = p.createdAt ? new Date(p.createdAt) : new Date(referenceNow);
  const daysInStock = Math.max(0, Math.floor((referenceNow - start) / (1000 * 60 * 60 * 24)));

  if (daysInStock > 180) {
    return `<span class="badge badge-danger" title="Hàng tồn đọng rất lâu (>6 tháng)"><i class="fa-solid fa-hourglass-end"></i> Đã tồn kho: ${daysInStock} ngày (Ứ đọng)</span>`;
  }
  if (daysInStock > 90) {
    return `<span class="badge badge-warning" title="Hàng lưu kho trên 3 tháng"><i class="fa-solid fa-hourglass-half"></i> Đã tồn kho: ${daysInStock} ngày (Lâu)</span>`;
  }
  if (daysInStock > 30) {
    return `<span class="badge badge-secondary" title="Thời gian lưu kho"><i class="fa-solid fa-warehouse"></i> Đã tồn kho: ${daysInStock} ngày</span>`;
  }
  return `<span class="badge badge-info" title="Hàng mới nhập trong tháng"><i class="fa-solid fa-sparkles"></i> Mới nhập (${daysInStock} ngày)</span>`;
}

export function generateBarcodeSvg(text, width = 240, height = 55) {
  const CODE128_PATTERNS = [
    "212222","222122","222221","121223","121322","131222","122213","122312","132212","221213",
    "221312","231212","112232","122132","122231","113222","123122","123221","223211","221132",
    "221231","213212","223112","312131","311222","321122","321221","312212","322112","322211",
    "212123","212321","232121","111323","131123","131321","112313","132113","132311","211313",
    "231113","231311","112133","112331","132131","113123","113321","133121","313121","211331",
    "231131","213113","213311","213131","311123","311321","331121","312113","312311","332111",
    "314111","221411","431111","111224","111422","121124","121421","141122","141221","112214",
    "112412","122114","122411","142112","142211","241211","221114","413111","241112","134111",
    "111242","121142","121241","114212","124112","124211","411212","421112","421211","212141",
    "214121","412121","111143","111341","131141","114113","114311","411113","411311","113141",
    "114131","311141","411131","211412","211214","211232","2331112"
  ];

  const raw = String(text || '').trim();
  const codes = [104];
  let checkSum = 104;
  for (let i = 0; i < raw.length; i++) {
    const code = raw.charCodeAt(i) - 32;
    if (code >= 0 && code <= 95) {
      codes.push(code);
      checkSum += code * (i + 1);
    }
  }
  codes.push(checkSum % 103);
  codes.push(106);

  const patternStr = codes.map(c => CODE128_PATTERNS[c] || '').join('');
  let totalModules = 0;
  for (let i = 0; i < patternStr.length; i++) {
    totalModules += parseInt(patternStr[i], 10);
  }

  const quietZone = 10;
  const fullWidth = totalModules + quietZone * 2;
  let currentX = quietZone;
  const svgPaths = [];

  for (let i = 0; i < patternStr.length; i++) {
    const w = parseInt(patternStr[i], 10);
    if (i % 2 === 0) {
      svgPaths.push(`<rect x="${currentX}" y="0" width="${w}" height="${height}" fill="#111" />`);
    }
    currentX += w;
  }

  return `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ${fullWidth} ${height}" preserveAspectRatio="none" style="width: 100%; max-width: ${width}px; height: ${height}px; display: block; margin: 0 auto;">${svgPaths.join('')}</svg>`;
}
