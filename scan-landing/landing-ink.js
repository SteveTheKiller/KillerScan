/* Shared by the seven landing sites: the marker strokes and the open tabs. A heading stands on a marker stroke. The styles
   say which ones, with --marker: 1 (landing-paper.css).
   The shapes are those of the apps (Controls/MarkerStroke.cs in KillerUI): a heading's own words pick its stroke, so it is
   the same on every visit, and one too much like the seven before it is passed over for the next.
   What is the same on every site about thin parts and ink buttons is here too, in the style at the end. */
(function () {
  'use strict';
  var root = document.documentElement, marked = [], waiting = 0;
  /* Turns any color into red, green and blue. No canvas, because some browsers have none that works. */
  var probe = document.body.appendChild(document.createElement('i'));
  probe.hidden = true;
  var MAY = 'h1, h2, h3, h4, .acc-head, .help-cat, .eyebrow, .engine-kicker, .tb-mcp-accent, .killermcp-accent, .on-marker';
  var INKS = { red: '#FF6F61', orange: '#FF9F33', yellow: '#FFE81A', green: '#6BE45C', teal: '#38DCCB', blue: '#5CC4FF', purple: '#BB80FF', magenta: '#FF7AD0' };

  function hash(s) { var h = 2166136261; for (var i = 0; i < s.length; i++) h = Math.imul(h ^ s.charCodeAt(i), 16777619); return h >>> 0; }
  function random(q) {
    q |= 0;
    return function () {
      q = q + 0x6D2B79F5 | 0;
      var t = Math.imul(q ^ q >>> 15, 1 | q);
      t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t;
      return ((t ^ t >>> 14) >>> 0) / 4294967296;
    };
  }
  /* 0 and 1: length of the left and right end. 2 and 3: how many strands each has. 4 and 5: the shape of each end.
     6: tilt. 7 and 8: thin streaks above and below. */
  function look(key) {
    var r = random(hash(key)), rough = r() < .35, left = rough ? 1 + .2 * r() : .6 + .4 * r(), right = rough ? .55 + .15 * r() : .8 + .35 * r();
    return [left, right, .7 + .3 * r(), .7 + .3 * r(), Math.floor(r() * 6), Math.floor(r() * 6),
      (r() < .5 ? -1 : 1) * (.25 + .75 * r()), Math.floor(r() * 4), Math.floor(r() * 4)];
  }
  function alike(a, b) {
    var d = Math.abs(a[0] - b[0]) * 1.6 + Math.abs(a[1] - b[1]) * 1.6 + Math.abs(a[2] - b[2]) + Math.abs(a[3] - b[3]) + Math.abs(a[6] - b[6]) * .5;
    return d + (a[4] !== b[4] ? .35 : 0) + (a[5] !== b[5] ? .5 : 0) + (a[7] !== b[7] ? .15 : 0) + (a[8] !== b[8] ? .15 : 0) < 1;
  }
  function pick(words, near) {
    var key = words, v = look(key);
    for (var n = 1; n < 40; n++) {
      if (!near.some(function (o) { return alike(v, o); }) && !near.slice(-3).some(function (o) { return o[5] === v[5]; })) break;
      v = look(key = words + '#' + n);
    }
    return key;
  }
  /* How far the ends reach past the words. The fraying is light up to 13 px text and heavy from 20 px. */
  function reach(h, fray) { return [Math.round(4 + h * (.3 + .13 * fray)), Math.round((5 + h * (.5 + .3 * fray)) * 1.15)]; }

  /* back is for a name such as "MCP" after "Killer": the ink begins at the name, and only a few thin strands reach that far
     under the letter before it. fit is for a stroke that must stay in its box: how much of each end's length it has room for,
     and, for a tab whose edges are not level, how far down the top edge moves left and right, and then the bottom edge. */
  function stroke(w, h, key, fray, dx, dy, back, fit) {
    var v = look(key), r = random(hash('ends ' + key)), path = '', k = back / 8.56;
    function u(a, b) { return a + (b - a) * r(); }
    var streaks = h >= 18, top = streaks ? Math.max(1.6, h * (.095 + .035 * fray)) : .6;
    var fl = fit ? fit[0] : 1, fr = fit ? fit[1] : 1, left = back || (3 + h * (.3 + .15 * fray)) * fl, right = (4 + h * (.55 + .32 * fray)) * 1.15 * fr, tilt = v[6] * Math.min(h * .1, w * .02);
    var lean = fit && fit[2];
    if (lean) tilt = 0;
    function add(p) {
      for (var i = 0; i < p.length; i += 2) {
        var x = p[i] / w, y = Math.min(h, Math.max(0, p[i + 1] + tilt * (.5 - x)));
        if (lean) y += (1 - y / h) * (lean[0] + (lean[1] - lean[0]) * x) + y / h * (lean[2] + (lean[3] - lean[2]) * x);
        path += (i ? 'L' : 'M') + (p[i] + dx).toFixed(1) + ' ' + (y + dy).toFixed(1);
      }
      path += 'Z';
    }
    var x0 = left, x1 = w - right, n = Math.max(3, Math.floor((x1 - x0) / 18)), body = [], i;
    for (i = 0; i <= n; i++) body.push(x0 + (x1 - x0) * i / n, top + (i === 0 || i === n ? 0 : u(-.6, .4)));
    for (i = n; i >= 0; i--) body.push(x0 + (x1 - x0) * i / n, h - top + (i === 0 || i === n ? 0 : u(-.4, .6)));
    add(body);
    var most = Math.min(9 + Math.round(2 * fray), Math.max(5, Math.round((h - 2 * top) / 2.1)));
    [0, 1].forEach(function (a) {
      var m = Math.max(4, Math.round(most * v[2 + a])), step = (h - 2 * top) / m, from = a ? x1 : x0, s = a ? 1 : -1, shape = v[4 + a];
      var long = a ? (4 + h * (.55 + .32 * fray)) * v[1] * fr : Math.min(left, (3 + h * (.3 + .15 * fray)) * v[0] * fl);
      var odd = r() < .5 ? 0 : 1, lone = Math.floor(r() * m);
      for (var i = 0; i < m; i++) {
        var t = i / (m - 1), c = Math.abs(2 * t - 1);
        var e = shape === 0 ? u(.2, 1) : shape === 1 ? 1.05 - .65 * t : shape === 2 ? .4 + .65 * t
          : shape === 3 ? 1.05 - .6 * c : shape === 4 ? .45 + .6 * c : i === lone ? 1.2 : u(.25, .6);
        if (shape > 0 && shape < 5) e *= i % 2 === odd ? u(.4, .6) : u(.85, 1.05);
        if (i === 0 || i === m - 1) e = Math.min(e, .85);
        var y = top + step * (i + .5);
        if (back && !a) {
          var far = from - back * Math.min(1, Math.max(.35, e)), foot = [from + 1, y + step * .5], head = [from + 1, y - step * .5];
          add(i % 2 === odd && !(shape === 5 && i === lone) ? foot.concat(from - 1.2 * k, y, head)
            : foot.concat(from - 1.4 * k, y + .55 * k, far, y + .3 * k, far, y - .3 * k, from - 1.4 * k, y - .55 * k, head));
          continue;
        }
        if (fit && long) e = Math.min(e, (a ? right : left) / long);
        var tip = from + s * long * e, half = step * .53 * s, end = step * (.3 - .05 * fray) * s;
        var neck = from + s * long * Math.min(.12, e * .5);
        add([from - s, y - half, neck, y - half, tip - s, y - end, tip, y, tip - s, y + end, neck, y + half, from - s, y + half]);
      }
    });
    if (streaks) [0, 1].forEach(function (below) {
      for (var k = 0; k < v[7 + below]; k++) {
        var a = u(x0, x0 + (x1 - x0) * .7), b = Math.min(x1, a + (x1 - x0) * u(.15, .5)), t = .9, y = k % 2 === 0 ? top - .5 : .1;
        if (below) y = h - y - t;
        add([a, y + t / 2, a + 3, y, b - 3, y, b, y + t / 2, b - 3, y + t, a + 3, y + t]);
      }
    });
    return path;
  }

  /* From 766px wide up everything is 90% of its size on a phone (landing-scale.css). A stroke is drawn in the sizes of a
     phone and fitted onto its heading, so both have the same one. */
  var desktop = matchMedia('(min-width: 766px)');
  function share() { return desktop.matches ? .9 : 1; }

  /* The lines of the words, measured from the element's own box. */
  function lines(el, scale) {
    var box = el.getBoundingClientRect(), range = document.createRange(), found = [];
    range.selectNodeContents(el);
    Array.prototype.forEach.call(range.getClientRects(), function (r) {
      if (!r.width) return;
      var one = { l: (r.left - box.left) / scale, r: (r.right - box.left) / scale, t: (r.top - box.top) / scale, b: (r.bottom - box.top) / scale };
      var last = found[found.length - 1];
      if (last && one.t < (last.t + last.b) / 2) {
        last.l = Math.min(last.l, one.l); last.r = Math.max(last.r, one.r); last.t = Math.min(last.t, one.t); last.b = Math.max(last.b, one.b);
      } else found.push(one);
    });
    return found;
  }

  function draw(m) {
    var el = m.el, k = share(), w = el.offsetWidth / k, h = el.offsetHeight / k;
    if (!w || !h) return;
    var size = parseFloat(getComputedStyle(el).fontSize) / k, fray = Math.min(1, Math.max(0, (size - 13) / 7)), path = '';
    var all = lines(el, k), one = all.length < 2, room = 0, back = el.matches('.tb-mcp-accent, .killermcp-accent, .mcp-wordmark *') ? size * .38 : 0;
    all.forEach(function (at, i) {
      var top = one ? 0 : Math.max(0, at.t - 1), high = one ? h : Math.min(h, at.b + 1) - top, r = reach(high, fray);
      if (back) r[0] = back;
      if (!room) room = r[1] + 8;
      path += stroke(at.r - at.l + r[0] + r[1], high, m.key + (i ? ' line ' + i : ''), fray, at.l - r[0] + room, top, back);
    });
    el.style.setProperty('--marker-room', -room * k + 'px');
    el.style.setProperty('--marker-stroke', 'url("data:image/svg+xml,' + encodeURIComponent('<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ' +
      (w + 2 * room) + ' ' + h + '" preserveAspectRatio="none"><path d="' + path + '"/></svg>') + '")');
    el.setAttribute('data-marker', '');
  }

  function clear(m) {
    if (sizes) sizes.unobserve(m.el);
    m.el.removeAttribute('data-marker');
    m.el.style.removeProperty('--marker-room');
    m.el.style.removeProperty('--marker-stroke');
  }

  function asks(el) { return getComputedStyle(el).getPropertyValue('--marker').trim() === '1'; }

  /* Finds the headings again, after the theme, the language or the page has changed. */
  function find() {
    waiting = 0;
    var near = [], before = marked, name = nameOn(getComputedStyle(root).getPropertyValue('--accent').trim());
    marked = [];
    if (root.style.getPropertyValue('--marker-name') !== name) root.style.setProperty('--marker-name', name);
    Array.prototype.forEach.call(document.querySelectorAll(MAY), function (el) {
      if (!asks(el) || (el.parentElement && asks(el.parentElement))) return;
      var key = pick(el.textContent.trim(), near.slice(-7)), old = before.filter(function (m) { return m.el === el; })[0];
      near.push(look(key));
      var m = old || { el: el };
      marked.push(m);
      if (m.key !== key) { m.key = key; draw(m); }
      if (!old && sizes) sizes.observe(el);
    });
    before.forEach(function (m) { if (marked.indexOf(m) < 0) clear(m); });
  }
  function later() { if (!waiting) waiting = setTimeout(find, 60); }

  /* Draws a heading when it appears or changes its size: a tab opened, a window resized, a font loaded. */
  var sizes = window.ResizeObserver && new ResizeObserver(function (seen) {
    seen.forEach(function (s) { marked.forEach(function (m) { if (m.el === s.target) draw(m); }); });
  });

  var ink = 'html[data-yellow-outline] ', style = document.createElement('style');
  style.textContent = '[data-marker]{position:relative;isolation:isolate}' +
    '[data-marker]::before{content:"";position:absolute;inset:0 var(--marker-room);z-index:-1;pointer-events:none;background:var(--marker-ink,var(--accent));' +
    '-webkit-mask:var(--marker-stroke) 0 0/100% 100% no-repeat;mask:var(--marker-stroke) 0 0/100% 100% no-repeat}' +
    /* KillerMCP's name: the stroke goes under the "Killer" before it. */
    /* The MCP page gives it no height, so the stroke would have none. The margins keep its row as high as it was. */
    '.killermcp-accent{--marker:1;padding:0 3px;line-height:1!important;margin-block:-.5em!important;margin-inline-end:.2em!important;color:var(--marker-name,#24231C)!important;text-shadow:none!important;-webkit-text-stroke:0!important}' +
    ':is(.tb-mcp-accent,.killermcp-accent)[data-marker]{isolation:auto}' +
    ':is(.tb-mcp-wordmark,.killermcp-wordmark):has([data-marker]){isolation:isolate}' +
    /* What is thin is dark, never ink: outlines, arrows, and the lines and words of a diagram. */
    ink + ':is(.gh-btn,.brochure-btn,.tb-store,.tb-mcp-link,.tb-more-toggle,.help-link,.sums-close,.theme-toggle:hover,.lang-toggle:hover,.mcp-store,' +
    '.lin-pkg,.lin-copy,.engine-link,.corpus-dl.secondary,.egg-toast,.kbmap-layers .on,.swatch[aria-pressed="true"]){border-color:#24231C!important}' +
    ink + '.install-steps li::before,' + ink + '.t-flow li::after,' + ink + '.t-layers>div::after{border-color:#24231C!important}' +
    ink + '.swatch[aria-pressed="true"]{box-shadow:0 0 0 2px #24231C}' +
    ink + ':is(.side-pick,.contents>summary){--accent:#24231C}' +
    ink + '.content svg [stroke="var(--accent)"]{stroke:#24231C}' +
    ink + '.content svg :is(text,tspan,marker path)[fill="var(--accent)"]{fill:#24231C}' +
    '@media(max-width:765px){' + ink + '.t-nav .on{border-color:#24231C}}' +
    ink + ':focus-visible{outline-color:#24231C!important}' +
    /* Under the mouse the ink gets paler and a dark edge appears. Pressed, it is full ink with a thicker edge. It never gets darker. */
    ink + ':is(.download-btn,.tb-dl):hover{filter:none;background:color-mix(in srgb,var(--btn) 70%,#fff);box-shadow:inset 0 0 0 1px #24231C}' +
    ink + ':is(.download-btn,.tb-dl):active{background:var(--btn);box-shadow:inset 0 0 0 2px #24231C}' +
    /* The dots of the accent menu. */
    Object.keys(INKS).map(function (name) { return ink + '.acc[data-accent="' + name + '" i]{background:' + INKS[name] + '!important;color:' + INKS[name] + '!important}'; }).join('');
  document.head.appendChild(style);
  new MutationObserver(later).observe(root, { attributes: true, attributeFilter: ['data-yellow-outline', 'data-theme', 'style', 'lang', 'dir'] });
  new MutationObserver(later).observe(document.body, { childList: true, subtree: true, characterData: true });
  find();

  /* The open tab of a row is a piece of paper cut by hand, joined to its page, and its name stands on a marker stroke.
     Its place in the row picks the cut, so a tab looks the same on every visit. Tabs down the side get the same
     piece turned on its side. A row that shows as a dropdown is left alone. */
  /* How far a first tab reaches past its page, and a last one that stands on the page's other edge. */
  var HANG = 4;
  /* The least paper between the stroke, its ragged ends included, and the tab's edge. */
  var KEEP = 2;
  /* Top left x, y and top right x, y: how far each corner is off square. A y of 0 is the top of the row, which only
     the tallest cut touches. */
  var CUTS = [[-3.5, 0, -2, 3], [2, 4, 3.5, 1], [-3, 1.5, -1, 4.2], [3, 1, 1.5, 3.4], [-1.5, 4, 3.8, 1]];
  function corners(at) { return CUTS[at % CUTS.length].map(function (v) { return v * share(); }); }
  var rows = [];

  function svg(name, set, into) {
    var e = document.createElementNS('http://www.w3.org/2000/svg', name);
    for (var k in set) e.setAttribute(k, set[k]);
    return into ? into.appendChild(e) : e;
  }
  function isOpen(t) { return t.classList.contains('on') || t.getAttribute('aria-selected') === 'true'; }
  function light(rgb) {
    var c = rgb.map(function (v) { v /= 255; return v <= .04045 ? v / 12.92 : Math.pow((v + .055) / 1.055, 2.4); });
    return .2126 * c[0] + .7152 * c[1] + .0722 * c[2];
  }
  /* The name is dark or white, whichever reads better on the ink, and black where neither reaches 4.5 to 1. */
  function nameOn(color) {
    probe.style.color = '#000'; probe.style.color = color;
    var is = getComputedStyle(probe).color, rgb = is.replace(/^color\(\S+/, '').match(/[\d.]+(e-?\d+)?/g).slice(0, 3).map(function (v) { return is.indexOf('color(') ? +v : v * 255; });
    var a = light(rgb), dark = light([0x24, 0x23, 0x1C]);
    var onDark = (a + .05) / (dark + .05), onWhite = 1.05 / (a + .05);
    return Math.max(onDark, onWhite) < 4.5 ? '#000' : onDark >= onWhite ? '#24231C' : '#fff';
  }

  /* A tab's stroke has short ragged ends, about 8 pixels at any height and less where the name leaves less, so the name
     stands on whole ink. */
  function ends(h, lean, left, right) {
    function most(room) { return Math.max(2.5, Math.min(8, room - 1)); }
    return [Math.min(1, most(left) / (3 + h * .3)), Math.min(1, most(right) / ((4 + h * .55) * 1.15)), lean];
  }

  /* A class is written only when it changes, because every write wakes the observer that calls this. */
  function set(e, name, on) { if (e.classList.contains(name) !== on) e.classList.toggle(name, on); }
  function plain(t) { set(t, 'cut-on', false); [].forEach.call(t.querySelectorAll('.cut'), function (c) { c.remove(); }); }

  function bare(row) {
    row.key = '';
    row.shade.hidden = true;
    set(row.strip, 'cut-row', false);
    set(row.strip, 'cut-side', false);
    ['cut-page', 'cut-l', 'cut-r'].forEach(function (name) { set(row.page, name, false); });
    [].forEach.call(row.strip.children, plain);
  }

  function cut(row) {
    var strip = row.strip, page = row.page, tabs = [].slice.call(strip.children), at = tabs.findIndex(isOpen), tab = tabs[at];
    var css = getComputedStyle(strip);
    var column = css.flexDirection === 'column';
    if (!tab || !strip.offsetWidth || strip.classList.contains('tabs-picked') || !column && css.flexDirection !== 'row') { bare(row); return; }
    if (strip.classList.contains(column ? 'cut-row' : 'cut-side')) bare(row);
    if (column) { cutSide(row, tabs, at, css.direction === 'rtl'); return; }
    set(strip, 'cut-row', true);
    tabs.forEach(function (t) { if (t !== tab) plain(t); });
    set(tab, 'cut-on', true);

    /* Everything is measured in page pixels from the tab's own corner. */
    var s = strip.getBoundingClientRect(), k = s.width / strip.offsetWidth || 1, t = tab.getBoundingClientRect(), p = page.getBoundingClientRect();
    var w = t.width / k, h = (p.top - t.top) / k + 1, l = (p.left - t.left) / k, r = (p.right - t.left) / k, rtl = css.direction === 'rtl';
    var c = corners(at);
    if (rtl) c = [-c[2], c[3], -c[0], c[1]];
    var onLeft = l > -1.5, onRight = r < w + 1.5, x0 = onLeft ? l : 0, x1 = onRight ? r : w;
    if (onLeft) c[0] = -HANG;
    if (onRight) c[2] = HANG;
    set(page, 'cut-page', true);
    set(page, 'cut-l', onLeft);
    set(page, 'cut-r', onRight);

    var words = document.createRange(), old = tab.querySelectorAll('.cut');
    words.selectNodeContents(tab);
    if (old.length) words.setEndBefore(old[0]);
    var b = words.getBoundingClientRect(), look = getComputedStyle(tab), said = words.toString().trim(), ink = look.getPropertyValue('--accent').trim();
    var shadow = /^(.+\)) (-?[\d.]+)px (-?[\d.]+)px ([\d.]+)px/.exec(getComputedStyle(page).boxShadow);
    /* Room for the shadow's blur around the tab, but never past the side of the window, where it would make the page wider. */
    var blur = shadow ? +shadow[4] : 0, room = shadow ? blur * 1.5 + Math.abs(shadow[2]) + 8 : 0;
    var before = Math.max(0, Math.min(room, (t.left + scrollX) / k)), after = Math.max(0, Math.min(room, (root.clientWidth - t.right - scrollX) / k));
    var key = [w, h, l, r, at, before, after, b.left - t.left, b.top - t.top, b.width, said, ink, look.font, rtl, shadow && shadow[0]].join('|');
    if (key === row.key && old.length === 1 && old[0].parentNode === tab && old[0] === row.made) return;
    row.key = key;
    [].forEach.call(old, function (o) { o.remove(); });

    var left = x0 + c[0] + .5, right = x1 + c[2] - .5, edge = [[x0 + .5, h], [left, c[1] + .5], [right, c[3] + .5], [x1 - .5, h]];
    function points(list, dx, dy) { return list.map(function (q) { return (q[0] + dx).toFixed(2) + ',' + (q[1] + dy).toFixed(2); }).join(' '); }
    var made = row.made = document.createElement('i');
    made.className = 'cut';
    made.setAttribute('aria-hidden', 'true');
    /* The paper covers the page's top line under the tab, so the two are one surface. */
    var paper = made.appendChild(document.createElement('i')), foot = h + .6;
    paper.className = 'cut-paper';
    paper.style.width = w + 24 + 'px';
    paper.style.height = h + 24 + 'px';
    paper.style.clipPath = 'polygon(' + [[x0 + 1, foot], [x0 + 1, h - 1], [x0, h - 1], [left - .5, c[1]], [right + .5, c[3]], [x1, h - 1], [x1 - 1, h - 1], [x1 - 1, foot]].map(function (q) {
      return (q[0] + 12).toFixed(2) + 'px ' + (q[1] + 12).toFixed(2) + 'px';
    }).join(',') + ')';
    var art = svg('svg', { width: 1, height: 1 }, made);
    /* The light is at the top left. The lines end on the page's own top line. */
    svg('polyline', { points: points([[edge[0][0], h - 1], edge[1], edge[2]], 0, 0), 'class': 'cut-line cut-lit' }, art);
    svg('polyline', { points: points([edge[2], [edge[3][0], h - 1]], 0, 0), 'class': 'cut-line cut-dim' }, art);
    /* The stroke fills the tab, whatever the length of its name, with a little paper left around it. */
    var high = Math.min(edge[1][1], edge[2][1]) + KEEP, low = h - KEEP;
    function side(foot, head, y) { return head[0] + (foot[0] - head[0]) * (y - head[1]) / (foot[1] - head[1]); }
    var start = Math.max(side(edge[0], edge[1], high), side(edge[0], edge[1], low)) + KEEP;
    var stop = Math.min(side(edge[3], edge[2], high), side(edge[3], edge[2], low)) - KEEP;
    svg('path', { 'class': 'cut-ink', d: stroke(stop - start, low - high, said, 0, start, high, 0,
      ends(low - high, [edge[1][1] + KEEP - high, edge[2][1] + KEEP - high, 0, 0], (b.left - t.left) / k - start, stop - (b.right - t.left) / k)) }, art);
    tab.appendChild(made);
    tab.style.setProperty('--cut-name', look.getPropertyValue('--marker-words').trim() || nameOn(getComputedStyle(art.lastChild).fill));

    /* The tab throws the page's own shadow. It is left out where the page lies, so no shadow falls between the two. */
    row.shade.hidden = !shadow;
    if (!shadow) return;
    var host = row.shade.offsetParent, wide = w + before + after, deep = h + 2 * room, pl = Math.max(0, l + before), pr = Math.min(wide, r + before), pt = h - 1 + room;
    row.shade.replaceChildren();
    row.shade.style.cssText = 'left:0;top:0;width:' + wide + 'px;height:' + deep + 'px';
    row.shade.style.clipPath = 'path(evenodd,"M0 0H' + wide + 'V' + deep + 'H0ZM' + pl + ' ' + pt + 'H' + pr + 'V' + deep + 'H' + pl + 'Z")';
    var spot = row.shade.getBoundingClientRect();
    if (!host) return;
    row.shade.style.left = (t.left - spot.left) / k - before + 'px';
    row.shade.style.top = (t.top - spot.top) / k - room + 'px';
    var cast = svg('svg', { width: wide, height: deep }, row.shade);
    svg('polygon', { points: points(edge, before + +shadow[2], room + +shadow[3]), fill: shadow[1], style: 'filter:blur(' + blur / 2 + 'px)' }, cast);
  }

  /* The tab turned on its side. Everything is measured from the tab's outer edge towards the page and mirrored for right
     to left. The shadow lies inside the tab, because the column stays in view while its page scrolls. */
  function cutSide(row, tabs, at, rtl) {
    var strip = row.strip, tab = tabs[at];
    set(strip, 'cut-side', true);
    tabs.forEach(function (t) { if (t !== tab) plain(t); });
    set(tab, 'cut-on', true);
    var k = strip.getBoundingClientRect().width / strip.offsetWidth || 1, t = tab.getBoundingClientRect(), p = row.page.getBoundingClientRect();
    var w = t.width / k, h = t.height / k, d = (rtl ? t.right - p.right : p.left - t.left) / k + 1, c = corners(at);
    if (!at) c[0] = -HANG;
    var words = document.createRange(), old = tab.querySelectorAll('.cut');
    words.selectNodeContents(tab);
    if (old.length) words.setEndBefore(old[0]);
    var b = words.getBoundingClientRect(), look = getComputedStyle(tab), said = words.toString().trim(), ink = look.getPropertyValue('--accent').trim();
    var shadow = /^(.+\)) (-?[\d.]+)px (-?[\d.]+)px ([\d.]+)px/.exec(getComputedStyle(row.page).boxShadow);
    var blur = shadow ? +shadow[4] : 0, room = shadow ? blur * 1.5 + Math.abs(shadow[2]) + 8 : 0;
    /* Never past the side of the window, where it would make the page wider. */
    var out = Math.max(0, Math.min(room, (rtl ? root.clientWidth - t.right - scrollX : t.left + scrollX) / k));
    var key = ['side', w, h, d, at, out, b.left - t.left, b.top - t.top, b.width, b.height, said, ink, look.font, rtl, shadow && shadow[0]].join('|');
    if (key === row.key && old.length === 1 && old[0] === row.made) return;
    row.key = key;
    [].forEach.call(old, function (o) { o.remove(); });

    var edge = [[d, .5], [c[1] + .5, c[0] + .5], [c[3] + .5, h + c[2] - .5], [d, h - .5]];
    function X(x) { return rtl ? w - x : x; }
    function points(list, dx, dy) { return list.map(function (q) { return (X(q[0]) + dx).toFixed(2) + ',' + (q[1] + dy).toFixed(2); }).join(' '); }
    var made = row.made = document.createElement('i');
    made.className = 'cut';
    made.setAttribute('aria-hidden', 'true');
    if (shadow) {
      var cast = made.appendChild(document.createElement('i')), wide = out + d - 1, deep = h + 2 * room, from = rtl ? w - d + 1 : -out;
      cast.className = 'cut-cast';
      cast.style.cssText = 'left:' + from + 'px;top:' + -room + 'px;width:' + wide + 'px;height:' + deep + 'px';
      svg('polygon', { points: points(edge, +shadow[2] - from, room + +shadow[3]), fill: shadow[1], style: 'filter:blur(' + blur / 2 + 'px)' },
        svg('svg', { width: wide, height: deep }, cast));
    }
    var paper = made.appendChild(document.createElement('i'));
    paper.className = 'cut-paper';
    paper.style.width = w + 24 + 'px';
    paper.style.height = h + 24 + 'px';
    paper.style.clipPath = 'polygon(' + [[d + .6, 1], [d - 1, 1], [d - 1, 0], [c[1], c[0]], [c[3], h + c[2]], [d - 1, h], [d - 1, h - 1], [d + .6, h - 1]].map(function (q) {
      return (X(q[0]) + 12).toFixed(2) + 'px ' + (q[1] + 12).toFixed(2) + 'px';
    }).join(',') + ')';
    var art = svg('svg', { width: 1, height: 1 }, made);
    /* The light is at the top left in both reading directions, so the outer end is dark where the tabs are on the right. */
    var line = [[d - 1, .5], edge[1], edge[2], [d - 1, h - .5]], turn = rtl ? 2 : 3;
    svg('polyline', { points: points(line.slice(0, turn), 0, 0), 'class': 'cut-line cut-lit' }, art);
    svg('polyline', { points: points(line.slice(turn - 1), 0, 0), 'class': 'cut-line cut-dim' }, art);

    /* One stroke fills the tab, also behind a name on two lines. */
    var high = .5 + KEEP, low = h - .5 - KEEP, near = Math.max(edge[1][0], edge[2][0]) + KEEP, far = d - KEEP;
    var lean = [edge[1][1] - .5, 0, edge[2][1] - h + .5, 0];
    if (rtl) lean = [0, lean[0], 0, lean[2]];
    var before = (b.left - t.left) / k - (rtl ? w - far : near), after = (rtl ? w - near : far) - (b.right - t.left) / k;
    svg('path', { 'class': 'cut-ink', d: stroke(far - near, low - high, said, 0, rtl ? w - far : near, high, 0, ends(low - high, lean, before, after)) }, art);
    tab.appendChild(made);
    tab.style.setProperty('--cut-name', look.getPropertyValue('--marker-words').trim() || nameOn(getComputedStyle(art.lastChild).fill));
  }

  function rowsAgain() {
    rows = rows.filter(function (row) {
      if (row.strip.isConnected && row.page.isConnected) return true;
      row.seen.disconnect(); row.sized.disconnect(); row.shade.remove();
      return false;
    });
    [].forEach.call(document.querySelectorAll('.features2 > .tabs, .lin-os'), function (strip) {
      var page = strip.nextElementSibling;
      if (!page || rows.some(function (row) { return row.strip === strip; })) return;
      var row = { strip: strip, page: page, key: '', shade: document.createElement('div') };
      row.shade.className = 'cut-shade';
      row.shade.hidden = true;
      strip.parentNode.classList.add('cut-host');
      strip.parentNode.appendChild(row.shade);
      row.seen = new MutationObserver(function () { cut(row); });
      row.seen.observe(strip, { childList: true, subtree: true, characterData: true, attributes: true, attributeFilter: ['class', 'aria-selected'] });
      row.sized = new ResizeObserver(function () { cut(row); });
      row.sized.observe(strip);
      row.sized.observe(page);
      [].forEach.call(strip.children, function (t) { row.sized.observe(t); });
      rows.push(row);
    });
    rows.forEach(cut);
  }
  var CUT = ':is(.cut-row,.cut-side)>.cut-on';
  style.textContent += '.cut-row:not(.tabs-picked){overflow:visible!important}' +
    'html body .cut-row>*{padding-top:11px!important;padding-bottom:12px!important}' +
    '@media(min-width:766px){html body .cut-row>*{padding-top:10px!important;padding-bottom:11px!important}}' +
    'html body ' + CUT + '{background:none!important;border-color:transparent!important;color:var(--cut-name,#24231C)!important}' +
    'html body ' + CUT + '::before,html body ' + CUT + '::after{content:none!important}' +
    CUT + '{isolation:isolate}' +
    '.cut{position:absolute;left:-1px;top:-1px;width:0;height:0;z-index:-1;pointer-events:none}' +
    /* Its paper is in landing-paper.css, because the grain's picture is found from the folder of the styles. */
    '.cut-paper{position:absolute;left:-12px;top:-12px}' +
    '.cut svg{position:absolute;left:0;top:0;overflow:visible}' +
    '.cut-line{fill:none;stroke-width:1}.cut-lit{stroke:var(--lit)}.cut-dim{stroke:var(--dim)}.cut-ink{fill:var(--marker-ink,var(--accent))}' +
    '.cut-page.cut-l{border-top-left-radius:0!important}.cut-page.cut-r{border-top-right-radius:0!important}' +
    '.cut-host{isolation:isolate}.cut-shade{position:absolute;z-index:-1;overflow:hidden;pointer-events:none}.cut-shade[hidden]{display:none}' +
    '.cut-shade svg{display:block}.cut-cast{position:absolute;overflow:hidden}';
  new MutationObserver(function () { rows.forEach(cut); }).observe(root, { attributes: true });
  new MutationObserver(function () { if ([].some.call(document.querySelectorAll('.features2 > .tabs, .lin-os'), function (s) { return !rows.some(function (row) { return row.strip === s; }); })) rowsAgain(); })
    .observe(document.body, { childList: true, subtree: true });
  addEventListener('resize', function () { rows.forEach(cut); });
  if (document.fonts) document.fonts.ready.then(function () { rows.forEach(cut); });
  rowsAgain();
})();
