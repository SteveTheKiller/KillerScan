const fs = require('fs');
const path = require('path');
const vm = require('vm');
const assert = require('assert');
const root = path.join(__dirname, '..');
const html = fs.readFileSync(path.join(root, 'scan-landing/help.html'), 'utf8');
for (const match of html.matchAll(/<script(?:\s[^>]*)?>([\s\S]*?)<\/script>/g)) new vm.Script(match[1]);
const generated = fs.readFileSync(path.join(root, 'scan-landing/shortcuts.generated.js'), 'utf8');
const element = () => ({ children: [], style: { setProperty() {} }, replaceChildren() { this.children = []; }, appendChild(child) { this.children.push(child); return child; } });
const list = element();
const context = { window: {}, document: { documentElement: { getAttribute() { return context.language; } },
  getElementById(id) { return id === 'shortcutCatalog' ? list : null; },
  createElement: element }, language: 'en' };
vm.createContext(context);
vm.runInContext(generated, context);
context.KS_SHORTCUTS = context.window.KS_SHORTCUTS;
const start = html.indexOf('var KBL = ');
const end = html.indexOf('var KBROWS = ', start);
vm.runInContext(html.slice(start, end), context);
vm.runInContext(html.slice(end, html.indexOf('var MODS = ', end)), context);
const physicalKeys = new Set(context.KBROWS.flat().map(key => key[0]));
const bindings = Object.values(context.KBL).flatMap(layer => Object.entries(layer));
assert.equal(bindings.reduce((count, entry) => count + entry[1][1].length, 0), context.KS_SHORTCUTS.length);
// Alt+drag and Alt+right-drag are done with the mouse, so they have no key on the map.
for (const [key] of bindings) assert(physicalKeys.has(key) || /drag$/.test(key), `Website map is missing ${key}`);
const languages = Object.entries({en:'en-US',es:'es',pt:'pt-BR',sl:'sl-SI',fr:'fr-FR',de:'de-DE',nb:'nb-NO',uk:'uk-UA',ru:'ru-RU',it:'it-IT',cs:'cs-CZ',pl:'pl-PL',hu:'hu-HU',tr:'tr-TR',kk:'kk-KZ',bn:'bn',ja:'ja-JP','zh-Hans':'zh-CN','zh-Hant':'zh-TW',vi:'vi-VN',
  sv:'sv-SE',ko:'ko-KR',ar:'ar',he:'he-IL',fa:'fa-IR',ur:'ur-PK',hi:'hi-IN',id:'id-ID',nl:'nl-NL',th:'th-TH'});
for (const [site, app] of languages) {
  context.language = site;
  context.paintCatalog();
  assert.equal(context.shortcutLocale(), app);
  // A group for each color, its heading first. The rows of one stand together, so they are compared without their order.
  const rows = list.children.flatMap(group => group.children.slice(1)).map(row => row.children.map(part => part.textContent).join('  '));
  assert.deepEqual(rows.sort(), Array.from(context.KS_SHORTCUTS, row => row.gesture + '  ' + row.labels[app]).sort());
}
assert(context.KBL.ctrlshift.Y[1].length === 3, 'Services, history and terminal share their scoped chord in the map.');
assert(context.KBL.ctrlshift.G && context.KBL.ctrlalt.H && context.KBL.base.Menu && context.KBL.base.Delete);
assert(context.KBL.ctrlalt.R && context.KBL.ctrlalt.R[1].some(index =>
  context.KS_SHORTCUTS[index].labels['en-US'] === 'History settings'),
  'The history settings shortcut reaches the online keyboard map.');
console.log(`PASS: website scripts parse, all ${context.KS_SHORTCUTS.length} bindings reach list/map, and ${languages.length} locale mappings display their app labels.`);
