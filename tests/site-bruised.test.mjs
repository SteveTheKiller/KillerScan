// The site's Bruised: a visitor who saved Blood, Greed or Cyanotic gets that color before the page is drawn, and every
// language counts the themes right. Run with: node --test tests/site-bruised.test.mjs
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { test } from 'node:test';
import vm from 'node:vm';

const site = new URL('../scan-landing/', import.meta.url);
const read = name => readFileSync(new URL(name, site), 'utf8');
const pages = ['index', 'help', 'about', 'technical', 'mcp'];
const OLD = { blood: 'red', greed: 'green', cyanotic: 'blue' };

// The script in the page's head, against a visitor's saved choices. Returns what it put on html, and what is saved after.
function open(page, saved) {
  const script = [...read(page + '.html').matchAll(/<script>([\s\S]*?)<\/script>/g)].map(m => m[1]).find(s => s.includes("getItem('kscan-theme')"));
  const html = { 'data-theme': 'hc' }, data = { ...saved };
  vm.runInNewContext(script, {
    document: { documentElement: { setAttribute(name, value) { html[name] = value; }, style: { setProperty() {} } } },
    localStorage: { getItem: key => data[key] ?? null, setItem(key, value) { data[key] = value; } },
  });
  return { theme: html['data-theme'], color: html['data-bruised'], data };
}

for (const page of pages) {
  test(`${page}: the saved theme is there before the first paint`, () => {
    for (const [old, color] of Object.entries(OLD)) {
      const saved = { 'kscan-theme': old, 'kscan-br-accent': 'yellow' }, seen = open(page, saved);
      assert.deepEqual([seen.theme, seen.color], ['bruised', color], old);
      assert.deepEqual(seen.data, saved, `${old} stays saved`);
    }
    const picked = open(page, { 'kscan-theme': 'bruised', 'kscan-br-accent': 'purple' });
    assert.deepEqual([picked.theme, picked.color], ['bruised', 'purple']);
    const first = open(page, { 'kscan-theme': 'bruised' });
    assert.deepEqual([first.theme, first.color], ['bruised', 'red']);
    assert.equal(open(page, { 'kscan-theme': 'dark' }).theme, 'dark');
    assert.equal(open(page, {}).theme, 'hc');
  });

  test(`${page}: the theme menu has one Bruised`, () => {
    const swatches = [...read(page + '.html').matchAll(/class="swatch[^>]*data-theme="([^"]+)"/g)].map(m => m[1]);
    assert.equal(swatches.filter(name => name === 'bruised').length, 1);
    assert.deepEqual(swatches.filter(name => name in OLD), []);
  });
}

// A page's dictionaries, in the order it loads them.
function texts(page) {
  const context = vm.createContext({ document: { documentElement: {}, addEventListener() {} } });
  context.window = context;
  for (const [, file] of read(page + '.html').matchAll(/<script src="([^"?]*i18n[^"?]*)/g)) vm.runInContext(read(file), context, { filename: file });
  return vm.runInContext('I18N', context);
}

test('every language has Bruised, thirteen themes and 62 looks', () => {
  for (const page of pages) for (const [language, words] of Object.entries(texts(page))) assert.ok(words.ui_theme_bruised, `${page} ${language}`);

  const home = texts('index'), help = texts('help');
  assert.equal(Object.keys(home).length, 29);
  for (const language of Object.keys(home)) {
    const name = home[language].ui_theme_bruised;
    for (const text of [home[language].f_themes_d, help[language].help_themes]) {
      assert.match(text, /62|৬২/, language);
      assert.doesNotMatch(text, /57|৫৭/, language);
      // Some languages decline the name.
      assert.ok(text.includes(name) || text.includes(name.slice(0, -1)), `${language} names ${name}: ${text}`);
    }
    for (const caption of [home[language].shot_3, home[language].shot_8]) {
      assert.ok(caption.includes(name), `${language}: ${caption}`);
      assert.doesNotMatch(caption, /Blood|Greed/, language);
    }
    // Fifteen, in each language's own words.
    for (const text of [home[language].f_themes_d, help[language].help_themes, help[language].tk_exp_html, help[language].tk_cli_headers])
      assert.doesNotMatch(text, /15|пятнадцат|п'ятнадцят|quindici|tizenöt|piętna|patnáct|quince|fünfzehn|quinze|on beş|十五|পনেরো|он бес|mười lăm|femten|petnajst|femton|열다섯|خمس عشرة|חמש עשרה|پانزده|پندرہ|पंद्रह|lima belas|vijftien|สิบห้า/i, language);
  }
});
