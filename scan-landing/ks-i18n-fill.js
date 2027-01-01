// Strings the older site languages were missing, loaded after ks-i18n.js. Without these the Microsoft Store
// tooltip and the MCP page's release label, version and description fell back to English.
(function () {
  var fill = {
    "ru": ["Скачать KillerScan из Microsoft Store", "Изучайте и сканируйте локальную сеть из ИИ-агента через KillerMCP.", "Проверка последнего выпуска", "Версия"],
    "it": ["Scarica KillerScan da Microsoft Store", "Ispeziona e analizza la tua rete locale da un agente IA tramite KillerMCP.", "Verifica dell'ultima versione", "Versione"],
    "hu": ["A KillerScan letöltése a Microsoft Store-ból", "Vizsgálja és pásztázza a helyi hálózatot egy MI-ügynökből a KillerMCP-n keresztül.", "A legújabb kiadás ellenőrzése", "Verzió"],
    "pl": ["Pobierz KillerScan ze sklepu Microsoft Store", "Sprawdzaj i skanuj sieć lokalną z poziomu agenta AI przez KillerMCP.", "Sprawdzanie najnowszego wydania", "Wersja"],
    "cs": ["Získejte KillerScan z Microsoft Store", "Prozkoumejte a skenujte místní síť z agenta AI přes KillerMCP.", "Kontrola nejnovější verze", "Verze"],
    "es": ["Obtén KillerScan en Microsoft Store", "Inspecciona y escanea tu red local desde un agente de IA mediante KillerMCP.", "Comprobando la última versión", "Versión"],
    "de": ["KillerScan aus dem Microsoft Store laden", "Untersuchen und scannen Sie Ihr lokales Netzwerk über KillerMCP aus einem KI-Agenten.", "Neueste Version wird geprüft", "Version"],
    "fr": ["Obtenir KillerScan sur le Microsoft Store", "Inspectez et analysez votre réseau local depuis un agent d'IA grâce à KillerMCP.", "Recherche de la dernière version", "Version"],
    "tr": ["KillerScan'i Microsoft Store'dan edinin", "Yerel ağınızı KillerMCP aracılığıyla bir yapay zekâ ajanından inceleyin ve tarayın.", "En son sürüm denetleniyor", "Sürüm"],
    "zh": ["從 Microsoft Store 取得 KillerScan", "透過 KillerMCP，直接在 AI 代理中檢查並掃描您的區域網路。", "正在檢查最新版本", "版本"],
    "zh-cn": ["从 Microsoft Store 获取 KillerScan", "通过 KillerMCP，直接在 AI 代理中检查并扫描你的局域网。", "正在检查最新版本", "版本"],
    "bn": ["Microsoft Store থেকে KillerScan নিন", "KillerMCP-এর মাধ্যমে একটি AI এজেন্ট থেকেই আপনার লোকাল নেটওয়ার্ক পরীক্ষা ও স্ক্যান করুন।", "সর্বশেষ রিলিজ যাচাই করা হচ্ছে", "সংস্করণ"],
    "ja": ["Microsoft Store から KillerScan を入手", "KillerMCP を通じて、AI エージェントからローカルネットワークを調べてスキャンできます。", "最新リリースを確認中", "バージョン"],
    "kk": ["KillerScan бағдарламасын Microsoft Store дүкенінен алыңыз", "Жергілікті желіні KillerMCP арқылы ЖИ агентінен зерттеп, сканерлеңіз.", "Соңғы шығарылым тексерілуде", "Нұсқа"],
    "vi": ["Tải KillerScan từ Microsoft Store", "Kiểm tra và quét mạng cục bộ của bạn từ một tác tử AI thông qua KillerMCP.", "Đang kiểm tra bản phát hành mới nhất", "Phiên bản"],
    "uk": ["Завантажити KillerScan з Microsoft Store", "Досліджуйте та скануйте локальну мережу з ШІ-агента через KillerMCP.", "Перевірка останнього випуску", "Версія"],
    "nb": ["Hent KillerScan fra Microsoft Store", "Undersøk og skann det lokale nettverket fra en KI-agent gjennom KillerMCP.", "Ser etter nyeste utgivelse", "Versjon"],
    "pt": ["Obtenha o KillerScan na Microsoft Store", "Inspecione e escaneie sua rede local a partir de um agente de IA pelo KillerMCP.", "Verificando a versão mais recente", "Versão"]
  };
  Object.keys(fill).forEach(function (lang) {
    var d = I18N[lang], f = fill[lang];
    if (!d) return;
    if (!d.ui_store) d.ui_store = f[0];
    if (!d.mcp_store) d.mcp_store = f[0];
    if (!d.mcp_page_description) d.mcp_page_description = f[1];
    if (!d.mcp_check) d.mcp_check = f[2];
    if (!d.mcp_version) d.mcp_version = f[3];
  });
  // The theme button's own label, which only the six newest languages carry. The names are the app's.
  var trashPolka = {
    ru: 'Треш-полька', it: 'Polka spazzatura', hu: 'Szemétpolka', pl: 'Śmieciowa polka', cs: 'Odpadková polka', es: 'Polca basura',
    de: 'Müllpolka', fr: 'Polka poubelle', tr: 'Çöp Polka', zh: '垃圾波爾卡', 'zh-cn': '垃圾波尔卡', bn: 'আবর্জনা পোলকা', ja: 'トラッシュポルカ',
    kk: 'Треш-полька', vi: 'Polka rác', uk: 'Треш-полька', nb: 'Søppelpolka', pt: 'Polca lixo', sl: 'Smetna polka', sv: 'Skräppolka', ko: '트래시 폴카'
  };
  var exposure = {
    ru: 'Экспозиция', it: 'Esposizione', hu: 'Expozíció', pl: 'Ekspozycja', cs: 'Expozice', es: 'Exposición',
    de: 'Belichtung', fr: 'Exposition', tr: 'Pozlama', zh: '曝光', 'zh-cn': '曝光', bn: 'এক্সপোজার', ja: '露出',
    kk: 'Экспозиция', vi: 'Phơi sáng', uk: 'Експозиція', nb: 'Eksponering', pt: 'Exposição', sl: 'Osvetlitev', sv: 'Exponering', ko: '노출'
  };
  Object.keys(trashPolka).forEach(function (lang) {
    if (I18N[lang]) { I18N[lang].ui_theme_trashpolka = trashPolka[lang]; I18N[lang].ui_theme_exposure = exposure[lang]; }
  });
  // Swedish and Korean left the Report an issue subtitle in English.
  var issues = { sv: 'GitHub-ärenden', ko: 'GitHub 이슈' };
  Object.keys(issues).forEach(function (lang) {
    var d = I18N[lang];
    if (d && d.contact_issue_card) d.contact_issue_card = d.contact_issue_card.replace('github issues', issues[lang]);
  });
})();
