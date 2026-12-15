// Sidebar a scomparsa: il bottone ☰ la apre e la chiude.
// Su schermi larghi la scelta resta salvata; su mobile si chiude toccando fuori o con Esc.
(function () {
  'use strict';
  var root = document.documentElement;
  var toggle = document.getElementById('sidebar-toggle');
  var backdrop = document.getElementById('sidebar-backdrop');
  var wide = window.matchMedia('(min-width: 1024px)');

  function setOpen(open) {
    root.classList.toggle('sidebar-open', open);
    toggle.setAttribute('aria-expanded', String(open));
    if (wide.matches) localStorage.setItem('fm-sidebar', open ? 'open' : 'closed');
  }

  toggle.setAttribute('aria-expanded', String(root.classList.contains('sidebar-open')));
  // Le transizioni partono solo dopo il primo paint, così la pagina non "scivola" al caricamento.
  requestAnimationFrame(function () { root.classList.add('sidebar-ready'); });

  toggle.addEventListener('click', function () { setOpen(!root.classList.contains('sidebar-open')); });
  backdrop.addEventListener('click', function () { setOpen(false); });
  document.addEventListener('keydown', function (e) {
    if (e.key === 'Escape' && !wide.matches && root.classList.contains('sidebar-open')) setOpen(false);
  });
})();
