// KillerScan 2.0.1: the texts that changed with the AppImage and the Linux update check, in every language: the note under
// the Linux downloads (index.html), the update paragraph in help.html and the one in technical.html. The English text is in
// the pages. Load after ks-i18n-linux.js, whose older texts these replace, and before ks.js.
(function () {
  // The note, then: how to check, what Linux does, the rest of help_vendor, the start of tk_102_p2 and its end.
  // What Linux does is the same sentence on both pages, so it is written once.
  var texts = {
    "es": [
      "De 64 bits, para Ubuntu 22.04, Debian 12, Fedora, openSUSE Leap 16 y posteriores, sin necesidad de instalar .NET. El .deb y el .rpm se instalan en /opt/KillerScan con una entrada de menú y el comando <code>killerscan</code>; el AppImage y el .tar.gz se ejecutan desde donde los pongas. KillerScan comprueba si hay versiones nuevas y el AppImage se actualiza solo. Los demás se actualizan a mano: instala un .deb o .rpm más reciente sobre el anterior, o descomprime un .tar.gz más reciente sobre la carpeta anterior.",
      "Abre Acerca de con F12 para buscar actualizaciones de la aplicación. ",
      "En Linux, el AppImage se actualiza solo, un .deb o .rpm muestra el comando que lo actualiza y el .tar.gz abre la página de la versión. ",
      "Actualiza la base de fabricantes desde Configuración de la aplicación (Ctrl+,). Las búsquedas de fabricante funcionan sin conexión; actualizar la base requiere acceso a internet. La aplicación usa la mayor de las listas, la incluida o la actualizada localmente.",
      "KillerScan busca actualizaciones en GitHub al iniciarse, salvo que Buscar actualizaciones al iniciar esté desactivado en Configuración de la aplicación, y de nuevo al abrir Acerca de. La instalación de una actualización descarga los archivos de la versión tras confirmarla. ",
      "Actualizar la base de fabricantes descarga listas completas de Wireshark y GitHub sin enviar las direcciones MAC detectadas. Los comandos del terminal y los enlaces que abras también pueden contactar con servicios externos."],
    "fr": [
      "64 bits, pour Ubuntu 22.04, Debian 12, Fedora, openSUSE Leap 16 et les versions plus récentes, sans .NET à installer. Le .deb et le .rpm s'installent dans /opt/KillerScan avec une entrée de menu et la commande <code>killerscan</code> ; l'AppImage et le .tar.gz s'exécutent depuis l'endroit où vous les placez. KillerScan vérifie si une nouvelle version existe, et l'AppImage se met à jour toute seule. Les autres se mettent à jour à la main : installez un .deb ou .rpm plus récent par-dessus l'ancien, ou décompressez un .tar.gz plus récent par-dessus l'ancien dossier.",
      "Ouvrez À propos avec F12 pour rechercher les mises à jour de l'application. ",
      "Sous Linux, l'AppImage se met à jour toute seule, un .deb ou .rpm affiche la commande qui le met à jour, et le .tar.gz ouvre la page de la version. ",
      "Actualisez la base des fabricants depuis les Paramètres de l'application (Ctrl+,). La recherche de fabricants fonctionne hors ligne ; l'actualisation de la base nécessite un accès à internet. L'application utilise la plus grande des deux listes, celle incluse ou celle actualisée localement.",
      "KillerScan recherche des mises à jour sur GitHub au démarrage, sauf si Rechercher les mises à jour au démarrage est désactivé dans les Paramètres de l'application, puis à nouveau à l'ouverture d'À propos. L'installation d'une mise à jour télécharge les fichiers de la version après confirmation. ",
      "L'actualisation de la base des fabricants télécharge des listes complètes depuis Wireshark et GitHub sans envoyer les adresses MAC détectées. Les commandes du terminal et les liens ouverts peuvent aussi contacter des services externes."],
    "de": [
      "64-Bit, für Ubuntu 22.04, Debian 12, Fedora, openSUSE Leap 16 und neuer, ohne dass .NET installiert werden muss. Das .deb und das .rpm werden in /opt/KillerScan installiert, mit Menüeintrag und dem Befehl <code>killerscan</code>; das AppImage und das .tar.gz laufen von dort, wo du sie ablegst. KillerScan sucht nach neuen Versionen, und das AppImage aktualisiert sich selbst. Die anderen aktualisierst du von Hand: Installiere ein neueres .deb oder .rpm über das alte, oder entpacke ein neueres .tar.gz über den alten Ordner.",
      "Öffne Info mit F12, um nach App-Updates zu suchen. ",
      "Unter Linux aktualisiert sich das AppImage selbst, ein .deb oder .rpm zeigt den Befehl, der es aktualisiert, und das .tar.gz öffnet die Seite der Veröffentlichung. ",
      "Aktualisiere die Herstellerdatenbank in den App-Einstellungen (Strg+,). Herstellersuchen funktionieren offline; das Aktualisieren der Datenbank erfordert Internetzugang. Die App verwendet die größere der beiden Listen, der mitgelieferten oder der lokal aktualisierten.",
      "KillerScan sucht beim Start auf GitHub nach Updates, sofern Beim Start nach Updates suchen in den App-Einstellungen nicht ausgeschaltet ist, und erneut beim Öffnen von Info. Die Updateinstallation lädt nach Bestätigung die Veröffentlichungsdateien herunter. ",
      "Beim Aktualisieren der Herstellerdatenbank werden vollständige Listen von Wireshark und GitHub heruntergeladen, ohne gescannte MAC-Adressen zu senden. Terminalbefehle und geöffnete Links können ebenfalls externe Dienste kontaktieren."],
    "it": [
      "A 64 bit, per Ubuntu 22.04, Debian 12, Fedora, openSUSE Leap 16 e versioni successive, senza bisogno di installare .NET. Il .deb e l'.rpm si installano in /opt/KillerScan con una voce di menu e il comando <code>killerscan</code>; l'AppImage e il .tar.gz funzionano da dove li metti. KillerScan controlla se ci sono nuove versioni e l'AppImage si aggiorna da sola. Gli altri si aggiornano a mano: installa un .deb o .rpm più recente sopra il vecchio, oppure decomprimi un .tar.gz più recente sopra la vecchia cartella.",
      "Apri Informazioni con F12 per cercare aggiornamenti dell'app. ",
      "Su Linux l'AppImage si aggiorna da sola, un .deb o .rpm mostra il comando che lo aggiorna e il .tar.gz apre la pagina della versione. ",
      "Aggiorna il database dei produttori da Impostazioni app (Ctrl+,). La ricerca dei produttori funziona offline; l'aggiornamento del database richiede internet. L'app usa l'elenco più grande tra quello integrato e quello aggiornato localmente.",
      "KillerScan verifica gli aggiornamenti su GitHub all'avvio, a meno che All'avvio cerca aggiornamenti sia disattivato in Impostazioni app, e di nuovo quando si apre Informazioni. L’installazione di un aggiornamento scarica i file della versione dopo la conferma. ",
      "L’aggiornamento del database dei produttori scarica elenchi completi da Wireshark e GitHub senza inviare gli indirizzi MAC rilevati. Anche i comandi del terminale e i collegamenti aperti possono contattare servizi esterni."],
    "pt": [
      "De 64 bits, para Ubuntu 22.04, Debian 12, Fedora, openSUSE Leap 16 e mais recentes, sem precisar instalar o .NET. O .deb e o .rpm são instalados em /opt/KillerScan com uma entrada de menu e o comando <code>killerscan</code>; o AppImage e o .tar.gz rodam de onde você os colocar. O KillerScan verifica se há versões novas, e o AppImage se atualiza sozinho. Os outros são atualizados à mão: instale um .deb ou .rpm mais novo sobre o antigo, ou descompacte um .tar.gz mais novo sobre a pasta antiga.",
      "Abra Sobre com F12 para verificar atualizações do aplicativo. ",
      "No Linux, o AppImage se atualiza sozinho, um .deb ou .rpm mostra o comando que o atualiza, e o .tar.gz abre a página da versão. ",
      "Atualize o banco de dados de fabricantes em Configurações do aplicativo (Ctrl+,). As consultas de fabricantes funcionam offline; atualizar o banco de dados exige acesso à internet. O aplicativo usa a maior entre a lista embutida e a atualizada localmente.",
      "A menos que Verificar atualizações ao iniciar esteja desligado em Configurações do aplicativo, o KillerScan verifica atualizações no GitHub ao iniciar e verifica de novo quando você abre Sobre. Instalar uma atualização baixa os arquivos da versão após confirmação. ",
      "Atualizar o banco de dados de fabricantes baixa listas completas do Wireshark e do GitHub sem enviar os endereços MAC escaneados. Comandos de terminal e links que você abre também podem contatar serviços externos."],
    "ru": [
      "64-разрядная версия для Ubuntu 22.04, Debian 12, Fedora, openSUSE Leap 16 и новее, устанавливать .NET не нужно. Пакеты .deb и .rpm устанавливаются в /opt/KillerScan, добавляют пункт меню и команду <code>killerscan</code>; AppImage и .tar.gz запускаются из той папки, куда вы их положили. KillerScan проверяет, вышла ли новая версия, а AppImage обновляется сам. Остальные обновляются вручную: установите новый .deb или .rpm поверх старого либо распакуйте новый .tar.gz поверх старой папки.",
      "Нажмите F12, чтобы открыть «О программе» и проверить обновления приложения. ",
      "В Linux AppImage обновляется сам, .deb и .rpm показывают команду для обновления, а .tar.gz открывает страницу выпуска. ",
      "Базу производителей можно обновить в параметрах приложения (Ctrl+,). Поиск производителей работает офлайн; обновление базы требует интернета. Приложение выбирает больший из встроенного и локально обновленного списков.",
      "KillerScan проверяет обновления на GitHub при запуске, если в параметрах приложения не отключено «Проверять обновления при запуске», и еще раз при открытии окна «О программе». После подтверждения установки загружаются файлы выпуска. ",
      "Обновление базы производителей загружает полные списки с Wireshark и GitHub, не передавая просканированные MAC-адреса. Команды терминала и открываемые ссылки также могут обращаться к внешним службам."],
    "pl": [
      "64-bitowa, dla Ubuntu 22.04, Debiana 12, Fedory, openSUSE Leap 16 i nowszych, bez konieczności instalowania .NET. Pakiety .deb i .rpm instalują się w /opt/KillerScan z wpisem w menu i poleceniem <code>killerscan</code>; AppImage i .tar.gz uruchamiasz stamtąd, gdzie je zapiszesz. KillerScan sprawdza, czy jest nowa wersja, a AppImage aktualizuje się sam. Pozostałe aktualizuje się ręcznie: zainstaluj nowszy pakiet .deb lub .rpm na starym albo rozpakuj nowszy .tar.gz na starym folderze.",
      "Otwórz O programie klawiszem F12, aby sprawdzić aktualizacje aplikacji. ",
      "W Linuksie AppImage aktualizuje się sam, pakiet .deb lub .rpm pokazuje polecenie, które go aktualizuje, a .tar.gz otwiera stronę wydania. ",
      "Bazę producentów odświeżysz w Ustawieniach aplikacji (Ctrl+,). Wyszukiwanie producentów działa offline; odświeżenie bazy wymaga dostępu do internetu. Aplikacja używa większej z list, dołączonej lub odświeżonej lokalnie.",
      "KillerScan sprawdza aktualizacje w GitHub przy uruchomieniu, chyba że w Ustawieniach aplikacji wyłączono opcję Sprawdzaj aktualizacje przy uruchamianiu, i ponownie po otwarciu okna O programie. Instalacja aktualizacji pobiera pliki wydania po potwierdzeniu. ",
      "Odświeżenie bazy producentów pobiera pełne listy z Wireshark i GitHub bez wysyłania wykrytych adresów MAC. Polecenia terminala i otwierane odnośniki również mogą kontaktować się z usługami zewnętrznymi."],
    "cs": [
      "64bitové, pro Ubuntu 22.04, Debian 12, Fedoru, openSUSE Leap 16 a novější, bez nutnosti instalovat .NET. Balíčky .deb a .rpm se instalují do /opt/KillerScan s položkou v nabídce a příkazem <code>killerscan</code>; AppImage a .tar.gz se spouštějí odkudkoli, kam je uložíte. KillerScan kontroluje nové verze a AppImage se aktualizuje sám. Ostatní se aktualizují ručně: nainstalujte novější .deb nebo .rpm přes starý, nebo rozbalte novější .tar.gz přes starou složku.",
      "Otevřete O aplikaci klávesou F12 a zkontrolujte aktualizace aplikace. ",
      "V Linuxu se AppImage aktualizuje sám, .deb nebo .rpm ukáže příkaz, kterým se aktualizuje, a .tar.gz otevře stránku vydání. ",
      "Databázi výrobců obnovíte v Nastavení aplikace (Ctrl+,). Vyhledávání výrobců funguje offline; obnovení databáze vyžaduje přístup k internetu. Aplikace používá větší ze seznamů, přibaleného a lokálně obnoveného.",
      "KillerScan kontroluje aktualizace na GitHubu při spuštění, pokud v Nastavení aplikace nevypnete Kontrolovat aktualizace při spuštění, a znovu při otevření okna O aplikaci. Instalace aktualizace stáhne soubory vydání po potvrzení. ",
      "Obnovení databáze výrobců stáhne úplné seznamy z Wireshark a GitHubu bez odesílání zjištěných MAC adres. Příkazy terminálu a otevřené odkazy mohou také kontaktovat externí služby."],
    "tr": [
      "64 bit; Ubuntu 22.04, Debian 12, Fedora, openSUSE Leap 16 ve sonrası için, .NET kurmaya gerek yok. .deb ve .rpm, bir menü girdisi ve <code>killerscan</code> komutuyla /opt/KillerScan içine kurulur; AppImage ve .tar.gz, koyduğunuz yerden çalışır. KillerScan yeni sürüm olup olmadığını denetler ve AppImage kendini günceller. Diğerleri elle güncellenir: daha yeni bir .deb veya .rpm dosyasını eskisinin üzerine kurun ya da daha yeni bir .tar.gz dosyasını eski klasörün üzerine açın.",
      "Uygulama güncellemelerini denetlemek için F12 ile Hakkında'yı açın. ",
      "Linux'ta AppImage kendini günceller, .deb veya .rpm kendisini güncelleyen komutu gösterir, .tar.gz ise sürüm sayfasını açar. ",
      "Üretici veritabanını Uygulama Ayarları'ndan (Ctrl+,) yenileyin. Üretici aramaları çevrimdışı çalışır; veritabanını yenilemek internet erişimi gerektirir. Uygulama, yerleşik ve yerel olarak yenilenmiş listelerden büyük olanı kullanır.",
      "KillerScan, Uygulama Ayarları'nda Başlangıçta güncellemeleri denetle kapatılmadıkça başlangıçta GitHub üzerinde güncelleme kontrolü yapar ve Hakkında açıldığında yeniden kontrol eder. Güncelleme kurulumu, onaydan sonra sürüm dosyalarını indirir. ",
      "Üretici veritabanını yenilemek, taranan MAC adreslerini göndermeden Wireshark ve GitHub üzerinden tam listeleri indirir. Terminal komutları ve açtığınız bağlantılar da dış hizmetlere bağlanabilir."],
    "uk": [
      "64-розрядна версія для Ubuntu 22.04, Debian 12, Fedora, openSUSE Leap 16 і новіших, встановлювати .NET не потрібно. Пакети .deb і .rpm встановлюються в /opt/KillerScan, додають пункт меню та команду <code>killerscan</code>; AppImage і .tar.gz запускаються з тієї теки, куди ви їх покладете. KillerScan перевіряє, чи вийшла нова версія, а AppImage оновлюється сам. Решта оновлюється вручну: встановіть новіший .deb або .rpm поверх старого або розпакуйте новіший .tar.gz поверх старої теки.",
      "Натисніть F12, щоб відкрити «Про програму» й перевірити оновлення застосунку. ",
      "У Linux AppImage оновлюється сам, .deb і .rpm показують команду для оновлення, а .tar.gz відкриває сторінку випуску. ",
      "Базу виробників можна оновити в параметрах застосунку (Ctrl+,). Пошук виробників працює офлайн; оновлення бази потребує інтернету. Застосунок вибирає більший зі вбудованого та локально оновленого списків.",
      "KillerScan перевіряє оновлення на GitHub під час запуску, якщо в параметрах застосунку не вимкнено «Перевіряти оновлення під час запуску», і ще раз під час відкриття вікна «Про програму». Після підтвердження встановлення завантажуються файли випуску. ",
      "Оновлення бази виробників завантажує повні списки з Wireshark і GitHub, не передаючи просканованих MAC-адрес. Команди терміналу та посилання, що відкриваються, також можуть звертатися до зовнішніх служб."],
    "sv": [
      "64-bitars, för Ubuntu 22.04, Debian 12, Fedora, openSUSE Leap 16 och senare, utan att .NET behöver installeras. .deb och .rpm installeras i /opt/KillerScan med en menypost och kommandot <code>killerscan</code>; AppImage och .tar.gz körs från den plats där du lägger dem. KillerScan söker efter nya versioner, och AppImage uppdaterar sig själv. De andra uppdateras för hand: installera en nyare .deb eller .rpm över den gamla, eller packa upp en nyare .tar.gz över den gamla mappen.",
      "Öppna Om med F12 för att söka efter appuppdateringar. ",
      "I Linux uppdaterar AppImage sig själv, en .deb eller .rpm visar kommandot som uppdaterar den, och .tar.gz öppnar utgåvans sida. ",
      "Uppdatera tillverkardatabasen i Appinställningar (Ctrl+,). Tillverkaruppslag fungerar offline, men för att uppdatera databasen krävs internetåtkomst. Appen använder den största av sin inbyggda och sin lokalt uppdaterade lista.",
      "KillerScan söker efter uppdateringar på GitHub vid start, om inte Sök efter uppdateringar vid start är avstängt i Appinställningar, och söker igen när du öppnar Om. När du installerar en uppdatering hämtas utgivningsfilerna efter bekräftelse. ",
      "När tillverkardatabasen uppdateras hämtas fullständiga listor från Wireshark och GitHub, utan att skannade MAC-adresser skickas. Terminalkommandon och länkar du öppnar kan också kontakta externa tjänster."],
    "nb": [
      "64-bits, for Ubuntu 22.04, Debian 12, Fedora, openSUSE Leap 16 og nyere, uten at .NET må installeres. .deb og .rpm installeres i /opt/KillerScan med et menyvalg og kommandoen <code>killerscan</code>; AppImage og .tar.gz kjører fra der du legger dem. KillerScan ser etter nye versjoner, og AppImage oppdaterer seg selv. De andre oppdateres for hånd: installer en nyere .deb eller .rpm over den gamle, eller pakk ut en nyere .tar.gz over den gamle mappen.",
      "Åpne Om med F12 for å se etter appoppdateringer. ",
      "På Linux oppdaterer AppImage seg selv, en .deb eller .rpm viser kommandoen som oppdaterer den, og .tar.gz åpner utgivelsessiden. ",
      "Oppdater produsentdatabasen i Appinnstillinger (Ctrl+,). Produsentoppslag fungerer frakoblet; oppdatering av databasen krever internettilgang. Appen bruker den største av den medfølgende og den lokalt oppdaterte listen.",
      "KillerScan sjekker GitHub for oppdateringer ved oppstart, og sjekker igjen når du åpner Om, med mindre Se etter oppdateringer ved oppstart er slått av i Appinnstillinger. Installasjon av en oppdatering laster ned utgivelsesfiler etter bekreftelse. ",
      "Oppdatering av produsentdatabasen laster ned fullstendige lister fra Wireshark og GitHub uten å sende skannede MAC-adresser. Terminalkommandoer og lenker du åpner kan også kontakte eksterne tjenester."],
    "hu": [
      "64 bites, Ubuntu 22.04-hez, Debian 12-höz, Fedorához, openSUSE Leap 16-hoz és újabbakhoz, .NET telepítése nélkül. A .deb és az .rpm az /opt/KillerScan mappába települ menübejegyzéssel és a <code>killerscan</code> paranccsal; az AppImage és a .tar.gz onnan fut, ahová teszed. A KillerScan megnézi, van-e új verzió, az AppImage pedig magától frissül. A többit kézzel kell frissíteni: telepíts egy újabb .deb vagy .rpm csomagot a régi fölé, vagy csomagolj ki egy újabb .tar.gz fájlt a régi mappa fölé.",
      "Az F12 megnyitja a Névjegyet, ahol alkalmazásfrissítést kereshetsz. ",
      "Linuxon az AppImage magától frissül, a .deb és az .rpm megmutatja a frissítő parancsot, a .tar.gz pedig megnyitja a kiadás oldalát. ",
      "A gyártóadatbázist az Alkalmazásbeállításokban (Ctrl+,) frissítheted. A gyártókeresés offline működik, a frissítéshez internet kell. Az alkalmazás a beépített és a helyben frissített lista közül a nagyobbat használja.",
      "A KillerScan indításkor frissítéseket keres a GitHubon, hacsak az Alkalmazásbeállításokban ki nem kapcsolod a Frissítések keresése indításkor beállítást, és a Névjegy megnyitásakor újra keres. Frissítés telepítésekor megerősítés után letölti a kiadás fájljait. ",
      "A gyártói adatbázis frissítése teljes listákat tölt le a Wireshark és a GitHub oldaláról, a felderített MAC-címek elküldése nélkül. A terminálparancsok és a megnyitott hivatkozások is elérhetnek külső szolgáltatásokat."],
    "ja": [
      "64 ビット版で、Ubuntu 22.04、Debian 12、Fedora、openSUSE Leap 16 以降に対応し、.NET のインストールは不要です。.deb と .rpm は /opt/KillerScan にインストールされ、メニュー項目と <code>killerscan</code> コマンドが追加されます。AppImage と .tar.gz は置いた場所からそのまま実行できます。KillerScan は新しいバージョンがあるかどうかを確認し、AppImage は自動で更新されます。それ以外は手動で更新します。新しい .deb または .rpm を古いものの上からインストールするか、新しい .tar.gz を古いフォルダーの上に展開してください。",
      "アプリの更新を確認するには、F12 で「バージョン情報」を開きます。",
      "Linux では、AppImage は自動で更新され、.deb と .rpm は更新用のコマンドを表示し、.tar.gz はリリースページを開きます。",
      "メーカーのデータベースは「アプリの設定」(Ctrl+,) から更新します。メーカーの検索はオフラインでも動作しますが、データベースの更新にはインターネット接続が必要です。アプリは、同梱のリストとローカルで更新したリストのうち大きいほうを使います。",
      "アプリの設定で「起動時に更新を確認する」をオフにしていない限り、KillerScan は起動時に GitHub で更新を確認し、「バージョン情報」を開いたときにも再度確認します。更新のインストールでは、確認後にリリースファイルをダウンロードします。",
      "メーカーのデータベース更新は Wireshark と GitHub から完全なリストを取得し、スキャンした MAC アドレスは送信しません。ターミナルのコマンドや開いたリンクも外部サービスに接続する場合があります。"],
    "ko": [
      "64비트이며 Ubuntu 22.04, Debian 12, Fedora, openSUSE Leap 16 이상을 지원하고, .NET은 따로 설치할 필요가 없습니다. .deb와 .rpm은 /opt/KillerScan에 설치되고 메뉴 항목과 <code>killerscan</code> 명령이 추가되며, AppImage와 .tar.gz는 둔 위치에서 바로 실행됩니다. KillerScan은 새 버전이 있는지 확인하며, AppImage는 스스로 업데이트됩니다. 나머지는 직접 업데이트합니다. 새 .deb 또는 .rpm을 기존 버전 위에 설치하거나, 새 .tar.gz의 압축을 기존 폴더 위에 풀어 주세요.",
      "F12로 정보를 열어 앱 업데이트를 확인합니다. ",
      "Linux에서 AppImage는 스스로 업데이트되고, .deb와 .rpm은 업데이트하는 명령을 보여 주며, .tar.gz는 릴리스 페이지를 엽니다. ",
      "제조업체 데이터베이스는 앱 설정(Ctrl+,)에서 새로 고칩니다. 제조업체 조회는 오프라인에서도 작동하며, 데이터베이스를 새로 고치려면 인터넷 연결이 필요합니다. 앱은 내장 목록과 로컬에서 새로 고친 목록 중 더 큰 쪽을 사용합니다.",
      "KillerScan은 앱 설정에서 시작할 때 업데이트 확인을 끄지 않았다면 시작할 때 GitHub에서 업데이트를 확인하고, 정보를 열 때 다시 확인합니다. 업데이트를 설치하면 확인 후 릴리스 파일을 내려받습니다. ",
      "제조업체 데이터베이스를 새로 고치면 스캔한 MAC 주소는 전송하지 않고 Wireshark와 GitHub에서 전체 목록을 내려받습니다. 터미널 명령과 사용자가 여는 링크도 외부 서비스에 접속할 수 있습니다."],
    "vi": [
      "Bản 64 bit, cho Ubuntu 22.04, Debian 12, Fedora, openSUSE Leap 16 trở lên, không cần cài .NET. Gói .deb và .rpm cài vào /opt/KillerScan cùng một mục trong menu và lệnh <code>killerscan</code>; AppImage và .tar.gz chạy từ bất kỳ nơi nào bạn đặt chúng. KillerScan kiểm tra xem có phiên bản mới không, và AppImage tự cập nhật. Các bản còn lại cập nhật bằng tay: cài gói .deb hoặc .rpm mới hơn đè lên bản cũ, hoặc giải nén .tar.gz mới hơn đè lên thư mục cũ.",
      "Mở Giới thiệu bằng F12 để kiểm tra cập nhật ứng dụng. ",
      "Trên Linux, AppImage tự cập nhật, gói .deb hoặc .rpm hiện lệnh để cập nhật nó, còn bản .tar.gz mở trang phát hành. ",
      "Làm mới cơ sở dữ liệu nhà sản xuất từ Cài đặt ứng dụng (Ctrl+,). Tra cứu nhà sản xuất hoạt động ngoại tuyến; làm mới cơ sở dữ liệu cần truy cập internet. Ứng dụng dùng danh sách lớn hơn trong hai danh sách: bản tích hợp sẵn và bản đã làm mới cục bộ.",
      "Trừ khi Kiểm tra cập nhật khi khởi động bị tắt trong Cài đặt ứng dụng, KillerScan kiểm tra GitHub để tìm cập nhật khi khởi động và kiểm tra lại khi bạn mở Giới thiệu. Cài đặt bản cập nhật tải về các tệp phát hành sau khi xác nhận. ",
      "Làm mới cơ sở dữ liệu nhà sản xuất tải về danh sách đầy đủ từ Wireshark và GitHub mà không gửi địa chỉ MAC đã quét. Các lệnh trong terminal và các liên kết bạn mở cũng có thể liên hệ với các dịch vụ bên ngoài."],
    "id": [
      "64-bit, untuk Ubuntu 22.04, Debian 12, Fedora, openSUSE Leap 16, dan yang lebih baru, tanpa perlu menginstal .NET. Paket .deb dan .rpm diinstal di /opt/KillerScan dengan entri menu dan perintah <code>killerscan</code>; AppImage dan .tar.gz berjalan dari mana pun Anda menaruhnya. KillerScan memeriksa apakah ada versi baru, dan AppImage memperbarui dirinya sendiri. Yang lain diperbarui secara manual: instal .deb atau .rpm yang lebih baru di atas yang lama, atau ekstrak .tar.gz yang lebih baru di atas folder lama.",
      "Buka Tentang dengan F12 untuk memeriksa pembaruan aplikasi. ",
      "Di Linux, AppImage memperbarui dirinya sendiri, .deb atau .rpm menampilkan perintah untuk memperbaruinya, dan .tar.gz membuka halaman rilis. ",
      "Segarkan database vendor dari Pengaturan Aplikasi (Ctrl+,). Pencarian vendor berfungsi offline; menyegarkan database memerlukan akses internet. Aplikasi memakai yang lebih besar antara daftar bawaannya dan daftar yang disegarkan secara lokal.",
      "KillerScan memeriksa pembaruan di GitHub saat startup kecuali Periksa pembaruan saat startup dimatikan di Pengaturan Aplikasi, dan lagi saat Tentang dibuka. Menginstal pembaruan mengunduh file rilis setelah konfirmasi. ",
      "Menyegarkan basis data vendor mengunduh daftar lengkap dari Wireshark dan GitHub tanpa mengirim alamat MAC yang dipindai. Perintah terminal dan tautan yang Anda buka juga dapat menghubungi layanan eksternal."],
    "bn": [
      "৬৪-বিট, Ubuntu 22.04, Debian 12, Fedora, openSUSE Leap 16 ও তার পরের সংস্করণের জন্য, .NET ইনস্টল করতে হয় না। .deb ও .rpm একটি মেনু এন্ট্রি ও <code>killerscan</code> কমান্ড সহ /opt/KillerScan-এ ইনস্টল হয়; AppImage ও .tar.gz আপনি যেখানে রাখবেন সেখান থেকেই চলে। KillerScan নতুন সংস্করণ আছে কি না পরীক্ষা করে, আর AppImage নিজে থেকেই আপডেট হয়। বাকিগুলো হাতে আপডেট করতে হয়: নতুন .deb বা .rpm পুরোনোটির ওপর ইনস্টল করুন, অথবা নতুন .tar.gz পুরোনো ফোল্ডারের ওপর আনপ্যাক করুন।",
      "অ্যাপের আপডেট পরীক্ষা করতে F12 দিয়ে পরিচিতি খুলুন। ",
      "Linux-এ AppImage নিজে থেকেই আপডেট হয়, .deb বা .rpm সেটি আপডেট করার কমান্ড দেখায়, আর .tar.gz রিলিজের পাতা খোলে। ",
      "নির্মাতার ডেটাবেস হালনাগাদ করুন অ্যাপ সেটিংস (Ctrl+,) থেকে। প্রস্তুতকারক অনুসন্ধান অফলাইনেও কাজ করে; ডেটাবেস হালনাগাদে ইন্টারনেট প্রয়োজন। অ্যাপটি সঙ্গে আসা তালিকা ও স্থানীয়ভাবে হালনাগাদ করা তালিকার মধ্যে বড়টি ব্যবহার করে।",
      "অ্যাপ সেটিংসে চালু হওয়ার সময় আপডেট পরীক্ষা করুন বন্ধ না থাকলে KillerScan চালু হওয়ার সময় GitHub-এ আপডেট পরীক্ষা করে, এবং পরিচিতি খুললে আবার পরীক্ষা করে। আপডেট ইনস্টল করতে সম্মতি দেওয়ার পর রিলিজের ফাইল ডাউনলোড হয়। ",
      "নির্মাতার ডেটাবেস হালনাগাদ করলে Wireshark ও GitHub থেকে সম্পূর্ণ তালিকা ডাউনলোড হয়, স্ক্যানে পাওয়া MAC ঠিকানা পাঠানো হয় না। টার্মিনালের কমান্ড ও আপনার খোলা লিংকও বাইরের পরিষেবার সঙ্গে যোগাযোগ করতে পারে।"],
    "kk": [
      "64 биттік, Ubuntu 22.04, Debian 12, Fedora, openSUSE Leap 16 және одан жаңа нұсқаларға арналған, .NET орнату қажет емес. .deb және .rpm /opt/KillerScan ішіне орнатылады, мәзір элементі мен <code>killerscan</code> пәрменін қосады; AppImage және .tar.gz өзіңіз қойған жерден іске қосылады. KillerScan жаңа нұсқа шыққанын тексереді, ал AppImage өздігінен жаңартылады. Қалғандары қолмен жаңартылады: жаңа .deb немесе .rpm файлын ескісінің үстінен орнатыңыз немесе жаңа .tar.gz файлын ескі қалтаның үстіне шығарыңыз.",
      "Қолданба жаңартуларын тексеру үшін F12 арқылы Қолданба туралы бөлімін ашыңыз. ",
      "Linux жүйесінде AppImage өздігінен жаңартылады, .deb немесе .rpm оны жаңартатын пәрменді көрсетеді, ал .tar.gz шығарылым бетін ашады. ",
      "Өндірушілер дерекқорын Қолданба параметрлерінен (Ctrl+,) жаңартыңыз. Өндірушіні іздеу офлайн жұмыс істейді; дерекқорды жаңартуға интернет қажет. Қолданба жинақтағы және жергілікті жаңартылған тізімнің үлкенін пайдаланады.",
      "Қолданба параметрлерінде «Іске қосылғанда жаңартуларды тексеру» өшірілмесе, KillerScan іске қосылғанда GitHub-та жаңартуларды тексереді, әрі «Қолданба туралы» ашылғанда тағы тексереді. Жаңартуды орнату расталғаннан кейін шығарылым файлдарын жүктейді. ",
      "Өндірушілер дерекқорын жаңарту Wireshark пен GitHub-тан толық тізімдерді жүктейді, сканерленген MAC мекенжайларын жібермейді. Терминал командалары мен ашылған сілтемелер де сыртқы қызметтерге қосылуы мүмкін."],
    "sl": [
      "64-bitna, za Ubuntu 22.04, Debian 12, Fedoro, openSUSE Leap 16 in novejše, namestitev .NET ni potrebna. Paketa .deb in .rpm se namestita v /opt/KillerScan z vnosom v meniju in ukazom <code>killerscan</code>; AppImage in .tar.gz tečeta iz mape, kamor ju shraniš. KillerScan preverja, ali je na voljo nova različica, AppImage pa se posodobi sam. Druge posodobi ročno: novejši .deb ali .rpm namesti čez starega ali pa razpakiraj novejši .tar.gz čez staro mapo.",
      "S F12 odpri O programu, kjer preveriš posodobitve programa. ",
      "V Linuxu se AppImage posodobi sam, .deb ali .rpm pokaže ukaz, ki ga posodobi, .tar.gz pa odpre stran izdaje. ",
      "Zbirko proizvajalcev osvežiš v Nastavitvah aplikacije (Ctrl+,). Iskanje proizvajalcev deluje brez povezave; osveževanje zbirke zahteva internetni dostop. Program uporabi večjo od vgrajene in lokalno osvežene zbirke.",
      "KillerScan ob zagonu preveri posodobitve na GitHubu, razen če je v Nastavitvah aplikacije izklopljeno Ob zagonu preveri posodobitve, in jih preveri znova, ko odpreš O programu. Po potrditvi posodobitve prenese datoteke izdaje. ",
      "Osvežitev zbirke proizvajalcev prenese celotne sezname z Wireshark in GitHub brez pošiljanja pregledanih naslovov MAC. Ukazi terminala in odprte povezave lahko vzpostavijo tudi druge zunanje povezave."],
    "hi": [
      "64-बिट, Ubuntu 22.04, Debian 12, Fedora, openSUSE Leap 16 और नए संस्करणों के लिए, .NET इंस्टॉल करने की ज़रूरत नहीं। .deb और .rpm /opt/KillerScan में इंस्टॉल होते हैं और एक मेनू प्रविष्टि तथा <code>killerscan</code> कमांड जोड़ते हैं; AppImage और .tar.gz उसी जगह से चलते हैं जहाँ आप उन्हें रखें। KillerScan नए संस्करण की जाँच करता है, और AppImage खुद अपडेट हो जाता है। बाकी को हाथ से अपडेट करें: नया .deb या .rpm पुराने के ऊपर इंस्टॉल करें, या नया .tar.gz पुराने फ़ोल्डर के ऊपर खोल दें।",
      "ऐप अपडेट जाँचने के लिए F12 से परिचय खोलें। ",
      "Linux पर AppImage खुद अपडेट हो जाता है, .deb या .rpm उसे अपडेट करने वाला कमांड दिखाता है, और .tar.gz रिलीज़ का पेज खोलता है। ",
      "विक्रेता डेटाबेस को ऐप सेटिंग (Ctrl+,) से ताज़ा करें। विक्रेता खोज ऑफ़लाइन काम करती है; डेटाबेस ताज़ा करने के लिए इंटरनेट चाहिए। ऐप अपनी शामिल और स्थानीय रूप से ताज़ा की गई सूचियों में से बड़ी सूची इस्तेमाल करता है।",
      "KillerScan शुरू होने पर GitHub पर अपडेट जाँचता है, जब तक ऐप सेटिंग में शुरू होने पर अपडेट जाँचें बंद न हो, और परिचय खुलने पर फिर से। अपडेट इंस्टॉल करने पर पुष्टि के बाद रिलीज़ फ़ाइलें डाउनलोड होती हैं। ",
      "विक्रेता डेटाबेस ताज़ा करने पर Wireshark और GitHub से पूरी सूचियाँ डाउनलोड होती हैं, स्कैन किए गए MAC पते भेजे बिना। टर्मिनल कमांड और आपके खोले लिंक भी बाहरी सेवाओं से संपर्क कर सकते हैं।"],
    "zh-cn": [
      "64 位，适用于 Ubuntu 22.04、Debian 12、Fedora、openSUSE Leap 16 及更高版本，无需安装 .NET。.deb 和 .rpm 安装在 /opt/KillerScan，并添加菜单项和 <code>killerscan</code> 命令；AppImage 和 .tar.gz 放在哪里就从哪里运行。KillerScan 会检查是否有新版本，AppImage 会自行更新。其他文件需要手动更新：把较新的 .deb 或 .rpm 覆盖安装到旧版本上，或把较新的 .tar.gz 解压覆盖到旧文件夹上。",
      "按 F12 打开“关于”以检查应用更新。",
      "在 Linux 上，AppImage 会自行更新，.deb 和 .rpm 会显示用来更新的命令，.tar.gz 会打开发布页面。",
      "在应用设置（Ctrl+,）中刷新厂商数据库。厂商查询可离线使用；刷新数据库需要互联网。应用会使用内置与本地更新列表中条目较多的一份。",
      "除非在应用设置中关闭“启动时检查更新”，否则 KillerScan 会在启动时向 GitHub 检查更新，打开“关于”时也会再次检查。确认安装更新后，才会下载发布文件。",
      "刷新厂商数据库会从 Wireshark 和 GitHub 下载完整列表，不会发送扫描到的 MAC 地址。终端命令及您打开的链接也可能连接到外部服务。"],
    "zh": [
      "64 位元，適用於 Ubuntu 22.04、Debian 12、Fedora、openSUSE Leap 16 及更新版本，不需要安裝 .NET。.deb 和 .rpm 安裝在 /opt/KillerScan，並加入選單項目與 <code>killerscan</code> 指令；AppImage 和 .tar.gz 放在哪裡就從哪裡執行。KillerScan 會檢查是否有新版本，AppImage 會自行更新。其他檔案需要手動更新：把較新的 .deb 或 .rpm 覆蓋安裝到舊版本上，或把較新的 .tar.gz 解壓縮覆蓋到舊資料夾上。",
      "按 F12 開啟「關於」以檢查應用程式更新。",
      "在 Linux 上，AppImage 會自行更新，.deb 和 .rpm 會顯示用來更新的指令，.tar.gz 會開啟發行頁面。",
      "在應用程式設定（Ctrl+,）中重新整理廠商資料庫。廠商查詢可離線使用；重新整理資料庫需要網際網路。應用程式會使用內附與本機更新清單中項目較多的一份。",
      "除非在應用程式設定中關閉「啟動時檢查更新」，否則 KillerScan 會在啟動時向 GitHub 檢查更新，開啟「關於」時也會再次檢查。確認安裝更新後，才會下載發行檔案。",
      "重新整理廠商資料庫會從 Wireshark 和 GitHub 下載完整清單，不會傳送掃描到的 MAC 位址。終端機命令及您開啟的連結也可能連線至外部服務。"],
    "ar": [
      "64 بت، لأنظمة Ubuntu 22.04 وDebian 12 وFedora وopenSUSE Leap 16 وما بعدها، دون الحاجة إلى تثبيت ‎.NET. تُثبَّت حزمتا ‎.deb و‎.rpm في ‎/opt/KillerScan مع عنصر في القائمة والأمر <code>killerscan</code>؛ ويعمل ملفا AppImage و‎.tar.gz من المكان الذي تضعهما فيه. يتحقق KillerScan من وجود إصدار جديد، ويحدّث ملف AppImage نفسه بنفسه. أما البقية فتُحدَّث يدويًا: ثبّت حزمة ‎.deb أو ‎.rpm أحدث فوق القديمة، أو فُكّ ضغط ملف ‎.tar.gz أحدث فوق المجلد القديم.",
      "افتح حول بالضغط على F12 للتحقق من تحديثات التطبيق. ",
      "وفي Linux، يحدّث ملف AppImage نفسه بنفسه، وتعرض حزمة ‎.deb أو ‎.rpm الأمر الذي يحدّثها، ويفتح ملف ‎.tar.gz صفحة الإصدار. ",
      "حدّث قاعدة بيانات الشركات المصنّعة من إعدادات التطبيق (Ctrl+,). يعمل البحث عن الشركات المصنّعة دون اتصال؛ أما تحديث قاعدة البيانات فيتطلب الوصول إلى الإنترنت. يستخدم التطبيق الأكبر بين قائمته المضمّنة والقائمة المحدّثة محليًا.",
      "يتحقق KillerScan من وجود تحديثات على GitHub عند بدء التشغيل ما لم يكن خيار «البحث عن تحديثات عند بدء التشغيل» معطّلًا في إعدادات التطبيق، ومرة أخرى عند فتح «حول». ويؤدي تثبيت تحديث إلى تنزيل ملفات الإصدار بعد التأكيد. ",
      "ويؤدي تحديث قاعدة بيانات الشركات المصنّعة إلى تنزيل القوائم الكاملة من Wireshark وGitHub دون إرسال عناوين MAC التي فُحصت. وقد تتصل أوامر الطرفية والروابط التي تفتحها بخدمات خارجية أيضًا."],
    "he": [
      "64 סיביות, עבור Ubuntu 22.04, Debian 12, Fedora, openSUSE Leap 16 ואילך, ללא צורך בהתקנת ‎.NET. חבילות ‎.deb ו-‎.rpm מותקנות ב-‎/opt/KillerScan עם פריט בתפריט והפקודה <code>killerscan</code>; קובצי ה-AppImage וה-‎.tar.gz רצים מהמקום שבו תניחו אותם. KillerScan בודק אם יש גרסה חדשה, וקובץ ה-AppImage מתעדכן בעצמו. את האחרים מעדכנים ידנית: התקינו קובץ ‎.deb או ‎.rpm חדש יותר מעל הישן, או חלצו קובץ ‎.tar.gz חדש יותר מעל התיקייה הישנה.",
      "פתחו את אודות עם F12 כדי לבדוק אם יש עדכוני יישום. ",
      "ב-Linux קובץ ה-AppImage מתעדכן בעצמו, חבילת ‎.deb או ‎.rpm מציגה את הפקודה שמעדכנת אותה, וה-‎.tar.gz פותח את דף הגרסה. ",
      "רעננו את מסד נתוני היצרנים מהגדרות היישום (Ctrl+,). חיפושי יצרנים פועלים ללא חיבור לרשת; רענון המסד דורש גישה לאינטרנט. היישום משתמש בגדולה מבין הרשימה המצורפת והרשימה שרועננה מקומית.",
      "KillerScan בודק ב-GitHub אם יש עדכונים בהפעלה, אלא אם האפשרות בדיקת עדכונים בעת ההפעלה כבויה בהגדרות היישום, ושוב כשנפתח אודות. התקנת עדכון מורידה קובצי גרסה לאחר אישור. ",
      "רענון מסד נתוני היצרנים מוריד רשימות מלאות מ-Wireshark ומ-GitHub בלי לשלוח כתובות MAC שנסרקו. פקודות טרמינל וקישורים שאתם פותחים עשויים גם הם ליצור קשר עם שירותים חיצוניים."],
    "fa": [
      "۶۴ بیتی، برای Ubuntu 22.04 و Debian 12 و Fedora و openSUSE Leap 16 و جدیدتر، بدون نیاز به نصب ‎.NET. بسته‌های ‎.deb و ‎.rpm در ‎/opt/KillerScan نصب می‌شوند و یک گزینهٔ منو و فرمان <code>killerscan</code> اضافه می‌کنند؛ AppImage و ‎.tar.gz از همان جایی که بگذارید اجرا می‌شوند. برنامهٔ KillerScan بررسی می‌کند که نسخهٔ جدیدی هست یا نه، و AppImage خودش به‌روز می‌شود. بقیه را دستی به‌روز کنید: یک ‎.deb یا ‎.rpm جدیدتر را روی نسخه قبلی نصب کنید، یا یک ‎.tar.gz جدیدتر را روی پوشه قبلی باز کنید.",
      "برای بررسی به‌روزرسانی برنامه، درباره را با F12 باز کنید. ",
      "در Linux، نسخهٔ AppImage خودش به‌روز می‌شود، بستهٔ ‎.deb یا ‎.rpm فرمانی را نشان می‌دهد که آن را به‌روز می‌کند، و ‎.tar.gz صفحهٔ انتشار را باز می‌کند. ",
      "پایگاه داده سازندگان را از تنظیمات برنامه (Ctrl+,) تازه‌سازی کنید. جست‌وجوی سازنده آفلاین کار می‌کند؛ تازه‌سازی پایگاه داده به اینترنت نیاز دارد. برنامه از بزرگ‌ترین فهرست بین فهرست همراه برنامه و فهرست تازه‌سازی‌شده محلی استفاده می‌کند.",
      "برنامهٔ KillerScan هنگام شروع، به‌روزرسانی را از GitHub بررسی می‌کند، مگر اینکه «بررسی به‌روزرسانی هنگام شروع» در تنظیمات برنامه خاموش باشد، و هنگام باز شدن درباره هم دوباره بررسی می‌کند. نصب یک به‌روزرسانی پس از تأیید، فایل‌های انتشار را دانلود می‌کند. ",
      "تازه‌سازی پایگاه داده سازندگان، فهرست‌های کامل را از Wireshark و GitHub دانلود می‌کند، بدون اینکه نشانی‌های MAC اسکن‌شده را بفرستد. دستورهای ترمینال و پیوندهایی که باز می‌کنید هم ممکن است با سرویس‌های بیرونی تماس بگیرند."],
    "ur": [
      "64 بٹ، Ubuntu 22.04، Debian 12، Fedora، openSUSE Leap 16 اور نئے ورژنز کے لیے، ‎.NET انسٹال کرنے کی ضرورت نہیں۔ ‎.deb اور ‎.rpm ‎/opt/KillerScan میں انسٹال ہوتے ہیں اور مینو انٹری اور <code>killerscan</code> کمانڈ شامل کرتے ہیں؛ AppImage اور ‎.tar.gz اسی جگہ سے چلتے ہیں جہاں آپ انہیں رکھیں۔ ایپ KillerScan نئے ورژن کی جانچ کرتی ہے، اور AppImage خود اپ ڈیٹ ہو جاتی ہے۔ باقی ہاتھ سے اپ ڈیٹ ہوتے ہیں: نیا ‎.deb یا ‎.rpm پرانے پر انسٹال کر دیں، یا نیا ‎.tar.gz پرانے فولڈر پر کھول دیں۔",
      "ایپ کی اپ ڈیٹس دیکھنے کے لیے F12 سے تعارف کھولیں۔ ",
      "Linux پر AppImage خود اپ ڈیٹ ہو جاتی ہے، ‎.deb یا ‎.rpm وہ کمانڈ دکھاتا ہے جو اسے اپ ڈیٹ کرتی ہے، اور ‎.tar.gz ریلیز کا صفحہ کھولتا ہے۔ ",
      "وینڈر ڈیٹا بیس کو ایپ کی ترتیبات (Ctrl+,) سے ریفریش کریں۔ وینڈر کی تلاش آف لائن کام کرتی ہے؛ ڈیٹا بیس ریفریش کرنے کے لیے انٹرنیٹ درکار ہے۔ ایپ اپنی ساتھ آنے والی اور مقامی طور پر ریفریش کی گئی فہرستوں میں سے بڑی والی استعمال کرتی ہے۔",
      "ایپ KillerScan شروع ہونے پر GitHub سے اپ ڈیٹس چیک کرتی ہے، جب تک ایپ کی ترتیبات میں شروع ہونے پر اپ ڈیٹس چیک کریں بند نہ ہو، اور تعارف کھلنے پر دوبارہ۔ اپ ڈیٹ انسٹال کرنے پر تصدیق کے بعد ریلیز فائلیں ڈاؤن لوڈ ہوتی ہیں۔ ",
      "وینڈر ڈیٹا بیس تازہ کرنے سے Wireshark اور GitHub سے مکمل فہرستیں ڈاؤن لوڈ ہوتی ہیں اور اسکین کیے گئے MAC ایڈریس نہیں بھیجے جاتے۔ ٹرمینل کمانڈز اور وہ لنکس جو آپ کھولتے ہیں وہ بھی بیرونی سروسز سے رابطہ کر سکتے ہیں۔"]
  };
  Object.keys(texts).forEach(function (locale) {
    var words = I18N[locale], t = texts[locale];
    if (!words) return;
    words.lin_dl_note = t[0];
    words.help_vendor = t[1] + t[2] + t[3];
    words.tk_102_p2 = t[4] + t[2] + t[5];
  });
}());
