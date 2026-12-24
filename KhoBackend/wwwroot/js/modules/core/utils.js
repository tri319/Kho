export const formatCurrency = (val) => {
  return new Intl.NumberFormat('vi-VN', { style: 'currency', currency: 'VND' }).format(val || 0);
};

export function formatCompactVnd(val) {
  const num = Number(val) || 0;
  if (num >= 1000000000) return `${(num / 1000000000).toFixed(2)} tỷ`;
  if (num >= 1000000) return `${(num / 1000000).toFixed(1)}tr`;
  if (num >= 1000) return `${Math.round(num / 1000)}k`;
  return `${num} ₫`;
}

export const formatDate = (isoString) => {
  if (!isoString) return '--';
  try {
    const d = new Date(isoString);
    return d.toLocaleString('vi-VN', {
      day: '2-digit', month: '2-digit', year: 'numeric',
      hour: '2-digit', minute: '2-digit'
    });
  } catch {
    return isoString;
  }
};

export function escapeHtml(str) {
  if (str == null) return '';
  return String(str)
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;')
    .replace(/'/g, '&#39;');
}

export function debounce(fn, delay = 250) {
  let timer = null;
  return (...args) => {
    clearTimeout(timer);
    timer = setTimeout(() => fn(...args), delay);
  };
}

export function getProductImageUrl(url) {
  if (!url) return '/uploads/products/p1.jpg';
  const trimmed = String(url).trim();
  if (!trimmed || trimmed.startsWith('//')) return '/uploads/products/p1.jpg';
  if (trimmed.startsWith('http://') || trimmed.startsWith('https://')) return trimmed;
  if (trimmed.startsWith('/')) return trimmed;
  return '/' + trimmed.replace(/^\/+/, '');
}

function sanitizeCsvCell(cell) {
  if (typeof cell === 'number') return String(cell);
  let text = String(cell ?? '');
  if (/^[=+\-@\t\r]/.test(text)) {
    text = `'${text}`;
  }
  return text.replace(/"/g, '""');
}

export function downloadCsvFile(filename, rows) {
  const csvContent = '\uFEFF' + rows.map(row =>
    row.map(cell => `"${sanitizeCsvCell(cell)}"`).join(',')
  ).join('\r\n');
  const blob = new Blob([csvContent], { type: 'text/csv;charset=utf-8;' });
  const link = document.createElement('a');
  link.href = URL.createObjectURL(blob);
  link.download = filename;
  document.body.appendChild(link);
  link.click();
  document.body.removeChild(link);
  URL.revokeObjectURL(link.href);
}
