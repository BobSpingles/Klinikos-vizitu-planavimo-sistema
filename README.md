# Clinic Scheduler – kelių klientų (SaaS) vizitų registravimo sistema

Mažų klinikų vizitų planavimo sistema. Pagrindinis modulis užregistruoja vizitą tik tada, kai **gydytojas**, tinkamas **kabinetas** ir **darbo laikas** leidžia; konflikto atveju pateikiami artimiausi laisvi laikai. Sistema palaiko kelias klinikas (klientus): kiekvienos duomenys, nustatymai ir naudotojai atskirti, prieigą tikrina **serveris**.

* **API** – ASP.NET Core (C#, .NET 8), prisijungimas JWT, rolės *Admin* ir *Registrar*.
* **Duomenų bazė** – PostgreSQL (EF Core). Persidengiančių vizitų draudimą užtikrina ir pati duomenų bazė.
* **Paleidimas** – Docker Compose, konfigūracija iš aplinkos kintamųjų.
* **AI** sistemoje nenaudojamas.

| Dokumentas | Kur |
|---|---|
| **Architektūros dokumentas (III dalis)** | [`docs/architektura.md`](docs/architektura.md) |
| Kokybės atributo bandymo rezultatai ir testų išvestis | [`docs/irodymai/`](docs/irodymai/) – kaip pakartoti: [Kokybės atributas](#kokybės-atributas-teisinga-sistemos-veikla) |

## Reikalingi įrankiai

| Įrankis | Versija | Kam |
|---|---|---|
| Docker Desktop (Docker Compose v2) | 24+ | sistemos paleidimas |
| .NET SDK | 8.0 arba naujesnis | testai, kokybės patikra, konsolinė demonstracija |

## Paruošimas ir paleidimas (viena komanda)

Paruošimas (vieną kartą) – nukopijuokite konfigūracijos pavyzdį ir pakeiskite reikšmes:

```bash
cp .env.example .env          # Windows (cmd): copy .env.example .env
```

Paleidimas:

```bash
docker compose up --build
```

Pakils trys konteineriai: `db` (PostgreSQL), `api` (<http://localhost:8080>) ir `api2` (<http://localhost:8081>, tas pats API kitame procese). Swagger: <http://localhost:8080/swagger>. Sustabdyti: `docker compose down` (duomenys lieka tome; `docker compose down -v` ištrina ir juos).

### Konfigūracija (aplinkos kintamieji)

Konteineriai viską gauna iš aplinkos kintamųjų (`docker-compose.yml` juos paima iš `.env`). Kode paslapčių nėra.

| Kintamasis | Paskirtis |
|---|---|
| `POSTGRES_DB`, `POSTGRES_USER`, `POSTGRES_PASSWORD` | duomenų bazės konteinerio nustatymai |
| `ConnectionStrings__Default` | API jungtis prie DB (sudaroma `docker-compose.yml` iš trijų aukščiau esančių) |
| `Jwt__Key` | prisijungimo žetonų pasirašymo raktas (≥ 32 simboliai; `.env` kintamasis `JWT_KEY`) |
| `Jwt__Issuer`, `Jwt__Audience` | žetono išdavėjas / auditorija |
| `TZ` | laiko juosta (`.env` kintamasis `TIMEZONE`, numatyta `Europe/Vilnius`) |

Be `ConnectionStrings__Default` API veikia su atmintyje laikomais duomenimis (naudojama integraciniuose testuose; `Jwt__Key` vis tiek reikalingas).

## Demonstraciniai naudotojai

Slaptažodžiai: administratoriai `Admin123!`, registratoriai `Reg12345!`.

| Klinika | El. paštas | Rolė |
|---|---|---|
| 1 – Saulės klinika | `admin1@saules.lt` | Admin |
| 1 – Saulės klinika | `reg1@saules.lt` | Registrar |
| 2 – Šilo klinika | `admin2@silo.lt` | Admin |
| 2 – Šilo klinika | `reg2@silo.lt` | Registrar |
| 3 – Testavimo klinika (5 gydytojai, 6 kabinetai, 8 procedūros) | `admin3@test.lt` | Admin |

Pavyzdiniai gydytojai: 1 klinika – 101, 102, 103; 2 klinika – 201, 202; 3 klinika – 301–305. Procedūrų kodai: `CONSULT`, `XRAY`, `ULTRASOUND` (3 klinikoje dar `ECG`, `BLOOD`, `VACCINE`, `PHYSIO`, `DERM`).

## API

| Metodas ir kelias | Kas gali | Aprašas |
|---|---|---|
| `POST /api/auth/login` | visi | `{email, password}` → žetonas |
| `GET /api/appointments` | prisijungę | būsimi savo klinikos vizitai |
| `POST /api/appointments` | Admin, Registrar | `{patientName, procedureCode, start, doctorId?}` → 201 / 409 (konfliktas + alternatyvos) / 400 |
| `DELETE /api/appointments/{id}` | **tik Admin** | atšaukia vizitą (kitos klinikos ID → 404) |
| `GET /api/slots/nearest?procedure=CONSULT&doctorId=` | prisijungę | artimiausias laisvas laikas |
| `GET /api/doctors`, `/api/rooms`, `/api/procedures` | prisijungę | savo klinikos katalogas |
| `GET /api/settings` | prisijungę | klinikos nustatymai |
| `PUT /api/settings` | **tik Admin** | `{maxDaysAhead}` – kiek dienų į priekį galima registruoti |
| `GET /health` | visi | būsena ir procesas (`instance`) |

Klinika **niekada** nenurodoma užklausoje – ji imama tik iš pasirašyto žetono (`clinic_id`). Laiką siųskite vietiniu formatu be `Z`, pvz. `2026-12-14T10:00:00`.

## Demonstravimo žingsniai (Swagger: <http://localhost:8080/swagger>)

Prisijungimas Swagger: `POST /api/auth/login` → nukopijuokite `token` → mygtukas **Authorize** → įklijuokite.

1. **Prisijungimas ir naudotojo veiksmas** – kaip `reg1@saules.lt` `POST /api/appointments` (`CONSULT`, gydytojas `101`, kitas pirmadienis 10:00) → **201**.
2. **Konfliktas** – pakartokite tą patį → **409**, atsakyme `alternatives`.
3. **Rolės** – kaip `reg1@saules.lt` `DELETE /api/appointments/{id}` → **403**. Kaip `admin1@saules.lt` – **204**.
4. **Klientų izoliacija** – kaip `reg1@saules.lt` sukurkite vizitą, tada prisijunkite kaip `admin2@silo.lt`: `GET /api/appointments` → `[]`; `DELETE /api/appointments/{tas pats id}` → **404**; `POST` su `doctorId: 101` → **400** („Nežinomas gydytojo ID“). Užklausos kūne `clinicId` ignoruojamas.
5. **Kliento nustatymas** – kaip `admin1@saules.lt` `PUT /api/settings` `{"maxDaysAhead": 7}`; tą pačią užklausą (vizitas po 10 dienų) kaip `admin1@saules.lt` (gydytojas 101) → **400**, kaip `admin2@silo.lt` (gydytojas 201) → **201**. `GET /api/settings` kaip `admin2@silo.lt` vis dar rodo 90.
6. **Be būsenos procese** – tą pačią užklausą su tuo pačiu žetonu išsiųskite į <http://localhost:8081> (`api2`): atsakymas toks pat, antraštė `X-Instance` rodo kitą konteinerį. `docker compose restart api` – žetonas ir duomenys lieka.
7. **Kokybės atributas** – žr. žemiau.
8. **Testai** – `dotnet test`.

## Testai

```bash
dotnet test
```

35 testai:

* **II etapo testai** (pagrindinis modulis, klientų izoliavimas): `BookingServiceTests` (15), `TenantIsolationTests` (3).
* **III etapas:** `ClinicSettingsTests` (4), `BookingRulesTests` (2 – nauja taisyklė be serviso keitimo, lenktynių atvejis), `PasswordHasherTests` (2), `QualityAttributeTests` (2), `Integration/ApiSecurityTests` (7 – prisijungimas, rolės, klientų izoliacija per HTTP, nustatymo poveikis tik vienam klientui).

## Kokybės atributas: teisinga sistemos veikla

Sėkmės kriterijai (iš I etapo): 0 persidengiančių rezervacijų, 100 % išsaugotų rezervacijų atitinka taisykles, konflikto atveju pateikiamas alternatyvus laikas, klaidingos įvesties atveju grąžinamas klaidos pranešimas.

**A. Logikos lygmuo (xUnit, deterministinis, 100 užklausų, 5 gydytojai, 6 kabinetai, 8 procedūros):**

```bash
dotnet test --filter QualityAttributeTests --logger "console;verbosity=detailed"
```

**B. Veikianti sistema (API + PostgreSQL, du API procesai) – po `docker compose up --build`:**

```bash
dotnet run --project tools/ClinicScheduler.QualityCheck
```

Įrankis prisijungia prie 3 klinikos, išvalo jos tvarkaraštį, išsiunčia 100 užklausų (fiksuotas atsitiktinių skaičių pasirinkimas 42, užklausos pakaitomis į abu API procesus), patikrina visus išsaugotus vizitus dėl persidengimų, o tada vienu metu išsiunčia 20 užklausų į tą patį gydytoją ir laiką – turi pavykti tik viena. Rezultatai ir palyginimas su tikslu – [`docs/architektura.md`](docs/architektura.md), 2 skyrius. Išsaugotos išvestys: [`docs/irodymai/kokybes-atributas-A.txt`](docs/irodymai/kokybes-atributas-A.txt), [`docs/irodymai/kokybes-atributas-B.txt`](docs/irodymai/kokybes-atributas-B.txt), [`docs/irodymai/testai.txt`](docs/irodymai/testai.txt).

## Projekto struktūra

```
src/ClinicScheduler.Core            – verslo logika be sąsajos ir be DB
  Models/ Abstractions/ Data/ Security/
  Services/BookingService.cs        – pagrindinis modulis (validacija, taisyklės, išsaugojimas, alternatyvos)
  Services/SlotPlanner.cs           – gydytojo / kabineto / darbo laiko taisyklės, alternatyvų paieška
  Services/Rules/                   – IBookingRule + taisyklės (NotInPast, MaxDaysAhead)
src/ClinicScheduler.Infrastructure  – PostgreSQL: DbContext, EfClinicDataStore, apribojimai, pradiniai duomenys
src/ClinicScheduler.Api             – ASP.NET Core API: Program.cs (JWT, rolės), Endpoints/, Auth/
src/ClinicScheduler.Console         – II etapo konsolinė programa (veikia su atmintyje laikomais duomenimis)
tests/ClinicScheduler.Tests         – xUnit testai (logika + integraciniai API testai)
tools/ClinicScheduler.QualityCheck  – pakartojamas kokybės atributo bandymas veikiančiai sistemai
docs/architektura.md                – architektūros dokumentas
```

Konsolinė demonstracija (II etapas): `dotnet run --project src/ClinicScheduler.Console` (`-- --demo` – scenarijus).

## Žinomi apribojimai

Nėra vizito perkėlimo (atšaukti ir registruoti iš naujo), pacientų paskyrų ir el. pašto priminimų; DB schema kuriama `EnsureCreated` (be migracijų); HTTPS nėra (tik vietinis paleidimas).
