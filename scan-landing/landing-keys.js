/* Shared by the landing sites, with landing-keys.css: the keyboard map and the shortcut list.
   A page builds its own map and list, with its own groups and words. This file gives every key the size the page has room
   for, fits what a key does onto its stroke without cutting a word off, and turns the keys of the list into small pieces of
   paper. Load it after the page's own scripts. */
(function () {
  'use strict';
  /* All of these are real pixels on the screen, as the pages are drawn a little smaller than their own pixels say. */
  var root = document.documentElement, LARGEST = 11.5, SMALLEST = 9, ROOMY_KEY = 66, SMALL_KEY = 46;

  /* Three strokes with ragged ends, as polygons that fit any height. */
  [3, 8, 13].forEach(function (seed, n) {
    var right = [], left = [], strands = 8, i;
    function next(from, to) { seed = (seed * 16807 + 11) % 2147483647; return (from + (to - from) * (seed % 1000) / 1000).toFixed(1); }
    function tip(long) { return long ? next(0, 1.6) : next(2.4, 4.6); }
    for (i = 0; i <= strands; i++) {
      var y = 100 * i / strands + '%', half = 100 * (i + .5) / strands + '%';
      right.push('calc(100% - 5.4px) ' + y); left.unshift('5.4px ' + y);
      if (i === strands) break;
      right.push('calc(100% - ' + tip(i % 2 === n % 2) + 'px) ' + half); left.unshift(tip(i % 2 !== n % 2) + 'px ' + half);
    }
    root.style.setProperty('--rag' + (n + 1), 'polygon(' + right.concat(left).join(', ') + ')');
  });

  /* ---- The map ---- */
  /* The page writes a short name of one or two words on each key. The whole sentence is in the list and in the line below
     the map. A line may break after a slash or a plus, and in Japanese and Chinese between two words, but never in one.
     With data-shorter on .act, a key where the name doesn't fit says that instead. */
  var words = window.Intl && Intl.Segmenter ? new Intl.Segmenter('ja', { granularity: 'word' }) : null;
  function parts(name) {
    if (!words || !/[\u3040-\u30FF\u4E00-\u9FFF]/.test(name)) return name.replace(/([\/+])(?=[^\s\u200B])/g, '$1\u200B');
    var made = '';
    for (var word of words.segment(name.replace(/\u200B/g, ''))) made += (made && !/^[\u3041-\u309F\s)）]/.test(word.segment) && !/[(（]$/.test(made) ? '\u200B' : '') + word.segment;
    return made;
  }
  function lastText(e) { while (e.firstElementChild) e = e.firstElementChild; return e; }

  /* The keys right of the board, from Print Screen or Ins to the arrows, go below it in a row of their own where the keys would get too
     small beside them. */
  function stack(map, below) {
    if (!map.sides || !!map.block === below) return;
    if (!below) {
      map.sides.forEach(function (side) { side.gap.style.display = ''; side.keys.forEach(function (key) { side.row.appendChild(key); }); });
      map.block.remove();
      map.block = null;
      return;
    }
    var block = map.block = document.createElement('div'), sides = map.sides, blocks = sides.map(function (side) { return side.keys; }), arrows = blocks.pop(), up = blocks.pop();
    block.className = map.rows[0].className + ' kb-block';
    blocks.concat([[arrows[0], up[0], arrows[1], arrows[2]]]).forEach(function (keys, n) {
      if (n) { var gap = document.createElement('span'); gap.style.setProperty('--w', '.6'); block.appendChild(gap); }
      keys.forEach(function (key) { block.appendChild(key); });
    });
    sides.forEach(function (side) { side.gap.style.display = 'none'; });
    map.board.appendChild(block);
  }

  function fit(map) {
    var board = map.board, width = board.parentNode.clientWidth - 6;
    if (width <= 0) return;
    var scale = board.getBoundingClientRect().width / board.offsetWidth || 1;
    stack(map, width * scale / map.units < ROOMY_KEY);
    var units = map.block ? map.narrow : map.units, unit = width / units, small = unit * scale < SMALL_KEY;
    board.style.setProperty('--units', units.toFixed(2));
    board.classList.toggle('kb-small', small);
    map.rows.concat(map.block || []).forEach(function (row) { row.style.removeProperty('--high'); });
    var names = [].slice.call(board.querySelectorAll('.kb-key.bound .act'));
    names.forEach(function (act) {
      var text = lastText(act), now = text.textContent, parted = parts(act.shorter && now === act.shorter ? act.whole : now);
      act.shorter = '';
      if (now !== parted) text.textContent = parted;
      act.parentNode.classList.remove('kb-bare', 'kb-loose');
      act.parentNode.style.removeProperty('--name');
    });
    if (small) return;
    function needs(act) { return Math.ceil(act.previousElementSibling.offsetHeight + act.offsetHeight + unit * .08 + 2); }
    function wide(act) { return act.scrollWidth > act.clientWidth; }
    board.classList.add('kb-fitting');
    function shrink(names) {
      for (var size = LARGEST; names.length && size >= SMALLEST; size -= .5) {
        names.forEach(function (act) { act.parentNode.style.setProperty('--name', (size / scale).toFixed(2) + 'px'); });
        names = names.filter(function (act) { return wide(act) || needs(act) > unit; });
      }
      return names;
    }
    names = shrink(names);
    var retry = names.filter(function (act) { return act.dataset.shorter; });
    retry.forEach(function (act) {
      var text = lastText(act);
      act.whole = text.textContent;
      text.textContent = act.shorter = parts(act.dataset.shorter);
    });
    names = names.filter(function (act) { return retry.indexOf(act) < 0; }).concat(shrink(retry));
    /* A long katakana word may go on in the next line, as in any Japanese text. */
    var long = names.filter(function (act) { return wide(act) && /[\u3040-\u30FF]/.test(act.textContent); });
    long.forEach(function (act) { act.parentNode.classList.add('kb-loose'); });
    names = names.filter(function (act) { return long.indexOf(act) < 0; }).concat(shrink(long));
    /* A name with one line too many makes its whole row a little higher. With a word that is wider than the key, only the
       stroke in the group's color stays. */
    names.map(function (act) { return [act.parentNode, wide(act) || needs(act) > unit * 1.3, needs(act)]; }).forEach(function (need) {
      var row = need[0].parentNode, high = parseFloat(row.style.getPropertyValue('--high')) || unit;
      if (need[1]) need[0].classList.add('kb-bare');
      else if (need[2] > high) row.style.setProperty('--high', need[2] + 'px');
    });
    board.classList.remove('kb-fitting');
  }

  [].forEach.call(document.querySelectorAll('.kb-board, .kbmap-board'), function (board) {
    var map = { board: board, rows: [], units: 1 }, waiting = 0;
    /* The page gives each key a width in pixels, 4 less than its share. The first key is one unit wide. */
    function measure() {
      var rows = [].slice.call(board.children);
      if (!rows.length || rows[0] === map.rows[0]) return;
      map.rows = rows;
      var one = parseFloat(rows[0].firstElementChild.style.width) + 4;
      map.block = null; map.units = map.narrow = 1;
      var sides = [];
      rows.forEach(function (row, n) {
        var units = 0, narrow = 0, side = null;
        [].forEach.call(row.children, function (key) {
          var w = Math.round((parseFloat(key.style.width) + (key.classList.contains('kb-key') ? 4 : 0)) / one * 100) / 100;
          key.style.setProperty('--w', w);
          /* Behind the last gap of a row are the keys at the side. In the first row these are three, if any: Print Screen,
             Scroll Lock and Pause. */
          if (!(key.firstElementChild || key.textContent)) { narrow = units; side = { row: row, gap: key, keys: [] }; }
          else if (side) side.keys.push(key);
          units += w;
        });
        if (!n && side && side.keys.length !== 3) side = null;
        if (side) sides.push(side);
        map.units = Math.max(map.units, units);
        map.narrow = Math.max(map.narrow, side ? narrow : units);
      });
      map.sides = /^(3,)?3,3,1,3$/.test(sides.map(function (side) { return side.keys.length; }).join()) ? sides : null;
    }
    var changes = new MutationObserver(later), what = { childList: true, subtree: true, characterData: true, attributes: true, attributeFilter: ['class'] };
    function later() {
      if (waiting) return;
      waiting = requestAnimationFrame(function () {
        waiting = 0;
        changes.disconnect();
        measure();
        fit(map);
        changes.observe(board, what);
      });
    }
    new ResizeObserver(later).observe(board.parentNode);
    if (document.fonts) document.fonts.ready.then(later);
    changes.observe(board, what);
    later();
  });

  /* ---- The list ---- */
  function piece(name, words, into) { var e = document.createElement(name === 'kb-cap' ? 'kbd' : 'span'); e.className = name; e.textContent = words; into.appendChild(e); }

  /* "Ctrl+Shift+T / F4" is three keys, a slash and a fourth. "Ctrl +/-" is Ctrl with the plus key or the minus key. */
  function pieces(cell) {
    if (cell.querySelector('.kb-cap')) return;
    var words = cell.textContent.trim(), made = document.createDocumentFragment();
    if (!words) return;
    words.replace(/\s*\+\/-/, '+\uFF0B / -').split(/\s+\/\s+/).forEach(function (one, n) {
      if (n) piece('kb-or', '/', made);
      one.split(/\s*\+\s*(?=.)/).filter(Boolean).forEach(function (key, k) {
        if (k) piece('kb-plus', '+', made);
        piece('kb-cap', key.replace('\uFF0B', '+').trim(), made);
      });
    });
    cell.textContent = '';
    cell.appendChild(made);
  }
  function list() { [].forEach.call(document.querySelectorAll('.kbd-row .k'), pieces); }
  new MutationObserver(list).observe(document.body, { childList: true, subtree: true });
  list();
})();
