export const API_BASE = window.location.origin.includes('5187')
  ? window.location.origin
  : 'http://localhost:5187';

export const state = {
  token: localStorage.getItem('kho_jwt_token') || '',
  user: JSON.parse(localStorage.getItem('kho_user') || 'null'),
  currentView: 'dashboard',
  products: [],
  categories: [],
  suppliers: [],
  customers: [],
  orders: [],
  transactions: [],
  vouchers: [],
  users: [],
  overview: null,
  chartRevenue: null,
  chartReportsRevenue: null,
  chartCategory: null,
  currentBarcodeProduct: null
};

export const chatState = {
  history: [],
  isSending: false,
  config: null
};
