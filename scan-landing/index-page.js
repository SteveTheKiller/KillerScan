(function () {
  // Each selected screenshot's description supplies alt text, a tooltip and the lightbox caption.
  // English captions, and the fallback for any language missing a key. The live text comes from
  // shot_1..shot_N in the shared dictionary (ks-i18n.js) so captions follow the language picker;
  // these are alt/title/aria-label text rather than DOM nodes, so applyLang cannot reach them and
  // the kscan-languagechange event re-applies them instead.
  var descriptionsEn = [
    'The new Trash Polka theme behind the device list, in its Blood red accent, with tabs at the bottom.',
    'Keep Alive in Trash Polka with an Orange accent, its host cards sitting as dark inked bars over the ink.',
    'Network topology in the Cyanotic theme, at 90% app size with the sidebar on the right.',
    'The Services view in the Black theme with a Teal accent, at 110% app size.',
    'A saved History scan showing all its devices in the Blood theme, with the sidebar on the right.',
    'Keyboard shortcuts over the device list in the Ectoplasm theme.',
    'An HTML report of the same scan, opening in its Trash Polka theme.',
    'The built-in terminal in the Dark theme, with the sidebar on the right.',
    'The device list in the Light theme with a Blue accent, at 90% app size.',
    'The device list in the classic 98SE theme.',
    'killerscan /scan /demo in a Command Prompt, printing the device table.'
  ];
  var screenshotFiles = [
    '1.9.6-01-trash-polka-devices.png', '1.9.6-02-trash-polka-keep-alive.png', '1.9.6-03-cyanotic-topology.png',
    '1.9.6-04-black-services.png', '1.9.6-05-blood-history.png', '1.9.6-06-ectoplasm-shortcuts.png',
    '1.9.6-11-html-report.png', '1.9.6-07-dark-terminal.png', '1.9.6-08-light-devices.png', '1.9.6-09-98se-devices.png',
    '1.9.6-10-command-line.png'
  ];
  var MAX = descriptionsEn.length;

  function caption(n) {
    var lang = 'en';
    try { lang = localStorage.getItem('kscan-lang') || 'en'; } catch (e) {}
    var dict = (lang !== 'en' && window.I18N) ? window.I18N[lang] : null;
    var value = dict ? dict['shot_' + n] : null;
    return value != null ? value : descriptionsEn[n - 1];
  }
  var descriptions = [];
  function refreshCaptions() {
    for (var d = 1; d <= MAX; d++) descriptions[d - 1] = caption(d);
  }
  refreshCaptions();
  var sbThumbs = document.getElementById('sbThumbs');
  var empty = sbThumbs.querySelector('.sb-empty');
  var lightbox = document.getElementById('lightbox');
  var lightboxImg = document.getElementById('lightboxImg');
  var lightboxCaption = document.getElementById('lightboxCaption');
  var lastLightboxTrigger = null;
  var loaded = 0;

  function openLightbox(src, description, trigger) {
    lastLightboxTrigger = trigger;
    lightboxImg.src = src;
    lightboxImg.alt = description;
    lightboxImg.title = description;
    lightboxCaption.textContent = description;
    lightbox.setAttribute('aria-hidden', 'false');
    lightbox.classList.add('show');
    lightbox.focus();
  }
  function closeLightbox() {
    if (!lightbox.classList.contains('show')) return;
    lightbox.classList.remove('show');
    lightbox.setAttribute('aria-hidden', 'true');
    if (lastLightboxTrigger) lastLightboxTrigger.focus();
  }
  lightbox.addEventListener('click', closeLightbox);
  document.addEventListener('keydown', function (e) {
    if (e.key === 'Escape' && lightbox.classList.contains('show')) {
      closeLightbox();
      e.preventDefault();
    }
  });

  for (var i = 1; i <= MAX; i++) {
    (function (n) {
      var src = 'screenshots/' + screenshotFiles[n - 1];
      var img = new Image();
      img.onload = function () {
        if (empty) { empty.remove(); empty = null; }
        var b = document.createElement('button');
        var description = descriptions[n - 1];
        img.alt = description; img.title = description;
        b.className = 'sb-thumb'; b.title = description; b.dataset.idx = n;
        b.setAttribute('aria-label', description);
        b.appendChild(img);
        // Read the caption at click time so it is in the current language, not the one that
        // happened to be active when the thumbnail loaded.
        b.addEventListener('click', function () { openLightbox(src, descriptions[n - 1], b); });
        // Insert in numeric order regardless of which image finishes loading first.
        var next = null, kids = sbThumbs.children;
        for (var k = 0; k < kids.length; k++) {
          if (kids[k].dataset && +kids[k].dataset.idx > n) { next = kids[k]; break; }
        }
        sbThumbs.insertBefore(b, next);
        loaded++;
        updateFade();
      };
      img.alt = descriptions[n - 1];
      img.title = descriptions[n - 1];
      img.src = src;
    })(i);
  }

  // Re-caption everything already built when the language changes: the thumbnail buttons, their
  // images, and the lightbox if it happens to be open.
  document.addEventListener('kscan-languagechange', function () {
    refreshCaptions();
    var kids = sbThumbs.children;
    for (var k = 0; k < kids.length; k++) {
      var idx = kids[k].dataset && +kids[k].dataset.idx;
      if (!idx) continue;
      var text = descriptions[idx - 1];
      kids[k].title = text;
      kids[k].setAttribute('aria-label', text);
      var thumbImg = kids[k].querySelector('img');
      if (thumbImg) { thumbImg.alt = text; thumbImg.title = text; }
      if (lightbox.classList.contains('show') && lastLightboxTrigger === kids[k]) {
        lightboxImg.alt = text; lightboxImg.title = text; lightboxCaption.textContent = text;
      }
    }
  });

  // Fade the bottom of the strip while it overflows and isn't scrolled to the last shot,
  // matching the app sidebar (no fade once the last screenshot is in view).
  var fadeTop = document.querySelector('.sb-fade-top');
  var fadeBottom = document.querySelector('.sb-fade-bottom');
  function updateFade() {
    var scrolledDown = sbThumbs.scrollTop > 2;
    var more = sbThumbs.scrollHeight - sbThumbs.clientHeight - sbThumbs.scrollTop > 2;
    if (fadeTop) fadeTop.classList.toggle('on', scrolledDown);
    if (fadeBottom) fadeBottom.classList.toggle('on', more);
  }
  sbThumbs.addEventListener('scroll', updateFade, { passive: true });
  window.addEventListener('resize', updateFade);
  updateFade();
})();
