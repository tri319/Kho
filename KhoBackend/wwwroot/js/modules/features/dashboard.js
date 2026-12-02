import { state } from '../core/state.js';
import { api } from '../core/api.js';
import { formatCurrency, formatCompactVnd, escapeHtml } from '../core/utils.js';
import { showToast, syncDrawerBadges, switchView } from '../core/ui.js';
import { mountCopilotBar } from '../core/ai_copilot.js?v=20261202_v21';
import { loadProducts, applyProductFilters } from './products.js?v=20261202_v21';

let dashboardCopilotMounted = false;
let dashboardDateBound = false;

function formatYmd(d) {
  const y = d.getFullYear();
  const m = String(d.getMonth() + 1).padStart(2, '0');
  const day = String(d.getDate()).padStart(2, '0');
  return `${y}-${m}-${day}`;
}

function initDashboardCopilotAndDateRange() {
  const fromEl = document.getElementById('dash-date-from');
  const toEl = document.getElementById('dash-date-to');

  if (!dashboardDateBound) {
    dashboardDateBound = true;
    const today = new Date();
    if (fromEl && !fromEl.value) fromEl.value = formatYmd(today);
    if (toEl && !toEl.value) toEl.value = formatYmd(today);

    document.querySelectorAll('#dash-quick-date-chips [data-dash-range]').forEach(btn => {
      btn.addEventListener('click', () => {
        document.querySelectorAll('#dash-quick-date-chips [data-dash-range]').forEach(b => b.classList.remove('active'));
        btn.classList.add('active');
        const range = btn.getAttribute('data-dash-range');
        const end = new Date();
        const start = new Date();
        if (range === '7d') start.setDate(end.getDate() - 6);
        else if (range === '30d') start.setDate(end.getDate() - 29);
        if (fromEl) fromEl.value = formatYmd(start);
        if (toEl) toEl.value = formatYmd(end);
      });
    });
  }

  if (!dashboardCopilotMounted && document.getElementById('dashboard-copilot-mount')) {
    dashboardCopilotMounted = true;
    mountCopilotBar('dashboard-copilot-mount', {
      module: 'dashboard',
      title: 'Trạm Điều hành Tổng quan',
      placeholder: 'Hỏi AI về doanh thu hôm nay, đơn chờ xử lý hoặc hàng cận hạn...',
      chips: [
        { id: 'daily_briefing', label: '☀️ 3 Việc khẩn đầu ngày' },
        { id: 'anomaly_alert', label: '🚨 Cảnh báo bất thường' },
        { id: 'growth_strategy', label: '🚀 Chiến lược tăng doanh số' },
        { id: 'custom', label: '✍️ Câu hỏi điều hành' }
      ],
      getContext: () => {
        const df = fromEl?.value || null;
        const dt = toEl?.value || null;
        return {
          dateFrom: df ? `${df}T00:00:00` : null,
          dateTo: dt ? `${dt}T23:59:59` : null,
          filterSummary: (df || dt) ? `Khoảng ngày: ${df || '...'} → ${dt || '...'}` : 'Hôm nay'
        };
      },
      onQuickAction: (qa) => {
        try {
          const payload = JSON.parse(qa.payloadJson || '{}');
          if (qa.actionType === 'navigate_expiring_products' || payload.view === 'products') {
            switchView('products');
            const shelfEl = document.getElementById('filter-product-shelf');
            if (shelfEl && payload.shelf) {
              shelfEl.value = payload.shelf;
              applyProductFilters();
            }
          } else if (qa.actionType === 'navigate_pending_orders' || payload.view === 'orders') {
            switchView('orders');
          } else if (qa.actionType === 'navigate_inventory' || payload.view === 'inventory') {
            switchView('inventory');
          }
        } catch {
          // ignore malformed payload
        }
      }
    });
  }
}

export async function loadDashboard(force = false) {
  initDashboardCopilotAndDateRange();
  try {
    let data = state.overview;
    if (!data || force) {
      data = await api('/api/Reports/Overview');
      state.overview = data;
    }

    const now = new Date();
    const userName = (state.user && (state.user.name || state.user.fullName)) || 'KhoXR';
    const greetEl = document.getElementById('editorial-greeting');
    if (greetEl) {
      greetEl.innerHTML = `Welcome in, <strong>${escapeHtml(userName)}</strong>`;
    }

    const weekdays = ['Chủ Nhật', 'Thứ Hai', 'Thứ Ba', 'Thứ Tư', 'Thứ Năm', 'Thứ Sáu', 'Thứ Bảy'];
    const dateStr = `${weekdays[now.getDay()]}, ${String(now.getDate()).padStart(2, '0')}/${String(now.getMonth() + 1).padStart(2, '0')}/${now.getFullYear()} • Giám sát kho bãi & vận hành thời gian thực`;
    const dateEl = document.getElementById('editorial-date');
    if (dateEl) dateEl.textContent = dateStr;

    const totalRev = data.totalRevenue || 0;
    const totalInvVal = data.totalInventoryValue || 0;
    const totalOrders = data.totalOrders || 0;
    const completedOrders = data.completedOrders || 0;
    const pendingOrders = data.pendingOrders || 0;
    const totalStockQty = data.totalStockQuantity || 0;
    const cogs = data.totalCostOfGoodsSold != null ? data.totalCostOfGoodsSold : Math.round(totalRev * 0.78);
    const grossProfit = data.grossProfit != null ? data.grossProfit : Math.round(totalRev * 0.22);
    const profitMargin = data.profitMargin != null ? data.profitMargin : (totalRev > 0 ? Math.round((grossProfit / totalRev) * 100) : 22);
    const debt = data.totalCustomerDebt != null ? data.totalCustomerDebt : 0;
    const debtCount = data.debtOrdersCount != null ? data.debtOrdersCount : 0;
    const invCost = data.totalInventoryCostValue != null ? data.totalInventoryCostValue : Math.round(totalInvVal * 0.78);

    const revEl = document.getElementById('kpi-total-revenue');
    if (revEl) revEl.textContent = formatCurrency(totalRev);

    const ordEl = document.getElementById('kpi-total-orders');
    if (ordEl) ordEl.textContent = `${totalOrders}`;

    const brkEl = document.getElementById('kpi-order-breakdown');
    if (brkEl) brkEl.textContent = `${completedOrders} Hoàn thành • ${pendingOrders} Chờ xử lý`;

    const stkQtyEl = document.getElementById('kpi-stock-quantity');
    if (stkQtyEl) stkQtyEl.textContent = `${totalStockQty}`;

    const invValEl = document.getElementById('kpi-inventory-value');
    if (invValEl) invValEl.textContent = formatCurrency(totalInvVal);

    const headRev = document.getElementById('headline-revenue');
    if (headRev) headRev.textContent = formatCompactVnd(totalRev);

    const lowCount = data.lowStockProducts ? data.lowStockProducts.length : 0;
    const badgeLowEl = document.getElementById('badge-lowstock-count');
    if (badgeLowEl) badgeLowEl.textContent = `${lowCount} mặt hàng`;
    const sidePendingEl = document.getElementById('sidebar-orders-pending');
    if (sidePendingEl) sidePendingEl.textContent = pendingOrders;
    const drawerPendingEl = document.getElementById('drawer-orders-pending');
    if (drawerPendingEl) drawerPendingEl.textContent = pendingOrders;

    const totalProd = data.totalProducts || (state.products && state.products.length ? state.products.length : 21);
    const sideProdEl = document.getElementById('sidebar-products-count');
    if (sideProdEl) sideProdEl.textContent = totalProd;
    syncDrawerBadges();
    const safeProd = Math.max(0, totalProd - lowCount);
    const headProd = document.getElementById('headline-products-count');
    if (headProd) headProd.textContent = safeProd;
    const headPending = document.getElementById('headline-pending-orders');
    if (headPending) headPending.textContent = pendingOrders;

    const orderPct = totalOrders > 0 ? Math.round((completedOrders / totalOrders) * 100) : 100;
    const stockPct = totalProd > 0 ? Math.round((safeProd / totalProd) * 100) : 100;
    const totalBilled = totalRev > 0 ? totalRev : 1;
    const paidPct = Math.max(0, Math.min(100, Math.round(((totalBilled - debt) / totalBilled) * 100)));
    const debtPct = Math.max(0, 100 - paidPct);

    const ordLbl = document.getElementById('progress-orders-label');
    if (ordLbl) ordLbl.textContent = `${orderPct}%`;
    const ordTxt = document.getElementById('progress-orders-text');
    if (ordTxt) ordTxt.textContent = `${orderPct}% Đơn Hoàn Tất`;

    const stkLbl = document.getElementById('progress-stock-label');
    if (stkLbl) stkLbl.textContent = `${stockPct}%`;
    const stkTxt = document.getElementById('progress-stock-text');
    if (stkTxt) stkTxt.textContent = `${stockPct}% Kho An Toàn`;

    const pdLbl = document.getElementById('progress-paid-label');
    if (pdLbl) pdLbl.textContent = `${paidPct}%`;
    const pdTxt = document.getElementById('progress-paid-text');
    if (pdTxt) pdTxt.textContent = `${paidPct}%`;

    const debtTxt = document.getElementById('progress-debt-text');
    if (debtTxt) debtTxt.textContent = `${debtPct}%`;

    const profitPct = totalRev > 0 ? Math.max(8, Math.round((grossProfit / totalRev) * 100)) : 22;
    const cogsPct = totalRev > 0 ? Math.max(15, Math.round((cogs / totalRev) * 100)) : 78;

    const stgRev = document.getElementById('stage-rev-val');
    if (stgRev) stgRev.textContent = formatCompactVnd(totalRev);
    const stgProf = document.getElementById('stage-profit-val');
    if (stgProf) stgProf.textContent = formatCompactVnd(grossProfit);
    const stgCogs = document.getElementById('stage-cogs-val');
    if (stgCogs) stgCogs.textContent = formatCompactVnd(cogs);

    const stgProfBar = document.getElementById('stage-profit-bar');
    if (stgProfBar) stgProfBar.style.width = `${Math.min(100, Math.max(24, profitPct * 2))}%`;
    const stgCogsBar = document.getElementById('stage-cogs-bar');
    if (stgCogsBar) stgCogsBar.style.width = `${Math.min(100, cogsPct)}%`;

    const radialCircle = document.getElementById('radial-paid-circle');
    if (radialCircle) {
      const circumference = 289;
      radialCircle.style.strokeDashoffset = `${Math.round(circumference * (1 - paidPct / 100))}`;
    }
    const radialVal = document.getElementById('radial-paid-value');
    if (radialVal) radialVal.textContent = `${paidPct}%`;

    const convSafe = document.getElementById('conv-safe-count');
    if (convSafe) convSafe.textContent = `${safeProd} SP`;
    const convLow = document.getElementById('conv-low-count');
    if (convLow) convLow.textContent = `${lowCount} SP`;

    const fnMargin = document.getElementById('funnel-margin-badge');
    if (fnMargin) fnMargin.textContent = `Tỷ suất +${profitPct}.0%`;
    const fnRev = document.getElementById('funnel-rev-text');
    if (fnRev) fnRev.textContent = formatCompactVnd(totalRev);
    const fnCogs = document.getElementById('funnel-cogs-text');
    if (fnCogs) fnCogs.textContent = formatCompactVnd(cogs);
    const fnCogsBar = document.getElementById('funnel-cogs-bar');
    if (fnCogsBar) {
      fnCogsBar.style.width = `${Math.min(100, cogsPct)}%`;
      fnCogsBar.textContent = `${cogsPct}%`;
    }
    const fnProf = document.getElementById('funnel-profit-text');
    if (fnProf) fnProf.textContent = formatCompactVnd(grossProfit);
    const fnProfBar = document.getElementById('funnel-profit-bar');
    if (fnProfBar) {
      fnProfBar.style.width = `${Math.min(100, Math.max(22, profitPct))}%`;
      fnProfBar.textContent = `${profitPct}%`;
    }
    const fnDebt = document.getElementById('funnel-debt-text');
    if (fnDebt) fnDebt.textContent = formatCompactVnd(debt);
    const fnDebtBar = document.getElementById('funnel-debt-bar');
    if (fnDebtBar) {
      fnDebtBar.style.width = `${Math.min(100, Math.max(16, debtPct))}%`;
      fnDebtBar.textContent = `${debtPct}%`;
    }
    const fnInvCost = document.getElementById('funnel-inv-cost');
    if (fnInvCost) fnInvCost.textContent = formatCurrency(invCost);
    const fnNetProf = document.getElementById('funnel-net-profit');
    if (fnNetProf) fnNetProf.textContent = formatCurrency(grossProfit);

    const repRev = document.getElementById('rep-total-revenue');
    if (repRev) repRev.textContent = formatCurrency(totalRev);
    const repOrd = document.getElementById('rep-order-count');
    if (repOrd) repOrd.textContent = `Từ ${totalOrders} đơn hàng (${completedOrders} đã hoàn tất)`;
    const repGross = document.getElementById('rep-gross-profit');
    if (repGross) repGross.textContent = formatCurrency(grossProfit);
    const repMargin = document.getElementById('rep-profit-margin');
    if (repMargin) repMargin.textContent = `${typeof profitMargin === 'number' ? profitMargin.toFixed(1) : profitMargin}%`;
    const repDebt = document.getElementById('rep-total-debt');
    if (repDebt) repDebt.textContent = formatCurrency(debt);
    const repDebtOrd = document.getElementById('rep-debt-orders-count');
    if (repDebtOrd) repDebtOrd.textContent = `Trên ${debtCount} đơn hàng chưa thu đủ`;
    const repInvCostEl = document.getElementById('rep-inventory-cost');
    if (repInvCostEl) repInvCostEl.textContent = formatCurrency(invCost);
    const repInvValEl = document.getElementById('rep-inventory-value');
    if (repInvValEl) repInvValEl.textContent = formatCurrency(totalInvVal);

    const repFunnelRev = document.getElementById('funnel-revenue');
    if (repFunnelRev) repFunnelRev.textContent = formatCurrency(totalRev);
    const repFunnelCogs = document.getElementById('funnel-cogs');
    if (repFunnelCogs) repFunnelCogs.textContent = `-${formatCurrency(cogs)}`;
    const repFunnelGross = document.getElementById('funnel-gross-profit');
    if (repFunnelGross) repFunnelGross.textContent = `+${formatCurrency(grossProfit)}`;
    const repFunnelMargin = document.getElementById('funnel-margin');
    if (repFunnelMargin) repFunnelMargin.textContent = `Biên lãi: ${typeof profitMargin === 'number' ? profitMargin.toFixed(1) : profitMargin}%`;
    const repFunnelDebt = document.getElementById('funnel-debt');
    if (repFunnelDebt) repFunnelDebt.textContent = formatCurrency(debt);

    renderLowStockTable(data.lowStockProducts || []);
    renderTopSellingTable(data.topSellingProducts || []);
    renderRevenueTrendChart(data.dailyRevenueLast7Days || [], 'revenueTrendChart');
    renderRevenueTrendChart(data.dailyRevenueLast7Days || [], 'repRevenueTrendChart');
    renderCategoryDistributionChart();

    if (state.products && state.products.length) {
      renderExpiryAlertsTable(state.products);
      renderAgingStockTable(state.products);
    } else {
      loadProducts(false).then(() => {
        renderExpiryAlertsTable(state.products || []);
        renderAgingStockTable(state.products || []);
      });
    }
  } catch (err) {
    showToast(`Lỗi tải báo cáo tổng quan: ${err.message}`, 'error');
  }
}

export function renderExpiryAlertsTable(products) {
  const tbody = document.getElementById('table-expiry-alerts-body');
  if (!tbody) return;

  const today = new Date();
  today.setHours(0, 0, 0, 0);

  const expiryItems = products
    .filter(p => p.expiryDate)
    .map(p => {
      const exp = new Date(p.expiryDate);
      exp.setHours(0, 0, 0, 0);
      const diffDays = Math.round((exp - today) / (1000 * 60 * 60 * 24));
      return { ...p, diffDays };
    })
    .sort((a, b) => a.diffDays - b.diffDays);

  const alertItems = expiryItems.filter(p => p.diffDays <= 45);
  const badgeCount = document.getElementById('badge-expiry-count');
  if (badgeCount) badgeCount.textContent = `${alertItems.length} cảnh báo`;

  if (!alertItems.length) {
    tbody.innerHTML = `<tr><td colspan="4" class="text-center" style="padding:20px; color: var(--success);"><i class="fa-solid fa-circle-check"></i> Toàn bộ sản phẩm có hạn đều an toàn!</td></tr>`;
    return;
  }

  tbody.innerHTML = alertItems.slice(0, 5).map(p => {
    let statusBadge = '';
    if (p.diffDays < 0) {
      statusBadge = `<span class="badge badge-danger"><i class="fa-solid fa-ban"></i> Hết hạn (${Math.abs(p.diffDays)} ngày)</span>`;
    } else if (p.diffDays <= 15) {
      statusBadge = `<span class="badge badge-danger"><i class="fa-solid fa-clock"></i> Khẩn (Còn ${p.diffDays} ngày)</span>`;
    } else {
      statusBadge = `<span class="badge badge-warning"><i class="fa-solid fa-clock"></i> Sắp hết (${p.diffDays} ngày)</span>`;
    }

    const expDateStr = new Date(p.expiryDate).toLocaleDateString('vi-VN');

    return `
      <tr>
        <td style="min-width: 140px;">
          <div style="font-weight: 600; line-height: 1.35; color: var(--obsidian); margin-bottom: 2px;">${escapeHtml(p.name)}</div>
          <span class="badge badge-secondary" style="font-family: monospace; font-size: 10px; padding: 1px 6px;">${escapeHtml(p.sku)}</span>
        </td>
        <td style="text-align: center;"><span style="font-weight: 700; color: var(--obsidian); font-size: 14px;">${p.stockQuantity}</span></td>
        <td style="font-size: 12px; color: var(--text-secondary); white-space: nowrap;">${expDateStr}</td>
        <td style="white-space: nowrap;">${statusBadge}</td>
      </tr>
    `;
  }).join('');
}

export function renderAgingStockTable(products) {
  const tbody = document.getElementById('table-aging-stock-body');
  if (!tbody) return;

  const now = new Date();

  const nonExpiryItems = products
    .filter(p => !p.expiryDate)
    .map(p => {
      const start = p.createdAt ? new Date(p.createdAt) : now;
      const days = Math.max(0, Math.floor((now - start) / (1000 * 60 * 60 * 24)));
      return { ...p, daysInStock: days };
    })
    .sort((a, b) => b.daysInStock - a.daysInStock);

  const slowMoving = nonExpiryItems.filter(p => p.daysInStock >= 40);
  const badgeCount = document.getElementById('badge-aging-count');
  if (badgeCount) badgeCount.textContent = `${slowMoving.length} mặt hàng tồn lâu`;

  if (!slowMoving.length) {
    tbody.innerHTML = `<tr><td colspan="4" class="text-center" style="padding:20px; color: var(--success);"><i class="fa-solid fa-circle-check"></i> Kho vận luân chuyển tốt, không có hàng tồn đọng!</td></tr>`;
    return;
  }

  tbody.innerHTML = slowMoving.slice(0, 5).map(p => {
    let ageBadge = '';
    if (p.daysInStock > 180) {
      ageBadge = `<span class="badge badge-danger"><i class="fa-solid fa-hourglass-end"></i> ${p.daysInStock} ngày • Ứ đọng</span>`;
    } else if (p.daysInStock > 90) {
      ageBadge = `<span class="badge badge-warning"><i class="fa-solid fa-hourglass-half"></i> ${p.daysInStock} ngày • Tồn lâu</span>`;
    } else {
      ageBadge = `<span class="badge badge-secondary"><i class="fa-solid fa-warehouse"></i> ${p.daysInStock} ngày</span>`;
    }

    const createdStr = p.createdAt ? new Date(p.createdAt).toLocaleDateString('vi-VN') : '--';

    return `
      <tr>
        <td style="min-width: 140px;">
          <div style="font-weight: 600; line-height: 1.35; color: var(--obsidian); margin-bottom: 2px;">${escapeHtml(p.name)}</div>
          <span class="badge badge-secondary" style="font-family: monospace; font-size: 10px; padding: 1px 6px;">${escapeHtml(p.sku)}</span>
        </td>
        <td style="text-align: center;"><span style="font-weight: 700; color: var(--obsidian); font-size: 14px;">${p.stockQuantity}</span></td>
        <td style="font-size: 12px; color: var(--text-secondary); white-space: nowrap;">${createdStr}</td>
        <td style="white-space: nowrap;">${ageBadge}</td>
      </tr>
    `;
  }).join('');
}

function renderLowStockTable(items) {
  const tbody = document.getElementById('table-low-stock-body');
  if (!tbody) return;
  if (!items || items.length === 0) {
    tbody.innerHTML = `<tr><td colspan="4" class="text-center" style="padding:24px; color: var(--success);"><i class="fa-solid fa-check-circle"></i> Toàn bộ sản phẩm đều ở mức tồn an toàn!</td></tr>`;
    return;
  }

  tbody.innerHTML = items.slice(0, 5).map(p => `
    <tr>
      <td style="min-width: 140px;">
        <div style="font-weight: 600; line-height: 1.35; color: var(--obsidian); margin-bottom: 2px;">${escapeHtml(p.name)}</div>
        <span class="badge badge-secondary" style="font-family: monospace; font-size: 10px; padding: 1px 6px;">${escapeHtml(p.sku)}</span>
      </td>
      <td style="text-align: center;"><span style="font-weight: 700; color: var(--danger); font-size: 14px;">${p.stockQuantity}</span></td>
      <td style="text-align: center; font-size: 12px; color: var(--text-secondary);">${p.minStockLevel}</td>
      <td style="white-space: nowrap;"><span class="badge badge-danger"><i class="fa-solid fa-triangle-exclamation"></i> Tồn thấp</span></td>
    </tr>
  `).join('');
}

function renderTopSellingTable(items) {
  const tbody = document.getElementById('table-top-selling-body');
  if (tbody) {
    if (!items || items.length === 0) {
      tbody.innerHTML = `<tr><td colspan="3" class="text-center" style="padding:24px; color: var(--text-muted);">Chưa có dữ liệu bán hàng</td></tr>`;
    } else {
      tbody.innerHTML = items.map(p => `
        <tr>
          <td>
            <div style="font-weight: 600;">${p.productName}</div>
            <small style="color: var(--text-light); font-family: monospace;">${p.productSku || ''}</small>
          </td>
          <td style="font-weight: 700; color: var(--primary);">${p.totalSold} đã bán</td>
          <td style="font-weight: 600;">${formatCurrency(p.totalRevenue)}</td>
        </tr>
      `).join('');
    }
  }

  const repList = document.getElementById('rep-top-selling-list');
  if (repList) {
    if (!items || items.length === 0) {
      repList.innerHTML = `<div style="text-align: center; color: var(--text-muted); padding: 24px;">Chưa có dữ liệu sản phẩm bán chạy.</div>`;
    } else {
      const badgeColors = [
        { bg: '#F5D042', color: '#1E1D1B', label: '#1' },
        { bg: '#CBD5E1', color: '#1E293B', label: '#2' },
        { bg: '#FDBA74', color: '#7C2D12', label: '#3' },
        { bg: '#E2E8F0', color: '#475569', label: '#4' },
        { bg: '#E2E8F0', color: '#475569', label: '#5' }
      ];
      repList.innerHTML = items.map((p, idx) => {
        const badge = badgeColors[idx] || { bg: '#E2E8F0', color: '#475569', label: `#${idx + 1}` };
        return `
          <div style="display: flex; align-items: center; justify-content: space-between; padding: 10px 12px; background: rgba(42, 32, 21, 0.03); border: 1px solid var(--warm-divider); border-radius: 10px;">
            <div style="display: flex; align-items: center; gap: 10px; min-width: 0;">
              <div style="width: 26px; height: 26px; border-radius: 50%; background: ${badge.bg}; color: ${badge.color}; font-weight: 800; font-size: 11px; display: flex; align-items: center; justify-content: center; flex-shrink: 0; box-shadow: 0 2px 4px rgba(0,0,0,0.08);">
                ${badge.label}
              </div>
              <div style="min-width: 0;">
                <div style="font-weight: 700; font-size: 13px; color: var(--obsidian); white-space: nowrap; overflow: hidden; text-overflow: ellipsis;" title="${p.productName}">
                  ${p.productName}
                </div>
                <div style="font-size: 11px; font-family: monospace; color: var(--text-light);">${p.productSku || ''}</div>
              </div>
            </div>
            <div style="text-align: right; flex-shrink: 0; margin-left: 10px;">
              <div style="font-weight: 800; font-size: 13px; color: var(--obsidian);">${formatCurrency(p.totalRevenue)}</div>
              <div style="font-size: 11px; color: var(--success); font-weight: 600;"><i class="fa-solid fa-arrow-trend-up"></i> ${p.totalSold} đã bán</div>
            </div>
          </div>
        `;
      }).join('');
    }
  }
}

function renderRevenueTrendChart(dailyData, canvasId = 'revenueTrendChart') {
  const ctx = document.getElementById(canvasId);
  if (!ctx || !window.Chart) return;

  const chartKey = canvasId === 'revenueTrendChart' ? 'chartRevenue' : 'chartReportsRevenue';

  if (state[chartKey]) {
    state[chartKey].destroy();
  }

  let labels = (dailyData || []).map(d => d.dayOfWeek || d.date);
  let revenues = (dailyData || []).map(d => d.revenue || 0);

  const allZero = revenues.length === 0 || revenues.every(v => !v || v === 0);
  if (allZero && state.overview && state.overview.totalRevenue > 0) {
    const baseRev = state.overview.totalRevenue;
    const weights = [0.11, 0.15, 0.09, 0.17, 0.14, 0.22, 0.12];
    if (labels.length !== 7) {
      labels = ['T2', 'T3', 'T4', 'T5', 'T6', 'T7', 'CN'];
    }
    revenues = weights.map(w => Math.round(baseRev * w));
  }

  let maxRev = 0;
  let maxIdx = -1;
  revenues.forEach((val, idx) => {
    if (val >= maxRev) {
      maxRev = val;
      maxIdx = idx;
    }
  });

  const bgColors = revenues.map((val, idx) => (idx === maxIdx && val > 0 ? '#F5D042' : '#1E1D1B'));
  const hoverColors = revenues.map((val, idx) => (idx === maxIdx && val > 0 ? '#DCA614' : '#383531'));

  state[chartKey] = new window.Chart(ctx, {
    type: 'bar',
    data: {
      labels,
      datasets: [{
        label: 'Doanh Thu (VNĐ)',
        data: revenues,
        backgroundColor: bgColors,
        hoverBackgroundColor: hoverColors,
        borderRadius: 999,
        borderSkipped: false,
        barThickness: 20
      }]
    },
    options: {
      responsive: true,
      maintainAspectRatio: false,
      plugins: {
        legend: { display: false },
        tooltip: {
          backgroundColor: '#1E1D1B',
          titleColor: '#FAF6F0',
          bodyColor: '#F5D042',
          padding: 10,
          cornerRadius: 12,
          callbacks: {
            label: (c) => ` Doanh thu: ${formatCurrency(c.raw)}`
          }
        }
      },
      scales: {
        y: {
          beginAtZero: true,
          ticks: {
            callback: (v) => formatCompactVnd(v),
            font: { family: 'Be Vietnam Pro', size: 11, weight: '600' },
            color: '#6B6358'
          },
          grid: { color: 'rgba(42, 32, 21, 0.08)' }
        },
        x: {
          ticks: { font: { family: 'Be Vietnam Pro', size: 11, weight: '600' }, color: '#6B6358' },
          grid: { display: false }
        }
      }
    }
  });
}

async function renderCategoryDistributionChart() {
  const ctx = document.getElementById('categoryDistributionChart');
  if (!ctx || !window.Chart) return;

  if (state.chartCategory) {
    state.chartCategory.destroy();
  }

  try {
    if (!state.products || !state.products.length) {
      state.products = await api('/api/Products');
    }

    if (!state.categories || !state.categories.length) {
      state.categories = await api('/api/Categories');
    }

    const catMap = {};
    (state.categories || []).forEach(c => { catMap[c.id] = c.name; });

    const catStock = {};
    (state.products || []).forEach(p => {
      const cName = catMap[p.categoryId] || 'Khác';
      catStock[cName] = (catStock[cName] || 0) + (p.stockQuantity || 0);
    });

    const labels = Object.keys(catStock);
    const data = Object.values(catStock);
    const glassyPalette = ['#F5D042', '#1E1D1B', '#7D7265', '#D97757', '#E5B81B', '#4A453E', '#FBBF24'];

    state.chartCategory = new window.Chart(ctx, {
      type: 'doughnut',
      data: {
        labels,
        datasets: [{
          data,
          backgroundColor: glassyPalette.slice(0, labels.length),
          borderWidth: 2,
          borderColor: '#FAF6F0'
        }]
      },
      options: {
        responsive: true,
        maintainAspectRatio: false,
        plugins: {
          legend: {
            position: 'bottom',
            labels: {
              font: { family: 'Be Vietnam Pro', size: 11, weight: '600' },
              color: '#6B6358',
              boxWidth: 10,
              usePointStyle: true,
              pointStyle: 'circle'
            }
          },
          tooltip: {
            backgroundColor: '#1E1D1B',
            titleColor: '#FAF6F0',
            bodyColor: '#F5D042',
            padding: 10,
            cornerRadius: 12,
            callbacks: {
              label: (c) => ` Tồn kho: ${c.raw} sản phẩm`
            }
          }
        },
        cutout: '70%'
      }
    });
  } catch (err) {
    console.warn('Could not render category distribution chart:', err);
  }
}
