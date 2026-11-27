import { loadDashboard } from './dashboard.js';

export async function loadReports(force = false) {
  await loadDashboard(force);
}

export function printReportSummary() {
  document.body.classList.add('printing-report');
  window.print();
  setTimeout(() => {
    document.body.classList.remove('printing-report');
  }, 1000);
}
