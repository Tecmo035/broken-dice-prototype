# Gece Raporu (2 Aralık 2026)

Bu dosya commit'lenmedi. Okuduktan sonra silebilirsin.

## Özet

| Prompt | Durum | Commit |
|---|---|---|
| 1. Parça Sunağı ve demo sonu | Bitti | `fa88b6b` |
| 2. 9 bölümlü dünya ve zindan yapısı | Bitti (2 commit) | `d1f3893`, `4337c5d` |
| 3. 1-3 / 1-5 NPC kilitli odalar | Bitti | `e91501e` |
| 4. Ağır saldırı ve ulti | Bitti (2 commit) | `c9f069a`, `6937d7e` |
| 5. Sahte Peygamber ve 3. zar | Bitti | `64b7cea` |
| 6. 1-9 kaçış sekansı | Bitti | `79a44ce` |
| 7. Boss sinematikleri | Bitti | `84e3f77` |
| 8–10 | Aşağıdaki bölümlere bak | — |

**Neden durdum:** 21:20'de 5 saatlik limitin %76'sı dolmuştu ve sıfırlanma 23:10'daydı. Prompt 4 büyük bir iş; limit ortasında kesilip yarım kalma riski vardı. Senin "yarım iş kalmasın" kuralın gereği başlamadım.

Her commit'ten önce derleme hatasızdı, Unity Console'da yeni hata ya da uyarı yoktu, EditMode testleri geçti (116/116). Push yapılmadı.

## Verdiğim kararlar

1. **Prompt 2'nin çoğu zaten yapılmıştı.** 9 bölümlü dünya, dünyaya göre oda sayısı (5–9, +2…) ve bölüm bölüm artan zorluk kodda vardı. Prompt'taki "Mahzen 5 zindanlı" bilgisi eskiydi. Eksik olanları ekledim: boss bölümünde 2–3 oda + arena, savaşsız odalar, şablon, havuz, doğrulama.
2. **Kayıt göçü:** Git geçmişinde 5 bölümlü bir kayıt düzeni hiç olmamış; kayıt sistemi 9 bölümle birlikte gelmiş. Yine de kayda artık `dungeonsPerWorld` yazılıyor. İleride düzen değişirse açık bölüm otomatik taşınır (testli). Alanı olmayan eski kayıtlar 9 bölümlü sayılıyor.
3. **Savaşsız oda kapıları:** Kapının arkasındaki oda, kapı açılırken seçiliyor. Boş ve NPC odasına giden kapının işareti gri (ödül yok). Tuzak ve ödül odaları kapının ödülünü sandıkta veriyor. Savaşsız odalar +1 zar vermiyor.
4. **Oranlar:** boş %6, tuzak %7, ödül %4, NPC %0 (Maskeli Yabancı gelince açılır). Bölüm başına en çok 2 savaşsız oda; ilk 2 oda ve boss bölümü hep savaş. Hepsi `Resources/Dungeons/WorldCatalog`'da.
5. **Aynalama:** Negatif ölçek yerine her parçanın konumu ve dönüşü yansıtılıyor. Böylece collider uyarısı çıkmıyor.
6. **Oda çizimleri (Trello zip):** Odalara dönüştürmedim. Sadece şablon ve araç var (konuştuğumuz Seçenek 1).
7. **NPC kurtarma geliştirici koşusunda da kaydediliyor** (F1'den başlatılan bölüm). Test kolay olsun diye böyle yaptım; F1'deki "NPC kilitlerini sıfırla" ile geri alınır.
8. **Eski kayıtlarda NPC:** 1-3'ü geçmiş kayıtta Eğitmen, 1-5'i geçmiş kayıtta Tüccar bulunmuş sayılıyor.
9. **Diyaloglar:** Prompt'taki iki cümle aynen kullanıldı (`Data/Dialogues`). Ek satır yazmadım.

## Unity'de test adımları

Testlerde gerçek kaydını yedekleyip geri koydum. Yedek: `%USERPROFILE%\AppData\LocalLow\DefaultCompany\BrokenDice\brokendice_save.json.gecebackup` (silebilirsin).

**Prompt 1: Parça Sunağı**
1. Sığınak'ta F1 > BÖLÜM > "Parça: Çürük Orman" → VAR. Parça sunağın sağ yuvasına süzülerek oturur, parlar, kamera kısaca sunağa döner.
2. Play'i kapatıp aç: yuva dolu, animasyon tekrar oynamaz.
3. F1 > "Demo sonu ekranını şimdi göster": Kamera sunağa yaklaşır, üç satır sırayla belirir, sonra "Sığınak'a Dön" ve "Ana Menü" çıkar. Klavyeyle ve kolla dene.
4. Tanrının Zarı'nda E → Yüz Gücü ekranı hâlâ açılıyor.
5. Gerçek akış: 2-9 bitince Sığınak'a dönüşte demo sonu bir kez çıkar.

**Prompt 2: Zindan yapısı**
1. 1-9'u başlat: 2–3 oda ve ardından boss arenası (Console'da "N oda" satırı).
2. Birkaç normal bölüm oyna: Arada gri işaretli kapı (boş oda), tuzak odası (dikenli koridor, sonda sandık) ya da ödül odası gelir.
3. Broken Dice > Boş Oda Oluştur → `Prefabs/Rooms/Handmade/Oda_Elle_02`. Realm_Mahzen > Handmade Rooms listesine ekle → bölümün ilk odaları elle oda ve aynalı hâli olur.
4. Oda prefabını seç > Broken Dice > Oda Doğrula → Console'da ✓ ya da sorun listesi.

**Prompt 3: NPC kilitleri**
1. F1 > BÖLÜM > "NPC kilitlerini sıfırla" → Sığınak'ta Eğitmen ve Tüccar görünmez.
2. 1-3'ü oyna: Ara odalardan biri güvenli oda (kapısında gri işaret). İçeride Eğitmen var, kapı kilitli. E / X ile konuş, E / Enter / A ile ilerlet. Diyalog bitince "EĞİTMEN SIĞINAĞA KATILDI" yazısı çıkar ve kapı açılır.
3. Sığınak'a dön: Eğitmen orada. 1-3'ü tekrar oyna: Güvenli oda gelmez.
4. 1-5'te aynısı Tüccar için.

## Bilinen eksikler ve notlar

- Sahne yüklenirken Console'da **"SendMessage cannot be called during Awake (DamageNumbers: OnCanvasHierarchyChanged)"** uyarısı çıkıyor. DamageNumbers'a dokunmadım; bu uyarı muhtemelen daha önceden vardı, ama doğrulamadım.
- Demo sonu ekranının alt satırında "Esc geri" yazıyor, ama Esc bir şey yapmıyor (MenuPanel'in ortak alt yazısı).
- Sunak yuvaları, NPC'ler ve odalar gri kutu. Model ve ses üretilmedi.
- Sığınak sahnesi yeniden kurulmadı. Sunak, sahneye "Broken Dice > Geliştirici > Sığınak: Parça Sunağını Ekle" ile eklendi; elle yaptığın değişiklikler korundu.

## Sırada

Prompt 4 (Ağır saldırı ve ulti). Sonraki prompt'lar ona dayanıyor. Yeni bir oturumda başlatmak daha ucuz olur.

## Prompt 4–5 notları

- **Kısa basış artık tuşu bırakınca atıyor.** Ağır saldırının 1 zarla da çalışması için böyle yapmam gerekti; atış en fazla 0,25 sn gecikir. İstemezsen PlayerDiceAttack > Heavy Attack Enabled kapatılınca eski davranışa döner.
- Ağır saldırı: basılı tut → 1/2/3 zar (eldeki kadar), yerde gösterge, 3 zarda turuncu alev izi. Dash şarjı iptal eder.
- Öfke: bar zar göstergesinin altında. F / kolda Y ya da R3 ile açılır. F1 > OYUNCU > "Öfke barını doldur". `PlayerRage.Ofke01` / `OfkeChanged` ileride materyal için kanca.
- Peygamber: F1 > DÜŞMAN > Tür "Sahte Peygamber" ile doğur; "2. faza geç" / "geri çekil" düğmeleri. Arenada test ettim: faz geçişi, can barının dolması, %40'ta geri çekilme çalışıyor.
- **Gerçek 1-9 bitişi test edildi:** Zar sayısı 1'den 2'ye çıktı, hikâye zarı verildi, Zar Ustası Sığınak'ta açıldı, parça verilmedi, 1-10 açıldı. Kayıt sonra geri yüklendi.
- Zar Ustası artık 1-9 bitene kadar Sığınak'ta görünmez (1-9'u geçmiş kayıtlarda açık).
- Kurulum menüsü: Broken Dice > Geliştirici > Sahte Peygamber'i Kur (çalıştırıldı).

## Prompt 6 notları (kaçış sekansı)

- Akış: 1-9'da Peygamber %40'ta geri çekilir → Zar Ustası (gri kapsül) yanında belirir, "BURADAN!" der, zarı duvara atar, patlama → kaçış koridoru.
- Koridor gri kutu, 3 şerit, ~35 sn. Kontroller: sol/sağ (A/D, sol çubuk) şerit değiştirir, Space / kolda A zıplar. Alçak engelin üstünden zıpla, şerit duvarından şerit değiştirerek kaç (her duvarda bir şerit hep açık).
- Peygamber önde uçar; düşen zar (yerde daire uyarısı) ve şerit süpürme (kırmızı çizgi uyarısı) atar. Darbe 1 can alır; çatlayan zar kaçışta hemen geri gelir (koşu ölümle bitmesin diye).
- Sonda Zar Ustası "AL ŞUNU! KOŞ!" diye 3. zarı sana fırlatır, Peygamber onu altın halkalarla yakalar ("ZAR USTASI YAKALANDI"), sonra bölüm biter.
- Test: F1 > BÖLÜM > "1-9 kaçış sekansını şimdi oynat". Bitince başladığın yere dönersin, ilerleme yazılmaz. Gerçek akışı TestArena'da ve gerçek 1-9 koşusunda (geri çekilmeden bitişe kadar) denedim; Console temiz.
- Kapatmak istersen: sahnedeki DungeonRun > Escape After Prophet.
- **Elle denenmedi:** Şerit değiştirme ve zıplama tuşlarını gerçekten basarak deneyemedim (yalnızca otomatik koşu). Engellere çarpınca can düşüyor mu, lütfen bir kez oyna.

## Prompt 7 notları (boss sinematikleri)

- **Önemli: Cinemachine 3.1.8 kuruldu, ama `Packages/manifest.json` commit'lenmedi.** Bu dosyada (ve packages-lock.json'da) "skip-worktree" işareti var; senin koyduğunu düşündüğüm için dokunmadım. Senin makinende çalışır. Başka bir makinede derlenmesi için manifest'e `"com.unity.cinemachine": "3.1.8"` girmeli.
- Sinematik oynarken oyun durur (Lütuf ekranıyla aynı duraklatma): yapay zekâ, mermiler ve hasar donar, girdi kilitli, oyuncu dokunulmaz. Üstte ve altta siyah şeritler, sağ altta "Esc / B: atla". Atlayınca kalıcı sonuçlar (giriş kartı, zincir, duvar patlaması) yine uygulanır.
- Sinematikler: Çürük Cadı girişi, Zar Ustası (1-8) girişi, Sahte Peygamber girişi (Zar Ustası'nı duvara fırlatıp altın zincirlerle yapıştırır), Peygamber 1→2 (can barı sinematik sırasında dolar), Cadı aşama geçişleri, 1-9 kaçış öncesi (Zar Ustası zincirden kurtulur, yanına iner, zarı duvara atar).
- İlk izlemeden sonra kısaltılır (varsayılan). Ayar: `Resources/Cinematics/CinematicLibrary` → her sinematik için Tam / Kısa / Atla, kısa başlangıç saniyesi, atlanabilir mi.
- Timeline'lar: `Assets/_BrokenDice/Cinematics/*.playable`. Broken Dice > Geliştirici > Sinematikleri Kur hepsini yeniden üretir; elle düzenlersen önce kopyala.
- Model gelince: Timeline'a rol adıyla ("Boss", "Ek1") bir Animation Track ekle; oyuncunun Animator'ına kendiliğinden bağlanır.
- Test: F1 > BÖLÜM > "Sinematik izlenme kaydını sıfırla", sonra F1 > DÜŞMAN'dan Cadı / Zar Ustası / Peygamber doğur. Peygamber'de "2. faza geç" ve "geri çekil" düğmeleri faz ve kaçış sinematiklerini açar.
- Test ettiklerim: Cadı girişi (geniş ve yakın çekim ekran görüntüsüyle), Peygamber girişi, zincirleme, 2. faz, geri çekilme → duvar patlaması → kaçış → bölüm sonu (zar 1→2) gerçek 1-9 koşusunda; atlama ve kısa oynatma. Console temiz.
- Bilinen: Sinematik sırasında sol üstteki zar ve öfke göstergesi görünür kalıyor (gizlemedim).

## Prompt 8 notları (ses sistemi)

- **Ses dosyası üretilmedi.** Sistem, boş ses olayları ve bağlantılar hazır; klipleri sen (ya da Mehmet Ali) sürükleyeceksin.
- Broken Dice > Ses Olaylarını Oluştur → `Audio/Olaylar/Ses_*.asset` (25 olay) ve `Audio/Muzik/` (menü, Sığınak, Mahzen müziği ve ambiyansı, boss müziği) + `Resources/Audio/SoundLibrary`. Var olan asset'lere dokunmaz.
- Her olayda: birden çok klip (rastgele, art arda aynısı gelmez), ses ve perde aralığı, aynı anda en fazla kaç kez, bekleme, 2D / 3D, kanal (Efekt / Müzik / Ambiyans / Arayüz).
- Bağlanan yerler: zar atma, uçuş, düşmana çarpma, dönme, sonuç, kritik, ÇİFT / SERİ / ÜÇLÜ, yakalama, geri çağırma, çatlama, çatlak zar toplama ve kaybolma, dash, hasar, ölüm, düşman uyarısı (her daire / çizgi uyarısı), düşman ölümü, sandık, Kırıntı, kapı açılması, menü gezinme ve seçim (bütün menüler), boss giriş kartı. Oyun mantığına dokunulmadı, sadece çağrı eklendi.
- Müzik: sahneye göre (menü / Sığınak / zindan) yumuşak geçiş; boss kartı çıkınca boss müziği, boss ölünce bölge müziği. Diyara özel müzik: RealmDefinition > Ses > Music / Ambience (boşsa kütüphanedeki varsayılan).
- Ayarlar: Genel / Müzik / Efektler / Ambiyans (sol-sağ ile %10 adım), PlayerPrefs'e kaydedilir.
- **AudioMixer elle kurulmalı:** Unity'de mixer ve grup oluşturmanın genel bir API'si yok; kafadan dosya yazmak da güvenli değil. Ses düzeyleri şu an koddan uygulanıyor ve mixer olmadan da çalışıyor. Mixer istersen: Window > Audio > Audio Mixer > + ile "BrokenDice" mixer'ı oluştur, Master altına Muzik, Efekt, Ambiyans, Arayuz gruplarını ekle, sonra `Resources/Audio/SoundLibrary`'deki dört grup alanına sürükle.
- F1 > BÖLÜM > "SES OLAYLARI" listesi: her olayın kaç kez çaldığı ve KLİPSİZ / ASSET YOK durumu (son 1 sn'de çalan ◀ ile işaretli).
- Test: Bir olaya (ör. Ses_ZarAtma) herhangi bir klip sürükle → zar atınca çalar, perde ve seviye hafifçe değişir.

## Sabah durumu (06:47)
- Unity 23:46'dan ~06:44'e kadar derlemede takılı kaldı (MCP ping yanıtsız). 06:44'te hatasız derledi.
- Prompt 8 tamamlandı: "Ses Olaylarını Oluştur" çalıştırıldı (25 olay + 6 müzik/ambiyans asset, SoundLibrary), EditMode 116/116 geçti, Console temiz. Commit: 8d611c9.
- Oyun içi ses testi yapılmadı (klip yok, olaylar sessizce geçer); geliştirici panelindeki SES OLAYLARI listesinden sayaçları kontrol et.
- Prompt 9 (toon shader + model import) ve Prompt 10 (yeni NPC'ler) Unity takıldığı için başlanmadı.

## Kullanıcının bulduğu hatalar (Prompt 9 öncesi düzeltilecek)
- Kaçış koşusunda engeller oyuncuya çarpmıyor (ölümsüz moddaydı; normal modda da kontrol edilecek).
- Yeni açılan NPC güvenli odada görünmeli; oyuncuya güvenli odayı açmamalı.
