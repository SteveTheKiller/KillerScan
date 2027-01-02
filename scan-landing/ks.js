/* KillerScan site - shared chrome behavior (theme, accent, language, easter egg).
   Page-specific behavior (screenshot strip, outline scroll-spy) stays inline per page. */
(function () {
  var root = document.documentElement;
  // The highlighter ink of the Light theme, the same file on every site.
  document.head.appendChild(document.createElement('script')).src = new URL('landing-ink.js?v=3', document.currentScript.src).href;
  // The names of the top bar's icons, also the same file on every site.
  document.head.appendChild(document.createElement('script')).src = new URL('landing-bar.js?v=2', document.currentScript.src).href;
  var THEMES = ['dark','light','hc','trashpolka','exposure','bruised','mourning','delirium','sepulchre','decay'];
  // Themes that take an accent. OWN has the ones that each keep their own, stored apart from the others.
  var NEUTRAL = ['dark','light','hc','trashpolka','exposure'];
  // These take one too, but as a whole palette in landing-paper.css, picked by data-bruised, data-mourning, data-delirium and data-sepulchre.
  var PALETTES = ['bruised','mourning','delirium','sepulchre'];
  var PICKED = NEUTRAL.concat(PALETTES);
  var OWN = { trashpolka: { key: 'kscan-tp-accent', first: 'red' }, exposure: { key: 'kscan-ex-accent', first: 'orange' }, bruised: { key: 'kscan-br-accent', first: 'red' }, mourning: { key: 'kscan-mo-accent', first: 'purple' }, delirium: { key: 'kscan-de-accent', first: 'red' }, sepulchre: { key: 'kscan-se-accent', first: 'teal' } };
  // Three of Bruised's colors and Delirium's teal and purple were themes of their own. A visitor who saved one sees that color,
  // and the saved name stays until they pick something.
  var OLD_THEMES = { blood: ['bruised','red'], greed: ['bruised','green'], cyanotic: ['bruised','blue'], malaise: ['delirium','teal'], ectoplasm: ['delirium','purple'] };
  function accentKey(t) { return OWN[t] ? OWN[t].key : 'kscan-accent'; }
  function saveTheme() { try { localStorage.setItem('kscan-theme', root.getAttribute('data-theme')); } catch (e) {} }
  var THEMED = ['decay'];  // fixed-color wordmark art
  // Per-family palette copied from the app: [ Accent (bright: text/links/logo/outlines), SelectionBg (darker fill: solid buttons, selected tab edges) ].
  var ACCENTS = {
    dark:  { red:['#FF7C77','#5E1C1C'], orange:['#E8962C','#F29A28'], yellow:['#EAD900','#F2E500'], green:['#22BB56','#1C5E38'], teal:['#1FB8A8','#1C5E5C'], blue:['#50AEE8','#1C3B5E'], purple:['#C08FE6','#411C5E'], magenta:['#FF6CD1','#F664CB'] },
    light: { red:['#FF6F61','#FF6F61'], orange:['#FF9F33','#FF9F33'], yellow:['#FFE81A','#FFE81A'], green:['#6BE45C','#6BE45C'], teal:['#38DCCB','#38DCCB'], blue:['#5CC4FF','#5CC4FF'], purple:['#BB80FF','#BB80FF'], magenta:['#FF7AD0','#FF7AD0'] },
    hc:    { red:['#FF3131','#FF2929'], orange:['#FF910A','#FF910A'], yellow:['#FFEB00','#FFEB00'], green:['#00FF66','#00FF66'], teal:['#0AFFE7','#0AFFE7'], blue:['#298DFF','#298DFF'], purple:['#C34AFF','#BD37FF'], magenta:['#FF2BBD','#FF2BBD'] },
    // Trash Polka: hover and pressed stay on the base color, like the app.
    trashpolka: { red:['#D7263D','#D7263D'], orange:['#EE7B22','#EE7B22'], yellow:['#EED500','#EED500'], green:['#7A9A3A','#7A9A3A'], teal:['#1E9A96','#1E9A96'], blue:['#3A6FD0','#3A6FD0'], purple:['#8A4CC2','#8A4CC2'], magenta:['#E4588E','#E4588E'] },
    // Exposure: the bright tone is for what is thin, and what is filled is dark, except in yellow. Red and magenta are a little lighter than the app's #E64843 and #EB50A2, for small text.
    exposure: { red:['#F06661','#57070A'], orange:['#F26727','#662108'], yellow:['#EAD900','#B09F00'], green:['#46B855','#0B381A'], teal:['#39BDB8','#053C40'], blue:['#50A2EB','#082852'], purple:['#B770E0','#3C154C'], magenta:['#F068B0','#540A2D'] }
  };
  PALETTES.forEach(function (t) { ACCENTS[t] = ACCENTS.dark; });   // only the names count, landing-paper.css paints these themes' buttons over these
  // SelectionBg (muted accent) for inactive tab/card edges; brightens to accent on hover. Mirrors KillerTools themes.ts.
  var SEL = {
    dark:  { red:'#5E1C1C', orange:'#5E3B16', yellow:'#2A2908', green:'#1C5E38', teal:'#1C5E5C', blue:'#1C3B5E', purple:'#411C5E', magenta:'#2A0D24' },
    light: { red:'#FF6F61', orange:'#FF9F33', yellow:'#FFE81A', green:'#6BE45C', teal:'#38DCCB', blue:'#5CC4FF', purple:'#BB80FF', magenta:'#FF7AD0' },
    hc:    { red:'#380000', orange:'#4E2900', yellow:'#2E2B00', green:'#003314', teal:'#003832', blue:'#0A2C50', purple:'#250038', magenta:'#2E0022' },
    trashpolka: { red:'#4A1218', orange:'#55300E', yellow:'#EED500', green:'#303A1D', teal:'#153A39', blue:'#1D2D4A', purple:'#352346', magenta:'#502636' },
    exposure: { red:'#422021', orange:'#42291F', yellow:'#3B361E', green:'#26412D', teal:'#213F41', blue:'#222F41', purple:'#3B2741', magenta:'#422230' }
  };
  function famFor(t) { return t === 'light' || t === 'hc' || OWN[t] ? t : 'dark'; }
  // Text on an accent fill uses white or near-black, whichever contrasts more with that fill.
  // Three accents are drawn lighter as text, for contrast. Swatches and filled buttons use the app's own color.
  var FILL = { '#FF7C77': '#EA524C', '#FF3131': '#FF2929', '#C34AFF': '#BD37FF',
    '#F06661': '#57070A', '#F26727': '#662108', '#46B855': '#0B381A', '#39BDB8': '#053C40', '#50A2EB': '#082852', '#B770E0': '#3C154C', '#F068B0': '#540A2D' };
  // Exposure's yellow is Dark's too, and only Exposure fills with a darker one.
  function fillOf(hex) { return hex === '#EAD900' && root.getAttribute('data-theme') === 'exposure' ? '#B09F00' : FILL[String(hex).toUpperCase()] || hex; }
  function readableOn(hex) {
    var lum = function (h) { var c = [1, 3, 5].map(function (i) { var v = parseInt(h.substr(i, 2), 16) / 255; return v <= 0.03928 ? v / 12.92 : Math.pow((v + 0.055) / 1.055, 2.4); }); return 0.2126 * c[0] + 0.7152 * c[1] + 0.0722 * c[2]; };
    var l = lum(hex), dark = lum('#1e1f22');
    return (1.05 / (l + 0.05)) >= ((l + 0.05) / (dark + 0.05)) ? '#ffffff' : '#1e1f22';
  }

  var swatches = [].slice.call(document.querySelectorAll('.swatch'));
  var accDots  = [].slice.call(document.querySelectorAll('.acc'));
  var accentSwitch = document.getElementById('accentSwitch');
  var accToggle = document.getElementById('accentToggle');
  var accPop = document.getElementById('accentPop');
  var curAccent = 'orange';

  function buildThemeFlyout() {
    var group = document.querySelector('.topbar .tgrp');
    if (!group || !group.parentNode) return;
    var toggle = document.createElement('button');
    toggle.type = 'button';
    toggle.className = 'theme-toggle';
    toggle.title = 'Theme';
    toggle.setAttribute('aria-label', 'Choose theme');
    toggle.setAttribute('aria-haspopup', 'true');
    toggle.setAttribute('aria-expanded', 'false');
    var preview = document.createElement('span');
    preview.setAttribute('aria-hidden', 'true');
    toggle.appendChild(preview);
    group.parentNode.insertBefore(toggle, group);
    function closeFlyout(focusToggle) {
      group.classList.remove('open');
      toggle.setAttribute('aria-expanded', 'false');
      if (focusToggle) toggle.focus();
    }
    function syncPreview(name) {
      var active = group.querySelector('.swatch[data-theme="' + name + '"]') || group.querySelector('.swatch');
      if (active) { preview.className = active.className; preview.style.cssText = active.style.cssText; }   // the accent stands in the style
      preview.removeAttribute('aria-pressed');
    }
    toggle.addEventListener('click', function (e) {
      e.stopPropagation();
      var opening = !group.classList.contains('open');
      group.classList.toggle('open', opening);
      toggle.setAttribute('aria-expanded', opening ? 'true' : 'false');
    });
    group.addEventListener('click', function (e) {
      var swatch = e.target.closest('.swatch[data-theme]');
      if (!swatch) return;
      syncPreview(swatch.getAttribute('data-theme'));
      closeFlyout(false);
    });
    document.addEventListener('click', function (e) {
      if (!group.contains(e.target) && !toggle.contains(e.target)) closeFlyout(false);
    });
    document.addEventListener('keydown', function (e) {
      if (e.key === 'Escape' && group.classList.contains('open')) closeFlyout(true);
    });
    syncPreview(root.getAttribute('data-theme') || 'dark');
  }
  buildThemeFlyout();

  function localPreviewSetting(name) {
    if (window.location.protocol !== 'file:') return null;
    try { return new URLSearchParams(window.location.search).get(name); } catch (e) { return null; }
  }

  function syncLocalPreviewLinks() {
    if (window.location.protocol !== 'file:') return;
    try {
      var current = new URL(window.location.href);
      current.searchParams.set('theme', root.getAttribute('data-theme'));
      current.searchParams.set('accent', curAccent);
      window.history.replaceState(null, '', current.href);
    } catch (e) {}
    document.querySelectorAll('a[href]').forEach(function (link) {
      var href = link.getAttribute('href');
      if (!href || href.charAt(0) === '#' || /^(?:https?:|mailto:|javascript:)/i.test(href)) return;
      try {
        var target = new URL(href, window.location.href);
        if (target.protocol !== 'file:' || !/\.html$/i.test(target.pathname)) return;
        target.searchParams.set('theme', root.getAttribute('data-theme'));
        target.searchParams.set('accent', curAccent);
        link.href = target.href;
      } catch (e) {}
    });
  }

  function applyAccent(name) {
    var theme = root.getAttribute('data-theme');
    var fam = famFor(theme);
    // Own keys only: 'constructor' or 'toString' from a stored value must not pass as an accent.
    if (!Object.prototype.hasOwnProperty.call(ACCENTS[fam], name)) name = 'green';
    NEUTRAL.forEach(function (neutralTheme) {
      if (accentKey(neutralTheme) !== accentKey(fam)) return;
      var preview = ACCENTS[neutralTheme][name];
      if (preview) document.querySelectorAll('.sw-' + neutralTheme).forEach(function (dot) {
        dot.style.setProperty('--sw-accent', fillOf(preview[0]));
      });
    });
    curAccent = name;
    var pair = ACCENTS[fam][name];
    var neutral = NEUTRAL.indexOf(theme) >= 0;
    if (PALETTES.indexOf(theme) >= 0) root.setAttribute('data-' + theme, name);
    root.toggleAttribute('data-yellow-outline', neutral && fam === 'light');
    if (neutral) {
      root.style.setProperty('--accent', pair[0]);
      root.style.setProperty('--btn', pair[1]);
      root.style.setProperty('--sel', (SEL[fam] && SEL[fam][name]) || pair[1]);
      root.style.setProperty('--btn-text', readableOn(pair[1]));
      root.style.setProperty('--accent-text', readableOn(pair[0]));
      try { localStorage.setItem('kscan-av', pair[0] + '|' + pair[1]); } catch (e) {}
    } else {
      root.style.removeProperty('--accent');
      root.style.removeProperty('--btn');
      root.style.removeProperty('--sel');
      root.style.removeProperty('--btn-text');
      root.style.removeProperty('--accent-text');
    }
    accDots.forEach(function (d) {
      var p = ACCENTS[fam][d.dataset.accent];
      if (p) { d.style.background = fillOf(p[0]); d.style.color = fillOf(p[0]); }
      d.setAttribute('aria-pressed', d.dataset.accent === name ? 'true' : 'false');
    });
    if (accToggle) { accToggle.style.background = fillOf(pair[0]); accToggle.title = uiText('ui_accent'); }
    try { localStorage.setItem(accentKey(fam), name); } catch (e) {}
    if (window.TrashPolka) { if (fam === 'trashpolka') window.TrashPolka.apply(pair[0]); else window.TrashPolka.clear(); }
    if (window.Exposure) { if (fam === 'exposure') window.Exposure.apply(pair[0]); else window.Exposure.clear(); }
    updateLogos();
    syncLocalPreviewLinks();
  }
  function updateLogos() {
    var theme = root.getAttribute('data-theme');
    var file;
    if (THEMED.indexOf(theme) >= 0) {
      // Fixed-color themes carry their own wordmark art, colored with the theme's in-app
      // PrimaryBrush (make-logo-svgs.py --themes).
      file = theme + '.svg';
    } else if (PALETTES.indexOf(theme) >= 0) {
      file = theme + '-' + curAccent + '.svg';
    } else {
      // Trash Polka has no wordmark art of its own yet, so it uses the Black one in its accent. Exposure's has light letters.
      var variant = theme === 'light' || theme === 'exposure' ? theme : (theme === 'hc' || theme === 'trashpolka') ? 'black' : 'dark';
      var color = (NEUTRAL.indexOf(theme) >= 0) ? curAccent : 'orange';
      file = variant + '-' + color + '.svg';
    }
    // The icon and the name are one picture. Only a place without the icon (wm-words) has the name alone.
    var imgs = document.querySelectorAll('img.wm-logo');
    for (var i = 0; i < imgs.length; i++) imgs[i].src = 'brand/killerscan-' + (imgs[i].classList.contains('wm-words') ? 'logo-' : 'whole-') + file;
  }

  function setTheme(name) {
    if (THEMES.indexOf(name) < 0) name = 'dark';
    if (accentKey(name) !== accentKey(root.getAttribute('data-theme'))) {
      var stored = null;
      try { stored = localStorage.getItem(accentKey(name)); } catch (e) {}
      curAccent = stored || (OWN[name] ? OWN[name].first : 'orange');
    }
    root.setAttribute('data-theme', name);
    swatches.forEach(function (s) { s.setAttribute('aria-pressed', s.dataset.theme === name ? 'true' : 'false'); });
    if (accentSwitch) accentSwitch.hidden = PICKED.indexOf(name) < 0;
    applyAccent(curAccent);
  }

  swatches.forEach(function (s) { s.addEventListener('click', function () { setTheme(s.dataset.theme); saveTheme(); if (PICKED.indexOf(s.dataset.theme) >= 0) showAccentBar(); else hideAccentBar(); }); });
  // Right-to-left languages mirror the page: the toolbar's buttons and the content scrollbar move to the left.
  function isRtl() { return root.getAttribute('dir') === 'rtl'; }
  // Build a drop-down accent bar under the toolbar (moves the swatches out of the small header popup).
  var accentBar = null;
  var topbarEl = document.querySelector('.topbar');
  if (topbarEl && accDots.length) {
    accentBar = document.createElement('div');
    accentBar.id = 'accentBar';
    accentBar.className = 'accent-bar';
    accentBar.inert = true;
    accentBar.setAttribute('aria-hidden', 'true');
    if (accToggle) accToggle.setAttribute('aria-controls', accentBar.id);
    var pill = document.createElement('div'); pill.className = 'pill';
    var grip = document.createElement('span'); grip.className = 'grip'; grip.setAttribute('aria-hidden', 'true');
    pill.appendChild(grip);
    var blbl = document.createElement('span'); blbl.className = 'lbl'; blbl.setAttribute('data-i18n', 'accent_label'); blbl.textContent = 'accent:';
    pill.appendChild(blbl);
    accDots.forEach(function (d) { pill.appendChild(d); });
    var bx = document.createElement('button'); bx.className = 'x'; bx.setAttribute('aria-label', 'Close'); bx.innerHTML = '&times;';
    bx.addEventListener('click', hideAccentBar);
    pill.appendChild(bx);
    accentBar.appendChild(pill);
    topbarEl.parentNode.insertBefore(accentBar, topbarEl.nextSibling);
    if (accPop) accPop.remove();

    // Drag the strip sideways by its grip, clamped so it stays inside the content pane (the frame).
    var dragDx = 0, dragging = false, dragged = false, placedRtl = null, dragStartX = 0, dragStartDx = 0;
    function dragClamp(v) {
      var vw = window.innerWidth, pw = pill.offsetWidth, pad = 6, left = 8, right = vw - 8;
      var f = document.querySelector('.content');
      // Extra inset on the scrollbar's side so the pill clears the content scrollbar at its max position.
      if (f) { var fr = f.getBoundingClientRect(); if (fr.width > 0) { left = fr.left + pad + (isRtl() ? 12 : 0); right = fr.right - pad - (isRtl() ? 0 : 12); } }
      var centerLeft = vw / 2 - pw / 2, min = left - centerLeft, max = right - pw - centerLeft;
      if (min > max) return 0;
      return Math.max(min, Math.min(max, v));
    }
    grip.addEventListener('mousedown', function (e) {
      dragging = true; dragStartX = e.clientX; dragStartDx = dragDx;
      document.body.style.userSelect = 'none'; e.preventDefault();
    });
    window.addEventListener('mousemove', function (e) {
      if (!dragging) return;
      dragged = true;
      dragDx = dragClamp(dragStartDx + e.clientX - dragStartX);
      pill.style.transform = 'translateX(' + dragDx + 'px)';
    });
    window.addEventListener('mouseup', function () {
      if (!dragging) return; dragging = false; document.body.style.userSelect = '';
    });
    function dockAccentBar() {
      var contentPane = document.querySelector('.content');
      if (contentPane) accentBar.style.top = Math.round(contentPane.getBoundingClientRect().top) + 'px';
    }
    window.addEventListener('resize', function () { dockAccentBar(); dragDx = dragClamp(dragDx); pill.style.transform = 'translateX(' + dragDx + 'px)'; });
    // Default position: the top corner nearest the theme picker, right, or left in a right-to-left language
    // (still draggable from there). It changes sides with the language, unless the visitor has dragged it.
    function placeAccentBar() {
      if (dragged || placedRtl === isRtl()) return;
      placedRtl = isRtl();
      dragDx = dragClamp(placedRtl ? -1e6 : 1e6);
      pill.style.transform = 'translateX(' + dragDx + 'px)';
    }
    requestAnimationFrame(function () {
      placeAccentBar();
      new MutationObserver(placeAccentBar).observe(root, { attributes: true, attributeFilter: ['dir'] });
    });
  }
  function showAccentBar() { if (accentBar && PICKED.indexOf(root.getAttribute('data-theme')) >= 0) { var contentPane = document.querySelector('.content'); if (contentPane) accentBar.style.top = Math.round(contentPane.getBoundingClientRect().top) + 'px'; accentBar.inert = false; accentBar.setAttribute('aria-hidden', 'false'); accentBar.classList.add('show'); if (accToggle) accToggle.setAttribute('aria-expanded', 'true'); } }
  function hideAccentBar() { if (accentBar) { if (accentBar.contains(document.activeElement) && accToggle) accToggle.focus(); accentBar.inert = true; accentBar.setAttribute('aria-hidden', 'true'); accentBar.classList.remove('show'); if (accToggle) accToggle.setAttribute('aria-expanded', 'false'); } }
  accDots.forEach(function (d) { d.addEventListener('click', function () { applyAccent(d.dataset.accent); saveTheme(); }); });
  if (accToggle) {
    accToggle.addEventListener('click', function (e) { e.stopPropagation(); if (accentBar && accentBar.classList.contains('show')) hideAccentBar(); else showAccentBar(); });
  }
  document.addEventListener('click', function (e) { if (accentBar && accentBar.classList.contains('show') && !e.target.closest('.accent-bar') && !e.target.closest('#accentToggle')) hideAccentBar(); });
  document.addEventListener('keydown', function (e) { if (e.key === 'Escape' && accentBar && accentBar.classList.contains('show')) { hideAccentBar(); e.preventDefault(); } });

  // Localized visible text, accessible names, metadata, and generated controls.
  var I18N = (typeof window !== 'undefined' && window.I18N) ? window.I18N : {};
  var EN = {
    "ui_home": "KillerScan home",
    "ui_theme": "Theme",
    "ui_accent": "Accent color",
    "ui_language": "Language",
    "ui_click_me": "click me",
    "ui_screenshot_expanded": "Expanded KillerScan screenshot",
    "ui_cli_examples": "KillerScan command examples",
    "ui_terminal_examples": "KillerScan terminal command examples",
    "ui_carousel": "carousel",
    "ui_slide": "slide",
    "ui_features": "Product features",
    "ui_previous_feature": "Previous feature",
    "ui_next_feature": "Next feature",
    "ui_choose_feature": "Choose a feature",
    "ui_feature": "Feature",
    "ui_base": "BASE",
    "ui_part_of": "Part of",
    "ui_report_issue": "Report an issue",
    "ui_email": "Email",
    "ui_coffee": "Buy me a coffee",
    "ui_version": "version",
    "ui_released": "released",
    "ui_size": "size",
    "ui_platform": "platform",
    "ui_egg": "No packets were harmed in the scanning of this network.",
    "ui_cmd_wait": "REM Command Prompt: wait, then read %ERRORLEVEL%",
    "ui_ps_wait": "# PowerShell: wait for completion",
    "ui_close": "Close",
    "ui_choose_theme": "Choose theme",
    "ui_theme_dark": "Dark",
    "ui_theme_light": "Light",
    "ui_theme_hc": "Black",
    "ui_theme_98se": "98SE",
    "ui_theme_bruised": "Bruised",
    "ui_theme_decay": "Decay",
    "ui_theme_sepulchre": "Sepulchre",
    "ui_theme_delirium": "Delirium",
    "ui_theme_mourning": "Mourning",
    "ui_theme_trashpolka": "Trash Polka",
    "ui_theme_exposure": "Exposure",
    "ui_accent_red": "Red",
    "ui_accent_orange": "Orange",
    "ui_accent_green": "Green",
    "ui_accent_teal": "Teal",
    "ui_accent_blue": "Blue",
    "ui_accent_purple": "Purple",
    "ui_accent_yellow": "Yellow",
    "ui_accent_magenta": "Magenta"
  };
  EN.ui_store = 'Get KillerScan from the Microsoft Store';
  var currentLang = 'en';
  var translatedAttributes = ['title', 'aria-label', 'aria-roledescription', 'content'];
  function bindLabel(selector, attribute, key) {
    document.querySelectorAll(selector).forEach(function (node) {
      node.setAttribute('data-i18n-' + attribute, key);
    });
  }
  bindLabel('.tb-store', 'title', 'ui_store');
  bindLabel('.tb-home', 'title', 'ui_home');
  bindLabel('.tgrp, .theme-toggle', 'aria-label', 'ui_choose_theme');
  bindLabel('.theme-toggle', 'title', 'ui_theme');
  bindLabel('#accentToggle, #accentPop', 'title', 'ui_accent');
  bindLabel('#accentToggle, #accentPop', 'aria-label', 'ui_accent');
  bindLabel('.lang-switch, #langToggle', 'aria-label', 'ui_language');
  bindLabel('#langToggle', 'title', 'ui_language');
  bindLabel('#verEgg', 'title', 'ui_click_me');
  bindLabel('#lightbox', 'aria-label', 'ui_screenshot_expanded');
  bindLabel('.accent-bar .x', 'aria-label', 'ui_close');
  document.querySelectorAll('.swatch[data-theme]').forEach(function (node) {
    var key = 'ui_theme_' + node.getAttribute('data-theme');
    node.setAttribute('data-i18n-title', key);
    node.setAttribute('data-i18n-aria-label', key);
  });
  document.querySelectorAll('.acc[data-accent]').forEach(function (node) {
    var key = 'ui_accent_' + node.getAttribute('data-accent');
    node.setAttribute('data-i18n-title', key);
    node.setAttribute('data-i18n-aria-label', key);
  });
  document.querySelectorAll('.cli-demo[aria-label]').forEach(function (node) {
    node.setAttribute('data-i18n-aria-label', node.getAttribute('aria-label').indexOf('terminal') >= 0 ? 'ui_terminal_examples' : 'ui_cli_examples');
  });
  document.querySelectorAll('[data-i18n]').forEach(function (node) {
    EN[node.getAttribute('data-i18n')] = node.innerHTML;
  });
  translatedAttributes.forEach(function (attribute) {
    document.querySelectorAll('[data-i18n-' + attribute + ']').forEach(function (node) {
      var key = node.getAttribute('data-i18n-' + attribute);
      if (EN[key] == null) EN[key] = node.getAttribute(attribute);
    });
  });
  function uiText(key) {
    var dict = currentLang === 'en' ? EN : I18N[currentLang];
    return dict && dict[key] != null ? dict[key] : EN[key];
  }
  function translateAttributes() {
    translatedAttributes.forEach(function (attribute) {
      document.querySelectorAll('[data-i18n-' + attribute + ']').forEach(function (node) {
        var value = uiText(node.getAttribute('data-i18n-' + attribute));
        if (value != null) node.setAttribute(attribute, value);
      });
    });
  }
  function translateCarousel() {
    var selectors = [
      ['.feature-carousel', 'aria-roledescription', 'ui_carousel'],
      ['.feature-carousel', 'aria-label', 'ui_features'],
      ['.feature-carousel-arrow:first-child', 'aria-label', 'ui_previous_feature'],
      ['.feature-carousel-arrow:last-child', 'aria-label', 'ui_next_feature'],
      ['.feature-carousel-rail', 'aria-label', 'ui_choose_feature'],
      ['.feature-carousel .feature-card', 'aria-roledescription', 'ui_slide']
    ];
    selectors.forEach(function (item) {
      document.querySelectorAll(item[0]).forEach(function (node) {
        node.setAttribute(item[1], uiText(item[2]));
      });
    });
  }
  function fitDiagramLabels() {
    document.querySelectorAll('svg text[data-i18n-max-width]').forEach(function (node) {
      node.removeAttribute('textLength');
      node.removeAttribute('lengthAdjust');
      var width = Number(node.getAttribute('data-i18n-max-width'));
      var advance = node.getComputedTextLength();
      var bounds = Math.max(advance, node.getBBox().width);
      if (width > 0 && bounds > width) {
        node.setAttribute('textLength', String(advance * width / bounds));
        node.setAttribute('lengthAdjust', 'spacingAndGlyphs');
      }
    });
  }
  var features = document.querySelector('.features');
  if (features) new MutationObserver(translateCarousel).observe(features, { childList: true, subtree: true });
  window.addEventListener('resize', fitDiagramLabels);
  if (document.fonts && document.fonts.ready) document.fonts.ready.then(fitDiagramLabels);
  var LANGS = ['en','cs','es','de','fr','ja','kk','pl','ru','uk','nb','pt','tr','vi','zh','zh-cn','bn','hu','it', 'sl','sv','ko','ar','he','fa','ur','hi','id','nl','th'];
  // These read right to left: the page mirrors, while code, commands and addresses keep their order.
  var RTL_LANGS = ['ar', 'he', 'fa', 'ur'];
  var FLAGS = {
    // Arabic is the language of more than twenty countries, so it gets no one country's flag: its letter ain on green.
    ar: '<svg viewBox="0 0 24 24"><rect width="24" height="24" fill="#007a3d"/><text x="12" y="12.5" text-anchor="middle" dominant-baseline="central" font-family="Segoe UI, Tahoma, sans-serif" font-size="16" fill="#fff">ع</text></svg>',
    he: '<svg viewBox="0 0 24 24"><rect width="24" height="24" fill="#fff"/><rect y="3.5" width="24" height="3" fill="#0038b8"/><rect y="17.5" width="24" height="3" fill="#0038b8"/><path d="M12 8.2 15.3 13.9 8.7 13.9Z M12 15.8 8.7 10.1 15.3 10.1Z" fill="none" stroke="#0038b8" stroke-width="1"/></svg>',
    fa: '<svg viewBox="0 0 24 24"><rect width="24" height="8" fill="#239f40"/><rect y="8" width="24" height="8" fill="#fff"/><rect y="16" width="24" height="8" fill="#da0000"/><path d="M12 9.2v5.6M10.4 9.8a2.4 2.4 0 0 0 0 4.4M13.6 9.8a2.4 2.4 0 0 1 0 4.4" fill="none" stroke="#da0000" stroke-width=".9"/></svg>',
    ur: '<svg viewBox="0 0 24 24"><rect width="24" height="24" fill="#01411c"/><rect width="6" height="24" fill="#fff"/><circle cx="14.6" cy="12.4" r="5" fill="#fff"/><circle cx="16" cy="11.2" r="4.3" fill="#01411c"/><polygon points="18,7.9 18.38,8.97 19.52,9.01 18.62,9.7 18.94,10.79 18,10.15 17.06,10.79 17.38,9.7 16.48,9.01 17.62,8.97" fill="#fff"/></svg>',
    hi: '<svg viewBox="0 0 24 24"><rect width="24" height="8" fill="#ff9933"/><rect y="8" width="24" height="8" fill="#fff"/><rect y="16" width="24" height="8" fill="#138808"/><circle cx="12" cy="12" r="2.8" fill="none" stroke="#000080" stroke-width=".7"/><path d="M12 9.2v5.6M9.2 12h5.6M10 10l4 4M14 10l-4 4" stroke="#000080" stroke-width=".4"/></svg>',
    id: '<svg viewBox="0 0 24 24"><rect width="24" height="12" fill="#ce1126"/><rect y="12" width="24" height="12" fill="#fff"/></svg>',
    nl: '<svg viewBox="0 0 24 24"><rect width="24" height="8" fill="#ae1c28"/><rect y="8" width="24" height="8" fill="#fff"/><rect y="16" width="24" height="8" fill="#21468b"/></svg>',
    th: '<svg viewBox="0 0 24 24"><rect width="24" height="24" fill="#a51931"/><rect y="4" width="24" height="16" fill="#f4f5f8"/><rect y="8" width="24" height="8" fill="#2d2a4a"/></svg>',
    sv: '<svg viewBox="0 0 24 24"><rect width="24" height="24" fill="#006aa7"/><rect x="7" width="4" height="24" fill="#fecc00"/><rect y="10" width="24" height="4" fill="#fecc00"/></svg>',
    // Taegeuk in the middle, a trigram in each corner; solid bars are one rect, broken bars two.
    ko: '<svg viewBox="0 0 24 24"><rect width="24" height="24" fill="#fff"/><g transform="rotate(34 12 12)"><circle cx="12" cy="12" r="5.2" fill="#0047a0"/><path d="M6.8 12a5.2 5.2 0 0 1 10.4 0a2.6 2.6 0 0 0-5.2 0a2.6 2.6 0 0 1-5.2 0Z" fill="#cd2e3a"/></g><g fill="#000"><g transform="translate(4.3 4.3) rotate(-45)"><rect x="-1.8" y="-1.75" width="3.6" height=".7"/><rect x="-1.8" y="-.35" width="3.6" height=".7"/><rect x="-1.8" y="1.05" width="3.6" height=".7"/></g><g transform="translate(4.3 19.7) rotate(45)"><rect x="-1.8" y="-1.75" width="3.6" height=".7"/><rect x="-1.8" y="-.35" width="1.5" height=".7"/><rect x=".3" y="-.35" width="1.5" height=".7"/><rect x="-1.8" y="1.05" width="3.6" height=".7"/></g><g transform="translate(19.7 4.3) rotate(45)"><rect x="-1.8" y="-1.75" width="1.5" height=".7"/><rect x=".3" y="-1.75" width="1.5" height=".7"/><rect x="-1.8" y="-.35" width="3.6" height=".7"/><rect x="-1.8" y="1.05" width="1.5" height=".7"/><rect x=".3" y="1.05" width="1.5" height=".7"/></g><g transform="translate(19.7 19.7) rotate(-45)"><rect x="-1.8" y="-1.75" width="1.5" height=".7"/><rect x=".3" y="-1.75" width="1.5" height=".7"/><rect x="-1.8" y="-.35" width="1.5" height=".7"/><rect x=".3" y="-.35" width="1.5" height=".7"/><rect x="-1.8" y="1.05" width="1.5" height=".7"/><rect x=".3" y="1.05" width="1.5" height=".7"/></g></g></svg>',
    sl: '<svg viewBox="0 0 24 24"><rect width="24" height="8" fill="#fff"/><rect y="8" width="24" height="8" fill="#005da4"/><rect y="16" width="24" height="8" fill="#ed1c24"/><path d="M4 4h7v6c0 3-3.5 5-3.5 5S4 13 4 10Z" fill="#005da4" stroke="#ed1c24" stroke-width=".5"/><path d="m5 10 1.5-2 1 1 1-1 1.5 2v1H5Z" fill="#fff"/></svg>',
    en: '<svg viewBox="0 0 24 24"><rect width="24" height="24" fill="#fff"/><g fill="#b22234"><rect width="24" height="1.85"/><rect y="3.7" width="24" height="1.85"/><rect y="7.4" width="24" height="1.85"/><rect y="11.1" width="24" height="1.85"/><rect y="14.8" width="24" height="1.85"/><rect y="18.5" width="24" height="1.85"/><rect y="22.2" width="24" height="1.8"/></g><rect width="11" height="12.95" fill="#3c3b6e"/></svg>',
    cs: '<svg viewBox="0 0 24 24"><rect width="24" height="12" fill="#fff"/><rect y="12" width="24" height="12" fill="#d7141a"/><polygon points="0,0 12,12 0,24" fill="#11457e"/></svg>',
    es: '<svg viewBox="0 0 24 24"><rect width="24" height="24" fill="#c60b1e"/><rect y="6" width="24" height="12" fill="#ffc400"/></svg>',
    de: '<svg viewBox="0 0 24 24"><rect width="24" height="8" fill="#000"/><rect y="8" width="24" height="8" fill="#dd0000"/><rect y="16" width="24" height="8" fill="#ffce00"/></svg>',
    fr: '<svg viewBox="0 0 24 24"><rect width="8" height="24" fill="#0055a4"/><rect x="8" width="8" height="24" fill="#fff"/><rect x="16" width="8" height="24" fill="#ef4135"/></svg>',
    ja: '<svg viewBox="0 0 24 24"><rect width="24" height="24" fill="#fff"/><circle cx="12" cy="12" r="7" fill="#bc002d"/></svg>',
    kk: '<svg viewBox="0 0 24 24"><rect width="24" height="24" fill="#00afca"/><circle cx="12" cy="12" r="4.5" fill="#f6d34a"/><g stroke="#f6d34a" stroke-width="1"><path d="M12 3v3M12 18v3M3 12h3M18 12h3M5.6 5.6l2.1 2.1M16.3 16.3l2.1 2.1M18.4 5.6l-2.1 2.1M7.7 16.3l-2.1 2.1"/></g></svg>',
    pl: '<svg viewBox="0 0 24 24"><rect width="24" height="12" fill="#fff"/><rect y="12" width="24" height="12" fill="#dc143c"/></svg>',
    ru: '<svg viewBox="0 0 24 24"><rect width="24" height="8" fill="#fff"/><rect y="8" width="24" height="8" fill="#0039a6"/><rect y="16" width="24" height="8" fill="#d52b1e"/></svg>',
    uk: '<svg viewBox="0 0 24 24"><rect width="24" height="12" fill="#0057b7"/><rect y="12" width="24" height="12" fill="#ffd700"/></svg>',
    nb: '<svg viewBox="0 0 24 24"><rect width="24" height="24" fill="#ba0c2f"/><rect x="6" width="6" height="24" fill="#fff"/><rect y="9" width="24" height="6" fill="#fff"/><rect x="7.5" width="3" height="24" fill="#00205b"/><rect y="10.5" width="24" height="3" fill="#00205b"/></svg>',
    pt: '<svg viewBox="0 0 24 24"><rect width="24" height="24" fill="#009c3b"/><polygon points="12,3.5 21.5,12 12,20.5 2.5,12" fill="#ffdf00"/><circle cx="12" cy="12" r="4.6" fill="#002776"/></svg>',
    tr: '<svg viewBox="0 0 24 24"><rect width="24" height="24" fill="#e30a17"/><circle cx="9.5" cy="12" r="5" fill="#fff"/><circle cx="11" cy="12" r="4" fill="#e30a17"/><polygon points="15.5,9.4 16.12,11.15 17.97,11.2 16.5,12.32 17.03,14.1 15.5,13.05 13.97,14.1 14.5,12.32 13.03,11.2 14.88,11.15" fill="#fff"/></svg>',
    vi: '<svg viewBox="0 0 24 24"><rect width="24" height="24" fill="#da251d"/><polygon points="12,4.5 13.76,9.93 19.47,9.93 14.86,13.28 16.62,18.72 12,15.36 7.38,18.72 9.14,13.28 4.53,9.93 10.24,9.93" fill="#ff0"/></svg>',
    zh: '<svg viewBox="0 0 24 24"><rect width="24" height="24" fill="#fe0000"/><rect width="12" height="12" fill="#000095"/><polygon points="6,3 7.2,6.6 11,6.6 7.9,8.8 9.1,12.4 6,10.2 2.9,12.4 4.1,8.8 1,6.6 4.8,6.6" fill="#fff"/></svg>',
    'zh-cn': '<svg viewBox="0 0 24 24"><rect width="24" height="24" fill="#de2910"/><polygon points="4,3 4.9,5.6 7.6,5.6 5.4,7.3 6.2,9.9 4,8.3 1.8,9.9 2.6,7.3 0.4,5.6 3.1,5.6" fill="#ffde00"/></svg>',
    bn: '<svg viewBox="0 0 24 24"><rect width="24" height="24" fill="#006a4e"/><circle cx="10.5" cy="12" r="6" fill="#f42a41"/></svg>',
    hu: '<svg viewBox="0 0 24 24"><rect width="24" height="8" fill="#ce2939"/><rect y="8" width="24" height="8" fill="#fff"/><rect y="16" width="24" height="8" fill="#477050"/></svg>',
    it: '<svg viewBox="0 0 24 24"><rect width="8" height="24" fill="#009246"/><rect x="8" width="8" height="24" fill="#fff"/><rect x="16" width="8" height="24" fill="#ce2b37"/></svg>'
  };
  // Each menu row leads with the same round flag the toggle shows and ends with the locale
  // tag, matching killertools.net. Keys are lowercase: zh is Traditional, zh-cn Simplified.
  var LANG_CODES = { en: 'en-US', bn: 'bn-BD', cs: 'cs-CZ', de: 'de-DE', es: 'es-ES', fr: 'fr-FR', hu: 'hu-HU', it: 'it-IT', ja: 'ja-JP', kk: 'kk-KZ', ko: 'ko-KR', nb: 'nb-NO', pl: 'pl-PL', pt: 'pt-BR', ru: 'ru-RU', sl: 'sl-SI', sv: 'sv-SE', tr: 'tr-TR', uk: 'uk-UA', vi: 'vi-VN', zh: 'zh-TW', 'zh-tw': 'zh-TW', 'zh-cn': 'zh-CN', ar: 'ar', he: 'he-IL', fa: 'fa-IR', ur: 'ur-PK', hi: 'hi-IN', id: 'id-ID', nl: 'nl-NL', th: 'th-TH' };
  [].forEach.call(document.querySelectorAll('.lang-item[data-lang]'), function (b) {
    var f = FLAGS[b.dataset.lang];
    if (f && !b.querySelector('.lang-flag')) b.insertAdjacentHTML('afterbegin', '<span class="lang-flag" aria-hidden="true">' + f + '</span>');
    var c = LANG_CODES[String(b.getAttribute('data-lang')).toLowerCase()];
    if (c && !b.querySelector('.lang-code')) b.insertAdjacentHTML('beforeend', '<span class="lang-code">' + c + '</span>');
  });
  // The language menu matches killertools.net row for row: the same native names in the
  // same order (English first, then by locale code). The one in use is a selected piece.
  var LANG_NAMES = { en: 'English', bn: 'বাংলা', cs: 'Čeština', de: 'Deutsch', es: 'Español', fr: 'Français', hu: 'Magyar', it: 'Italiano', ja: '日本語', kk: 'Қазақша', ko: '한국어', nb: 'Norsk', pl: 'Polski', pt: 'Português', ru: 'Русский', sl: 'Slovenščina', sv: 'Svenska', tr: 'Türkçe', uk: 'Українська', vi: 'Tiếng Việt', 'zh-cn': '简体中文', zh: '繁體中文', 'zh-tw': '繁體中文', ar: 'العربية', he: 'עברית', fa: 'فارسی', ur: 'اردو', hi: 'हिन्दी', id: 'Bahasa Indonesia', nl: 'Nederlands', th: 'ไทย' };
  var LANG_ORDER = ['en', 'ar', 'bn', 'cs', 'de', 'es', 'fa', 'fr', 'he', 'hi', 'hu', 'id', 'it', 'ja', 'kk', 'ko', 'nb', 'nl', 'pl', 'pt', 'ru', 'sl', 'sv', 'th', 'tr','uk', 'ur', 'vi', 'zh-cn', 'zh', 'zh-tw'];
  (function () {
    var menu = document.getElementById('langMenu');
    if (!menu) return;
    var key = function (b) { return String(b.getAttribute('data-lang')).toLowerCase(); };
    var rows = [].slice.call(menu.querySelectorAll('.lang-item[data-lang]'));
    rows.forEach(function (b) {
      var name = LANG_NAMES[key(b)];
      if (!name || b.querySelector('.lang-name')) return;
      [].slice.call(b.childNodes).forEach(function (n) { if (n.nodeType === 3) b.removeChild(n); });
      var span = document.createElement('span');
      span.className = 'lang-name';
      span.textContent = name;
      var flag = b.querySelector('.lang-flag');
      b.insertBefore(span, flag ? flag.nextSibling : b.firstChild);
    });
    rows.sort(function (a, b) { return LANG_ORDER.indexOf(key(a)) - LANG_ORDER.indexOf(key(b)); });
    rows.forEach(function (b) { menu.appendChild(b); });
  })();
  var langItems = [].slice.call(document.querySelectorAll('.lang-item'));
  var langToggle = document.getElementById('langToggle');
  var langMenu = document.getElementById('langMenu');

  function applyLang(lang) {
    if (LANGS.indexOf(lang) < 0) lang = 'en';
    currentLang = lang;
    root.setAttribute('lang', lang === 'zh' ? 'zh-Hant' : (lang === 'zh-cn' ? 'zh-Hans' : lang));
    root.setAttribute('dir', RTL_LANGS.indexOf(lang) >= 0 ? 'rtl' : 'ltr');
    var dict = (lang === 'en') ? EN : (I18N[lang] || {});
    document.querySelectorAll('[data-i18n]').forEach(function (n) {
      var k = n.getAttribute('data-i18n');
      n.innerHTML = (dict && dict[k] != null) ? dict[k] : EN[k];
    });
    translateAttributes();
    translateCarousel();
    fitDiagramLabels();
    langItems.forEach(function (b) { b.setAttribute('aria-pressed', b.dataset.lang === lang ? 'true' : 'false'); });
    if (langToggle) langToggle.innerHTML = FLAGS[lang] || FLAGS.en;
    try { localStorage.setItem('kscan-lang', lang); } catch (e) {}
    // For text that is not in the DOM as a data-i18n node - the screenshot captions, which live
    // in a script array and are used as alt/title/aria-label - so those follow the language too.
    document.dispatchEvent(new CustomEvent('kscan-languagechange', { detail: { lang: lang } }));
  }
  // Like the theme flyout and the More menu: Escape closes it, and closing from the keyboard or
  // by choosing a language puts focus back on the toggle instead of on a now-hidden button.
  function closeLangMenu(refocus) {
    if (!langMenu) return;
    var hadFocus = langMenu.contains(document.activeElement);
    langMenu.hidden = true;
    langToggle.setAttribute('aria-expanded', 'false');
    if (refocus || hadFocus) langToggle.focus();
  }
  if (langToggle && langMenu) {
    langToggle.addEventListener('click', function (e) {
      e.stopPropagation();
      var willOpen = langMenu.hidden;
      langMenu.hidden = !willOpen;
      langToggle.setAttribute('aria-expanded', willOpen ? 'true' : 'false');
    });
    langItems.forEach(function (b) { b.addEventListener('click', function () { applyLang(b.dataset.lang); closeLangMenu(true); }); });
    document.addEventListener('click', function (e) { if (!langMenu.hidden && !e.target.closest('.lang-switch')) closeLangMenu(false); });
    document.addEventListener('keydown', function (e) {
      if (e.key === 'Escape' && !langMenu.hidden) closeLangMenu(true);
    });
  }

  // ---- Easter egg: click the version number ----
  var verEgg = document.getElementById('verEgg');
  var eggToast = document.getElementById('eggToast');
  if (verEgg) verEgg.addEventListener('click', function () {
    for (var i = 0; i < 18; i++) {
      var d = document.createElement('span');
      d.className = 'drip';
      d.style.left = (Math.random() * 100) + 'vw';
      d.style.height = (18 + Math.random() * 64) + 'px';
      d.style.opacity = (0.6 + Math.random() * 0.4).toFixed(2);
      var dur = 1.1 + Math.random() * 1.6;
      d.style.animation = 'dripfall ' + dur + 's linear forwards';
      d.style.animationDelay = (Math.random() * 0.5) + 's';
      document.body.appendChild(d);
      (function (el) { setTimeout(function () { el.remove(); }, (dur + 0.8) * 1000); })(d);
    }
    if (eggToast) {
      eggToast.textContent = uiText('ui_egg');
      eggToast.classList.add('show');
      clearTimeout(verEgg._t);
      verEgg._t = setTimeout(function () { eggToast.classList.remove('show'); }, 2800);
    }
  });

  // ---- Init ----
  var savedTheme = localPreviewSetting('theme'), savedAccent = localPreviewSetting('accent'), savedLang = 'en';
  try {
    savedTheme  = savedTheme || localStorage.getItem('kscan-theme');
    savedAccent = savedAccent || localStorage.getItem('kscan-accent');
    savedLang   = localStorage.getItem('kscan-lang')   || savedLang;
  } catch (e) {}
  savedTheme = savedTheme || 'hc';
  if (Object.prototype.hasOwnProperty.call(OLD_THEMES, savedTheme)) {
    savedAccent = OLD_THEMES[savedTheme][1];
    savedTheme = OLD_THEMES[savedTheme][0];
  } else if (OWN[savedTheme] &&!localPreviewSetting('accent')) {
    try { savedAccent = localStorage.getItem(accentKey(savedTheme)); } catch (e) { savedAccent = null; }
    savedAccent = savedAccent || OWN[savedTheme].first;
  }
  savedAccent = savedAccent || 'orange';
  curAccent = savedAccent;
  setTheme(savedTheme);
  applyLang(savedLang);
})();
/* Top bar fit: the bar never wraps. When it runs out of room, the navigation links move into a More
   menu from the end, then the Download button drops its label, and last the icons after it join the
   menu from the end. Android's goes only after everything has moved closer together, and the Store's is the
   last one to leave. Re-measured on resize, font load and language changes. */
(function () {
  var bar = document.querySelector('.topbar');
  if (!bar || !window.MutationObserver) return;
  var nav = bar.querySelector('.tb-nav');
  var more = document.createElement('div');
  more.className = 'tb-more';
  more.hidden = true;
  var btn = document.createElement('button');
  btn.type = 'button';
  btn.className = 'tb-more-toggle';
  btn.setAttribute('aria-haspopup', 'true');
  btn.setAttribute('aria-expanded', 'false');
  // The button is built after the first language pass, so it names itself from the dictionary
  // now and again on every language change.
  function labelMore(lang) {
    var dict = lang && lang !== 'en' && window.I18N ? window.I18N[lang] : null;
    btn.setAttribute('aria-label', dict && dict.ui_more ? dict.ui_more : 'More');
  }
  var moreLang = 'en';
  try { moreLang = localStorage.getItem('kscan-lang') || 'en'; } catch (e) {}
  labelMore(moreLang);
  document.addEventListener('kscan-languagechange', function (e) { labelMore(e.detail && e.detail.lang); });
  btn.innerHTML = '<svg viewBox="0 0 24 24" aria-hidden="true"><circle cx="5" cy="12" r="2"/><circle cx="12" cy="12" r="2"/><circle cx="19" cy="12" r="2"/></svg>';
  var menu = document.createElement('div');
  menu.className = 'lang-menu tb-more-menu';
  menu.hidden = true;
  more.appendChild(btn);
  more.appendChild(menu);
  if (nav && nav.parentNode === bar) bar.insertBefore(more, nav.nextSibling); else bar.appendChild(more);

  function mark(el) {
    if (!el) return null;
    var m = document.createComment('tb-slot');
    el.parentNode.insertBefore(m, el.nextSibling);
    return { el: el, slot: m };
  }
  var links = nav ? [].slice.call(nav.children).map(mark) : [];
  var extras = [].slice.call(bar.querySelectorAll('.tb-store, .tb-linux, .tb-android, .tb-mcp-link')).filter(function (e) { return e.parentNode === bar; }).map(mark);
  // The Store button is the last to leave the bar, and on a phone Android's icon the last before it.
  function named(name) { return extras.filter(function (m) { return m.el.classList.contains(name); })[0]; }
  var android = named('tb-android'), store = named('tb-store');
  var all = links.concat(extras);
  var busy = false;

  // The items are measured against the bar's own padding. A bar that is too full spills over on both sides
  // on a phone, and scrollWidth counts only one of them and, in Chrome, none of the padding.
  function over() {
    var box = bar.getBoundingClientRect(), style = getComputedStyle(bar), scale = box.width / bar.offsetWidth || 1;
    var left = box.left + parseFloat(style.paddingLeft) * scale - 1, right = box.right - parseFloat(style.paddingRight) * scale + 1;
    return [].some.call(bar.children, function (c) {
      var r = c.getBoundingClientRect();
      // An open menu hangs under the bar and takes no room in it.
      return r.width > 0 && (r.left < left || r.right > right) && getComputedStyle(c).position !== 'absolute';
    });
  }
  function close() { menu.hidden = true; btn.setAttribute('aria-expanded', 'false'); }
  function fit() {
    busy = true;
    close();
    all.forEach(function (m) { m.slot.parentNode.insertBefore(m.el, m.slot); });
    bar.classList.remove('tb-dl-icon', 'tb-tight');
    more.hidden = true;
    if (over()) {
      more.hidden = false;
      for (var i = links.length - 1; i >= 0 && over(); i--) menu.insertBefore(links[i].el, menu.firstChild);
      if (over()) bar.classList.add('tb-dl-icon');
      for (var j = extras.length - 1; j >= 0 && over(); j--) if (extras[j] !== android && extras[j] !== store) menu.appendChild(extras[j].el);
      if (over()) bar.classList.add('tb-tight');
      if (android && over()) menu.appendChild(android.el);
      if (store && over()) menu.appendChild(store.el);
      extras.forEach(function (m) { if (m.el.parentNode === menu) menu.appendChild(m.el); });
      if (!menu.children.length) more.hidden = true;
    }
    observer.takeRecords();
    busy = false;
  }
  var queued = false;
  function queue() {
    if (queued) return;
    queued = true;
    requestAnimationFrame(function () { queued = false; fit(); });
  }
  var observer = new MutationObserver(function () { if (!busy) queue(); });
  observer.observe(bar, { subtree: true, childList: true, characterData: true });
  window.addEventListener('resize', queue);
  // Logos, flags and fonts change widths without a DOM change, so watch every item's size too.
  if (window.ResizeObserver) {
    // What is in the More menu gets its size when the menu opens, and measuring again would close it.
    var sizes = new ResizeObserver(function (seen) { if (!busy && seen.some(function (s) { return !menu.contains(s.target); })) queue(); });
    sizes.observe(bar);
    [].forEach.call(bar.children, function (c) { sizes.observe(c); });
  }
  window.addEventListener('load', queue);
  if (document.fonts && document.fonts.ready) document.fonts.ready.then(queue);
  btn.addEventListener('click', function (e) {
    e.stopPropagation();
    var open = menu.hidden;
    menu.hidden = !open;
    btn.setAttribute('aria-expanded', open ? 'true' : 'false');
  });
  document.addEventListener('click', function (e) { if (!menu.hidden && !more.contains(e.target)) close(); });
  document.addEventListener('keydown', function (e) { if (e.key === 'Escape' && !menu.hidden) { close(); btn.focus(); } });
  fit();
})();
/* Film Grain: the same switch as the app's theme menu and KillerTools, on the family Alt+Shift+G chord.
   On by default; off sets data-grain="off", which empties --grain on every grained surface. */
(function () {
  'use strict';
  var root = document.documentElement;
  var KEY = 'film-grain';
  var LABELS = {
    en: 'Film Grain', bn: 'ফিল্ম গ্রেইন', cs: 'Filmové zrno', de: 'Filmkorn', es: 'Grano de película',
    fr: 'Grain de film', hu: 'Filmszemcse', it: 'Grana pellicola', ja: 'フィルムグレイン',
    kk: 'Пленка түйіршігі', nb: 'Filmkorn', no: 'Filmkorn', pl: 'Ziarno filmowe', pt: 'Granulação de filme',
    ru: 'Зернистость плёнки', sl: 'Filmska zrnatost', tr: 'Film greni', uk: 'Зернистість плівки',
    vi: 'Hạt phim', sv: 'Filmkorn', ko: '필름 그레인', 'zh-hant': '底片顆粒', 'zh-hans': '胶片颗粒',
    ar: 'حبيبات الفيلم', he: 'גרגר פילם', fa: 'دانه فیلم', ur: 'فلمی دانے', hi: 'फ़िल्म ग्रेन', id: 'Butiran Film',
    nl: 'Filmkorrel', th: 'เกรนฟิล์ม'
  };
  var box = null, text = null;
  function apply(on) {
    root.setAttribute('data-grain', on ? 'on' : 'off');
    if (box) box.checked = on;
  }
  function set(on) {
    apply(on);
    try { localStorage.setItem(KEY, on ? 'on' : 'off'); } catch (e) {}
  }
  function label() {
    var lang = (root.getAttribute('lang') || 'en').toLowerCase();
    if (lang.indexOf('zh') === 0) lang = /hant|tw|hk/.test(lang) ? 'zh-hant' : 'zh-hans';
    else lang = lang.split('-')[0];
    return LABELS[lang] || LABELS.en;
  }
  function localize() {
    if (!text) return;
    text.textContent = label();
    text.parentNode.title = label() + ' (Alt+Shift+G)';
  }
  var saved = 'on';
  try { saved = localStorage.getItem(KEY) || 'on'; } catch (e) {}
  apply(saved !== 'off');

  var group = document.querySelector('.topbar .tgrp');
  if (group) {
    var sep = document.createElement('div');
    sep.className = 'tgrp-sep';
    sep.setAttribute('aria-hidden', 'true');
    var row = document.createElement('label');
    row.className = 'tgrp-grain';
    box = document.createElement('input');
    box.type = 'checkbox';
    box.checked = saved !== 'off';
    box.addEventListener('change', function () { set(box.checked); });
    text = document.createElement('span');
    row.appendChild(box);
    row.appendChild(text);
    group.appendChild(sep);
    group.appendChild(row);
    localize();
    new MutationObserver(localize).observe(root, { attributes: true, attributeFilter: ['lang'] });
  }
  document.addEventListener('keydown', function (e) {
    if (e.altKey && e.shiftKey && !e.ctrlKey && !e.metaKey && e.code === 'KeyG') {
      e.preventDefault();
      if (!e.repeat) set(root.getAttribute('data-grain') === 'off');
    }
  });
})();
