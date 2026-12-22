import { useEffect, useState } from 'react';
import { api } from '../services/api';
import { IconBadgeCheck, IconTrendingUp } from './Icons';

function buildRotationPlan(sample) {
  const crop = String(sample?.topRecommendedCrop || 'maize').toLowerCase();
  const season = sample?.season || 'Kharif';
  const lowN = Number(sample?.nitrogen || 60) < 55;
  const highEc = Number(sample?.ec || 1.2) >= 3.2;

  if (highEc) {
    return [
      { stage: 'Season 1 (Reclamation)', season, crop: 'Sesbania (Dhaincha) Green Manure + Gypsum', benefit: 'Bio-reclaims sodic/saline pores and adds 40–60 kg/ha organic N.' },
      { stage: 'Season 2 (Salt-Tolerant)', season: season === 'Kharif' ? 'Rabi' : 'Kharif', crop: 'Barley or Salt-Tolerant Wheat', benefit: 'High EC threshold (6–8 dS/m) protects farm revenue during leaching.' },
      { stage: 'Season 3 (Cash Crop)', season, crop: 'Cotton or Sorghum', benefit: 'Deep taproot improves drainage and breaks subsurface hardpan.' }
    ];
  }

  return [
    { stage: 'Season 1 (Primary Match)', season, crop: crop.charAt(0).toUpperCase() + crop.slice(1), benefit: `Best current soil suitability match (Health ${Math.round(sample?.soilHealthScore || 80)}/100).` },
    { stage: 'Season 2 (Nitrogen Fixer)', season: season === 'Kharif' ? 'Rabi' : 'Kharif', crop: lowN ? 'Chickpea or Lentil (Legume)' : 'Mungbean or Berseem Clover', benefit: 'Biological Rhizobium fixation restores 35–55 kg N/ha and cuts Urea cost next season.' },
    { stage: 'Season 3 (Soil Restorative)', season, crop: crop === 'rice' ? 'Wheat / Canola Break Crop' : 'Maize + Cowpea Intercrop', benefit: 'Breaks pest/weed cycles and sustains organic carbon above 0.75%.' }
  ];
}

/**
 * 3-Season Crop Rotation Planner + Live LIMS Harvest Outcome Feedback Loop.
 * Connects directly to POST/GET /api/v1/soil-samples/{id}/feedback for empirical model calibration.
 */
export function RotationAndFeedbackPanel({ sample, currency = 'PKR' }) {
  const [feedbacks, setFeedbacks] = useState([]);
  const [saving, setSaving] = useState(false);
  const [notice, setNotice] = useState('');
  const [error, setError] = useState('');
  const [fb, setFb] = useState({
    followedRecommendation: true,
    actualCropPlanted: sample?.topRecommendedCrop || '',
    actualUreaKgHa: '',
    actualDapKgHa: '',
    actualInputCostPerHa: '',
    actualHarvestedYieldTHa: '',
    postSeasonPh: '',
    postSeasonEc: '',
    postSeasonEspPct: '',
    agronomistVerdict: 'Pending',
    outcomeNotes: ''
  });

  useEffect(() => {
    if (!sample?.id) return;
    let active = true;
    api
      .getOutcomeFeedbacks(sample.id)
      .then((res) => {
        if (active) setFeedbacks(res.items || []);
      })
      .catch(() => {
        if (active) setFeedbacks([]);
      });
    return () => {
      active = false;
    };
  }, [sample?.id]);

  const rotation = buildRotationPlan(sample);

  const handleSubmit = async (e) => {
    e.preventDefault();
    if (!sample?.id) return;
    setSaving(true);
    setNotice('');
    setError('');
    try {
      const optNum = (v) => (v === '' || v === null || v === undefined ? null : Number(v));
      const created = await api.recordOutcomeFeedback(sample.id, {
        followedRecommendation: fb.followedRecommendation,
        actualCropPlanted: fb.actualCropPlanted || sample.topRecommendedCrop,
        actualUreaKgHa: optNum(fb.actualUreaKgHa),
        actualDapKgHa: optNum(fb.actualDapKgHa),
        actualInputCostPerHa: optNum(fb.actualInputCostPerHa),
        actualHarvestedYieldTHa: optNum(fb.actualHarvestedYieldTHa),
        postSeasonPh: optNum(fb.postSeasonPh),
        postSeasonEc: optNum(fb.postSeasonEc),
        postSeasonEspPct: optNum(fb.postSeasonEspPct),
        agronomistVerdict: fb.agronomistVerdict || 'Pending',
        currency,
        outcomeNotes: fb.outcomeNotes || null
      });
      setFeedbacks((prev) => [created, ...prev]);
      setNotice('Harvest outcome & post-season lab re-test logged securely to your empirical validation tracker!');
      setFb((prev) => ({
        ...prev,
        actualInputCostPerHa: '',
        actualHarvestedYieldTHa: '',
        postSeasonPh: '',
        postSeasonEc: '',
        postSeasonEspPct: '',
        agronomistVerdict: 'Pending',
        outcomeNotes: ''
      }));
    } catch (err) {
      setError(err.message || 'Unable to record outcome feedback.');
    } finally {
      setSaving(false);
    }
  };

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 18 }}>
      {/* 3-Season Crop Rotation Plan */}
      <div className="glass-panel" style={{ padding: 22 }}>
        <span className="micro-eyebrow" style={{ marginBottom: 4 }}>MULTI-SEASON SUSTAINABILITY</span>
        <h3 style={{ fontSize: '1.06rem', fontWeight: 800, color: 'var(--text-strong)', display: 'flex', alignItems: 'center', gap: 8, marginBottom: 14 }}>
          <IconTrendingUp size={17} /> Recommended 3-Season Crop Rotation Plan
        </h3>
        <div className="analytics-three-col">
          {rotation.map((step, i) => (
            <div key={step.stage} style={{ background: 'var(--card-inner)', border: '1px solid var(--border)', borderRadius: 12, padding: 16 }}>
              <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 8 }}>
                <span className="pill pill-crimson" style={{ fontSize: '0.66rem' }}>Step {i + 1}</span>
                <span className="font-mono" style={{ fontSize: '0.68rem', color: 'var(--muted)' }}>{step.season}</span>
              </div>
              <div style={{ fontWeight: 700, fontSize: '0.96rem', color: 'var(--text-strong)', marginBottom: 6 }}>{step.crop}</div>
              <p style={{ fontSize: '0.78rem', color: 'var(--chrome)', lineHeight: 1.55 }}>{step.benefit}</p>
            </div>
          ))}
        </div>
      </div>

      {/* Harvest Outcome Feedback Loop */}
      <div className="glass-panel" style={{ padding: 22 }}>
        <span className="micro-eyebrow" style={{ marginBottom: 4 }}>CLOSED-LOOP EMPIRICAL VALIDATION</span>
        <h3 style={{ fontSize: '1.06rem', fontWeight: 800, color: 'var(--text-strong)', display: 'flex', alignItems: 'center', gap: 8, marginBottom: 12 }}>
          <IconBadgeCheck size={17} /> Log Actual Field Implementation &amp; Harvest Yield
        </h3>

        <form onSubmit={handleSubmit} style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(165px, 1fr))', gap: 10 }}>
            <div>
              <label className="field-label">Actual Crop Planted</label>
              <input
                className="input-dark"
                value={fb.actualCropPlanted}
                onChange={(e) => setFb({ ...fb, actualCropPlanted: e.target.value })}
                placeholder={sample?.topRecommendedCrop || 'Maize'}
              />
            </div>
            <div>
              <label className="field-label">Actual Yield (t/ha)</label>
              <input
                type="number"
                step="0.1"
                min="0"
                className="input-dark font-mono"
                value={fb.actualHarvestedYieldTHa}
                onChange={(e) => setFb({ ...fb, actualHarvestedYieldTHa: e.target.value })}
                placeholder="e.g. 5.8"
              />
            </div>
            <div>
              <label className="field-label">Actual Cost ({currency}/ha)</label>
              <input
                type="number"
                step="100"
                min="0"
                className="input-dark font-mono"
                value={fb.actualInputCostPerHa}
                onChange={(e) => setFb({ ...fb, actualInputCostPerHa: e.target.value })}
                placeholder="e.g. 155000"
              />
            </div>
            <div>
              <label className="field-label">Actual Urea / DAP (kg/ha)</label>
              <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 6 }}>
                <input
                  type="number"
                  step="1"
                  min="0"
                  className="input-dark font-mono"
                  value={fb.actualUreaKgHa}
                  onChange={(e) => setFb({ ...fb, actualUreaKgHa: e.target.value })}
                  placeholder="Urea"
                />
                <input
                  type="number"
                  step="1"
                  min="0"
                  className="input-dark font-mono"
                  value={fb.actualDapKgHa}
                  onChange={(e) => setFb({ ...fb, actualDapKgHa: e.target.value })}
                  placeholder="DAP"
                />
              </div>
            </div>
            <div>
              <label className="field-label">Post-Season Lab Re-Test (pH / EC / ESP)</label>
              <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr 1fr', gap: 6 }}>
                <input
                  type="number"
                  step="0.1"
                  min="2.5"
                  max="11.5"
                  className="input-dark font-mono"
                  value={fb.postSeasonPh}
                  onChange={(e) => setFb({ ...fb, postSeasonPh: e.target.value })}
                  placeholder="pH"
                />
                <input
                  type="number"
                  step="0.1"
                  min="0"
                  max="30"
                  className="input-dark font-mono"
                  value={fb.postSeasonEc}
                  onChange={(e) => setFb({ ...fb, postSeasonEc: e.target.value })}
                  placeholder="EC"
                />
                <input
                  type="number"
                  step="0.5"
                  min="0"
                  max="100"
                  className="input-dark font-mono"
                  value={fb.postSeasonEspPct}
                  onChange={(e) => setFb({ ...fb, postSeasonEspPct: e.target.value })}
                  placeholder="ESP%"
                />
              </div>
            </div>
            <div>
              <label className="field-label">Agronomist Blind Verdict</label>
              <select
                className="select-dark"
                value={fb.agronomistVerdict}
                onChange={(e) => setFb({ ...fb, agronomistVerdict: e.target.value })}
              >
                <option value="Pending">Pending Expert Review</option>
                <option value="Agreed">Agreed (Valid Recommendation)</option>
                <option value="Partially_Agreed">Partially Agreed (Needs Tuning)</option>
                <option value="Disagreed">Disagreed (Invalid)</option>
              </select>
            </div>
          </div>

          <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', flexWrap: 'wrap', gap: 12 }}>
            <label style={{ display: 'inline-flex', alignItems: 'center', gap: 8, fontSize: '0.82rem', color: 'var(--chrome)', cursor: 'pointer' }}>
              <input
                type="checkbox"
                checked={fb.followedRecommendation}
                onChange={(e) => setFb({ ...fb, followedRecommendation: e.target.checked })}
              />
              Followed TerraMind crop &amp; fertilizer recommendation
            </label>
            <button type="submit" disabled={saving} className="btn btn-crimson">
              {saving ? 'Recording Outcome...' : 'Save Harvest Outcome'}
            </button>
          </div>

          {notice && <div style={{ fontSize: '0.8rem', color: '#22C55E' }}>✓ {notice}</div>}
          {error && <div style={{ fontSize: '0.8rem', color: '#EF4444' }}>{error}</div>}
        </form>

        {feedbacks.length > 0 && (
          <div style={{ marginTop: 16, paddingTop: 14, borderTop: '1px solid var(--border)', overflowX: 'auto' }}>
            <table className="tm-table">
              <thead>
                <tr>
                  <th>Planted Crop</th>
                  <th>Followed AI?</th>
                  <th>Yield (Act / Pred)</th>
                  <th>Post-Season pH / EC</th>
                  <th>Agronomist Verdict</th>
                </tr>
              </thead>
              <tbody>
                {feedbacks.map((item) => (
                  <tr key={item.id}>
                    <td style={{ fontWeight: 600, textTransform: 'capitalize' }}>{item.actualCropPlanted || '—'}</td>
                    <td>{item.followedRecommendation ? 'Yes' : 'Modified'}</td>
                    <td className="font-mono">
                      {item.actualHarvestedYieldTHa ?? '—'} / {item.predictedYieldTHa ?? '—'} t/ha
                    </td>
                    <td className="font-mono">
                      {item.postSeasonPh ?? '—'} / {item.postSeasonEc != null ? `${item.postSeasonEc} dS/m` : '—'}
                    </td>
                    <td>
                      <span className={`pill ${item.agronomistVerdict === 'Agreed' ? 'pill-emerald' : item.agronomistVerdict === 'Disagreed' ? 'pill-crimson' : 'pill-amber'}`}>
                        {String(item.agronomistVerdict || 'Pending').replace('_', ' ')}
                      </span>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </div>
    </div>
  );
}
