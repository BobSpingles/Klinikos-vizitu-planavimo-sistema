# Architektūros dokumentas

**Projektas:** Clinic Scheduler – mažų klinikų vizitų registravimo sistema keliems klientams (SaaS). Padeda klinikos darbuotojams užregistruoti pacientą pas tinkamą gydytoją tinkamame kabinete tinkamu laiku, išvengti dvigubų rezervacijų ir konflikto atveju iškart pasiūlyti artimiausius laisvus laikus. Kiekviena klinika mato tik savo duomenis ir turi savo nustatymus.

Kodo, testų ir README nuorodos pateiktos kaip keliai nuo saugyklos šaknies. README: [`../README.md`](../README.md).

---

## 1. Projektavimas galutinėje sistemoje

### Naudotojo veiksmas

**Registratorius (rolė *Registrar*) Saulės klinikoje užregistruoja pacientą vizitui.**
Įvestis: `POST /api/appointments` su `{patientName: "Jonas Jonaitis", procedureCode: "CONSULT", start: "2026-12-14T10:00:00", doctorId: 101}` ir prisijungimo žetonu (`reg1@saules.lt`).
Rezultatas:
* laikas laisvas → **201** ir patvirtintas vizitas (gydytojas, kabinetas, laikas);
* gydytojas ar kabinetas užimtas, ar nedarbo laikas → **409** su priežastimi ir iki 3 artimiausių laisvų laikų;
* klaidinga įvestis arba klinikos taisyklės pažeidimas (pvz. per toli į priekį) → **400** su klaidų sąrašu.

Veiksme dalyvauja pagrindinis modulis (`BookingService`) kartu su III etapo sprendimais: prisijungimu, klinikos nustatymu iš žetono, kliento nustatymu `MaxDaysAhead` ir PostgreSQL.

### Sistemos schema

```mermaid
flowchart LR
    U["Registratorius<br/>(Swagger / klientas)"] -->|"1. POST /api/appointments<br/>Authorization: Bearer žetonas<br/>{pacientas, procedūra, laikas, gydytojas?}"| API
    subgraph API["API (ASP.NET Core) – be būsenos"]
        A1["JWT patikra + rolė<br/>Program.cs"] --> A2["Klinika iš žetono<br/>ClinicServices"]
        A2 -->|"2. clinicId + užklausa"| M
    end
    subgraph M["Pagrindinis modulis (Core)"]
        B1["BookingService.Book"] -->|"3. taisyklės"| R["IBookingRule:<br/>NotInPast, MaxDaysAhead<br/>(klinikos nustatymas)"]
        B1 -->|"4. laisvumas"| P["SlotPlanner:<br/>gydytojas, kabinetas,<br/>darbo laikas, alternatyvos"]
    end
    M -->|"5. IClinicDataStore<br/>(visada su clinicId)"| DB[("PostgreSQL<br/>Appointments, ClinicSettings, ...<br/>EXCLUDE: be persidengimų")]
    DB -->|"6. išsaugota arba<br/>SlotUnavailableException"| M
    M -->|"7. BookingResult"| API
    API -->|"8. 201 / 409 / 400 + JSON"| U
```

Duomenų kelias pagal įvestį: (1) žetonas patikrinamas pasirašymo raktu, (2) `clinic_id` paimamas iš žetono ir sukuriamas `BookingService` tai klinikai, (3) vykdomos taisyklės su šios klinikos nustatymais (`MaxDaysAhead`), (4) `SlotPlanner` iš DB nuskaitytų šios klinikos vizitų randa laisvą gydytoją ir kabinetą arba alternatyvas, (5–6) vizitas įrašomas; jei kitas procesas tuo pačiu metu užėmė tą patį gydytoją ar kabinetą, DB apribojimas atmeta įrašą ir modulis grąžina konfliktą, (7–8) rezultatas paverčiamas HTTP atsakymu.

| Komponentas schemoje | Atsakomybė šiame scenarijuje | Vieta galutiniame kode |
|---|---|---|
| JWT patikra ir rolė | Tikrina parašą, galiojimą, išdavėją; užklausoms be žetono – 401; `DELETE` ir `PUT /settings` leidžia tik *Admin* | `src/ClinicScheduler.Api/Program.cs` (`AddJwtBearer`, `AddAuthorization`), `Auth/JwtOptions.cs` |
| Klinikos nustatymas | Iš žetono paima `clinic_id`; niekada iš URL ar kūno; sukuria servisus tai klinikai | `Auth/ClaimNames.cs` (`GetClinicId`), `Endpoints/ClinicServices.cs` |
| Endpoint'as | Priima DTO, kviečia modulį, rezultatą paverčia 201/409/400 | `Endpoints/ApiEndpoints.cs` (`MapClinicApi`, `ToHttp`) |
| Pagrindinis modulis | Validacija, taisyklės, vizito išsaugojimas, konflikto apdorojimas | `src/ClinicScheduler.Core/Services/BookingService.cs` (`Book`) |
| Taisyklės | Praeities draudimas; „ne daugiau kaip N dienų į priekį“ pagal kliento nustatymą | `Core/Services/Rules/NotInPastRule.cs`, `MaxDaysAheadRule.cs` |
| Planuotojas | Gydytojas/kabinetas laisvi, darbo laikas, artimiausi laikai (neviršija kliento horizonto) | `Core/Services/SlotPlanner.cs` |
| Saugykla | Visos užklausos filtruojamos pagal `clinicId`; DB klaidą paverčia `SlotUnavailableException` | `src/ClinicScheduler.Infrastructure/EfClinicDataStore.cs` |
| DB apribojimai | `EXCLUDE USING gist` – gydytojo ir kabineto vizitai negali persidengti | `Infrastructure/DatabaseInitializer.cs` |

### Pasirinkimas ir jo pagrindimas

1. **Taisyklės kaip `IBookingRule` (atviras plėtimui, uždaras keitimui).** `BookingService.Validate` paleidžia visas jam perduotas taisykles (`Core/Services/BookingService.cs`, `DefaultRules()`). Kliento nustatymas `MaxDaysAhead` įgyvendintas viena nauja klase `MaxDaysAheadRule`, nekeičiant `BookingService` ir `NotInPastRule`. Problema, kurią tai sprendžia: be šio sprendimo kiekviena nauja klinikos taisyklė reikštų `if` šakas pačiame servise ir didėjančią regresijos riziką. Įrodymas: `BookingRulesTests.NewRule_CanBeAddedWithoutChangingBookingServiceOrExistingRules`.
2. **Saugykla už `IClinicDataStore` (priklausomybių inversija).** Tas pats modulis veikia su atmintyje laikoma saugykla (testai, konsolė) ir su PostgreSQL (`EfClinicDataStore`); pakeitimas nereikalavo keisti verslo logikos. Lenktynių atvejis (kitas procesas laimėjo) testuojamas be DB: `BookingRulesTests.WhenStorageRejectsTheSave...`.
3. **Klinika tik iš žetono.** Servisai kuriami su `clinicId` iš žetono, o kiekvienas saugyklos metodas filtruoja pagal jį, todėl užklausoje pakeistas identifikatorius kitos klinikos duomenų neatskleidžia (žr. 3 skyrių).
4. **Paprastesnis sprendimas, sąmoningai pasirinktas:** nėra bendro `Repository<T>` ar CQRS – saugyklos kontraktas yra mažas ir atitinka tik šio modulio poreikius.

### Nedidelis pakeitimas ir testas

*Pakeitimas:* šiuo metu paskutinė leidžiama diena (šiandien + `MaxDaysAhead`) **įtraukiama**. Jei norėtume ją **neįtraukti**, `MaxDaysAheadRule.Check` pakeisčiau palyginimą iš `Start.Date > lastAllowedDay` į `Start.Date >= lastAllowedDay`.
*Testas:* esant nustatymui 7 dienos ir „šiandien“ pirmadienį 2026-11-16, vizitas 2026-11-23 10:00 turėtų būti **atmestas** (400), o 2026-11-22 10:00 – priimtas. Dabartinį elgesį (23 d. priimama, 24 d. atmetama) tikrina `ClinicSettingsTests.MaxDaysAhead_LastAllowedDayIsIncluded_AndNextDayIsRejected`; po pakeitimo jį reikėtų atnaujinti pagal naują reikalavimą. Likę II etapo testai turi išlikti žali.

**II etapo testai** paleidžiami `dotnet test` (jie įtraukti į tą patį projektą); `BookingServiceTests` ir `TenantIsolationTests` įrodo, kad pagrindinė funkcija ir klientų izoliavimas po III etapo pakeitimų veikia.

---

## 2. Pagrindinis kokybės atributas

**Atributas: teisinga sistemos veikla** (kaip ir I etape).
Kodėl svarbu: klaidingas rezervavimas (du pacientai pas tą patį gydytoją, užimtas kabinetas, vizitas po darbo valandų) tiesiogiai paveikia pacientus ir klinikos darbą.
Sprendimai kode:
* kiekvieną taisyklę atskirai tikrina `SlotPlanner` (gydytojas, kabinetas, darbo laikas) ir `IBookingRule` (praeitis, horizontas) – `Core/Services/`;
* konflikto atveju grąžinamos alternatyvos, klaidingai įvesčiai – klaidų sąrašas (`BookingResult`);
* **naujas III etape:** persidengimą draudžia pati DB (`ex_appointments_doctor_no_overlap`, `ex_appointments_room_no_overlap` – `Infrastructure/DatabaseInitializer.cs`). `lock` `BookingService` veikia tik viename procese; kai API paleistas keliuose procesuose, saugo tik DB apribojimas, kurio atmetimas paverčiamas konfliktu (`BookingService.Book`, `catch (SlotUnavailableException)`).

### Pakartojamas bandymas

**A. Logikos lygmuo** (be Docker): `dotnet test --filter QualityAttributeTests --logger "console;verbosity=detailed"`.
Sąlygos: 3 klinika (5 gydytojai, 6 kabinetai, 8 procedūrų tipai), 100 užklausų be nurodyto gydytojo, laikai 3 rytais 08:00–11:45 kas 15 min., `Random(42)`, fiksuotas „šiandien“ laikas 2026-11-16 08:00. Papildomai 4 klaidingos įvestys.

**B. Veikianti sistema** (API + PostgreSQL, du API procesai):
1. `docker compose up --build`
2. `dotnet run --project tools/ClinicScheduler.QualityCheck`

Įrankis išvalo 3 klinikos tvarkaraštį, siunčia 100 užklausų pakaitomis į `localhost:8080` ir `localhost:8081`, tada patikrina visus išsaugotus vizitus dėl persidengimų ir vienu metu siunčia 20 užklausų tam pačiam gydytojui ir laikui.

| Sėkmės kriterijus | Faktinis rezultatas | Išvada ir įrodymas |
|---|---|---|
| 0 persidengiančių rezervacijų | **A:** 100 užklausų → 64 patvirtinta, 36 konfliktai, 0 klaidingų; persidengimų 0 | Pasiektas. [`irodymai/kokybes-atributas-A.txt`](irodymai/kokybes-atributas-A.txt) |
| 100 % išsaugotų vizitų atitinka taisykles (gydytojas atlieka procedūrą, kabinetas tinka, darbo laikas) | **A:** taisyklių pažeidimų 0 (nepriklausomas pakartotinis patikrinimas) | Pasiektas. [`irodymai/kokybes-atributas-A.txt`](irodymai/kokybes-atributas-A.txt) |
| Konflikto atveju pateikiamas alternatyvus laikas | **A:** konfliktų be alternatyvų 0; netinkamų alternatyvų 0. **B:** konfliktų be alternatyvų 0 | Pasiektas abiejuose bandymuose. |
| Klaidingos įvesties atveju – klaidos pranešimas | **A:** 4 iš 4 klaidingų užklausų → `Invalid` su pranešimu, nieko neišsaugota | Pasiektas (`InvalidInput_AlwaysReturnsAnErrorMessage_AndSavesNothing`). |
| 0 persidengimų veikiančioje sistemoje po 100 užklausų | **B:** 100 užklausų per du API procesus → 66 patvirtinta, 34 konfliktai, 0 netikėtų atsakymų; DB išsaugoti 66 vizitai, persidengimų 0 | Pasiektas. [`irodymai/kokybes-atributas-B.txt`](irodymai/kokybes-atributas-B.txt) |
| 20 vienu metu atėjusių užklausų į tą patį gydytoją ir laiką – sėkminga tik 1 | **B:** patvirtinta 1, konfliktų 19; iš jų 1 sustabdė DB apribojimas (užklausa praėjo procese vykdomą patikrą, bet įrašą atmetė `EXCLUDE`) | Pasiektas. Įrodo, kad keliuose procesuose dvigubą rezervaciją sustabdo DB, ne `lock`. [`irodymai/kokybes-atributas-B.txt`](irodymai/kokybes-atributas-B.txt) |

A ir B patvirtintų vizitų skaičiai skiriasi (64 ir 66), nes A užklausas apdoroja paeiliui, o B jas siunčia lygiagrečiai (po 10 vienu metu, į du procesus). Kai užklausos konkuruoja dėl to paties laiko, nuo apdorojimo tvarkos priklauso, kuri gaus laiką, o kuri – konfliktą su alternatyvomis, todėl kinta ir bendras skaičius. Abiem atvejais svarbūs kriterijai (0 persidengimų, visi konfliktai su alternatyvomis) tenkinami. Visi 35 testai: [`irodymai/testai.txt`](irodymai/testai.txt).

Pastaba apie I etapo planą: tikslas ir sąlygos (100 rezervacijų, 5 gydytojai, 6 kabinetai, 8 procedūrų tipai, 0 pasikartojimų) nekeisti; pridėtas lygiagretumo bandymas, nes I etape sistema buvo vieno proceso, o dabar gali veikti keliuose.

---

## 3. SaaS veikimas ir paleidimas

**Prisijungimas ir klientų izoliacija.** Serveris tikrina žetoną `Program.cs` (JWT: parašas, galiojimas, išdavėjas, auditorija). Klinika imama tik iš žetono (`GetClinicId`), servisai sukuriami tai klinikai, o kiekvienas `EfClinicDataStore` metodas filtruoja pagal `ClinicId`. Kai B klinikos administratorius bando `DELETE /api/appointments/{A klinikos vizito id}`, atsakymas **404** ir A vizitas lieka; `GET /api/appointments` B klinikai grąžina tik B vizitus; `clinicId` užklausos kūne ignoruojamas. Įrodymai: `Integration/ApiSecurityTests` (`OtherClinicsAdmin_CannotSeeOrCancel...`, `ClinicIdSentInTheRequestBody_IsIgnored...`) ir `TenantIsolationTests`.

**Rolės.** Veiksmas: vizito atšaukimas (`DELETE /api/appointments/{id}`), nustatymo keitimas (`PUT /api/settings`). Politika `AdminOnly` (`Program.cs`) pritaikyta endpoint'ui `.RequireAuthorization(Policies.AdminOnly)` (`Endpoints/ApiEndpoints.cs`). *Admin* gauna **204**, *Registrar* – **403**, vizitas išlieka. Įrodymas: `Registrar_CanBook_ButCannotCancel_WhileAdminCan`, `Registrar_CannotChangeClinicSettings`.

**Kliento konfigūracija.** A klinikos (Saulės) nustatymas `MaxDaysAhead` pakeistas iš 90 į 7 (`PUT /api/settings`). Ta pati užklausa (vizitas po 10 dienų): A klinikoje **400** „Vizitą galima registruoti ne daugiau kaip 7 d. į priekį“, B klinikoje **201**; B nustatymas lieka 90. Nustatymai saugomi lentelėje `ClinicSettings` pagal `ClinicId`. Įrodymas: `ApiSecurityTests.ChangingTheSettingOfClinicA_ChangesTheResultOnlyForClinicA`, `ClinicSettingsTests.ChangingTheSettingOfOneClinic_DoesNotChangeTheResultForTheOtherClinic`.

**API užklausa.** Pavyzdys: `GET /api/appointments`. Serveris iš žetono (kuris atkeliauja su pačia užklausa) sužino klinikos id ir rolę, sukuria `DbContext` šiai užklausai, nuskaito vizitus iš PostgreSQL ir grąžina juos; po atsakymo nieko nelieka atmintyje (`ClinicServices` ir `DbContext` yra *scoped*, `BookingService` kuriamas per užklausą; jokių statinių duomenų, išskyrus procese vykdomą `lock`, kuris tik papildo DB apsaugą). Todėl užklausą gali aptarnauti ir kitas procesas: `api2` (`localhost:8081`) priima tą patį žetoną (bendras `Jwt__Key`) ir mato tuos pačius duomenis; atsakymo antraštė `X-Instance` rodo, kuris konteineris atsakė. `docker compose restart api` žetonai ir duomenys nepasikeičia.

**Vietinis paleidimas.** Paruošimas (README, „Paruošimas ir paleidimas“): `cp .env.example .env`. Paleidimas: `docker compose up --build`. Konfigūracija iš aplinkos kintamųjų: `docker-compose.yml` perduoda `ConnectionStrings__Default`, `Jwt__Key`, `Jwt__Issuer`, `Jwt__Audience`, `TZ` (reikšmės iš `.env`); `Program.cs` juos skaito per `IConfiguration`/`IOptions<JwtOptions>`. Paslapčių kode nėra.

---

## 4. Architektūros dokumentas ir AI

### Kas pasikeitė nuo I etapo ir kodėl

Pradinis projektas: I etapo projektavimo dokumentas (kursinio darbo I dalis).

| I etapo planas | Galutinis sprendimas | Pakeitimo priežastis ir pasekmė |
|---|---|---|
| Technologijos: „dar nežinoma“ | C# / .NET 8, ASP.NET Core API, PostgreSQL (EF Core), JWT, Docker Compose | Reikėjo kelių klientų, prisijungimo, nuolatinės saugyklos ir paleidimo konteineriuose (III etapo reikalavimai). |
| „Sistema“ priima naudotojo įvestį (sąsaja); sąsajos kūrimas planuotas pirmas | Konsolinė programa (II etapas) ir REST API su Swagger (III etapas) | Pakako paprastos sąsajos; pagrindinis modulis neprarado nepriklausomumo nuo sąsajos – tas pats `BookingService` naudojamas ir konsolėje, ir API. |
| Duomenų bazė: schema planuota paskutinė, atsakomybė – „saugo rezervacijas“ | PostgreSQL su `EXCLUDE` apribojimais; saugykla už `IClinicDataStore` | Vieno proceso `lock` nebeužtenka, kai veikia keli API procesai; DB apribojimas užtikrina kokybės atributą ir tada. Pasekmė: lenktynių atvejis grąžina konfliktą su naujomis alternatyvomis. |
| Į apimtį neįeina: „kokios klinikos palaikomos, realios autentifikacijos ir vartotojų teisės“ | Kelios klinikos, prisijungimas, rolės *Admin*/*Registrar*, klinikos nustatymai | Tai III etapo esmė. Atsirado klinikos kontekstas visose užklausose ir naudotojų lentelė. |
| Alternatyvų taisyklė: siūlomi artimiausi laisvi laikai | Tas pats, bet alternatyvos neviršija kliento `MaxDaysAhead` horizonto; nesiūlomas laikas, kurį pati klinika atmestų | Be to siūlomas laikas galėtų būti atmestas pasirinkus. Testas: `Alternatives_AreNeverOfferedBeyondTheBookingHorizon`. |
| Grafikų redagavimas: pridėti, pakeisti, pašalinti rezervacijas | Pridėti ir atšaukti (tik *Admin*); perkėlimo nėra | Sąmoningai sumažinta apimtis; perkėlimas = atšaukti ir registruoti iš naujo. |
| Kokybės atributas „teisinga sistemos veikla“, 100 rezervacijų, 5 gydytojai, 6 kabinetai, 8 procedūrų tipai | Atributas ir sąlygos nekeisti; pridėtas bandymas su 20 vienu metu atėjusių užklausų per du procesus | Plano sąlygos pasiteisino ir buvo išplėstos dėl daugelio procesų. |

### AI panaudojimas

| Įrankis ir užduotis | Kas sugeneruota ir panaudota | Ką atmetėte ar perrašėte ir kodėl | Kaip patikrinote |
|---|---|---|---|
| DeepSeek – I etapas: temos parinkimas ir dokumento turinio idėjos | Iš kelių pasiūlytų temų (klinikos rezervacijos, kitų sričių rezervacijos, nekilnojamojo turto vertės skaičiuoklė ir kt.) pasirinkau klinikos vizitų planavimą, nes ši idėja pasirodė patraukliausia. Dokumentą pildžiau pats; iš pasiūlytų sistemos dalių paėmiau tik pavienes | Daugumą pasiūlytų sistemos dalių atmečiau, nes jos atrodė banalios arba rezervacijų sistemai nereikalingos | Kiekvieną pasiūlymą vertinau pagal tai, ar jis reikalingas vizitų rezervacijai, ir sprendžiau pats |
| Claude (Anthropic) – II etapo prototipas | Pateikiau II užduoties aprašą ir I etapo dokumentą, nurodžiau, kad kodas būtų angliškai, o konsolės tekstai lietuviškai. Sugeneruota ir panaudota: programos struktūra, `BookingService`, `SlotPlanner`, konsolinė sąsaja, testai | Reikalavimus (kalba, lietuviški pranešimai, I etapo taisyklės) nustačiau užklausoje; atskirai perrašytų dalių nefiksavau | Skaičiau kodą, paleidau testus (`dotnet test`), rankiniu būdu išbandžiau konsolėje įprastą, konflikto ir klaidos atvejus |
| Claude (Anthropic) – III etapas | Pateikiau III užduoties reikalavimus ir II etapo kodą. Sugeneruota ir panaudota: API, JWT ir rolės, PostgreSQL sluoksnis ir apribojimai, `IBookingRule`, Docker failai, testai, `QualityCheck` įrankis, README ir šis dokumentas | Atskirai perrašytų dalių nefiksavau | Skaičiau kodą; `dotnet test` – 35 iš 35 ([`irodymai/testai.txt`](irodymai/testai.txt)); `docker compose up --build` ir `QualityCheck` – visi kriterijai PASS ([`irodymai/kokybes-atributas-B.txt`](irodymai/kokybes-atributas-B.txt)); rankiniu būdu Swagger išbandžiau prisijungimą, rezervavimą, konfliktą, roles ir klientų izoliaciją |

**AI kaip sistemos funkcija:** sistemoje AI nenaudojamas.

**Papildomi balai:** nesiekiama.
