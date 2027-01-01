let editingId = null;

function escapeHtml(text) {
  const div = document.createElement('div');
  div.textContent = text ?? '';
  return div.innerHTML;
}

function todayIso() {
  return new Date().toISOString().slice(0, 10);
}

const energyEl = document.getElementById('energyLevel');
energyEl.addEventListener('input', () => {
  document.getElementById('energyVal').textContent = energyEl.value;
});

function resetForm() {
  editingId = null;
  document.getElementById('formHeading').textContent = 'Log Check-In';
  document.getElementById('saveBtn').textContent = 'Save Check-In';
  document.getElementById('cancelEditBtn').style.display = 'none';
  document.getElementById('logDate').value = todayIso();
  document.getElementById('sleepHours').value = '';
  document.getElementById('hrvMs').value = '';
  document.getElementById('rhrBpm').value = '';
  document.getElementById('energyLevel').value = '7';
  document.getElementById('energyVal').textContent = '7';
  document.getElementById('steps').value = '';
  document.getElementById('weightLbs').value = '';
  document.getElementById('notes').value = '';
}

document.getElementById('cancelEditBtn').addEventListener('click', resetForm);

document.getElementById('webhookUrl').textContent = new URL('api/biometrics/sync', window.location.href).href;

document.getElementById('importSamsungBtn').addEventListener('click', async () => {
  const input = document.getElementById('samsungFiles');
  const statusEl = document.getElementById('importStatus');
  if (!input.files || input.files.length === 0) {
    statusEl.textContent = 'Select a Samsung Health .zip or .csv file first.';
    return;
  }

  const formData = new FormData();
  for (const file of input.files) {
    formData.append('files', file);
  }

  statusEl.textContent = 'Importing...';
  const r = await fetch('api/biometrics/import/samsung-health', { method: 'POST', body: formData });
  if (r.ok) {
    const res = await r.json();
    statusEl.textContent = `Imported ${res.importedDays} day(s).`;
    input.value = '';
    await refresh();
  } else {
    statusEl.textContent = 'Import failed.';
  }
});

function optNum(id, isFloat) {
  const v = document.getElementById(id).value.trim();
  if (!v) return null;
  return isFloat ? parseFloat(v) : parseInt(v, 10);
}

document.getElementById('bioForm').addEventListener('submit', async e => {
  e.preventDefault();
  const payload = {
    date: document.getElementById('logDate').value || todayIso(),
    sleepHours: optNum('sleepHours', true),
    hrvMs: optNum('hrvMs', false),
    restingHrBpm: optNum('rhrBpm', false),
    energyLevel: parseInt(document.getElementById('energyLevel').value, 10) || 7,
    steps: optNum('steps', false),
    weightLbs: optNum('weightLbs', true),
    notes: document.getElementById('notes').value.trim() || null
  };

  const url = editingId ? `api/biometrics/logs/${encodeURIComponent(editingId)}` : 'api/biometrics/logs';
  const method = editingId ? 'PUT' : 'POST';

  await fetch(url, {
    method,
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(payload)
  });

  resetForm();
  await refresh();
});

async function refresh() {
  const resp = await fetch('api/biometrics/dashboard');
  const data = await resp.json();

  document.getElementById('recommendationText').textContent = data.recommendation || '';

  document.getElementById('metricsStrip').innerHTML = (data.metrics || []).map(m => `
    <div class="metric-card">
      <div class="metric-label">${escapeHtml(m.label)}</div>
      <div class="metric-val">${escapeHtml(m.value)}${m.unit ? ` <span style="font-size:0.8rem;color:#8B9BB4;">${escapeHtml(m.unit)}</span>` : ''}</div>
    </div>`).join('');

  const logs = data.logs || [];
  const list = document.getElementById('logsList');
  list.innerHTML = '';

  if (logs.length === 0) {
    list.innerHTML = '<p class="subtitle">No biometric check-ins yet. Log your first morning check-in on the left.</p>';
    return;
  }

  logs.forEach(l => {
    const div = document.createElement('div');
    div.className = 'log-item';
    const parts = [];
    if (l.sleepHours != null) parts.push(`Sleep: ${l.sleepHours}h`);
    if (l.hrvMs != null) parts.push(`HRV: ${l.hrvMs}ms`);
    if (l.restingHrBpm != null) parts.push(`RHR: ${l.restingHrBpm}bpm`);
    parts.push(`Energy: ${l.energyLevel}/10`);
    if (l.steps != null) parts.push(`Steps: ${l.steps}`);

    div.innerHTML = `
      <div class="log-head">
        <div>
          <strong>${escapeHtml(l.date)}</strong>
          <span class="badge" style="margin-left:8px;">Readiness ${l.readinessScore}%</span>
        </div>
        <div class="inline-actions">
          <button type="button" class="btn-ghost edit-btn" style="padding:4px 10px;font-size:0.8rem;">Edit</button>
          <button type="button" class="btn-ghost del-btn" style="padding:4px 10px;font-size:0.8rem;border-color:#F87171;color:#F87171;">Delete</button>
        </div>
      </div>
      <div class="log-stats">${escapeHtml(parts.join(' · '))}</div>
      ${l.notes ? `<div class="log-notes">${escapeHtml(l.notes)}</div>` : ''}
    `;

    div.querySelector('.edit-btn').addEventListener('click', () => {
      editingId = l.id;
      document.getElementById('formHeading').textContent = 'Edit Check-In';
      document.getElementById('saveBtn').textContent = 'Update Check-In';
      document.getElementById('cancelEditBtn').style.display = 'inline-block';
      document.getElementById('logDate').value = l.date;
      document.getElementById('sleepHours').value = l.sleepHours ?? '';
      document.getElementById('hrvMs').value = l.hrvMs ?? '';
      document.getElementById('rhrBpm').value = l.restingHrBpm ?? '';
      document.getElementById('energyLevel').value = l.energyLevel;
      document.getElementById('energyVal').textContent = String(l.energyLevel);
      document.getElementById('steps').value = l.steps ?? '';
      document.getElementById('weightLbs').value = l.weightLbs ?? '';
      document.getElementById('notes').value = l.notes || '';
      window.scrollTo({ top: 0, behavior: 'smooth' });
    });

    div.querySelector('.del-btn').addEventListener('click', async () => {
      await fetch(`api/biometrics/logs/${encodeURIComponent(l.id)}`, { method: 'DELETE' });
      if (editingId === l.id) resetForm();
      await refresh();
    });

    list.appendChild(div);
  });
}

resetForm();
refresh();
