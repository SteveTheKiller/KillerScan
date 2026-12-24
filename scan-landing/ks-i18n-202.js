// KillerScan 2.0.2: what a command line scan does at its /timeout, in every language: the /timeout row and the exit codes
// 1 and 4 in help.html. The English text is in the page. Load after ks-i18n-201.js, whose older texts these replace or add to.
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
})();
