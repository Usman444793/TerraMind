import { useEffect, useState } from 'react';
import { useAuth } from '../context/AuthContext';
import { useTheme } from '../context/ThemeContext';
import { api } from '../services/api';
import {
  IconBadgeCheck,
  IconCamera,
  IconDownload,
  IconFileText,
  IconLeaf,
  IconLock,
  IconLogOut,
  IconMapPin,
  IconMenu,
  IconMoon,
  IconPlus,
  IconSearch,
  IconSparkles,
  IconSun,
  IconUpload,
  IconX,
  TerraMindLogo
} from '../components/Icons';
import { AnalysisResultSkeleton, BenchmarksSkeleton, TableSkeleton } from '../components/Skeletons';
import { ShapChart } from '../components/ShapChart';
import { SoilHealthGauge } from '../components/SoilHealthGauge';
import { SoilRadarChart } from '../components/SoilRadarChart';
import { NasaEnvironmentBar } from '../components/NasaEnvironmentBar';
import { EconomicRoiPanel } from '../components/EconomicRoiPanel';
import { TotpQrCard } from '../components/TotpQrCard';
import { FarmPlotMap } from '../components/FarmPlotMap';
import { WhatIfSimulator } from '../components/WhatIfSimulator';
import { RotationAndFeedbackPanel } from '../components/RotationAndFeedbackPanel';
import { SprayForecastStrip } from '../components/SprayForecastStrip';
import { ReportQrCard } from '../components/ReportQrCard';
import {
  CropProfitComparisonChart,
  FertilizerDosageChart,
  NutrientAdequacyChart,
  SoilHistoryTrendChart
} from '../components/AnalyticsCharts';
import { getFertilityPillClass } from '../utils/fertilityStyle';
import { MarkdownBlock } from '../components/MarkdownBlock';

const EMPTY_SOIL_FORM = {
  region: '',
  plotIdentifier: '',
  nitrogen: '',
  phosphorus: '',
  potassium: '',
  temperature: '',
  humidity: '',
  ph: '',
  rainfall: '',
  ec: '',
  organicCarbon: '',
  soilTexture: 'Loamy',
  season: 'Kharif',
  fieldNotes: ''
};

const SOIL_PRESETS = [
  {
    name: 'Optimal Alluvial Paddy',
    values: {
      region: 'Punjab Indus Basin',
      plotIdentifier: 'PLOT-IND-401A',
      nitrogen: 92, phosphorus: 48, potassium: 42,
      temperature: 24.5, humidity: 82, ph: 6.6, rainfall: 228,
      ec: 1.05, organicCarbon: 0.94, soilTexture: 'Clay', season: 'Kharif',
      fieldNotes: 'Canal-irrigated rice block; topsoil 0-15 cm sampled pre-transplanting.'
    }
  },
  {
    name: 'Saline-Sodic Hazard',
    values: {
      region: 'Sindh Lower Delta',
      plotIdentifier: 'PLOT-SND-902B',
      nitrogen: 44, phosphorus: 24, potassium: 28,
      temperature: 31.8, humidity: 54, ph: 8.8, rainfall: 58,
      ec: 5.15, organicCarbon: 0.32, soilTexture: 'Clay', season: 'Kharif',
      fieldNotes: 'White surface salt efflorescence observed; requires gypsum and leaching.'
    }
  },
  {
    name: 'Depleted Sandy Soil',
    values: {
      region: 'Thal Arid Plains',
      plotIdentifier: 'PLOT-THL-112C',
      nitrogen: 16, phosphorus: 14, potassium: 19,
      temperature: 33.4, humidity: 42, ph: 7.4, rainfall: 48,
      ec: 1.55, organicCarbon: 0.26, soilTexture: 'Sandy', season: 'Zaid',
      fieldNotes: 'Low organic carbon and nitrogen leaching; drip fertigation candidate.'
    }
  },
  {
    name: 'Temperate High-K Orchard',
    values: {
      region: 'Swat Highland Terrace',
      plotIdentifier: 'PLOT-SWT-308D',
      nitrogen: 28, phosphorus: 132, potassium: 198,
      temperature: 21.2, humidity: 90, ph: 6.1, rainfall: 115,
      ec: 0.72, organicCarbon: 1.18, soilTexture: 'Loamy', season: 'Perennial',
      fieldNotes: 'High potassium & organic matter orchard soil; apple/grapes suitability check.'
    }
  }
];

const NAV_TABS = [
  { id: 'workbench', label: 'Soil Health Check', shortLabel: 'Soil Health', Icon: IconLeaf, eyebrow: 'Step-by-Step Farm Guide', badge: 'Local Weather Connected', badgeTone: 'pill-emerald' },
  { id: 'vision', label: 'Photo Soil Check', shortLabel: 'Photo Check', Icon: IconCamera, eyebrow: 'Camera Screening (Experimental)', badge: 'Daylight Photo Assist', badgeTone: 'pill-amber' },
  { id: 'pgvector', label: 'Similar Farms Nearby', shortLabel: 'Nearby Farms', Icon: IconMapPin, eyebrow: 'Your Personal Soil Twins', badge: 'Account-Isolated Vector Index', badgeTone: 'pill-emerald' },
  { id: 'batch', label: 'Lab Sheet Upload', shortLabel: 'Lab Sheet', Icon: IconUpload, eyebrow: 'Multi-Field Spreadsheets', badge: 'Ready for Spreadsheet', badgeTone: 'pill-emerald' },
  { id: 'history', label: 'Past Farm Reports', shortLabel: 'Past Reports', Icon: IconFileText, eyebrow: 'Saved Records & Trend Charts', badge: 'Encrypted Private Archive', badgeTone: 'pill-info' },
  { id: 'benchmarks', label: 'Forecast Accuracy', shortLabel: 'Accuracy', Icon: IconBadgeCheck, eyebrow: 'How Reliable Are Our Tips?', badge: '156 Countries Verified', badgeTone: 'pill-emerald' },
  { id: 'security', label: 'Account & Safety', shortLabel: 'Safety', Icon: IconLock, eyebrow: 'QR MFA & Privacy Console', badge: 'Account Isolated', badgeTone: 'pill-emerald' }
];

export function DashboardPage({ initialTab = 'workbench', onBackHome }) {
  const { user, logout, refreshProfile, setUser } = useAuth();
  const { theme, toggleTheme } = useTheme();
  const [activeTab, setActiveTab] = useState(initialTab || 'workbench');
  const [mobileNavOpen, setMobileNavOpen] = useState(false);
  const [showInputModal, setShowInputModal] = useState(false);

  // Language (English / Urdu اردو) & Currency (PKR / USD)
  const [language, setLanguage] = useState('en');
  const [currency, setCurrency] = useState('PKR');
  const [speaking, setSpeaking] = useState(false);

  // Workbench State (empty by default with realistic placeholders; Quick Presets fill on demand)
  const [form, setForm] = useState(EMPTY_SOIL_FORM);
  const [showExtendedLab, setShowExtendedLab] = useState(false);
  const [extendedLab, setExtendedLab] = useState({
    sar: '',
    espPct: '',
    cecCmolKg: '',
    caCo3Pct: '',
    zincMgKg: '',
    ironMgKg: '',
    boronMgKg: '',
    sandPct: '',
    siltPct: '',
    clayPct: '',
    bulkDensityGCm3: '',
    soilDepthCm: '',
    phMethod: '',
    phosphorusMethod: '',
    labName: '',
    irrigationSource: '',
    waterEcDsM: '',
    waterSar: '',
    waterRscMeqL: ''
  });
  const [analyzing, setAnalyzing] = useState(false);
  const [result, setResult] = useState(null);
  const [approving, setApproving] = useState(false);
  const [approvalMsg, setApprovalMsg] = useState('');
  const [resultSubTab, setResultSubTab] = useState('overview');
  const [shapMode, setShapMode] = useState('fertility');
  const [workbenchError, setWorkbenchError] = useState('');

  // Free NASA POWER + Open-Meteo GPS Climate State
  const [geoLoading, setGeoLoading] = useState(false);
  const [geoTelemetry, setGeoTelemetry] = useState(null);
  const [showLocationModal, setShowLocationModal] = useState(() => !sessionStorage.getItem('tm_geo_prompt_seen'));

  // Vision + Lab Fusion State
  const [visionFile, setVisionFile] = useState(null);
  const [visionPreview, setVisionPreview] = useState('');
  const [visionSampleType, setVisionSampleType] = useState('soil');
  const [visionLoading, setVisionLoading] = useState(false);
  const [visionResult, setVisionResult] = useState(null);
  const [visionError, setVisionError] = useState('');

  // Gemini + MCP Follow-up Q&A State
  const [question, setQuestion] = useState('');
  const [askingAi, setAskingAi] = useState(false);
  const [downloadingPdf, setDownloadingPdf] = useState(false);

  // pgvector Similarity State
  const [similarData, setSimilarData] = useState(null);
  const [loadingSimilar, setLoadingSimilar] = useState(false);

  // Batch CSV State
  const [csvFile, setCsvFile] = useState(null);
  const [uploadingCsv, setUploadingCsv] = useState(false);
  const [previewingCsv, setPreviewingCsv] = useState(false);
  const [csvPreview, setCsvPreview] = useState(null);
  const [batchResult, setBatchResult] = useState(null);
  const [batchError, setBatchError] = useState('');

  // History State
  const [historyData, setHistoryData] = useState(null);
  const [loadingHistory, setLoadingHistory] = useState(false);
  const [historySearch, setHistorySearch] = useState('');
  const [historyFertility, setHistoryFertility] = useState('');

  // Benchmarks, Drift, Governance & MCP State
  const [benchmarks, setBenchmarks] = useState(null);
  const [governance, setGovernance] = useState(null);
  const [mcpTools, setMcpTools] = useState(null);
  const [driftData, setDriftData] = useState(null);
  const [sysHealth, setSysHealth] = useState(null);
  const [fieldValMetrics, setFieldValMetrics] = useState(null);
  const [loadingBench, setLoadingBench] = useState(false);

  // Security & RFC 6238 TOTP 2FA State
  const [securityPosture, setSecurityPosture] = useState(null);
  const [loadingSecurity, setLoadingSecurity] = useState(false);
  const [totpSetup, setTotpSetup] = useState(null);
  const [totpVerifyCode, setTotpVerifyCode] = useState('');
  const [totpMessage, setTotpMessage] = useState('');
  const [totpError, setTotpError] = useState('');
  const [recoveryCodes, setRecoveryCodes] = useState([]);

  // Offline Rural PWA Field Outbox Queue (strictly isolated per account)
  const offlineKey = `tm_offline_queue_${user?.id || 'anon'}`;
  const [offlineQueue, setOfflineQueue] = useState(() => {
    try {
      return JSON.parse(localStorage.getItem(offlineKey) || '[]');
    } catch {
      return [];
    }
  });
  const [syncingOffline, setSyncingOffline] = useState(false);

  const persistOfflineQueue = (items) => {
    setOfflineQueue(items);
    try {
      localStorage.setItem(offlineKey, JSON.stringify(items));
    } catch {
      // ignore storage quota errors
    }
  };

  const syncOfflineQueue = async () => {
    if (!offlineQueue.length || syncingOffline) return;
    setSyncingOffline(true);
    const remaining = [];
    let lastAnalyzed = null;
    for (const queued of offlineQueue) {
      try {
        lastAnalyzed = await api.analyzeSoil(queued.payload);
      } catch {
        remaining.push(queued);
      }
    }
    persistOfflineQueue(remaining);
    if (lastAnalyzed) {
      setResult(lastAnalyzed);
      setResultSubTab('overview');
    }
    setSyncingOffline(false);
  };

  useEffect(() => {
    const onOnline = () => {
      if (offlineQueue.length > 0) syncOfflineQueue();
    };
    window.addEventListener('online', onOnline);
    return () => window.removeEventListener('online', onOnline);
  });

  const handleShareWhatsApp = () => {
    if (!result) return;
    const rx = result.latestAdvisory?.fertilizerPrescription?.commercial_fertilizers_kg_ha;
    const roiTop = result.latestAdvisory?.economicRoi?.crops?.[0];
    const cur = result.latestAdvisory?.economicRoi?.currency || currency;
    const ureaBags = rx ? (Number(rx.urea_46_0_0 || 0) / 50).toFixed(1) : '—';
    const dapBags = rx ? (Number(rx.dap_18_46_0 || 0) / 50).toFixed(1) : '—';
    const mopBags = rx ? (Number(rx.mop_0_0_60 || 0) / 50).toFixed(1) : '—';
    const profitText = roiTop?.expected_net_profit != null ? `${cur} ${Math.round(roiTop.expected_net_profit).toLocaleString()}/ha` : '—';
    const verifyUrl = `${window.location.origin}/verify/${encodeURIComponent(result.sampleCode)}`;

    const msg =
      language === 'ur'
        ? `🌱 *TerraMind مٹی اور فصل رپورٹ (${result.sampleCode})*\n` +
          `📍 علاقہ: ${result.region || 'کھیت'}\n` +
          `✅ مٹی کی صحت: ${Math.round(result.soilHealthScore)}/100 (${result.fertilityClass})\n` +
          `🌾 بہترین فصل: ${result.topRecommendedCrop}\n` +
          `💰 متوقع خالص منافع: ${profitText}\n` +
          `🧪 کھاد فی ہیکٹر: یوریا ${ureaBags} بوری | ڈی اے پی ${dapBags} بوری | پوٹاش ${mopBags} بوری\n` +
          `🔒 تصدیقی لنک: ${verifyUrl}`
        : `🌱 *TerraMind Soil & Crop Report (${result.sampleCode})*\n` +
          `📍 Location: ${result.region || 'Field Plot'}\n` +
          `✅ Soil Health: ${Math.round(result.soilHealthScore)}/100 (${result.fertilityClass})\n` +
          `🌾 Top Crop: ${result.topRecommendedCrop}\n` +
          `💰 Est. Net Profit: ${profitText}\n` +
          `🧪 Fertilizer/ha: Urea ${ureaBags} bags | DAP ${dapBags} bags | MOP ${mopBags} bags\n` +
          `🔒 Verify authenticity: ${verifyUrl}`;

    window.open(`https://wa.me/?text=${encodeURIComponent(msg)}`, '_blank', 'noopener,noreferrer');
  };

  useEffect(() => {
    const onKeyDown = (e) => {
      if (e.key === 'Escape') {
        setMobileNavOpen(false);
        setShowInputModal(false);
      }
    };
    window.addEventListener('keydown', onKeyDown);
    return () => window.removeEventListener('keydown', onKeyDown);
  }, []);

  useEffect(() => {
    if (activeTab !== 'history') return;
    let cancelled = false;
    (async () => {
      try {
        const data = await api.listSamples({
          search: historySearch,
          fertilityClass: historyFertility,
          pageSize: 30
        });
        if (!cancelled) setHistoryData(data);
      } catch {
        if (!cancelled) setHistoryData({ total: 0, items: [] });
      } finally {
        if (!cancelled) setLoadingHistory(false);
      }
    })();
    return () => { cancelled = true; };
  }, [activeTab, historySearch, historyFertility]);

  useEffect(() => {
    if (activeTab !== 'benchmarks') return;
    let cancelled = false;
    api.getFieldValidationMetrics()
      .then((fv) => { if (!cancelled) setFieldValMetrics(fv); })
      .catch(() => {});
    if (benchmarks) return () => { cancelled = true; };
    Promise.all([api.getBenchmarks(), api.getMcpTools(), api.getHealth(), api.getDataDrift(), api.getGovernance()])
      .then(([b, m, h, d, g]) => {
        if (!cancelled) {
          setBenchmarks(b);
          setMcpTools(m);
          setSysHealth(h);
          setDriftData(d);
          setGovernance(g);
        }
      })
      .catch(() => {})
      .finally(() => { if (!cancelled) setLoadingBench(false); });
    return () => { cancelled = true; };
  }, [activeTab, benchmarks]);

  useEffect(() => {
    if (activeTab !== 'security') return;
    let cancelled = false;
    api.getSecurityPosture()
      .then((data) => { if (!cancelled) setSecurityPosture(data); })
      .catch(() => {})
      .finally(() => { if (!cancelled) setLoadingSecurity(false); });
    return () => { cancelled = true; };
  }, [activeTab]);

  const handleTabSwitch = (tabId) => {
    if (tabId === 'history') setLoadingHistory(true);
    if (tabId === 'benchmarks' && !benchmarks) setLoadingBench(true);
    if (tabId === 'security') setLoadingSecurity(true);
    setActiveTab(tabId);
  };

  // Free NASA POWER + Open-Meteo Climate Auto-Fill
  const fetchClimateForCoords = async (lat, lon, label = null) => {
    setGeoLoading(true);
    setWorkbenchError('');
    try {
      const data = await api.lookupGeoClimate(lat, lon);
      setGeoTelemetry(data);
      setForm((prev) => ({
        ...prev,
        region: label || data.resolved_location || `${lat.toFixed(2)}°N, ${lon.toFixed(2)}°E`,
        temperature: data.temperature ?? prev.temperature,
        humidity: data.humidity ?? prev.humidity,
        rainfall: data.rainfall ?? prev.rainfall,
        season: data.suggested_season || prev.season
      }));
    } catch (err) {
      setWorkbenchError(err.message || 'Could not fetch NASA/Open-Meteo telemetry.');
    } finally {
      setGeoLoading(false);
    }
  };

  const handleBrowserGps = () => {
    sessionStorage.setItem('tm_geo_prompt_seen', '1');
    setShowLocationModal(false);
    if (!navigator.geolocation) {
      setWorkbenchError('Browser GPS is not supported on this device; pick a regional button below.');
      return;
    }
    setGeoLoading(true);
    setWorkbenchError('');
    navigator.geolocation.getCurrentPosition(
      (pos) => fetchClimateForCoords(pos.coords.latitude, pos.coords.longitude, null),
      (err) => {
        setGeoLoading(false);
        const reason =
          err.code === 1
            ? 'Location permission was blocked in the browser — click the lock/location icon in your address bar to allow location, or pick a region button.'
            : 'Could not lock GPS signal — click any regional button to fetch live NASA POWER & Open-Meteo satellite climate data.';
        setWorkbenchError(reason);
      },
      { enableHighAccuracy: true, timeout: 12000, maximumAge: 60000 }
    );
  };

  // Auto-sync live GPS climate on entry if permission was already granted
  useEffect(() => {
    if (!navigator.permissions || !navigator.geolocation) return;
    navigator.permissions.query({ name: 'geolocation' }).then((status) => {
      if (status.state === 'granted') {
        sessionStorage.setItem('tm_geo_prompt_seen', '1');
        setShowLocationModal(false);
        navigator.geolocation.getCurrentPosition(
          (pos) => fetchClimateForCoords(pos.coords.latitude, pos.coords.longitude, null),
          () => {},
          { enableHighAccuracy: false, timeout: 8000, maximumAge: 300000 }
        );
      }
    }).catch(() => {});
  }, []);

  // 100% Free Browser Web Speech API Narration (English & Urdu)
  const toggleVoiceNarration = (text, lang) => {
    if (!('speechSynthesis' in window)) return;
    if (speaking) {
      window.speechSynthesis.cancel();
      setSpeaking(false);
      return;
    }
    if (!text) return;
    window.speechSynthesis.cancel();
    const utter = new SpeechSynthesisUtterance(text);
    utter.lang = lang === 'ur' ? 'ur-PK' : 'en-US';
    utter.rate = 0.96;
    utter.onend = () => setSpeaking(false);
    utter.onerror = () => setSpeaking(false);
    setSpeaking(true);
    window.speechSynthesis.speak(utter);
  };

  const optNum = (v) => (v === '' || v === null || v === undefined ? null : Number(v));

  const handleAgronomistApprove = async () => {
    if (!result?.id) return;
    setApproving(true);
    setApprovalMsg('');
    try {
      const res = await api.approveSample(result.id, 'Expert_Approved', 'Verified by agronomist via TerraMind LIMS console.');
      setResult((prev) => prev ? { ...prev, qcStatus: res.qcStatus, agronomistReviewRequired: res.agronomistReviewRequired, approvedAtUtc: res.approvedAtUtc } : prev);
      setApprovalMsg('Sample marked Expert_Approved in PostgreSQL LIMS audit log.');
    } catch (err) {
      setApprovalMsg(err.message || 'Sign-off failed.');
    } finally {
      setApproving(false);
    }
  };

  const handlePreviewCsv = async () => {
    if (!csvFile) return;
    setPreviewingCsv(true);
    setBatchError('');
    try {
      const prev = await api.previewBatchCsv(csvFile);
      setCsvPreview(prev);
    } catch (err) {
      setBatchError(err.message || 'CSV preview failed.');
    } finally {
      setPreviewingCsv(false);
    }
  };

  const handleAnalyze = async (e) => {
    e.preventDefault();
    setWorkbenchError('');
    setApprovalMsg('');
    setAnalyzing(true);
    try {
      const payload = {
        ...form,
        nitrogen: Number(form.nitrogen),
        phosphorus: Number(form.phosphorus),
        potassium: Number(form.potassium),
        temperature: Number(form.temperature),
        humidity: Number(form.humidity),
        ph: Number(form.ph),
        rainfall: Number(form.rainfall),
        ec: Number(form.ec),
        organicCarbon: Number(form.organicCarbon),
        sar: optNum(extendedLab.sar),
        espPct: optNum(extendedLab.espPct),
        cecCmolKg: optNum(extendedLab.cecCmolKg),
        caCo3Pct: optNum(extendedLab.caCo3Pct),
        zincMgKg: optNum(extendedLab.zincMgKg),
        ironMgKg: optNum(extendedLab.ironMgKg),
        boronMgKg: optNum(extendedLab.boronMgKg),
        sandPct: optNum(extendedLab.sandPct),
        siltPct: optNum(extendedLab.siltPct),
        clayPct: optNum(extendedLab.clayPct),
        bulkDensityGCm3: optNum(extendedLab.bulkDensityGCm3),
        soilDepthCm: optNum(extendedLab.soilDepthCm),
        phMethod: extendedLab.phMethod || null,
        phosphorusMethod: extendedLab.phosphorusMethod || null,
        labName: extendedLab.labName || null,
        irrigationSource: extendedLab.irrigationSource || null,
        waterEcDsM: optNum(extendedLab.waterEcDsM),
        waterSar: optNum(extendedLab.waterSar),
        waterRscMeqL: optNum(extendedLab.waterRscMeqL),
        generateAiAdvisory: true,
        language,
        currency,
        environmentalTelemetry: geoTelemetry
          ? {
              latitude: geoTelemetry.latitude,
              longitude: geoTelemetry.longitude,
              resolvedLocation: geoTelemetry.resolved_location,
              mode: geoTelemetry.mode,
              soilTemperatureC: geoTelemetry.soil_temperature_c,
              soilMoistureM3M3: geoTelemetry.soil_moisture_m3_m3,
              evapotranspirationEt0MmDay: geoTelemetry.evapotranspiration_et0_mm_day,
              solarRadiationMjM2Day: geoTelemetry.solar_radiation_mj_m2_day,
              windSpeedMs: geoTelemetry.wind_speed_m_s,
              dewPointC: geoTelemetry.dew_point_c,
              vaporPressureDeficitKpa: geoTelemetry.vapor_pressure_deficit_kpa,
              estimatedVegetationVigorIndex: geoTelemetry.estimated_vegetation_vigor_index,
              moistureStatus: geoTelemetry.moisture_status,
              sources: geoTelemetry.sources
            }
          : null
      };
      const res = await api.analyzeSoil(payload);
      setResult(res);
      setResultSubTab('overview');
      setShowInputModal(false);
      api.getSimilarSamples(res.id, 5).then(setSimilarData).catch(() => {});
    } catch (err) {
      if (typeof navigator !== 'undefined' && navigator.onLine === false) {
        persistOfflineQueue([
          ...offlineQueue,
          { id: Date.now(), queuedAt: new Date().toISOString(), region: form.region, payload: { ...form, language, currency } }
        ]);
        setShowInputModal(false);
        setWorkbenchError('You are offline — sample saved safely to your Offline Field Queue and will auto-sync when internet returns.');
      } else {
        setWorkbenchError(err.message || 'Analysis failed.');
      }
    } finally {
      setAnalyzing(false);
    }
  };

  const handleRegenerateAdvisory = async (customQ = null, nextLang = language, nextCurrency = currency, nextTargetCrop = null) => {
    if (!result?.id) return;
    setAskingAi(true);
    try {
      const adv = await api.generateAdvisory(result.id, customQ, nextLang, nextCurrency, nextTargetCrop);
      setResult((prev) => ({ ...prev, latestAdvisory: adv }));
      if (customQ) setQuestion('');
    } catch (err) {
      setWorkbenchError(err.message);
    } finally {
      setAskingAi(false);
    }
  };

  const handleVisionSubmit = async (e) => {
    e.preventDefault();
    if (!visionFile) return;
    setVisionError('');
    setVisionLoading(true);
    try {
      const res = await api.analyzeVision(visionFile, {
        sampleType: visionSampleType,
        nitrogen: Number(form.nitrogen),
        ph: Number(form.ph),
        ec: Number(form.ec),
        organicCarbon: Number(form.organicCarbon),
        language
      });
      setVisionResult(res);
    } catch (err) {
      setVisionError(err.message || 'Vision analysis failed.');
    } finally {
      setVisionLoading(false);
    }
  };

  const handleDownloadPdf = async (sampleId, sampleCode) => {
    setDownloadingPdf(true);
    try {
      const blob = await api.downloadPdf(sampleId);
      const url = URL.createObjectURL(blob);
      const a = document.createElement('a');
      a.href = url;
      a.download = `TerraMind-Report-${sampleCode || sampleId}.pdf`;
      document.body.appendChild(a);
      a.click();
      a.remove();
      URL.revokeObjectURL(url);
    } catch (err) {
      setWorkbenchError(err.message);
    } finally {
      setDownloadingPdf(false);
    }
  };

  const handleDownloadAuditBundle = async (sampleId, sampleCode) => {
    try {
      const bundle = await api.getAuditBundle(sampleId);
      const blob = new Blob([JSON.stringify(bundle, null, 2)], { type: 'application/json' });
      const url = URL.createObjectURL(blob);
      const a = document.createElement('a');
      a.href = url;
      a.download = `TerraMind-AuditBundle-${sampleCode || sampleId}.json`;
      document.body.appendChild(a);
      a.click();
      a.remove();
      URL.revokeObjectURL(url);
    } catch (err) {
      setWorkbenchError(err.message || 'Could not export reproducible audit bundle.');
    }
  };

  const handleVectorQuery = async () => {
    setLoadingSimilar(true);
    try {
      const data = await api.vectorSearch({
        nitrogen: Number(form.nitrogen),
        phosphorus: Number(form.phosphorus),
        potassium: Number(form.potassium),
        temperature: Number(form.temperature),
        humidity: Number(form.humidity),
        ph: Number(form.ph),
        rainfall: Number(form.rainfall),
        ec: Number(form.ec),
        organicCarbon: Number(form.organicCarbon),
        soilTexture: form.soilTexture,
        season: form.season,
        topK: 6
      });
      setSimilarData(data);
    } catch {
      setSimilarData(null);
    } finally {
      setLoadingSimilar(false);
    }
  };

  const handleBatchUpload = async (e) => {
    e.preventDefault();
    if (!csvFile) return;
    setBatchError('');
    setUploadingCsv(true);
    try {
      const res = await api.uploadBatchCsv(csvFile);
      setBatchResult(res);
    } catch (err) {
      setBatchError(err.message || 'CSV upload failed.');
    } finally {
      setUploadingCsv(false);
    }
  };

  const downloadSampleCsv = () => {
    const csv = [
      'N,P,K,temperature,humidity,ph,rainfall,ec,organic_carbon,soil_texture,season,region',
      '90,42,43,21.5,82,6.5,210,1.0,0.92,Clay,Kharif,Lahore Canal Block',
      '42,22,25,31.5,52,8.7,55,4.9,0.34,Clay,Kharif,Badin Saline Zone',
      '36,64,78,19.0,54,7.1,75,1.2,0.64,Loamy,Rabi,Chakwal Rainfed',
      '18,16,20,33.2,45,7.4,48,1.6,0.29,Sandy,Zaid,Bhakkar Sandy Loam'
    ].join('\n');
    const blob = new Blob([csv], { type: 'text/csv;charset=utf-8;' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = 'terramind_lab_batch_template.csv';
    a.click();
    URL.revokeObjectURL(url);
  };

  const inspectSampleFromHistory = async (id) => {
    setActiveTab('workbench');
    setAnalyzing(true);
    try {
      const detail = await api.getSample(id);
      setResult(detail);
      api.getSimilarSamples(id, 5).then(setSimilarData).catch(() => {});
    } catch (err) {
      setWorkbenchError(err.message);
    } finally {
      setAnalyzing(false);
    }
  };

  const handleSetup2fa = async (regenerate = false) => {
    setTotpMessage('');
    setTotpError('');
    try {
      const res = await api.setupTwoFactor(regenerate);
      setTotpSetup(res);
    } catch (err) {
      setTotpError(err.message || 'Unable to generate MFA QR code.');
    }
  };

  const handleEnable2fa = async (e) => {
    e.preventDefault();
    setTotpMessage('');
    setTotpError('');
    try {
      const res = await api.enableTwoFactor(totpVerifyCode);
      setTotpMessage(res.message || 'Two-Factor Authentication activated.');
      setRecoveryCodes(Array.isArray(res.recoveryCodes) ? res.recoveryCodes : []);
      setTotpVerifyCode('');
      setTotpSetup(null);
      if (res.user && typeof setUser === 'function') {
        setUser(res.user);
      } else if (typeof refreshProfile === 'function') {
        await refreshProfile();
      }
    } catch (err) {
      setTotpError(err.message || 'Invalid 6-digit Authenticator code.');
    }
  };

  const handleRegenerateRecoveryCodes = async () => {
    setTotpMessage('');
    setTotpError('');
    try {
      const res = await api.regenerateRecoveryCodes();
      setRecoveryCodes(Array.isArray(res.recoveryCodes) ? res.recoveryCodes : []);
      setTotpMessage(res.message || 'Fresh MFA recovery codes generated.');
    } catch (err) {
      setTotpError(err.message || 'Unable to regenerate recovery codes.');
    }
  };

  const handleDisable2fa = async (code) => {
    setTotpMessage('');
    setTotpError('');
    try {
      const res = await api.disableTwoFactor(code);
      setTotpMessage(res.message || 'Two-Factor Authentication disabled.');
      setRecoveryCodes([]);
      setTotpSetup(null);
      if (res.user && typeof setUser === 'function') {
        setUser(res.user);
      } else if (typeof refreshProfile === 'function') {
        await refreshProfile();
      }
      return true;
    } catch (err) {
      setTotpError(err.message || 'Invalid 6-digit code. Could not disable 2FA.');
      return false;
    }
  };

  const advisoryIsUrdu = (result?.latestAdvisory?.language || language) === 'ur';

  return (
    <div className="dash-shell">
      {/* Live GPS Permission Popup Modal */}
      {showLocationModal && (
        <div
          style={{
            position: 'fixed',
            inset: 0,
            zIndex: 100,
            background: 'rgba(0, 0, 0, 0.78)',
            backdropFilter: 'blur(10px)',
            display: 'flex',
            alignItems: 'center',
            justifyContent: 'center',
            padding: 20
          }}
        >
          <div className="glass-panel-crimson" style={{ maxWidth: 480, width: '100%', padding: 30, boxShadow: '0 24px 64px rgba(0,0,0,0.8)' }}>
            <div className="micro-eyebrow" style={{ marginBottom: 10 }}>LIVE SATELLITE TELEMETRY • 100% FREE</div>
            <h2 style={{ fontSize: '1.45rem', fontWeight: 800, color: 'var(--text-strong)', marginBottom: 10 }}>
              Enable Live Location for NASA POWER &amp; Open-Meteo?
            </h2>
            <p style={{ fontSize: '0.88rem', color: 'var(--chrome)', marginBottom: 22, lineHeight: 1.65 }}>
              Allow TerraMind to read your GPS coordinates so we can automatically fetch live local temperature, relative humidity, rainfall, Copernicus soil moisture, solar radiation, and your district name. Your coordinates are never sold or stored without your consent.
            </p>
            <div style={{ display: 'flex', gap: 12, flexWrap: 'wrap' }}>
              <button type="button" className="btn btn-crimson" style={{ flex: 1 }} onClick={handleBrowserGps}>
                Allow Live GPS &amp; Fetch Climate
              </button>
              <button
                type="button"
                className="btn btn-chrome"
                onClick={() => {
                  sessionStorage.setItem('tm_geo_prompt_seen', '1');
                  setShowLocationModal(false);
                }}
              >
                Use Manual / Presets
              </button>
            </div>
          </div>
        </div>
      )}

      {/* Clean 2-Tier Sticky Emerald + Obsidian Portal Header (Zero Wrapping, Consistent Height Controls) */}
      <header className="portal-header">
        {/* Tier 1: Brand + Global Controls */}
        <div className="portal-top-row">
          <div style={{ display: 'flex', alignItems: 'center', gap: 10 }}>
            <button
              type="button"
              className="mobile-menu-btn"
              aria-label={mobileNavOpen ? 'Close navigation menu' : 'Open navigation menu'}
              aria-expanded={mobileNavOpen}
              onClick={() => setMobileNavOpen((prev) => !prev)}
            >
              {mobileNavOpen ? <IconX size={18} /> : <IconMenu size={18} />}
            </button>
            <button
              type="button"
              onClick={onBackHome}
              style={{ display: 'inline-flex', alignItems: 'center', gap: 10, textAlign: 'left' }}
            >
              <TerraMindLogo size={32} />
              <span className="font-display" style={{ fontWeight: 800, fontSize: 17, letterSpacing: '0.06em', color: 'var(--text-strong)' }}>
                TerraMind
              </span>
            </button>
            <span
              className="font-mono portal-desktop-nav"
              style={{
                fontSize: 10.5,
                padding: '3px 10px',
                borderRadius: 9999,
                background: 'var(--primary-container)',
                color: 'var(--on-primary-container)',
                letterSpacing: '0.08em',
                fontWeight: 600
              }}
            >
              FARMER PORTAL
            </span>
          </div>

          <div className="portal-utility-group">
            <div className="seg-pill" role="group" aria-label="Language">
              <button
                type="button"
                className={language === 'en' ? 'active' : ''}
                onClick={() => {
                  setLanguage('en');
                  if (result?.id) handleRegenerateAdvisory(null, 'en', currency);
                }}
              >
                EN
              </button>
              <button
                type="button"
                className={language === 'ur' ? 'active' : ''}
                onClick={() => {
                  setLanguage('ur');
                  if (result?.id) handleRegenerateAdvisory(null, 'ur', currency);
                }}
              >
                اردو
              </button>
            </div>

            <div className="seg-pill" role="group" aria-label="Currency">
              <button
                type="button"
                className={currency === 'PKR' ? 'active' : ''}
                onClick={() => {
                  setCurrency('PKR');
                  if (result?.id) handleRegenerateAdvisory(null, language, 'PKR');
                }}
              >
                PKR
              </button>
              <button
                type="button"
                className={currency === 'USD' ? 'active' : ''}
                onClick={() => {
                  setCurrency('USD');
                  if (result?.id) handleRegenerateAdvisory(null, language, 'USD');
                }}
              >
                USD
              </button>
            </div>

            <button
              type="button"
              onClick={toggleTheme}
              aria-label={`Switch to ${theme === 'dark' ? 'light' : 'dark'} mode`}
              title={`Switch to ${theme === 'dark' ? 'light' : 'dark'} mode`}
              className="portal-icon-btn"
            >
              {theme === 'dark' ? <IconSun size={15} /> : <IconMoon size={15} />}
            </button>

            <span className="portal-divider portal-desktop-nav" aria-hidden="true" />

            <div className="portal-user-pill">
              <span
                style={{
                  width: 8,
                  height: 8,
                  borderRadius: 9999,
                  background: 'var(--secondary)',
                  flexShrink: 0
                }}
                aria-hidden="true"
              />
              <span style={{ fontSize: 12, fontWeight: 600, color: 'var(--text-strong)', maxWidth: 165, overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}>
                {user?.fullName || 'Farmer & Advisor'}
              </span>
              <button
                type="button"
                onClick={logout}
                aria-label="Sign Out"
                title="Sign Out"
                className="portal-signout-btn"
              >
                <IconLogOut size={13} />
              </button>
            </div>
          </div>
        </div>

        {/* Tier 2: Full-Width Clean Single-Row Module Pill Navigation Bar (Desktop) */}
        <div className="portal-nav-strip">
          <div className="portal-nav-strip-inner">
            <nav aria-label="Farmer Portal" className="portal-pill-nav">
              {NAV_TABS.map((tab) => {
                const TabIcon = tab.Icon;
                return (
                  <button
                    key={tab.id}
                    type="button"
                    aria-label={tab.label}
                    title={tab.label}
                    onClick={() => {
                      handleTabSwitch(tab.id);
                      setMobileNavOpen(false);
                    }}
                    className={`portal-pill-tab ${activeTab === tab.id ? 'active' : ''}`}
                  >
                    <span style={{ display: 'inline-flex', alignItems: 'center', flexShrink: 0 }} aria-hidden="true">
                      <TabIcon size={14} />
                    </span>
                    <span>{tab.shortLabel}</span>
                  </button>
                );
              })}
            </nav>

            <span className={`pill ${NAV_TABS.find((t) => t.id === activeTab)?.badgeTone || 'pill-emerald'}`} style={{ flexShrink: 0 }}>
              <span className="status-dot" style={{ background: 'currentColor' }} />
              {activeTab === 'workbench' && geoTelemetry
                ? `Weather Live: ${geoTelemetry.resolved_location || 'Synced'}`
                : NAV_TABS.find((t) => t.id === activeTab)?.badge}
            </span>
          </div>
        </div>

        {/* Collapsible Mobile Navigation Drawer */}
        {mobileNavOpen && (
          <nav aria-label="Mobile navigation" className="portal-mobile-drawer">
            {NAV_TABS.map((tab) => {
              const TabIcon = tab.Icon;
              return (
                <button
                  key={`mob-${tab.id}`}
                  type="button"
                  onClick={() => {
                    handleTabSwitch(tab.id);
                    setMobileNavOpen(false);
                  }}
                  className={`portal-pill-tab ${activeTab === tab.id ? 'active' : ''}`}
                  style={{ justifyContent: 'flex-start', padding: '10px 14px', height: 'auto' }}
                >
                  <TabIcon size={16} />
                  <span>{tab.label}</span>
                </button>
              );
            })}
          </nav>
        )}
      </header>

      {/* Main Full-Width Bento Workspace */}
      <div className="dash-content-wrap">
        <main className="dash-main">
          {/* Active Module Context Banner */}
          <div
            style={{
              display: 'flex',
              alignItems: 'center',
              justifyContent: 'space-between',
              flexWrap: 'wrap',
              gap: 14,
              marginBottom: 20,
              paddingBottom: 14,
              borderBottom: '1px solid var(--border)'
            }}
          >
            <div>
              <span className="micro-eyebrow">
                {NAV_TABS.find((t) => t.id === activeTab)?.eyebrow || 'Farmer Portal'}
              </span>
              <h1 className="font-display" style={{ fontSize: 'clamp(22px, 2.4vw, 27px)', fontWeight: 800, color: 'var(--text-strong)', lineHeight: 1.2, marginTop: 4 }}>
                {NAV_TABS.find((t) => t.id === activeTab)?.label || 'Soil Health Check'}
              </h1>
            </div>

            {activeTab === 'workbench' && (
              <button
                type="button"
                className="btn btn-crimson"
                style={{ padding: '9px 18px', fontSize: 13 }}
                onClick={() => setShowInputModal(true)}
              >
                <IconPlus size={15} />
                <span>{result ? 'Edit / New Soil Test' : 'Enter Soil Test'}</span>
              </button>
            )}
          </div>
        {/* ==================== TAB 1: SOIL WORKBENCH ==================== */}
        {activeTab === 'workbench' && (
          <div>
            {/* Compact Preset Strip (No duplicate heading) */}
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 12, marginBottom: 14 }}>
              <span className="micro-eyebrow">QUICK SOIL PRESETS • NASA POWER • SHAP • GEMINI MCP</span>
              <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
                {SOIL_PRESETS.map((preset) => (
                  <button
                    key={preset.name}
                    type="button"
                    className="btn btn-chrome"
                    style={{ padding: '7px 14px', fontSize: '0.74rem' }}
                    onClick={() => setForm(preset.values)}
                  >
                    {preset.name}
                  </button>
                ))}
              </div>
            </div>

            {/* Dynamic Global Location Search + Live 6-Card Uniform NASA POWER & Open-Meteo Bar */}
            <NasaEnvironmentBar
              geoTelemetry={geoTelemetry}
              geoLoading={geoLoading}
              onUseGps={handleBrowserGps}
              onSelectCoordinates={(lat, lon, label) => fetchClimateForCoords(lat, lon, label)}
            />

            {/* 7-Day Free Open-Meteo Spray, Urea & Irrigation Weather Planner */}
            <SprayForecastStrip
              latitude={geoTelemetry?.latitude}
              longitude={geoTelemetry?.longitude}
              locationLabel={geoTelemetry?.resolved_location || form.region}
            />

            {/* Offline Rural PWA Field Queue Banner */}
            {offlineQueue.length > 0 && (
              <div
                className="glass-panel"
                style={{
                  padding: '12px 16px',
                  marginBottom: 16,
                  display: 'flex',
                  justifyContent: 'space-between',
                  alignItems: 'center',
                  flexWrap: 'wrap',
                  gap: 10,
                  borderColor: 'var(--amber)'
                }}
              >
                <span style={{ fontSize: '0.82rem', color: 'var(--text-strong)' }}>
                  <strong>Offline Field Queue:</strong> {offlineQueue.length} soil test(s) saved locally and ready to sync.
                </span>
                <button type="button" disabled={syncingOffline} className="btn btn-crimson" style={{ padding: '6px 14px', fontSize: '0.76rem' }} onClick={syncOfflineQueue}>
                  {syncingOffline ? 'Syncing...' : 'Sync Queued Samples Now'}
                </button>
              </div>
            )}

            {workbenchError && (
              <div style={{ padding: '12px 16px', borderRadius: 12, background: 'var(--crimson-soft)', border: '1px solid rgba(212,21,20,0.45)', color: '#ff8e8d', marginBottom: 18, fontSize: '0.85rem' }}>
                {workbenchError}
              </div>
            )}

            {/* Slide-Over Modal Drawer for Soil Test Input Form */}
            {showInputModal && (
              <div
                className="soil-modal-backdrop"
                role="dialog"
                aria-modal="true"
                aria-label="Enter Soil Test Numbers"
                onClick={(e) => {
                  if (e.target === e.currentTarget) setShowInputModal(false);
                }}
              >
                <div className="soil-modal-panel">
                  <div className="soil-modal-header">
                    <div>
                      <span className="micro-eyebrow" style={{ marginBottom: 2 }}>SOIL LABORATORY SLIP INPUT</span>
                      <h2 className="font-display" style={{ fontSize: 18, fontWeight: 800, color: 'var(--text-strong)', lineHeight: 1.2 }}>
                        Your Soil Test Numbers
                      </h2>
                    </div>
                    <button
                      type="button"
                      className="portal-icon-btn"
                      aria-label="Close soil input drawer"
                      onClick={() => setShowInputModal(false)}
                    >
                      <IconX size={16} />
                    </button>
                  </div>

                  <div className="soil-modal-body">
                    <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 6, flexWrap: 'wrap', marginBottom: 12 }}>
                      <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap' }}>
                        {SOIL_PRESETS.map((preset) => (
                          <button
                            key={preset.name}
                            type="button"
                            className="btn btn-chrome"
                            style={{ padding: '5px 10px', fontSize: '0.7rem' }}
                            onClick={() => setForm(preset.values)}
                          >
                            {preset.name}
                          </button>
                        ))}
                      </div>
                      <button
                        type="button"
                        className="btn btn-ghost"
                        style={{ padding: '4px 10px', fontSize: '0.7rem', color: 'var(--muted)' }}
                        onClick={() => setForm(EMPTY_SOIL_FORM)}
                      >
                        Clear
                      </button>
                    </div>

                    <form id="soil-input-form" onSubmit={handleAnalyze} style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
                      {/* Section 1: Field & Location */}
                      <div className="soil-modal-section">
                        <div className="soil-modal-section-title">1. Field &amp; Location Identification</div>
                        <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 10 }}>
                          <div>
                            <label className="field-label">Region / Weather Zone</label>
                            <input className="input-dark" placeholder="e.g. Faisalabad, Punjab" value={form.region} onChange={(e) => setForm({ ...form, region: e.target.value })} />
                          </div>
                          <div>
                            <label className="field-label">Field / Plot Name (Private)</label>
                            <input className="input-dark" placeholder="e.g. PLOT-IND-401A" value={form.plotIdentifier} onChange={(e) => setForm({ ...form, plotIdentifier: e.target.value })} />
                          </div>
                        </div>
                      </div>

                      {/* Section 2: Soil Chemistry & Nutrients */}
                      <div className="soil-modal-section">
                        <div className="soil-modal-section-title">2. Core Soil Lab Chemistry</div>
                        <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr 1fr', gap: 10 }}>
                          <div>
                            <label className="field-label">Nitrogen (N kg/ha)</label>
                            <input type="number" step="0.1" min="0" max="400" placeholder="e.g. 60" className="input-dark font-mono" value={form.nitrogen} onChange={(e) => setForm({ ...form, nitrogen: e.target.value })} required />
                          </div>
                          <div>
                            <label className="field-label">Phosphorus (P kg/ha)</label>
                            <input type="number" step="0.1" min="0" max="300" placeholder="e.g. 35" className="input-dark font-mono" value={form.phosphorus} onChange={(e) => setForm({ ...form, phosphorus: e.target.value })} required />
                          </div>
                          <div>
                            <label className="field-label">Potassium (K kg/ha)</label>
                            <input type="number" step="0.1" min="0" max="400" placeholder="e.g. 55" className="input-dark font-mono" value={form.potassium} onChange={(e) => setForm({ ...form, potassium: e.target.value })} required />
                          </div>
                        </div>

                        <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr 1fr', gap: 10 }}>
                          <div>
                            <label className="field-label">Soil Acidity (pH)</label>
                            <input type="number" step="0.05" min="2.5" max="11.5" placeholder="e.g. 7.6" className="input-dark font-mono" value={form.ph} onChange={(e) => setForm({ ...form, ph: e.target.value })} required />
                          </div>
                          <div>
                            <label className="field-label" title="USDA saturation-paste extract ECe (dS/m) used for Maas-Hoffman salinity yield thresholds. If your lab reports 1:5 soil:water EC, multiply by ~5–7 before entry.">
                              Salinity ECe (dS/m)
                            </label>
                            <input type="number" step="0.05" min="0" max="25" placeholder="e.g. 1.2" className="input-dark font-mono" value={form.ec} onChange={(e) => setForm({ ...form, ec: e.target.value })} required />
                          </div>
                          <div>
                            <label className="field-label">Organic Carbon (%)</label>
                            <input type="number" step="0.01" min="0" max="45" placeholder="e.g. 0.75" className="input-dark font-mono" value={form.organicCarbon} onChange={(e) => setForm({ ...form, organicCarbon: e.target.value })} required />
                          </div>
                        </div>
                      </div>

                      {/* Section 3: Climate, Texture & Irrigation */}
                      <div className="soil-modal-section">
                        <div className="soil-modal-section-title">3. Climate, Texture &amp; Irrigation</div>
                        <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr 1fr', gap: 10 }}>
                          <div>
                            <label className="field-label">Temp (°C) {geoTelemetry ? '• NASA' : ''}</label>
                            <input type="number" step="0.1" min="-10" max="60" placeholder="e.g. 24.5" className="input-dark font-mono" value={form.temperature} onChange={(e) => setForm({ ...form, temperature: e.target.value })} required />
                          </div>
                          <div>
                            <label className="field-label">Humidity (%) {geoTelemetry ? '• NASA' : ''}</label>
                            <input type="number" step="0.1" min="0" max="100" placeholder="e.g. 65" className="input-dark font-mono" value={form.humidity} onChange={(e) => setForm({ ...form, humidity: e.target.value })} required />
                          </div>
                          <div>
                            <label className="field-label">Rainfall (mm) {geoTelemetry ? '• NASA' : ''}</label>
                            <input type="number" step="0.5" min="0" max="5000" placeholder="e.g. 120" className="input-dark font-mono" value={form.rainfall} onChange={(e) => setForm({ ...form, rainfall: e.target.value })} required />
                          </div>
                        </div>

                        <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr 1fr', gap: 10 }}>
                          <div>
                            <label className="field-label">Soil Texture</label>
                            <select className="select-dark" value={form.soilTexture} onChange={(e) => setForm({ ...form, soilTexture: e.target.value })}>
                              {['Loamy', 'Clay', 'Sandy', 'Silty', 'Alluvial'].map((t) => <option key={t} value={t}>{t}</option>)}
                            </select>
                          </div>
                          <div>
                            <label className="field-label">Cropping Season</label>
                            <select className="select-dark" value={form.season} onChange={(e) => setForm({ ...form, season: e.target.value })}>
                              {['Kharif', 'Rabi', 'Zaid', 'Perennial'].map((s) => <option key={s} value={s}>{s}</option>)}
                            </select>
                          </div>
                          <div>
                            <label className="field-label">Irrigation Source</label>
                            <select className="select-dark" value={extendedLab.irrigationSource} onChange={(e) => setExtendedLab({ ...extendedLab, irrigationSource: e.target.value })}>
                              <option value="">Unspecified</option>
                              <option value="canal">Canal Irrigated</option>
                              <option value="tubewell">Tubewell</option>
                              <option value="conjunctive">Canal + Tubewell</option>
                              <option value="drip">Drip</option>
                              <option value="sprinkler">Sprinkler</option>
                              <option value="rainfed">Rainfed (Barani)</option>
                            </select>
                          </div>
                        </div>
                      </div>

                      <div>
                        <button
                          type="button"
                          onClick={() => setShowExtendedLab((v) => !v)}
                          className="btn btn-chrome"
                          style={{
                            width: '100%',
                            justifyContent: 'space-between',
                            padding: '10px 14px',
                            fontSize: '0.76rem',
                            borderRadius: 12,
                            whiteSpace: 'normal',
                            textAlign: 'left',
                            gap: 10
                          }}
                        >
                          <span>Extended Lab Chemistry &amp; LIMS Methods (SAR, ESP, CEC, Zn, Fe, B, ECw/RSC)</span>
                          <span className="font-mono" style={{ flexShrink: 0 }}>{showExtendedLab ? 'Hide ▲' : 'Optional ▼'}</span>
                        </button>

                        {showExtendedLab && (
                          <div
                            style={{
                              marginTop: 10,
                              padding: 14,
                              borderRadius: 12,
                              background: 'var(--card-inner)',
                              border: '1px solid var(--border)',
                              display: 'flex',
                              flexDirection: 'column',
                              gap: 10
                            }}
                          >
                            <div className="font-mono" style={{ fontSize: '0.66rem', color: 'var(--accent-amber-text)' }}>
                              Leave blank if unmeasured — absent parameters remain explicit NULL (never treated as 0).
                            </div>
                            <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr 1fr', gap: 8 }}>
                              <div>
                                <label className="field-label">SAR</label>
                                <input type="number" step="0.1" min="0" max="150" placeholder="e.g. 3.0" className="input-dark font-mono" value={extendedLab.sar} onChange={(e) => setExtendedLab({ ...extendedLab, sar: e.target.value })} />
                              </div>
                              <div>
                                <label className="field-label">ESP (%)</label>
                                <input type="number" step="0.1" min="0" max="100" placeholder="e.g. 4.0" className="input-dark font-mono" value={extendedLab.espPct} onChange={(e) => setExtendedLab({ ...extendedLab, espPct: e.target.value })} />
                              </div>
                              <div>
                                <label className="field-label">CEC (cmol+/kg)</label>
                                <input type="number" step="0.1" min="0" max="120" placeholder="e.g. 12.0" className="input-dark font-mono" value={extendedLab.cecCmolKg} onChange={(e) => setExtendedLab({ ...extendedLab, cecCmolKg: e.target.value })} />
                              </div>
                              <div>
                                <label className="field-label">CaCO₃ (%)</label>
                                <input type="number" step="0.1" min="0" max="80" placeholder="e.g. 8.0" className="input-dark font-mono" value={extendedLab.caCo3Pct} onChange={(e) => setExtendedLab({ ...extendedLab, caCo3Pct: e.target.value })} />
                              </div>
                              <div>
                                <label className="field-label">Zn (DTPA mg/kg)</label>
                                <input type="number" step="0.05" min="0" max="100" placeholder="e.g. 0.8" className="input-dark font-mono" value={extendedLab.zincMgKg} onChange={(e) => setExtendedLab({ ...extendedLab, zincMgKg: e.target.value })} />
                              </div>
                              <div>
                                <label className="field-label">Fe (DTPA mg/kg)</label>
                                <input type="number" step="0.1" min="0" max="500" placeholder="e.g. 5.5" className="input-dark font-mono" value={extendedLab.ironMgKg} onChange={(e) => setExtendedLab({ ...extendedLab, ironMgKg: e.target.value })} />
                              </div>
                              <div>
                                <label className="field-label">Boron (mg/kg)</label>
                                <input type="number" step="0.05" min="0" max="30" placeholder="e.g. 0.6" className="input-dark font-mono" value={extendedLab.boronMgKg} onChange={(e) => setExtendedLab({ ...extendedLab, boronMgKg: e.target.value })} />
                              </div>
                              <div>
                                <label className="field-label">pH Method</label>
                                <select className="select-dark" value={extendedLab.phMethod} onChange={(e) => setExtendedLab({ ...extendedLab, phMethod: e.target.value })}>
                                  <option value="">Unspecified</option>
                                  <option value="H2O 1:1">H2O (1:1)</option>
                                  <option value="Saturated Paste">Saturated Paste</option>
                                  <option value="CaCl2 1:5">CaCl2 (1:5)</option>
                                </select>
                              </div>
                              <div>
                                <label className="field-label">P Extraction</label>
                                <select className="select-dark" value={extendedLab.phosphorusMethod} onChange={(e) => setExtendedLab({ ...extendedLab, phosphorusMethod: e.target.value })}>
                                  <option value="">Unspecified</option>
                                  <option value="Olsen">Olsen (NaHCO₃ — Alkaline)</option>
                                  <option value="AB-DTPA">AB-DTPA (Calcareous)</option>
                                  <option value="Bray-1">Bray-1 (Acidic)</option>
                                  <option value="Mehlich-3">Mehlich-3</option>
                                </select>
                              </div>
                              <div>
                                <label className="field-label">Depth (cm)</label>
                                <input type="number" step="1" min="5" max="300" placeholder="e.g. 15" className="input-dark font-mono" value={extendedLab.soilDepthCm} onChange={(e) => setExtendedLab({ ...extendedLab, soilDepthCm: e.target.value })} />
                              </div>
                              <div>
                                <label className="field-label">Water ECw (dS/m)</label>
                                <input type="number" step="0.1" min="0" max="20" placeholder="e.g. 1.0" className="input-dark font-mono" value={extendedLab.waterEcDsM} onChange={(e) => setExtendedLab({ ...extendedLab, waterEcDsM: e.target.value })} />
                              </div>
                              <div>
                                <label className="field-label">Water SARw</label>
                                <input type="number" step="0.1" min="0" max="60" placeholder="e.g. 4.0" className="input-dark font-mono" value={extendedLab.waterSar} onChange={(e) => setExtendedLab({ ...extendedLab, waterSar: e.target.value })} />
                              </div>
                              <div>
                                <label className="field-label">Water RSC (meq/L)</label>
                                <input type="number" step="0.1" min="0" max="25" placeholder="e.g. 1.2" className="input-dark font-mono" value={extendedLab.waterRscMeqL} onChange={(e) => setExtendedLab({ ...extendedLab, waterRscMeqL: e.target.value })} />
                              </div>
                            </div>
                          </div>
                        )}
                      </div>

                      <div>
                        <label className="field-label">Field Notes (Encrypted at Rest with AES-256-GCM)</label>
                        <textarea className="textarea-dark" style={{ minHeight: 68 }} placeholder="Optional notes: canal-irrigated block, topsoil 0–15 cm, prior crop history..." value={form.fieldNotes} onChange={(e) => setForm({ ...form, fieldNotes: e.target.value })} />
                      </div>
                    </form>
                  </div>
                  <div className="soil-modal-footer">
                    <button type="submit" form="soil-input-form" disabled={analyzing} className="btn btn-crimson" style={{ width: '100%', padding: '12px 20px' }}>
                      <IconSparkles size={17} />
                      {analyzing ? 'Running ML + SHAP + NASA + ROI...' : `Analyze Soil & Fuse NASA Data (${language === 'ur' ? 'اردو' : 'EN'} • ${currency})`}
                    </button>
                  </div>
                </div>
              </div>
            )}

            {/* FULL-WIDTH EXECUTIVE DASHBOARD (Input Form Opens Cleanly via Modal Button!) */}
            {analyzing ? (
              <AnalysisResultSkeleton />
            ) : result ? (
              <div style={{ display: 'flex', flexDirection: 'column', gap: 18 }}>
                {/* OOD Guard + Quick Actions Command Bar */}
                <div
                  className="glass-panel"
                  style={{
                    padding: '12px 18px',
                    display: 'flex',
                    justifyContent: 'space-between',
                    alignItems: 'center',
                    flexWrap: 'wrap',
                    gap: 10,
                    borderColor: String(result.modelMetadata?.ood_status || '').includes('Warning')
                      ? 'rgba(212,21,20,0.6)'
                      : 'rgba(16,185,129,0.32)'
                  }}
                >
                  <div style={{ display: 'flex', alignItems: 'center', gap: 10, flexWrap: 'wrap' }}>
                    <span className="font-mono" style={{ fontSize: '0.74rem', color: 'var(--chrome)' }}>
                      OOD Guard: <strong style={{ color: String(result.modelMetadata?.ood_status || '').includes('Warning') ? '#ff6b6a' : '#34d399' }}>{result.modelMetadata?.ood_status || 'In-Domain Verified'}</strong>
                    </span>
                    <span className="pill pill-chrome font-mono" style={{ fontSize: '0.68rem' }}>
                      N:{form.nitrogen} · P:{form.phosphorus} · K:{form.potassium} · pH:{form.ph} · EC:{form.ec}
                    </span>
                  </div>
                  <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
                    <button
                      type="button"
                      className="btn btn-chrome"
                      style={{ padding: '6px 12px', fontSize: '0.73rem' }}
                      onClick={() => setShowInputModal(true)}
                    >
                      <IconPlus size={14} /> Edit Soil Inputs
                    </button>
                    <button
                      type="button"
                      className="btn btn-chrome"
                      style={{ padding: '6px 12px', fontSize: '0.73rem' }}
                      onClick={() => toggleVoiceNarration(result.latestAdvisory?.voiceSummaryText, result.latestAdvisory?.language)}
                    >
                      {speaking ? 'Stop Voice' : 'Listen (Voice)'}
                    </button>
                    <button
                      type="button"
                      className="btn btn-chrome"
                      style={{ padding: '6px 12px', fontSize: '0.73rem' }}
                      disabled={askingAi}
                      onClick={() => {
                        const next = advisoryIsUrdu ? 'en' : 'ur';
                        setLanguage(next);
                        handleRegenerateAdvisory(null, next, currency);
                      }}
                    >
                      {advisoryIsUrdu ? 'English' : 'اردو'}
                    </button>
                    <button
                      type="button"
                      disabled={approving}
                      className="btn btn-chrome"
                      style={{ padding: '6px 12px', fontSize: '0.73rem', color: result.qcStatus === 'Expert_Approved' ? '#34d399' : '#fbbf24' }}
                      onClick={handleAgronomistApprove}
                    >
                      {approving ? 'Signing...' : result.qcStatus === 'Expert_Approved' ? 'LIMS Approved ✓' : 'Agronomist Sign-Off'}
                    </button>
                    <button
                      type="button"
                      className="btn btn-chrome"
                      style={{ padding: '6px 12px', fontSize: '0.73rem', color: 'var(--accent-emerald-text)' }}
                      onClick={handleShareWhatsApp}
                    >
                      WhatsApp ({language === 'ur' ? 'اردو' : 'Share'})
                    </button>
                    <a
                      href={`/verify/${encodeURIComponent(result.sampleCode)}`}
                      target="_blank"
                      rel="noopener noreferrer"
                      className="btn btn-chrome"
                      style={{ padding: '6px 12px', fontSize: '0.73rem' }}
                    >
                      Verify QR
                    </a>
                    <button
                      type="button"
                      className="btn btn-chrome"
                      title="Export tamper-evident SHA-256 Reproducible Scientific Audit Bundle (JSON)"
                      style={{ padding: '6px 12px', fontSize: '0.73rem' }}
                      onClick={() => handleDownloadAuditBundle(result.id, result.sampleCode)}
                    >
                      Audit JSON
                    </button>
                    <button
                      type="button"
                      disabled={downloadingPdf}
                      className="btn btn-crimson"
                      style={{ padding: '6px 14px', fontSize: '0.73rem' }}
                      onClick={() => handleDownloadPdf(result.id, result.sampleCode)}
                    >
                      <IconDownload size={14} /> {downloadingPdf ? 'Building PDF...' : 'QuestPDF Report'}
                    </button>
                  </div>
                </div>
                {approvalMsg && (
                  <div className="font-mono" style={{ fontSize: '0.74rem', color: '#34d399', padding: '0 4px' }}>
                    ✓ {approvalMsg}
                  </div>
                )}

                {/* Balanced 2-Column Executive Top Cards: Verdict Gauge + Live Soil Equilibrium Radar */}
                <div className="analytics-two-col">
                  <SoilHealthGauge sample={result} />
                  <SoilRadarChart form={form} />
                </div>
              </div>
            ) : (
              <div style={{ display: 'flex', flexDirection: 'column', gap: 18 }}>
                {/* Clean Executive Call-To-Action Strip */}
                <div
                  className="glass-panel-crimson"
                  style={{
                    padding: '22px 24px',
                    display: 'flex',
                    alignItems: 'center',
                    justifyContent: 'space-between',
                    flexWrap: 'wrap',
                    gap: 16
                  }}
                >
                  <div>
                    <span className="micro-eyebrow" style={{ marginBottom: 6 }}>READY FOR FULL-SPECTRUM SOIL &amp; SATELLITE DIAGNOSTICS</span>
                    <h2 className="font-display" style={{ fontSize: '1.4rem', fontWeight: 800, color: 'var(--text-strong)', marginBottom: 4 }}>
                      Start a Soil Health &amp; Crop Profit Analysis
                    </h2>
                    <p style={{ fontSize: '0.84rem', color: 'var(--chrome)', maxWidth: 680 }}>
                      Click <strong>Enter Soil Test</strong> to open the lab slip input form (NPK, pH, EC, Organic Carbon + optional SAR/ESP/CEC), or pick a preset above. Your dashboard updates instantly with full-width charts, What-If simulations, GPS plot mapping, and bilingual EN/اردو reports.
                    </p>
                  </div>
                  <button
                    type="button"
                    className="btn btn-crimson"
                    style={{ padding: '12px 24px', fontSize: '0.9rem' }}
                    onClick={() => setShowInputModal(true)}
                  >
                    <IconPlus size={17} /> Enter Soil Test Numbers
                  </button>
                </div>

                {/* Live Pre-Analysis Dashboard Visualizations */}
                <div className="analytics-two-col">
                  <SoilRadarChart form={form} />
                  <NutrientAdequacyChart form={form} />
                </div>
                <FarmPlotMap geoTelemetry={geoTelemetry} activeSample={null} samples={historyData?.items || []} onInspectSample={inspectSampleFromHistory} />
              </div>
            )}

            {/* FULL-WIDTH ANALYTICS & PRESCRIPTION DECK (Spans 100% Width — Zero Empty Left Column!) */}
            {result && !analyzing && (
              <div style={{ marginTop: 22, display: 'flex', flexDirection: 'column', gap: 18 }}>
                <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 12 }}>
                  <div
                    role="tablist"
                    aria-label="Soil report details"
                    style={{
                      display: 'inline-flex',
                      flexWrap: 'wrap',
                      gap: 6,
                      padding: 5,
                      borderRadius: 9999,
                      background: 'var(--surface-container)',
                      border: '1px solid var(--border)'
                    }}
                  >
                    {[
                      { id: 'overview', label: 'Profit & Fertilizer' },
                      { id: 'shap', label: 'Visual Graphs & SHAP' },
                      { id: 'simulator', label: 'What-If Simulator' },
                      { id: 'rotation', label: 'Rotation & Harvest Log' },
                      { id: 'advisory', label: `Urdu & English Guide (${advisoryIsUrdu ? 'اردو' : 'EN'})` },
                      { id: 'nasa', label: 'Plot Map & Twins' }
                    ].map((t) => (
                      <button
                        key={t.id}
                        type="button"
                        role="tab"
                        aria-selected={resultSubTab === t.id}
                        onClick={() => setResultSubTab(t.id)}
                        style={{
                          padding: '9px 18px',
                          borderRadius: 9999,
                          fontSize: 12.5,
                          fontWeight: 600,
                          background: resultSubTab === t.id ? 'var(--crimson)' : 'transparent',
                          color: resultSubTab === t.id ? '#fff' : 'var(--chrome)',
                          transition: 'all 150ms ease-out'
                        }}
                      >
                        {t.label}
                      </button>
                    ))}
                  </div>
                  <span className="font-mono" style={{ fontSize: '0.72rem', color: 'var(--muted)' }}>
                    Sample {result.sampleCode} • {result.region || 'Custom Plot'}
                  </span>
                </div>

                {/* SUB-TAB A: VISUAL PROFIT CHART + 3-COL ROI + SIDE-BY-SIDE FERTILIZER DOSAGE */}
                {resultSubTab === 'overview' && (
                  <div style={{ display: 'flex', flexDirection: 'column', gap: 18 }}>
                    {result.latestAdvisory?.economicRoi && (
                      <CropProfitComparisonChart roi={result.latestAdvisory.economicRoi} />
                    )}

                    {result.latestAdvisory?.economicRoi && (
                      <EconomicRoiPanel roi={result.latestAdvisory.economicRoi} />
                    )}

                    {result.latestAdvisory?.fertilizerPrescription?.commercial_fertilizers_kg_ha && (
                      <div className="analytics-two-col">
                        <div className="glass-panel" style={{ padding: 22 }}>
                          <span className="micro-eyebrow" style={{ marginBottom: 4 }}>MCP STOICHIOMETRIC DOSAGE</span>
                          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 8, marginBottom: 10 }}>
                            <h3 style={{ fontSize: '1.05rem', fontWeight: 800, color: 'var(--text-strong)', margin: 0 }}>
                              Commercial Fertilizer Prescription — {(result.latestAdvisory.fertilizerPrescription.target_crop || result.topRecommendedCrop || 'Crop').toUpperCase()} (kg/ha)
                            </h3>
                            <span className="pill pill-chrome font-mono" style={{ fontSize: '0.66rem' }}>
                              Target: {(result.latestAdvisory.fertilizerPrescription.target_crop || result.topRecommendedCrop || 'crop')}
                            </span>
                          </div>
                          <div style={{ display: 'flex', flexWrap: 'wrap', alignItems: 'center', gap: 6, marginBottom: 14 }}>
                            <span className="font-mono" style={{ fontSize: '0.66rem', color: 'var(--muted)' }}>
                              RECOMPUTE FOR CROP:
                            </span>
                            {Array.from(new Set([
                              ...(Array.isArray(result.topCrops) ? result.topCrops.map((c) => c.crop) : []),
                              'wheat', 'cotton', 'rice', 'maize', 'barley', 'sugarcane', 'mustard', 'chickpea'
                            ])).slice(0, 7).map((cropOpt) => {
                              const activeCrop = (result.latestAdvisory.fertilizerPrescription.target_crop || result.topRecommendedCrop || '').toLowerCase();
                              const isSelected = activeCrop === cropOpt.toLowerCase();
                              return (
                                <button
                                  key={cropOpt}
                                  type="button"
                                  disabled={askingAi}
                                  onClick={() => handleRegenerateAdvisory(null, language, currency, cropOpt)}
                                  className={`btn ${isSelected ? 'btn-crimson' : 'btn-chrome'}`}
                                  style={{ padding: '4px 10px', fontSize: '0.68rem', borderRadius: 9999, textTransform: 'capitalize' }}
                                >
                                  {cropOpt}
                                </button>
                              );
                            })}
                          </div>
                          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(3, 1fr)', gap: 10, marginBottom: 14 }}>
                            {[
                              { label: 'Urea (46-0-0)', val: result.latestAdvisory.fertilizerPrescription.commercial_fertilizers_kg_ha.urea_46_0_0, color: '#34d399' },
                              { label: 'DAP (18-46-0)', val: result.latestAdvisory.fertilizerPrescription.commercial_fertilizers_kg_ha.dap_18_46_0, color: '#38BDF8' },
                              { label: 'MOP (0-0-60)', val: result.latestAdvisory.fertilizerPrescription.commercial_fertilizers_kg_ha.mop_0_0_60, color: '#ff6b6a' }
                            ].map((f) => (
                              <div key={f.label} style={{ background: 'var(--card-inner)', border: '1px solid var(--border)', borderRadius: 12, padding: 12 }}>
                                <div className="font-mono" style={{ fontSize: '0.66rem', color: 'var(--muted)' }}>{f.label}</div>
                                <div className="font-display" style={{ fontSize: '1.35rem', fontWeight: 800, color: f.color, marginTop: 4 }}>
                                  {f.val} <span style={{ fontSize: '0.7rem', color: 'var(--chrome)' }}>kg/ha</span>
                                </div>
                                <div className="font-mono" style={{ fontSize: '0.66rem', color: 'var(--muted)', marginTop: 2 }}>
                                  ≈ {(Number(f.val || 0) / 50).toFixed(1)} bags
                                </div>
                              </div>
                            ))}
                          </div>
                          {result.latestAdvisory.fertilizerPrescription.nutrient_balance_kg_ha && (
                            <div
                              className="font-mono"
                              style={{
                                display: 'flex',
                                flexWrap: 'wrap',
                                gap: 10,
                                padding: '8px 12px',
                                borderRadius: 10,
                                background: 'var(--card-inner)',
                                border: '1px solid var(--border)',
                                fontSize: '0.7rem',
                                color: 'var(--chrome)',
                                marginBottom: 12
                              }}
                            >
                              <span>
                                Crop Nutrient Targets: <strong style={{ color: 'var(--text-strong)' }}>{result.latestAdvisory.fertilizerPrescription.nutrient_balance_kg_ha.crop_target_n}</strong> kg N ·{' '}
                                <strong style={{ color: 'var(--text-strong)' }}>{result.latestAdvisory.fertilizerPrescription.nutrient_balance_kg_ha.crop_target_p2o5}</strong> kg P₂O₅ ·{' '}
                                <strong style={{ color: 'var(--text-strong)' }}>{result.latestAdvisory.fertilizerPrescription.nutrient_balance_kg_ha.crop_target_k2o}</strong> kg K₂O / ha
                              </span>
                              <span style={{ color: 'var(--accent-emerald-text)' }}>
                                (DAP 18% N credit: {result.latestAdvisory.fertilizerPrescription.nutrient_balance_kg_ha.n_credited_from_dap_18pct ?? 0} kg N/ha)
                              </span>
                            </div>
                          )}

                          {Array.isArray(result.latestAdvisory.fertilizerPrescription.soil_amendments) &&
                            result.latestAdvisory.fertilizerPrescription.soil_amendments.length > 0 && (
                              <div style={{ marginBottom: 14, display: 'flex', flexDirection: 'column', gap: 8 }}>
                                <div className="font-mono" style={{ fontSize: '0.66rem', color: 'var(--accent-amber-text)', letterSpacing: '0.08em' }}>
                                  SOIL &amp; WATER AMENDMENTS ({result.latestAdvisory.fertilizerPrescription.soil_amendments.length})
                                </div>
                                {result.latestAdvisory.fertilizerPrescription.soil_amendments.map((am, idx) => (
                                  <div
                                    key={am.rule_id || idx}
                                    style={{
                                      background: 'var(--card-inner)',
                                      border: '1px solid var(--border)',
                                      borderLeft: '3px solid var(--primary)',
                                      borderRadius: 10,
                                      padding: '10px 12px'
                                    }}
                                  >
                                    <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
                                      <strong style={{ fontSize: '0.82rem', color: 'var(--text-strong)' }}>{am.material}</strong>
                                      {am.rule_id && (
                                        <span className="pill pill-chrome font-mono" style={{ fontSize: '0.62rem' }}>
                                          {am.rule_id}
                                        </span>
                                      )}
                                    </div>
                                    <div className="font-mono" style={{ fontSize: '0.75rem', color: 'var(--accent-emerald-text)', marginTop: 4 }}>
                                      {am.dosage}
                                    </div>
                                    {am.rationale && (
                                      <div style={{ fontSize: '0.74rem', color: 'var(--muted)', marginTop: 3 }}>
                                        {am.rationale}
                                      </div>
                                    )}
                                  </div>
                                ))}
                              </div>
                            )}

                          {Array.isArray(result.latestAdvisory.fertilizerPrescription.application_schedule) && (
                            <ol style={{ marginLeft: 18, fontSize: '0.83rem', color: 'var(--chrome)', lineHeight: 1.65 }}>
                              {result.latestAdvisory.fertilizerPrescription.application_schedule.map((step, i) => (
                                <li key={i} style={{ marginBottom: 4 }}>{step}</li>
                              ))}
                            </ol>
                          )}
                        </div>

                        <FertilizerDosageChart rx={result.latestAdvisory.fertilizerPrescription.commercial_fertilizers_kg_ha} />
                      </div>
                    )}

                    <ReportQrCard
                      sample={result}
                      onDownloadPdf={handleDownloadPdf}
                      downloadingPdf={downloadingPdf}
                    />
                  </div>
                )}

                {/* SUB-TAB B: VISUAL GRAPHS — SHAP TREEEXPLAINER + FAO NUTRIENT ADEQUACY */}
                {resultSubTab === 'shap' && (
                  <div className="analytics-two-col">
                    <div style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
                      <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
                        <button
                          type="button"
                          className={`btn ${shapMode === 'fertility' ? 'btn-crimson' : 'btn-chrome'}`}
                          style={{ padding: '7px 14px', fontSize: '0.76rem' }}
                          onClick={() => setShapMode('fertility')}
                        >
                          Soil Fertility Drivers
                        </button>
                        <button
                          type="button"
                          className={`btn ${shapMode === 'crop' ? 'btn-crimson' : 'btn-chrome'}`}
                          style={{ padding: '7px 14px', fontSize: '0.76rem' }}
                          onClick={() => setShapMode('crop')}
                        >
                          {result.topRecommendedCrop?.toUpperCase()} Suitability Drivers
                        </button>
                      </div>
                      <ShapChart
                        attributions={shapMode === 'fertility' ? result.shapFertilityAttributions : result.shapCropAttributions}
                        title={shapMode === 'fertility' ? 'SHAP TreeExplainer — Soil Fertility Drivers' : `SHAP TreeExplainer — ${result.topRecommendedCrop?.toUpperCase()} Suitability Drivers`}
                      />
                    </div>
                    <NutrientAdequacyChart form={form} />
                  </div>
                )}

                {/* SUB-TAB B2: INTERACTIVE WHAT-IF AMENDMENT & YIELD SIMULATOR */}
                {resultSubTab === 'simulator' && (
                  <WhatIfSimulator
                    form={form}
                    baselineScore={result.soilHealthScore}
                    currency={currency}
                    topCrop={result.topRecommendedCrop}
                  />
                )}

                {/* SUB-TAB B3: 3-SEASON CROP ROTATION & LIMS HARVEST OUTCOME LOG */}
                {resultSubTab === 'rotation' && (
                  <RotationAndFeedbackPanel sample={result} currency={currency} />
                )}

                {/* SUB-TAB C: BILINGUAL GEMINI + MCP ADVISORY (FULL-WIDTH CLEAN READING LAYOUT) */}
                {resultSubTab === 'advisory' && result.latestAdvisory && (
                  <div className="glass-panel" style={{ padding: 26 }}>
                    <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 10, marginBottom: 14 }}>
                      <div>
                        <span className="micro-eyebrow" style={{ marginBottom: 4 }}>GOOGLE GEMINI + AGRONOMY MCP ({advisoryIsUrdu ? 'اردو' : 'ENGLISH'})</span>
                        <h3 style={{ fontSize: '1.14rem', fontWeight: 800, color: 'var(--text-strong)' }}>
                          AI Soil Recovery, NASA Environment &amp; ROI Prescription
                        </h3>
                      </div>
                      <span className="pill pill-emerald" style={{ fontSize: '0.68rem' }}>
                        {result.latestAdvisory.modelUsed}
                      </span>
                    </div>

                    {Array.isArray(result.latestAdvisory.mcpToolTrace) && result.latestAdvisory.mcpToolTrace.length > 0 && (
                      <div style={{ display: 'flex', flexWrap: 'wrap', gap: 8, marginBottom: 16, paddingBottom: 14, borderBottom: '1px solid var(--border)' }}>
                        {result.latestAdvisory.mcpToolTrace.map((t, i) => (
                          <span key={i} className="pill pill-chrome font-mono" style={{ fontSize: '0.66rem', textTransform: 'none' }}>
                            MCP: {t.tool} ✓
                          </span>
                        ))}
                      </div>
                    )}

                    <div
                      dir={advisoryIsUrdu ? 'rtl' : 'ltr'}
                      style={{ fontFamily: advisoryIsUrdu ? "'Noto Sans Arabic', var(--font-body)" : 'var(--font-body)' }}
                    >
                      <MarkdownBlock content={result.latestAdvisory.advisoryMarkdown} />
                    </div>

                    {/* Interactive Quick Follow-Up Chips */}
                    <div style={{ marginTop: 18, paddingTop: 14, borderTop: '1px solid var(--border)' }}>
                      <div className="font-mono" style={{ fontSize: '0.68rem', color: 'var(--muted)', marginBottom: 8 }}>
                        QUICK INTERACTIVE FOLLOW-UP QUESTIONS (CLICK TO ASK AI):
                      </div>
                      <div style={{ display: 'flex', flexWrap: 'wrap', gap: 8, marginBottom: 12 }}>
                        {[
                          'Best drip fertigation & irrigation timing for this soil?',
                          'Exact Urea & DAP split timing schedule?',
                          'Do I need gypsum or lime for this pH and EC?',
                          'How can I cut input cost & maximize net profit?',
                          'Which micronutrients (Zn/Fe/B) and compost should I add?'
                        ].map((chip) => (
                          <button
                            key={chip}
                            type="button"
                            disabled={askingAi}
                            className="btn btn-chrome"
                            style={{ padding: '6px 12px', fontSize: '0.73rem', whiteSpace: 'normal', textAlign: 'left' }}
                            onClick={() => handleRegenerateAdvisory(chip, language, currency)}
                          >
                            {chip}
                          </button>
                        ))}
                      </div>

                      <form
                        onSubmit={(e) => {
                          e.preventDefault();
                          if (question.trim()) handleRegenerateAdvisory(question.trim(), language, currency);
                        }}
                        style={{ display: 'flex', gap: 10 }}
                      >
                        <input
                          className="input-dark"
                          placeholder={language === 'ur' ? 'مٹی یا کھاد کے بارے میں سوال پوچھیں...' : 'Ask Gemini + MCP any follow-up (e.g., drip fertigation, gypsum, micronutrients)...'}
                          value={question}
                          onChange={(e) => setQuestion(e.target.value)}
                        />
                        <button type="submit" disabled={askingAi} className="btn btn-crimson" style={{ borderRadius: 10 }}>
                          {askingAi ? 'Generating...' : 'Ask AI'}
                        </button>
                      </form>
                    </div>
                  </div>
                )}

                {/* SUB-TAB D: INTERACTIVE GPS PLOT MAP, NASA TELEMETRY & PERSONAL PGVECTOR SOIL TWINS */}
                {resultSubTab === 'nasa' && (
                  <div style={{ display: 'flex', flexDirection: 'column', gap: 18 }}>
                    <FarmPlotMap
                      geoTelemetry={geoTelemetry}
                      activeSample={result}
                      samples={historyData?.items || []}
                      onInspectSample={inspectSampleFromHistory}
                    />
                    <div className="analytics-two-col">
                    <div className="glass-panel" style={{ padding: 22 }}>
                      <span className="micro-eyebrow" style={{ marginBottom: 4 }}>INTEGRATED INTO QUESTPDF &amp; ADVISORY</span>
                      <h3 style={{ fontSize: '1.05rem', fontWeight: 800, color: 'var(--text-strong)', marginBottom: 14 }}>
                        Persisted NASA POWER &amp; Open-Meteo Environmental Profile
                      </h3>
                      {result.environmentalTelemetry ? (
                        <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(160px, 1fr))', gap: 10 }}>
                          {[
                            ['Location', result.environmentalTelemetry.resolvedLocation || result.region],
                            ['GPS Coords', `${result.environmentalTelemetry.latitude ?? '-'}, ${result.environmentalTelemetry.longitude ?? '-'}`],
                            ['Soil Moisture', `${result.environmentalTelemetry.soilMoistureM3M3 ?? '-'} m³/m³`],
                            ['Solar Radiation', `${result.environmentalTelemetry.solarRadiationMjM2Day ?? '-'} MJ/m²/d`],
                            ['FAO ET₀ Evap', `${result.environmentalTelemetry.evapotranspirationEt0MmDay ?? '-'} mm/d`],
                            ['Soil Temp (0-6cm)', `${result.environmentalTelemetry.soilTemperatureC ?? '-'} °C`],
                            ['Wind Speed (2m)', `${result.environmentalTelemetry.windSpeedMs ?? '-'} m/s`],
                            ['VPD / Dew Point', `${result.environmentalTelemetry.vaporPressureDeficitKpa ?? '-'} kPa / ${result.environmentalTelemetry.dewPointC ?? '-'}°C`]
                          ].map(([k, v]) => (
                            <div key={k} style={{ background: 'var(--card-inner)', border: '1px solid var(--border)', borderRadius: 10, padding: 12 }}>
                              <div className="font-mono" style={{ fontSize: '0.64rem', color: 'var(--muted)', textTransform: 'uppercase' }}>{k}</div>
                              <div className="font-mono" style={{ fontSize: '0.86rem', fontWeight: 700, color: 'var(--text-strong)', marginTop: 4 }}>{v}</div>
                            </div>
                          ))}
                        </div>
                      ) : (
                        <p style={{ fontSize: '0.85rem', color: 'var(--chrome)' }}>
                          Use the Global Location Search bar or <strong>Use Live GPS</strong> at the top before clicking Analyze to embed live NASA POWER &amp; Open-Meteo satellite telemetry into this sample and its PDF report.
                        </p>
                      )}
                    </div>

                    <div className="glass-panel" style={{ padding: 22, overflowX: 'auto' }}>
                      <span className="micro-eyebrow" style={{ marginBottom: 4 }}>PRIVATE ACCOUNT VECTOR MEMORY</span>
                      <h3 style={{ fontSize: '1.05rem', fontWeight: 800, color: 'var(--text-strong)', marginBottom: 12 }}>
                        Your Matching Historical Soil Twins ({similarData?.engine || '128D Cosine'})
                      </h3>
                      {similarData?.matches?.length > 0 ? (
                        <table className="tm-table">
                          <thead>
                            <tr>
                              <th>Match</th>
                              <th>Sample</th>
                              <th>Region</th>
                              <th>Fertility</th>
                              <th>Top Crop</th>
                            </tr>
                          </thead>
                          <tbody>
                            {similarData.matches.slice(0, 5).map((m) => (
                              <tr key={m.id}>
                                <td className="font-mono" style={{ color: '#34d399', fontWeight: 700 }}>{((m.similarity ?? 0) * 100).toFixed(1)}%</td>
                                <td className="font-mono">{m.sampleCode}</td>
                                <td>{m.region || '—'}</td>
                                <td><span className={getFertilityPillClass(m.fertilityClass)}>{m.fertilityClass}</span></td>
                                <td style={{ textTransform: 'capitalize', fontWeight: 600 }}>{m.topRecommendedCrop}</td>
                              </tr>
                            ))}
                          </tbody>
                        </table>
                      ) : (
                        <p style={{ fontSize: '0.84rem', color: 'var(--chrome)', lineHeight: 1.6 }}>
                          No other samples exist in your private account yet. Every analysis you run is strictly isolated to your account and automatically builds your personal Soil Twin memory.
                        </p>
                      )}
                    </div>
                  </div>
                  </div>
                )}
              </div>
            )}
          </div>
        )}

        {/* ==================== TAB 2: MULTIMODAL VISION + LAB FUSION ==================== */}
        {activeTab === 'vision' && (
          <div>
            <div style={{ marginBottom: 22 }}>
              <div className="micro-eyebrow" style={{ marginBottom: 6 }}>100% FREE SPECTRAL CV + GEMINI MULTIMODAL FUSION</div>
              <h1 style={{ fontSize: '1.9rem', fontWeight: 800, color: 'var(--text-strong)' }}>Soil Core &amp; Crop Leaf Visual Diagnostics</h1>
              <p style={{ color: 'var(--chrome)', fontSize: '0.88rem', marginTop: 4 }}>
                Fuses uploaded topsoil or leaf photos with your current lab chemistry (N={form.nitrogen}, pH={form.ph}, EC={form.ec} dS/m, OC={form.organicCarbon}%) to catch visual iron/zinc chlorosis, surface salt crusts, and humus depth.
              </p>
            </div>

            <div style={{ display: 'grid', gridTemplateColumns: 'minmax(320px, 440px) 1fr', gap: 22, alignItems: 'start' }}>
              <form onSubmit={handleVisionSubmit} className="glass-panel" style={{ padding: 24, display: 'flex', flexDirection: 'column', gap: 14 }}>
                <div>
                  <label className="field-label">Sample Photo Type</label>
                  <select className="select-dark" value={visionSampleType} onChange={(e) => setVisionSampleType(e.target.value)}>
                    <option value="soil">Agricultural Soil Core / Topsoil Photo</option>
                    <option value="leaf">Crop Leaf / Canopy Photo (Chlorosis Check)</option>
                  </select>
                </div>

                <div>
                  <label className="field-label">Upload Image (.jpg, .png, .webp — Max 6 MB)</label>
                  <input
                    type="file"
                    accept="image/jpeg,image/png,image/webp"
                    className="input-dark"
                    onChange={(e) => {
                      const f = e.target.files?.[0] || null;
                      setVisionFile(f);
                      setVisionPreview(f ? URL.createObjectURL(f) : '');
                    }}
                  />
                </div>

                {visionPreview && (
                  <img
                    src={visionPreview}
                    alt="Uploaded soil or leaf preview"
                    style={{ width: '100%', maxHeight: 220, objectFit: 'cover', borderRadius: 12, border: '1px solid var(--border)' }}
                  />
                )}

                {visionError && <div style={{ color: '#ff8e8d', fontSize: '0.82rem' }}>{visionError}</div>}

                <button type="submit" disabled={!visionFile || visionLoading} className="btn btn-crimson" style={{ width: '100%' }}>
                  <IconSparkles size={16} /> {visionLoading ? 'Analyzing Spectral & Lab Fusion...' : 'Run Multimodal Visual + Lab Fusion'}
                </button>
              </form>

              <div>
                {visionLoading ? (
                  <AnalysisResultSkeleton />
                ) : visionResult ? (
                  <div className="glass-panel" style={{ padding: 24, display: 'flex', flexDirection: 'column', gap: 16 }}>
                    <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 10 }}>
                      <div>
                        <span className="micro-eyebrow" style={{ marginBottom: 4 }}>
                          EXPERIMENTAL SCREENING • {visionResult.engine_mode}
                        </span>
                        <h3 style={{ fontSize: '1.2rem', fontWeight: 800, color: 'var(--text-strong)' }}>{visionResult.detected_subject}</h3>
                      </div>
                      <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
                        <span className="pill pill-amber">EXPERIMENTAL — NOT LAB DIAGNOSIS</span>
                        <span className={`pill ${visionResult.visual_severity === 'Normal' || visionResult.visual_severity === 'Low' ? 'pill-emerald' : 'pill-crimson'}`}>
                          Severity: {visionResult.visual_severity}
                        </span>
                      </div>
                    </div>

                    {visionResult.scientific_disclaimer && (
                      <div style={{ padding: '10px 14px', borderRadius: 10, background: 'rgba(245,158,11,0.1)', border: '1px solid rgba(245,158,11,0.35)', color: '#fcd34d', fontSize: '0.77rem', lineHeight: 1.5 }}>
                        {visionResult.scientific_disclaimer}
                      </div>
                    )}

                    {visionResult.image_quality && (
                      <div className="font-mono" style={{ fontSize: '0.74rem', color: 'var(--chrome)', background: 'var(--card-inner)', border: '1px solid var(--border)', borderRadius: 10, padding: '10px 14px' }}>
                        Image Quality Check: <strong style={{ color: visionResult.image_quality.passed ? '#34d399' : '#fbbf24' }}>{visionResult.image_quality.passed ? 'PASSED' : 'QUALITY WARNING'}</strong>
                        {visionResult.image_quality.width_px ? ` • ${visionResult.image_quality.width_px}×${visionResult.image_quality.height_px}px` : ''}
                        {visionResult.image_quality.format ? ` • ${visionResult.image_quality.format}` : ''}
                      </div>
                    )}

                    {visionResult.spectral_metrics && (
                      <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(150px, 1fr))', gap: 10 }}>
                        {Object.entries(visionResult.spectral_metrics).map(([k, v]) => (
                          <div key={k} style={{ background: 'var(--card-inner)', border: '1px solid var(--border)', borderRadius: 10, padding: 12 }}>
                            <div className="font-mono" style={{ fontSize: '0.68rem', color: 'var(--muted)', textTransform: 'uppercase' }}>
                              {k.replaceAll('_', ' ')}
                            </div>
                            <div className="font-mono" style={{ fontSize: '1.1rem', fontWeight: 700, color: 'var(--text-strong)', marginTop: 4 }}>
                              {v}
                            </div>
                          </div>
                        ))}
                      </div>
                    )}

                    <div>
                      <h4 style={{ fontSize: '0.85rem', textTransform: 'uppercase', color: 'var(--chrome)', marginBottom: 8 }}>English Diagnostic Findings</h4>
                      <ul style={{ marginLeft: 18, color: 'var(--platinum)', fontSize: '0.88rem' }}>
                        {(visionResult.findings_en || []).map((f, i) => <li key={i} style={{ marginBottom: 6 }}>{f}</li>)}
                      </ul>
                    </div>

                    {Array.isArray(visionResult.findings_ur) && visionResult.findings_ur.length > 0 && (
                      <div dir="rtl" style={{ background: 'var(--card-inner)', padding: 16, borderRadius: 12, border: '1px solid var(--border)', fontFamily: "'Noto Sans Arabic', var(--font-body)" }}>
                        <h4 style={{ fontSize: '0.9rem', color: '#ff6b6a', marginBottom: 8 }}>اردو تصویری اور لیبارٹری تجزیہ</h4>
                        <ul style={{ marginRight: 18, color: '#f4f3f2', fontSize: '0.92rem' }}>
                          {visionResult.findings_ur.map((f, i) => <li key={i} style={{ marginBottom: 6 }}>{f}</li>)}
                        </ul>
                      </div>
                    )}

                    {visionResult.gemini_vision_summary && (
                      <div style={{ borderTop: '1px solid var(--border)', paddingTop: 14 }}>
                        <span className="pill pill-emerald" style={{ marginBottom: 10 }}>Google Gemini Vision Fusion</span>
                        <MarkdownBlock content={visionResult.gemini_vision_summary} />
                      </div>
                    )}
                  </div>
                ) : (
                  <div className="glass-panel" style={{ padding: 48, textAlign: 'center', color: 'var(--chrome)' }}>
                    Upload a soil core or crop leaf photo on the left to compute free colorimetric spectral indices fused with your lab chemistry.
                  </div>
                )}
              </div>
            </div>
          </div>
        )}

        {/* ==================== TAB 3: PGVECTOR SOIL TWINS ==================== */}
        {activeTab === 'pgvector' && (
          <div>
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-end', flexWrap: 'wrap', gap: 14, marginBottom: 24 }}>
              <div>
                <div className="micro-eyebrow" style={{ marginBottom: 6 }}>POSTGRESQL PGVECTOR • 128D HNSW COSINE INDEX</div>
                <h1 style={{ fontSize: '1.9rem', fontWeight: 800, color: 'var(--text-strong)' }}>Semantic Soil Twin Retrieval</h1>
              </div>
              <button className="btn btn-crimson" onClick={handleVectorQuery} disabled={loadingSimilar}>
                <IconSearch size={16} /> {loadingSimilar ? 'Searching Vector Index...' : 'Query Current Form Chemistry in pgvector'}
              </button>
            </div>

            {loadingSimilar ? (
              <TableSkeleton rows={5} />
            ) : similarData?.matches?.length > 0 ? (
              <div className="glass-panel" style={{ padding: 20 }}>
                <div style={{ display: 'flex', justifyContent: 'space-between', marginBottom: 16 }}>
                  <span className="font-mono" style={{ fontSize: '0.78rem', color: 'var(--chrome)' }}>
                    Engine: <strong style={{ color: '#34d399' }}>{similarData.engine}</strong> • Vector Dim: <strong>128</strong>
                  </span>
                  <span className="pill pill-chrome">{similarData.matches.length} Nearest Neighbors</span>
                </div>
                <div style={{ overflowX: 'auto' }}>
                  <table className="tm-table">
                    <thead>
                      <tr>
                        <th>Cosine Match</th>
                        <th>Sample Code</th>
                        <th>Region</th>
                        <th>Fertility Class</th>
                        <th>Top Crop</th>
                        <th>pH / EC</th>
                        <th>Texture / Season</th>
                        <th>Action</th>
                      </tr>
                    </thead>
                    <tbody>
                      {similarData.matches.map((m) => (
                        <tr key={m.id}>
                          <td className="font-mono" style={{ color: '#34d399', fontWeight: 700 }}>
                            {((m.similarity ?? 0) * 100).toFixed(2)}%
                          </td>
                          <td className="font-mono">{m.sampleCode}</td>
                          <td>{m.region || '—'}</td>
                          <td><span className={getFertilityPillClass(m.fertilityClass)}>{m.fertilityClass}</span></td>
                          <td style={{ textTransform: 'capitalize', fontWeight: 600 }}>{m.topRecommendedCrop}</td>
                          <td className="font-mono">{m.ph} / {m.ec} dS/m</td>
                          <td>{m.soilTexture} • {m.season}</td>
                          <td>
                            <button className="btn btn-chrome" style={{ padding: '5px 12px', fontSize: '0.72rem' }} onClick={() => inspectSampleFromHistory(m.id)}>
                              Inspect
                            </button>
                          </td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              </div>
            ) : (
              <div className="glass-panel" style={{ padding: 48, textAlign: 'center', color: 'var(--chrome)' }}>
                Click <strong>Query Current Form Chemistry in pgvector</strong> above to retrieve the closest 128-dimensional historical soil twins.
              </div>
            )}
          </div>
        )}

        {/* ==================== TAB 4: BATCH CSV LAB ==================== */}
        {activeTab === 'batch' && (
          <div>
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-end', flexWrap: 'wrap', gap: 14, marginBottom: 24 }}>
              <div>
                <div className="micro-eyebrow" style={{ marginBottom: 6 }}>HIGH-THROUGHPUT LABORATORY INGESTION</div>
                <h1 style={{ fontSize: '1.9rem', fontWeight: 800, color: 'var(--text-strong)' }}>Batch CSV Soil Analysis</h1>
              </div>
              <button className="btn btn-chrome" onClick={downloadSampleCsv}>
                <IconDownload size={16} /> Download Sample CSV Template
              </button>
            </div>

            <form onSubmit={handleBatchUpload} className="glass-panel" style={{ padding: 30, marginBottom: 22 }}>
              <label className="field-label">Upload Laboratory Soil CSV (Max 10 MB, up to 100 rows/batch)</label>
              <p style={{ fontSize: '0.82rem', color: 'var(--muted)', marginBottom: 16 }}>
                Required headers: <code className="font-mono">N,P,K,temperature,humidity,ph,rainfall</code> — Optional: <code className="font-mono">ec,organic_carbon,soil_texture,season,region</code>
              </p>
              <div style={{ display: 'flex', gap: 14, alignItems: 'center', flexWrap: 'wrap' }}>
                <input
                  type="file"
                  accept=".csv"
                  className="input-dark"
                  style={{ maxWidth: 420 }}
                  onChange={(e) => {
                    setCsvFile(e.target.files?.[0] || null);
                    setCsvPreview(null);
                  }}
                />
                <button type="button" disabled={!csvFile || previewingCsv} onClick={handlePreviewCsv} className="btn btn-chrome">
                  {previewingCsv ? 'Validating...' : 'Validate & Preview CSV'}
                </button>
                <button type="submit" disabled={!csvFile || uploadingCsv} className="btn btn-crimson">
                  <IconUpload size={16} /> {uploadingCsv ? 'Processing Batch...' : 'Run Batch ML + pgvector Ingestion'}
                </button>
              </div>
              {csvPreview && (
                <div style={{ marginTop: 14, padding: 14, borderRadius: 10, background: 'var(--card-inner)', border: '1px solid var(--border)', fontSize: '0.78rem', color: 'var(--chrome)' }}>
                  <div style={{ display: 'flex', gap: 14, flexWrap: 'wrap', marginBottom: 6 }}>
                    <span>Scanned: <strong>{csvPreview.totalRowsScanned}</strong></span>
                    <span style={{ color: '#34d399' }}>Valid: <strong>{csvPreview.validRows}</strong></span>
                    <span style={{ color: csvPreview.invalidRows > 0 ? '#ff6b6a' : 'var(--muted)' }}>Invalid: <strong>{csvPreview.invalidRows}</strong></span>
                    <span style={{ color: csvPreview.duplicateCodesDetected > 0 ? '#fbbf24' : 'var(--muted)' }}>Duplicates: <strong>{csvPreview.duplicateCodesDetected}</strong></span>
                  </div>
                  {csvPreview.detectedExtendedLabColumns?.length > 0 && (
                    <div className="font-mono" style={{ fontSize: '0.68rem', color: '#34d399' }}>
                      Detected LIMS Columns: {csvPreview.detectedExtendedLabColumns.join(', ')}
                    </div>
                  )}
                  {csvPreview.rowErrors?.length > 0 && (
                    <ul style={{ marginTop: 6, marginLeft: 18, color: '#ff8e8d', fontSize: '0.73rem' }}>
                      {csvPreview.rowErrors.slice(0, 6).map((re, i) => (
                        <li key={i}>Row {re.rowNumber}: {re.errors.join(' ')}</li>
                      ))}
                    </ul>
                  )}
                </div>
              )}
              {batchError && <div style={{ color: '#ff8e8d', marginTop: 12, fontSize: '0.84rem' }}>{batchError}</div>}
            </form>

            {uploadingCsv && <TableSkeleton rows={5} />}

            {batchResult && !uploadingCsv && (
              <div className="glass-panel" style={{ padding: 20 }}>
                <div style={{ display: 'flex', justifyContent: 'space-between', marginBottom: 16 }}>
                  <h3 style={{ fontWeight: 700, color: 'var(--text-strong)' }}>Batch Results</h3>
                  <span className="pill pill-emerald">{batchResult.processedCount} Samples Persisted &amp; Vector-Indexed</span>
                </div>
                <table className="tm-table">
                  <thead>
                    <tr>
                      <th>Sample Code</th>
                      <th>Region</th>
                      <th>Fertility Status</th>
                      <th>Health Index</th>
                      <th>Top Recommended Crop</th>
                      <th>pH / EC</th>
                    </tr>
                  </thead>
                  <tbody>
                    {batchResult.samples.map((s) => (
                      <tr key={s.id}>
                        <td className="font-mono">{s.sampleCode}</td>
                        <td>{s.region}</td>
                        <td><span className={getFertilityPillClass(s.fertilityClass)}>{s.fertilityClass}</span></td>
                        <td className="font-mono">{s.soilHealthScore}/100</td>
                        <td style={{ textTransform: 'capitalize', fontWeight: 600 }}>{s.topRecommendedCrop} ({(s.topCropConfidence * 100).toFixed(1)}%)</td>
                        <td className="font-mono">{s.ph} / {s.ec}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </div>
        )}

        {/* ==================== TAB 5: HISTORY & REPORTS ==================== */}
        {activeTab === 'history' && (
          <div>
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-end', flexWrap: 'wrap', gap: 14, marginBottom: 22 }}>
              <div>
                <div className="micro-eyebrow" style={{ marginBottom: 6 }}>ENCRYPTED POSTGRESQL ARCHIVE</div>
                <h1 style={{ fontSize: '1.9rem', fontWeight: 800, color: 'var(--text-strong)' }}>Historical Lab Records &amp; PDF Reports</h1>
              </div>
              <div style={{ display: 'flex', gap: 10, flexWrap: 'wrap' }}>
                <input
                  className="input-dark"
                  style={{ width: 230 }}
                  placeholder="Search code, crop, region..."
                  value={historySearch}
                  onChange={(e) => setHistorySearch(e.target.value)}
                />
                <select className="select-dark" style={{ width: 210 }} value={historyFertility} onChange={(e) => setHistoryFertility(e.target.value)}>
                  <option value="">All Fertility Tiers</option>
                  <option value="Optimal">Optimal</option>
                  <option value="Moderate">Moderate</option>
                  <option value="Deficient">Deficient</option>
                  <option value="Marginal / Saline-Sodic Risk">Marginal / Saline-Sodic Risk</option>
                </select>
              </div>
            </div>

            {loadingHistory ? (
              <TableSkeleton rows={6} />
            ) : (
              <>
                <SoilHistoryTrendChart items={historyData?.items} />
                <div className="glass-panel" style={{ padding: 12, overflowX: 'auto' }}>
                <table className="tm-table">
                  <thead>
                    <tr>
                      <th>Sample Code</th>
                      <th>Region</th>
                      <th>NPK</th>
                      <th>pH / EC</th>
                      <th>Fertility Status</th>
                      <th>Top Crop</th>
                      <th>Actions</th>
                    </tr>
                  </thead>
                  <tbody>
                    {(historyData?.items || []).map((item) => (
                      <tr key={item.id}>
                        <td className="font-mono" style={{ fontWeight: 600 }}>{item.sampleCode}</td>
                        <td>{item.region || '—'}</td>
                        <td className="font-mono">{item.nitrogen}/{item.phosphorus}/{item.potassium}</td>
                        <td className="font-mono">{item.ph} / {item.ec}</td>
                        <td><span className={getFertilityPillClass(item.fertilityClass)}>{item.fertilityClass}</span></td>
                        <td style={{ textTransform: 'capitalize', fontWeight: 600 }}>{item.topRecommendedCrop}</td>
                        <td>
                          <div style={{ display: 'flex', gap: 8 }}>
                            <button className="btn btn-chrome" style={{ padding: '5px 11px', fontSize: '0.72rem' }} onClick={() => inspectSampleFromHistory(item.id)}>
                              Inspect
                            </button>
                            <button className="btn btn-crimson" style={{ padding: '5px 11px', fontSize: '0.72rem' }} onClick={() => handleDownloadPdf(item.id, item.sampleCode)}>
                              PDF
                            </button>
                          </div>
                        </td>
                      </tr>
                    ))}
                    {historyData?.items?.length === 0 && (
                      <tr>
                        <td colSpan={7} style={{ textAlign: 'center', color: 'var(--muted)', padding: 32 }}>
                          No soil samples match your filter criteria.
                        </td>
                      </tr>
                    )}
                  </tbody>
                </table>
              </div>
              </>
            )}
          </div>
        )}

        {/* ==================== TAB 6: ML BENCHMARKS, PSI DRIFT & MCP ==================== */}
        {activeTab === 'benchmarks' && (
          <div>
            <div style={{ marginBottom: 24 }}>
              <div className="micro-eyebrow" style={{ marginBottom: 6 }}>7-MODEL OBSERVATORY • PSI DRIFT • 6 FREE MCP TOOLS</div>
              <h1 style={{ fontSize: '1.9rem', fontWeight: 800, color: 'var(--text-strong)' }}>ML Benchmarks, Drift &amp; Agronomy MCP</h1>
            </div>

            {loadingBench ? (
              <BenchmarksSkeleton />
            ) : (
              <div style={{ display: 'flex', flexDirection: 'column', gap: 20 }}>
                {sysHealth && (
                  <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(220px, 1fr))', gap: 14 }}>
                    <div className="glass-panel" style={{ padding: 20 }}>
                      <div className="field-label">Database Engine</div>
                      <div style={{ fontSize: '1.05rem', fontWeight: 700, color: 'var(--text-strong)' }}>{sysHealth.database?.provider}</div>
                      <div className="font-mono" style={{ fontSize: '0.74rem', color: '#34d399', marginTop: 4 }}>
                        {sysHealth.database?.totalSoilSamples} Samples Stored
                      </div>
                    </div>
                    <div className="glass-panel" style={{ padding: 20 }}>
                      <div className="field-label">Crop Champion</div>
                      <div style={{ fontSize: '1.05rem', fontWeight: 700, color: 'var(--text-strong)' }}>{benchmarks?.selected_production_models?.crop_model || 'Random Forest'}</div>
                      <div className="font-mono" style={{ fontSize: '0.74rem', color: '#ff6b6a', marginTop: 4 }}>
                        Benchmarked vs Hybrid RFXG-LGBM
                      </div>
                    </div>
                    <div className="glass-panel" style={{ padding: 20 }}>
                      <div className="field-label">PSI Data Drift Status</div>
                      <div style={{ fontSize: '1.05rem', fontWeight: 700, color: driftData?.drift_alert ? '#ff6b6a' : '#34d399' }}>
                        {driftData?.drift_alert ? 'Drift Alert' : 'Healthy Distribution'}
                      </div>
                      <div className="font-mono" style={{ fontSize: '0.74rem', color: 'var(--chrome)', marginTop: 4 }}>
                        Overall PSI: {driftData?.overall_psi ?? 0}
                      </div>
                    </div>
                    <div className="glass-panel" style={{ padding: 20 }}>
                      <div className="field-label">Agronomy MCP Tools</div>
                      <div style={{ fontSize: '1.05rem', fontWeight: 700, color: 'var(--text-strong)' }}>{mcpTools?.tools?.length || 6} Free Tools Active</div>
                      <div className="font-mono" style={{ fontSize: '0.74rem', color: 'var(--chrome)', marginTop: 4 }}>
                        NASA POWER • Open-Meteo • ROI • OpenAlex
                      </div>
                    </div>
                  </div>
                )}

                {/* Phase 5: Empirical Field-Outcome & Calibration Validation Tracker */}
                {fieldValMetrics && (
                  <div className="glass-panel" style={{ padding: 22, borderColor: 'rgba(16,185,129,0.35)' }}>
                    <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 10, marginBottom: 12 }}>
                      <div>
                        <span className="micro-eyebrow" style={{ color: 'var(--accent-emerald-text)', marginBottom: 4 }}>
                          PHASE 5 • LIVE EMPIRICAL FIELD-OUTCOME &amp; CALIBRATION TRACKER
                        </span>
                        <h3 style={{ fontWeight: 800, color: 'var(--text-strong)', fontSize: '1.08rem' }}>
                          Real-World Harvest Yield Error (MAE/RMSE) &amp; Agronomist Calibration ({fieldValMetrics.totalOutcomesLogged} Logged)
                        </h3>
                      </div>
                      <button
                        type="button"
                        className="btn btn-chrome"
                        style={{ padding: '7px 14px', fontSize: '0.76rem' }}
                        onClick={async () => {
                          try {
                            const blob = await api.downloadFieldValidationCsv();
                            const url = URL.createObjectURL(blob);
                            const a = document.createElement('a');
                            a.href = url;
                            a.download = 'TerraMind-Field-Validation-Outcomes.csv';
                            a.click();
                            URL.revokeObjectURL(url);
                          } catch {
                            /* ignore download cancellation */
                          }
                        }}
                      >
                        <IconDownload size={14} /> Export Field Outcomes CSV
                      </button>
                    </div>
                    {fieldValMetrics.totalOutcomesLogged === 0 ? (
                      <div style={{ padding: '14px 16px', borderRadius: 10, background: 'var(--card-inner)', border: '1px solid var(--border)', fontSize: '0.82rem', color: 'var(--muted)' }}>
                        No real-world harvest outcomes logged yet for your account. Open any soil report → <strong>Rotation &amp; Field Log</strong> to enter harvested yield (t/ha), post-season lab EC/pH, and blind agronomist verdicts—live MAE, RMSE, Brier score, and ECE compute automatically here.
                      </div>
                    ) : (
                      <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(150px, 1fr))', gap: 10 }}>
                        <div style={{ background: 'var(--card-inner)', border: '1px solid var(--border)', borderRadius: 10, padding: 12 }}>
                          <div className="font-mono" style={{ fontSize: '0.62rem', color: 'var(--muted)' }}>YIELD MAE / RMSE</div>
                          <div className="font-mono" style={{ fontSize: '0.96rem', fontWeight: 700, color: 'var(--text-strong)', marginTop: 4 }}>
                            {fieldValMetrics.yieldMaeTHa != null ? `${fieldValMetrics.yieldMaeTHa} / ${fieldValMetrics.yieldRmseTHa} t/ha` : 'Awaiting pairs'}
                          </div>
                        </div>
                        <div style={{ background: 'var(--card-inner)', border: '1px solid var(--border)', borderRadius: 10, padding: 12 }}>
                          <div className="font-mono" style={{ fontSize: '0.62rem', color: 'var(--muted)' }}>TOP-1 / TOP-3 MATCH</div>
                          <div className="font-mono" style={{ fontSize: '0.96rem', fontWeight: 700, color: 'var(--accent-emerald-text)', marginTop: 4 }}>
                            {fieldValMetrics.top1CropMatchRatePct != null ? `${fieldValMetrics.top1CropMatchRatePct}% / ${fieldValMetrics.top3CropMatchRatePct}%` : '—'}
                          </div>
                        </div>
                        <div style={{ background: 'var(--card-inner)', border: '1px solid var(--border)', borderRadius: 10, padding: 12 }}>
                          <div className="font-mono" style={{ fontSize: '0.62rem', color: 'var(--muted)' }}>AGRONOMIST AGREEMENT</div>
                          <div className="font-mono" style={{ fontSize: '0.96rem', fontWeight: 700, color: 'var(--accent-emerald-text)', marginTop: 4 }}>
                            {fieldValMetrics.agronomistAgreementRatePct != null ? `${fieldValMetrics.agronomistAgreementRatePct}% (n=${fieldValMetrics.agronomistReviewedCount})` : 'Pending reviews'}
                          </div>
                        </div>
                        <div style={{ background: 'var(--card-inner)', border: '1px solid var(--border)', borderRadius: 10, padding: 12 }}>
                          <div className="font-mono" style={{ fontSize: '0.62rem', color: 'var(--muted)' }}>BRIER SCORE / ECE</div>
                          <div className="font-mono" style={{ fontSize: '0.96rem', fontWeight: 700, color: 'var(--info)', marginTop: 4 }}>
                            {fieldValMetrics.brierScore != null ? `${fieldValMetrics.brierScore} / ${fieldValMetrics.expectedCalibrationError}` : 'Pending reviews'}
                          </div>
                        </div>
                        <div style={{ background: 'var(--card-inner)', border: '1px solid var(--border)', borderRadius: 10, padding: 12 }}>
                          <div className="font-mono" style={{ fontSize: '0.62rem', color: 'var(--muted)' }}>POST-SEASON ΔEC</div>
                          <div className="font-mono" style={{ fontSize: '0.96rem', fontWeight: 700, color: (fieldValMetrics.meanPostSeasonEcDeltaDsM ?? 0) <= 0 ? 'var(--accent-emerald-text)' : 'var(--accent-crimson-text)', marginTop: 4 }}>
                            {fieldValMetrics.meanPostSeasonEcDeltaDsM != null ? `${fieldValMetrics.meanPostSeasonEcDeltaDsM > 0 ? '+' : ''}${fieldValMetrics.meanPostSeasonEcDeltaDsM} dS/m` : 'No re-tests'}
                          </div>
                        </div>
                      </div>
                    )}
                  </div>
                )}

                {benchmarks?.real_lab_spatial_validation?.available && (
                  <div className="glass-panel" style={{ padding: 22, overflowX: 'auto', borderColor: 'rgba(16,185,129,0.35)' }}>
                    <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 10, marginBottom: 12 }}>
                      <div>
                        <span className="micro-eyebrow" style={{ color: '#34d399', marginBottom: 4 }}>
                          TIER 2 REAL LABORATORY VALIDATION (ZERO SYNTHETIC ROWS)
                        </span>
                        <h3 style={{ fontWeight: 800, color: 'var(--text-strong)', fontSize: '1.1rem' }}>
                          ISRIC WoSIS Spatial GroupKFold CV ({benchmarks.real_lab_spatial_validation.total_real_lab_rows_with_cec} Real Lab Profiles • {benchmarks.real_lab_spatial_validation.unique_countries} Countries)
                        </h3>
                      </div>
                      <span className="pill pill-emerald">
                        Baseline F1: {(benchmarks.real_lab_spatial_validation.deterministic_baseline?.spatial_cv_f1_macro * 100).toFixed(1)}%
                      </span>
                    </div>
                    <p style={{ fontSize: '0.8rem', color: 'var(--chrome)', marginBottom: 14 }}>
                      Target: <strong>{benchmarks.real_lab_spatial_validation.target_variable}</strong> • Protocol: <code>{benchmarks.real_lab_spatial_validation.validation_method}</code>
                    </p>
                    <table className="tm-table">
                      <thead>
                        <tr>
                          <th>Model</th>
                          <th>Spatial CV Acc</th>
                          <th>Macro F1</th>
                          <th>Overfit Gap</th>
                          <th>Fit Status</th>
                          <th>ECE</th>
                          <th>Beats Baseline</th>
                        </tr>
                      </thead>
                      <tbody>
                        {(benchmarks.real_lab_spatial_validation.spatial_cv_benchmarks || []).map((r) => (
                          <tr key={r.model}>
                            <td style={{ fontWeight: 600 }}>{r.model}</td>
                            <td className="font-mono">{(r.spatial_cv_accuracy * 100).toFixed(2)}%</td>
                            <td className="font-mono" style={{ color: '#22C55E', fontWeight: 700 }}>{(r.spatial_cv_f1_macro * 100).toFixed(2)}%</td>
                            <td className="font-mono">{r.overfit_gap !== undefined ? `${(r.overfit_gap * 100).toFixed(1)}%` : '—'}</td>
                            <td>
                              <span className={`pill ${String(r.fit_status || '').includes('Optimal') ? 'pill-emerald' : 'pill-amber'}`}>
                                {r.fit_status || 'Regularized'}
                              </span>
                            </td>
                            <td className="font-mono">{r.expected_calibration_error}</td>
                            <td>
                              <span className={`pill ${r.beats_deterministic_baseline ? 'pill-emerald' : 'pill-chrome'}`}>
                                {r.beats_deterministic_baseline ? 'Yes ✓' : 'No'}
                              </span>
                            </td>
                          </tr>
                        ))}
                      </tbody>
                    </table>
                    {benchmarks.real_lab_spatial_validation.usda_ssurgo_validation?.available && (
                      <div style={{ marginTop: 14, padding: 14, borderRadius: 10, background: 'var(--surface-container-low)', border: '1px solid var(--border)', display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(220px, 1fr))', gap: 12 }}>
                        <div>
                          <div className="micro-eyebrow">USDA SSURGO CEC SPATIAL CV (27 STATES)</div>
                          <div className="font-mono" style={{ fontSize: 15, fontWeight: 700, color: '#22C55E', marginTop: 4 }}>
                            F1 {(benchmarks.real_lab_spatial_validation.usda_ssurgo_validation.cec_spatial_cv.spatial_cv_f1_macro * 100).toFixed(2)}% • Gap {(benchmarks.real_lab_spatial_validation.usda_ssurgo_validation.cec_spatial_cv.overfit_gap * 100).toFixed(1)}%
                          </div>
                          <div style={{ fontSize: 12, color: 'var(--chrome)' }}>
                            {benchmarks.real_lab_spatial_validation.usda_ssurgo_validation.cec_spatial_cv.fit_status}
                          </div>
                        </div>
                        <div>
                          <div className="micro-eyebrow">USDA REAL SAR/ESP SODICITY DETECTION</div>
                          <div className="font-mono" style={{ fontSize: 15, fontWeight: 700, color: '#38BDF8', marginTop: 4 }}>
                            AUROC {benchmarks.real_lab_spatial_validation.usda_ssurgo_validation.sodicity_sar_esp_spatial_cv.spatial_cv_auroc} • Bal Acc {(benchmarks.real_lab_spatial_validation.usda_ssurgo_validation.sodicity_sar_esp_spatial_cv.spatial_cv_balanced_accuracy * 100).toFixed(1)}%
                          </div>
                          <div style={{ fontSize: 12, color: 'var(--chrome)' }}>
                            {benchmarks.real_lab_spatial_validation.usda_ssurgo_validation.sodicity_sar_esp_spatial_cv.rows_evaluated.toLocaleString()} real soil components evaluated
                          </div>
                        </div>
                      </div>
                    )}
                    {governance?.model_registry && (
                      <div className="font-mono" style={{ marginTop: 12, fontSize: 12, color: 'var(--muted)' }}>
                        Registry Release: <strong>{governance.model_registry.model_release_id}</strong> • Status: <strong style={{ color: '#F59E0B' }}>{governance.model_registry.approval_status}</strong> • Rule Engine: <strong>{governance.rule_engine_version}</strong>
                      </div>
                    )}
                  </div>
                )}

                {/* Everyday Plain-Language Soil Guides for Farmers */}
                <div className="glass-panel" style={{ padding: 22 }}>
                  <h3 className="font-display" style={{ fontSize: 18, fontWeight: 700, color: 'var(--text-strong)', marginBottom: 4 }}>
                    Everyday Soil Guides
                  </h3>
                  <p style={{ fontSize: 13, color: 'var(--chrome)', marginBottom: 14 }}>
                    Short, practical reads written without technical jargon.
                  </p>
                  <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(240px, 1fr))', gap: 12 }}>
                    {[
                      { title: 'Why Soil Acidity (pH) Changes Your Harvest', text: 'When soil is too sour (low pH) or too salty (high EC), plants cannot absorb fertilizer even if you add extra bags.', meta: '3 min read · Soil Basics' },
                      { title: 'Splitting Urea into Three Applications', text: 'Giving nitrogen in smaller steps (basal, tillering, flowering) prevents waste and keeps leaves green longer.', meta: '4 min read · Fertilizer Tips' },
                      { title: 'Why Lab SAR & ESP Matter Before Buying Gypsum', text: 'Never apply gypsum on acidic soil—only apply it after verifying sodium hazard (SAR/ESP) with your soil laboratory.', meta: '3 min read · Reclamation' }
                    ].map((g) => (
                      <div key={g.title} style={{ padding: 16, borderRadius: 10, background: 'var(--surface-container-low)', border: '1px solid var(--border)' }}>
                        <div style={{ fontSize: 14, fontWeight: 600, color: 'var(--text-strong)' }}>{g.title}</div>
                        <p style={{ fontSize: 12, color: 'var(--chrome)', marginTop: 6, lineHeight: 1.5 }}>{g.text}</p>
                        <span style={{ display: 'inline-block', fontSize: 12, fontWeight: 600, color: 'var(--on-primary-container)', marginTop: 8 }}>{g.meta}</span>
                      </div>
                    ))}
                  </div>
                </div>

                {benchmarks?.fertility_benchmarks && (
                  <div className="glass-panel" style={{ padding: 20, overflowX: 'auto' }}>
                    <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 10, marginBottom: 14 }}>
                      <h3 style={{ fontWeight: 700, color: 'var(--text-strong)' }}>Development Benchmark (Public &amp; Enriched Data — Pending Tier 1 Lab Retraining)</h3>
                      <span className="pill pill-amber">Pipeline Benchmark Only</span>
                    </div>
                    <table className="tm-table">
                      <thead>
                        <tr>
                          <th>Model</th>
                          <th>5-Fold CV Acc</th>
                          <th>Test Acc</th>
                          <th>Macro F1</th>
                          <th>95% CI</th>
                          <th>Latency</th>
                        </tr>
                      </thead>
                      <tbody>
                        {benchmarks.fertility_benchmarks.map((r, i) => (
                          <tr key={r.model}>
                            <td style={{ fontWeight: 600 }}>
                              {r.model} {i === 0 && <span className="pill pill-crimson" style={{ marginLeft: 8 }}>Top Ranked</span>}
                            </td>
                            <td className="font-mono">{(r.cv_accuracy_mean * 100).toFixed(2)}% ± {(r.cv_accuracy_std * 100).toFixed(2)}%</td>
                            <td className="font-mono" style={{ color: 'var(--text-strong)', fontWeight: 700 }}>{(r.test_accuracy * 100).toFixed(2)}%</td>
                            <td className="font-mono" style={{ color: 'var(--accent-emerald-text)', fontWeight: 700 }}>{(r.test_f1_macro * 100).toFixed(2)}%</td>
                            <td className="font-mono" style={{ color: 'var(--muted)' }}>[{(r.ci_95_low * 100).toFixed(1)}%, {(r.ci_95_high * 100).toFixed(1)}%]</td>
                            <td className="font-mono">{r.inference_ms_per_sample} ms</td>
                          </tr>
                        ))}
                      </tbody>
                    </table>
                  </div>
                )}

                {driftData?.features?.length > 0 && (
                  <div className="glass-panel" style={{ padding: 20, overflowX: 'auto' }}>
                    <h3 style={{ fontWeight: 700, color: 'var(--text-strong)', marginBottom: 12 }}>Population Stability Index (PSI) — Live Data Drift Monitor</h3>
                    <table className="tm-table">
                      <thead>
                        <tr>
                          <th>Feature</th>
                          <th>Training Mean</th>
                          <th>Live Production Mean</th>
                          <th>Z-Shift</th>
                          <th>PSI</th>
                          <th>Status</th>
                        </tr>
                      </thead>
                      <tbody>
                        {driftData.features.map((f) => (
                          <tr key={f.feature}>
                            <td className="font-mono" style={{ fontWeight: 600 }}>{f.feature}</td>
                            <td className="font-mono">{f.train_mean}</td>
                            <td className="font-mono">{f.live_mean}</td>
                            <td className="font-mono">{f.z_score_shift}σ</td>
                            <td className="font-mono">{f.psi}</td>
                            <td>
                              <span className={`pill ${f.status === 'Healthy' ? 'pill-emerald' : f.status === 'Moderate Shift' ? 'pill-amber' : 'pill-crimson'}`}>
                                {f.status}
                              </span>
                            </td>
                          </tr>
                        ))}
                      </tbody>
                    </table>
                  </div>
                )}

                {mcpTools?.tools && (
                  <div className="glass-panel" style={{ padding: 22 }}>
                    <h3 style={{ fontWeight: 700, color: 'var(--text-strong)', marginBottom: 14 }}>Connected Free Agronomy MCP Tools ({mcpTools.server_name})</h3>
                    <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(280px, 1fr))', gap: 14 }}>
                      {mcpTools.tools.map((tool) => (
                        <div key={tool.name} style={{ background: 'var(--card-inner)', border: '1px solid var(--border)', borderRadius: 12, padding: 16 }}>
                          <div className="font-mono" style={{ color: 'var(--accent-emerald-text)', fontSize: '0.82rem', fontWeight: 600, marginBottom: 6 }}>
                            {tool.name}()
                          </div>
                          <div style={{ fontSize: '0.82rem', color: 'var(--chrome)' }}>{tool.description}</div>
                        </div>
                      ))}
                    </div>
                  </div>
                )}
              </div>
            )}
          </div>
        )}

        {/* ==================== TAB 7: SECURITY, 2FA TOTP & AUDIT ==================== */}
        {activeTab === 'security' && (
          <div>
            <div style={{ marginBottom: 24 }}>
              <div className="micro-eyebrow" style={{ marginBottom: 6 }}>ZERO-TRUST DEFENSE • FREE RFC 6238 2FA • PROMETHEUS TELEMETRY</div>
              <h1 style={{ fontSize: '1.9rem', fontWeight: 800, color: 'var(--text-strong)' }}>Security Posture, 2FA &amp; Live Audit Trail</h1>
            </div>

            {/* Free RFC 6238 QR-Code Authenticator MFA Setup & Management Card */}
            <TotpQrCard
              user={user}
              totpSetup={totpSetup}
              totpVerifyCode={totpVerifyCode}
              setTotpVerifyCode={setTotpVerifyCode}
              totpMessage={totpMessage}
              totpError={totpError}
              recoveryCodes={recoveryCodes}
              onSetup={handleSetup2fa}
              onEnable={handleEnable2fa}
              onDisable={handleDisable2fa}
              onRegenerateRecoveryCodes={handleRegenerateRecoveryCodes}
            />

            {loadingSecurity ? (
              <TableSkeleton rows={6} />
            ) : securityPosture ? (
              <div style={{ display: 'flex', flexDirection: 'column', gap: 20 }}>
                <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(310px, 1fr))', gap: 14 }}>
                  {(securityPosture.controls || []).map((c) => (
                    <div key={c.name} className="glass-panel" style={{ padding: 20 }}>
                      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 8 }}>
                        <span style={{ fontWeight: 700, color: 'var(--text-strong)', display: 'inline-flex', alignItems: 'center', gap: 8 }}>
                          <IconLock size={15} /> {c.name}
                        </span>
                        <span className="pill pill-emerald" style={{ fontSize: '0.64rem' }}>{c.status}</span>
                      </div>
                      <p style={{ fontSize: '0.82rem', color: 'var(--chrome)' }}>{c.detail}</p>
                    </div>
                  ))}
                </div>

                <div className="glass-panel" style={{ padding: 20, overflowX: 'auto' }}>
                  <div style={{ display: 'flex', justifyContent: 'space-between', marginBottom: 14 }}>
                    <h3 style={{ fontWeight: 700, color: 'var(--text-strong)' }}>Recent Security &amp; Access Audit Events</h3>
                    <span className="pill pill-chrome">{securityPosture.activeSessions} Active Refresh Session(s)</span>
                  </div>
                  <table className="tm-table">
                    <thead>
                      <tr>
                        <th>Timestamp (UTC)</th>
                        <th>Event</th>
                        <th>Severity</th>
                        <th>Status</th>
                        <th>Details</th>
                      </tr>
                    </thead>
                    <tbody>
                      {(securityPosture.recentAuditLogs || []).map((log) => (
                        <tr key={log.id}>
                          <td className="font-mono" style={{ fontSize: '0.76rem', color: 'var(--muted)' }}>
                            {new Date(log.createdAtUtc).toLocaleString()}
                          </td>
                          <td className="font-mono" style={{ fontWeight: 600 }}>{log.eventType}</td>
                          <td>
                            <span className={`pill ${log.severity === 'Critical' ? 'pill-crimson' : log.severity === 'Warning' ? 'pill-amber' : 'pill-emerald'}`}>
                              {log.severity}
                            </span>
                          </td>
                          <td className="font-mono">{log.statusCode}</td>
                          <td style={{ color: 'var(--chrome)' }}>{log.details}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              </div>
            ) : null}
          </div>
        )}
      </main>
      </div>
    </div>
  );
}
