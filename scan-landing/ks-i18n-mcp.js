// KillerMCP 2.0 on the MCP page, in every language. The English text is in mcp.html.
// Load after the other ks-i18n files and before ks.js.
(function () {
  var keys = ["mcp_linux"];
  var texts = {
  "es": [
      "KillerMCP también funciona en Linux de 64 bits. Allí detecta KillerScan cuando se instala desde su paquete .deb o .rpm. Las herramientas del informe PDF y de la nota de informe requieren Windows. <a href=\"https://killertools.net/mcp\">Descargas y configuración para Linux</a>"
  ],
  "fr": [
      "KillerMCP fonctionne aussi sous Linux 64 bits. Il y détecte KillerScan quand celui-ci est installé à partir de son paquet .deb ou .rpm. Les outils d'exportation du rapport PDF et d'enregistrement du rapport en note nécessitent Windows. <a href=\"https://killertools.net/mcp\">Téléchargements et installation pour Linux</a>"
  ],
  "de": [
      "KillerMCP läuft auch unter 64-Bit-Linux. Dort erkennt es KillerScan, wenn KillerScan aus seinem .deb- oder .rpm-Paket installiert ist. Die Werkzeuge zum Exportieren von PDF-Berichten und zum Speichern von Berichten als Notiz benötigen Windows. <a href=\"https://killertools.net/mcp\">Linux-Downloads und Einrichtung</a>"
  ],
  "cs": [
      "KillerMCP funguje také na 64bitovém systému Linux. Najde tam KillerScan, pokud je KillerScan nainstalován z balíčku .deb nebo .rpm. Nástroje pro export zprávy PDF a uložení zprávy jako poznámky vyžadují Windows. <a href=\"https://killertools.net/mcp\">Stažení a nastavení pro Linux</a>"
  ],
  "tr": [
      "KillerMCP, 64 bit Linux'ta da çalışır. KillerScan kendi .deb veya .rpm paketinden kurulduğunda, orada KillerScan'ı algılar. PDF raporu dışa aktarma ve raporu not olarak kaydetme araçları Windows gerektirir. <a href=\"https://killertools.net/mcp\">Linux indirmeleri ve kurulum</a>"
  ],
  "vi": [
      "KillerMCP cũng chạy trên Linux 64 bit. Trên đó, nó phát hiện KillerScan khi KillerScan được cài từ gói .deb hoặc .rpm của chính ứng dụng. Các công cụ xuất báo cáo PDF và lưu báo cáo thành ghi chú cần Windows. <a href=\"https://killertools.net/mcp\">Tải xuống và thiết lập cho Linux</a>"
  ],
  "ja": [
      "KillerMCP は 64 ビットの Linux でも動作します。Linux 上では、KillerScan が .deb または .rpm パッケージからインストールされていれば、KillerMCP が KillerScan を検出します。PDF レポートをエクスポートするツールと、レポートをノートとして保存するツールには Windows が必要です。<a href=\"https://killertools.net/mcp\">Linux 版のダウンロードとセットアップ</a>"
  ],
  "pl": [
      "KillerMCP działa także w 64-bitowym systemie Linux. Wykrywa tam KillerScan, gdy KillerScan jest zainstalowany z pakietu .deb lub .rpm. Narzędzia do eksportu raportu PDF i zapisu raportu jako notatki wymagają systemu Windows. <a href=\"https://killertools.net/mcp\">Pobieranie i konfiguracja dla systemu Linux</a>"
  ],
  "bn": [
      "KillerMCP 64-বিট Linux-এও চলে। সেখানে KillerScan যদি তার .deb বা .rpm প্যাকেজ থেকে ইনস্টল করা থাকে, তাহলে KillerMCP সেটি শনাক্ত করে। PDF রিপোর্ট এক্সপোর্ট করা এবং রিপোর্ট নোট হিসেবে সংরক্ষণ করার টুলের জন্য Windows লাগে। <a href=\"https://killertools.net/mcp\">Linux-এর ডাউনলোড ও সেটআপ</a>"
  ],
  "zh-cn": [
      "KillerMCP 也可以在 64 位 Linux 上运行。当 KillerScan 通过其 .deb 或 .rpm 软件包安装时，KillerMCP 会在那里检测到它。导出 PDF 报告和将报告保存为笔记的工具需要 Windows。<a href=\"https://killertools.net/mcp\">Linux 下载与设置</a>"
  ],
  "zh": [
      "KillerMCP 也可以在 64 位元 Linux 上執行。當 KillerScan 透過其 .deb 或 .rpm 套件安裝時，KillerMCP 會在那裡偵測到它。匯出 PDF 報告和將報告儲存為筆記的工具需要 Windows。<a href=\"https://killertools.net/mcp\">Linux 下載與設定</a>"
  ],
  "hu": [
      "A KillerMCP 64 bites Linuxon is fut. Ott felismeri a KillerScant, ha a KillerScan a saját .deb vagy .rpm csomagjából van telepítve. A PDF-jelentést exportáló és a jelentést jegyzetként mentő eszközökhöz Windows szükséges. <a href=\"https://killertools.net/mcp\">Linuxos letöltések és beállítás</a>"
  ],
  "it": [
      "KillerMCP funziona anche su Linux a 64 bit. Lì rileva KillerScan quando KillerScan è installato dal suo pacchetto .deb o .rpm. Gli strumenti per esportare il report PDF e per salvare il report come nota richiedono Windows. <a href=\"https://killertools.net/mcp\">Download e configurazione per Linux</a>"
  ],
  "ru": [
      "KillerMCP работает и в 64-разрядном Linux. Там он обнаруживает KillerScan, если KillerScan установлен из пакета .deb или .rpm. Инструменты экспорта отчёта PDF и сохранения отчёта в заметку требуют Windows. <a href=\"https://killertools.net/mcp\">Загрузки и настройка для Linux</a>"
  ],
  "uk": [
      "KillerMCP працює також у 64-бітному Linux. Там він виявляє KillerScan, якщо KillerScan встановлено з пакета .deb або .rpm. Інструменти експорту звіту PDF і збереження звіту як нотатки потребують Windows. <a href=\"https://killertools.net/mcp\">Завантаження та налаштування для Linux</a>"
  ],
  "nb": [
      "KillerMCP fungerer også på 64-bits Linux. Der finner det KillerScan når KillerScan er installert fra sin .deb- eller .rpm-pakke. Verktøyene for å eksportere PDF-rapporten og lagre rapporten som notat krever Windows. <a href=\"https://killertools.net/mcp\">Linux-nedlastinger og oppsett</a>"
  ],
  "pt": [
      "O KillerMCP também funciona no Linux de 64 bits. Lá ele detecta o KillerScan quando o KillerScan é instalado pelo seu pacote .deb ou .rpm. As ferramentas para exportar o relatório PDF e salvar o relatório como nota precisam do Windows. <a href=\"https://killertools.net/mcp\">Downloads e configuração para Linux</a>"
  ],
  "kk": [
      "KillerMCP 64 биттік Linux жүйесінде де жұмыс істейді. KillerScan өзінің .deb немесе .rpm пакетінен орнатылған кезде, KillerMCP оны сол жерде анықтайды. PDF есебін экспорттау және есепті жазба ретінде сақтау құралдарына Windows қажет. <a href=\"https://killertools.net/mcp\">Linux жүктеулері және баптау</a>"
  ],
  "sl": [
      "KillerMCP deluje tudi v 64-bitnem sistemu Linux. Tam zazna KillerScan, če je KillerScan nameščen iz svojega paketa .deb ali .rpm. Orodja za izvoz poročila PDF in shranjevanje poročila kot zapiska zahtevajo Windows. <a href=\"https://killertools.net/mcp\">Prenosi in nastavitev za Linux</a>"
  ],
  "sv": [
      "KillerMCP fungerar också på 64-bitars Linux. Där upptäcker det KillerScan när KillerScan är installerat från sitt .deb- eller .rpm-paket. Verktygen för att exportera PDF-rapporten och spara rapporten som anteckning kräver Windows. <a href=\"https://killertools.net/mcp\">Linux-nedladdningar och installation</a>"
  ],
  "ko": [
      "KillerMCP는 64비트 Linux에서도 실행됩니다. 그곳에서는 KillerScan이 .deb 또는 .rpm 패키지로 설치되어 있을 때 KillerScan을 감지합니다. PDF 보고서 내보내기와 보고서를 메모로 저장하는 도구는 Windows가 필요합니다. <a href=\"https://killertools.net/mcp\">Linux 다운로드 및 설정</a>"
  ],
  "ar": [
      "يعمل KillerMCP أيضًا على Linux بنظام 64 بت. يكتشف KillerMCP هناك وجود KillerScan عند تثبيته من حزمة <bdi dir='ltr'>.deb</bdi> أو <bdi dir='ltr'>.rpm</bdi> الخاصة به. تتطلب أدوات تصدير تقرير PDF وحفظ ملاحظة التقرير نظام Windows. <a href=\"https://killertools.net/mcp\">تنزيلات Linux وإعداده</a>"
  ],
  "he": [
      "KillerMCP פועל גם ב-Linux של 64 סיביות. הוא מזהה שם את KillerScan כאשר KillerScan מותקן מחבילת ה-<bdi dir='ltr'>.deb</bdi> או ה-<bdi dir='ltr'>.rpm</bdi> שלו. כלי ייצוא דוח PDF ושמירת הערת דוח דורשים Windows. <a href=\"https://killertools.net/mcp\">הורדות והגדרה ל-Linux</a>"
  ],
  "fa": [
      "KillerMCP روی Linux ۶۴ بیتی هم اجرا می‌شود. در آنجا KillerScan را زمانی تشخیص می‌دهد که KillerScan از بستهٔ <bdi dir='ltr'>.deb</bdi> یا <bdi dir='ltr'>.rpm</bdi> خودش نصب شده باشد. ابزارهای خروجی گزارش PDF و ذخیره یادداشت گزارش به Windows نیاز دارند. <a href=\"https://killertools.net/mcp\">دانلودها و راه‌اندازی برای Linux</a>"
  ],
  "ur": [
      "KillerMCP 64 بٹ Linux پر بھی چلتا ہے۔ وہاں یہ KillerScan کو اس وقت پہچان لیتا ہے جب KillerScan اپنے <bdi dir='ltr'>.deb</bdi> یا <bdi dir='ltr'>.rpm</bdi> پیکیج سے انسٹال ہو۔ PDF رپورٹ برآمد کرنے اور رپورٹ نوٹ محفوظ کرنے والے ٹولز کو Windows درکار ہے۔ <a href=\"https://killertools.net/mcp\">Linux کے لیے ڈاؤن لوڈز اور سیٹ اپ</a>"
  ],
  "hi": [
      "KillerMCP 64-बिट Linux पर भी चलता है। वहाँ यह KillerScan को तब पहचानता है जब KillerScan अपने .deb या .rpm पैकेज से इंस्टॉल हो। PDF रिपोर्ट निर्यात करने और रिपोर्ट को नोट के रूप में सहेजने वाले टूल के लिए Windows चाहिए। <a href=\"https://killertools.net/mcp\">Linux के लिए डाउनलोड और सेटअप</a>"
  ],
  "id": [
      "KillerMCP juga berjalan di Linux 64-bit. Di sana, KillerMCP mendeteksi KillerScan saat KillerScan dipasang dari paket .deb atau .rpm-nya. Alat untuk mengekspor laporan PDF dan menyimpan laporan sebagai catatan memerlukan Windows. <a href=\"https://killertools.net/mcp\">Unduhan dan penyiapan untuk Linux</a>"
  ]
  };
  Object.keys(texts).forEach(function (locale) {
    if (!I18N[locale]) return;
    keys.forEach(function (key, i) { I18N[locale][key] = texts[locale][i]; });
  });

  // The merged cards under What it can do.
  var cardKeys = ["mcp_card_host_t", "mcp_card_host_b", "mcp_card_mac_x", "mcp_card_past_t", "mcp_card_past_b", "mcp_card_past_x", "mcp_card_rep_t", "mcp_card_rep_b", "mcp_card_rep_x"];
  var cards = {
  "es": [
      "Analizar, hacer ping o trazar un equipo",
      "Analizar a fondo un equipo IPv4, incluidos los puertos 1 a 1024, medir la latencia y la pérdida de paquetes, o trazar la ruta hasta él.",
      "killer busca el fabricante de 00:1A:2B:3C:4D:5E",
      "Ubicaciones e Historial",
      "Listar tus ubicaciones guardadas y los escaneos anteriores, leer los dispositivos de un escaneo o ver qué cambió desde su referencia.",
      "killer muestra mis escaneos guardados",
      "Guardar un informe",
      "Escanear una red y guardar un informe HTML, un PDF con una tabla de dispositivos o una nota de KillerNotes.",
      "killer escanea mi red y guarda un informe PDF"
  ],
  "fr": [
      "Analyser, pinguer ou tracer un hôte",
      "Analyser en profondeur un hôte IPv4, y compris les ports 1 à 1024, mesurer la latence et la perte de paquets, ou tracer la route jusqu'à lui.",
      "killer trouve le fabricant de 00:1A:2B:3C:4D:5E",
      "Emplacements et Historique",
      "Lister vos emplacements enregistrés et les analyses passées, lire les appareils d'une analyse ou voir ce qui a changé depuis sa référence.",
      "killer montre mes analyses enregistrées",
      "Enregistrer un rapport",
      "Analyser un réseau et enregistrer un rapport HTML, un PDF avec un tableau des appareils ou une note KillerNotes.",
      "killer analyse mon réseau et enregistre un rapport PDF"
  ],
  "de": [
      "Einen Host untersuchen, anpingen oder verfolgen",
      "Einen IPv4-Host gründlich untersuchen, einschließlich der Ports 1 bis 1024, Latenz und Paketverlust messen oder die Route zu ihm verfolgen.",
      "killer schlage den Hersteller von 00:1A:2B:3C:4D:5E nach",
      "Standorte und Verlauf",
      "Ihre gespeicherten Standorte und früheren Scans auflisten, die Geräte eines Scans lesen oder sehen, was sich seit seiner Basislinie geändert hat.",
      "killer zeige meine gespeicherten Scans",
      "Einen Bericht speichern",
      "Ein Netzwerk scannen und einen HTML-Bericht, eine PDF mit einer Gerätetabelle oder eine KillerNotes-Notiz speichern.",
      "killer scanne mein Netzwerk und speichere einen PDF-Bericht"
  ],
  "it": [
      "Analizzare, pingare o tracciare un host",
      "Analizzare a fondo un host IPv4, incluse le porte da 1 a 1024, misurare latenza e perdita di pacchetti o tracciare il percorso per raggiungerlo.",
      "killer cerca il produttore di 00:1A:2B:3C:4D:5E",
      "Posizioni e Cronologia",
      "Elencare le posizioni salvate e le scansioni passate, leggere i dispositivi di una scansione o vedere che cosa è cambiato rispetto alla sua base.",
      "killer mostra le mie scansioni salvate",
      "Salvare un report",
      "Scansionare una rete e salvare un report HTML, un PDF con una tabella dei dispositivi o una nota di KillerNotes.",
      "killer scansiona la mia rete e salva un report PDF"
  ],
  "pt": [
      "Sondar, pingar ou rastrear um host",
      "Sondar a fundo um host IPv4, incluindo as portas 1 a 1024, medir latência e perda de pacotes ou rastrear a rota até ele.",
      "killer consulte o fabricante de 00:1A:2B:3C:4D:5E",
      "Locais e Histórico",
      "Listar seus locais salvos e as varreduras anteriores, ler os dispositivos de uma varredura ou ver o que mudou desde a sua base.",
      "killer mostre minhas varreduras salvas",
      "Salvar um relatório",
      "Escanear uma rede e salvar um relatório HTML, um PDF com uma tabela de dispositivos ou uma nota do KillerNotes.",
      "killer escaneie minha rede e salve um relatório PDF"
  ],
  "nb": [
      "Undersøk, ping eller spor én vert",
      "Undersøk én IPv4-vert grundig, inkludert port 1 til 1024, mål ventetid og pakketap, eller spor ruten til den.",
      "killer slå opp produsenten av 00:1A:2B:3C:4D:5E",
      "Steder og logg",
      "List de lagrede stedene dine og tidligere skanninger, les enhetene fra én skanning, eller se hva som har endret seg siden grunnlinjen.",
      "killer vis de lagrede skanningene mine",
      "Lagre en rapport",
      "Skann et nettverk og lagre en HTML-rapport, en PDF med en enhetstabell eller et KillerNotes-notat.",
      "killer skann nettverket mitt og lagre en PDF-rapport"
  ],
  "sv": [
      "Undersök, pinga eller spåra en värd",
      "Djupundersök en IPv4-värd, inklusive portarna 1 till 1024, mät latens och paketförlust, eller spåra rutten till den.",
      "killer slå upp tillverkaren av 00:1A:2B:3C:4D:5E",
      "Platser och Historik",
      "Lista dina sparade platser och tidigare skanningar, läs enheterna från en skanning eller se vad som har ändrats sedan dess baslinje.",
      "killer visa mina sparade skanningar",
      "Spara en rapport",
      "Skanna ett nätverk och spara en HTML-rapport, en PDF med en enhetstabell eller en KillerNotes-anteckning.",
      "killer skanna mitt nätverk och spara en PDF-rapport"
  ],
  "pl": [
      "Badanie, ping lub śledzenie trasy hosta",
      "Dokładnie bada jeden host IPv4, w tym porty od 1 do 1024, mierzy opóźnienie i utratę pakietów albo śledzi trasę do niego.",
      "killer sprawdź producenta 00:1A:2B:3C:4D:5E",
      "Lokalizacje i Historia",
      "Wyświetla zapisane lokalizacje i wcześniejsze skanowania, odczytuje urządzenia z jednego skanowania albo pokazuje, co zmieniło się od jego punktu odniesienia.",
      "killer pokaż moje zapisane skanowania",
      "Zapis raportu",
      "Skanuje sieć i zapisuje raport HTML, PDF z tabelą urządzeń albo notatkę w KillerNotes.",
      "killer przeskanuj moją sieć i zapisz raport PDF"
  ],
  "cs": [
      "Kontrola, ping nebo trasa hostitele",
      "Důkladně prověří jednoho hostitele IPv4 včetně portů 1 až 1024, změří latenci a ztrátu paketů nebo vysleduje trasu k němu.",
      "killer vyhledej výrobce 00:1A:2B:3C:4D:5E",
      "Umístění a Historie",
      "Vypíše uložená umístění a dřívější skenování, přečte zařízení jednoho skenování nebo ukáže, co se změnilo od jeho výchozího stavu.",
      "killer ukaž moje uložená skenování",
      "Uložení zprávy",
      "Prohledá síť a uloží zprávu HTML, PDF s tabulkou zařízení nebo poznámku v KillerNotes.",
      "killer prohledej moji síť a ulož zprávu PDF"
  ],
  "sl": [
      "Preveri, pingaj ali sledi gostitelju",
      "Podrobno preveri enega gostitelja IPv4, vključno z vrati od 1 do 1024, izmeri zakasnitev in izgubo paketov ali sledi poti do njega.",
      "killer poišči proizvajalca za 00:1A:2B:3C:4D:5E",
      "Lokacije in Zgodovina",
      "Izpiši shranjene lokacije in pretekle preglede, preberi naprave enega pregleda ali poglej, kaj se je spremenilo od njegovega osnovnega stanja.",
      "killer pokaži moje shranjene preglede",
      "Shrani poročilo",
      "Preglej omrežje in shrani poročilo HTML, PDF s tabelo naprav ali zapisek v KillerNotes.",
      "killer preglej moje omrežje in shrani poročilo PDF"
  ],
  "hu": [
      "Egy gép vizsgálata, pingelése vagy útvonala",
      "Egy IPv4-es gép alapos vizsgálata, beleértve az 1 és 1024 közötti portokat, a késleltetés és a csomagvesztés mérése, vagy a hozzá vezető útvonal követése.",
      "killer keresd meg a 00:1A:2B:3C:4D:5E gyártóját",
      "Helyek és Előzmények",
      "A mentett helyek és korábbi vizsgálatok listázása, egy vizsgálat eszközeinek beolvasása, vagy annak megtekintése, mi változott az alapállapota óta.",
      "killer mutasd a mentett vizsgálataimat",
      "Jelentés mentése",
      "Hálózat vizsgálata, majd HTML-jelentés, eszköztáblázatot tartalmazó PDF vagy KillerNotes-jegyzet mentése.",
      "killer vizsgáld át a hálózatomat és ments egy PDF-jelentést"
  ],
  "tr": [
      "Bir cihazı inceleme, pingleme veya izleme",
      "Tek bir IPv4 cihazını 1 ile 1024 arasındaki bağlantı noktaları dahil derinlemesine inceler, gecikmeyi ve paket kaybını ölçer ya da ona giden rotayı izler.",
      "killer 00:1A:2B:3C:4D:5E üreticisini bul",
      "Konumlar ve Geçmiş",
      "Kayıtlı konumlarınızı ve geçmiş taramaları listeler, bir taramanın cihazlarını okur ya da temel çizgisinden bu yana nelerin değiştiğini gösterir.",
      "killer kayıtlı taramalarımı göster",
      "Rapor kaydetme",
      "Bir ağı tarar ve HTML raporu, cihaz tablosu içeren bir PDF ya da bir KillerNotes notu kaydeder.",
      "killer ağımı tara ve bir PDF raporu kaydet"
  ],
  "ru": [
      "Проверка, пинг или трассировка узла",
      "Глубоко проверяет один узел IPv4, включая порты с 1 по 1024, измеряет задержку и потерю пакетов или прослеживает маршрут до него.",
      "killer найди производителя 00:1A:2B:3C:4D:5E",
      "Расположения и история",
      "Выводит сохранённые расположения и прошлые сканирования, читает устройства одного сканирования или показывает, что изменилось с момента его базового списка.",
      "killer покажи мои сохранённые сканирования",
      "Сохранение отчёта",
      "Сканирует сеть и сохраняет отчёт HTML, PDF с таблицей устройств или заметку KillerNotes.",
      "killer просканируй мою сеть и сохрани отчёт PDF"
  ],
  "uk": [
      "Перевірка, пінг або трасування вузла",
      "Глибоко перевіряє один вузол IPv4, зокрема порти з 1 до 1024, вимірює затримку й втрату пакетів або простежує маршрут до нього.",
      "killer знайди виробника 00:1A:2B:3C:4D:5E",
      "Розташування та історія",
      "Показує збережені розташування й минулі сканування, читає пристрої одного сканування або показує, що змінилося від його базового списку.",
      "killer покажи мої збережені сканування",
      "Збереження звіту",
      "Сканує мережу й зберігає звіт HTML, PDF із таблицею пристроїв або нотатку KillerNotes.",
      "killer проскануй мою мережу й збережи звіт PDF"
  ],
  "kk": [
      "Хостты тексеру, пинг немесе бағытын қадағалау",
      "Бір IPv4 хостын 1 мен 1024 аралығындағы порттарымен бірге терең тексереді, кідірісті және пакет жоғалуын өлшейді немесе оған дейінгі бағытты қадағалайды.",
      "killer 00:1A:2B:3C:4D:5E өндірушісін тап",
      "Орындар және Тарих",
      "Сақталған орындарды және бұрынғы сканерлеулерді тізімдейді, бір сканерлеудің құрылғыларын оқиды немесе оның базалық тізімінен бері не өзгергенін көрсетеді.",
      "killer сақталған сканерлеулерімді көрсет",
      "Есепті сақтау",
      "Желіні сканерлеп, HTML есебін, құрылғылар кестесі бар PDF файлын немесе KillerNotes жазбасын сақтайды.",
      "killer желімді сканерлеп, PDF есебін сақта"
  ],
  "vi": [
      "Dò, ping hoặc dò đường tới một máy",
      "Dò sâu một máy IPv4, gồm cả các cổng 1 đến 1024, đo độ trễ và tỷ lệ mất gói, hoặc dò đường tới máy đó.",
      "killer tra nhà sản xuất của 00:1A:2B:3C:4D:5E",
      "Vị trí và Lịch sử",
      "Liệt kê các vị trí đã lưu và các lần quét trước, đọc thiết bị của một lần quét, hoặc xem những gì đã thay đổi kể từ danh sách cơ sở của nó.",
      "killer cho xem các lần quét đã lưu của tôi",
      "Lưu báo cáo",
      "Quét một mạng và lưu báo cáo HTML, tệp PDF có bảng thiết bị hoặc ghi chú KillerNotes.",
      "killer quét mạng của tôi và lưu báo cáo PDF"
  ],
  "id": [
      "Probe, ping, atau lacak satu host",
      "Probe mendalam satu host IPv4, termasuk port 1 sampai 1024, ukur latensi dan kehilangan paket, atau lacak rute ke host itu.",
      "killer cari vendor 00:1A:2B:3C:4D:5E",
      "Lokasi dan Riwayat",
      "Daftarkan Lokasi tersimpan dan pemindaian sebelumnya, baca perangkat dari satu pemindaian, atau lihat apa yang berubah sejak acuannya.",
      "killer tampilkan pemindaian tersimpan saya",
      "Simpan laporan",
      "Pindai jaringan dan simpan laporan HTML, PDF dengan tabel perangkat, atau catatan KillerNotes.",
      "killer pindai jaringan saya dan simpan laporan PDF"
  ],
  "ja": [
      "1 台のホストの調査、ping、経路追跡",
      "1 台の IPv4 ホストをポート 1 から 1024 も含めて詳しく調査したり、遅延とパケット損失を測ったり、そこまでの経路を追跡したりします。",
      "killer 00:1A:2B:3C:4D:5E のベンダーを調べて",
      "場所と履歴",
      "保存済みの場所と過去のスキャンを一覧表示し、1 回分のスキャンのデバイスを読み取るか、その基準からの変化を表示します。",
      "killer 保存済みのスキャンを見せて",
      "レポートの保存",
      "ネットワークをスキャンし、HTML レポート、デバイス表を含む PDF、または KillerNotes のノートを保存します。",
      "killer ネットワークをスキャンして PDF レポートを保存して"
  ],
  "ko": [
      "호스트 하나 조사, ping 또는 경로 추적",
      "포트 1부터 1024까지 포함해 IPv4 호스트 하나를 정밀 조사하거나, 지연 시간과 패킷 손실을 측정하거나, 그 호스트까지의 경로를 추적합니다.",
      "killer 00:1A:2B:3C:4D:5E 제조업체 조회해 줘",
      "위치 및 기록",
      "저장된 위치와 지난 스캔을 나열하고, 스캔 하나의 장치를 읽거나, 그 기준선 이후 바뀐 내용을 확인합니다.",
      "killer 저장된 스캔 보여 줘",
      "보고서 저장",
      "네트워크를 스캔하고 HTML 보고서, 장치 표가 포함된 PDF 또는 KillerNotes 메모를 저장합니다.",
      "killer 내 네트워크를 스캔하고 PDF 보고서로 저장해 줘"
  ],
  "zh-cn": [
      "探测、ping 或追踪单台主机",
      "深度探测一台 IPv4 主机（包括端口 1 到 1024），测量延迟和丢包，或追踪到它的路由。",
      "killer 查询 00:1A:2B:3C:4D:5E 的厂商",
      "位置和历史记录",
      "列出已保存的位置和过去的扫描，读取某次扫描的设备，或查看自其基线以来的变化。",
      "killer 显示我保存的扫描",
      "保存报告",
      "扫描网络并保存 HTML 报告、带设备表格的 PDF 或 KillerNotes 笔记。",
      "killer 扫描我的网络并保存 PDF 报告"
  ],
  "zh": [
      "探測、ping 或追蹤單臺主機",
      "深度探測一臺 IPv4 主機（包括連接埠 1 到 1024），測量延遲和丟包，或追蹤到它的路由。",
      "killer 查詢 00:1A:2B:3C:4D:5E 的廠商",
      "位置和歷史記錄",
      "列出已儲存的位置和過去的掃描，讀取某次掃描的裝置，或查看自其基準以來的變更。",
      "killer 顯示我儲存的掃描",
      "儲存報告",
      "掃描網路並儲存 HTML 報告、含裝置表格的 PDF 或 KillerNotes 筆記。",
      "killer 掃描我的網路並儲存 PDF 報告"
  ],
  "bn": [
      "একটি হোস্ট পরীক্ষা, পিং বা ট্রেস",
      "পোর্ট 1 থেকে 1024 সহ একটি IPv4 হোস্ট গভীরভাবে পরীক্ষা করে, ল্যাটেন্সি ও প্যাকেট হারানো মাপে, অথবা সেটি পর্যন্ত রুট ট্রেস করে।",
      "killer 00:1A:2B:3C:4D:5E-এর নির্মাতা খোঁজো",
      "অবস্থান ও ইতিহাস",
      "আপনার সংরক্ষিত অবস্থান ও আগের স্ক্যানগুলোর তালিকা দেয়, একটি স্ক্যানের ডিভাইস পড়ে, অথবা তার বেসলাইনের পর থেকে কী বদলেছে তা দেখায়।",
      "killer আমার সংরক্ষিত স্ক্যানগুলো দেখাও",
      "রিপোর্ট সংরক্ষণ",
      "একটি নেটওয়ার্ক স্ক্যান করে HTML রিপোর্ট, ডিভাইস টেবিলসহ PDF বা KillerNotes নোট সংরক্ষণ করে।",
      "killer আমার নেটওয়ার্ক স্ক্যান করে একটি PDF রিপোর্ট সংরক্ষণ করো"
  ],
  "hi": [
      "एक होस्ट की जाँच, पिंग या ट्रेस",
      "पोर्ट 1 से 1024 सहित किसी एक IPv4 होस्ट की गहरी जाँच करें, विलंबता और पैकेट हानि मापें, या उस तक का रूट ट्रेस करें।",
      "killer 00:1A:2B:3C:4D:5E का विक्रेता खोजो",
      "स्थान और इतिहास",
      "अपने सहेजे गए स्थान और पिछले स्कैन सूचीबद्ध करें, किसी एक स्कैन के डिवाइस पढ़ें, या देखें कि उसकी आधार रेखा के बाद क्या बदला।",
      "killer मेरे सहेजे गए स्कैन दिखाओ",
      "रिपोर्ट सहेजें",
      "नेटवर्क स्कैन करें और HTML रिपोर्ट, डिवाइस तालिका वाली PDF या KillerNotes नोट सहेजें।",
      "killer मेरा नेटवर्क स्कैन करो और PDF रिपोर्ट सहेजो"
  ],
  "ar": [
      "فحص مضيف واحد أو اختبار اتصاله أو تتبّع مساره",
      "يفحص مضيف IPv4 واحدًا فحصًا معمّقًا، بما في ذلك المنافذ من 1 إلى 1024، أو يقيس زمن الاستجابة وفقدان الحزم، أو يتتبّع المسار إليه.",
      "killer ابحث عن الشركة المصنّعة للعنوان 00:1A:2B:3C:4D:5E",
      "المواقع والسجل",
      "يعرض المواقع المحفوظة والفحوص السابقة، أو يقرأ أجهزة فحص واحد، أو يوضح ما تغيّر منذ خط الأساس الخاص به.",
      "killer اعرض فحوصي المحفوظة",
      "حفظ تقرير",
      "يفحص شبكة ويحفظ تقرير HTML أو ملف PDF مع جدول للأجهزة أو ملاحظة في KillerNotes.",
      "killer افحص شبكتي واحفظ تقرير PDF"
  ],
  "he": [
      "בדיקה, פינג או מעקב מסלול למארח אחד",
      "בדיקה מעמיקה של מארח IPv4 אחד, כולל הפורטים 1 עד 1024, מדידת השהיה ואובדן חבילות, או מעקב אחר המסלול אליו.",
      "killer חפש את היצרן של 00:1A:2B:3C:4D:5E",
      "מיקומים והיסטוריה",
      "הצגת המיקומים השמורים והסריקות הקודמות, קריאת המכשירים מסריקה אחת, או הצגת מה שהשתנה מאז קו הבסיס שלה.",
      "killer הצג את הסריקות השמורות שלי",
      "שמירת דוח",
      "סריקת רשת ושמירת דוח HTML, קובץ PDF עם טבלת מכשירים או הערה ב-KillerNotes.",
      "killer סרוק את הרשת שלי ושמור דוח PDF"
  ],
  "fa": [
      "کاوش، پینگ یا ردیابی یک میزبان",
      "یک میزبان IPv4 را همراه با پورت‌های 1 تا 1024 عمیق می‌کاود، تأخیر و از دست رفتن بسته را اندازه می‌گیرد، یا مسیر رسیدن به آن را ردیابی می‌کند.",
      "killer سازنده 00:1A:2B:3C:4D:5E را پیدا کن",
      "مکان‌ها و تاریخچه",
      "مکان‌های ذخیره‌شده و اسکن‌های گذشته را فهرست می‌کند، دستگاه‌های یک اسکن را می‌خواند، یا نشان می‌دهد از خط پایه آن چه تغییر کرده است.",
      "killer اسکن‌های ذخیره‌شده‌ام را نشان بده",
      "ذخیره گزارش",
      "یک شبکه را اسکن می‌کند و گزارش HTML، یک PDF همراه با جدول دستگاه‌ها یا یک یادداشت KillerNotes ذخیره می‌کند.",
      "killer شبکه‌ام را اسکن کن و گزارش PDF ذخیره کن"
  ],
  "ur": [
      "ایک ہوسٹ کی جانچ، پنگ یا ٹریس",
      "پورٹ 1 سے 1024 سمیت کسی ایک IPv4 ہوسٹ کی گہری جانچ کریں، تاخیر اور پیکٹ کا نقصان ناپیں، یا اس تک کا راستہ ٹریس کریں۔",
      "killer 00:1A:2B:3C:4D:5E کا وینڈر تلاش کرو",
      "مقامات اور تاریخ",
      "اپنے محفوظ مقامات اور پچھلے اسکینز کی فہرست دیکھیں، کسی ایک اسکین کی ڈیوائسز پڑھیں، یا دیکھیں کہ اس کی بنیادی لائن کے بعد کیا بدلا۔",
      "killer میرے محفوظ اسکینز دکھاؤ",
      "رپورٹ محفوظ کریں",
      "نیٹ ورک اسکین کریں اور HTML رپورٹ، ڈیوائس ٹیبل والی PDF یا KillerNotes کا نوٹ محفوظ کریں۔",
      "killer میرا نیٹ ورک اسکین کرو اور PDF رپورٹ محفوظ کرو"
  ]
  };
  Object.keys(cards).forEach(function (locale) {
    if (!I18N[locale]) return;
    cardKeys.forEach(function (key, i) { I18N[locale][key] = cards[locale][i]; });
  });
}());
