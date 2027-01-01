let editingId = null;

function escapeHtml(text) {
  const div = document.createElement('div');
  div.textContent = text ?? '';
  return div.innerHTML;
}

function resetForm() {
  editingId = null;
  document.getElementById('formHeading').textContent = 'Add Chore';
  document.getElementById('saveChoreBtn').textContent = 'Add Chore';
  document.getElementById('cancelEditBtn').style.display = 'none';
  document.getElementById('choreTitle').value = '';
  document.getElementById('choreArea').value = '';
  document.getElementById('choreRequestedBy').value = '';
  document.getElementById('chorePriority').value = 'Normal';
  document.getElementById('choreRecurrence').value = '';
  document.getElementById('choreLowImpact').checked = true;
}

document.getElementById('cancelEditBtn').addEventListener('click', resetForm);
document.getElementById('searchInput').addEventListener('input', refresh);
document.getElementById('statusFilter').addEventListener('change', refresh);

document.getElementById('syncPlannerBtn').addEventListener('click', async e => {
  const btn = e.target;
  btn.disabled = true;
  btn.textContent = 'Syncing...';
  const r = await fetch('/api/honeydo/sync-planner', { method: 'POST' });
  if (r.ok) {
    const res = await r.json();
    btn.textContent = `Synced (${res.syncedChores ?? 0})!`;
  } else {
    btn.textContent = 'Sync Failed';
  }
  setTimeout(() => { btn.textContent = 'Sync to Planner'; btn.disabled = false; }, 1800);
});

document.getElementById('choreForm').addEventListener('submit', async e => {
  e.preventDefault();
  const title = document.getElementById('choreTitle').value.trim();
  const area = document.getElementById('choreArea').value.trim() || null;
  const requestedBy = document.getElementById('choreRequestedBy').value.trim() || null;
  const priority = document.getElementById('chorePriority').value;
  const recVal = document.getElementById('choreRecurrence').value;
  const recurrenceDays = recVal ? parseInt(recVal, 10) : null;
  const isLowImpact = document.getElementById('choreLowImpact').checked;
  if (!title) return;

  const url = editingId ? `/api/honeydo/chores/${encodeURIComponent(editingId)}` : '/api/honeydo/chores';
  const method = editingId ? 'PUT' : 'POST';

  await fetch(url, {
    method,
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ title, area, requestedBy, priority, isLowImpact, recurrenceDays })
  });

  resetForm();
  await refresh();
});

async function refresh() {
  const resp = await fetch('/api/honeydo/dashboard');
  const data = await resp.json();

  document.getElementById('metricsStrip').innerHTML = (data.metrics || []).map(m => `
    <div class="metric-card">
      <div class="metric-label">${escapeHtml(m.label)}</div>
      <div class="metric-val">${escapeHtml(m.value)}</div>
    </div>`).join('');

  const status = document.getElementById('statusFilter').value;
  const q = document.getElementById('searchInput').value.trim().toLowerCase();

  let chores = data.chores || [];
  if (status === 'open') chores = chores.filter(c => !c.isCompleted);
  else if (status === 'fruit') chores = chores.filter(c => !c.isCompleted && c.isLowImpact);
  else if (status === 'done') chores = chores.filter(c => c.isCompleted);

  if (q) {
    chores = chores.filter(c =>
      (c.title || '').toLowerCase().includes(q)
      || (c.area || '').toLowerCase().includes(q)
      || (c.requestedBy || '').toLowerCase().includes(q));
  }

  const list = document.getElementById('choresList');
  list.innerHTML = '';

  if (chores.length === 0) {
    list.innerHTML = '<li class="subtitle">No chores match the current filter.</li>';
    return;
  }

  chores.forEach(c => {
    const li = document.createElement('li');
    li.className = 'chore-item';
    const recBadge = c.recurrenceDays ? `<span class="badge">Every ${c.recurrenceDays}d</span>` : '';
    const areaBadge = c.area ? `<span class="badge badge-ice">${escapeHtml(c.area)}</span>` : '';
    const reqBadge = c.requestedBy ? `<span class="badge">For ${escapeHtml(c.requestedBy)}</span>` : '';

    li.innerHTML = `
      <div>
        <strong style="${c.isCompleted ? 'text-decoration:line-through;opacity:0.6;' : ''}">${escapeHtml(c.title)}</strong>
        ${areaBadge}${reqBadge}${recBadge}
      </div>
      <div class="inline-actions">
        ${c.isCompleted ? '' : '<button type="button" class="btn-ghost send-btn">→ Planner</button>'}
        <button type="button" class="btn-ghost edit-btn">Edit</button>
        <button type="button" class="btn-ghost toggle-btn">${c.isCompleted ? 'Undo' : 'Done'}</button>
        <button type="button" class="btn-ghost del-btn" style="border-color:#F87171;color:#F87171;">Delete</button>
      </div>
    `;

    li.querySelector('.toggle-btn').addEventListener('click', async () => {
      await fetch(`/citadel/tasks/${encodeURIComponent(c.id)}/toggle`, { method: 'POST' });
      await refresh();
    });

    const sendBtn = li.querySelector('.send-btn');
    if (sendBtn) {
      sendBtn.addEventListener('click', async () => {
        sendBtn.disabled = true;
        sendBtn.textContent = 'Sending...';
        const r = await fetch(`/api/honeydo/chores/${encodeURIComponent(c.id)}/send-to-planner`, { method: 'POST' });
        sendBtn.textContent = r.ok ? 'Sent!' : 'Planner Offline';
        setTimeout(() => { sendBtn.textContent = '→ Planner'; sendBtn.disabled = false; }, 1800);
      });
    }

    li.querySelector('.edit-btn').addEventListener('click', () => {
      editingId = c.id;
      document.getElementById('formHeading').textContent = 'Edit Chore';
      document.getElementById('saveChoreBtn').textContent = 'Save Changes';
      document.getElementById('cancelEditBtn').style.display = 'inline-block';
      document.getElementById('choreTitle').value = c.title;
      document.getElementById('choreArea').value = c.area || '';
      document.getElementById('choreRequestedBy').value = c.requestedBy || '';
      document.getElementById('chorePriority').value = c.priority;
      document.getElementById('choreRecurrence').value = c.recurrenceDays ? String(c.recurrenceDays) : '';
      document.getElementById('choreLowImpact').checked = !!c.isLowImpact;
      window.scrollTo({ top: 0, behavior: 'smooth' });
    });

    li.querySelector('.del-btn').addEventListener('click', async () => {
      await fetch(`/api/honeydo/chores/${encodeURIComponent(c.id)}`, { method: 'DELETE' });
      if (editingId === c.id) resetForm();
      await refresh();
    });

    list.appendChild(li);
  });
}

refresh();
