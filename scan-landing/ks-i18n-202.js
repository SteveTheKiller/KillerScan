// KillerScan 2.0.2: what a command line scan does at its /timeout, in every language: the /timeout row and the exit codes
// 1 and 4 in help.html. And the terminal's short commands on Linux, Autohide rail and the Animations switch. The English text is in the page. Load after ks-i18n-201.js,
// whose older texts these replace or add to.
(function () {
  var keys = ["tk_cli_progress", "tk_cli_exit1", "tk_cli_exit4"];
  var texts = {
    "ru": [
      "Сообщать о состоянии каждые пять процентов или останавливаться через N секунд. Сканирование, которому не хватило времени, всё равно выдаёт найденные устройства.",
      "Сканирование или экспорт завершились неудачей, либо сканирование было отменено.",
      "Время сканирования (<code>/timeout</code>) истекло. В выводе есть устройства, найденные к этому моменту, а сообщение называет те, что ещё не были проверены."
    ],
    "it": [
      "Riporta lo stato ogni cinque percento o si ferma dopo N secondi. Una scansione che esaurisce il tempo fornisce comunque i dispositivi trovati.",
      "La scansione o l'esportazione è fallita, oppure la scansione è stata annullata.",
      "La scansione ha esaurito il tempo (<code>/timeout</code>). L'output contiene i dispositivi trovati fino a quel momento e il messaggio indica quelli non ancora controllati."
    ],
    "hu": [
      "Ötszázalékonként jelzi az állapotot, vagy N másodperc után leáll. Az idejéből kifutó vizsgálat is megadja a megtalált eszközöket.",
      "A vizsgálat vagy az exportálás nem sikerült, vagy a vizsgálatot megszakították.",
      "A vizsgálat ideje (<code>/timeout</code>) lejárt. A kimenetben az addig megtalált eszközök szerepelnek, az üzenet pedig megnevezi azokat, amelyeket még nem ellenőrzött."
    ],
    "pl": [
      "Zgłasza postęp co pięć procent lub kończy pracę po N sekundach. Skanowanie, któremu zabrakło czasu, i tak podaje znalezione urządzenia.",
      "Skanowanie lub eksport nie powiodły się albo skanowanie zostało anulowane.",
      "Skanowaniu skończył się czas (<code>/timeout</code>). Wynik zawiera urządzenia znalezione do tej chwili, a komunikat wymienia te, które nie zostały jeszcze sprawdzone."
    ],
    "cs": [
      "Hlásí stav po každých pěti procentech nebo se po N sekundách zastaví. Skenování, kterému dojde čas, i tak vypíše nalezená zařízení.",
      "Skenování nebo export selhaly, nebo bylo skenování zrušeno.",
      "Skenování vypršel čas (<code>/timeout</code>). Výstup obsahuje zařízení nalezená do té chvíle a zpráva uvádí ta, která ještě nebyla zkontrolována."
    ],
    "es": [
      "Informa del estado cada cinco por ciento o se detiene a los N segundos. Un escaneo que se queda sin tiempo entrega igualmente los dispositivos encontrados.",
      "El escaneo o la exportación fallaron, o el escaneo se canceló.",
      "El escaneo se quedó sin tiempo (<code>/timeout</code>). La salida contiene los dispositivos encontrados hasta ese momento y el mensaje nombra los que aún no se habían comprobado."
    ],
    "de": [
      "Meldet den Status alle fünf Prozent oder hört nach N Sekunden auf. Ein Scan, dem die Zeit ausgeht, gibt trotzdem die gefundenen Geräte aus.",
      "Der Scan oder der Export ist fehlgeschlagen, oder der Scan wurde abgebrochen.",
      "Die Zeit des Scans (<code>/timeout</code>) ist abgelaufen. Die Ausgabe enthält die bis dahin gefundenen Geräte, und die Meldung nennt die, die noch nicht geprüft waren."
    ],
    "fr": [
      "Signale l'état tous les cinq pour cent, ou s'arrête après N secondes. Un scan à court de temps donne quand même les appareils trouvés.",
      "Le scan ou l'export a échoué, ou le scan a été annulé.",
      "Le délai du scan (<code>/timeout</code>) est écoulé. La sortie contient les appareils trouvés jusque-là, et le message nomme ceux qui n'étaient pas encore vérifiés."
    ],
    "tr": [
      "Her yüzde beşte durumu bildirir veya N saniye sonra durur. Süresi yetmeyen bir tarama, bulduğu cihazları yine de verir.",
      "Tarama veya dışa aktarma başarısız oldu ya da tarama iptal edildi.",
      "Taramanın süresi (<code>/timeout</code>) doldu. Çıktıda o ana kadar bulunan cihazlar yer alır, ileti de henüz denetlenmemiş olanları adıyla belirtir."
    ],
    "zh": [
      "每五個百分點回報一次狀態，或在 N 秒後停止。時間不夠的掃描仍會列出已找到的裝置。",
      "掃描或匯出失敗，或掃描已被取消。",
      "掃描時間（<code>/timeout</code>）已到。輸出包含到那時為止找到的裝置，訊息則會列出尚未檢查的裝置。"
    ],
    "zh-cn": [
      "每五个百分点报告一次状态，或在 N 秒后停止。时间不够的扫描仍会列出已找到的设备。",
      "扫描或导出失败，或扫描已被取消。",
      "扫描时间（<code>/timeout</code>）已到。输出包含到那时为止找到的设备，消息则会列出尚未检查的设备。"
    ],
    "bn": [
      "প্রতি পাঁচ শতাংশে অবস্থা জানায়, বা N সেকেন্ড পরে থামে। সময় ফুরিয়ে গেলেও স্ক্যান খুঁজে পাওয়া ডিভাইসগুলো দেয়।",
      "স্ক্যান বা রপ্তানি ব্যর্থ হয়েছে, অথবা স্ক্যান বাতিল করা হয়েছে।",
      "স্ক্যানের সময় (<code>/timeout</code>) শেষ হয়েছে। আউটপুটে ততক্ষণে পাওয়া ডিভাইসগুলো থাকে, আর যেগুলো তখনো পরীক্ষা করা হয়নি বার্তায় সেগুলোর নাম থাকে।"
    ],
    "ja": [
      "5 パーセントごとに状態を報告するか、N 秒後に停止します。時間切れになったスキャンも、見つけたデバイスは出力します。",
      "スキャンまたはエクスポートが失敗したか、スキャンが中断されました。",
      "スキャンが時間切れ（<code>/timeout</code>）になりました。出力にはそれまでに見つかったデバイスが含まれ、まだ確認していないデバイスはメッセージに示されます。"
    ],
    "kk": [
      "Күйді әр бес пайыз сайын хабарлайды немесе N секундтан кейін тоқтайды. Уақыты жетпеген сканерлеу табылған құрылғыларды бәрібір береді.",
      "Сканерлеу немесе экспорт сәтсіз болды, не сканерлеу тоқтатылды.",
      "Сканерлеу уақыты (<code>/timeout</code>) бітті. Шығыста сол сәтке дейін табылған құрылғылар бар, ал хабарлама әлі тексерілмегендерін атайды."
    ],
    "vi": [
      "Báo cáo trạng thái mỗi năm phần trăm hoặc dừng sau N giây. Lần quét hết giờ vẫn đưa ra các thiết bị đã tìm thấy.",
      "Quét hoặc xuất thất bại, hoặc quét đã bị hủy.",
      "Lần quét đã hết giờ (<code>/timeout</code>). Đầu ra có các thiết bị tìm thấy đến lúc đó, còn thông báo nêu tên những thiết bị chưa được kiểm tra."
    ],
    "uk": [
      "Повідомляти про стан кожні п'ять відсотків або зупинятися через N секунд. Сканування, якому забракло часу, все одно видає знайдені пристрої.",
      "Сканування або експорт завершилися невдачею, або сканування було скасовано.",
      "Час сканування (<code>/timeout</code>) вичерпано. У виводі є пристрої, знайдені до цього моменту, а повідомлення називає ті, що ще не були перевірені."
    ],
    "nb": [
      "Rapporterer status for hver femte prosent eller stopper etter N sekunder. En skanning som går tom for tid, gir deg likevel enhetene den fant.",
      "Skanningen eller eksporten mislyktes, eller skanningen ble avbrutt.",
      "Skanningen gikk tom for tid (<code>/timeout</code>). Utdataene har enhetene som var funnet da, og meldingen nevner dem som ikke var sjekket ennå."
    ],
    "pt": [
      "Informa o status a cada cinco por cento ou para após N segundos. Uma varredura que fica sem tempo ainda entrega os dispositivos encontrados.",
      "A varredura ou a exportação falhou, ou a varredura foi cancelada.",
      "O tempo da varredura (<code>/timeout</code>) acabou. A saída traz os dispositivos encontrados até ali, e a mensagem cita os que ainda não tinham sido verificados."
    ],
    "sl": [
      "Sporoči napredek na vsakih pet odstotkov ali se ustavi po N sekundah. Pregled, ki mu zmanjka časa, vseeno izpiše najdene naprave.",
      "Pregled ali izvoz ni uspel oziroma je bil pregled preklican.",
      "Pregledu je potekel čas (<code>/timeout</code>). Izpis vsebuje do takrat najdene naprave, sporočilo pa navede tiste, ki še niso bile preverjene."
    ],
    "sv": [
      "Rapporterar status var femte procent eller stoppar efter N sekunder. En skanning som får slut på tid ger ändå de enheter den hittade.",
      "Skanningen eller exporten misslyckades, eller så avbröts skanningen.",
      "Skanningens tid (<code>/timeout</code>) tog slut. Utdata har de enheter som hittats dittills, och meddelandet nämner dem som inte hade kontrollerats än."
    ],
    "ko": [
      "5퍼센트마다 상태를 보고하거나 N초 뒤에 멈춥니다. 시간이 모자란 스캔도 찾은 장치는 그대로 출력합니다.",
      "스캔 또는 내보내기에 실패했거나 스캔이 취소되었습니다.",
      "스캔 시간(<code>/timeout</code>)이 다 되었습니다. 출력에는 그때까지 찾은 장치가 들어 있고, 아직 확인하지 않은 장치는 메시지에 표시됩니다."
    ],
    "ar": [
      "يبلّغ عن الحالة كل خمسة بالمئة أو يتوقف بعد N ثانية. والفحص الذي ينفد وقته يعطيك مع ذلك الأجهزة التي وجدها.",
      "فشل الفحص أو التصدير، أو أُلغي الفحص.",
      "انتهى وقت الفحص (<code>/timeout</code>). يتضمن الإخراج الأجهزة التي عُثر عليها حتى ذلك الحين، وتذكر الرسالة الأجهزة التي لم تُفحص بعد."
    ],
    "he": [
      "מדווח על המצב כל חמישה אחוזים או עוצר אחרי N שניות. סריקה שנגמר לה הזמן עדיין נותנת את המכשירים שמצאה.",
      "הסריקה או הייצוא נכשלו, או שהסריקה בוטלה.",
      "הזמן של הסריקה (<code>/timeout</code>) נגמר. הפלט כולל את המכשירים שנמצאו עד אז, וההודעה מציינת את אלה שעוד לא נבדקו."
    ],
    "fa": [
      "هر پنج درصد وضعیت را گزارش می‌کند یا پس از N ثانیه متوقف می‌شود. اسکنی که وقتش تمام شود، باز هم دستگاه‌های پیداشده را می‌دهد.",
      "اسکن یا خروجی ناموفق بود، یا اسکن لغو شد.",
      "زمان اسکن (<code>/timeout</code>) تمام شد. خروجی دستگاه‌های پیداشده تا آن لحظه را دارد و پیام، دستگاه‌هایی را که هنوز بررسی نشده‌اند نام می‌برد."
    ],
    "ur": [
      "ہر پانچ فیصد پر اسٹیٹس بتاتا ہے یا N سیکنڈ بعد رک جاتا ہے۔ جس اسکین کا وقت ختم ہو جائے وہ بھی ملے ہوئے آلات دے دیتا ہے۔",
      "اسکین یا برآمد ناکام ہو گئی، یا اسکین منسوخ کر دیا گیا۔",
      "اسکین کا وقت (<code>/timeout</code>) ختم ہو گیا۔ آؤٹ پٹ میں اس وقت تک ملے ہوئے آلات ہیں، اور پیغام ان آلات کے نام بتاتا ہے جن کی جانچ ابھی نہیں ہوئی تھی۔"
    ],
    "hi": [
      "हर पाँच प्रतिशत पर स्थिति बताता है या N सेकंड बाद रुक जाता है। जिस स्कैन का समय खत्म हो जाए, वह भी मिले हुए डिवाइस देता है।",
      "स्कैन या निर्यात विफल रहा, या स्कैन रद्द किया गया।",
      "स्कैन का समय (<code>/timeout</code>) खत्म हो गया। आउटपुट में तब तक मिले डिवाइस हैं, और संदेश उन डिवाइसों के नाम बताता है जिनकी जाँच अभी नहीं हुई थी।"
    ],
    "id": [
      "Melaporkan status setiap lima persen atau berhenti setelah N detik. Pemindaian yang kehabisan waktu tetap memberikan perangkat yang ditemukan.",
      "Pemindaian atau ekspor gagal, atau pemindaian dibatalkan.",
      "Waktu pemindaian (<code>/timeout</code>) habis. Keluarannya berisi perangkat yang ditemukan sampai saat itu, dan pesannya menyebutkan yang belum diperiksa."
    ]
  };
  Object.keys(texts).forEach(function (lang) {
    if (!I18N[lang]) return;
    keys.forEach(function (key, i) { I18N[lang][key] = texts[lang][i]; });
  });

  var linuxCommands = {
    "ru": "В Linux в терминале есть те же команды. Они запускают командную строку KillerScan и выводят текст, с её параметрами, например <code>scan --quick</code>, а <code>scan --json</code> служит для передачи данных другим программам. <code>watch</code> с адресом относится к KillerScan, всё остальное по-прежнему выполняет <code>watch</code> самого Linux. Если в вашем .bashrc есть команда с таким же именем, действует ваша.",
    "it": "Su Linux il terminale ha gli stessi comandi. Eseguono la riga di comando di KillerScan e mostrano testo, con le sue opzioni, come <code>scan --quick</code>; <code>scan --json</code> serve a passare i dati ad altri programmi. <code>watch</code> seguito da un indirizzo è quello di KillerScan, tutto il resto va ancora al <code>watch</code> di Linux. Se nel tuo .bashrc c'è un comando con lo stesso nome, vale il tuo.",
    "hu": "Linuxon a terminálban ugyanezek a parancsok vannak. A KillerScan parancssorát futtatják, és szöveget írnak ki, annak kapcsolóival, például <code>scan --quick</code>; a <code>scan --json</code> más programoknak adja át az adatokat. A címmel megadott <code>watch</code> a KillerScané, minden más továbbra is a Linux saját <code>watch</code> parancsához kerül. Ha a .bashrc fájlodban van azonos nevű parancs, a tiéd érvényesül.",
    "pl": "W Linuksie terminal ma te same polecenia. Uruchamiają wiersz poleceń KillerScan i wypisują tekst, z jego opcjami, na przykład <code>scan --quick</code>, a <code>scan --json</code> służy do przekazania danych innym programom. <code>watch</code> z adresem należy do KillerScan, a cała reszta nadal trafia do <code>watch</code> z Linuksa. Jeśli w Twoim .bashrc jest polecenie o tej samej nazwie, pierwszeństwo ma Twoje.",
    "cs": "V Linuxu má terminál stejné příkazy. Spouštějí příkazový řádek KillerScanu a vypisují text, s jeho volbami, například <code>scan --quick</code>; <code>scan --json</code> slouží k předání dat jiným programům. <code>watch</code> s adresou patří KillerScanu, všechno ostatní dál vyřizuje <code>watch</code> samotného Linuxu. Pokud je ve vašem .bashrc příkaz stejného jména, má přednost ten váš.",
    "es": "En Linux, la terminal tiene los mismos comandos. Ejecutan la línea de comandos de KillerScan y muestran texto, con sus opciones, como <code>scan --quick</code>; <code>scan --json</code> sirve para pasar los datos a otros programas. <code>watch</code> con una dirección es el de KillerScan, y todo lo demás sigue yendo al <code>watch</code> de Linux. Si en tu .bashrc hay un comando con el mismo nombre, prevalece el tuyo.",
    "de": "Unter Linux hat das Terminal dieselben Befehle. Sie rufen die Befehlszeile von KillerScan auf und geben Text aus, mit deren Optionen, etwa <code>scan --quick</code>. <code>scan --json</code> reicht die Daten an andere Programme weiter. <code>watch</code> mit einer Adresse gehört KillerScan, alles andere geht weiterhin an das <code>watch</code> von Linux. Steht in Ihrer .bashrc ein Befehl mit demselben Namen, gilt Ihrer.",
    "fr": "Sous Linux, le terminal a les mêmes commandes. Elles lancent la ligne de commande de KillerScan et affichent du texte, avec ses options, comme <code>scan --quick</code> ; <code>scan --json</code> sert à transmettre les données à d'autres programmes. <code>watch</code> suivi d'une adresse est celui de KillerScan, tout le reste va toujours au <code>watch</code> de Linux. Si votre .bashrc contient une commande du même nom, c'est la vôtre qui l'emporte.",
    "tr": "Linux'ta terminalde aynı komutlar vardır. KillerScan'in komut satırını çalıştırır ve metin yazdırırlar; <code>scan --quick</code> gibi seçenekleri de geçerlidir, <code>scan --json</code> ise verileri başka programlara aktarır. Adresle yazılan <code>watch</code> KillerScan'indir, geri kalan her şey yine Linux'un kendi <code>watch</code> komutuna gider. .bashrc dosyanızda aynı adlı bir komut varsa sizinki geçerli olur.",
    "zh": "在 Linux 上，終端機有同樣的命令。它們會執行 KillerScan 的命令列並輸出文字，也接受其選項，例如 <code>scan --quick</code>；<code>scan --json</code> 則用來把資料交給其他程式。後面接位址的 <code>watch</code> 屬於 KillerScan，其他用法仍交給 Linux 自己的 <code>watch</code>。如果你的 .bashrc 中有同名的命令，以你的為準。",
    "zh-cn": "在 Linux 上，终端有同样的命令。它们会运行 KillerScan 的命令行并输出文本，也接受其选项，例如 <code>scan --quick</code>；<code>scan --json</code> 则用来把数据交给其他程序。后面跟地址的 <code>watch</code> 属于 KillerScan，其他用法仍交给 Linux 自己的 <code>watch</code>。如果你的 .bashrc 中有同名的命令，以你的为准。",
    "bn": "Linux-এ টার্মিনালে একই কমান্ডগুলো আছে। এগুলো KillerScan-এর কমান্ড লাইন চালায় এবং টেক্সট দেখায়, <code>scan --quick</code>-এর মতো অপশনসহ; <code>scan --json</code> অন্য প্রোগ্রামে ডেটা দেওয়ার জন্য। ঠিকানাসহ <code>watch</code> হলো KillerScan-এর, বাকি সব আগের মতোই Linux-এর নিজের <code>watch</code>-এ যায়। আপনার .bashrc-এ একই নামের কমান্ড থাকলে আপনারটিই চলে।",
    "ja": "Linux のターミナルにも同じコマンドがあります。 KillerScan のコマンドラインを実行してテキストを表示し、<code>scan --quick</code> などのオプションも使えます。<code>scan --json</code> は他のプログラムにデータを渡すためのものです。アドレスを付けた <code>watch</code> は KillerScan のもので、それ以外は従来どおり Linux 自身の <code>watch</code> が実行されます。自分の .bashrc に同じ名前のコマンドがあれば、そちらが優先されます。",
    "kk": "Linux жүйесінде терминалда дәл сол пәрмендер бар. Олар KillerScan пәрмен жолын іске қосып, мәтін шығарады, <code>scan --quick</code> сияқты параметрлерімен бірге; <code>scan --json</code> деректерді басқа бағдарламаларға беруге арналған. Мекенжаймен жазылған <code>watch</code> KillerScan-дікі, қалғанының бәрі бұрынғыдай Linux-тың өз <code>watch</code> пәрменіне барады. Сіздің .bashrc файлыңызда аттас пәрмен болса, сіздікі орындалады.",
    "vi": "Trên Linux, terminal có cùng các lệnh đó. Chúng chạy dòng lệnh của KillerScan và in ra văn bản, kèm các tùy chọn như <code>scan --quick</code>; <code>scan --json</code> dùng để chuyển dữ liệu cho chương trình khác. <code>watch</code> kèm một địa chỉ là của KillerScan, mọi trường hợp khác vẫn dùng <code>watch</code> của chính Linux. Nếu .bashrc của bạn có lệnh cùng tên, lệnh của bạn được ưu tiên.",
    "uk": "У Linux термінал має ті самі команди. Вони запускають командний рядок KillerScan і виводять текст, з його параметрами, наприклад <code>scan --quick</code>, а <code>scan --json</code> служить для передавання даних іншим програмам. <code>watch</code> з адресою належить KillerScan, усе інше, як і раніше, виконує <code>watch</code> самого Linux. Якщо у вашому .bashrc є команда з такою самою назвою, діє ваша.",
    "nb": "På Linux har terminalen de samme kommandoene. De kjører kommandolinjen til KillerScan og skriver ut tekst, med valgene der, som <code>scan --quick</code>. <code>scan --json</code> sender dataene til andre programmer. <code>watch</code> med en adresse er KillerScans, og alt annet går fortsatt til Linux sin egen <code>watch</code>. Har du en kommando med samme navn i din .bashrc, er det din som gjelder.",
    "pt": "No Linux, o terminal tem os mesmos comandos. Eles executam a linha de comando do KillerScan e mostram texto, com as opções dela, como <code>scan --quick</code>; <code>scan --json</code> serve para passar os dados a outros programas. <code>watch</code> com um endereço é o do KillerScan, e todo o resto continua indo para o <code>watch</code> do próprio Linux. Se o seu .bashrc tiver um comando com o mesmo nome, vale o seu.",
    "sl": "V Linuxu ima terminal iste ukaze. Zaženejo ukazno vrstico KillerScana in izpišejo besedilo, z njenimi možnostmi, na primer <code>scan --quick</code>; <code>scan --json</code> preda podatke drugim programom. <code>watch</code> z naslovom je KillerScanov, vse drugo pa še vedno izvede Linuxov <code>watch</code>. Če je v tvoji datoteki .bashrc ukaz z istim imenom, velja tvoj.",
    "sv": "I Linux har terminalen samma kommandon. De kör KillerScans kommandorad och skriver ut text, med dess alternativ, till exempel <code>scan --quick</code>. <code>scan --json</code> skickar data till andra program. <code>watch</code> med en adress är KillerScans, och allt annat går fortfarande till Linux eget <code>watch</code>. Finns det ett kommando med samma namn i din .bashrc är det ditt som gäller.",
    "ko": "Linux의 터미널에도 같은 명령이 있습니다. KillerScan의 명령줄을 실행해 텍스트로 출력하며, <code>scan --quick</code> 같은 옵션도 쓸 수 있습니다. <code>scan --json</code>은 다른 프로그램에 데이터를 넘길 때 사용합니다. 주소를 붙인 <code>watch</code>는 KillerScan의 것이고, 그 밖에는 그대로 Linux 자체의 <code>watch</code>가 실행됩니다. .bashrc에 같은 이름의 명령이 있으면 사용자의 것이 우선합니다.",
    "ar": "في Linux تحتوي الطرفية على الأوامر نفسها. وهي تشغّل سطر أوامر KillerScan وتعرض نصًا، مع خياراته مثل <code>scan --quick</code>، أما <code>scan --json</code> فلتمرير البيانات إلى برامج أخرى. الأمر <code>watch</code> مع عنوان يخص KillerScan، وكل ما عداه يذهب كالمعتاد إلى أمر <code>watch</code> الخاص بنظام Linux. وإذا كان في ملف <bdi dir=\"ltr\">.bashrc</bdi> الخاص بك أمر بالاسم نفسه، فالأولوية لأمرك.",
    "he": "ב-Linux יש בטרמינל אותן פקודות. הן מפעילות את שורת הפקודה של KillerScan ומציגות טקסט, עם האפשרויות שלה, כמו <code>scan --quick</code>, ואילו <code>scan --json</code> נועד להעברת הנתונים לתוכנות אחרות. <code>watch</code> עם כתובת שייך ל-KillerScan, וכל השאר ממשיך להגיע ל-<code>watch</code> של Linux עצמו. אם ב-<bdi dir=\"ltr\">.bashrc</bdi> שלכם יש פקודה באותו שם, שלכם קודמת.",
    "fa": "در Linux ترمینال همین دستورها را دارد. آن‌ها خط فرمان KillerScan را اجرا می‌کنند و متن نشان می‌دهند، با گزینه‌هایی مانند <code>scan --quick</code>، و <code>scan --json</code> برای دادن داده‌ها به برنامه‌های دیگر است. <code>watch</code> همراه با یک نشانی مال KillerScan است و بقیه همچنان به <code>watch</code> خود Linux می‌رود. اگر در <bdi dir=\"ltr\">.bashrc</bdi> خودتان دستوری با همین نام باشد، دستور شما اجرا می‌شود.",
    "ur": "Linux پر ٹرمینل میں یہی کمانڈز ہیں۔ یہ KillerScan کی کمانڈ لائن چلاتی ہیں اور متن دکھاتی ہیں، <code>scan --quick</code> جیسے اختیارات کے ساتھ، اور <code>scan --json</code> ڈیٹا دوسرے پروگراموں کو دینے کے لیے ہے۔ پتے کے ساتھ <code>watch</code> KillerScan کی ہے، باقی سب پہلے کی طرح Linux کی اپنی <code>watch</code> کو جاتا ہے۔ اگر آپ کی <bdi dir=\"ltr\">.bashrc</bdi> میں اسی نام کی کمانڈ ہو تو آپ کی کمانڈ چلتی ہے۔",
    "hi": "Linux पर टर्मिनल में यही कमांड हैं। वे KillerScan की कमांड लाइन चलाती हैं और टेक्स्ट दिखाती हैं, <code>scan --quick</code> जैसे विकल्पों के साथ; <code>scan --json</code> डेटा दूसरे प्रोग्रामों को देने के लिए है। पते के साथ <code>watch</code> KillerScan की है, बाकी सब पहले की तरह Linux की अपनी <code>watch</code> को जाता है। अगर आपकी .bashrc में इसी नाम की कमांड है, तो आपकी कमांड चलती है।",
    "id": "Di Linux, terminal punya perintah yang sama. Perintah itu menjalankan baris perintah KillerScan dan menampilkan teks, dengan opsinya, misalnya <code>scan --quick</code>; <code>scan --json</code> meneruskan data ke program lain. <code>watch</code> dengan sebuah alamat adalah milik KillerScan, selebihnya tetap ke <code>watch</code> milik Linux sendiri. Jika .bashrc Anda punya perintah dengan nama yang sama, perintah Anda yang berlaku."
  };
  Object.keys(linuxCommands).forEach(function (lang) {
    if (I18N[lang]) I18N[lang].tk_cmd_linux = linuxCommands[lang];
  });

  var autohideRail = {
    "ru": "Щёлкните полосу значков правой кнопкой и выберите <b>Автоматически скрывать значки</b>, чтобы при свёрнутой боковой панели скрывались и значки. Они возвращаются поверх результатов, когда мышь останавливается у этого края.",
    "it": "Fai clic destro sulla guida icone e scegli <b>Nascondi icone automaticamente</b> per nascondere anche le icone quando la barra laterale è compressa. Tornano sopra i risultati quando il mouse si ferma su quel bordo.",
    "hu": "Kattints jobb gombbal az ikonsávra, és válaszd az <b>Ikonok automatikus elrejtése</b> lehetőséget, hogy összecsukott oldalsávnál az ikonok is eltűnjenek. Az eredmények fölött jönnek vissza, amikor az egér megáll annál a szélnél.",
    "pl": "Kliknij pasek ikon prawym przyciskiem i wybierz <b>Automatycznie ukrywaj ikony</b>, aby przy zwiniętym panelu bocznym ukryć także ikony. Wracają nad wyniki, gdy mysz zatrzyma się przy tej krawędzi.",
    "cs": "Klikněte pravým tlačítkem na lištu ikon a zvolte <b>Automaticky skrývat ikony</b>. Při sbaleném postranním panelu se pak skryjí i ikony a vrátí se přes výsledky, když se myš zastaví u toho okraje.",
    "es": "Haz clic derecho en el riel de iconos y elige <b>Ocultar iconos automáticamente</b> para ocultar también los iconos con la barra lateral contraída. Vuelven a aparecer sobre los resultados cuando el ratón se detiene en ese borde.",
    "de": "Klicke mit der rechten Maustaste auf die Symbolleiste und wähle <b>Symbole automatisch ausblenden</b>, um bei eingeklappter Seitenleiste auch die Symbole auszublenden. Sie kommen über den Ergebnissen zurück, wenn die Maus an diesem Rand stehen bleibt.",
    "fr": "Faites un clic droit sur le rail d'icônes et choisissez <b>Masquer automatiquement les icônes</b> pour masquer aussi les icônes quand la barre latérale est repliée. Elles reviennent par-dessus les résultats quand la souris s'arrête sur ce bord.",
    "tr": "Simge rayına sağ tıklayıp <b>Simgeleri otomatik gizle</b> seçeneğini seçin; kenar çubuğu daraltıldığında simgeler de gizlenir. Fare o kenarda durduğunda sonuçların üzerine geri gelirler.",
    "zh": "在圖示欄上按右鍵並選擇 <b>自動隱藏圖示</b>，側邊欄收合時圖示也會隱藏。滑鼠停在該邊緣時，圖示會滑回結果上方。",
    "zh-cn": "右键单击图标导轨并选择 <b>自动隐藏图标</b>，侧边栏折叠时图标也会隐藏。鼠标停在该边缘时，图标会滑回到结果上方。",
    "bn": "আইকন রেইলে ডান ক্লিক করে <b>আইকন আপনাআপনি লুকান</b> বেছে নিলে সাইডবার গুটানো থাকলে আইকনগুলোও লুকিয়ে যায়। মাউস ওই কিনারায় থামলে সেগুলো ফলাফলের উপরে ফিরে আসে।",
    "ja": "アイコンレールを右クリックして <b>アイコンを自動的に隠す</b> を選ぶと、サイドバーを折りたたんだときにアイコンも隠れます。マウスをその端で止めると、結果の上に戻ってきます。",
    "kk": "Белгіше жолағын тінтуірдің оң жағымен басып, <b>Белгішелерді автоматты жасыру</b> таңдаңыз. Сонда бүйір панелі жиылғанда белгішелер де жасырылады, ал тінтуір сол жиекте тоқтаса, нәтижелердің үстіне қайта шығады.",
    "vi": "Nhấp chuột phải vào thanh biểu tượng và chọn <b>Tự động ẩn biểu tượng</b> để ẩn cả các biểu tượng khi thanh bên được thu gọn. Chúng trở lại phía trên kết quả khi chuột dừng ở cạnh đó.",
    "uk": "Клацніть смугу значків правою кнопкою й виберіть <b>Автоматично ховати піктограми</b>, щоб зі згорнутою бічною панеллю ховалися й піктограми. Вони повертаються поверх результатів, коли миша зупиняється біля цього краю.",
    "nb": "Høyreklikk på ikonrekken og velg <b>Skjul ikonene automatisk</b> for å skjule ikonene også når sidepanelet er skjult. De kommer tilbake over resultatene når musen hviler ved den kanten.",
    "pt": "Clique com o botão direito na barra de ícones e escolha <b>Ocultar ícones automaticamente</b> para ocultar também os ícones com a barra lateral recolhida. Eles voltam sobre os resultados quando o mouse para nessa borda.",
    "sl": "Z desno tipko kliknite stolpec ikon in izberite <b>Samodejno skrij ikone</b>, da se ob strnjeni stranski vrstici skrijejo tudi ikone. Nad rezultate se vrnejo, ko se miška ustavi ob tistem robu.",
    "sv": "Högerklicka på ikonlisten och välj <b>Dölj ikonerna automatiskt</b> för att dölja även ikonerna när sidofältet är ihopfällt. De kommer tillbaka över resultaten när musen vilar vid den kanten.",
    "ko": "아이콘 막대를 마우스 오른쪽 단추로 클릭하고 <b>아이콘 자동 숨기기</b>를 선택하면 사이드바를 접었을 때 아이콘도 숨겨집니다. 마우스를 그 가장자리에 멈추면 결과 위로 다시 나타납니다.",
    "ar": "انقر بزر الفأرة الأيمن على شريط الأيقونات واختر <b>إخفاء الأيقونات تلقائيًا</b> لتختفي الأيقونات أيضًا عند طي الشريط الجانبي. وتعود فوق النتائج عندما تتوقف الفأرة عند تلك الحافة.",
    "he": "לחצו לחיצה ימנית על סרגל הסמלים ובחרו <b>הסתרה אוטומטית של הסמלים</b> כדי שגם הסמלים יוסתרו כשסרגל הצד מכווץ. הם חוזרים מעל התוצאות כשהעכבר נעצר בקצה הזה.",
    "fa": "روی نوار نمادها کلیک راست کنید و <b>پنهان کردن خودکار نمادها</b> را برگزینید تا وقتی نوار کناری جمع است نمادها هم پنهان شوند. وقتی ماوس در آن لبه بایستد، نمادها روی نتایج برمی‌گردند.",
    "ur": "آئیکن ریل پر دائیں کلک کریں اور <b>آئیکنز خودکار طور پر چھپائیں</b> چنیں، تو سائیڈ بار سمٹی ہونے پر آئیکنز بھی چھپ جاتے ہیں۔ ماؤس اس کنارے پر رکے تو وہ نتائج کے اوپر واپس آ جاتے ہیں۔",
    "hi": "आइकन रेल पर दायाँ क्लिक करके <b>आइकन अपने आप छिपाएँ</b> चुनें, तो साइडबार सिमटा होने पर आइकन भी छिप जाते हैं। माउस उस किनारे पर रुके, तो वे नतीजों के ऊपर लौट आते हैं।",
    "id": "Klik kanan rail ikon dan pilih <b>Sembunyikan ikon otomatis</b> untuk ikut menyembunyikan ikon saat bilah samping diciutkan. Ikon kembali di atas hasil ketika tetikus berhenti di tepi itu."
  };
  Object.keys(autohideRail).forEach(function (lang) {
    if (I18N[lang]) I18N[lang].tk_views_autohide = autohideRail[lang];
  });

  var animations = {
    "es": "<b>Animaciones</b>, en <b>Configuración de la aplicación</b>, activa o desactiva el movimiento. Al desactivarlo, los menús, la barra lateral y los cuadros de diálogo aparecen de inmediato.",
    "fr": "<b>Animations</b>, dans <b>Paramètres de l'application</b>, active ou désactive les mouvements. Sans elles, les menus, le panneau latéral et les boîtes de dialogue apparaissent aussitôt.",
    "de": "<b>Animationen</b> in den <b>App-Einstellungen</b> schaltet die Bewegungen ein oder aus. Ohne sie erscheinen Menüs, Seitenleiste und Dialoge sofort.",
    "it": "<b>Animazioni</b>, in <b>Impostazioni app</b>, attiva o disattiva i movimenti. Senza animazioni, i menu, la barra laterale e le finestre di dialogo compaiono subito.",
    "pt": "<b>Animações</b>, em <b>Configurações do aplicativo</b>, liga ou desliga os movimentos. Sem elas, os menus, a barra lateral e as caixas de diálogo aparecem na hora.",
    "pl": "<b>Animacje</b> w oknie <b>Ustawienia aplikacji</b> włącza lub wyłącza ruch. Bez animacji menu, panel boczny i okna dialogowe pojawiają się od razu.",
    "cs": "<b>Animace</b> v okně <b>Nastavení aplikace</b> zapíná a vypíná pohyb. Bez animací se nabídky, postranní panel a dialogová okna zobrazí okamžitě.",
    "sl": "<b>Animacije</b> v oknu <b>Nastavitve aplikacije</b> vklopi ali izklopi gibanje. Brez animacij se meniji, stranska vrstica in pogovorna okna prikažejo takoj.",
    "hu": "Az <b>Animációk</b> az <b>Alkalmazásbeállítások</b> ablakban be- vagy kikapcsolja a mozgást. Animációk nélkül a menük, az oldalsáv és a párbeszédablakok azonnal megjelennek.",
    "ru": "<b>Анимация</b> в окне <b>Параметры приложения</b> включает и выключает движение. Без анимации меню, боковая панель и диалоговые окна появляются сразу.",
    "uk": "<b>Анімація</b> у вікні <b>Параметри застосунку</b> вмикає та вимикає рух. Без анімації меню, бічна панель і діалогові вікна з'являються одразу.",
    "kk": "<b>Қолданба параметрлері</b> терезесіндегі <b>Анимациялар</b> қозғалысты қосады немесе өшіреді. Анимациясыз мәзірлер, бүйірлік панель және диалогтік терезелер бірден пайда болады.",
    "tr": "<b>Uygulama Ayarları</b> içindeki <b>Animasyonlar</b> hareketleri açar veya kapatır. Kapalıyken menüler, kenar çubuğu ve iletişim kutuları anında görünür.",
    "vi": "<b>Hoạt ảnh</b> trong <b>Cài đặt ứng dụng</b> bật hoặc tắt chuyển động. Khi tắt, menu, thanh bên và hộp thoại hiện ra ngay.",
    "id": "<b>Animasi</b> di <b>Pengaturan Aplikasi</b> mengaktifkan atau menonaktifkan gerakan. Tanpa animasi, menu, bilah samping, dan kotak dialog langsung muncul.",
    "nb": "<b>Animasjoner</b> i <b>Appinnstillinger</b> slår bevegelse på eller av. Uten animasjoner vises menyer, sidepanelet og dialogbokser med en gang.",
    "sv": "<b>Animeringar</b> i <b>Appinställningar</b> slår på eller av rörelser. Utan animeringar visas menyer, sidofältet och dialogrutor direkt.",
    "ja": "<b>アプリの設定</b>の<b>アニメーション</b>で、動きのオンとオフを切り替えます。オフにすると、メニュー、サイドバー、ダイアログがすぐに表示されます。",
    "ko": "<b>앱 설정</b>의 <b>애니메이션</b>에서 움직임을 켜거나 끕니다. 끄면 메뉴, 사이드바, 대화 상자가 바로 나타납니다.",
    "zh-cn": "<b>应用设置</b>中的<b>动画</b>可打开或关闭动态效果。关闭后，菜单、侧边栏和对话框会立即显示。",
    "zh": "<b>應用程式設定</b>中的<b>動畫</b>可開啟或關閉動態效果。關閉後，選單、側邊欄和對話方塊會立即顯示。",
    "bn": "<b>অ্যাপ সেটিংস</b>-এর <b>অ্যানিমেশন</b> নড়াচড়া চালু বা বন্ধ করে। বন্ধ থাকলে মেনু, সাইডবার ও ডায়ালগ সঙ্গে সঙ্গে দেখা যায়।",
    "hi": "<b>ऐप सेटिंग</b> में <b>एनिमेशन</b> हलचल को चालू या बंद करता है। बंद होने पर मेनू, साइडबार और डायलॉग तुरंत दिखते हैं।",
    "ar": "يشغّل خيار <b>الحركات</b> في <b>إعدادات التطبيق</b> الحركة أو يوقفها. عند إيقافه تظهر القوائم والشريط الجانبي ومربعات الحوار فورًا.",
    "he": "<b>הנפשות</b> ב<b>הגדרות היישום</b> מפעיל או מכבה את התנועה. בלי הנפשות, התפריטים, סרגל הצד ותיבות הדו-שיח מופיעים מיד.",
    "fa": "<b>پویانمایی‌ها</b> در <b>تنظیمات برنامه</b> حرکت را روشن یا خاموش می‌کند. وقتی خاموش باشد، منوها، نوار کناری و پنجره‌های گفتگو بی‌درنگ ظاهر می‌شوند.",
    "ur": "<b>ایپ کی ترتیبات</b> میں <b>اینیمیشنز</b> حرکت کو آن یا آف کرتا ہے۔ آف ہونے پر مینو، سائیڈ بار اور ڈائیلاگ فوراً ظاہر ہوتے ہیں۔"
  };
  Object.keys(animations).forEach(function (lang) {
    if (I18N[lang]) I18N[lang].tk_views_animations = animations[lang];
  });
})();
