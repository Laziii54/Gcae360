import { createViewer, SYSTEM_COLORS } from './scene.js?v=23';

const $ = (id) => document.getElementById(id);
const CONF_LABEL = { c: 'დადასტურებული', l: 'სავარაუდო', p: 'შესაძლო' };
const CONF_CLASS = { c: 'ok', l: 'mid', p: 'low' };
const FUEL_LABEL = {
  petrol: 'ბენზინი', diesel: 'დიზელი', hybrid: 'ჰიბრიდი',
  phev: 'Plug-in ჰიბრიდი', ev: 'ელექტრო', cng: 'CNG', lpg: 'LPG'
};

// Static files are cached for a week; the data files change with a deploy, so
// they carry this version too.
const DATA_VERSION = '16';

const params = new URLSearchParams(location.search);
const state = {
  code: (params.get('code') || '').trim().toUpperCase(),
  fuel: params.get('fuel') || 'petrol',
  body: params.get('body') || 'sedan',
  layout: params.get('layout') || 'transverse',
  partsDoc: null,
  map: null,
  viewer: null,
  selection: []
};

boot().catch((error) => {
  console.error(error);
  $('status').textContent = 'ვერ ჩაიტვირთა: ' + error.message;
});

async function boot() {
  state.viewer = createViewer($('scene'));
  state.style = params.get('style') === 'schematic' ? 'schematic' : 'real';
  state.viewer.setStyle(state.style);
  bindChrome();

  const [partsRes, mapRes, checksRes] = await Promise.all([
    fetch(`data/parts.json?v=${DATA_VERSION}`),
    fetch(`data/dtc-map.json?v=${DATA_VERSION}`),
    fetch(`data/checks.json?v=${DATA_VERSION}`)
  ]);
  if (!partsRes.ok || !mapRes.ok) throw new Error('მონაცემები ვერ ჩაიტვირთა');

  state.partsDoc = await partsRes.json();
  state.map = await mapRes.json();
  state.checks = checksRes.ok ? (await checksRes.json()).checks : {};

  state.viewer.setData(state.partsDoc);
  applyVehicle();

  renderSystemLegend();
  renderPerfOverlay();
  layoutDebug();
  $('status').textContent = '';

  // A shared link can open straight in a mode: ?mode=exploded
  const initialMode = params.get('mode');
  if (initialMode && ['normal', 'xray', 'exploded'].includes(initialMode)) {
    state.viewer.setMode(initialMode);
    for (const btn of document.querySelectorAll('[data-mode]')) {
      btn.classList.toggle('active', btn.dataset.mode === initialMode);
    }
  }

  if (state.code) {
    $('code-input').value = state.code;
    showCode(state.code);
  } else {
    $('code-card').hidden = true;
  }
}

// ---------------------------------------------------------------- chrome
function bindChrome() {
  // One generic car: the fuel/body selectors are gone on purpose.
  if ($('fuel')) $('fuel').addEventListener('change', (e) => { state.fuel = e.target.value; state.userPickedFuel = true; applyVehicle(); });
  if ($('body')) $('body').addEventListener('change', (e) => { state.body = e.target.value; applyVehicle(); });
  if ($('layout')) $('layout').addEventListener('change', (e) => { state.layout = e.target.value; applyVehicle(); });

  $('code-go').addEventListener('click', () => {
    const code = $('code-input').value.trim().toUpperCase();
    if (code) showCode(code);
  });
  $('copy-link').addEventListener('click', async () => {
    try {
      await navigator.clipboard.writeText(location.href);
      $('status').textContent = 'ბმული დაკოპირდა';
      setTimeout(() => { $('status').textContent = ''; }, 1600);
    } catch {
      $('status').textContent = 'კოპირება ვერ მოხდა';
    }
  });

  $('code-input').addEventListener('keydown', (e) => {
    if (e.key === 'Enter') $('code-go').click();
  });

  for (const btn of document.querySelectorAll('[data-mode]')) {
    btn.addEventListener('click', () => {
      for (const other of document.querySelectorAll('[data-mode]')) other.classList.toggle('active', other === btn);
      state.viewer.setMode(btn.dataset.mode);
    });
  }
  const styleBtn = $('style-toggle');
  if (styleBtn) {
    const paint = () => {
      styleBtn.classList.toggle('active', state.style === 'schematic');
      styleBtn.textContent = state.style === 'schematic' ? 'სქემა' : 'რეალური';
    };
    styleBtn.addEventListener('click', () => {
      state.style = state.style === 'schematic' ? 'real' : 'schematic';
      state.viewer.setStyle(state.style);
      paint();
    });
    paint();
  }

  for (const btn of document.querySelectorAll('[data-cam]')) {
    btn.addEventListener('click', () => state.viewer.preset(btn.dataset.cam));
  }

  if ($('fuel')) $('fuel').value = state.fuel;
  if ($('body')) $('body').value = state.body;
  if ($('layout')) $('layout').value = state.layout;
}

function applyVehicle() {
  syncUrl();
  state.viewer.setVehicle(state.fuel, state.body);
  state.viewer.rebuildParts();
  const credit = $('credit');
  if (credit) {
    const sedan = state.body === 'sedan';
    credit.textContent = sedan ? '3D: TopoSphere · CC BY 4.0' : '3D: Quaternius · CC0';
    credit.title = sedan
      ? 'A Red Mid-sized Four-door Sedan — TopoSphere (sloyd.ai), CC BY 4.0'
      : 'Quaternius car models, CC0';
  }

  const note = $('vehicle-note');
  if (note) {
    note.textContent = state.fuel === 'ev'
      ? 'EV: გამოსაბოლქვი, საწავის ავზი და აალება არ არსებობს.'
      : '';
  }
  if (state.selection.length) paintSelection();
}

// ---------------------------------------------------------------- code
async function showCode(code) {
  state.code = code;
  syncUrl();
  $('status').textContent = 'ვეძებ ' + code + '…';
  const entry = state.map[code];
  const card = $('code-card');
  card.hidden = false;
  $('code-title').textContent = code;
  $('code-desc').textContent = '';

  // The catalog text (Georgian) comes from the same public endpoint the old
  // page uses; the 3D mapping is local, so the scene never waits for it.
  fetch(`/api/public/dtc/${encodeURIComponent(code)}`)
    .then((r) => (r.ok ? r.json() : null))
    .then((d) => {
      if (!d) return;
      $('code-title').textContent = `${code} — ${d.titleKa || d.title || ''}`;
      $('code-desc').textContent = d.descriptionKa || d.description || '';
      const causes = d.causesKa || d.causes || [];
      $('code-causes').innerHTML = causes.slice(0, 4).map((c) => `<li>${escapeHtml(c)}</li>`).join('');
    })
    .catch(() => {
      $('code-desc').textContent = 'აღწერა ვერ ჩაიტვირთა — 3D მიკვლევა მაინც მუშაობს.';
    });

  if (!entry) {
    $('status').textContent = 'კოდი ამ კატალოგში ვერ მოიძებნა — ნაწილების რუკა არ არსებობს.';
    state.selection = [];
    $('parts-list').innerHTML = '<li class="muted">ამ კოდისთვის 3D მიბმა არ არის.</li>';
    state.viewer.highlight([]);
    return;
  }

  const parts = (entry.p || [])
    .map((token) => {
      const [id, conf] = token.split(':');
      const part = state.partsDoc.parts.find((p) => p.id === id);
      return part ? { part, conf } : null;
    })
    .filter(Boolean)
    .sort((a, b) => ('c l p'.indexOf(a.conf) - 'c l p'.indexOf(b.conf)));

  state.selection = parts;
  paintSelection();
  $('status').textContent = '';
}

function paintSelection() {
  const list = $('parts-list');
  list.innerHTML = '';

  const applicable = state.selection.filter(({ part }) => {
    if (!part.fx || part.fx.length === 0) return true;
    return part.fx.includes(state.fuel);
  });

  const primary = applicable.slice(0, 3);
  state.viewer.highlight(primary.map(({ part }) => part.id));

  if (state.selection.length === 0) {
    // No part is mapped: say which system the code belongs to instead of
    // guessing a component (C-codes are the whole chassis family).
    const systems = ((state.map[state.code] && state.map[state.code].s) || [])
      .map((id) => state.partsDoc.systems[id] && state.partsDoc.systems[id].ka)
      .filter(Boolean);
    list.innerHTML = systems.length
      ? `<li class="muted">ნაწილი ზუსტად არ არის განსაზღვრული. სისტემა: ${escapeHtml(systems.join(', '))}.</li>`
      : '<li class="muted">ამ კოდისთვის 3D მიბმა არ არის.</li>';
    return;
  }

  if (primary.length === 0) {
    list.innerHTML = `<li class="muted">ამ კოდის ნაწილები ${FUEL_LABEL[state.fuel]} ტიპისთვის არ ვრცელდება.</li>`;
    return;
  }

  for (const { part, conf } of applicable) {
    const li = document.createElement('li');
    li.className = 'part-row' + (primary.includes(applicable.find((x) => x.part === part)) ? ' primary' : '');
    const color = '#' + (SYSTEM_COLORS[part.system] || 0x9aa5b1).toString(16).padStart(6, '0');
    li.innerHTML = `
      <span class="dot" style="background:${color}"></span>
      <span class="names"><b>${escapeHtml(part.ka)}</b><small>${escapeHtml(part.en)}</small></span>
      <span class="chip ${CONF_CLASS[conf]}">${CONF_LABEL[conf]}</span>`;
    if (state.style === 'schematic') {
      const num = document.createElement('span');
      num.className = 'idx';
      num.textContent = String(applicable.findIndex((x) => x.part === part) + 1);
      li.prepend(num);
    }
    li.addEventListener('click', () => state.viewer.flyTo(part.id));
    list.appendChild(li);
  }

  const extra = applicable.length - primary.length;
  if (extra > 0) {
    const note = document.createElement('li');
    note.className = 'muted small';
    note.textContent = `+ ${extra} დაკავშირებული ნაწილი (დაკლიკე, რომ ნახო)`;
    list.appendChild(note);
  }

  // "What to check" for the primary part — the practical next step, not a diagnosis.
  const primaryPart = primary[0] && primary[0].part;
  const checks = primaryPart && (state.checks[primaryPart.id] || { ka: SYSTEM_CHECKS[primaryPart.system] || [] });
  if (checks && checks.ka && checks.ka.length) {
    const block = document.createElement('li');
    block.className = 'checks';
    block.innerHTML = '<div class="block-title">რა შევამოწმოთ</div>' +
      '<ol>' + checks.ka.map((step) => '<li>' + escapeHtml(step) + '</li>').join('') + '</ol>';
    list.appendChild(block);
  }

  if (state.selection.length !== applicable.length) {
    const note = document.createElement('li');
    note.className = 'muted small';
    note.textContent = `${state.selection.length - applicable.length} ნაწილი ამ ტიპისთვის არ ვრცელდება.`;
    list.appendChild(note);
  }
}

// ---------------------------------------------------------------- legend
function syncUrl() {
  const params = new URLSearchParams(location.search);
  if (state.code) params.set('code', state.code); else params.delete('code');
  params.set('fuel', state.fuel);
  params.set('body', state.body);
  history.replaceState(null, '', location.pathname + '?' + params.toString());
}

const SYSTEM_CHECKS = {
  engine: ['შეამოწმე ზეთის დონე და ხმაური', 'წაიკითხე live data ცივ და თბილ ძრავზე', 'შეამოწმე ვაკუუმის მილები'],
  fuel: ['შეამოწმე საწვავის წნევა', 'შეამოწმე ფილტრი და ტუმბოს რელე', 'შეადარე fuel trim ორივე ბანკზე'],
  intake: ['მოძებნე ჰაერის გაჟონვა', 'შეამოწმე ჰაერის ფილტრი', 'შეამოწმე MAF/MAP ჩვენება'],
  ignition: ['შეამოწმე სანთლები და კოჭები', 'გადაიტანე კოჭა ცილინდრზე', 'შეამოწმე გაყვანილობა'],
  emissions: ['შეამოწმე გამონაბოლქვის გაჟონვა', 'წაიკითხე O2 სენსორების ტალღა', 'შეამოწმე DPF/SCR სტატუსი'],
  cooling: ['შეამოწმე ანტიფრიზის დონე', 'შეამოწმე გაჟონვა და თერმოსტატი', 'შეადარე ტემპერატურა გახურებისას'],
  transmission: ['შეამოწმე ზეთის დონე/ფერი', 'წაიკითხე ადაპტაციები და slip', 'მოუსმინე ხმაურს გადართვისას'],
  drivetrain: ['შეამოწმე ხმაური/ვიბრაცია მოძრაობისას', 'შეამოწმე CV ბუტები', 'შეამოწმე differential ზეთი'],
  brakes: ['შეამოწმე სამუხრუჭე სითხე', 'შეამოწმე სენსორის მავთული', 'გაწმინდე სენსორი და კბილიანი რგოლი'],
  suspension: ['შეამოწმე ღერძის თავისუფლება', 'შეამოწმე საბრუნავი ხმაური', 'შეამოწმე საჭის ლუფტი'],
  electrical: ['შეამოწმე კვება და მასა', 'შეამოწმე კონექტორები/კოროზია', 'გაზომე ძაბვა დატვირთვის ქვეშ'],
  hvac: ['შეამოწმე კონდიციონერის წნევა', 'შეამოწმე ვენტილატორი/ფილტრი', 'შეამოწმე კომპრესორის ჩართვა'],
  body: ['შეამოწმე კარის/ფარის კონექტორი', 'შეამოწმე წყლის შეღწევა', 'შეამოწმე შესაბამისი მოდული'],
  hybrid: ['შეამოწმე HV უჯრედების ძაბვა BMS-ით', 'შეამოწმე გაგრილება', 'არ შეეხო HV-ს დაუცველად'],
  safety: ['შეამოწმე კონექტორები', 'არ შეაკეთო SRS სქემა დაუცველად', 'საჭიროა სერვისული დიაგნოსტიკა']
};

function renderPerfOverlay() {
  if (new URLSearchParams(location.search).get('perf') !== '1') return;
  const box = document.createElement('div');
  box.className = 'perf';
  document.getElementById('stage').appendChild(box);
  setInterval(() => {
    const s = state.viewer.stats();
    box.textContent = `${s.fps} fps · ${s.calls} calls · ${(s.triangles / 1000).toFixed(1)}k tris · ${s.parts} parts`;
  }, 500);
}

// ?debug=layout prints the widest elements, so an overflow can be fixed at
// its source instead of guessing at CSS.
function layoutDebug() {
  if (new URLSearchParams(location.search).get('debug') !== 'layout') return;
  setTimeout(() => {
    const width = document.documentElement.clientWidth;
    const offenders = [];
    document.querySelectorAll('body *').forEach((el) => {
      const rect = el.getBoundingClientRect();
      if (rect.right > width + 1 && rect.width > 0) {
        const cls = (el.className || '').toString().split(' ')[0];
        offenders.push(`${el.tagName.toLowerCase()}.${cls} right=${Math.round(rect.right)} w=${Math.round(rect.width)}`);
      }
    });
    const box = document.createElement('pre');
    box.style.cssText = 'position:fixed;left:0;top:0;z-index:999;background:#000;color:#0f0;font:10px monospace;padding:6px;white-space:pre-wrap;max-width:100vw';
    box.textContent = `scrollWidth=${document.documentElement.scrollWidth} clientWidth=${width}\n` + offenders.slice(0, 14).join('\n');
    document.body.appendChild(box);
  }, 2000);
}

// Clicking a system used to change only the 3D scene, leaving the previous code's
// part list on screen — the panel and the car disagreed. Now both switch together.
function showSystem(system) {
  const meta = state.partsDoc.systems[system];
  if (!meta) return;

  state.code = '';
  state.selection = [];
  syncUrl();

  $('code-card').hidden = false;
  $('code-title').textContent = 'სისტემა: ' + meta.ka;
  $('code-desc').textContent = 'არჩეულია სისტემა — კონკრეტული კოდი არ არის მიბმული.';
  $('code-causes').innerHTML = '';

  const parts = state.partsDoc.parts.filter((part) => part.system === system).slice(0, 6);
  $('parts-list').innerHTML = parts.length
    ? parts.map((part) => '<li class="part-row"><span class="names"><b>' +
        escapeHtml(part.ka) + '</b><span>' + escapeHtml(part.en) + '</span></span></li>').join('')
    : '<li class="muted">ამ სისტემის ნაწილები მონაცემებში არ არის.</li>';

  state.viewer.highlightSystem(system);
}

function renderSystemLegend() {
  const wrap = $('systems');
  if (!wrap) return;
  wrap.innerHTML = '';
  const counts = {};
  for (const part of state.partsDoc.parts) counts[part.system] = (counts[part.system] || 0) + 1;
  for (const [system, meta] of Object.entries(state.partsDoc.systems)) {
    const row = document.createElement('div');
    row.className = 'sys-row';
    const color = '#' + (SYSTEM_COLORS[system] || 0x9aa5b1).toString(16).padStart(6, '0');
    row.innerHTML = `<span class="dot" style="background:${color}"></span><span>${meta.ka}</span><small>${counts[system] || 0}</small>`;
    row.addEventListener('click', () => showSystem(system));
    wrap.appendChild(row);
  }
}

function escapeHtml(value) {
  return String(value).replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
}
