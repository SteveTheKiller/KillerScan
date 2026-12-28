// KillerScan 2.0.2: the page titles, what the app is and does on the About page, and shorter versions of three older
// texts, in every language. The English text is in the pages. Load after ks-i18n-201.js, whose texts these replace.
(function () {
  var keys = ["app_what", "app_does_ping", "app_does_vendor", "app_does_type", "app_does_random", "app_on_windows", "app_on_linux", "private"];
  var texts = {
    "ru": [
      "<b>KillerScan</b> - нативный сетевой сканер для Windows и Linux, созданный для работы полевого техника.",
      "Находит устройства, игнорирующие ping.",
      "Определяет производителей по полным реестрам IEEE OUI.",
      "Выясняет, что это за устройство, по взвешенной комбинации имени узла, портов, баннеров, mDNS и SSDP.",
      "Помечает случайные приватные MAC, а не придумывает производителя.",
      "В Windows это один самодостаточный .exe: дайте его кому-нибудь, и он сможет составить карту подсети.",
      "В Linux он устанавливается из 64-разрядного пакета .deb или .rpm. AppImage и распакованный .tar.gz запускаются сразу.",
      "Определение производителей и типов устройств выполняется на вашем компьютере."
    ],
    "it": [
      "<b>KillerScan</b> è uno scanner di rete nativo per Windows e Linux, fatto per il lavoro di un tecnico sul campo.",
      "Trova i dispositivi che ignorano il ping.",
      "Identifica i produttori dai registri OUI IEEE completi.",
      "Capisce cos'è ciascun dispositivo da una combinazione ponderata di nome host, porte, banner, mDNS e SSDP.",
      "Segnala i MAC casuali per la privacy invece di inventare un produttore.",
      "Su Windows è un unico .exe autonomo: dallo a qualcuno e potrà mappare una sottorete.",
      "Su Linux si installa da un pacchetto .deb o .rpm a 64 bit. L'AppImage e il .tar.gz decompresso si avviano direttamente.",
      "Il riconoscimento dei produttori e la classificazione dei dispositivi avvengono sul tuo PC."
    ],
    "hu": [
      "A <b>KillerScan</b> natív hálózati szkenner Windowsra és Linuxra, a terepi technikusok munkájához.",
      "Megtalálja a pinget figyelmen kívül hagyó eszközöket.",
      "A teljes IEEE OUI-nyilvántartásból azonosítja a gyártókat.",
      "A gazdagépnév, a portok, a bannerek, az mDNS és az SSDP súlyozott keverékéből megállapítja, mi az adott eszköz.",
      "Megjelöli a véletlenszerű adatvédelmi MAC-címeket, ahelyett, hogy gyártót találna ki hozzájuk.",
      "Windowson egyetlen önálló .exe: add oda valakinek, és feltérképezhet vele egy alhálózatot.",
      "Linuxon 64 bites .deb vagy .rpm csomagból települ. Az AppImage és a kicsomagolt .tar.gz azonnal fut.",
      "A gyártók azonosítása és az eszközök besorolása a saját gépeden történik."
    ],
    "pl": [
      "<b>KillerScan</b> to natywny skaner sieci dla Windows i Linuksa, stworzony do pracy technika terenowego.",
      "Znajduje urządzenia ignorujące ping.",
      "Identyfikuje producentów z pełnych rejestrów IEEE OUI.",
      "Rozpoznaje, czym jest każde urządzenie, z ważonej mieszanki nazwy hosta, portów, banerów, mDNS i SSDP.",
      "Wskazuje losowe adresy MAC chroniące prywatność, zamiast zgadywać producenta.",
      "W Windows to jeden samodzielny plik .exe: daj go komuś, a zmapuje podsieć.",
      "W Linuksie instaluje się go z 64-bitowego pakietu .deb lub .rpm. AppImage i rozpakowany .tar.gz działają od razu.",
      "Rozpoznawanie producentów i klasyfikowanie urządzeń odbywa się na Twoim komputerze."
    ],
    "cs": [
      "<b>KillerScan</b> je nativní síťový skener pro Windows a Linux, vytvořený pro práci terénního technika.",
      "Najde zařízení, která ignorují ping.",
      "Určí výrobce z úplných registrů IEEE OUI.",
      "Zjistí, co je které zařízení zač, z vážené směsi názvu hostitele, portů, bannerů, mDNS a SSDP.",
      "Upozorní na náhodné MAC adresy chránící soukromí, místo aby hádal výrobce.",
      "Ve Windows je to jediný samostatný soubor .exe: předejte ho někomu a může zmapovat podsíť.",
      "V Linuxu se instaluje z 64bitového balíčku .deb nebo .rpm. AppImage a rozbalený .tar.gz běží rovnou.",
      "Rozpoznávání výrobců a klasifikace zařízení probíhají na vašem počítači."
    ],
    "es": [
      "<b>KillerScan</b> es un escáner de red nativo para Windows y Linux, hecho para el trabajo de un técnico de campo.",
      "Encuentra dispositivos que ignoran el ping.",
      "Identifica fabricantes a partir de los registros OUI completos de IEEE.",
      "Determina qué es cada dispositivo a partir de una mezcla ponderada de nombre de host, puertos, banners, mDNS y SSDP.",
      "Señala las MAC de privacidad aleatorias en lugar de adivinar un fabricante.",
      "En Windows es un único .exe autónomo: entrégaselo a alguien y podrá mapear una subred.",
      "En Linux se instala desde un paquete .deb o .rpm de 64 bits. La AppImage y el .tar.gz descomprimido se ejecutan directamente.",
      "La identificación de fabricantes y la clasificación de dispositivos se realizan en tu propio PC."
    ],
    "de": [
      "<b>KillerScan</b> ist ein nativer Netzwerkscanner für Windows und Linux, gebaut für die Arbeit im Außendienst.",
      "Er findet Geräte, die Ping ignorieren.",
      "Er erkennt Hersteller anhand der vollständigen IEEE-OUI-Register.",
      "Er ermittelt aus einer gewichteten Mischung aus Hostnamen, Ports, Bannern, mDNS und SSDP, was jedes Gerät ist.",
      "Er weist auf zufällige Datenschutz-MACs hin, statt einen Hersteller zu erraten.",
      "Unter Windows ist er eine einzige eigenständige .exe: Gib sie jemandem, und er kann ein Subnetz kartieren.",
      "Unter Linux wird er aus einem 64-Bit-Paket (.deb oder .rpm) installiert. Das AppImage und das entpackte .tar.gz laufen direkt.",
      "Herstellererkennung und Geräteklassifizierung laufen auf deinem eigenen PC."
    ],
    "fr": [
      "<b>KillerScan</b> est un scanner réseau natif pour Windows et Linux, conçu pour le travail d'un technicien de terrain.",
      "Il trouve les appareils qui ignorent le ping.",
      "Il identifie les fabricants à partir des registres OUI complets de l'IEEE.",
      "Il détermine ce qu'est chaque appareil à partir d'un mélange pondéré de nom d'hôte, ports, bannières, mDNS et SSDP.",
      "Il signale les MAC de confidentialité aléatoires au lieu de deviner un fabricant.",
      "Sous Windows, c'est un seul .exe autonome : donnez-le à quelqu'un et il peut cartographier un sous-réseau.",
      "Sous Linux, il s'installe depuis un paquet .deb ou .rpm 64 bits. L'AppImage et le .tar.gz décompressé se lancent directement.",
      "L'identification des fabricants et la classification des appareils s'effectuent sur votre propre PC."
    ],
    "tr": [
      "<b>KillerScan</b>, Windows ve Linux için saha teknisyenlerinin işine göre yapılmış yerel bir ağ tarayıcısıdır.",
      "Ping'i yok sayan cihazları bulur.",
      "Üreticileri tam IEEE OUI kayıtlarından belirler.",
      "Her cihazın ne olduğunu ana bilgisayar adı, bağlantı noktaları, banner'lar, mDNS ve SSDP'nin ağırlıklı bir karışımından çözer.",
      "Üretici tahmin etmek yerine rastgele gizlilik MAC'lerini işaretler.",
      "Windows'ta tek bir bağımsız .exe dosyasıdır: birine verin, bir alt ağı haritalayabilir.",
      "Linux'ta 64 bit .deb veya .rpm paketinden kurulur. AppImage ve açılmış .tar.gz doğrudan çalışır.",
      "Üretici tanımlama ve cihaz sınıflandırma kendi bilgisayarınızda yapılır."
    ],
    "zh": [
      "<b>KillerScan</b> 是適用於 Windows 和 Linux 的原生網路掃描器，為現場技術人員的工作而打造。",
      "找出忽略 ping 的裝置。",
      "從完整的 IEEE OUI 註冊表識別製造商。",
      "從主機名稱、連接埠、banner、mDNS 與 SSDP 的加權組合判斷每台裝置是什麼。",
      "標示隨機化隱私 MAC，而不是猜測製造商。",
      "在 Windows 上，它是單一自足的 .exe：交給別人，對方就能繪製子網路。",
      "在 Linux 上，可從 64 位元 .deb 或 .rpm 套件安裝。AppImage 與解壓縮後的 .tar.gz 可直接執行。",
      "廠商識別和裝置分類都在您自己的電腦上執行。"
    ],
    "zh-cn": [
      "<b>KillerScan</b> 是适用于 Windows 和 Linux 的原生网络扫描器，为现场技术人员的工作而打造。",
      "找出忽略 ping 的设备。",
      "从完整的 IEEE OUI 注册表识别制造商。",
      "从主机名、端口、banner、mDNS 与 SSDP 的加权组合判断每台设备是什么。",
      "标示随机化隐私 MAC，而不是猜测制造商。",
      "在 Windows 上，它是单个自足的 .exe：交给别人，对方就能绘制子网。",
      "在 Linux 上，可从 64 位 .deb 或 .rpm 软件包安装。AppImage 与解压后的 .tar.gz 可直接运行。",
      "厂商识别和设备分类都在您自己的电脑上运行。"
    ],
    "bn": [
      "<b>KillerScan</b> Windows ও Linux-এর জন্য একটি নেটিভ নেটওয়ার্ক স্ক্যানার, ফিল্ড টেকের কাজের জন্য তৈরি।",
      "পিং উপেক্ষা করে এমন ডিভাইস খুঁজে পায়।",
      "সম্পূর্ণ IEEE OUI রেজিস্ট্রি থেকে নির্মাতা শনাক্ত করে।",
      "হোস্টনাম, পোর্ট, banner, mDNS ও SSDP-এর ওজনযুক্ত মিশ্রণ থেকে প্রতিটি ডিভাইস কী তা নির্ণয় করে।",
      "নির্মাতা অনুমান না করে র‍্যান্ডমাইজড প্রাইভেসি MAC চিহ্নিত করে।",
      "Windows-এ এটি একটিমাত্র স্বয়ংসম্পূর্ণ .exe: কাউকে দিন, আর তিনি একটি সাবনেট ম্যাপ করতে পারবেন।",
      "Linux-এ এটি 64-বিট .deb বা .rpm প্যাকেজ থেকে ইনস্টল হয়। AppImage ও আনপ্যাক করা .tar.gz সরাসরি চলে।",
      "নির্মাতা শনাক্তকরণ ও ডিভাইস শ্রেণিবিন্যাস আপনার নিজের পিসিতে চলে।"
    ],
    "ja": [
      "<b>KillerScan</b> は、フィールドテクニシャンの仕事のために作られた、Windows と Linux 向けのネイティブ ネットワーク スキャナーです。",
      "ping を無視するデバイスを見つけます。",
      "IEEE OUI の全レジストリからメーカーを特定します。",
      "ホスト名、ポート、バナー、mDNS、SSDP の重み付けの組み合わせから、各デバイスが何なのかを判別します。",
      "ランダム化されたプライバシー MAC は、メーカーを推測せずにそのまま示します。",
      "Windows では単体で動く 1 つの .exe です。誰かに渡せば、その人がサブネットを調べられます。",
      "Linux では 64 ビットの .deb または .rpm パッケージからインストールします。AppImage と展開した .tar.gz はそのまま実行できます。",
      "メーカーの識別とデバイスの分類は、お使いの PC 上で行います。"
    ],
    "kk": [
      "<b>KillerScan</b> - далалық техниктің жұмысына арналған Windows және Linux үшін төл желі сканері.",
      "Ping-ті елемейтін құрылғыларды табады.",
      "Өндірушілерді толық IEEE OUI тізілімдерінен анықтайды.",
      "Әр құрылғының не екенін хост атауы, порттар, баннерлер, mDNS және SSDP деректерінің салмақталған қоспасынан шығарады.",
      "Өндірушіні болжаудың орнына кездейсоқ құпиялылық MAC мекенжайларын белгілейді.",
      "Windows жүйесінде бұл бір дербес .exe файлы: біреуге берсеңіз, ол ішкі желінің картасын жасай алады.",
      "Linux жүйесінде 64 биттік .deb немесе .rpm бумасынан орнатылады. AppImage мен ашылған .tar.gz бірден іске қосылады.",
      "Өндірушіні анықтау мен құрылғыларды жіктеу өз компьютеріңізде орындалады."
    ],
    "vi": [
      "<b>KillerScan</b> là trình quét mạng gốc cho Windows và Linux, được làm cho công việc của kỹ thuật viên hiện trường.",
      "Tìm các thiết bị bỏ qua ping.",
      "Xác định nhà cung cấp từ toàn bộ đăng ký IEEE OUI.",
      "Xác định từng thiết bị là gì dựa trên hỗn hợp có trọng số của tên máy chủ, cổng, banner, mDNS và SSDP.",
      "Chỉ ra các địa chỉ MAC riêng tư ngẫu nhiên thay vì đoán nhà sản xuất.",
      "Trên Windows, nó là một tệp .exe độc lập duy nhất: đưa cho ai đó là họ có thể lập bản đồ một mạng con.",
      "Trên Linux, nó cài đặt từ gói .deb hoặc .rpm 64-bit. AppImage và .tar.gz đã giải nén chạy được ngay.",
      "Việc nhận dạng nhà cung cấp và phân loại thiết bị chạy trên chính máy tính của bạn."
    ],
    "uk": [
      "<b>KillerScan</b> - нативний мережевий сканер для Windows і Linux, створений для роботи виїзного техніка.",
      "Знаходить пристрої, що ігнорують ping.",
      "Визначає виробників за повними реєстрами IEEE OUI.",
      "З'ясовує, що це за пристрій, за зваженою комбінацією імені вузла, портів, банерів, mDNS і SSDP.",
      "Позначає випадкові приватні MAC, а не вигадує виробника.",
      "У Windows це один самодостатній .exe: дайте його комусь, і він зможе скласти карту підмережі.",
      "У Linux він установлюється з 64-розрядного пакета .deb або .rpm. AppImage і розпакований .tar.gz запускаються одразу.",
      "Визначення виробників і типів пристроїв виконується на вашому комп'ютері."
    ],
    "nb": [
      "<b>KillerScan</b> er en nativ nettverksskanner for Windows og Linux, laget for jobben til en felttekniker.",
      "Den finner enheter som ignorerer ping.",
      "Den identifiserer produsenter fra de fullstendige IEEE OUI-registrene.",
      "Den finner ut hva hver enhet er fra en vektet blanding av vertsnavn, porter, bannere, mDNS og SSDP.",
      "Den påpeker tilfeldige personvern-MAC-er i stedet for å gjette en produsent.",
      "På Windows er den én selvstendig .exe: gi den til noen, og de kan kartlegge et subnett.",
      "På Linux installeres den fra en 64-biters .deb- eller .rpm-pakke. AppImage og en utpakket .tar.gz kjører direkte.",
      "Produsentidentifisering og enhetsklassifisering kjører på din egen PC."
    ],
    "pt": [
      "O <b>KillerScan</b> é um scanner de rede nativo para Windows e Linux, feito para o trabalho de um técnico de campo.",
      "Encontra dispositivos que ignoram o ping.",
      "Identifica fabricantes a partir dos registros OUI completos do IEEE.",
      "Descobre o que cada dispositivo é a partir de uma mistura ponderada de hostname, portas, banners, mDNS e SSDP.",
      "Aponta MACs de privacidade aleatórios em vez de adivinhar um fabricante.",
      "No Windows, é um único .exe autônomo: entregue-o a alguém e a pessoa pode mapear uma sub-rede.",
      "No Linux, é instalado por um pacote .deb ou .rpm de 64 bits. O AppImage e o .tar.gz descompactado rodam direto.",
      "A identificação de fabricantes e a classificação de dispositivos rodam no seu próprio PC."
    ],
    "sl": [
      "<b>KillerScan</b> je izvorni omrežni pregledovalnik za Windows in Linux, narejen za delo terenskega tehnika.",
      "Najde naprave, ki prezrejo ping.",
      "Prepozna proizvajalce iz celotnih registrov IEEE OUI.",
      "Določi, kaj je posamezna naprava, s tehtanjem imena, vrat, pozdravnih sporočil, mDNS in SSDP.",
      "Označi naključne zasebne naslove MAC, namesto da bi ugibal proizvajalca.",
      "V Windows je ena sama samostojna datoteka .exe: daj jo komu in lahko preslika podomrežje.",
      "V Linuxu se namesti iz 64-bitnega paketa .deb ali .rpm. AppImage in razpakiran .tar.gz se zaženeta neposredno.",
      "Prepoznavanje proizvajalcev in razvrščanje naprav potekata v tvojem računalniku."
    ],
    "sv": [
      "<b>KillerScan</b> är en inbyggd nätverksskanner för Windows och Linux, gjord för en fältteknikers arbete.",
      "Den hittar enheter som ignorerar ping.",
      "Den identifierar tillverkare från de fullständiga IEEE OUI-registren.",
      "Den räknar ut vad varje enhet är utifrån en viktad blandning av värdnamn, portar, bannrar, mDNS och SSDP.",
      "Den pekar ut slumpade MAC-adresser för integritet i stället för att gissa på en tillverkare.",
      "I Windows är den en enda fristående .exe: ge den till någon så kan de kartlägga ett subnät.",
      "I Linux installeras den från ett 64-bitars .deb- eller .rpm-paket. AppImage och en uppackad .tar.gz körs direkt.",
      "Tillverkaridentifiering och enhetsklassificering körs på din egen dator."
    ],
    "ko": [
      "<b>KillerScan</b>은 현장 기술자의 작업에 맞춰 만든 Windows와 Linux용 네이티브 네트워크 스캐너입니다.",
      "ping에 응답하지 않는 장치를 찾아냅니다.",
      "IEEE OUI 전체 등록 정보에서 제조업체를 식별합니다.",
      "호스트 이름, 포트, 배너, mDNS, SSDP를 가중치로 종합해 각 장치가 무엇인지 판별합니다.",
      "제조업체를 추측하는 대신 임의로 생성된 개인정보 보호용 MAC임을 알려 줍니다.",
      "Windows에서는 독립 실행형 .exe 파일 하나입니다. 누군가에게 건네면 그 사람이 서브넷을 조사할 수 있습니다.",
      "Linux에서는 64비트 .deb 또는 .rpm 패키지로 설치합니다. AppImage와 압축을 푼 .tar.gz는 바로 실행됩니다.",
      "제조업체 식별과 장치 분류는 사용자의 PC에서 실행됩니다."
    ],
    "ar": [
      "<b>KillerScan</b> ماسح شبكة أصلي لنظامي Windows وLinux، صُمم لعمل الفني الميداني.",
      "يعثر على الأجهزة التي تتجاهل ping.",
      "يحدد الشركات المصنّعة من سجلات IEEE OUI الكاملة.",
      "يعرف ماهية كل جهاز من مزيج مرجّح من اسم المضيف والمنافذ والترحيبات وmDNS وSSDP.",
      "يشير إلى عناوين MAC العشوائية للخصوصية بدلًا من تخمين الشركة المصنّعة.",
      "في Windows هو ملف \u200e.exe واحد مستقل: أعطه لأي شخص وسيتمكن من رسم خريطة شبكة فرعية.",
      "في Linux يُثبَّت من حزمة \u200e.deb أو \u200e.rpm بمعمارية 64 بت. ويعمل AppImage وملف \u200e.tar.gz بعد فك ضغطه مباشرةً.",
      "يجري تحديد الشركات المصنّعة وتصنيف الأجهزة على حاسوبك."
    ],
    "he": [
      "<b>KillerScan</b> הוא סורק רשת מקורי עבור Windows ו-Linux, שנבנה לעבודה של טכנאי שטח.",
      "מוצא מכשירים שמתעלמים מפינג.",
      "מזהה יצרנים מרישומי ה-OUI המלאים של IEEE.",
      "מברר מהו כל מכשיר מתערובת משוקללת של שם מארח, יציאות, ברכות, mDNS ו-SSDP.",
      "מסמן כתובות MAC פרטיות אקראיות במקום לנחש יצרן.",
      "ב-Windows הוא קובץ \u200e.exe עצמאי יחיד: תנו אותו למישהו, והוא יוכל למפות תת-רשת.",
      "ב-Linux הוא מותקן מחבילת \u200e.deb או \u200e.rpm של 64 סיביות. AppImage וקובץ \u200e.tar.gz שחולץ רצים ישירות.",
      "זיהוי היצרן וסיווג המכשירים רצים במחשב שלכם."
    ],
    "fa": [
      "<b>KillerScan</b> یک اسکنر شبکه بومی برای Windows و Linux است که برای کار تکنسین میدانی ساخته شده.",
      "دستگاه‌هایی را که پینگ را نادیده می‌گیرند پیدا می‌کند.",
      "سازندگان را از روی رجیستری‌های کامل IEEE OUI شناسایی می‌کند.",
      "از ترکیبی وزنی از نام میزبان، پورت‌ها، بنرها، mDNS و SSDP می‌فهمد هر دستگاه چیست.",
      "به‌جای حدس زدن سازنده، MACهای خصوصی تصادفی را مشخص می‌کند.",
      "در Windows یک فایل \u200e.exe مستقل است: آن را به کسی بدهید تا بتواند نقشه یک زیرشبکه را تهیه کند.",
      "در Linux از بسته ۶۴ بیتی \u200e.deb یا \u200e.rpm نصب می‌شود. AppImage و \u200e.tar.gz بازشده مستقیم اجرا می‌شوند.",
      "شناسایی سازنده و طبقه‌بندی دستگاه روی رایانه خودتان اجرا می‌شوند."
    ],
    "ur": [
      "<b>KillerScan</b> Windows اور Linux کے لیے نیٹو نیٹ ورک اسکینر ہے، جو فیلڈ ٹیکنیشن کے کام کے لیے بنایا گیا ہے۔",
      "یہ ping کو نظر انداز کرنے والی ڈیوائسز ڈھونڈتا ہے۔",
      "یہ مکمل IEEE OUI رجسٹریز سے وینڈرز کی شناخت کرتا ہے۔",
      "یہ ہوسٹ نیم، پورٹس، بینرز، mDNS اور SSDP کے وزنی امتزاج سے معلوم کرتا ہے کہ ہر ڈیوائس کیا ہے۔",
      "یہ بنانے والے کا اندازہ لگانے کے بجائے بے ترتیب پرائیویسی MAC کی نشاندہی کرتا ہے۔",
      "Windows پر یہ ایک ہی خود مختار \u200e.exe ہے: کسی کو دیں اور وہ سب نیٹ کا نقشہ بنا سکتا ہے۔",
      "Linux پر یہ 64 بٹ \u200e.deb یا \u200e.rpm پیکیج سے انسٹال ہوتا ہے۔ AppImage اور کھولی ہوئی \u200e.tar.gz براہ راست چلتی ہیں۔",
      "وینڈر کی شناخت اور ڈیوائس کی درجہ بندی آپ کے اپنے کمپیوٹر پر چلتی ہے۔"
    ],
    "hi": [
      "<b>KillerScan</b> Windows और Linux के लिए एक नेटिव नेटवर्क स्कैनर है, जो फ़ील्ड टेक के काम के लिए बना है।",
      "ping को अनदेखा करने वाले डिवाइस ढूँढता है।",
      "पूरी IEEE OUI रजिस्ट्री से विक्रेता पहचानता है।",
      "होस्टनाम, पोर्ट, बैनर, mDNS और SSDP के भारित मिश्रण से पता लगाता है कि हर डिवाइस क्या है।",
      "निर्माता का अंदाज़ा लगाने के बजाय रैंडम निजता वाले MAC को चिह्नित करता है।",
      "Windows पर यह एक ही आत्मनिर्भर .exe है: किसी को दे दें, और वह सबनेट का नक्शा बना सकता है।",
      "Linux पर यह 64-बिट .deb या .rpm पैकेज से इंस्टॉल होता है। AppImage और खोली हुई .tar.gz सीधे चलती हैं।",
      "विक्रेता की पहचान और डिवाइस वर्गीकरण आपके अपने कंप्यूटर पर चलते हैं।"
    ],
    "id": [
      "<b>KillerScan</b> adalah pemindai jaringan native untuk Windows dan Linux, dibuat untuk pekerjaan teknisi lapangan.",
      "Menemukan perangkat yang mengabaikan ping.",
      "Mengidentifikasi vendor dari registri OUI IEEE lengkap.",
      "Menentukan apa setiap perangkat dari perpaduan berbobot hostname, port, banner, mDNS, dan SSDP.",
      "Menandai MAC privasi acak alih-alih menebak pembuatnya.",
      "Di Windows, ini satu file .exe mandiri: berikan kepada seseorang dan ia bisa memetakan subnet.",
      "Di Linux, ia dipasang dari paket .deb atau .rpm 64-bit. AppImage dan .tar.gz yang sudah diekstrak langsung berjalan.",
      "Identifikasi vendor dan klasifikasi perangkat berjalan di PC Anda sendiri."
    ]
  };
  // What stands behind the bar in the page titles: the start page, Help, Technical and About.
  var titles = {
    "ru": ["Бесплатный сетевой сканер", "Справка", "Технические сведения", "О программе"],
    "it": ["Scanner di rete gratuito", "Guida", "Informazioni tecniche", "Informazioni"],
    "hu": ["Ingyenes hálózati szkenner", "Súgó", "Technikai részletek", "Névjegy"],
    "pl": ["Bezpłatny skaner sieci", "Pomoc", "Informacje techniczne", "O programie"],
    "cs": ["Bezplatný síťový skener", "Nápověda", "Technické informace", "O aplikaci"],
    "es": ["Escáner de red gratuito", "Ayuda", "Información técnica", "Acerca de"],
    "de": ["Kostenloser Netzwerkscanner", "Hilfe", "Technisch", "Über"],
    "fr": ["Scanner réseau gratuit", "Aide", "Informations techniques", "À propos"],
    "tr": ["Ücretsiz ağ tarayıcısı", "Yardım", "Teknik bilgiler", "Hakkında"],
    "zh": ["免費網路掃描器", "說明", "技術資訊", "關於"],
    "zh-cn": ["免费网络扫描器", "帮助", "技术信息", "关于"],
    "bn": ["বিনামূল্যের নেটওয়ার্ক স্ক্যানার", "সহায়তা", "প্রযুক্তিগত তথ্য", "পরিচিতি"],
    "ja": ["無料ネットワークスキャナー", "ヘルプ", "技術情報", "概要"],
    "kk": ["Тегін желі сканері", "Анықтама", "Техникалық ақпарат", "Қолданба туралы"],
    "vi": ["Trình quét mạng miễn phí", "Trợ giúp", "Kỹ thuật", "Giới thiệu"],
    "uk": ["Безкоштовний мережевий сканер", "Довідка", "Технічні відомості", "Про програму"],
    "nb": ["Gratis nettverksskanner", "Hjelp", "Teknisk", "Om"],
    "pt": ["Scanner de rede gratuito", "Ajuda", "Técnico", "Sobre"],
    "sl": ["Brezplačni omrežni pregledovalnik", "Pomoč", "Tehnične podrobnosti", "O programu"],
    "sv": ["Gratis nätverksskanner", "Hjälp", "Teknik", "Om"],
    "ko": ["무료 네트워크 스캐너", "도움말", "기술 정보", "소개"],
    "ar": ["ماسح شبكة مجاني", "المساعدة", "التفاصيل التقنية", "حول"],
    "he": ["סורק רשת חינמי", "עזרה", "טכני", "אודות"],
    "fa": ["اسکنر شبکه رایگان", "راهنما", "فنی", "درباره"],
    "ur": ["مفت نیٹ ورک اسکینر", "مدد", "تکنیکی", "تعارف"],
    "hi": ["मुफ़्त नेटवर्क स्कैनर", "सहायता", "तकनीकी", "परिचय"],
    "id": ["Pemindai jaringan gratis", "Bantuan", "Teknis", "Tentang"]
  };
  Object.keys(texts).forEach(function (locale) {
    var words = I18N[locale], t = texts[locale];
    if (!words) return;
    ["index", "help", "technical", "about"].forEach(function (page, i) { words["page_" + page + "_title"] = "KillerScan | " + titles[locale][i]; });
    keys.forEach(function (key, i) { words[key] = t[i]; });
    // The privacy card gets a new first sentence and keeps the rest.
    words.f_private_d = words.private + (locale.indexOf("zh") && locale !== "ja" ? " " : "") + words.f_private_d.replace(/^[^.。।۔]*[.。।۔]\s*/, "");
    delete words.private;
    // The start page's foot keeps its first and last line.
    var lines = words.hero_note.split("<br>");
    words.hero_note = lines[0] + "<br>" + lines[lines.length - 1];
    // The technical page's first paragraph already says what the last sentence here did.
    words.tk_privacy_reports = words.tk_privacy_reports.replace(/\s*[^.。।۔]+[.。।۔]$/, "");
  });
}());
