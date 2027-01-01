/* The names of the top bar's icons, in every language (family copy, keep every site's file identical).
   The site's main script loads it. "Linux" and "KillerMCP" read the same everywhere. A site that has its own
   text for the Microsoft Store in a language keeps it, and the others get it from here. English is in the pages. */
(function () {
  var root = document.documentElement, app = document.title.split(' | ')[0];
  var texts = {
    nl: ['Downloaden voor Android', 'Haal {app} uit de Microsoft Store'],
    th: ['ดาวน์โหลดสำหรับ Android', 'รับ {app} จาก Microsoft Store'],
    vi: ['Tải về cho Android', 'Tải {app} từ Microsoft Store'],
    hu: ['Letöltés Androidra', '{app} letöltése a Microsoft Store-ból'],
    es: ['Descargar para Android', 'Obtén {app} en Microsoft Store'],
    fr: ['Télécharger pour Android', 'Obtenir {app} dans le Microsoft Store'],
    de: ['Für Android herunterladen', '{app} aus dem Microsoft Store herunterladen'],
    cs: ['Stáhnout pro Android', 'Získat {app} z Microsoft Storu'],
    tr: ['Android için İndir', '{app} uygulamasını Microsoft Store’dan edinin'],
    ja: ['Android版をダウンロード', 'Microsoft Store から {app} を入手'],
    pl: ['Pobierz na Androida', 'Pobierz {app} z Microsoft Store'],
    bn: ['Android-এর জন্য ডাউনলোড করুন', 'Microsoft Store থেকে {app} পান'],
    'zh-hans': ['下载 Android 版', '从 Microsoft Store 获取 {app}'],
    'zh-hant': ['下載 Android 版', '從 Microsoft Store 取得 {app}'],
    it: ['Scarica per Android', 'Scarica {app} da Microsoft Store'],
    ru: ['Скачать для Android', 'Скачать {app} из Microsoft Store'],
    kk: ['Android үшін жүктеу', '{app} қолданбасын Microsoft Store дүкенінен алыңыз'],
    uk: ['Завантажити для Android', 'Завантажити {app} із Microsoft Store'],
    nb: ['Last ned for Android', 'Hent {app} fra Microsoft Store'],
    pt: ['Baixar para Android', 'Obtenha o {app} na Microsoft Store'],
    sl: ['Prenesi za Android', 'Prenesite {app} iz trgovine Microsoft Store'],
    sv: ['Ladda ned för Android', 'Hämta {app} från Microsoft Store'],
    ko: ['Android용 다운로드', 'Microsoft Store에서 {app} 받기'],
    ar: ['تنزيل لنظام Android', 'احصل على {app} من Microsoft Store'],
    fa: ['دانلود برای Android', '{app} را از Microsoft Store بگیرید'],
    he: ['הורדה ל-Android', 'קבלת {app} מ-Microsoft Store'],
    hi: ['Android के लिए डाउनलोड करें', '{app} को Microsoft Store से पाएँ'],
    id: ['Unduh untuk Android', 'Dapatkan {app} dari Microsoft Store'],
    ur: ['Android کے لیے ڈاؤن لوڈ کریں', '{app} کو Microsoft Store سے حاصل کریں']
  };
  var phone = document.querySelector('.tb-android'), store = document.querySelector('.tb-store'), mcp = document.querySelector('.tb-mcp-link');
  var ours = null;   // the Store's name that was set here, so that another language can replace it
  function name() {
    var lang = (root.getAttribute('lang') || 'en').toLowerCase();
    lang = lang.indexOf('zh') === 0 ? (/hant|tw|hk/.test(lang) ? 'zh-hant' : 'zh-hans') : lang.split('-')[0];
    var words = texts[lang] || ['Download for Android', 'Get {app} from the Microsoft Store'];
    if (phone) { phone.title = words[0]; phone.setAttribute('aria-label', words[0]); }
    if (mcp && !mcp.title) mcp.title = 'KillerMCP';
    if (!store) return;
    /* Setting the title calls this again, even to the text it has, so only a new text is set. A language without
       a row here would otherwise never end. */
    var got = words[1].replace('{app}', app);
    if (store.title !== got && (store.title === ours || (lang !== 'en' && /^Get .+ from the Microsoft Store$/.test(store.title)))) store.title = ours = got;
    store.setAttribute('aria-label', store.title);
  }
  name();
  var seen = new MutationObserver(name);
  seen.observe(root, { attributes: true, attributeFilter: ['lang'] });
  if (store) seen.observe(store, { attributes: true, attributeFilter: ['title'] });
}());
/* The arrow keys walk the language menu the way it looks: up and down a column and on into the next one, left and right to
   the same row beside it. Home and End go to the first and the last language. Arrow down on the button opens the menu at
   the language in use, and Escape goes back to the button. Tab takes the same way as arrow down, because the languages
   stand in that order in the page. */
(function () {
  var menu = document.getElementById('langMenu'), button = document.getElementById('langToggle');
  if (!menu || !button) return;
  function rows() { return [].slice.call(menu.querySelectorAll('.lang-item')); }
  /* Each name is in its own language, for a screen reader and so that the page's language doesn't change how wide it is. */
  rows().forEach(function (row) { var own = row.dataset.lang; row.lang = own === 'zh' ? 'zh-Hant' : own === 'zh-cn' ? 'zh-Hans' : own; });
  function plain(e) { return !e.altKey && !e.ctrlKey && !e.metaKey && !e.shiftKey; }
  button.addEventListener('keydown', function (e) {
    if (e.key !== 'ArrowDown' || !plain(e)) return;
    e.preventDefault();
    if (menu.hidden) button.click();
    (menu.querySelector('[aria-pressed="true"]') || rows()[0]).focus();
  });
  menu.addEventListener('keydown', function (e) {
    var all = rows(), at = all.indexOf(document.activeElement), to;
    if (at < 0 || !plain(e)) return;
    if (e.key === 'Escape') { button.click(); to = button; }
    else if (e.key === 'ArrowDown') to = all[(at + 1) % all.length];
    else if (e.key === 'ArrowUp') to = all[(at + all.length - 1) % all.length];
    else if (e.key === 'Home') to = all[0];
    else if (e.key === 'End') to = all[all.length - 1];
    else if (e.key === 'ArrowLeft' || e.key === 'ArrowRight') {
      var from = all[at].getBoundingClientRect(), way = e.key === 'ArrowLeft' ? -1 : 1, near = Infinity;
      all.forEach(function (row) {
        var box = row.getBoundingClientRect(), far = (box.left - from.left) * way;
        if (Math.abs(box.top - from.top) < 3 && far > 3 && far < near) { near = far; to = row; }
      });
    } else return;
    e.preventDefault();
    if (to) to.focus();
  });
}());
