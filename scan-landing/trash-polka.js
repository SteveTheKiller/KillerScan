/* Trash Polka's ink on the landing pages (family copy, keep every site's file identical), as finished pictures in the brand
   folder. Each surface has two on top of each other: the ink in the accent's color, and the gray ink that all accents share.
   landing-paper.css shows a tiny version of the picked accent until both are here and decoded, so a page is never bare gray
   and never half inked. */
(function () {
  'use strict';
  var NAMES = { '#D7263D': 'red', '#EE7B22': 'orange', '#EED500': 'yellow', '#7A9A3A': 'green', '#1E9A96': 'teal', '#3A6FD0': 'blue', '#8A4CC2': 'purple', '#E4588E': 'magenta' };
  /* What each picture is for. A menu has the bars' ink, only fainter. */
  var SURFACES = { page: ['--tp-page'], chrome: ['--tp-chrome', '--tp-popup'], card: ['--tp-card'] };
  var TRIES = 5, FAINT = 'linear-gradient(rgb(18 18 18 / .3077) 0 0), ';
  var root = document.documentElement, folder = new URL('brand/', document.currentScript.src).href;
  /* The decoded pictures. Kept, so an accent that comes back is there at once. */
  var here = {}, wanted = '';

  function files(surface, accent) { return [accent, 'gray'].map(function (ink) { return folder + 'tp-' + surface + '-' + ink + '.avif'; }); }
  function load(file) {
    if (here[file]) return Promise.resolve();
    var image = new Image();
    image.src = file;
    return image.decode().then(function () { here[file] = image; });
  }
  function show(surface, accent) {
    var ink = files(surface, accent).map(function (file) { return 'url("' + file + '")'; }).join(', ');
    SURFACES[surface].forEach(function (name) { root.style.setProperty(name, (name === '--tp-popup' ? FAINT : '') + ink); });
  }
  function bring(surface, accent, tries) {
    Promise.all(files(surface, accent).map(load)).then(function () {
      if (wanted === accent) show(surface, accent);
    }, function () {
      /* A broken line, or a browser that doesn't know AVIF: the tiny version stays. */
      if (tries < TRIES) setTimeout(function () { if (wanted === accent) bring(surface, accent, tries + 1); }, tries * 3000);
    });
  }
  function clear() {
    wanted = '';
    Object.keys(SURFACES).forEach(function (surface) { SURFACES[surface].forEach(function (name) { root.style.removeProperty(name); }); });
  }
  /* Puts the ink of an accent, given by its color, on the page, the bars, the cards and the menus. */
  function apply(color) {
    var accent = NAMES[String(color).trim().toUpperCase()];
    if (!accent || accent === wanted) return;
    clear();
    wanted = accent;
    Object.keys(SURFACES).forEach(function (surface) {
      if (files(surface, accent).every(function (file) { return here[file]; })) show(surface, accent);
      else bring(surface, accent, 1);
    });
  }
  window.TrashPolka = { apply: apply, clear: clear };
})();
