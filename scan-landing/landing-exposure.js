/* Exposure's film on the landing pages (family copy, keep every site's file identical), as finished pictures in the brand
   folder. landing-exposure.css has the colors, the light leaks and the places. A page has its plain dark color until a
   picture is here and decoded. Load this before the page's own script, which calls apply and clear. */
(function () {
  'use strict';
  var NAMES = { '#F06661': 'red', '#F26727': 'orange', '#EAD900': 'yellow', '#46B855': 'green', '#39BDB8': 'teal', '#50A2EB': 'blue', '#B770E0': 'purple', '#F068B0': 'magenta' };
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
    [].forEach.call(document.querySelectorAll('.ex-print'), function (print) { print.remove(); });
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

  /* The film's holes in the top bar and its print in the bottom bar show only in the free space, and fade out before
     anything to read or click. What is free is measured, so it is right in every language and in a narrow window. */
  function takenIn(bar) {
    var box = bar.getBoundingClientRect(), taken = [];
    (function walk(at) {
      [].forEach.call(at.childNodes, function (node) {
        var spot;
        if (node.nodeType === 3) {
          if (!node.data.trim()) return;
          var range = document.createRange();
          range.selectNodeContents(node);
          [].forEach.call(range.getClientRects(), function (r) { taken.push(r); });
        } else if (node.nodeType === 1 && !node.matches('.ex-print')) {
          /* A menu hangs under the bar, and its button is what counts. */
          if (node.matches('.tgrp, .lang-menu, .acc-pop, .tb-more-menu') && getComputedStyle(node).position === 'absolute') return;
          if (getComputedStyle(node).visibility === 'hidden') return;
          spot = node.getBoundingClientRect();
          if (node.matches('a, button, img, svg') && spot.width) taken.push(spot);
          else walk(node);
        }
      });
    }(bar));
    return taken.map(function (r) { return [r.left - box.left, r.right - box.left]; }).sort(function (a, b) { return a[0] - b[0]; });
  }
  var SOFT = 60, LEAST = 170;
  function holes(width, taken) {
    var from = 0, stops = ['transparent 0'];
    taken.concat([[width, width]]).forEach(function (one) {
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

  /* The print of a film's rim: its name, an arrow with the frame's number, and a barcode. It is killertools.net's
     (src/utils/exposure-print.ts), with its numbers, and the color is that of the holes in the accent's hue. */
  var FILL = { red: [87, 7, 10], orange: [102, 33, 8], yellow: [176, 159, 0], green: [11, 56, 26], teal: [5, 60, 64], blue: [8, 40, 82], purple: [60, 21, 76], magenta: [84, 10, 45] };
  var FADE = 45, MOST = 90, LIGHT = 46, GROUP = 184, ARROW = 78.4, CODE = 120, CODE_WIDE = 44, WHOLE = CODE + CODE_WIDE, NAME = 38.9;
  function round(n) { return +n.toFixed(2); }
  function ink(alpha) {
    var fill = FILL[wanted], least = Math.min.apply(0, fill), spread = Math.max(1, Math.max.apply(0, fill) - least);
    return 'fill="rgb(' + fill.map(function (of) { return Math.round(226 * (1 - 192 / 226 * (1 - (of - least) / spread))); }).join(',') + ')" fill-opacity="' + round(alpha / 255) + '"';
  }
  function printed(width, middle, taken) {
    /* Where the film is dark because something is there, and how far it fades at each side. */
    var spans = [], pieces = [], group = 0;
    taken.forEach(function (one) {
      var from = Math.max(0, Math.floor(one[0]) - 6), to = Math.min(width, Math.ceil(one[1]) + 6), last = spans[spans.length - 1];
      if (last && from - last[1] < 3 * FADE) last[1] = Math.max(last[1], to);
      else spans.push([from, to]);
    });
    spans = spans.map(function (s) { return [s[0] < 2 * FADE ? 0 : s[0], width - s[1] < 2 * FADE ? width : s[1]]; });
    /* The fades are short where a whole group wouldn't fit between the long ones. */
    function soft(free) { var long = Math.max(FADE, Math.min(MOST, free / 3)); return free - 1.5 * long < WHOLE ? FADE : long; }
    var dark = spans.map(function (s, i) {
      return { from: s[0], to: s[1], before: s[0] ? soft(s[0] - (spans[i - 1] ? spans[i - 1][1] : 0)) : 0, after: s[1] < width ? soft((spans[i + 1] ? spans[i + 1][0] : width) - s[1]) : 0 };
    });
    function clearAt(x) {
      return Math.min.apply(0, [1].concat(dark.map(function (d) {
        var away = x < d.from ? (d.from - x) / d.before : x > d.to ? (x - d.to) / d.after : 0;
        return away >= 1 ? 1 : away * away * (3 - 2 * away);
      })));
    }
    function put(x, wide, end, draw) {
      if (x + wide > end) return;
      var strength = Math.min(clearAt(x), clearAt(x + wide));
      pieces.push('<g data-piece="" transform="translate(' + round(x) + ' ' + round(middle) + ')">' + draw(function (alpha) { return ink(alpha * strength); }) + '</g>');
    }
    /* The pages set Killer Sans 10 percent larger. */
    function words(text, x, high, size, paint) { return '<text x="' + round(x) + '" y="' + high / 2 + '" font-size="' + round(size / 1.1) + '" ' + paint + '>' + text + '</text>'; }
    function numberWide() { return 11.2 + (group % 2 ? 15.6 : 9.3); }
    function name(x, end) { put(x, NAME, end, function (of) { return words('KILLER 400', -0.7, 5.2, 10.4, of(150)); }); }
    function frame(x, end) {
      var text = 21 + group % 16 + (group % 2 ? 'A' : '');
      put(x, numberWide(), end, function (of) { return '<path d="M0-4.8 7.2 0 0 4.8Z" ' + of(150) + '/>' + words(text, 10.5, 6, 12, of(170)); });
    }
    function code(x, end) {
      /* The same bars for a frame every time. */
      var next = Math.imul(group + 5, 2654435761) >>> 0, lines = '', at = 0;
      function of(widths) { next = (Math.imul(next, 1664525) + 1013904223) >>> 0; return widths[(next >>> 16) % widths.length]; }
      while (at < CODE_WIDE - 1) {
        var bar = Math.min(of([1.2, 2.4, 3.6]), CODE_WIDE - at);
        lines += 'M' + round(at) + '-5.6h' + round(bar) + 'v11.2h-' + round(bar) + 'Z';
        at += bar + of([1.2, 2.4]);
      }
      put(x, CODE_WIDE, end, function (of) { return '<path d="' + lines + '" ' + of(135) + '/>'; });
    }
    for (var i = 0; i <= dark.length; i++) {
      var left = dark[i - 1], right = dark[i];
      if (right && right.from <= 0 || left && left.to >= width) continue;
      /* The pieces begin where the film is nearly clear again. */
      var from = left ? left.to + 0.75 * left.after : 16, to = right ? right.from - 0.75 * right.before : width - LIGHT;
      if (to - from < WHOLE) {
        /* No room for a group: the name stands in the middle, with the number if that fits. */
        var wide = [ARROW + numberWide(), NAME].filter(function (w) { return w <= to - from; })[0];
        if (!wide) continue;
        var start = (from + to - wide) / 2;
        name(start, to);
        if (wide > NAME) frame(start + ARROW, to);
        group++;
        continue;
      }
      for (var x = from; x < to; x += GROUP, group++) { name(x, to); frame(x + ARROW, to); code(x + CODE, to); }
    }
    return pieces.join('');
  }
  function lay(bar, drawing) {
    var print = bar.querySelector('.ex-print');
    if (!print) {
      print = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
      print.setAttribute('class', 'ex-print');
      print.setAttribute('aria-hidden', 'true');
      bar.appendChild(print);
    }
    if (print.drawn !== drawing) { print.innerHTML = drawing; print.drawn = drawing; }
  }

  var bars = [].slice.call(document.querySelectorAll('.topbar, .statusbar')), asked = false;
  function film() {
    asked = false;
    if (!wanted) return;
    bars.forEach(function (bar) {
      var width = bar.getBoundingClientRect().width, taken = takenIn(bar);
      if (bar.matches('.statusbar')) { lay(bar, printed(width, bar.offsetHeight / 2, taken)); return; }
      var mask = holes(width, taken);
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
