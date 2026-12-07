let activeDate = new Date().toISOString().slice(0, 10);
let editingBlockId = null;

document.querySelectorAll('.tab').forEach(btn => {
  btn.addEventListener('click', () => {
    document.querySelectorAll('.tab').forEach(b => b.classList.remove('active'));
    document.querySelectorAll('.tab-panel').forEach(p => p.classList.remove('active'));
    btn.classList.add('active');
    document.getElementById(`tab-${btn.dataset.tab}`).classList.add('active');
  });
});

document.getElementById('prevDayBtn').addEventListener('click', () => shiftDay(-1));
document.getElementById('nextDayBtn').addEventListener('click', () => shiftDay(1));
document.getElementById('todayBtn').addEventListener('click', () => {
  activeDate = new Date().toISOString().slice(0, 10);
  refresh();
});

function shiftDay(days) {
  const d = new Date(`${activeDate}T00:00:00Z`);
  d.setUTCDate(d.getUTCDate() + days);
  activeDate = d.toISOString().slice(0, 10);
  refresh();
}

document.getElementById('blockCancelBtn').addEventListener('click', resetBlockForm);

function resetBlockForm() {
  editingBlockId = null;
  document.getElementById('blockTitle').value = '';
  document.getElementById('blockSubmitBtn').textContent = 'Schedule';
  document.getElementById('blockCancelBtn').style.display = 'none';
}

function startEditBlock(block) {
  editingBlockId = block.id;
  document.getElementById('blockTitle').value = block.title;
  document.getElementById('blockStart').value = new Date(block.startUtc).toISOString().slice(11, 16);
  document.getElementById('blockEnd').value = new Date(block.endUtc).toISOString().slice(11, 16);
  document.getElementById('blockBandwidth').value = block.bandwidth || 'Focused';
  document.getElementById('blockRecurrence').value = block.recurrence || 'None';
  document.getElementById('blockSubmitBtn').textContent = 'Save Changes';
  document.getElementById('blockCancelBtn').style.display = 'inline-block';
  document.getElementById('blockTitle').focus();
}

document.getElementById('blockForm').addEventListener('submit', async e => {
  e.preventDefault();
  const title = document.getElementById('blockTitle').value.trim();
  const startTime = document.getElementById('blockStart').value || '09:00';
  const endTime = document.getElementById('blockEnd').value || '10:00';
  const bandwidth = document.getElementById('blockBandwidth').value;
  const recurrence = document.getElementById('blockRecurrence').value;
  if (!title) return;

  const start = new Date(`${activeDate}T${startTime}:00Z`);
  let end = new Date(`${activeDate}T${endTime}:00Z`);
  if (end <= start) {
    end = new Date(start.getTime() + 60 * 60000);
  }

  if (editingBlockId) {
    await updateBlock(editingBlockId, title, start.toISOString(), end.toISOString(), bandwidth, recurrence);
  } else {
    await createBlock(title, start.toISOString(), end.toISOString(), bandwidth, null, recurrence);
  }

  resetBlockForm();
  await refresh();
});

document.getElementById('taskForm').addEventListener('submit', async e => {
  e.preventDefault();
  const rawText = document.getElementById('taskInput').value.trim();
  if (!rawText) return;
  await fetch('/citadel/ingest', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ rawText, targetModuleId: 'planner' })
  });
  document.getElementById('taskInput').value = '';
  await refresh();
});

document.getElementById('habitForm').addEventListener('submit', async e => {
  e.preventDefault();
  const title = document.getElementById('habitTitle').value.trim();
  const skillName = document.getElementById('habitSkill').value.trim().replace(/^\+/, '') || null;
  if (!title) return;
  await fetch('/api/planner/habits', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ title, skillName })
  });
  document.getElementById('habitTitle').value = '';
  document.getElementById('habitSkill').value = '';
  await refresh();
});

document.getElementById('projectForm').addEventListener('submit', async e => {
  e.preventDefault();
  const name = document.getElementById('projectName').value.trim();
  const deadline = document.getElementById('projectDeadline').value;
  if (!name) return;
  await fetch('/api/planner/projects', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({
      name,
      rotationOrder: 1,
      hardDeadlineUtc: deadline ? `${deadline}T23:59:00Z` : null
    })
  });
  document.getElementById('projectName').value = '';
  document.getElementById('projectDeadline').value = '';
  await refresh();
});

async function createBlock(title, startUtc, endUtc, bandwidth, linkedTaskId, recurrence = 'None') {
  await fetch('/api/planner/blocks', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ title, startUtc, endUtc, bandwidth, linkedTaskId, recurrence })
  });
}

async function updateBlock(id, title, startUtc, endUtc, bandwidth, recurrence = 'None') {
  await fetch(`/api/planner/blocks/${encodeURIComponent(id)}`, {
    method: 'PUT',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ title, startUtc, endUtc, bandwidth, recurrence })
  });
}

async function deleteBlock(id) {
  await fetch(`/api/planner/blocks/${encodeURIComponent(id)}`, { method: 'DELETE' });
  await refresh();
}

async function toggleTask(id) {
  const backdate = document.getElementById('backdateInput').value;
  const query = backdate ? `?completedAtUtc=${encodeURIComponent(`${backdate}T12:00:00Z`)}` : '';
  await fetch(`/citadel/tasks/${encodeURIComponent(id)}/toggle${query}`, { method: 'POST' });
  await refresh();
}

async function checkInHabit(id) {
  await fetch(`/citadel/habits/${encodeURIComponent(id)}/checkin`, { method: 'POST' });
  await refresh();
}

async function rotateProject(id) {
  await fetch(`/citadel/projects/${encodeURIComponent(id)}/focus`, { method: 'POST' });
  await refresh();
}

function escapeHtml(text) {
  const div = document.createElement('div');
  div.textContent = text ?? '';
  return div.innerHTML;
}

function renderTimeline(blocks) {
  const grid = document.getElementById('timelineGrid');
  grid.innerHTML = '';

  const startHour = 6;
  const endHour = 22;
  const hourHeight = 48;

  for (let hour = startHour; hour <= endHour; hour++) {
    const row = document.createElement('div');
    row.className = 'hour-row';

    const label = document.createElement('div');
    label.className = 'hour-label';
    label.textContent = `${String(hour).padStart(2, '0')}:00`;

    const slot = document.createElement('div');
    slot.className = 'hour-slot';
    slot.dataset.hour = String(hour);

    slot.addEventListener('click', () => {
      const nextHour = Math.min(23, hour + 1);
      document.getElementById('blockStart').value = `${String(hour).padStart(2, '0')}:00`;
      document.getElementById('blockEnd').value = `${String(nextHour).padStart(2, '0')}:00`;
      document.getElementById('blockTitle').focus();
    });

    slot.addEventListener('dragover', e => {
      e.preventDefault();
      slot.classList.add('drag-over');
    });
    slot.addEventListener('dragleave', () => slot.classList.remove('drag-over'));
    slot.addEventListener('drop', async e => {
      e.preventDefault();
      slot.classList.remove('drag-over');
      const raw = e.dataTransfer.getData('application/json');
      if (!raw) return;
      const task = JSON.parse(raw);
      const start = new Date(`${activeDate}T${String(hour).padStart(2, '0')}:00:00Z`);
      const end = new Date(start.getTime() + 60 * 60000);
      await createBlock(task.title, start.toISOString(), end.toISOString(), 'Focused', task.id);
      await refresh();
    });

    row.appendChild(label);
    row.appendChild(slot);
    grid.appendChild(row);
  }

  const overlay = document.createElement('div');
  overlay.className = 'blocks-overlay';

  blocks.forEach(b => {
    const startDt = new Date(b.startUtc);
    const endDt = new Date(b.endUtc);
    const rawStart = startDt.getUTCHours() + startDt.getUTCMinutes() / 60;
    const rawEnd = endDt.getUTCHours() + endDt.getUTCMinutes() / 60;

    const clampedStart = Math.max(startHour, Math.min(endHour + 1, rawStart));
    const clampedEnd = Math.max(clampedStart + 0.5, Math.min(endHour + 1, rawEnd));

    const top = (clampedStart - startHour) * hourHeight + 2;
    const height = Math.max(26, (clampedEnd - clampedStart) * hourHeight - 4);

    const card = document.createElement('div');
    const mode = (b.bandwidth || 'Focused').toLowerCase();
    card.className = `block-card ${mode}`;
    card.style.top = `${top}px`;
    card.style.height = `${height}px`;

    const startStr = startDt.toISOString().slice(11, 16);
    const endStr = endDt.toISOString().slice(11, 16);
    const recLabel = b.recurrence && b.recurrence !== 'None' ? ` · ${escapeHtml(b.recurrence)}` : '';
    card.innerHTML = `
      <div>
        <strong>${escapeHtml(b.title)}</strong>
        <div class="block-meta">${startStr}–${endStr} · ${escapeHtml(b.bandwidth)}${recLabel}</div>
      </div>
      <button class="btn-ghost" title="Remove block">&times;</button>
    `;
    card.addEventListener('click', () => startEditBlock(b));
    card.querySelector('button').addEventListener('click', e => {
      e.stopPropagation();
      deleteBlock(b.id);
    });
    overlay.appendChild(card);
  });

  grid.appendChild(overlay);
}

function renderTasks(containerId, tasks) {
  const ul = document.getElementById(containerId);
  ul.innerHTML = '';
  tasks.forEach(t => {
    const li = document.createElement('li');
    li.className = 'task-item';
    li.draggable = true;
    li.addEventListener('dragstart', e => {
      e.dataTransfer.setData('application/json', JSON.stringify(t));
    });

    const skillBadge = t.skillName ? ` · +${escapeHtml(t.skillName)}` : '';
    li.innerHTML = `
      <div>
        <div class="task-title">${escapeHtml(t.title)}</div>
        <div class="task-sub">${escapeHtml(t.priority)}${skillBadge}</div>
      </div>
      <button class="btn-ghost">Done</button>
    `;
    li.querySelector('button').addEventListener('click', () => toggleTask(t.id));
    ul.appendChild(li);
  });
}

async function refresh() {
  document.getElementById('activeDateLabel').textContent = activeDate;
  const resp = await fetch(`/api/planner/dashboard?date=${encodeURIComponent(activeDate)}`);
  const data = await resp.json();

  document.getElementById('metricsStrip').innerHTML = (data.metrics || []).map(m => `
    <div class="metric-card">
      <div class="metric-label">${escapeHtml(m.label)}</div>
      <div class="metric-val">${escapeHtml(m.value)}<span class="metric-unit">${escapeHtml(m.unit || '')}</span></div>
    </div>
  `).join('');

  renderTimeline(data.blocks || []);

  const fruit = data.lowHangingFruit || [];
  const focused = (data.radarTasks || []).filter(t => t.impact !== 'LowImpact');
  document.getElementById('fruitCount').textContent = String(fruit.length);
  document.getElementById('focusedCount').textContent = String(focused.length);
  renderTasks('fruitList', fruit);
  renderTasks('focusedList', focused);

  const rpg = data.rpg || { totalLevel: 1, totalXp: 0, bestStreakDays: 0, skills: [], recentQuests: [] };
  document.getElementById('rpgCharacterBanner').innerHTML = `
    <div style="display:flex;align-items:center;gap:14px;">
      <span class="rpg-level-orb">Total Lv ${rpg.totalLevel}</span>
      <div>
        <div class="task-title">Citadel Adventurer</div>
        <div class="task-sub">${rpg.skills.length} active skills · Streak Bonus: +${Math.min(50, rpg.bestStreakDays * 5)} XP</div>
      </div>
    </div>
    <div class="rpg-stats">
      <div><div class="metric-label">Total XP</div><strong>${rpg.totalXp} XP</strong></div>
      <div><div class="metric-label">Best Streak</div><strong>${rpg.bestStreakDays} days</strong></div>
    </div>
  `;

  const skills = rpg.skills || [];
  document.getElementById('skillsGrid').innerHTML = skills.length === 0
    ? '<p class="hint">Complete a task or habit with +Skill to earn your first XP!</p>'
    : skills.map(s => `
        <div class="skill-card">
          <div style="display:flex;justify-content:space-between;align-items:center;">
            <strong>${escapeHtml(s.name)}</strong>
            <span class="badge">Lv ${s.level}</span>
          </div>
          <div class="task-sub">${s.totalXp} / ${s.nextLevelXp} XP · ${s.xpToNextLevel} XP to Lv ${s.level + 1}</div>
          <div class="xp-bar"><div class="xp-fill" style="width:${s.progressPercent}%"></div></div>
        </div>`).join('');

  const quests = rpg.recentQuests || [];
  document.getElementById('questLogList').innerHTML = quests.length === 0
    ? '<li class="hint">No completed quests yet.</li>'
    : quests.map(q => `
        <li class="task-item" style="cursor:default;">
          <div>
            <div class="task-title">${escapeHtml(q.title)}</div>
            <div class="task-sub">${q.completedUtc.slice(0, 10)} · +${escapeHtml(q.skillName)}</div>
          </div>
          <span class="badge">+${q.xpAwarded} XP</span>
        </li>`).join('');

  const habitsUl = document.getElementById('habitsList');
  habitsUl.innerHTML = '';
  (data.habits || []).forEach(h => {
    const li = document.createElement('li');
    li.className = 'task-item';
    li.innerHTML = `
      <div>
        <div class="task-title">${escapeHtml(h.title)}</div>
        <div class="task-sub">${h.currentStreak}d streak · Best: ${h.bestStreak}d</div>
      </div>
      <button class="btn-ghost">Check In</button>
    `;
    li.querySelector('button').addEventListener('click', () => checkInHabit(h.id));
    habitsUl.appendChild(li);
  });

  const focus = data.projectFocus || {};
  const focusBanner = document.getElementById('projectFocusCard');
  if (focus.activeProject) {
    focusBanner.innerHTML = `
      <div>
        <div class="metric-label">Current Focus ${focus.isDeadlineOverride ? '· DEADLINE OVERRIDE' : ''}</div>
        <strong>${escapeHtml(focus.activeProject.name)}</strong>
      </div>
      <button class="btn-ghost" id="rotateFocusBtn">Rotate Focus</button>
    `;
    document.getElementById('rotateFocusBtn').addEventListener('click', () => rotateProject(focus.activeProject.id));
  } else {
    focusBanner.innerHTML = '<span class="hint">No projects in rotation yet.</span>';
  }

  document.getElementById('projectsList').innerHTML = (focus.rankedProjects || []).map(p => `
    <li class="task-item">
      <div>
        <div class="task-title">${escapeHtml(p.name)}</div>
        <div class="task-sub">${p.hardDeadlineUtc ? `Deadline: ${p.hardDeadlineUtc.slice(0, 10)}` : 'No hard deadline'}</div>
      </div>
    </li>
  `).join('');
}

refresh();
