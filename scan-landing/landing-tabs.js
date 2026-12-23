/* App-style tabs for the Killer Tools landing sites (family copy, keep every site's file identical).
   Front page (body data-tabs="home"): the hero screenshots crossfade and the feature groups are
   document tabs; both are static markup, this only switches them.
   Subpages (data-tabs="help" | "technical" | "about" | "mcp"): the page markup stays one long column with
   an outline sidebar. This turns the outline's own links into the tab strip, moves each section
   into a panel and drops the sidebar, so a page without JavaScript still reads top to bottom.
   Load it synchronously at the end of body, before the site's i18n script, so tab labels copied
   with their data-i18n keys get translated too. */
(function () {
  var html = document.documentElement, body = document.body;
  var mode = body.getAttribute('data-tabs');
  function done() { html.classList.remove('kp-tabs-pending'); }
  if (!mode) { done(); return; }

  function el(tag, cls) { var e = document.createElement(tag); if (cls) e.className = cls; return e; }
  function kids(parent) { return [].slice.call(parent.children); }

  /* A strip wider than the page gets more-left / more-right while tabs sit past that edge, so the
     CSS can fade it and a phone shows there is more to scroll to.
     The stage also gets last-on while the last tab is open and reaches the stage's right edge (a full
     strip, or a phone strip scrolled to its end), so the corner under it goes square like the first tab's. */
  function fadeEdges() {
    [].forEach.call(document.querySelectorAll('.features2 .tabs'), function (s) {
      var stage = s.parentNode.querySelector('.feature-stage');
      function update() {
        /* Right to left, scrollLeft runs from 0 at the right end down to a negative number at the left. */
        var most = s.scrollWidth - s.clientWidth, rtl = getComputedStyle(s).direction === 'rtl';
        var left = rtl ? most + s.scrollLeft : s.scrollLeft;
        s.classList.toggle('more-left', left > 2);
        s.classList.toggle('more-right', most - left > 2);
        if (!stage) return;
        var all = s.querySelectorAll('.tab'), last = all[all.length - 1], edge = false;
        if (last && last.classList.contains('on')) {
          var t = last.getBoundingClientRect(), b = stage.getBoundingClientRect();
          edge = t.width > 0 && t.right >= b.right - 1;
        }
        stage.classList.toggle('last-on', edge);
      }
      s.addEventListener('scroll', update, { passive: true });
      window.addEventListener('resize', update);
      window.addEventListener('load', update);
      /* A language change rewrites the labels and so the strip's width; picking a tab moves the on class. */
      if (window.MutationObserver) new MutationObserver(update).observe(s, { childList: true, subtree: true, characterData: true, attributes: true, attributeFilter: ['class'] });
      /* Web fonts that land late resize the tabs without a scroll or resize event. */
      if (window.ResizeObserver) { var ro = new ResizeObserver(update); ro.observe(s); [].forEach.call(s.querySelectorAll('.tab'), function (t) { ro.observe(t); }); }
      update();
    });
  }

  if (mode === 'home') {
    try { home(); fadeEdges(); } finally { done(); }
    return;
  }

  function home() {
    /* The tagline's translations carry a line break for the old centered hero; the left-aligned
       hero wraps on its own, so the break becomes a space after every language change. */
    function unbreak() {
      [].forEach.call(document.querySelectorAll('.hero2 .tagline br'), function (br) { br.replaceWith(' '); });
    }
    unbreak();
    document.addEventListener('kpdf-languagechange', unbreak);
    document.addEventListener('languagechange-done', unbreak);
    var tagline = document.querySelector('.hero2 .tagline');
    if (tagline && window.MutationObserver) new MutationObserver(function () { if (tagline.querySelector('br')) unbreak(); }).observe(tagline, { childList: true });

    /* Screenshots crossfade every five seconds; a pill picks one, hovering or focus holds it. */
    var fade = document.querySelector('.shotfade');
    var imgs = fade ? [].slice.call(fade.querySelectorAll('img')) : [];
    var pills = [].slice.call(document.querySelectorAll('.hero2 .feature-tab'));
    var at = 0, timer = null;
    function show(n) {
      imgs[at].classList.remove('on'); pills[at].setAttribute('aria-selected', 'false');
      at = n;
      imgs[at].classList.add('on'); pills[at].setAttribute('aria-selected', 'true');
      mirror();
    }
    /* The frame carries the shown shot's own data attributes, so a page's lightbox can open it. */
    function mirror() {
      ['data-idx', 'data-shot', 'data-shot-key'].forEach(function (a) {
        var v = imgs[at].getAttribute(a);
        if (v !== null) fade.setAttribute(a, v);
      });
    }
    if (imgs.length) mirror();
    function stop() { if (timer) { clearInterval(timer); timer = null; } }
    function start() {
      stop();
      /* Reduced motion still rotates; the CSS drops the fade so the swap is instant. */
      timer = setInterval(function () { show((at + 1) % imgs.length); }, 5000);
    }
    if (imgs.length && imgs.length === pills.length) {
      pills.forEach(function (p, n) { p.addEventListener('click', function () { show(n); start(); }); });
      fade.addEventListener('mouseenter', stop); fade.addEventListener('mouseleave', start);
      fade.addEventListener('focus', stop); fade.addEventListener('blur', start);
      start();
    }

    /* Feature groups: the app's document tabs, with arrow keys like a real tab strip. */
    var tabs = [].slice.call(document.querySelectorAll('.features2 .tab'));
    var panes = [].slice.call(document.querySelectorAll('.features2 .tabpanel'));
    var stage = document.querySelector('.features2 .feature-stage');
    function pickGroup(n, focus) {
      tabs.forEach(function (t, i) {
        var on = i === n;
        t.classList.toggle('on', on); t.setAttribute('aria-selected', on ? 'true' : 'false');
        t.tabIndex = on ? 0 : -1;
        t.classList.toggle('before-on', i === n - 1);
        if (panes[i]) panes[i].classList.toggle('on', on);
      });
      if (stage) stage.classList.toggle('first-on', n === 0);
      if (focus) tabs[n].focus({ preventScroll: true });
    }
    tabs.forEach(function (t, i) {
      t.addEventListener('click', function () { pickGroup(i, false); });
      t.addEventListener('keydown', function (e) {
        var n = tabs.length, k = -1;
        if (e.key === 'ArrowRight') k = (i + 1) % n;
        else if (e.key === 'ArrowLeft') k = (i + n - 1) % n;
        else if (e.key === 'Home') k = 0;
        else if (e.key === 'End') k = n - 1;
        if (k >= 0) { pickGroup(k, true); e.preventDefault(); }
      });
    });
    if (tabs.length) pickGroup(0, false);
  }

  /* The outline's links, in order: { id, label html, data-i18n key }. */
  function outlineItems(topOnly) {
    var nav = document.querySelector('.outline');
    if (!nav) return [];
    return [].slice.call(nav.querySelectorAll('a[href^="#"]')).filter(function (a) {
      return !(topOnly && a.classList.contains('sub'));
    }).map(function (a) {
      return { id: a.getAttribute('href').slice(1), label: a.innerHTML, key: a.getAttribute('data-i18n') };
    });
  }

  /* Wraps the panels in the strip and stage, in place of `anchor`. */
  function build(items, panels, anchor) {
    var wrap = el('section', 'features2'), strip = el('div', 'tabs'), stage = el('div', 'feature-stage');
    strip.setAttribute('role', 'tablist');
    var ids = panels.map(function (p) { return p.getAttribute('data-panel'); });
    items.filter(function (it) { return ids.indexOf(it.id) >= 0; }).forEach(function (it) {
      var b = el('button', 'tab');
      b.type = 'button'; b.setAttribute('role', 'tab'); b.setAttribute('data-target', it.id);
      if (it.key) b.setAttribute('data-i18n', it.key);
      b.innerHTML = it.label;
      strip.appendChild(b);
    });
    anchor.parentNode.insertBefore(wrap, anchor);
    /* Panels follow the outline's order, whatever columns the page laid them out in. */
    var order = items.map(function (it) { return it.id; });
    panels.slice().sort(function (a, b) {
      var x = order.indexOf(a.getAttribute('data-panel')), y = order.indexOf(b.getAttribute('data-panel'));
      return (x < 0 ? 1e6 : x) - (y < 0 ? 1e6 : y);
    }).forEach(function (p) { stage.appendChild(p); });
    wrap.appendChild(strip); wrap.appendChild(stage);
    return wrap;
  }

  /* The sidebar's outline is now the strip, so the sidebar and the classes that reserve it go. */
  function dropSidebar() {
    var aside = document.querySelector('aside.sidebar');
    if (aside) aside.parentNode.removeChild(aside);
    body.classList.remove('compact-sidebar', 'sidebar-first');
    body.classList.add('kp-tabbed');
  }

  var setups = {
    help: function () {
      var inner = document.querySelector('.content-inner');
      var first = inner.querySelector(':scope > h2.help-cat');
      if (!first) return null;
      var panels = [], cur = null, grid = null, node = first;
      while (node) {
        var next = node.nextElementSibling;
        if (node.matches('h2.help-cat')) {
          cur = el('section', 'help-pane'); cur.setAttribute('data-panel', node.id); panels.push(cur);
          cur.appendChild(node);
          grid = null;
          if (node.id !== 'shortcuts') { grid = el('div', 'acc-grid'); cur.appendChild(grid); }
        } else if (cur) {
          (grid && node.matches('.acc-item') ? grid : cur).appendChild(node);
        }
        node = next;
      }
      var anchor = el('div'); inner.appendChild(anchor);
      var wrap = build(outlineItems(false), panels, anchor);
      anchor.parentNode.removeChild(anchor);
      /* A category's topics are listed down the left, and the picked one shows in full. */
      panels.forEach(function (p) {
        var g = p.querySelector(':scope > .acc-grid');
        if (!g) return;
        sideNav(p, kids(g), function (it) { return it.querySelector('.acc-head'); },
          function () { return p.getAttribute('data-panel'); });
      });
      return wrap;
    },

    technical: function () {
      var gridEl = document.querySelector('.tech-grid');
      if (!gridEl) return null;
      var secs = [].slice.call(gridEl.querySelectorAll('.tech-sec'));
      secs.forEach(function (sec) {
        sec.setAttribute('data-panel', sec.id);
        var nodes = kids(sec), h2 = nodes.shift(), lead = el('div', 't-lead'), cards = el('div', 't-grid'), card = null;
        nodes.forEach(function (n) {
          if (n.tagName === 'H3' && n.id) {
            card = el('div', 't-card'); card.setAttribute('data-sub', n.id);
            card.appendChild(n); card.appendChild(el('div', 't-body')); cards.appendChild(card);
          } else if (card) {
            card.lastChild.appendChild(n);
          } else {
            lead.appendChild(n);
          }
        });
        if (lead.children.length) sec.appendChild(lead);
        if (cards.children.length) sec.appendChild(cards);
        sec.insertBefore(h2, sec.firstChild);
        /* The intro is listed under the chapter's own name. */
        sideNav(sec, (lead.parentNode ? [lead] : []).concat(kids(cards)),
          function (p) { return p === lead ? h2 : p.querySelector('h3'); },
          function (p) { return p === lead ? sec.id : p.querySelector('h3').id; });
      });
      var wrap = build(outlineItems(true), secs, gridEl);
      gridEl.parentNode.removeChild(gridEl);
      return wrap;
    },

    about: function () {
      var cards = [].slice.call(document.querySelectorAll('.about-card'));
      if (!cards.length) return null;
      cards.forEach(function (c) { c.setAttribute('data-panel', c.id); });
      return build(outlineItems(false), cards, cards[0]);
    },

    /* KillerMCP: every card of the two-column grid becomes a tab, in the outline's order, and the
       grid goes. The one-paragraph cards would leave tabs nearly empty, so How it works and One
       connection introduce the page above the tabs, and the KillerBench requirement and the
       two-processes note join the Install card beside its steps. Install runs across the page above
       the tabs, the download on the left and the steps on the right, so it stays in view whichever
       tab is picked. */
    mcp: function () {
      var gridEl = document.querySelector('.mcp-page-grid');
      if (!gridEl) return null;
      function card(id) { return gridEl.querySelector('.about-card#' + id); }
      var lead = el('div', 'mcp-lead');
      ['architecture', 'connection'].forEach(function (id) { var c = card(id); if (c) lead.appendChild(c); });
      if (lead.children.length) gridEl.parentNode.insertBefore(lead, gridEl);
      var install = card('install'), steps = install && install.querySelector('.install-steps');
      if (steps) {
        var side = el('div', 'mcp-install-side'), need = card('bench-required'), twice = card('processes');
        steps.parentNode.insertBefore(side, steps);
        if (need) side.appendChild(need);
        side.appendChild(steps);
        if (twice) side.appendChild(twice);
        var main = el('div', 'mcp-install-main');
        [].slice.call(side.parentNode.children).forEach(function (k) {
          if (k !== side && !k.classList.contains('mcp-title-row')) main.appendChild(k);
        });
        side.parentNode.insertBefore(main, side);
      }
      var cards = [].slice.call(gridEl.querySelectorAll('.about-card')).filter(function (c) { return c !== install && !c.parentNode.closest('.about-card'); });
      if (!cards.length) return null;
      cards.forEach(function (c) { c.setAttribute('data-panel', c.id); });
      var wrap = build(outlineItems(false), cards, gridEl);
      if (install) {
        var body = el('div', 'mcp-body');
        wrap.parentNode.insertBefore(body, wrap);
        body.appendChild(install);
        body.appendChild(wrap);
      }
      gridEl.parentNode.removeChild(gridEl);
      return wrap;
    }
  };

  /* A Technical chapter or Help category with more than one part lists its parts down the left, and
     the picked part shows beside the list, one at a time. `host` keeps its first child (the hidden
     heading) and the rest moves beside the list. The buttons copy their headings' data-i18n keys,
     so a language change relabels them too. */
  function sideNav(host, items, labelOf, idOf) {
    if (items.length < 2) return;
    var split = el('div', 't-split'), nav = el('nav', 't-nav'), view = el('div', 't-view');
    var buttons = items.map(function (it) {
      var src = labelOf(it), b = el('button'), key = src.getAttribute('data-i18n');
      b.type = 'button';
      if (key) b.setAttribute('data-i18n', key);
      b.innerHTML = src.innerHTML;
      b.addEventListener('click', function () {
        select(it);
        if (history.replaceState) history.replaceState(null, '', '#' + idOf(it));
      });
      nav.appendChild(b);
      return b;
    });
    while (host.children.length > 1) view.appendChild(host.children[1]);
    split.appendChild(nav); split.appendChild(view); host.appendChild(split);
    function select(it) {
      items.forEach(function (x, n) {
        var on = x === it;
        x.classList.toggle('on', on); buttons[n].classList.toggle('on', on);
        if (on) buttons[n].setAttribute('aria-current', 'true'); else buttons[n].removeAttribute('aria-current');
      });
    }
    host.tSelect = select;
    select(items[0]);
  }

  /* Shows the listed part (Technical intro or subsection, Help topic) that holds a linked element. */
  function openCard(part) {
    for (var h = part && part.parentNode; h; h = h.parentNode) if (h.tSelect) { h.tSelect(part); return; }
  }

  try {
    var wrap = setups[mode] && setups[mode]();
    if (!wrap) return;
    dropSidebar();
    fadeEdges();
    var tabs = [].slice.call(wrap.querySelectorAll('.tabs .tab'));
    var panels = [].slice.call(wrap.querySelectorAll('.feature-stage > [data-panel]'));
    var stage = wrap.querySelector('.feature-stage'), strip = wrap.querySelector('.tabs');

    function mark() {
      tabs.forEach(function (x, n) { x.classList.toggle('before-on', !!tabs[n + 1] && tabs[n + 1].classList.contains('on')); });
      stage.classList.toggle('first-on', tabs[0].classList.contains('on'));
    }
    function pick(id) {
      var hit = null;
      tabs.forEach(function (t) {
        var on = t.getAttribute('data-target') === id;
        t.classList.toggle('on', on); t.setAttribute('aria-selected', on ? 'true' : 'false');
        if (on) hit = t;
      });
      if (!hit) return false;
      panels.forEach(function (p) { p.classList.toggle('on', p.getAttribute('data-panel') === id); });
      mark();
      reveal();
      return true;
    }
    /* Scrolls the strip so the open tab starts 40px in from the edge the strip reads from. */
    function reveal() {
      var on = strip.querySelector('.tab.on');
      if (!on) return;
      var t = on.getBoundingClientRect(), b = strip.getBoundingClientRect(), css = getComputedStyle(strip);
      /* The rects are window pixels and the scroll position is page pixels; landing-scale.css sets how they relate. */
      var scale = parseFloat(css.getPropertyValue('--ui-scale')) || 1;
      strip.scrollLeft += css.direction === 'rtl' ? (t.right - b.right) / scale + 40 : (t.left - b.left) / scale - 40;
    }
    /* The translated labels, the page's direction and the web fonts all arrive after the first pick. */
    if (window.MutationObserver) new MutationObserver(reveal).observe(html, { attributes: true, attributeFilter: ['dir'] });
    if (window.ResizeObserver) { var sized = new ResizeObserver(reveal); tabs.forEach(function (t) { sized.observe(t); }); }
    /* A hash names a tab, or anything inside a panel: pick that panel, open its card, show it. */
    function follow(id, scroll) {
      if (!id) return false;
      if (pick(id)) return true;
      var target = document.getElementById(id);
      var panel = target && target.closest('.feature-stage > [data-panel]');
      if (!panel) return false;
      pick(panel.getAttribute('data-panel'));
      var part = target.closest('.t-lead, .t-card, .acc-item');
      if (part) openCard(part);
      if (scroll) target.scrollIntoView({ block: 'start' });
      return true;
    }
    tabs.forEach(function (t) {
      t.addEventListener('click', function () {
        var id = t.getAttribute('data-target');
        pick(id);
        if (history.replaceState) history.replaceState(null, '', '#' + id);
      });
    });
    window.addEventListener('hashchange', function () { follow(decodeURIComponent(location.hash.slice(1)), true); });
    window.kpTabs = { pick: pick, follow: follow };

    var q = new URLSearchParams(location.search);
    var want = decodeURIComponent((location.hash || '').slice(1)) || q.get('cat');
    if (!follow(want, false)) pick(tabs[0].getAttribute('data-target'));
    /* ?open=N shows the Nth topic of the shown Help tab. */
    var o = q.get('open');
    if (mode === 'help' && o !== null) {
      var shown = wrap.querySelector('.help-pane.on'), its = shown ? shown.querySelectorAll('.acc-item') : [];
      if (its[+o]) openCard(its[+o]);
    }
  } finally {
    done();
  }
})();
