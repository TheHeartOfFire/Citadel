let selectedMood = 'Calm';
let editingId = null;
let allPrompts = [];
let promptIndex = 0;
let activePromptUsed = null;
let cachedEntries = [];

function escapeHtml(text) {
  const div = document.createElement('div');
  div.textContent = text ?? '';
  return div.innerHTML;
}

function renderMoodButtons(moods) {
  const container = document.getElementById('moodSelector');
  container.innerHTML = '';
  moods.forEach(m => {
    const btn = document.createElement('button');
    btn.type = 'button';
    btn.className = `mood-pill ${m === selectedMood ? 'active' : ''}`;
    btn.textContent = m;
    btn.addEventListener('click', () => {
      selectedMood = m;
      renderMoodButtons(moods);
    });
    container.appendChild(btn);
  });

  const filter = document.getElementById('moodFilter');
  const prev = filter.value;
  if (filter.options.length <= 1) {
    moods.forEach(m => {
      const opt = document.createElement('option');
      opt.value = m;
      opt.textContent = m;
      filter.appendChild(opt);
    });
    filter.value = prev;
  }
}

document.getElementById('cyclePromptBtn').addEventListener('click', () => {
  if (allPrompts.length === 0) return;
  promptIndex = (promptIndex + 1) % allPrompts.length;
  document.getElementById('promptText').textContent = allPrompts[promptIndex];
});

document.getElementById('usePromptBtn').addEventListener('click', () => {
  const prompt = document.getElementById('promptText').textContent;
  activePromptUsed = prompt;
  const titleEl = document.getElementById('entryTitle');
  if (!titleEl.value.trim()) {
    titleEl.value = prompt;
  }
  document.getElementById('entryContent').focus();
});

document.getElementById('cancelEditBtn').addEventListener('click', resetComposer);
document.getElementById('searchInput').addEventListener('input', refresh);
document.getElementById('moodFilter').addEventListener('change', refresh);

function resetComposer() {
  editingId = null;
  activePromptUsed = null;
  document.getElementById('composerHeading').textContent = 'New Entry';
  document.getElementById('saveEntryBtn').textContent = 'Save Entry';
  document.getElementById('cancelEditBtn').style.display = 'none';
  document.getElementById('entryTitle').value = '';
  document.getElementById('entryTags').value = '';
  document.getElementById('entryContent').value = '';
  selectedMood = 'Calm';
}

document.getElementById('entryForm').addEventListener('submit', async e => {
  e.preventDefault();
  const title = document.getElementById('entryTitle').value.trim() || null;
  const content = document.getElementById('entryContent').value.trim();
  const rawTags = document.getElementById('entryTags').value;
  const tags = rawTags.split(',').map(t => t.trim()).filter(Boolean);
  if (!content) return;

  const url = editingId ? `/api/journal/entries/${encodeURIComponent(editingId)}` : '/api/journal/entries';
  const method = editingId ? 'PUT' : 'POST';

  await fetch(url, {
    method,
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ title, content, mood: selectedMood, tags, promptUsed: activePromptUsed })
  });

  resetComposer();
  await refresh();
});

async function refresh() {
  const mood = document.getElementById('moodFilter').value;
  const search = document.getElementById('searchInput').value.trim();
  const params = new URLSearchParams();
  if (mood) params.set('mood', mood);
  if (search) params.set('search', search);

  const resp = await fetch(`/api/journal/dashboard?${params.toString()}`);
  const data = await resp.json();

  if (allPrompts.length === 0) {
    allPrompts = data.allPrompts || [];
    const idx = allPrompts.indexOf(data.todayPrompt);
    promptIndex = idx >= 0 ? idx : 0;
    document.getElementById('promptText').textContent = data.todayPrompt || '';
  }

  renderMoodButtons(data.moods || ['Calm', 'Focused', 'Energized', 'Grateful', 'Tired', 'Stressed']);

  document.getElementById('metricsStrip').innerHTML = (data.metrics || []).map(m => `
    <div class="metric-card">
      <div class="metric-label">${escapeHtml(m.label)}</div>
      <div class="metric-val">${escapeHtml(m.value)}${m.unit ? ` <span style="font-size:0.8rem;color:#8B9BB4;">${escapeHtml(m.unit)}</span>` : ''}</div>
    </div>`).join('');

  cachedEntries = data.entries || [];
  const list = document.getElementById('entriesList');
  list.innerHTML = '';

  if (cachedEntries.length === 0) {
    list.innerHTML = '<p class="subtitle">No journal entries yet. Write your first reflection on the left.</p>';
    return;
  }

  cachedEntries.forEach(entry => {
    const item = document.createElement('div');
    item.className = 'entry-item';
    const dateStr = new Date(entry.createdUtc).toLocaleString();
    const tagsHtml = (entry.tags || []).map(t => `<span class="tag">#${escapeHtml(t)}</span>`).join('');
    item.innerHTML = `
      <div class="entry-head">
        <div>
          <strong>${escapeHtml(entry.title)}</strong>
          <div class="entry-meta">${escapeHtml(dateStr)} · ${entry.wordCount} words</div>
        </div>
        <div class="inline-actions">
          <span class="badge">${escapeHtml(entry.mood)}</span>
          <button type="button" class="btn-ghost edit-btn" style="padding:4px 10px;font-size:0.8rem;">Edit</button>
          <button type="button" class="btn-ghost del-btn" style="padding:4px 10px;font-size:0.8rem;border-color:#F87171;color:#F87171;">Delete</button>
        </div>
      </div>
      <div class="entry-body">${escapeHtml(entry.content)}</div>
      ${tagsHtml ? `<div class="tags-row">${tagsHtml}</div>` : ''}
    `;

    item.querySelector('.edit-btn').addEventListener('click', () => {
      editingId = entry.id;
      selectedMood = entry.mood;
      activePromptUsed = entry.promptUsed || null;
      document.getElementById('composerHeading').textContent = 'Edit Entry';
      document.getElementById('saveEntryBtn').textContent = 'Update Entry';
      document.getElementById('cancelEditBtn').style.display = 'inline-block';
      document.getElementById('entryTitle').value = entry.title;
      document.getElementById('entryTags').value = (entry.tags || []).join(', ');
      document.getElementById('entryContent').value = entry.content;
      renderMoodButtons(data.moods || []);
      window.scrollTo({ top: 0, behavior: 'smooth' });
    });

    item.querySelector('.del-btn').addEventListener('click', async () => {
      await fetch(`/api/journal/entries/${encodeURIComponent(entry.id)}`, { method: 'DELETE' });
      if (editingId === entry.id) resetComposer();
      await refresh();
    });

    list.appendChild(item);
  });
}

refresh();
