# Broken Dice — Proje Devir Dosyası

> Bu dosya, Broken Dice üzerinde şimdiye kadar yapılan her şeyi yeni bir Claude projesine taşımak için hazırlandı.
> Güncelleme: 5 Kasım 2026 · Hazırlayan: Emin (Claude ile)

---

## 0. Bu dosya nasıl kullanılır

1. Claude'da yeni bir proje aç, bu dosyayı **Project knowledge** bölümüne yükle.
2. Varsa şu belgeleri de yükle: `broken-dice-oyun-tanimi.md` (ana tasarım belgesi), `broken-dice-hikaye-atmosfer.md`, Lore İncili v2.
3. Projenin **Custom instructions** kısmına şunu yapıştır:

```
Sen Broken Dice adlı oyunun geliştirme ortağısın. Proje bilgisindeki "Broken Dice — Proje Devir Dosyası" her şeyin özetidir; önce onu oku. Tasarım belgesi ile devir dosyası çelişirse devir dosyasındaki "Güncel kararlar" bölümü geçerlidir. Türkçe konuş. Unity kodunda bütün yorumlar Türkçe olsun. Ben söylemeden hiçbir klasöre ya da dosyaya dokunma, hiçbir şeyi kaydetme. Bir adımı bitirince dur ve göster, test etmeden sonrakine geçme.
```

---

## 1. Proje ve ekip

| Konu | Bilgi |
|---|---|
| Oyun | Broken Dice — izometrik, 3D, karanlık fantastik aksiyon-roguelite |
| Ders | Dijital Oyun Geliştirme Projesi II (DOT301), Güz 2026, Kahramanmaraş Sütçü İmam Üniversitesi |
| Ekip | "Acımasız Minnoş Kediler": Emin, Mehmet Ali Gedik, Ayşe Berra Yıldız |
| Emin'in rolü | Geliştirici ve UI tasarımcısı: bütün kod ve greybox. 3D model yapmıyor. |
| Değerlendirme | Vize (8. hafta) %40, final (15. hafta) %60. Her biri: sunum %20, rapor %40, ilerleme %40 |
| Motor | Unity 6.3 LTS, URP |
| Proje klasörü | `C:\Users\arctu\Desktop\BrokenDice\BrokenDice` |
| Depo | GitHub `Tecmo035/broken-dice` (private, GitHub Desktop ile). Bir takım arkadaşı collaborator olarak eklendi. |
| Ayrı prototip | `broken-dice-prototype` reposu (Assets/Prototip). Sadece 3. hafta sunumu içindi, artık kullanılmıyor. Ana oyunla karıştırılmamalı. |

### Çalışma kuralları (çok önemli)

- **Emin söylemeden hiçbir klasöre ya da dosyaya dokunulmaz, hiçbir şey kaydedilmez.**
- "Başvuru Videosu" klasörüne sormadan yazılmaz.
- Silme işlemi sadece gerektiğinde yapılır.
- İlerleme ya da yapılacaklar dosyası oluşturulmaz; ilerlemeyi Emin kendisi takip ediyor.
- Commit mesajlarında aşama numarası ("Aşama 5" gibi) kullanılmaz; mesaj sadece ne yapıldığını anlatır.
- Unity kod yorumları Türkçe.
- Tercih edilen çalışma şekli: önce mantığı anlat, sonra kodu ver; adım adım ilerle, her adımda test et.

---

## 2. Oyunun özü (kısa)

- Oyuncunun tek silahı **zar**. Zar fırlatılır, düşmanın üstünde döner, sonucu gelir, bumerang gibi geri döner.
- **Zar = can.** Vurulunca bir zar çatlayıp yere düşer; 3 saniyede toplanmazsa kaybolur. Son zar çatlarsa ölüm.
- Ölünce oyuncu **Son Sığınak**'a (lobi) döner. **Kader Kırıntısı** (para ve deneyim, tek kaynak) asla kaybolmaz.
- Zindan içi güçler **Lütuf** (8 yuva, her biri tek stat şartlı). Kalıcı güçler: statlar (Güç, Çeviklik, Zekâ, Dayanıklılık), Tüccar'dan eşyalar (6 yuva), Zar Ustası'ndan zar ve yüz yükseltme, bosslardan **Yüz Gücü**.
- Hasar = (10 + Güç bonusu) × Zar Çarpanı × Eşya × Lütuf × Kader Payı × Kritik. Zar Çarpanı = 1 + (sonuç − 1) × 0,2. En yüksek yüz gelirse kritik (×2).
- Zar kombinasyonları: aynı düşmanda ÇİFT, SERİ, ÜÇLÜ patlamaları.
- Dünya yapısı: her dünya tek temalı ve 9 bölümlü (1-1 … 1-9). Boss sadece X-9'da. Evren sonsuz; hedef rekor kırmak.
- Bölüm başına oda sayısı dünyaya göre artar: 1. dünya 5–9, 2. dünya 7–11, 3. dünya 9–13, 6. dünyadan sonra 15–19.
- Demo hedefi: ilk 2 dünya (Mahzen ve Çürük Orman). Esnek hedef: Yıkık Katedral.

Ayrıntılar `broken-dice-oyun-tanimi.md` belgesinde. O belgedeki bazı lore bilgileri eskidi, güncelleri aşağıda (5. bölüm).

---

## 3. Kodda şu an olanlar (Unity, `Assets/_BrokenDice`)

### Altyapı
- Input System: klavye/fare ve tam oyun kolu desteği.
- NavMeshSurface oyun anında bake ediliyor; engel tepeleri yürünemez.
- UI çalışma anında kodla kuruluyor (UGUI, TextMeshPro, UITheme / ThemedImage / ThemedText). Görseller gelince sonradan takılacak.
- Veriler ScriptableObject. İçerik editör menüleriyle (builder script'ler) üretiliyor.
- Kayıt JSON (persistentDataPath), ayarlar PlayerPrefs'te. Her koşu sonunda `economy_log.csv` dosyasına bir satır yazılıyor.

### Klasörler ve sistemler
| Klasör | İçerik |
|---|---|
| Core | Loadout, SaveSystem, PlayerStats, GameProgress, GameSettings, GamePause, RunStats, RuntimeNavMeshBaker |
| Dice | ThrownDie (çarpma hasarı, alçak siper kuralı, güdüm, Lütuf davranışları, kombolar), DiceHand, CrackedDiePickup |
| Player | PlayerAim (sadece sağ çubuk, yapışkan hedef), PlayerMotor (2 dash hakkı), PlayerDiceAttack, PlayerInputReader, GamepadAimIndicator |
| Enemies | EnemyController (sendeleme, geri itme, kuşatma, önünü kesme, baskı), EnemyCoordinator (yakın ve uzak ayrı saldırı sırası), EnemyDefinition, ShieldBearer, EnemyStatusEffects, SpawnWarning, saldırı türleri, bosslar (WardenBoss, WitchBoss) |
| Combat | RingPulse, CombatUtility, SlowMotion, HitStop, RotZone, PlayerHazardZone |
| Rooms | Room (editör ızgarası), SpikeTrap, ExplosiveBarrel, DungeonRun, RewardChest |
| Sanctuary | SanctuaryCatalog (fiyatlar), SanctuaryNpc, DungeonPortal, Billboard |
| UI | Sığınak ekranları (Tüccar, Eğitmen, Zar Ustası, Zindan Seçimi, Yüz Gücü), ana menü, duraklatma, ayarlar, HUD (dash hakları, boss can barı, Lütuf kartları) |
| Editor | DevArenaBuilder, UIBuilder, EnemyBuilder, BoonBuilder, RoomBuilder, SanctuaryBuilder, MenuBuilder |

### Kontroller
| İşlem | Klavye/fare | Oyun kolu |
|---|---|---|
| Zar at (bas-çek, seri yok) | Sol tık | RT / RB |
| Geri çağır (hasar vermez) | Sağ tık / Q | LT |
| Dash | Space | A / LB |
| Etkileşim | E | X |

### İçerik
- Mahzen düşmanları: İskelet Gardiyan, Zincirli Mahkûm, Kalkanlı Gardiyan, Kemik Fare, Patlayan Ceset.
- Orman düşmanları: Mantar Kulu, Diken Kuşu, Bölünen Balçık, Kök Sarmaşık.
- Bosslar: Zindan Bekçisi (kodda var ama lore'dan çıkarıldı), Çürük Cadı.
- Davranış değiştiren Lütuflar: Seken Zar, Patlayan Talih, Zehirli Kemik, Dönen Bıçak, Kemik Mayın.
- Tuzaklar: diken plakası (3x3, oyuncu basınca tetiklenir) ve patlayan fıçı (4,2 m).

### Önemli not
Bu dönemdeki son kod değişiklikleri Unity'de tam derlenip test edilmedi. Yeni oturumda önce konsol hatalarına bakılmalı.

---

## 4. Harita ve ızgara kuralları

- **1 kare = 1 Unity birimi = karakterin kapladığı alan.** Odalarda sadece editörde görünen bir ızgara var (Room bileşeni → Show Grid). Her 5 karede bir kalın çizgi çiziliyor.
- Oda genişliği ve derinliği çift sayı. Kapılar 4 kare genişliğinde ve duvarın ortasında. Duvar yüksekliği 3.
- Rastgele odalar şu an yaklaşık 28–40 × 24–34 kare (RoomScale 1,3).
- 1,25 birimden alçak engel "alçak siper" sayılır: zar üstünden geçer. Daha yüksekse duvar sayılır.
- Koridorlar en az 2 kare, tercihen 3 kare. Düşman doğma noktaları girişe en az 8 kare uzaklıkta.
- Odalar elle tasarlanıp bir havuza konacak, oyun havuzdan rastgele çekecek. Odaları Emin ve bir takım arkadaşı tasarlayacak.
- Önerilen yol: modüler parçalar ve Unity Grid Snapping (1 birim) ile başlamak. Gerekirse sonra özel bir "Oda Boyama" editör aracı yazılır.

---

## 5. Hikâye ve lore — GÜNCEL KARARLAR

Tasarım belgesindeki lore'un bazı kısımları eskidi. Bu bölüm geçerlidir.

### Temel
- Evreni **Kader Tanrısı**'nın **sonsuz yüzlü zarı** yönetiyordu. **Zar kendini kırdı.** Yüzler evrene saçıldı; parçaları bulanlar tanrısal güç kazanıp dünyalarını kendi kâbuslarına çevirdi.
- Ana karakter **Zarcı**: isimsiz, konuşmayan, **kadın, yüzü görünen** bir ölümlü. Ruhu zarlara mühürlü.
- Ölüm: tanrının son nefesi Zarcı'yı Sığınak'a geri çeker, her dönüş tanrıyı biraz daha zayıflatır.
- Ton: karanlık ve biraz mizah (Hades). Anlatım az ve çevresel. **Bütün boss savaşları sinematikli.**
- Kaç dünya olacağı belirsiz.

### Bosslar
| Dünya | Boss | Not |
|---|---|---|
| 1 (Mahzen) | Sahte Peygamber | Ana düşman gibi değil, güçlü bir boss olarak tanıtılır. 1. dünyada ölmez, kaçarsın; zar parçası vermez. |
| 2 (Çürük Orman) | Çürük Cadı | Trajik: kızını ölümden kurtarmaya çalışan şifacı ebe. Kesinleşti. |
| 3 (Yıkık Katedral) | Sahte Peygamber | Asıl yüzleşme. |
| Final | Büyük Zar'ın kendisi | Bütün parçalar birleşince dizginsiz bir enerji ortaya çıkar, son boss olarak yüzleşilir. |

- **Zindan Bekçisi oyundan çıkarıldı** (kodda hâlâ duruyor).
- **Final seçimi:** Bütün yüzler toplanınca sonsuz yüzlü zar elde edilir. Oyuncu ya zarı tanrıya geri verir ya da gücü kendisi alır.
- Yönlendirici: Sığınak'taki Tanrının Zarı (sunak) fısıldar.

### 1. dünya akışı (tasarım kararı, kodda henüz yok)
1. **1-1:** Tek D4 ile başlanır, bölüm sonunda 2. zar bulunur.
2. **1-3:** Kilitli güvenli odada **Eğitmen** bulunur. Onunla konuşmadan kapı açılmaz, konuşunca Sığınak'a gelir.
3. **1-5:** Aynı kuralla **Tüccar** bulunur.
4. **1-8:** Mini boss **Zar Ustası**. Peygamber için çalışıyor, canı yarıya inince kaçar.
5. **1-9:** Peygamber Zar Ustası'nı duvara yapıştırır. Boss savaşı, 2. faz animasyonu (can barı dolar). Zar Ustası duvarı patlatır. Subway Surfers tarzı kaçış sekansı: boss yukarıda bir şeyler fırlatır, Zarcı ortada koşup engellerden atlar. Zar Ustası yakalanırken 3. zarı Zarcı'ya fırlatır. Zar Ustası sonra Peygamber'i atlatıp kaçar ve Sığınak'a gelir.
- NPC'ler sadece 1. dünyada açılır. 2. ve 3. dünyada yeni NPC ya da mini boss olup olmayacağı açık.
- Zar Ustası 3'ten fazla zar satmaz; ek zarlar oyun içinde uygun yerlerde verilir. Bu, tasarım belgesindeki "4., 5., 6. zar satın alma" kuralının yerine geçer.

### NPC'ler (isimler geçici, Emin yeniden yazacak)
| NPC | Görevi | Nerede | Not |
|---|---|---|---|
| Orvel, Zar Ustası | Zar ve yüz yükseltme | 1-8 / 1-9 | Uzun boylu, sıska, huysuz yaşlı oymacı |
| Sir Aldric, Hayalet Şövalye | Eğitmen (stat) | 1-3 | Neşeli hayalet |
| Pell, Gezgin Tüccar | Kalıcı eşyalar | 1-5 | **Cüce**, şüpheli ama sevimli |
| Ilka, Fısıltı Ruhu | Hikâye anlatıcısı ve kostümler | Sığınak | Rahibe ruhu |
| Kor, Tilki | Sevilebilir hayvan | Sığınak | Kuyruk ucu kor gibi yanıyor |
| Maskeli Yabancı | İpucu verir | Sadece zindanlarda | Sığınak'a gelmez |

NPC hikâyeleri Hades gibi sıcak.

### Mekanik fikirleri (kodda henüz yok)
- **Ağır saldırı:** Sol tık basılı tutulunca menzil ve küçük bir alan büyüyerek önce 1, sonra 2, sonra 3 zar aynı anda atılır. 3 zarda zarların arkasında alev efekti.
- **Ulti:** Hades'teki öfke barı gibi, Kutsal Zar Parçası temalı. Ulti anında Zarcı'nın yüzünde ve ellerinde altın çatlaklar parlar, gözleri altın rengi olur.

---

## 6. Görsel yön

### Genel
- Gerçek zamanlı 3D karakterler (önceden render edilmiş sprite değil).
- Ortam koyu ve soğuk. Ekrandaki en sıcak ışık hep oyuncuya ait (zarlar, Kırıntılar, kader işaretleri).
- Unity'de planlanan görünüm: toon shader, dış hat, kontur ışığı, karakter altında gölge diski.
- Poligon bütçesi: Zarcı 8–15 bin, NPC ve tilki 5–10 bin, düşmanlar 2–6 bin üçgen. Tek doku, tek malzeme hedefi.

### Zarcı — onaylanan tasarım
Siyah-kızıl kıyafet, geniş kenarlı şapka, alt yüzü kapatan maske. Normal hâlde sade ve insan gibi; altın çatlaklar sadece öfke (ulti) anında.

Görsel üretim promptu (normal hâl, Gemini için):

```
Create a full-body character concept art illustration for a dark fantasy isometric action roguelite game.

ART STYLE:
Stylized, hand-painted illustration with bold ink outlines, clear simple shapes, and a strong readable silhouette that works from far away. Soft cool rim lighting. Plain dark gray background. Front three-quarter view, standing in a calm but alert stance. Clean character design sheet, not a scene. Not a toy, not LEGO: a real painted game character.

WHO SHE IS:
A silent masked wanderer, a young woman. In this image she is in her normal, calm state: she looks like an ordinary human, with no visible magic. Mysterious, cool, and dangerous, like a lone gunslinger or a fantasy bounty hunter. Slim, agile build.

HAT:
A wide-brimmed, weathered black leather wanderer's hat with a slightly bent, uneven brim, tilted forward and a little to one side. The brim casts a deep shadow over her eyes and upper face. A crimson cloth band wraps around the crown of the hat, with a single small plain bone-white die with black pips tied to it as a charm. The hat is not conical and not Asian in style.

HEAD AND MASK:
Short, messy black hair sticking out from under the hat at the back and sides. The lower half of her face, from the nose down, is covered by a fitted black cloth mask, with the loose ends trailing behind her neck. The small visible part of her face has plain pale skin with one small faint old scar. Her eyes are normal human eyes, dark gray with visible pupils, calm and focused, not glowing.

OUTFIT:
- A layered, wrap-style black tunic that crosses over the chest diagonally, reaching mid-thigh, with a slit on both sides for movement. The fabric edges are torn and frayed.
- A crimson inner layer visible at the collar and through the slits.
- Two angular, sharp black leather shoulder guards that curve upward at the tips, with thin crimson edges.
- A wide crimson cloth sash crossing diagonally from her left shoulder to her right hip, with a small dark brass die-shaped buckle.
- A brown leather belt at the waist with a crimson cloth wrap over it.
- Painted dark-gray patterns on the tunic, inspired by dice pips and broken crack lines.
- Fitted black pants wrapped with gray bandages from the knees down, and soft black boots.
- Plain black gloves that leave her fingers free. No glowing marks on her skin.
- A chain of small plain bone-white dice with black pips hanging from her belt and wrapped around one thigh.

HANDS:
Her right hand is relaxed and slightly open at her side. Nothing is floating; there is no magic in the image.

COLOR PALETTE:
Black with crimson red accents, dark gray patterns, brown leather, and bone-white dice. No gold, no glow, no light effects.

MOOD:
Silent, mysterious, cool, grounded, human. A calm before the storm.
```

Öfke hâli için aynı prompt kullanılır, ek olarak: yüzde (yanak kemiğinden boyna) ve ellerde parlayan altın çatlaklar, altın rengi parlayan gözler, avucun üstünde süzülen ve altın noktalı parlayan bir kemik zar.

### Kor (tilki)
Sevimli çizgi film tarzı: dik duruş, büyük kehribar gözler ve kaşlar, krem göğüs ve yanak püskülleri, koyu kahve çoraplar, parmaklı patiler. Kuyruğun ucu kömür renginden kor parlamasına geçer ve küçük bir alev yanar.

---

## 7. Blender varlıkları

- Dosya: `C:\Users\arctu\Desktop\Tilki.blend` (Blender 5.2 LTS). Emin kaydetti; Zarcı sonradan eklendi, son hâlinin kaydedilip kaydedilmediği kontrol edilmeli.
- Henüz FBX olarak dışa aktarılmadı.

| Varlık | İçerik | Durum |
|---|---|---|
| Kor (koleksiyon "Kor") | Tek parça gövde, gözler, kaşlar, burun, kulaklar, kuyruk alevi shader'ı ve titreşen ışık. 25 kemikli iskelet. Animasyonlar: `Kor_Yuru`, `Kor_Bosta`, `Kor_Sevilme` | ~39 bin üçgen, hafifletilmeli. Koleksiyon şu an gizli. |
| Zarcı (koleksiyon "Zarci") | Tunik, etek, şapka, maske, omuzluklar, kuşak, zar zinciri. Unity Humanoid uyumlu iskelet. Animasyonlar: `Zarci_Bosta`, `Zarci_Kos`, `Zarci_Firlat`. Öfke modu: Scene → Custom Properties → `Ofke` 0/1 | ~56 bin üçgen, hafifletilmeli. Yüz, eller ve etek basit; nihai model için bir sanatçının elden geçirmesi önerilir. |

Blender'daki alev ve öfke çatlakları Unity'ye taşınmaz. Unity'de particle efekti ve shader ile yeniden kurulacaklar.

---

## 8. Belgeler

| Belge | Durum |
|---|---|
| `broken-dice-oyun-tanimi.md` | Ana tasarım belgesi. Oyun sistemleri güncel; lore kısmı eski (bkz. 5. bölüm). |
| `broken-dice-oyun-kurallari.md` | Eski (v3). Tasarım belgesi onun yerini aldı. |
| `broken-dice-hikaye-atmosfer.md` | Eski hikâye v1. |
| Lore İncili v2 (Claude Docs) | Emin'in kararlarıyla yazıldı. 5. bölümdeki düzeltmeler henüz işlenmedi. |

---

## 9. Sıradaki işler (öneri)

1. Unity'de konsol hatalarını kontrol etmek ve son değişiklikleri test etmek.
2. Lore İncili v2'yi 5. bölümdeki kararlarla güncellemek.
3. Tasarım belgesindeki eski lore'u (Zindan Bekçisi, 3 zarla başlama, zar satın alma) yeni kararlarla uyumlu hâle getirmek.
4. 1. dünya akışını koda dökmek: D4 ile başlama, hikâye ile verilen zarlar, kilitli güvenli odalar, NPC kilidi.
5. Ağır saldırı ve ulti (öfke) sistemleri.
6. Unity'de toon shader, dış hat ve kontur ışığı kurulumu.
7. Kor ve Zarcı modellerini hafifletip FBX olarak Unity'ye almak.
8. Elle tasarlanmış oda havuzu (modüler parça seti ve boş oda şablonu).
9. Peygamber bossu, boss sinematikleri, 1-9 kaçış sekansı.
10. Sesler (zar tıkırtısı ve çatlama sesi oyunun imzası olacak).
