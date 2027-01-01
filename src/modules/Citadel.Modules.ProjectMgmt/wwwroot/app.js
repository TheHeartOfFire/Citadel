let selectedProjectId = null;
let editingProject = false;

document.getElementById('projectForm').addEventListener('submit', async e => {
  e.preventDefault();
  const name = document.getElementById('projectName').value.trim();
  const description = document.getElementById('projectDesc').value.trim() || null;
  if (!name) return;
  const resp = await fetch('/api/pm/projects', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ name, description })
  });
  const created = await resp.json();
  selectedProjectId = created.id;
  editingProject = false;
  document.getElementById('projectName').value = '';
  document.getElementById('projectDesc').value = '';
  await refresh();
});

function escapeHtml(text) {
  const div = document.createElement('div');
  div.textContent = text ?? '';
  return div.innerHTML;
}

async function toggleTask(id) {
  await fetch(`/citadel/tasks/${encodeURIComponent(id)}/toggle`, { method: 'POST' });
  await refresh();
}

async function refresh() {
  const resp = await fetch('/api/pm/dashboard');
  const data = await resp.json();

  document.getElementById('metricsStrip').innerHTML = (data.metrics || []).map(m => `
    <div class="metric-card">
      <div class="metric-label">${escapeHtml(m.label)}</div>
      <div class="metric-val">${escapeHtml(m.value)}</div>
    </div>`).join('');

  const projects = data.projects || [];
  if (!selectedProjectId && projects.length > 0) {
    selectedProjectId = projects[0].id;
  }

  const projList = document.getElementById('projectList');
  projList.innerHTML = '';
  projects.forEach(p => {
    const li = document.createElement('li');
    li.className = `item ${p.id === selectedProjectId ? 'active' : ''}`;
    li.textContent = p.name;
    li.addEventListener('click', () => { selectedProjectId = p.id; refresh(); });
    projList.appendChild(li);
  });

  const detail = document.getElementById('projectDetail');
  const project = projects.find(p => p.id === selectedProjectId);
  if (!project) {
    detail.innerHTML = '<p class="hint">Create a project above to get started.</p>';
    return;
  }

  const phases = (data.phases || []).filter(ph => ph.projectId === project.id);
  const allTasks = data.tasks || [];
  const activePhase = phases.find(ph => {
    const pt = allTasks.filter(t => t.phaseId === ph.id);
    return pt.length === 0 || pt.some(t => !t.isCompleted);
  }) || phases[phases.length - 1];

  detail.innerHTML = `
    <div style="display:flex;justify-content:space-between;align-items:flex-start;gap:12px;margin-bottom:10px;flex-wrap:wrap;">
      <div>
        <h2 style="margin:0;">${escapeHtml(project.name)}</h2>
        <p class="hint" style="margin:4px 0 0;">${escapeHtml(project.description || 'No project description yet.')}</p>
      </div>
      <div class="inline-form">
        <button type="button" class="btn-ghost" id="syncPlannerBtn">Sync to Planner</button>
        <button type="button" class="btn-ghost" id="editProjectBtn">${editingProject ? 'Close Edit' : 'Edit Info'}</button>
        <button type="button" class="btn-ghost" id="deleteProjectBtn" style="border-color:#F87171;color:#F87171;">Delete</button>
      </div>
    </div>
    ${editingProject ? `
      <form class="inline-form" id="editProjectForm" style="margin-bottom:14px;">
        <input type="text" id="editProjName" value="${escapeHtml(project.name)}" required />
        <input type="text" id="editProjDesc" value="${escapeHtml(project.description || '')}" placeholder="Project description..." style="flex:1;" />
        <button type="submit" class="btn-primary">Save</button>
      </form>
    ` : ''}
    <div style="margin-bottom:12px;">
      <form class="inline-form" id="phaseForm">
        <input type="text" id="phaseName" placeholder="Add phase..." required />
        <button type="submit" class="btn-ghost">+ Phase</button>
      </form>
    </div>
    <div id="phasesContainer"></div>
  `;

  document.getElementById('syncPlannerBtn').addEventListener('click', async e => {
    const btn = e.target;
    btn.disabled = true;
    btn.textContent = 'Syncing...';
    const r = await fetch('/api/pm/sync-planner', { method: 'POST' });
    if (r.ok) {
      const res = await r.json();
      btn.textContent = `Synced (${res.syncedTasks ?? 0} tasks)!`;
    } else {
      btn.textContent = 'Sync Failed';
    }
    setTimeout(() => { btn.textContent = 'Sync to Planner'; btn.disabled = false; }, 1800);
  });

  document.getElementById('editProjectBtn').addEventListener('click', () => {
    editingProject = !editingProject;
    refresh();
  });

  document.getElementById('deleteProjectBtn').addEventListener('click', async () => {
    await fetch(`/api/pm/projects/${encodeURIComponent(project.id)}`, { method: 'DELETE' });
    selectedProjectId = null;
    editingProject = false;
    await refresh();
  });

  if (editingProject) {
    document.getElementById('editProjectForm').addEventListener('submit', async e => {
      e.preventDefault();
      const name = document.getElementById('editProjName').value.trim();
      const description = document.getElementById('editProjDesc').value.trim() || null;
      if (!name) return;
      await fetch(`/api/pm/projects/${encodeURIComponent(project.id)}`, {
        method: 'PUT',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ name, description })
      });
      editingProject = false;
      await refresh();
    });
  }

  document.getElementById('phaseForm').addEventListener('submit', async e => {
    e.preventDefault();
    const name = document.getElementById('phaseName').value.trim();
    if (!name) return;
    await fetch('/api/pm/phases', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ projectId: project.id, name })
    });
    await refresh();
  });

  const container = document.getElementById('phasesContainer');
  phases.forEach(ph => {
    const pt = allTasks.filter(t => t.phaseId === ph.id);
    const done = pt.filter(t => t.isCompleted).length;
    const pct = pt.length === 0 ? 0 : Math.round((done / pt.length) * 100);
    const isActive = activePhase && ph.id === activePhase.id;

    const card = document.createElement('div');
    card.className = `phase-card ${isActive ? 'active-phase' : ''}`;
    card.innerHTML = `
      <div style="display:flex;justify-content:space-between;align-items:center;">
        <strong>${escapeHtml(ph.name)}</strong>
        <span class="badge">${isActive ? 'Active Phase · ' : ''}${pct}% (${done}/${pt.length})</span>
      </div>
      <div class="bar"><div class="fill" style="width:${pct}%"></div></div>
      ${isActive ? `
        <form class="inline-form" data-phase="${ph.id}" style="margin:10px 0;">
          <input type="text" placeholder="Add bite-sized step..." required style="flex:1;" />
          <select>
            <option value="Sequential">Sequential</option>
            <option value="Async">Async (Low-Impact)</option>
          </select>
          <button type="submit" class="btn-primary">Add Step</button>
        </form>
        <ul class="list" data-tasks="${ph.id}"></ul>
      ` : ''}
    `;

    if (isActive) {
      card.querySelector('form').addEventListener('submit', async e => {
        e.preventDefault();
        const title = e.target.querySelector('input').value.trim();
        const executionMode = e.target.querySelector('select').value;
        if (!title) return;
        await fetch('/api/pm/tasks', {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ phaseId: ph.id, title, executionMode })
        });
        await refresh();
      });

      const ul = card.querySelector('ul');
      pt.forEach(t => {
        const li = document.createElement('li');
        li.className = 'item';
        li.innerHTML = `
          <div>
            <span style="${t.isCompleted ? 'text-decoration:line-through;opacity:0.6;' : ''}">${escapeHtml(t.title)}</span>
            <span class="badge" style="margin-left:6px;">${escapeHtml(t.executionMode)}</span>
          </div>
          <div class="inline-form">
            ${t.isCompleted ? '' : '<button type="button" class="btn-ghost send-planner-btn">→ Planner</button>'}
            <button type="button" class="btn-ghost toggle-task-btn">${t.isCompleted ? 'Undo' : 'Done'}</button>
          </div>
        `;
        li.querySelector('.toggle-task-btn').addEventListener('click', () => toggleTask(t.id));
        const sendBtn = li.querySelector('.send-planner-btn');
        if (sendBtn) {
          sendBtn.addEventListener('click', async () => {
            sendBtn.disabled = true;
            sendBtn.textContent = 'Sending...';
            const r = await fetch(`/api/pm/tasks/${encodeURIComponent(t.id)}/send-to-planner`, { method: 'POST' });
            sendBtn.textContent = r.ok ? 'Sent!' : 'Planner Offline';
            setTimeout(() => { sendBtn.textContent = '→ Planner'; sendBtn.disabled = false; }, 1800);
          });
        }
        ul.appendChild(li);
      });
    }

    container.appendChild(card);
  });
}

refresh();
