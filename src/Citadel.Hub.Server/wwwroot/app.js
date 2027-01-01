function escapeHtml(text) {
  const div = document.createElement('div');
  div.textContent = text ?? '';
  return div.innerHTML;
}

document.getElementById('refreshBtn').addEventListener('click', refresh);

document.getElementById('ingestForm').addEventListener('submit', async e => {
  e.preventDefault();
  const targetModuleId = document.getElementById('ingestTarget').value;
  const rawText = document.getElementById('ingestText').value.trim();
  if (!rawText || !targetModuleId) return;

  await fetch('api/ingest', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ rawText, targetModuleId, priority: 'Normal' })
  });

  document.getElementById('ingestText').value = '';
  await refresh();
});

async function refresh() {
  const [nsResp, pagesResp, metricsResp, tasksResp, calResp] = await Promise.all([
    fetch('api/north-star'),
    fetch('api/pages'),
    fetch('api/metrics'),
    fetch('api/tasks'),
    fetch('api/calendar')
  ]);

  if (nsResp.ok) {
    const ns = await nsResp.json();
    document.getElementById('northStarFocus').textContent = ns.dailyFocus || ns.displayName || 'Citadel Command Center';
  }

  if (pagesResp.ok) {
    const pagesData = await pagesResp.json();
    const spokes = (pagesData.pages || []).filter(p => p.moduleId !== 'hub');

    const sel = document.getElementById('ingestTarget');
    const prev = sel.value;
    sel.innerHTML = spokes.map(p => `<option value="${escapeHtml(p.moduleId)}">${escapeHtml(p.name)}</option>`).join('');
    if (prev) sel.value = prev;

    const modList = document.getElementById('modulesList');
    const isProxied = !['localhost', '127.0.0.1'].includes(window.location.hostname);
    modList.innerHTML = spokes.length === 0
      ? '<p class="subtitle">No spoke modules registered yet.</p>'
      : spokes.map(p => {
        const href = isProxied ? `${p.aliasPath}/` : p.pageUrl;
        return `
        <div class="module-row">
          <div>
            <strong>${escapeHtml(p.name)}</strong>
            <span class="badge">${p.isOnline ? 'Online' : 'Offline'}</span>
            <div class="subtitle">${escapeHtml(href)}</div>
          </div>
          <a class="btn-ghost" href="${escapeHtml(href)}" target="_blank" rel="noopener">Open</a>
        </div>`;
      }).join('');
  }

  if (metricsResp.ok) {
    const mData = await metricsResp.json();
    const items = mData.items || [];
    document.getElementById('metricsStrip').innerHTML = items.map(m => `
      <div class="metric-card">
        <div class="metric-label">${escapeHtml(m.label)}</div>
        <div class="metric-val">${escapeHtml(m.value)}${m.unit ? ` <span style="font-size:0.8rem;color:#8B9BB4;">${escapeHtml(m.unit)}</span>` : ''}</div>
      </div>`).join('');
  }

  if (tasksResp.ok) {
    const tData = await tasksResp.json();
    const tasks = tData.items || [];
    const ul = document.getElementById('tasksList');
    ul.innerHTML = '';
    if (tasks.length === 0) {
      ul.innerHTML = '<li class="subtitle">No active tasks across modules.</li>';
    } else {
      tasks.forEach(t => {
        const li = document.createElement('li');
        li.className = 'task-item';
        li.innerHTML = `
          <div>
            <span style="${t.isCompleted ? 'text-decoration:line-through;opacity:0.6;' : ''}">${escapeHtml(t.title)}</span>
            <span class="badge">${escapeHtml(t.moduleId)}</span>
          </div>
          <button type="button" class="btn-ghost">${t.isCompleted ? 'Undo' : 'Done'}</button>
        `;
        li.querySelector('button').addEventListener('click', async () => {
          await fetch(`api/tasks/${encodeURIComponent(t.moduleId)}/${encodeURIComponent(t.id)}/toggle`, { method: 'POST' });
          await refresh();
        });
        ul.appendChild(li);
      });
    }
  }

  if (calResp.ok) {
    const cData = await calResp.json();
    const events = cData.items || [];
    const calUl = document.getElementById('calendarList');
    calUl.innerHTML = events.length === 0
      ? '<li class="subtitle">No upcoming calendar blocks.</li>'
      : events.map(ev => `
        <li class="task-item">
          <div><strong>${escapeHtml(ev.title)}</strong> <span class="badge">${escapeHtml(ev.moduleId)}</span></div>
          <span class="subtitle">${new Date(ev.startUtc).toLocaleString()}</span>
        </li>`).join('');
  }
}

refresh();
