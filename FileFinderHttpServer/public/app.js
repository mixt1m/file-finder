const state = {
  me: null,
  files: [],
  searchResults: [],
  searchHistory: [],
  fileHistory: [],
  currentFolder: '',
};

let toastTimer = null;

async function api(path, options = {}) {
  const res = await fetch(path, { credentials: 'include', ...options });
  if (!res.ok) {
    const text = await res.text();
    throw new Error(text || `Ошибка ${res.status}`);
  }
  return res;
}

async function refreshSession() {
  try {
    const res = await api('/me');
    state.me = await res.json();
  } catch {
    state.me = null;
  }
  return state.me;
}

function loginWithGoogle() {
  const returnUrl = encodeURIComponent(location.pathname + location.search);
  location.href = `/auth/google?returnUrl=${returnUrl}`;
}

async function logout() {
  try {
    await api('/auth/logout', { method: 'POST' });
  } catch (err) {
    console.warn(err);
  } finally {
    state.me = null;
    state.files = [];
    state.currentFolder = '';
    updateAuthControls();
    window.location.href = 'index.html';
  }
}

function ensureLoggedIn() {
  if (!state.me) {
    alert('Войдите через Google, чтобы продолжить.');
    return false;
  }
  return true;
}

async function upgradePlan() {
  if (!ensureLoggedIn()) return;
  try {
    await api('/subscription/upgrade', { method: 'POST' });
    await refreshSession();
    renderSubscriptionStatus('Тариф Plus подключён.');
    showToast('Тариф Plus подключён.', 'success');
  } catch (err) {
    renderSubscriptionStatus(err.message);
    showToast(err.message, 'error');
  }
}

async function cancelPlan() {
  if (!ensureLoggedIn()) return;
  try {
    await api('/subscription/cancel', { method: 'POST' });
    await refreshSession();
    renderSubscriptionStatus('План возвращён на Free.');
    showToast('Подписка отменена.', 'success');
  } catch (err) {
    renderSubscriptionStatus(err.message);
    showToast(err.message, 'error');
  }
}

async function uploadFile() {
  if (!ensureLoggedIn()) return;
  const input = document.getElementById('upload_file');
  if (!input || !input.files.length) {
    alert('Выберите файл перед загрузкой.');
    return;
  }

  const file = input.files[0];
  const nameField = document.getElementById('upload_name');
  const folderField = document.getElementById('upload_folder');
  const providedName = nameField ? nameField.value.trim() : '';
  const folder = folderField ? folderField.value.trim() : '';
  const finalName = providedName || file.name || '';

  const url = new URL('/files', location.origin);
  if (finalName) url.searchParams.set('name', finalName);
  if (folder) url.searchParams.set('folder', folder);

  const uploadBtn = document.getElementById('upload_submit_btn');
  const uploadCard = document.getElementById('upload_card');
  setButtonLoading(uploadBtn, true, 'Загрузка...');
  setCardLoading(uploadCard, true);

  try {
    const res = await fetch(url, {
      method: 'POST',
      headers: { 'Content-Type': file.type || 'application/octet-stream' },
      body: file,
      credentials: 'include',
    });
    const text = await res.text();
    if (!res.ok) {
      let msg = 'Не удалось загрузить файл.';
      const trimmed = text.trim();
      if (trimmed) msg = trimmed;
      renderMessage('upload_out', '');
      showToast(msg, 'error');
      return;
    }

    renderMessage('upload_out', '');
    let message = 'Файл загружен.';
    try {
      const payload = JSON.parse(text);
      if (payload.originalName) message = `Файл <${payload.originalName}> загружен.`;
    } catch {
      /* ignore */
    }
    showToast(message, 'success');
    input.value = '';
    const label = document.getElementById('upload_file_name');
    if (label) label.textContent = 'Файл не выбран';
    if (nameField) nameField.value = '';
    if (folderField) folderField.value = '';
    await loadFiles();
    await loadFileHistory();
  } catch (err) {
    renderMessage('upload_out', err.message);
    showToast(err.message, 'error');
  } finally {
    setButtonLoading(uploadBtn, false);
    setCardLoading(uploadCard, false);
  }
}

async function loadFiles(fromButton = false) {
  if (!ensureLoggedIn()) return;
  const refreshBtn = document.getElementById('refresh_btn');
  if (fromButton) setButtonLoading(refreshBtn, true, 'Обновляем...');
  try {
    const res = await api('/files');
    state.files = await res.json();
    renderSummary();
    renderFiles();
  } catch (err) {
    alert(`Не удалось получить список файлов: ${err.message}`);
  } finally {
    if (fromButton) setButtonLoading(refreshBtn, false);
  }
}

async function loadSearchHistory() {
  if (!state.me) return;
  try {
    const res = await api('/history/search');
    state.searchHistory = await res.json();
    renderSearchHistory();
  } catch (err) {
    console.warn('Не удалось загрузить историю поиска', err);
  }
}

async function loadFileHistory() {
  if (!state.me) return;
  try {
    const res = await api('/history/files');
    state.fileHistory = await res.json();
    renderFileHistory();
  } catch (err) {
    console.warn('Не удалось загрузить историю файлов', err);
  }
}

async function removeFile(id) {
  if (!ensureLoggedIn()) return;
  const target = state.files.find(file => file.id === id);
  const displayName = target?.originalName ?? `#${id}`;
  const confirmed = await showConfirm(`Удалить файл <${displayName}>?`);
  if (!confirmed) return;
  try {
    await api(`/files/${id}`, { method: 'DELETE' });
    await loadFiles();
    await loadFileHistory();
    showToast(`Файл <${displayName}> удалён.`, 'success');
  } catch (err) {
    showToast(err.message, 'error');
  }
}

async function sendFileToEmail(id) {
  if (!ensureLoggedIn()) return;
  if (!state.me?.email) {
    showToast('Укажите email в профиле, чтобы отправлять файлы на почту.', 'error');
    window.location.href = 'profile.html';
    return;
  }
  const button = document.querySelector(`[data-send-email="${id}"]`);
  setButtonLoading(button, true, 'Отправляем...');
  try {
    await api(`/files/${id}/send-email`, { method: 'POST' });
    showToast('Файл отправлен на email.', 'success');
    await loadFileHistory();
  } catch (err) {
    showToast(err.message, 'error');
  } finally {
    setButtonLoading(button, false);
  }
}

async function searchFiles() {
  if (!ensureLoggedIn()) return;
  const input = document.getElementById('search_q');
  const query = input ? input.value.trim() : '';
  if (query.length < 2) {
    renderSearchMessage('Введите минимум два символа.');
    return;
  }

  const searchCard = document.getElementById('search_card');
  setCardLoading(searchCard, true);
  try {
    const res = await api(`/files/search?q=${encodeURIComponent(query)}`);
    const payload = await res.json();
    state.searchResults = payload.results || [];
    renderSearch();
    await loadSearchHistory();
  } catch (err) {
    renderSearchMessage(err.message);
  } finally {
    setCardLoading(searchCard, false);
  }
}

function renderSummary() {
  if (!state.me) return;
  const nameEl = document.getElementById('user_name');
  const planEl = document.getElementById('user_plan');
  const totalEl = document.getElementById('files_total');

  if (nameEl) nameEl.textContent = state.me.fullName;
  if (planEl) planEl.textContent = `План: ${state.me.plan === 'plus' ? 'Plus (безлимит)' : 'Free (до 20 файлов)'}`;
  if (totalEl) totalEl.textContent = state.files.length.toString();
}

function renderFiles() {
  const grid = document.getElementById('files_grid');
  const hint = document.getElementById('files_hint');
  const path = document.getElementById('files_path');
  const backBtn = document.getElementById('files_back_btn');
  if (!grid) return;

  const { folders, files } = getEntriesForCurrentFolder();
  const limitedFiles = files.slice(0, 6);

  grid.innerHTML = '';
  folders.forEach(folder => grid.appendChild(createFolderCard(folder)));
  limitedFiles.forEach(file => grid.appendChild(createFileCard(file)));

  if (hint) {
    hint.textContent = folders.length === 0 && limitedFiles.length === 0 ? 'В этой папке пока нет файлов.' : '';
  }
  if (path) path.textContent = state.currentFolder ? state.currentFolder : 'Корень';
  if (backBtn) backBtn.hidden = !state.currentFolder;
}

function renderSearch() {
  const container = document.getElementById('search_out');
  if (!container) return;

  if (!state.searchResults.length) {
    renderSearchMessage('Совпадений не найдено.');
    return;
  }

  container.classList.remove('muted');
  const lacksEmail = !state.me?.email;
  const hint = lacksEmail
    ? '<p class="muted">Чтобы отправлять файлы по почте, укажите email в профиле.</p>'
    : '';

  container.innerHTML =
    state.searchResults
      .map(hit => {
        const file = hit.file;
        const rawSnippet = hit.snippet || '';
        const trimmed = rawSnippet.length > 600 ? `${rawSnippet.slice(0, 600)}…` : rawSnippet;
        const snippet = trimmed ? escapeHtml(trimmed) : 'Фрагмент отсутствует.';
        const folder = file.folder ? escapeHtml(file.folder) : '-';
        const score = typeof hit.score === 'number' ? hit.score.toFixed(2) : '-';
        const disabledAttr = lacksEmail ? 'disabled title="Добавьте email в профиле"' : '';

        return `
        <article class="search-result">
          <div class="search-result__header">
            <strong>${escapeHtml(file.originalName)}</strong>
            <span class="search-result__meta">Папка: ${folder} · Рейтинг: ${score}</span>
          </div>
          <p>${snippet}</p>
          <div class="search-result__actions">
            <a class="btn ghost" href="/files/${file.id}/download" target="_blank">Скачать</a>
            <button type="button" class="btn ghost" data-send-email="${file.id}" onclick="sendFileToEmail(${file.id})" ${disabledAttr}>
              Отправить на email
            </button>
          </div>
        </article>`;
      })
      .join('') + hint;
}

function renderSearchMessage(text) {
  const container = document.getElementById('search_out');
  if (!container) return;
  container.classList.add('muted');
  container.innerHTML = `<p>${escapeHtml(text)}</p>`;
}

function renderMessage(id, message) {
  const el = document.getElementById(id);
  if (el) el.textContent = message ?? '';
}

function getEntriesForCurrentFolder() {
  const folders = new Set();
  const files = [];
  const current = state.currentFolder;
  const prefix = current ? `${current}/` : '';

  state.files.forEach(file => {
    const folderPath = sanitizeFolder(file.folder);

    if (current) {
      if (folderPath === current) {
        files.push(file);
        return;
      }
      if (!folderPath.startsWith(prefix)) return;
      const rest = folderPath.slice(prefix.length);
      if (!rest) {
        files.push(file);
        return;
      }
      const next = rest.split('/')[0];
      if (next) folders.add(next);
    } else {
      if (!folderPath) {
        files.push(file);
        return;
      }
      const top = folderPath.split('/')[0];
      if (top) folders.add(top);
    }
  });

  const folderList = Array.from(folders).sort((a, b) => a.localeCompare(b, 'ru'));
  const fileList = files.sort((a, b) => new Date(b.uploadedAtUtc) - new Date(a.uploadedAtUtc));
  return { folders: folderList, files: fileList };
}

function enterFolder(name) {
  state.currentFolder = state.currentFolder ? `${state.currentFolder}/${name}` : name;
  renderFiles();
}

function navigateUp() {
  if (!state.currentFolder) return;
  const idx = state.currentFolder.lastIndexOf('/');
  state.currentFolder = idx === -1 ? '' : state.currentFolder.slice(0, idx);
  renderFiles();
}

function sanitizeFolder(folder) {
  return (folder || '').replace(/\/+/g, '/').replace(/^\/|\/$/g, '');
}

function createFolderCard(name) {
  const card = document.createElement('button');
  card.type = 'button';
  card.className = 'file-card file-card--folder';
  card.innerHTML = `
    <span class="file-card__icon">📁</span>
    <span class="file-card__name">${escapeHtml(name)}</span>`;
  card.addEventListener('click', () => enterFolder(name));
  return card;
}

function createFileCard(file) {
  const card = document.createElement('div');
  card.className = 'file-card';
  card.innerHTML = `
    <span class="file-card__icon">📄</span>
    <span class="file-card__name">${escapeHtml(file.originalName)}</span>
    <span class="file-card__meta">${formatBytes(file.sizeBytes)}</span>
    <span class="file-card__meta">${formatDate(file.uploadedAtUtc)}</span>
    <div class="file-card__actions">
      <a href="/files/${file.id}/download" target="_blank">Скачать</a>
      <button type="button" class="link" data-id="${file.id}">Удалить</button>
    </div>`;
  const deleteBtn = card.querySelector('button');
  deleteBtn?.addEventListener('click', () => removeFile(file.id));
  return card;
}

function renderSearchHistory() {
  const body = document.getElementById('search_history_body');
  if (!body) return;
  if (!state.searchHistory.length) {
    body.innerHTML = `<tr><td colspan="3" class="muted">Записей истории нет.</td></tr>`;
    return;
  }

  body.innerHTML = state.searchHistory
    .map(entry => `
      <tr>
        <td>${escapeHtml(entry.queryShort || shortenText(entry.query, 30) || '-')}</td>
        <td>${entry.resultCount}</td>
        <td>${formatDate(entry.executedAtUtc)}</td>
      </tr>
    `)
    .join('');
}

function renderFileHistory() {
  const body = document.getElementById('file_history_body');
  if (!body) return;
  if (!state.fileHistory.length) {
    body.innerHTML = `<tr><td colspan="4" class="muted">Событий пока нет.</td></tr>`;
    return;
  }

  const mapAction = action => {
    if (!action) return '-';
    if (action === 'upload') return 'Загрузка';
    if (action === 'delete') return 'Удаление';
    if (action === 'send-email') return 'Отправка на email';
    return action;
  };

  body.innerHTML = state.fileHistory
    .map(entry => `
      <tr>
        <td>${mapAction(entry.action)}</td>
        <td>${escapeHtml(entry.fileName)}</td>
        <td>${escapeHtml(entry.folder || '-')}</td>
        <td>${formatDate(entry.occurredAtUtc)}</td>
      </tr>
    `)
    .join('');
}

function renderSubscriptionStatus(extraMessage) {
  const block = document.getElementById('subscription_status');
  const subscribeBtn = document.getElementById('subscribeBtn');
  const cancelBtn = document.getElementById('unsubscribeBtn');
  if (!block) return;

  if (!state.me) {
    block.textContent = extraMessage || 'Войдите через Google, чтобы управлять подпиской.';
    if (subscribeBtn) subscribeBtn.disabled = true;
    if (cancelBtn) cancelBtn.disabled = true;
    return;
  }

  block.textContent = extraMessage || `Текущий план: ${state.me.plan === 'plus' ? 'Plus' : 'Free'}.`;
  if (subscribeBtn) subscribeBtn.disabled = state.me.plan === 'plus';
  if (cancelBtn) cancelBtn.disabled = state.me.plan === 'free';
}

function formatBytes(bytes) {
  if (!bytes) return '0 Б';
  const units = ['Б', 'КБ', 'МБ', 'ГБ'];
  const exponent = Math.min(Math.floor(Math.log(bytes) / Math.log(1024)), units.length - 1);
  const value = bytes / Math.pow(1024, exponent);
  return `${value.toFixed(value >= 10 ? 0 : 1)} ${units[exponent]}`;
}

function formatDate(value) {
  if (!value) return '-';
  const date = new Date(value);
  return date.toLocaleString();
}

function shortenText(text, max = 30) {
  if (!text) return '';
  const trimmed = text.trim();
  return trimmed.length <= max ? trimmed : `${trimmed.slice(0, max)}…`;
}

function escapeHtml(text) {
  return String(text ?? '')
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;');
}

function attachLoginButtons() {
  document.querySelectorAll('[data-action="login"]').forEach(btn => {
    if (!btn) return;
    btn.addEventListener('click', loginWithGoogle);
  });
}

function attachAuthLinks() {
  document.querySelectorAll('[data-requires-auth]').forEach(link => {
    link.addEventListener('click', event => {
      if (!state.me) {
        event.preventDefault();
        loginWithGoogle();
      }
    });
  });
}

function updateAuthControls() {
  document.querySelectorAll('[data-auth-control]').forEach(btn => {
    if (!btn) return;
    if (state.me) {
      btn.textContent = 'Выйти';
      btn.onclick = logout;
    } else {
      btn.textContent = 'Войти';
      btn.onclick = loginWithGoogle;
    }
  });
}

function setButtonLoading(button, isLoading, loadingText) {
  if (!button) return;
  if (isLoading) {
    if (!button.dataset.originalText) button.dataset.originalText = button.textContent;
    if (loadingText) button.textContent = loadingText;
    button.classList.add('loading');
    button.disabled = true;
  } else {
    if (button.dataset.originalText) {
      button.textContent = button.dataset.originalText;
      delete button.dataset.originalText;
    }
    button.classList.remove('loading');
    button.disabled = false;
  }
}

function setCardLoading(card, isLoading) {
  if (!card) return;
  card.classList.toggle('loading', Boolean(isLoading));
}

function showToast(message, type = 'success') {
  const toast = document.getElementById('toast');
  if (!toast) return;
  toast.textContent = message;
  toast.className = `toast ${type}`;
  toast.classList.add('show');
  if (toastTimer) clearTimeout(toastTimer);
  toastTimer = setTimeout(() => toast.classList.remove('show'), 3000);
}

function showConfirm(message) {
  return new Promise(resolve => {
    const modal = document.getElementById('confirm_modal');
    const text = document.getElementById('confirm_message');
    const okBtn = document.getElementById('confirm_ok_btn');
    const cancelBtn = document.getElementById('confirm_cancel_btn');

    if (!modal || !text || !okBtn || !cancelBtn) return resolve(false);

    text.textContent = message;
    modal.classList.add('show');

    const cleanup = result => {
      modal.classList.remove('show');
      okBtn.removeEventListener('click', onOk);
      cancelBtn.removeEventListener('click', onCancel);
      resolve(result);
    };

    const onOk = () => cleanup(true);
    const onCancel = () => cleanup(false);

    okBtn.addEventListener('click', onOk);
    cancelBtn.addEventListener('click', onCancel);
  });
}

function setupFilePicker() {
  const input = document.getElementById('upload_file');
  const button = document.getElementById('upload_file_button');
  const label = document.getElementById('upload_file_name');
  if (!input || !button) return;
  button.addEventListener('click', () => input.click());
  input.addEventListener('change', () => {
    const file = input.files && input.files[0];
    if (label) label.textContent = file ? file.name : 'Файл не выбран';
  });
}

async function initLanding() {
  attachLoginButtons();
  attachAuthLinks();
  await refreshSession();
  updateAuthControls();
}

async function initSubscription() {
  attachLoginButtons();
  attachAuthLinks();
  await refreshSession();
  updateAuthControls();
  renderSubscriptionStatus();
}

async function initDashboard() {
  attachLoginButtons();
  attachAuthLinks();
  await refreshSession();
  updateAuthControls();
  if (!state.me) {
    window.location.href = 'index.html';
    return;
  }
  setupFilePicker();
  renderSummary();
  await loadFiles();
}

async function initSearchHistory() {
  attachLoginButtons();
  attachAuthLinks();
  await refreshSession();
  updateAuthControls();
  if (!state.me) {
    window.location.href = 'index.html';
    return;
  }
  await loadSearchHistory();
}

async function initFileHistoryPage() {
  attachLoginButtons();
  attachAuthLinks();
  await refreshSession();
  updateAuthControls();
  if (!state.me) {
    window.location.href = 'index.html';
    return;
  }
  await loadFileHistory();
}

function populateProfileForm() {
  const emailInput = document.getElementById('profile_email');
  if (emailInput) emailInput.value = state.me?.email || '';
  const status = document.getElementById('profile_google_status');
  if (status) status.textContent = state.me?.hasGoogle ? 'Google привязан' : 'Google не привязан';
}

async function saveProfile(event) {
  event?.preventDefault();
  if (!ensureLoggedIn()) return;
  const emailInput = document.getElementById('profile_email');
  if (!emailInput) return;
  const email = emailInput.value.trim();
  const emailRegex = /^[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}$/;
  if (!emailRegex.test(email)) {
    showToast('Введите корректный email: name@example.com', 'error');
    emailInput.focus();
    return;
  }
  const submitBtn = document.getElementById('profile_submit');
  setButtonLoading(submitBtn, true, 'Сохраняем...');
  try {
    await api('/profile', {
      method: 'PUT',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ email })
    });
    await refreshSession();
    populateProfileForm();
    showToast('Email обновлен.', 'success');
  } catch (err) {
    showToast(err.message, 'error');
  } finally {
    setButtonLoading(submitBtn, false);
  }
}

async function initProfile() {
  attachLoginButtons();
  attachAuthLinks();
  await refreshSession();
  updateAuthControls();
  if (!state.me) {
    window.location.href = 'index.html';
    return;
  }
  renderSummary();
  populateProfileForm();
}

window.loginWithGoogle = loginWithGoogle;
window.logout = logout;
window.upgradePlan = upgradePlan;
window.cancelPlan = cancelPlan;
window.uploadFile = uploadFile;
window.loadFiles = loadFiles;
window.removeFile = removeFile;
window.searchFiles = searchFiles;
window.initLanding = initLanding;
window.initSubscription = initSubscription;
window.initDashboard = initDashboard;
window.initSearchHistory = initSearchHistory;
window.initFileHistoryPage = initFileHistoryPage;
window.navigateUp = navigateUp;
window.sendFileToEmail = sendFileToEmail;
window.initProfile = initProfile;
window.saveProfile = saveProfile;
