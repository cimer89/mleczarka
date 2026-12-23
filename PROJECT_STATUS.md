# STAN NA 2026-12-23 — kolizje i woda, v0.7 (Claude)

- **Testy:** `KolizjeTest` 13/13 (barierki, drzewa, skarpa, pływanie, rower i auto w rzece; ruch sterowany z testu, nie klawiaturą), kariera 82/82, hala 64/64, świat, krowy, rynek, transport, film z animacji. Gotowy .exe: 78 kl./s przy 1920×1080, zapis wczytany, 2 zamknięcia bez błędu.
- **Narzędzia:** menu Kariera → 17 (`KolizjeFix`, można powtarzać), Testy → Przegląd kolizji obiektów (`KolizjeAudyt`), Testy → Kolizje i woda (`KolizjeTest`, film w `Screenshots/kolizje_film`).
- **Barierki:** `Most_Balustrada` nie miała kolizji; teraz jeden ciągły BoxCollider na stronę mostu (6 szt.). Tablice 24, skrzynie 6.
- **Drzewa:** promień z promieni puszczonych w siatkę kory, kapsuła zaczyna się pod ziemią, środek na osi (teren Unity nie obraca kolizji drzew).
- **Rower:** `FarmerWater.cs` (część FarmerController): `BikeGround` (pochylenie wg terenu), `BikeObstacles` (kapsuła przy przednim i tylnym kole).
- **Woda:** `River` (przekroje rzeki, lustro, prąd, cząstki); pływanie od 1,3 m głębokości, stan „Pływa” w Rolnik.controller; `WheeledVehicle.Water` (wyporność, opór, zalany silnik, powrót na suchy grunt po ok. 4 s).

# STAN NA 2026-12-22, 23:45 — nowe animacje postaci, v0.6 (Claude)

- **Przyczyna złego chodu:** klip Walk_Loop ma naturalnie 0,93 m/s, a grał przy 2 m/s; Jog_Fwd_Loop 6,3 m/s przy 4,8 i z opadaniem bioder o 25 cm; z klawiatury postać nigdy nie szła, tylko od razu biegła; po puszczeniu klawisza stawała w miejscu, a nogi jeszcze biegły.
- **Teraz:** `MixamoSetup` (menu Kariera → 16) importuje klipy `MX_…` i buduje stan „Ruch” w Rolnik / Mieszkaniec / Pracownik.controller. Prędkości: chód 1,9, trucht 4,4, bieg 6,8 m/s. `FarmerController.Walk`: rusza krokiem, po 0,7 s trucht, Shift — bieg, Ctrl — chód; idzie tam, gdzie patrzy; wyhamowuje.
- **Noszenie:** `CarryRig` + `Limb` (dwukostne IK po animacji). Przedmiot przypięty do tułowia, dłonie sięgają do niego. Z ładunkiem 1,9 m/s (z Shiftem 3–4).
- **Rower:** `BikeRiderIK` ustawia całą sylwetkę po animacji. Model `Rower.fbx` ma osobną część `Rower_Kierownica` i punkty `Rower_Chwyt_L/P`; kierownica 8 cm wyżej i 5 cm bliżej, siodełko 5 cm niżej (źródło: `Blender/Rower_Kierownica.blend`).
- **Pomiar** (menu Kariera → 15, klatki w `Screenshots/film`): ślizganie stóp w chodzie 0,19 m/s, w truchcie 0,46, w biegu 0,90; dłonie na chwytach z błędem do 0,2 cm, stopy na pedałach 0 cm. Uwaga: wcześniejsze pomiary były zawyżone, bo w trybie wsadowym kości odświeżały się tylko przy renderowaniu.
- **Testy:** kariera 82/82, hala 64/64; w grze (w tle): świat, krowy, rynek, transport, czynności, film z animacji. Gotowy .exe: 77 kl./s przy 1920×1080, zapis gracza wczytany, 3 zamknięcia bez błędu. Nie sprawdzone klawiaturą w oknie: jazda rowerem i dojenie (sprawdzone ruchem sterowanym z testu).
- **Direct3D 11** jako domyślny w wersji .exe (`BuildGame`): z Direct3D 12 było 87 kl./s, ale proces padał w D3D12Core.dll przy zamykaniu (przyczyny nie ustalono).
- **Mixamo:** pliki lokalnie w `Art/ThirdParty/Mixamo`, nie w repozytorium (licencja Adobe). Po sklonowaniu: menu Kariera → 16 podstawia klipy Quaternius.

# STAN NA 2026-12-22 — żywy świat, v0.5 (Claude)

- **Dzień i noc:** `DayCycle` — słońce od 4:54 do 20:36 ze wschodu na zachód, nocą księżyc i gwiazdy; niebo to płynne przejście trzech panoram HDRI (shader `Art/Shaders/Niebo_Dzien_Noc`), światło otoczenia i mgła zmieniają się z godziną. Po zmroku świecą okna i 80 latarni (pula 7 najbliższych świateł), lampa gracza / roweru / reflektory, świetliki.
- **Pogoda:** pogodnie, pochmurno, deszcz, poranna mgła (`LifeSim.Weather`; liczona z zapisu, pierwszy dzień zawsze pogodny). Deszcz zatrzymuje się na dachach.
- **Dom gracza** obok letniej kuchni: wnętrze z meblami, drzwi otwierają się same, F przy łóżku — sen do 6:00 (w dzień drzemka 2 godz.), zapis po śnie. Nowa kariera zaczyna się w domu.
- **Mieszkańcy:** 40 osób z imionami w 5 wsiach, 6 przysiółkach i Zabielsku (na ekranie tylko pobliscy). Spacerują, siedzą na ławkach, rozmawiają (F) i w karierze proszą o produkty (wykrzyknik; 1,5 × cena + 6 zł, +1 reputacji).
- **Zwierzęta:** pies Burek (F — pogłaszcz), kury i koguty, owce, świnie, konie (Quaternius CC0; chód owcy, świni i psa przeniesiony ze szkieletu krowy w Blenderze). Druga własna krowa do kupienia.
- **10 miejsc do odkrycia** (znak zapytania na mapie, nagroda i ciekawostka, potem szybki transport): wiatrak, bocianie gniazdo, pasieka, wieża widokowa (można wejść), ognisko, stary dąb, most, kapliczka, studnia z żurawiem, łąka z końmi. Trzy kapliczki / krzyże stojące na jezdni przesunięte na pobocze.
- **Tempo:** 20 kolejnych celów kariery z nagrodami (panel po lewej), klienci biorą 1–3 sztuki naraz, rynek czynny 5–22, popyt wraca szybciej, szybszy bieg i rower, przeskok szybkiego transportu o połowę krótszy, niższe ceny rozwoju. Symulacja gracza: przyczepka po ok. 45 min, dostawczak po ok. 2,3 godz., hala po ok. 7 godz..
- **Zapisy:** `GameState.life` i `CareerState.handQty`; stary zapis dostaje odhaczone osiągnięte cele bez wypłaty (test migracji).
- **Budowa:** menu Kariera → 12 (wielokrotnie, kopia sceny w Backups). **Testy:** kariera 82/82, hala 64/64; w grze: Kariera → 13 (świat), 14 (zdjęcia interfejsu). W tle: `TestyWsadowe.Run -testGry <test> <plik wyniku>`; testy z klawiaturą (dojenie, rower) wymagają okna edytora.
- **Płynność** w edytorze przy 2560×1440: ok. 64 kl./s na rynku w dzień, ok. 61 nocą w deszczu.
- Modele: `Blender/Swiat_v05.blend`, `Blender/Kury.blend` (własne). Dźwięki deszczu, świerszczy, ogniska, odkrycia i celu: własna synteza.

# STAN NA 2026-11-15, 10:15 — sprzedaż z ręki, placówki, rower z koszykiem (Claude)

- **Rower:** wiklinowy koszyk z mocowaniem (pręty do piasty, obejmy przy kierownicy) zamiast lewitującego kartonu — model w Blender/Kariera_Kuchnia.blend → Art/Career/Rower.fbx; rowerzysta pochylony 30°, dłonie na chwytach (IK), kierownica z ramą.
- **Sprzedaż z ręki (kariera):** na rynku 3 klientów podchodzi do straganu i mówi, czego chce (dymek „Poproszę: …”). F przy rowerze — sztuka z koszyka do ręki (model kartonu/kubka/sera w dłoni), F przy kliencie — podanie (cena straganu +10%). Zły towar — klient odmawia, towar zostaje w ręku; F przy rowerze odkłada do koszyka. Hurtowa sprzedaż F na rynku wyłączona.
- **Placówki z zamówień:** 6 istniejących kamienic wokół rynku w Zabielsku dostało szyld na wysięgniku (Szkoła, Sklep, Restauracja, Przedszkole, Kawiarnia, Hotel), odbiorcę przy wejściu i strefę dostawy (PlaceKind.Placowka). Pod placówką: F przy dostawczaku — skrzynka z zamówieniem do rąk, F przy odbiorcy — przekazanie. Mapa prowadzi do placówki z zamówieniem. Stara dostawa na rynek działa dalej.
- **Hala:** UHT i ser żółty (NeedsCold = false) można zanieść z pakowania prosto do dostawczaka; reszta przez chłodnię. Pasek „Co dalej” to podpowiada.
- **Testy:** kariera 44/44 (nowe: z ręki, placówki), produkcja 26/26. Test w grze: Kariera → 5 (bez zapisu): klienci, podanie (60 → 69,90 zł), placówka ze szyldem i odbiorcą. Budowa: Kariera → 4.

# STAN NA 2026-11-15, 09:25 — świat, drzewa, rower (Claude)

- **Drogi:** kolizja na 250 odcinkach (nogi i koła stoją na asfalcie, który leży ok. 12 cm nad terenem).
- **Maszyny w skrzydle:** stały 16 cm nad posadzką (lampka stanu w modelu zaniżała dół) — poprawiony builder, skrzydło przebudowane, lampki na korpusach.
- **Rampa:** 12 słupków pod poręczami. Pomiar: menu Testy → Pomiar: lewitowanie i zapadanie.
- **Drzewa:** +5 gatunków (TwistedTree, letnie liście), ~40 tys. podmienionych, większy rozrzut wielkości. Kolizja pni z modelu (promień 0,4–1,6 m zamiast stałych 0,35 m). Test w grze (Testy → Drzewa: czy da się przejść): 14 z 15 rodzajów zatrzymuje postać.
- **Kamera:** zoom kółkiem myszy.
- **Rower:** W pedałuje (rozpędzanie), S hamuje (po zatrzymaniu cofa), A/D kierownica (skręt zależny od prędkości), przechył w zakrętach (do 20°), kręcące się koła i korba, przednie koło i kosz skręcają; stopy na pedałach (IK), dłonie przy kierownicy, rowerzysta na siodełku (korekta z kości miednicy), tułów pochylony. Wsiadanie: postać przechodzi na rower. Naprawione: model rowerzysty był obrócony tyłem (nadpisany obrót modelu). Test: Testy → Rower: jazda, zakręt, hamowanie.

# STAN NA 2026-11-14, 22:30 — rower i skok (Claude)

- **Rower w każdym trybie:** E albo B przy rowerze przy domu (letnia kuchnia), podpowiedź „E / B — wsiądź na rower”. Wcześniej działał tylko w karierze, więc w starym zapisie i trybie swobodnym nie dało się wsiąść.
- **Skok bez ślizgania:** Grounded wygładzone (0,15 s) i docisk do zbocza — w biegu postać nie wpada w pozę skoku/lądowania na nierównym terenie; krótsze odbicie; po lądowaniu w biegu od razu bieg (JumpAnimFix zmienia przejścia w Rolnik.controller).
- **Test w grze** (menu Testy → Rower i skok, bez zapisu): E wsiada/zsiada; bieg 2,5 s po rynku — 0 klatek w pozie skoku; skok w biegu: Ruch → Skok → W powietrzu → Ruch (bez Lądowania), skok w miejscu z lądowaniem.
- **Wydanie:** v0.2 (Releases) z tą poprawką; instalacja: INSTALACJA.md.

# STAN NA 2026-11-14, 17:20 — działy, tabliczki, kariera „od kuchni” (Claude)

**Działy produkcyjne (skrzydło maszyn):** 6 działów — 1 Przyjęcie i laboratorium, 2 Mleko płynne, 3 Fermentacja, 4 Masło i sery, 5 Rozlew i pakowanie, 6 Chłodnia. Przeszklone ścianki z drzwiami od korytarza, pełne ścianki między działami (górą rury), otwór w ściance na taśmę zbiorczą, kolor posadzki działu. Chłodnia obrócona drzwiami do korytarza. Obsługa maszyny tylko z pola obsługi (nie przez szybę). Pracownicy chodzą przez drzwi działów.

**Tabliczki:** napisy to obrazki (Art/Signs, czcionka DejaVu) na płytach z ramą — tablice działów nad drzwiami, tabliczki maszyn na linkach nad stanowiskami, tabliczki stanowisk w starej hali zamiast unoszących się napisów (stare napisy wyłączone, nie usunięte), szyld „MLECZARNIA” na fasadzie, „SKRZYDŁO PRODUKCYJNE” na ścianie skrzydła.

**Kariera „od kuchni do mleczarni” (nowy tryb, menu → Nowa gra):**
- Start: 60 zł, rower z koszykiem, bańka 10 l, letnia kuchnia przy wsi (dom gracza, wybrany automatycznie wolny teren 140 m od rynku; trawa usunięta tylko spod szopy).
- Pętla: F u gospodarza — mleko do bańki (na litry) → F w domu — do lodówki → Q przy sprzęcie: twaróg, mleko w butelkach, jogurt (kuchnia), zbieranie śmietanki (lodówka), śmietana i kefir (stół), masło (maselnica), wirówka ręczna, ser (prasa) → F przy domu — do koszyka → F na rynku — sprzedaż na straganie (rynek się nasyca, potem odbija).
- Rozwój (K): maselnica, grzybek, duży garnek, przyczepka, wirówka ręczna, druga lodówka, prasa, stragan, dostawczak, cysterna, hala, skrzydło maszyn. Pojazdy, umowy, hala i skrzydło zablokowane do czasu zakupu (komunikat z ceną). Cysterna przed halą rozładowuje się do lodówek w domu, dostawczak ładuje się ze spiżarki.
- Rower: B przy rowerze; postać siedzi (klip Driving_Loop), koła i korba się kręcą, bańka na bagażniku, słoiki w koszyku.
- Modele z Blendera (Blender/Kariera_Kuchnia.blend → Art/Career): szopa, kuchnia węglowa z garnkiem, lodówka retro, stół, półka ze słoikami, maselnica, wirówka ręczna, prasa, bańka, rower.
- Testy: kariera 33/33 (pętla, blokady, migracja), symulacja 34/34, hala 64/64. Test w grze (menu Kariera → 3, bez zapisu gracza): kupno mleka, twaróg, koszyk, rower, sprzedaż 2 szt. za 27,02 zł.
- Zapisy w starych trybach bez zmian (kariera nieaktywna).

# STAN NA 2026-11-14, 16:30 — noszenie skrzynek, wersja .exe (Claude)

- Noszenie: warstwa „Noszenie” w kontrolerach rolnika i pracownika (maska: ręce, klip UAL2 Walk_Carry_Loop, menu „Produkcja → 13”). Skrzynka zmniejszona do ok. 45 × 30 cm, leży na dłoniach przed klatką piersiową. Sprawdzone zdjęciami z boku i z przodu (menu „Produkcja → 14”).
- Zbudowana wersja Windows: `Builds/Windows/Mleczarka.exe` (821 MB, 14,5 min, 0 błędów). Folder Builds nie trafia do repozytorium.
- Czeka na decyzję: podział skrzydła na działy („tak, działy”) i tryb „Kariera: od kuchni” („tak, kariera”).

# STAN NA 2026-11-14, 13:20 — widok we wnętrzu hali (Claude)

- `FactoryShellVisibility`: zamiast chowania wszystkich ścian i dachu po wejściu chowają się tylko bryły, które zasłaniają gracza przed kamerą (linia kamera → głowa, pierś, stopy). Reszta ścian, okna, dźwigary i dach zostają. Dotyczy hali Codexa i skrzydła maszyn. Sprawdzone w trybie gry.
- Podgląd skrzydła (menu 12) na czas zdjęć z góry chowa ściany i dach sam.

# STAN NA 2026-11-14, 13:05 — podświetlenia maszyn (Claude)

- `PlantGuide`: maszyny, przy których trzeba teraz coś zrobić, mają świecące pole obsługi, pulsującą strzałkę z napisem (TUTAJ / NAPRAW / UMYJ / ODBIERZ / ODŁÓŻ / START) i światło w kolorze zadania. U góry ekranu pasek „Co dalej” z czynnością, produktem i odległością.
- Kolejność: awaria → czynność przy partii (najdalej zaawansowana pierwsza) → mycie brudnej maszyny, na którą czeka partia → odbiór skrzynek / chłodnia → próbka w laboratorium → start partii przy przyjęciu. Gdy maszyny pracują same — „pracuje sama, jeszcze ok. N s”.
- Przy panelu przyjęcia wszystkie maszyny trasy wybranego produktu mają numery etapów 1, 2, 3…; panel maszyny pokazuje trasę partii z bieżącym etapem.
- Sprawdzone w trybie gry (podgląd skrzydła). Uwaga: odświeżanie Unity w trakcie Play psuje sesję gry (domena skryptów) — przed odświeżeniem zatrzymywać Play.

# STAN NA 2026-11-14, 12:50 — wersja bez pracowników i bez limitów czasu (Claude)

- **Bez pracowników (domyślnie):** `PlantState.workersOff = true`. Halę obsługuje tylko gracz; pracownicy z zapisu zostają, ale nie chodzą, nie pracują i nie dostają pensji. Zatrudnianie i przypisywanie zablokowane. Przełącznik w menu Escape („Pracownicy w hali: wyłączeni / włączeni”).
- **Bez ograniczeń czasowych (domyślnie):** `GameState.noTimeLimits = true`. Zamówienia nie przepadają, misja nie ma limitu i nie kończy się przegraną z czasu; licznik czasu zniknął z HUD. Migracja przywraca zamówienia i misję przegrane wcześniej z braku czasu.
- Przytrzymanie Q nie zasypuje już ekranu dymkami z procentami (postęp jest w panelu maszyny).
- Testy: hala 64/64 (nowe: wersja bez pracowników, bez pensji, brak limitów czasu, migracja), symulacja 34/34. Podgląd skrzydła bez pracowników: UHT i masło przeszły cały ciąg „rękami gracza”.

# STAN NA 2026-11-14, popołudnie — skrzydło maszyn (Claude)

**Zrobione i sprawdzone w Unity (tryb gry):**
- Skrzydło 24 × 26 m od zachodu hali Codexa, ta sama posadzka (19,44 m), przejście 4 m w ścianie hali (oryginalna ściana wyłączona, nie usunięta). Teren pod skrzydłem niższy od posadzki, w obrysie nie było żadnych obiektów ani drzew. Kopia sceny: `Backups/PlantWing_2026-11-14_*`.
- 17 własnych modeli z Blendera (`Art/Machines`), materiały URP przez „1. Przygotuj materiały”. Silos, 16 rurociągów, taśma zbiorcza, paleta odbioru, chłodnia, laboratorium, stacja CIP, zbiornik śmietanki.
- `PlantFloor` + `PlantMachineView`: nowa hala włącza się sama (`plant.enabled`). Q / przytrzymanie Q, C (CIP), X (przegląd / naprawa, w laboratorium odrzucenie mleka), P (pracownik), 1–8 i −/+ przy przyjęciu. Panel maszyny: kroki, postęp, temperatura, brud, stan, pracownik, opis.
- Animacje: wirówka, mieszadła, beczka maślnicy, tłoki homogenizatora, prasa, harfa, talerz i głowice rozlewaczek, ramię pakowarki, wskazówki, lampki stanu, krążki w dojrzewalni, poziom śmietanki, probówka, drzwi chłodni, para i bąbelki. Przepływ mleka w rurach przy zmianie maszyny, opakowania na taśmie, skrzynki na palecie i w chłodni.
- Pracownicy widoczni (model rolnika, inny kolor), chodzą korytarzem, przy pracy animacja „Interact”. Gracz też ma stan „Praca”.
- Stara linia Codexa działa dalej (jej partie dokańczają się także przy nowej hali).
- Testy: hala 54/54, symulacja 34/34, produkcja 25/25. Podgląd: „Produkcja → 12. Podgląd skrzydła” (zapis wstrzymany): UHT ×4 i masło ×2 przeszły cały ciąg z pracownikami, jogurt i twaróg w toku.

**Znane braki:** ręczne przejście gracza przez cały ciąg (bez pracowników) nie było jeszcze nagrane; poza laboratorium nie ma wizualnej cysterny przy rozładunku; jazda testowa Zabielsk → Zarzecze nadal utyka; ekonomia (ujemne saldo zapisu) do przeglądu.

# STAN NA 2026-11-14 (Claude)

**Kolejność prac (decyzja użytkownika):** produkcja i jej animacja → ekonomia (garaż płatny, ceny) → kariera i odblokowania → spółdzielnie. Wyścigi później. Mapy i grafiki nie przebudowywać.

## Zrobione dziś
- **Menu startowe i pauza** (`Runtime/UI/StartMenuUI.cs`, dodaje się samo do sceny z GameController): Kontynuuj/Graj, Nowa gra od początku (misja 40 min albo tryb swobodny; stary zapis kopiowany do `mleczarka_gra1_kopia_<data>.json` i scena ładowana od nowa), Sterowanie, Wyjście. Escape otwiera pauzę, gdy żaden panel nie jest otwarty. Sprawdzone w trybie gry.
- **Produkcja jako proces** (`ProductionFloor/Runtime/ProcessAnimator.cs`, tylko odczyt stanu symulacji): mleko płynie rurami (zbiornik → UHT → pakowarka; zbiornik → pasteryzacja → fermentacja → pakowarka; dorobione zejścia rur i odcinek do pasteryzatora), pracująca maszyna drga, miga zieloną lampką i paruje, czekająca na pracę świeci na pomarańczowo, fermentatory bąbelkują i mają wskaźnik postępu, zbiornik przyjęć pokazuje poziom mleka, kartony i kubki jadą taśmą 0,6 m/s do skrzynki napełnianej w trakcie pakowania; rolnik obraca się do maszyny, przy której pracuje. Podgląd: menu **Mleczarka → Produkcja → 8. Podgląd animacji procesu (Play)** (zapis gry wstrzymany na czas podglądu), klatki w `Screenshots/proces_klatki`.
- **Wersja .exe**: menu **Mleczarka → Zbuduj grę dla Windows (.exe)** → `Builds/Windows/Mleczarka.exe` (jeszcze nie budowana).
- Migracja zapisu: starsze zapisy dostają brakujące gospodarstwa (12 zamiast 6).

## Wyniki testów (2026-11-14)
- Symulacja 34/34, produkcja (logistyka i zapis) 25/25, kompilacja bez błędów.
- Jazda testowa Mleczarnia → Olszanka: dojechała (1,32 km w 83 s). Jazda Zabielsk → Zarzecze: **utknęła na starcie** (start w środku rynku między straganami) — do poprawy w teście.

## Znane problemy do następnego etapu
- W obecnym zapisie gracza saldo jest ujemne (−29,80 zł, dzień 5) — ekonomia wymaga przeglądu (koszty pensji vs. przychody w trybie ręcznej produkcji).
- Garaż nie pobiera jeszcze pieniędzy, części nie są powiązane z karierą.
- Brak animacji postaci przy pracy (rolnik tylko obraca się do maszyny) i animacji niesienia skrzynki.
- Repozytorium git jest w środowisku Claude; GitHub czeka na puste repozytorium utworzone przez użytkownika.

---

# INTEGRACJA PRODUKCJI Z GŁÓWNĄ GRĄ — 2026-11-11

Produkcja działa w Gmina_Podlasie: nowa hala z maszynami Kenney CC0, ręczna praca, magazyn, załadunek i sprzedaż na rynku. Zachowano gra1 oraz dane pracowników; TAB zawiera zarządzanie i opcjonalną pomoc załogi. Wyniki: 22 testy logiki, 14 kontroli pętli w głównej scenie. Szczegóły i kopie bezpieczeństwa: Docs/PRODUKCJA_GLOWNA_GRA.md. Nie uruchamiać ponownie generatora mapy bez uwzględnienia nowego zakładu.

---

# PROJECT_STATUS — Mleczarka (Unity)

_Aktualizacja: 2026-11-11 (noc)_

Projekt: `C:\Users\pasti\Mleczarka` · Unity 6.3 LTS (6000.3.28f1) · URP · Input System 1.20 · Cinemachine 3.1 · MCP for Unity 10.3 (zainstalowany w projekcie, ale Claude jeszcze go nie widzi, więc praca idzie przez edytor i pliki).

## Etap 1: audyt, zabezpieczenie, projekt — ✅ zakończony
| Zadanie | Stan |
|---|---|
| Kopia wersji HTML (gra, źródła, historia git, SHA256) | ✅ `Game Assets/00_Archiwum/Mleczarka7_HTML_2026-11-11` |
| Audyt i plan migracji | ✅ `Docs/MIGRACJA.md` |
| Architektura modułów | ✅ opis w `Docs/ARCHITEKTURA.md`; w kodzie na razie tylko zestawy `Mleczarka.Runtime` i `Mleczarka.Editor` (moduły symulacji jeszcze nie istnieją) |
| Unity 6.3 LTS z modułami Windows, Android, iOS | ✅ zainstalowane |
| Projekt URP z Input System i Cinemachine | ✅ |
| Unity MCP widoczny dla Claude | ❌ pakiet działa w edytorze (port 6401), ale serwer nie pojawia się w sesji Claude |

## Etap 2: zasoby — ✅ pierwsza partia w projekcie
| Zadanie | Stan |
|---|---|
| Import paczek Quaternius (natura, wieś, postacie, stroje, animacje UAL 1 i 2) i Kenney Car Kit | ✅ `Assets/_Mleczarka/Art/ThirdParty/<Autor>/<Paczka>` + pliki licencji |
| Zasady importu (rig Humanoid dla ciał i animacji, tekstury normalnych map, limity 1024 px i ASTC na telefony) | ✅ `ThirdPartyImportRules.cs` |
| 33 materiały URP Lit z mapami normalnymi, gładkością i AO (mapy gładkości wyliczone z roughness/ORM) | ✅ `Art/Materials/Quaternius` |
| Klipy UAL: nazwy, zapętlenie, animacje w miejscu | ✅ |
| Prefaby | ⚠️ jeszcze nie; scena składa obiekty bezpośrednio z modeli. Prefaby domów, płotów i postaci są następne. |

## Etap 3 (zadanie 6): pierwsza scena — ✅ działa w trybie gry
Scena `Assets/_Mleczarka/Scenes/Demo_Gospodarstwo.unity` budowana w całości menu **Mleczarka → 2. Zbuduj scenę demo**.

Sprawdzone zrzutami z edytora i w trybie gry, konsola bez błędów:
- zagroda z domem złożonym z 40 modułów Medieval Village (szachulec, okiennice, dachówka, komin), płot z bramą, wóz, skrzynie;
- las i łąka: 72 drzewa, krzewy, kwiaty, 260 kęp trawy, kamienie, grzyby, polna droga i kamienna ścieżka;
- rolnik złożony z modułów: głowa z UBC, strój chłopski (Peasant), włosy i broda; Animator z UAL (bezczynność, chód, trucht, sprint, skok);
- sterowanie Input System: WASD lub gamepad, Shift = sprint, Spacja = skok, mysz obraca kamerę Cinemachine; postać zderza się z domem (sprawdzone);
- dostawczak mleczarni na WheelColliderach (napęd tył, skręt przód, zawieszenie), wsiadanie klawiszem E; fizykę jazdy sprawdził użytkownik (na ciągniku, ten sam kod); rolnik chodzi przodem (poprawione);
- światło dzienne, niebo, mgła, postprocess (ACES, bloom, korekcja kolorów, winieta).

## Pojazdy mleczarni — w toku
- ✅ System personalizacji (dane części, sloty, lakier, parametry).
- ✅ Cysterna wiejska z Blendera, złożona z części w scenie; stoi stabilnie w trybie gry. Jazdy cysterną jeszcze nie testowano.
- ✅ Części tuningowe i wyścigowe cysterny (17 w katalogu), trzy przykładowe konfiguracje w scenie.
- ✅ Dostawczak z Blendera (chłodnia, skrzynia z bańkami, wersja wyścigowa); katalog 27 części.
- ✅ Garaż: G przy pojeździe, części, lakier, parametry na żywo (sprawdzone w trybie gry).
- ⏳ Strojenie jazdy (różnice między wersjami zwykłą i wyścigową są dziś tylko w liczbach), zapis konfiguracji w zapisie gry, ceny powiązane z ekonomią, odblokowywanie części w karierze.

## Oprawa (tekstury i światło) — ✅ pierwsza wersja
- Niebo HDRI w 3 porach dnia, słońce zgodne z niebem, odbicia, SSAO, miękkie cienie, mgła.
- Teren z pagórkami i stylizowanymi teksturami; droga i ścieżki; logo mleczarni na pojazdach.
- Do dalszej pracy: płynny cykl dnia i nocy w grze (dziś przełączanie w edytorze), trawa rysowana instancjami na terenie, wiatr w liściach (shader), światła pojazdów nocą.

## Etap 4: rdzeń symulacji — ✅
- `Mleczarka.Core` (bez Unity): cała logika mleczarni z prototypu, komendy, deterministyczny stan, zapis JSON z wersją. Testy 34/34.

## Etap 5: symulacja w świecie — ✅ pętla gry działa
Scena `Assets/_Mleczarka/Scenes/Swiat_Gmina.unity` (menu **Mleczarka → 4. Zbuduj świat: Gmina**), pierwsza w ustawieniach budowania.
- Mapa z wersji HTML w skali ×2 (ok. 380 × 380 m): 19 odcinków polnych dróg, 6 gospodarstw (dom, zbiornik na mleko, pastwisko z płotem, wóz), mleczarnia z silosem i szyldem, rynek ze straganami i domami, hala Mleczpolu, pola, ok. 340 drzew, wzgórza zamykające mapę.
- Modele z Blendera (własne): silos mleka, szyld mleczarni, stragan.
- Strefy (`WorldPlace`) podają symulacji, gdzie jest gracz; `GameController` łączy symulację ze sceną: F = akcja w miejscu (umowa, pompowanie, rozładunek, załadunek, dostawa i sprzedaż), pojemność cysterny i dostawczaka wynika z zamontowanych części.
- Interfejs (`HudUI`, UI Toolkit): pieniądze, dzień i godzina, reputacja, misja z czasem, stan pojazdu i pompy, podpowiedź akcji, komunikaty, ciekawostki; panel mleczarni (TAB): produkcja, partie w toku, „Pomóż!”, pracownicy, zatrudnianie, rozbudowy; lista zamówień (O).
- Zapis gry co 15 s i przy wyjściu, razem z konfiguracją pojazdów.
- Sprawdzone: test **Mleczarka → Testy → Pętla gry** w trybie gry 9/9 (zbieranie mleka, umowa, rozładunek, zamówienie, produkcja z przesuwaniem pracowników, załadunek, dostawa, sprzedaż nadwyżek, zapis i odczyt); panel mleczarni na zrzucie z gry; konsola bez błędów.
- Nie sprawdzone ręcznie: przejazd całej trasy za kierownicą (test przestawia pojazdy między miejscami), czytelność podpowiedzi przy zmianie miejsc w czasie jazdy.
- Uproszczenia: hala mleczarni i domy rynku to powiększony dom z modułów wsi (docelowo własne budynki z Blendera); rywal nie jeździ po mapie.

## Znane braki i ryzyka
- **Pojazdy z Kenney Car Kit odstają stylem** (kanciaste zabawki). To tylko zastępcze modele do testów fizyki; docelowe trzeba znaleźć albo dorobić.
- Wersje darmowe nie mają ciał „Regular”/„Teen”, więc rolnik ma głowę z ciała „Superhero”. Kolory skóry, włosów i ubrań wymagają własnego shadera (kreator postaci).
- Brak sterowania dotykowego (Android/iOS) i profili jakości URP dla telefonów.
- Budowanie na iOS wymaga Maca z Xcode.

## Następne kroki
0. Etap 6: wyścigi (tor, okrążenia, rywale AI, cysterny wyścigowe), potem etap 7 (kreator postaci i kariera) i etap 8 (spółdzielnie, abstrakcje sieci).
1. **Pojazdy (decyzja 2026-11-11):** dwa typy, cysterna i dostawczak, oba z personalizacją: od zwykłych po wyścigowe (np. wyścigowa cysterna). Plan: modułowe pojazdy (podwozie, kabina, zabudowa, koła i felgi, zderzaki, dodatki, lakier i naklejki) jako dane w ScriptableObject; modele do zrobienia w Blenderze, bo darmowych stylizowanych cystern brak.
2. Prefaby: dom (2 warianty), płot, rolnik; dane części postaci w ScriptableObject (początek kreatora).
3. Teren z warstwami i trawą; lepsze niebo (HDRI Poly Haven z biblioteki).
