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
}());
