// The download and checksum strings of KillerScan's front page, in every language. The English text is in index.html.
(function () {
  var keys = ["lin_get", "ui_checksums", "sums_open", "sums_h", "sums_note", "sums_close"];
  var texts = {
  "es": [
    "Descargar para Linux",
    "sumas de verificación",
    "SHA-256 de cada archivo",
    "Sumas de verificación SHA-256",
    "La versión en GitHub incluye los mismos números en SHA256SUMS.txt.",
    "Cerrar"
  ],
  "fr": [
    "Télécharger pour Linux",
    "sommes de contrôle",
    "SHA-256 de chaque fichier",
    "Sommes de contrôle SHA-256",
    "La version sur GitHub donne les mêmes valeurs dans SHA256SUMS.txt.",
    "Fermer"
  ],
  "de": [
    "Für Linux herunterladen",
    "Prüfsummen",
    "SHA-256 jeder Datei",
    "SHA-256-Prüfsummen",
    "Das Release auf GitHub enthält dieselben Werte in SHA256SUMS.txt.",
    "Schließen"
  ],
  "cs": [
    "Stáhnout pro Linux",
    "kontrolní součty",
    "SHA-256 každého souboru",
    "Kontrolní součty SHA-256",
    "Vydání na GitHubu uvádí stejné hodnoty v souboru SHA256SUMS.txt.",
    "Zavřít"
  ],
  "tr": [
    "Linux için İndir",
    "sağlama toplamları",
    "Her dosyanın SHA-256 değeri",
    "SHA-256 sağlama toplamları",
    "GitHub'daki sürüm aynı değerleri SHA256SUMS.txt dosyasında listeler.",
    "Kapat"
  ],
  "vi": [
    "Tải về cho Linux",
    "tổng kiểm",
    "SHA-256 của từng tệp",
    "Tổng kiểm SHA-256",
    "Bản phát hành trên GitHub liệt kê cùng các giá trị này trong SHA256SUMS.txt.",
    "Đóng"
  ],
  "ja": [
    "Linux版をダウンロード",
    "チェックサム",
    "すべてのファイルの SHA-256",
    "SHA-256 チェックサム",
    "GitHub のリリースにも、同じ値が SHA256SUMS.txt として載っています。",
    "閉じる"
  ],
  "pl": [
    "Pobierz na Linuxa",
    "sumy kontrolne",
    "SHA-256 każdego pliku",
    "Sumy kontrolne SHA-256",
    "Wydanie na GitHubie zawiera te same wartości w pliku SHA256SUMS.txt.",
    "Zamknij"
  ],
  "bn": [
    "Linux-এর জন্য ডাউনলোড করুন",
    "চেকসাম",
    "প্রতিটি ফাইলের SHA-256",
    "SHA-256 চেকসাম",
    "GitHub-এর রিলিজে একই মানগুলো SHA256SUMS.txt-এ দেওয়া আছে।",
    "বন্ধ করুন"
  ],
  "zh-CN": [
    "下载 Linux 版",
    "校验和",
    "每个文件的 SHA-256",
    "SHA-256 校验和",
    "GitHub 上的发布页也在 SHA256SUMS.txt 中列出了相同的数值。",
    "关闭"
  ],
  "zh-TW": [
    "下載 Linux 版",
    "檢查碼",
    "每個檔案的 SHA-256",
    "SHA-256 檢查碼",
    "GitHub 上的發行版本也在 SHA256SUMS.txt 中列出了相同的數值。",
    "關閉"
  ],
  "hu": [
    "Letöltés Linuxra",
    "ellenőrző összegek",
    "Minden fájl SHA-256 értéke",
    "SHA-256 ellenőrző összegek",
    "A GitHubon a kiadás ugyanezeket az értékeket sorolja fel az SHA256SUMS.txt fájlban.",
    "Bezárás"
  ],
  "it": [
    "Scarica per Linux",
    "checksum",
    "SHA-256 di ogni file",
    "Checksum SHA-256",
    "La release su GitHub riporta gli stessi valori in SHA256SUMS.txt.",
    "Chiudi"
  ],
  "ru": [
    "Скачать для Linux",
    "контрольные суммы",
    "SHA-256 каждого файла",
    "Контрольные суммы SHA-256",
    "Релиз на GitHub содержит те же значения в файле SHA256SUMS.txt.",
    "Закрыть"
  ],
  "uk": [
    "Завантажити для Linux",
    "контрольні суми",
    "SHA-256 кожного файлу",
    "Контрольні суми SHA-256",
    "Реліз на GitHub містить ті самі значення у файлі SHA256SUMS.txt.",
    "Закрити"
  ],
  "nb": [
    "Last ned for Linux",
    "sjekksummer",
    "SHA-256 for hver fil",
    "SHA-256-sjekksummer",
    "Utgivelsen på GitHub har de samme verdiene i SHA256SUMS.txt.",
    "Lukk"
  ],
  "pt": [
    "Baixar para Linux",
    "somas de verificação",
    "SHA-256 de cada arquivo",
    "Somas de verificação SHA-256",
    "A versão no GitHub lista os mesmos valores em SHA256SUMS.txt.",
    "Fechar"
  ],
  "kk": [
    "Linux үшін жүктеу",
    "бақылау сомалары",
    "Әр файлдың SHA-256 мәні",
    "SHA-256 бақылау сомалары",
    "GitHub-тағы релизде де дәл сол мәндер SHA256SUMS.txt файлында берілген.",
    "Жабу"
  ],
  "sl": [
    "Prenesi za Linux",
    "nadzorne vsote",
    "SHA-256 vsake datoteke",
    "Nadzorne vsote SHA-256",
    "Izdaja na GitHubu navaja enake vrednosti v datoteki SHA256SUMS.txt.",
    "Zapri"
  ],
  "sv": [
    "Ladda ned för Linux",
    "Kontrollsummor",
    "SHA-256 för varje fil",
    "SHA-256-kontrollsummor",
    "Utgåvan på GitHub listar samma värden i SHA256SUMS.txt.",
    "Stäng"
  ],
  "ko": [
    "Linux용 다운로드",
    "체크섬",
    "모든 파일의 SHA-256",
    "SHA-256 체크섬",
    "GitHub의 릴리스에도 같은 값이 SHA256SUMS.txt에 나와 있습니다.",
    "닫기"
  ],
  "ar": [
    "تنزيل لنظام Linux",
    "المجاميع الاختبارية",
    "‏SHA-256 لكل ملف",
    "المجاميع الاختبارية SHA-256",
    "يعرض إصدار GitHub القيم نفسها في الملف SHA256SUMS.txt.",
    "إغلاق"
  ],
  "he": [
    "הורדה ל-Linux",
    "סכומי ביקורת",
    "‏SHA-256 של כל קובץ",
    "סכומי ביקורת SHA-256",
    "המהדורה ב-GitHub מפרטת את אותם ערכים בקובץ SHA256SUMS.txt.",
    "סגירה"
  ],
  "fa": [
    "دانلود برای Linux",
    "چک‌سام",
    "‏SHA-256 هر فایل",
    "چک‌سام‌های SHA-256",
    "نسخهٔ منتشرشده در GitHub همین مقادیر را در SHA256SUMS.txt فهرست کرده است.",
    "بستن"
  ],
  "ur": [
    "‏Linux کے لیے ڈاؤن لوڈ کریں",
    "چیک سم",
    "ہر فائل کا SHA-256",
    "‏SHA-256 چیک سمز",
    "‏GitHub پر ریلیز میں یہی قدریں SHA256SUMS.txt میں درج ہیں۔",
    "بند کریں"
  ],
  "hi": [
    "Linux के लिए डाउनलोड करें",
    "चेकसम",
    "हर फ़ाइल का SHA-256",
    "SHA-256 चेकसम",
    "GitHub पर रिलीज़ में यही मान SHA256SUMS.txt में दिए गए हैं।",
    "बंद करें"
  ],
  "id": [
    "Unduh untuk Linux",
    "Checksum",
    "SHA-256 setiap berkas",
    "Checksum SHA-256",
    "Rilis di GitHub mencantumkan nilai yang sama di SHA256SUMS.txt.",
    "Tutup"
  ]
  };
  Object.keys(texts).forEach(function (locale) {
    if (!I18N[locale]) return;
    keys.forEach(function (key, i) { I18N[locale][key] = texts[locale][i]; });
  });
}());
