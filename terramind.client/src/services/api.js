const TOKEN_STORAGE_KEY = 'tm_access_token';
const REFRESH_STORAGE_KEY = 'tm_refresh_token';
export function getAccessToken() {
  return sessionStorage.getItem(TOKEN_STORAGE_KEY) || '';
}
export function getRefreshToken() {
  return sessionStorage.getItem(REFRESH_STORAGE_KEY) || '';
}
export function setTokens(accessToken, refreshToken) {
  if (accessToken) sessionStorage.setItem(TOKEN_STORAGE_KEY, accessToken);
  if (refreshToken) sessionStorage.setItem(REFRESH_STORAGE_KEY, refreshToken);
}
export function clearTokens() {
  sessionStorage.removeItem(TOKEN_STORAGE_KEY);
  sessionStorage.removeItem(REFRESH_STORAGE_KEY);
}
async function tryRefreshSession() {
  const refreshToken = getRefreshToken();
  try {
    const res = await fetch('/api/v1/auth/refresh', {
      method: 'POST',
      credentials: 'include',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ refreshToken: refreshToken || null })
    });
    if (!res.ok) return false;
    const data = await res.json();
    setTokens(data.accessToken, data.refreshToken);
    return true;
  } catch {
    return false;
  }
}
async function request(path, options = {}, retried = false) {
  const headers = { ...(options.headers || {}) };
  const token = getAccessToken();
  if (token) headers.Authorization = `Bearer ${token}`;
  if (!(options.body instanceof FormData) && options.body && !headers['Content-Type']) {
    headers['Content-Type'] = 'application/json';
  }
  const response = await fetch(path, {
    ...options,
    credentials: 'include',
    headers
  });
  if (response.status === 401 && !retried && !path.includes('/auth/login') && !path.includes('/auth/register')) {
    const refreshed = await tryRefreshSession();
    if (refreshed) return request(path, options, true);
    clearTokens();
  }
  if (response.status === 204) return null;
  const contentType = response.headers.get('content-type') || '';
  if (options.expectBlob) {
    if (!response.ok) throw new Error(`Download failed (${response.status})`);
    return response.blob();
  }
  const data = contentType.includes('application/json') ? await response.json() : await response.text();
  if (!response.ok) {
    const msg = typeof data === 'object' && data !== null
      ? data.message || data.title || data.error || `Request failed (${response.status})`
      : String(data || `Request failed (${response.status})`);
    const err = new Error(msg);
    err.status = response.status;
    err.code = typeof data === 'object' && data !== null ? data.error : undefined;
    err.payload = data;
    throw err;
  }
  return data;
}
export const api = {
  getProviders: () => request('/api/v1/auth/providers'),
  register: (payload) => request('/api/v1/auth/register', { method: 'POST', body: JSON.stringify(payload) }),
  login: (payload) => request('/api/v1/auth/login', { method: 'POST', body: JSON.stringify(payload) }),
  me: () => request('/api/v1/auth/me'),
  logout: () => request('/api/v1/auth/logout', { method: 'POST', body: JSON.stringify({ refreshToken: getRefreshToken() }) }),
  setupTwoFactor: (regenerate = false) =>
    request(`/api/v1/auth/2fa/setup${regenerate ? '?regenerate=true' : ''}`, { method: 'POST' }),
  enableTwoFactor: (code) => request('/api/v1/auth/2fa/enable', { method: 'POST', body: JSON.stringify({ code }) }),
  disableTwoFactor: (code) => request('/api/v1/auth/2fa/disable', { method: 'POST', body: JSON.stringify({ code }) }),
  regenerateRecoveryCodes: () => request('/api/v1/auth/2fa/recovery-codes', { method: 'POST' }),
  requestPasswordReset: (email) => request('/api/v1/auth/password-reset/request', { method: 'POST', body: JSON.stringify({ email }) }),
  confirmPasswordReset: (payload) => request('/api/v1/auth/password-reset/confirm', { method: 'POST', body: JSON.stringify(payload) }),
  analyzeSoil: (payload) => request('/api/v1/soil-samples/analyze', { method: 'POST', body: JSON.stringify(payload) }),
  listSamples: (params = {}) => {
    const qs = new URLSearchParams();
    Object.entries(params).forEach(([k, v]) => {
      if (v !== undefined && v !== null && v !== '') qs.set(k, String(v));
    });
    return request(`/api/v1/soil-samples?${qs.toString()}`);
  },
  getSample: (id) => request(`/api/v1/soil-samples/${id}`),
  deleteSample: (id) => request(`/api/v1/soil-samples/${id}`, { method: 'DELETE' }),
  getSimilarSamples: (id, topK = 5) => request(`/api/v1/soil-samples/${id}/similar?topK=${topK}`),
  vectorSearch: (payload) => request('/api/v1/soil-samples/vector-search', { method: 'POST', body: JSON.stringify(payload) }),
  uploadBatchCsv: (file) => {
    const form = new FormData();
    form.append('file', file);
    return request('/api/v1/soil-samples/batch-csv', { method: 'POST', body: form });
  },
  previewBatchCsv: (file) => {
    const form = new FormData();
    form.append('file', file);
    return request('/api/v1/soil-samples/batch-csv/preview', { method: 'POST', body: form });
  },
  approveSample: (id, qcStatus = 'Expert_Approved', notes = '') =>
    request(`/api/v1/soil-samples/${id}/approve`, {
      method: 'POST',
      body: JSON.stringify({ qcStatus, notes })
    }),
  recordOutcomeFeedback: (id, payload) =>
    request(`/api/v1/soil-samples/${id}/feedback`, {
      method: 'POST',
      body: JSON.stringify(payload)
    }),
  getOutcomeFeedbacks: (id) => request(`/api/v1/soil-samples/${id}/feedback`),
  getFieldValidationMetrics: () => request('/api/v1/soil-samples/validation-metrics'),
  downloadFieldValidationCsv: () => request('/api/v1/soil-samples/validation-outcomes.csv', { expectBlob: true }),
  downloadPdf: (id) => request(`/api/v1/soil-samples/${id}/report.pdf`, { expectBlob: true }),
  searchLocations: (q) => request(`/api/v1/geo/search?q=${encodeURIComponent(q)}`),
  lookupGeoClimate: (latitude, longitude) =>
    request('/api/v1/geo/climate', { method: 'POST', body: JSON.stringify({ latitude, longitude }) }),
  getSprayForecast: (lat, lon) =>
    request(`/api/v1/geo/forecast?lat=${encodeURIComponent(lat)}&lon=${encodeURIComponent(lon)}`),
  verifyReport: (sampleCode) => request(`/api/v1/verify/${encodeURIComponent(sampleCode)}`),
  analyzeVision: (file, { sampleType = 'soil', nitrogen = 60, ph = 6.8, ec = 1.2, organicCarbon = 0.75, language = 'en' }) => {
    const form = new FormData();
    form.append('file', file);
    form.append('sampleType', sampleType);
    form.append('nitrogen', String(nitrogen));
    form.append('ph', String(ph));
    form.append('ec', String(ec));
    form.append('organicCarbon', String(organicCarbon));
    form.append('language', language);
    return request('/api/v1/vision/analyze', { method: 'POST', body: form });
  },
  generateAdvisory: (soilSampleId, question = null, language = 'en', currency = 'PKR', targetCrop = null) =>
    request('/api/v1/advisory/generate', {
      method: 'POST',
      body: JSON.stringify({ soilSampleId, question, language, currency, targetCrop })
    }),
  listAdvisories: (sampleId) => request(`/api/v1/advisory/sample/${sampleId}`),
  getBenchmarks: () => request('/api/v1/models/benchmarks'),
  getGovernance: () => request('/api/v1/models/governance'),
  getAuditBundle: (sampleId) => request(`/api/v1/soil-samples/${sampleId}/audit-bundle`),
  getMcpTools: () => request('/api/v1/models/mcp-tools'),
  getDataDrift: () => request('/api/v1/models/drift'),
  getHealth: () => request('/api/v1/models/health'),
  getSecurityPosture: () => request('/api/v1/security/posture')
};