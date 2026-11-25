(function(){
var KBL = {base:{},ctrl:{},ctrlshift:{},shift:{},ctrlalt:{},altshift:{}};
var categoryIds={Views:'view',Scan:'scan',Device:'device',Topology:'view',Toolbar:'tools',App:'file'};
KS_SHORTCUTS.forEach(function(row,index){
  var parts=row.gesture.replace(/ /g,'').split('+'), key=parts.pop(), layer='base';
  if(!key){ key='Equals'; parts.pop(); }
  if(key==='-') key='Minus';
  if(/^[0-9]$/.test(key)) key='D'+key;
  if(parts.indexOf('Ctrl')>=0) layer=parts.indexOf('Shift')>=0?'ctrlshift':parts.indexOf('Alt')>=0?'ctrlalt':'ctrl';
  else if(parts.indexOf('Alt')>=0 && parts.indexOf('Shift')>=0) layer='altshift';
  else if(parts.indexOf('Shift')>=0) layer='shift';
  var existing=KBL[layer][key];
  if(existing) existing[1].push(index); else KBL[layer][key]=[categoryIds[row.category],[index]];
});
var CATNAME = { scan:['SCANNING','tk_kb_cat_scan'], view:['VIEWS','tk_kb_cat_views'], device:['DEVICE','tk_kb_cat_device'],
  tools:['TOOLBAR','tk_kb_cat_toolbar'], edit:['EDITING','tk_kb_cat_edit'], search:['SEARCH','tk_kb_cat_search'], file:['APP','tk_kb_cat_app'] };
function kbText(fallback, key){
  var lang=document.documentElement.getAttribute('lang')||'en';
  if(lang.indexOf('zh-Hant')===0) lang='zh'; else if(lang.indexOf('zh-Hans')===0) lang='zh-cn'; else lang=lang.split('-')[0];
  var dict=(typeof I18N!=='undefined' && I18N[lang]) || null, raw=dict && dict[key];
  if(raw==null) return fallback;
  var tmp=document.createElement('div'); tmp.innerHTML=raw; return tmp.textContent || fallback;
}
function shortcutLocale(){
  var lang=document.documentElement.getAttribute('lang')||'en';
  var aliases={en:'en-US',pt:'pt-BR',sl:'sl-SI',fr:'fr-FR',de:'de-DE',no:'nb-NO',nb:'nb-NO',uk:'uk-UA',ru:'ru-RU',it:'it-IT',cs:'cs-CZ',pl:'pl-PL',hu:'hu-HU',tr:'tr-TR',kk:'kk-KZ',ja:'ja-JP',vi:'vi-VN',sv:'sv-SE',ko:'ko-KR'};
  if(/^zh-Hant/i.test(lang)||lang==='zh'||lang==='zh-TW') return 'zh-TW';
  if(/^zh-Hans/i.test(lang)||/^zh-CN/i.test(lang)) return 'zh-CN';
  return aliases[lang.split('-')[0]]||lang.split('-')[0];
}
function shortcutLabel(row){ return row.labels[shortcutLocale()]||row.labels['en-US']; }
function kbAction(indices){ return indices.map(function(index){return shortcutLabel(KS_SHORTCUTS[index]);}).join(' / '); }
function paintCatalog(){
  var body=document.getElementById('shortcutCatalogBody');
  if(!body) return;
  body.replaceChildren();
  KS_SHORTCUTS.forEach(function(row){
    var tr=document.createElement('tr'), gesture=document.createElement('td'), action=document.createElement('td');
    gesture.textContent=row.gesture; action.textContent=shortcutLabel(row);
    tr.appendChild(gesture); tr.appendChild(action); body.appendChild(tr);
  });
}
function kbCategory(c){ var v=CATNAME[c]; return kbText(v[0],v[1]); }
var KBROWS = [
[['Esc','Esc',1],['',0.8],['F1','F1',1],['F2','F2',1],['F3','F3',1],['F4','F4',1],['',0.6],['F5','F5',1],['F6','F6',1],['F7','F7',1],['F8','F8',1],['',0.6],['F9','F9',1],['F10','F10',1],['F11','F11',1],['F12','F12',1]],
[['Grave','`',1],['D1','1',1],['D2','2',1],['D3','3',1],['D4','4',1],['D5','5',1],['D6','6',1],['D7','7',1],['D8','8',1],['D9','9',1],['D0','0',1],['Minus','-',1],['Equals','=',1],['Back','⌫',2],['',0.6],['Ins','Ins',1],['Home','Home',1],['PgUp','PgUp',1]],
[['Tab','Tab',1.5],['Q','Q',1],['W','W',1],['E','E',1],['R','R',1],['T','T',1],['Y','Y',1],['U','U',1],['I','I',1],['O','O',1],['P','P',1],['LBr','[',1],['RBr',']',1],['Bslash','\\\\',1.5],['',0.6],['Delete','Del',1],['End','End',1],['PgDn','PgDn',1]],
[['Caps','Caps',1.8],['A','A',1],['S','S',1],['D','D',1],['F','F',1],['G','G',1],['H','H',1],['J','J',1],['K','K',1],['L','L',1],['Semi',';',1],['Quote','\'',1],['Enter','Enter',2.2]],
[['Shift','Shift',2.3],['Z','Z',1],['X','X',1],['C','C',1],['V','V',1],['B','B',1],['N','N',1],['M','M',1],['Comma',',',1],['Period','.',1],['Slash','/',1],['RShift','Shift',2.7],['',1.6],['Up','↑',1]],
[['Ctrl','Ctrl',1.5],['Win','Win',1.2],['Alt','Alt',1.5],['Space','',6.8],['RAlt','Alt',1.5],['Menu','☰',1],['RCtrl','Ctrl',1.5],['',0.6],['Left','←',1],['Down','↓',1],['Right','→',1]]];
var MODS = { base:[], ctrl:['Ctrl','RCtrl'], ctrlshift:['Ctrl','RCtrl','Shift','RShift'], shift:['Shift','RShift'], ctrlalt:['Ctrl','RCtrl','Alt','RAlt'], altshift:['Alt','RAlt','Shift','RShift'] };
var U = 46, board = document.getElementById('kbmapBoard'), detail = document.getElementById('kbmapDetail');
var layer = 'base', keys = {}, hover = null;
function startMarquee(h){   // a cut-off caption scrolls, marquee-style
  var b = KBL[layer][h.id];
  if (!b || !h.m.animate) return;
  h.act.classList.add('scrolling');
  var d = h.m.offsetWidth - h.act.clientWidth + 4;
  if (d > 2) {
    h.k._anim = h.m.animate([{transform:'translateX(0)'},{transform:'translateX(' + (-d) + 'px)'}],
      {duration: Math.max(600, d * 40), direction: 'alternate', iterations: Infinity, easing: 'linear', delay: 350});
  } else { h.act.classList.remove('scrolling'); }
}
function stopMarquee(h){
  if (h.k._anim) { h.k._anim.cancel(); h.k._anim = null; }
  h.act.classList.remove('scrolling');
}
KBROWS.forEach(function(row){
  var r = document.createElement('div'); r.className = 'kbmap-row';
  row.forEach(function(c){
    if (!c[0]) { var g = document.createElement('div'); g.style.cssText = 'flex:none;width:' + (U * c[1]) + 'px'; r.appendChild(g); return; }
    var k = document.createElement('div'); k.className = 'kb-key'; k.style.width = (U * c[2] - 4) + 'px';
    k.innerHTML = '<span class="cap"></span><span class="act"><span></span></span><span class="bar"></span>';
    k.firstChild.textContent = c[1];
    var id = c[0], act = k.querySelector('.act'), m = act.firstChild;
    k._h = { k: k, act: act, m: m, id: id };
    k.addEventListener('mouseenter', function(){
      var b = KBL[layer][id];
      hover = k._h;
      startMarquee(k._h);
      detail.textContent = b ? (kbCategory(b[0]) + ' :: ' + kbAction(b[1])) : ' '; });
    k.addEventListener('mouseleave', function(){
      stopMarquee(k._h);
      hover = null;
      detail.textContent = ' '; });
    keys[id] = k; r.appendChild(k);
  });
  board.appendChild(r);
});
function paint(){
  Object.keys(keys).forEach(function(id){
    var k = keys[id], b = KBL[layer][id];
    k.classList.toggle('bound', !!b);
    if (b) { k.style.setProperty('--kc', 'var(--kc-' + b[0] + ')'); k.querySelector('.act').firstChild.textContent = kbAction(b[1]); }
    k.classList.toggle('mod-on', MODS[layer].indexOf(id) >= 0);
  });
  document.querySelectorAll('.kbmap-layers button').forEach(function(b){ b.classList.toggle('on', b.getAttribute('data-kblayer') === layer); });
  if (hover) {
    stopMarquee(hover);
    startMarquee(hover);
    var hb = KBL[layer][hover.id];
    detail.textContent = hb ? (kbCategory(hb[0]) + ' :: ' + kbAction(hb[1])) : ' ';
  }
}
document.querySelectorAll('.kbmap-layers button').forEach(function(b){
  b.addEventListener('click', function(){ layer = b.getAttribute('data-kblayer'); paint(); });
});
function sync(e){
  var l = e.ctrlKey && e.shiftKey ? 'ctrlshift' : e.ctrlKey && e.altKey ? 'ctrlalt' : e.ctrlKey ? 'ctrl' : e.altKey && e.shiftKey ? 'altshift' : e.shiftKey ? 'shift' : 'base';
  if (l !== layer) { layer = l; paint(); }
}
window.addEventListener('keydown', sync);
window.addEventListener('keyup', sync);
document.addEventListener('kscan-languagechange', function(){paint();paintCatalog();});
document.addEventListener('DOMContentLoaded',paintCatalog);
paint();
// Scale the board down to the column width instead of scrolling, like the app's Viewbox.
function fit(){
  var wrap = board.parentNode;
  board.style.transform = ''; wrap.style.height = '';
  var s = wrap.clientWidth / board.offsetWidth;
  if (s < 1) { board.style.transform = 'scale(' + s + ')'; wrap.style.height = (board.offsetHeight * s + 6) + 'px'; }
}
fit();
window.addEventListener('resize', fit);
})();
