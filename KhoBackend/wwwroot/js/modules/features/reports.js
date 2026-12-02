import { state } from '../core/state.js';
import { api } from '../core/api.js';
import { showToast } from '../core/ui.js';
import { mountCopilotBar } from '../core/ai_copilot.js?v=20261202_v24';
import { renderDashboardMetrics } from './dashboard.js?v=20261203_v25';

let reportsBound = false;
let reportsCopilot = null;

function toYmd(d) {
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
}

function applyPeriodPreset(period) {
  const end = new Date();
  const start = new Date();
  if (period === '7d') {
    start.setDate(end.getDate() - 6);
  } else if (period === 'month') {
    start.setDate(1);
  } else if (period === 'quarter') {
    const qStartMonth = Math.floor(end.getMonth() / 3) * 3;
    start.setMonth(qStartMonth, 1);
  } else {
    start.setDate(end.getDate() - 29);
  }
  const fromEl = document.getElementById('rep-date-from');
  const toEl = document.getElementById('rep-date-to');
  if (fromEl) fromEl.value = toYmd(start);
  if (toEl) toEl.value = toYmd(end);
}

function initReportsToolbarAndCopilot() {
  const fromEl = document.getElementById('rep-date-from');
  const toEl = document.getElementById('rep-date-to');

  if (!reportsBound) {
    reportsBound = true;
    if (fromEl && !fromEl.value) applyPeriodPreset('30d');

    document.querySelectorAll('#rep-quick-period-chips [data-rep-period]').forEach(btn => {
      btn.addEventListener('click', () => {
        document.querySelectorAll('#rep-quick-period-chips [data-rep-period]').forEach(b => b.classList.remove('active'));
        btn.classList.add('active');
        applyPeriodPreset(btn.getAttribute('data-rep-period'));
        loadReports(true);
      });
    });

    fromEl?.addEventListener('change', () => loadReports(true));
    toEl?.addEventListener('change', () => loadReports(true));
  }

  if (!reportsCopilot && document.getElementById('reports-copilot-mount')) {
    reportsCopilot = mountCopilotBar('reports-copilot-mount', {
      module: 'reports',
      title: 'Cố vấn Phân tích Báo cáo & Dự báo Tài chính',
      placeholder: 'Hỏi AI về biến động biểu đồ, dự báo doanh thu hoặc báo cáo gửi Giám đốc...',
      chips: [
        { id: 'chart_narrative', label: '📊 AI Đọc hiểu biểu đồ' },
        { id: 'revenue_forecast', label: '🔮 Dự báo doanh thu 30 ngày' },
        { id: 'profit_optimization', label: '💰 Tối ưu lợi nhuận & dòng tiền' },
        { id: 'executive_report', label: '📑 Xuất báo cáo Giám đốc' }
      ],
      getContext: () => {
        const df = fromEl?.value || null;
        const dt = toEl?.value || null;
        return {
          dateFrom: df ? `${df}T00:00:00` : null,
          dateTo: dt ? `${dt}T23:59:59` : null,
          filterSummary: (df || dt) ? `Kỳ báo cáo: ${df || '...'} → ${dt || '...'}` : 'Toàn kỳ'
        };
      }
    });
  }
}

export async function loadReports(force = false) {
  initReportsToolbarAndCopilot();
  try {
    const df = document.getElementById('rep-date-from')?.value || '';
    const dt = document.getElementById('rep-date-to')?.value || '';
    if (df || dt || force) {
      const qs = new URLSearchParams();
      if (df) qs.set('fromDate', df);
      if (dt) qs.set('toDate', dt);
      const url = qs.toString() ? `/api/Reports/Overview?${qs.toString()}` : '/api/Reports/Overview';
      state.overview = await api(url);
      renderDashboardMetrics(state.overview);
    } else if (state.overview) {
      renderDashboardMetrics(state.overview);
    } else {
      state.overview = await api('/api/Reports/Overview');
      renderDashboardMetrics(state.overview);
    }
  } catch (err) {
    showToast(`Lỗi tải báo cáo kỳ chọn: ${err.message}`, 'error');
  }
}

export function printReportSummary() {
  document.body.classList.add('printing-report');
  window.print();
  setTimeout(() => {
    document.body.classList.remove('printing-report');
  }, 1000);
}
