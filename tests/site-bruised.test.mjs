// The site's themes with eight colors: a visitor who saved Blood, Greed, Cyanotic, Malaise or Ectoplasm gets that color before
// the page is drawn, and every language counts the themes right. Run with: node --test tests/site-bruised.test.mjs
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
  return { theme: html['data-theme'], color: html['data-bruised'], sepulchre: html['data-sepulchre'], mourning: html['data-mourning'], delirium: html['data-delirium'], data };
}

// Dark, light and black, then the themes with a choice of colors, then the others. The same order as the app's menu.
const MENU = ['dark', 'light', 'hc', 'trashpolka', 'exposure', 'bruised', 'mourning', 'delirium', 'sepulchre', 'decay'];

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

  test(`${page}: Sepulchre is teal until a color is picked, and keeps its color apart from Bruised's`, () => {
    assert.equal(open(page, { 'kscan-theme': 'sepulchre', 'kscan-br-accent': 'purple' }).sepulchre, 'teal');
    const picked = open(page, { 'kscan-theme': 'sepulchre', 'kscan-se-accent': 'yellow', 'kscan-br-accent': 'purple' });
    assert.deepEqual([picked.theme, picked.sepulchre, picked.color], ['sepulchre', 'yellow', 'purple']);
  });

  test(`${page}: Mourning is purple until a color is picked, and keeps its color apart from the others`, () => {
    assert.equal(open(page, { 'kscan-theme': 'mourning', 'kscan-se-accent': 'yellow' }).mourning, 'purple');
    const picked = open(page, { 'kscan-theme': 'mourning', 'kscan-mo-accent': 'green', 'kscan-se-accent': 'yellow' });
    assert.deepEqual([picked.theme, picked.mourning, picked.sepulchre], ['mourning', 'green', 'yellow']);
  });

  test(`${page}: Delirium is red until a color is picked, and a saved Malaise or Ectoplasm is its teal or purple`, () => {
    assert.equal(open(page, { 'kscan-theme': 'delirium', 'kscan-mo-accent': 'green' }).delirium, 'red');
    const picked = open(page, { 'kscan-theme': 'delirium', 'kscan-de-accent': 'blue' });
    assert.deepEqual([picked.theme, picked.delirium], ['delirium', 'blue']);
    for (const [old, color] of [['malaise', 'teal'], ['ectoplasm', 'purple']]) {
      const seen = open(page, { 'kscan-theme': old, 'kscan-de-accent': 'yellow' });
      assert.deepEqual([seen.theme, seen.delirium], ['delirium', color], old);
    }
  });

  test(`${page}: the theme menu has the app's themes in the app's order`, () => {
    const swatches = [...read(page + '.html').matchAll(/class="swatch[^>]*data-theme="([^"]+)"/g)].map(m => m[1]);
    assert.deepEqual(swatches, MENU);
  });
}

// A page's dictionaries, in the order it loads them.
function texts(page) {
  const context = vm.createContext({ document: { documentElement: {}, addEventListener() {} } });
  context.window = context;
  for (const [, file] of read(page + '.html').matchAll(/<script src="([^"?]*i18n[^"?]*)/g)) vm.runInContext(read(file), context, { filename: file });
  return vm.runInContext('I18N', context);
}

test('every color of Bruised, Mourning, Delirium and Sepulchre has its logos', () => {
  for (const theme of ['bruised', 'mourning', 'delirium', 'sepulchre']) for (const color of ['red', 'orange', 'yellow', 'green', 'teal', 'blue', 'purple', 'magenta'])
    for (const kind of ['logo', 'whole']) assert.match(read(`brand/killerscan-${kind}-${theme}-${color}.svg`), /<svg/);
});

test('every language has Bruised, Mourning, Delirium and Sepulchre, eleven themes and 81 looks', () => {
  for (const page of pages) for (const [language, words] of Object.entries(texts(page))) {
    assert.ok(words.ui_theme_bruised, `${page} ${language}`);
    assert.ok(!words.ui_theme_malaise && !words.ui_theme_ectoplasm, `${page} ${language} has an old theme's name`);
  }
  for (const page of ['index', 'help']) {
    assert.doesNotMatch(read(page + '.html'), /thirteen|76 looks/i, page);
    assert.match(read(page + '.html'), /Mourning, Delirium and Sepulchre[^<]*81 looks/, page);
  }

  const home = texts('index'), help = texts('help');
  assert.equal(Object.keys(home).length, 29);
  for (const language of Object.keys(home)) {
    const name = home[language].ui_theme_bruised;
    for (const text of [home[language].f_themes_d, help[language].help_themes]) {
      assert.match(text, /81|৮১/, language);
      assert.doesNotMatch(text, /57|৫৭|62|৬২|69|৬৯|76|৭৬/, language);
      // Some languages decline the name.
      for (const theme of [name, ...[home[language].ui_theme_mourning, home[language].ui_theme_delirium, home[language].ui_theme_sepulchre].map(each => each.replace(/^ال/, ''))])
        assert.ok(text.includes(theme) || text.includes(theme.slice(0, -1)), `${language} names ${theme}: ${text}`);
    }
    for (const caption of [home[language].shot_3, home[language].shot_8]) {
      assert.ok(caption.includes(name), `${language}: ${caption}`);
      assert.doesNotMatch(caption, /Blood|Greed/, language);
    }
    // Eleven, and no longer fifteen or thirteen, in each language's own words.
    for (const text of [home[language].f_themes_d, help[language].help_themes, help[language].tk_exp_html, help[language].tk_cli_headers]) {
      assert.match(text, /11|одиннадцат|одинадцят|undici|tizenegy|jedena|jedenáct|once|elf|onze|on bir|十一|এগারো|он бір|mười một|elleve|enajst|elva|열한|إحدى عشرة|אחת עשרה|یازده|گیارہ|ग्यारह|sebelas|สิบเอ็ด/i, language);
      assert.doesNotMatch(text, /13|тринадцат|тринадцят|tredici|tizenhárom|trzyna|třináct|trece|dreizehn|treize|on üç|十三|তেরো|он үш|mười ba|tretten|treze|trinajst|tretton|열세|ثلاث عشرة|שלוש עשרה|سیزده|تیرہ|तेरह|tiga belas|dertien|สิบสาม/i, language);
      assert.doesNotMatch(text, /15|пятнадцат|п'ятнадцят|quindici|tizenöt|piętna|patnáct|quince|fünfzehn|quinze|on beş|十五|পনেরো|он бес|mười lăm|femten|petnajst|femton|열다섯|خمس عشرة|חמש עשרה|پانزده|پندرہ|पंद्रह|lima belas|vijftien|สิบห้า/i, language);
    }
  }
});
