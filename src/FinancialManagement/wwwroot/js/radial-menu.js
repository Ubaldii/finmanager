/* ============================================================
 * Radial Menu — GTA / weapon-wheel style
 * Vanilla JS, zero dipendenze.
 *
 * RadialMenu.mount('#radial-menu', {
 *   sections:   [ { id, label, url }, ... ],  // esattamente 6
 *   activeId:   'Dashboard',
 *   fabLabel:   'DASHBOARD',
 *   onNavigate: (section) => { window.location.href = section.url; }
 * });
 * ============================================================ */
(function (global) {
  'use strict';

  /* ---- geometria ---- */
  const CX = 180, CY = 180;
  const R_INNER  = 88;
  const R_OUTER  = 165;
  const R_MID    = (R_INNER + R_OUTER) / 2;
  const R_ARC    = R_OUTER + 8;
  const GAP_DEG  = 2.5;
  const N        = 6;
  const SLICE_DEG = 360 / N;
  // spicchio 0 centrato in alto (12 o'clock)
  const START_OFFSET = -90 - SLICE_DEG / 2;

  function deg2rad(d) { return d * Math.PI / 180; }

  function polar(cx, cy, r, deg) {
    const a = deg2rad(deg);
    return [cx + r * Math.cos(a), cy + r * Math.sin(a)];
  }

  function slicePath(i) {
    const a1 = START_OFFSET + i * SLICE_DEG + GAP_DEG / 2;
    const a2 = START_OFFSET + (i + 1) * SLICE_DEG - GAP_DEG / 2;
    const [x1, y1] = polar(CX, CY, R_INNER, a1);
    const [x2, y2] = polar(CX, CY, R_OUTER, a1);
    const [x3, y3] = polar(CX, CY, R_OUTER, a2);
    const [x4, y4] = polar(CX, CY, R_INNER, a2);
    return `M${x1} ${y1} L${x2} ${y2} A${R_OUTER} ${R_OUTER} 0 0 1 ${x3} ${y3} L${x4} ${y4} A${R_INNER} ${R_INNER} 0 0 0 ${x1} ${y1}Z`;
  }

  function activeArcPath(i) {
    const a1 = START_OFFSET + i * SLICE_DEG + GAP_DEG / 2 + 1.5;
    const a2 = START_OFFSET + (i + 1) * SLICE_DEG - GAP_DEG / 2 - 1.5;
    const [x1, y1] = polar(CX, CY, R_ARC, a1);
    const [x2, y2] = polar(CX, CY, R_ARC, a2);
    return `M${x1} ${y1} A${R_ARC} ${R_ARC} 0 0 1 ${x2} ${y2}`;
  }

  function labelPos(i) {
    const midAngle = START_OFFSET + (i + 0.5) * SLICE_DEG;
    return polar(CX, CY, R_MID, midAngle);
  }

  function buildSVG(sections) {
    let slices = '';
    let labels = '';

    for (let i = 0; i < N; i++) {
      slices += `<path class="rm-slice" data-rm-idx="${i}" d="${slicePath(i)}"/>`;
      const [lx, ly] = labelPos(i);
      const lbl = escapeHtml(sections[i]?.label ?? '');
      labels += `<text class="rm-label" data-rm-idx="${i}" x="${lx.toFixed(1)}" y="${ly.toFixed(1)}" text-anchor="middle" dominant-baseline="middle">${lbl}</text>`;
    }

    return `<svg viewBox="0 0 360 360" aria-hidden="true" focusable="false">
  <defs>
    <linearGradient id="rm-grad-active" x1="0" y1="0" x2="1" y2="1">
      <stop offset="0%"   stop-color="rgba(124,58,237,.22)"/>
      <stop offset="100%" stop-color="rgba(168,85,247,.28)"/>
    </linearGradient>
    <linearGradient id="rm-grad-arc" x1="0" y1="0" x2="1" y2="0">
      <stop offset="0%"   stop-color="#7c3aed"/>
      <stop offset="100%" stop-color="#a855f7"/>
    </linearGradient>
  </defs>
  <circle class="rm-ring-outer" cx="${CX}" cy="${CY}" r="${R_ARC}"/>
  <g class="rm-slices">${slices}</g>
  ${labels}
  <path class="rm-ring-accent" data-rm-active-arc d="${activeArcPath(0)}"/>
</svg>`;
  }

  /* ---- mount ---- */
  function mount(target, opts) {
    const root = typeof target === 'string' ? document.querySelector(target) : target;
    if (!root) throw new Error('[RadialMenu] target non trovato: ' + target);
    if (!opts?.sections || opts.sections.length !== 6)
      throw new Error('[RadialMenu] servono esattamente 6 sezioni');

    const sections   = opts.sections;
    const onNavigate = typeof opts.onNavigate === 'function'
      ? opts.onNavigate
      : s => { if (s.url) window.location.href = s.url; };

    /* --- DOM --- */
    root.classList.add('rm-root');
    root.innerHTML = `<div class="rm-wheel"></div>
<button class="rm-fab" type="button" aria-label="Apri menu"><span class="rm-fab-label">${escapeHtml(opts.fabLabel ?? 'MENU')}</span></button>`;

    const wheelEl = root.querySelector('.rm-wheel');
    const fabEl   = root.querySelector('.rm-fab');
    const fabLabelEl = root.querySelector('.rm-fab-label');
    wheelEl.innerHTML = buildSVG(sections);

    /* backdrop */
    const backdrop = document.createElement('div');
    backdrop.className = 'rm-backdrop';
    document.body.appendChild(backdrop);

    /* tooltip */
    let tip = document.querySelector('.rm-tooltip[data-rm-shared]');
    if (!tip) {
      tip = document.createElement('div');
      tip.className = 'rm-tooltip';
      tip.dataset.rmShared = '1';
      document.body.appendChild(tip);
    }

    /* --- state --- */
    let isOpen   = false;
    let activeIdx = Math.max(0, sections.findIndex(s => s.id === opts.activeId));

    /* --- helpers --- */
    function updateActive(idx) {
      activeIdx = idx;
      wheelEl.querySelectorAll('.rm-slice').forEach((s, i) => s.classList.toggle('is-active', i === idx));
      wheelEl.querySelectorAll('.rm-label').forEach((l, i) => l.classList.toggle('is-active', i === idx));
      const arc = wheelEl.querySelector('[data-rm-active-arc]');
      if (arc) arc.setAttribute('d', activeArcPath(idx));
    }

    function open() {
      isOpen = true;
      root.classList.add('is-open');
      wheelEl.classList.add('is-open');
      backdrop.classList.add('is-show');
      fabEl.setAttribute('aria-expanded', 'true');
    }

    function close() {
      isOpen = false;
      root.classList.remove('is-open');
      wheelEl.classList.remove('is-open');
      backdrop.classList.remove('is-show');
      fabEl.setAttribute('aria-expanded', 'false');
      hideTip();
    }

    /* --- events --- */
    // FAB: hover only scales (CSS), click toggles
    fabEl.addEventListener('click', e => {
      e.stopPropagation();
      isOpen ? close() : open();
    });

    // Slices
    wheelEl.addEventListener('click', e => {
      if (!isOpen) return;
      const slice = e.target.closest('.rm-slice');
      if (!slice) return;
      const idx = +slice.dataset.rmIdx;
      updateActive(idx);
      fabLabelEl.textContent = sections[idx]?.label?.toUpperCase() ?? '';
      setTimeout(() => {
        close();
        onNavigate(sections[idx]);
      }, 100);
    });

    // Tooltip on hover
    wheelEl.addEventListener('mouseover', e => {
      if (!isOpen) return;
      const slice = e.target.closest('.rm-slice');
      if (!slice) return;
      showTip(sections[+slice.dataset.rmIdx]?.label ?? '', e);
    });
    wheelEl.addEventListener('mousemove', e => {
      if (tip.classList.contains('is-show')) moveTip(e);
    });
    wheelEl.addEventListener('mouseout', e => {
      if (!e.relatedTarget?.closest?.('.rm-slice')) hideTip();
    });

    // Close on backdrop click
    backdrop.addEventListener('click', close);

    // Close on Escape
    document.addEventListener('keydown', e => {
      if (e.key === 'Escape' && isOpen) close();
    });

    function showTip(text, e) { tip.textContent = text; tip.classList.add('is-show'); moveTip(e); }
    function moveTip(e)       { tip.style.left = e.clientX + 'px'; tip.style.top = e.clientY + 'px'; }
    function hideTip()        { tip.classList.remove('is-show'); }

    // Init active state
    updateActive(activeIdx);

    return { open, close, updateActive: id => updateActive(sections.findIndex(s => s.id === id)) };
  }

  function escapeHtml(s) {
    return String(s).replace(/[&<>"']/g, c =>
      ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
  }

  global.RadialMenu = { mount };
})(window);
