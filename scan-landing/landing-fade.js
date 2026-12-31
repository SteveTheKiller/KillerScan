/* The page fades out toward the lower edge of its pane and comes up out of the fade as you scroll (family
   copy, keep every site's file identical). Load it at the end of body, on every page with a .content pane.
   The fade is a strip of the pane's own background, grain and Trash Polka ink included, laid over the lower
   edge, so the pane, its corners and its scrollbar stay as they are and scrolling repaints nothing. It gets
   shorter over the last stretch and is gone at the end of the page. Without this script there is no fade, and
   none for somebody who has asked for less motion. */
(function () {
  var pane = document.querySelector('.content'), scroller = pane && pane.querySelector('.content-scroll');
  if (!scroller) return;
  /* Phones scroll the whole window instead of the pane, and an iPhone can't hold a background still there,
     so Trash Polka's ink would show a seam. */
  var css = document.createElement('style');
  css.textContent =
    '.content.fades::after { content: ""; position: absolute; z-index: 20; bottom: 0; inset-inline: 0 var(--fade-bar, 0px); height: var(--fade, 0px); pointer-events: none;' +
    ' background: inherit; border: 0; border-radius: 0; box-shadow: none; animation: none;' +
    ' -webkit-mask-image: linear-gradient(to top, #000, rgba(0, 0, 0, .74) 25%, rgba(0, 0, 0, .4) 52%, rgba(0, 0, 0, .13) 78%, transparent); mask-image: linear-gradient(to top, #000, rgba(0, 0, 0, .74) 25%, rgba(0, 0, 0, .4) 52%, rgba(0, 0, 0, .13) 78%, transparent); }' +
    '.content.fades .content-scroll { scroll-padding-bottom: 117px; }' +
    '@media (max-width: 765px) { html:has(.content.fades) { scroll-padding-bottom: 110px; }' +
    ' .content.fades::after { display: block; position: sticky; inset-inline: auto; margin-top: calc(-1 * var(--fade, 0px)); }' +
    ' @supports (-webkit-touch-callout: none) { html[data-theme="trashpolka"] .content.fades::after { display: none; } } }' +
    '@media print, (forced-colors: active), (prefers-reduced-motion: reduce) { .content.fades::after { display: none; } }';
  document.head.appendChild(css);

  var phone = window.matchMedia('(max-width: 765px)'), tall = -1, bar = -1, asked = false;
  function measure() {
    asked = false;
    var left, full = phone.matches ? 90 : 108;
    if (phone.matches) left = pane.getBoundingClientRect().bottom - window.innerHeight;
    else left = scroller.scrollHeight - scroller.clientHeight - scroller.scrollTop;
    /* Half a pixel can be left over at the very end. */
    var now = left < 1.5 ? 0 : Math.min(full, Math.round(left)), wide = phone.matches ? 0 : scroller.offsetWidth - scroller.clientWidth;
    if (now !== tall) { tall = now; pane.style.setProperty('--fade', now + 'px'); }
    if (wide !== bar) { bar = wide; pane.style.setProperty('--fade-bar', wide + 'px'); }
  }
  function ask() { if (!asked) { asked = true; requestAnimationFrame(measure); } }
  scroller.addEventListener('scroll', ask, { passive: true });
  window.addEventListener('scroll', ask, { passive: true });
  window.addEventListener('resize', ask);
  /* Tab brings what it reaches up out of the fade. Firefox leaves a half visible picture where it is. */
  scroller.addEventListener('focusin', function (e) {
    if (e.target !== scroller && e.target.matches(':focus-visible')) requestAnimationFrame(function () { e.target.scrollIntoView({ block: 'nearest' }); });
  });
  /* Another tab, language or opened topic changes how much is left to scroll. */
  var sized = new ResizeObserver(ask);
  sized.observe(scroller);
  [].forEach.call(scroller.children, function (part) { sized.observe(part); });
  measure();
  pane.classList.add('fades');
}());
/* A table too wide for a phone fades out at the side where there is more of it. */
(function () {
  var tables = document.querySelectorAll('.spec-table'), guide = document.querySelector('.engine-doc');
  if (!tables.length && !guide) return;
  var css = document.createElement('style'), mask = 'linear-gradient(to right, transparent, #000 var(--more-left, 0px), #000 calc(100% - var(--more-right, 0px)), transparent)';
  css.textContent = '@media not print { .fade-side { -webkit-mask-image: ' + mask + '; mask-image: ' + mask + '; } }';
  document.head.appendChild(css);
  function side(table) {
    function measure() {
      var rest = table.scrollWidth - table.clientWidth, at = Math.abs(table.scrollLeft), rtl = getComputedStyle(table).direction === 'rtl';
      var back = Math.min(16, Math.round(at)), on = rest - at < 1.5 ? 0 : Math.min(16, Math.round(rest - at));
      table.classList.toggle('fade-side', rest > 1);
      table.style.setProperty(rtl ? '--more-right' : '--more-left', back + 'px');
      table.style.setProperty(rtl ? '--more-left' : '--more-right', on + 'px');
    }
    table.addEventListener('scroll', measure, { passive: true });
    var sized = new ResizeObserver(measure);
    sized.observe(table);
    [].forEach.call(table.children, function (part) { sized.observe(part); });
  }
  [].forEach.call(tables, side);
  if (!guide) return;
  /* The engine guide draws its pages anew, tables included. */
  function sides() { [].forEach.call(guide.querySelectorAll('table'), side); }
  sides();
  new MutationObserver(sides).observe(guide, { childList: true });
}());
/* In Arabic, Hebrew, Persian and Urdu a table's "75 MB", ".deb" and "/silent" keep their order. A browser would turn them
   around, because they begin with a number or a sign and not with a letter. */
(function () {
  var places = document.querySelectorAll('.engine-doc, table'), root = document.documentElement;
  if (!places.length) return;
  var script = '\u0590-\u08ff\ufb1d-\ufdff\ufe70-\ufefc', theirs = new RegExp('[' + script + ']'), others = new RegExp('[^' + script + ']+', 'g');
  /* Up to the next comma, bracket or end of a sentence. */
  var unit = /[.%\/\\~$#@+<>=-]*[A-Za-z0-9](?:(?![.;:,!?]\s|\s?[()\[\]])[^])*/g;
  function pieces(text) {
    var found = [], run, one;
    others.lastIndex = 0;
    while ((run = others.exec(text))) {
      /* A hyphen or slash right behind one of their own letters belongs to that word. */
      var words = run.index ? run[0].replace(/^[\/-]+/, function (sign) { return sign.replace(/./g, ' '); }) : run[0];
      unit.lastIndex = 0;
      while ((one = unit.exec(words))) {
        var piece = one[0].match(/^[^]*[A-Za-z0-9%+#\\\/\u00b0\u00d7]/)[0];
        if (!/^[\d.,:]+$/.test(piece) && !/^[A-Za-z](?:[^]*[A-Za-z0-9])?$/.test(piece)) found.push([run.index + one.index, piece.length]);
      }
    }
    return found;
  }
  function order(place) {
    if (root.dir !== 'rtl') return;
    [].forEach.call(place.querySelectorAll('td, th, caption'), function (cell) {
      var own = !theirs.test(cell.textContent);
      cell.classList.toggle('reads-ltr', own);
      if (own) return;
      var walk = document.createTreeWalker(cell, NodeFilter.SHOW_TEXT), nodes = [], node;
      while ((node = walk.nextNode())) if (!node.parentElement.closest('code, kbd, pre, bdi')) nodes.push(node);
      nodes.forEach(function (text) {
        pieces(text.data).reverse().forEach(function (at) {
          var part = text.splitText(at[0]), box = document.createElement('bdi');
          part.splitText(at[1]);
          box.dir = 'ltr';
          part.parentNode.replaceChild(box, part);
          box.appendChild(part);
        });
      });
    });
  }
  var css = document.createElement('style');
  css.textContent = 'html[dir="rtl"] .reads-ltr { unicode-bidi: plaintext; } html[dir="rtl"] :is(td, th).reads-ltr { text-align: right; }';
  document.head.appendChild(css);
  /* The texts of a language come after the page, and again with every change of the language. */
  [].forEach.call(places, function (place) {
    order(place);
    new MutationObserver(function () { order(place); }).observe(place, { childList: true, characterData: true, subtree: true });
  });
  new MutationObserver(function () { [].forEach.call(places, order); }).observe(root, { attributes: true, attributeFilter: ['dir'] });
}());
