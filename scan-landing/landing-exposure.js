/* Exposure's film on the landing pages (family copy, keep every site's file identical), as finished pictures in the brand
   folder. landing-exposure.css has the colors, the light leaks and the places. A page has its plain dark color until a
   picture is here and decoded. Load this before the page's own script, which calls apply and clear. */
(function () {
  'use strict';
  var NAMES = { '#F06661': 'red', '#F26727': 'orange', '#F2A218': 'yellow', '#46B855': 'green', '#39BDB8': 'teal', '#50A2EB': 'blue', '#B770E0': 'purple', '#F068B0': 'magenta' };
  var SURFACES = ['page', 'chrome', 'film'], TRIES = 5;
  var root = document.documentElement, folder = new URL('brand/', document.currentScript.src).href;
  /* The decoded pictures. Kept, so an accent that comes back is there at once. */
  var here = {}, wanted = '';

  function file(name) { return folder + 'ex-' + name + '.avif'; }
  function bring(name, variable, accent, tries) {
    function show() { if (wanted === accent) root.style.setProperty(variable, 'url("' + file(name) + '")'); }
    if (here[name]) { show(); return; }
    var image = new Image();
    image.src = file(name);
    image.decode().then(function () { here[name] = image; show(); }, function () {
      /* A broken line, or a browser that doesn't know AVIF: the plain color stays. */
      if (tries < TRIES) setTimeout(function () { if (wanted === accent) bring(name, variable, accent, tries + 1); }, tries * 3000);
    });
  }
  function clear() {
    wanted = '';
    SURFACES.concat('crack').forEach(function (surface) { root.style.removeProperty('--ex-' + surface); });
  }
  /* Puts the film of an accent, given by its color, on the page and the bars. All accents share the crack. */
  function apply(color) {
    var accent = NAMES[String(color).trim().toUpperCase()];
    if (!accent || accent === wanted) return;
    clear();
    wanted = accent;
    SURFACES.forEach(function (surface) { bring(surface + '-' + accent, '--ex-' + surface, accent, 1); });
    bring('crack', '--ex-crack', accent, 1);
    film();
  }
  window.Exposure = { apply: apply, clear: clear };

  /* The film's holes show only in the free space of a bar, and fade out before anything to read or click. What is free is
     measured, so it is right in every language and in a narrow window. */
  var SOFT = 60, LEAST = 170;
  function free(bar) {
    var box = bar.getBoundingClientRect(), taken = [];
    (function walk(at) {
      [].forEach.call(at.childNodes, function (node) {
        var spot;
        if (node.nodeType === 3) {
          if (!node.data.trim()) return;
          var range = document.createRange();
          range.selectNodeContents(node);
          [].forEach.call(range.getClientRects(), function (r) { taken.push(r); });
        } else if (node.nodeType === 1) {
          /* A menu hangs under the bar, and its button is what counts. */
          if (node.matches('.tgrp, .lang-menu, .acc-pop, .tb-more-menu') && getComputedStyle(node).position === 'absolute') return;
          if (getComputedStyle(node).visibility === 'hidden') return;
          spot = node.getBoundingClientRect();
          if (node.matches('a, button, img, svg') && spot.width) taken.push(spot);
          else walk(node);
        }
      });
    }(bar));
    taken = taken.map(function (r) { return [r.left - box.left, r.right - box.left]; }).sort(function (a, b) { return a[0] - b[0]; });
    taken.push([box.width, box.width]);
    var from = 0, stops = ['transparent 0'];
    taken.forEach(function (one) {
      var gap = one[0] - from;
      if (gap >= LEAST) {
        var soft = Math.min(SOFT, gap / 3);
        stops.push('transparent ' + Math.round(from + 12) + 'px', '#000 ' + Math.round(from + 12 + soft) + 'px',
          '#000 ' + Math.round(one[0] - 12 - soft) + 'px', 'transparent ' + Math.round(one[0] - 12) + 'px');
      }
      from = Math.max(from, one[1]);
    });
    return 'linear-gradient(to right, ' + stops.join(', ') + ', transparent 100%)';
  }
  var bars = [].slice.call(document.querySelectorAll('.topbar, .statusbar')), asked = false;
  function film() {
    asked = false;
    if (!wanted) return;
    bars.forEach(function (bar) {
      var mask = free(bar);
      if (bar.style.getPropertyValue('--ex-free') !== mask) bar.style.setProperty('--ex-free', mask);
    });
  }
  function ask() { if (!asked) { asked = true; requestAnimationFrame(film); } }
  var sized = new ResizeObserver(ask);
  bars.forEach(function (bar) {
    sized.observe(bar);
    [].forEach.call(bar.children, function (part) { sized.observe(part); });
    new MutationObserver(ask).observe(bar, { childList: true, subtree: true, characterData: true });
  });
  if (document.fonts) document.fonts.ready.then(ask);
}());
