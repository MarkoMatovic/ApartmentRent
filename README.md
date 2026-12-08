# Landlord App

Full-stack platforma za iznajmljivanje stanova i traženje cimera. Backend u .NET 11, frontend u React + TypeScript.

---

## Tech Stack

| Layer | Tehnologija |
|---|---|
| Backend | .NET 11, Entity Framework Core, SignalR, Hangfire, ML.NET |
| Frontend | React 18, TypeScript, Vite, Material-UI, React Query |
| Baza | SQL Server (višestruki DbContext-i po modulu) |
| Auth | JWT + Refresh Token (httpOnly cookie) |
| Real-time | SignalR (chat, notifikacije) |
| Plaćanje | Paddle Billing (Merchant of Record) |
| E-mail | Brevo |
| i18n | Srpski, Engleski, Njemački, Ruski |

---

## Pokretanje — Backend

### Preduslovi
- .NET 11 SDK
- SQL Server (lokalni ili Docker)

### Konfiguracija
Podrazumijevane vrijednosti su u `LandlordApp/appsettings.json`. Lokalne tajne stavi u
`LandlordApp/appsettings.Development.json` (nije u git-u) ili u `dotnet user-secrets`:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=localhost;Database=Landlander;Integrated Security=True;TrustServerCertificate=True;"
  },
  "Jwt": {
    "Secret": "MINIMUM_32_KARAKTERA_TAJNA_LOZINKA_OVDJE",
    "Issuer": "landlander",
    "Audience": "account"
  }
}
```

U Development okruženju Brevo i Azure Blob nisu obavezni (e-mailovi se ne šalju, fajlovi idu na lokalni disk).

### Pokretanje

Migracije za sve DbContext-e se pokreću **automatski pri startu** (`DatabaseMigrationService`),
pa nije potrebno ručno pokretati `dotnet ef database update`.

```bash
cd LandlordApp
dotnet run
```

Backend je dostupan na `https://localhost:7092`  
Swagger UI: `https://localhost:7092/swagger`

---

## Pokretanje — Frontend

### Preduslovi
- Node.js 18+
- npm ili yarn

### Konfiguracija
U **developmentu ne postavljaj `VITE_API_URL`**. Frontend tada šalje zahtjeve na isti origin
(`http://localhost:5173`), a Vite proxy ih prosljeđuje na `https://localhost:7092` (`/api`, `/uploads`,
`/notificationHub`, `/chatHub`). Ovo je bitno: refresh kolačić je `SameSite=Strict`, pa ga browser ne šalje
na drugi origin (`http` → `https`), i korisnik bi bio odjavljen pri svakom osvježavanju stranice.

Za **produkcijski build** `VITE_API_URL` je obavezan (bez njega aplikacija baca grešku pri učitavanju).

### Instalacija i pokretanje

```bash
cd front-land
npm install
npm run dev
```

Frontend je dostupan na `http://localhost:5173`

---

## Struktura projekta

```
Landlord/
├── LandlordApp/                  # .NET Backend
│   └── src/
│       └── Modules/
│           ├── Listings/         # Oglasi za stanove
│           ├── Users/            # Korisnici, auth, uloge
│           ├── Communications/   # Chat, poruke
│           ├── Analytics/        # Analitika i praćenje
│           ├── Payments/         # Integracija plaćanja
│           ├── Reviews/          # Ocjene i recenzije
│           └── MachineLearning/  # procena kirije (ML.NET), slaganje cimera, pametna pretraga
└── front-land/                   # React Frontend
    └── src/
        ├── pages/                # Stranice (30+)
        ├── components/           # Zajednički komponenti
        ├── shared/
        │   ├── api/              # API klijenti
        │   ├── context/          # Auth, Theme, Notifications
        │   ├── i18n/             # Konfiguracija prijevoda
        │   └── types/            # TypeScript tipovi
        └── locales/              # Prijevodi (sr/en/de/ru)
```

---

## Ključne funkcionalnosti

- Oglasi stanova (pretraga, filteri, mape, omiljeni)
- Profili cimera sa procentom slaganja (bodovanje po pravilima: budžet, način života, navike, lokacija)
- Real-time chat putem SignalR
- Sistem zakazivanja posjeta
- Prijave na oglase s praćenjem statusa
- Premium pretplata s naprednom analitikom
- Procena kirije: dok ima malo oglasa, iz kirije po m² sličnih oglasa (medijana i raspon); od 200 oglasa
  ML.NET model, ali samo ako u unakrsnoj validaciji objašnjava bar polovinu razlika u cenama (R² ≥ 0,5).
  Model se čuva van deploy-a (`ML:ModelBasePath`, podrazumevano lokalni folder sa podacima, na Azure-u pod `/home`)
  i nije u gitu.
- Višejezična podrška (SR/EN/DE/RU)
- Pametna pretraga po opisu („svetao stan sa terasom blizu fakulteta“), na sva četiri jezika

### Pametna pretraga (semantička)

Model **multilingual-e5-small** (MIT licenca) radi u samoj aplikaciji preko ONNX Runtime-a, bez plaćenih servisa.
Pri prvom pokretanju aplikacija sama preuzme model (~120 MB) sa Hugging Face-a, proveri SHA-256 i sačuva ga u
lokalni folder sa podacima korisnika (na Azure App Service-u pod `/home`, pa ostaje između restartova i deploy-a).
Dok model nije spreman, polje za pretragu se ne prikazuje. Posao `apartment-embeddings` (Hangfire, na 10 minuta)
pravi vektore za oglase koji ih nemaju. Podešavanja su u sekciji `SemanticSearch` (`Enabled`, `ModelDirectory`).
Testovi nikad ne preuzimaju model; test sa pravim modelom se pokreće ako je postavljena promenljiva
`TURENTAJ_E5_MODEL_DIR` (folder sa `model_int8.onnx` i `tokenizer.json`).

### SEO i pregled linkova

Aplikacija je SPA, pa server popunjava ono što pretraživači i pregledi linkova (Viber, WhatsApp, Facebook) čitaju
iz HTML-a (`src/Infrastructure/Seo/SeoEndpoints.cs`):

- `/robots.txt` — privatne stranice (chat, profil, računi, admin, API...) su isključene; pokazuje na sitemap.
- `/sitemap.xml` — javne stranice i do 45.000 javnih oglasa (keš 1 h, briše se sa tagom `apartments`).
- `/apartments/{id}` — `index.html` sa naslovom, opisom, canonical adresom i `og:*` podacima oglasa (prva slika
  kao `og:image`). Server menja samo blok između `<!--seo-->` i `<!--/seo-->` u `index.html`; React i dalje
  crta stranicu. Neaktivan ili obrisan oglas vraća **404** sa `noindex`. Keš 10 min po oglasu, tag `apartments`.

Adrese se grade iz zahteva, pa su tačne na bilo kom domenu. **Važno pri deploy-u:** u `wwwroot` mora biti nov
build frontenda (`index.html` sa `<!--seo-->` blokom); stari `index.html` i dalje radi, ali se menja samo `<title>`.
U browseru naslov kartice prati stranicu i izabrani jezik (`DocumentTitle.tsx`), kao i `<html lang>`.

### Chat: pozadine i čuvanje poruka

- **Pozadina četa** (⋮ meni u razgovoru → „Pozadina četa”) čuva se na nalogu (`Users.ChatBackground`,
  `PUT /api/v1/auth/chat-background`, `null` = podrazumevana). Pozadine su samo CSS/SVG
  (`front-land/src/components/Chat/chatBackgrounds.ts`); spisak dozvoljenih id-jeva je i u
  `AppConstants.ChatBackgrounds` — nova pozadina se dodaje na oba mesta.
- **Brisanje starih poruka** (ZZPL — podaci se čuvaju samo koliko je potrebno; isti rok piše u politici privatnosti):
  Hangfire posao `message-retention` (svaki dan 03:30 UTC, `MessageRetentionService`) briše razgovor kad u njemu
  niko nije pisao `Messages:RetentionMonths` meseci (podrazumevano 12), zajedno sa prilozima. Isto važi za grupne
  razgovore. Poruka čija prijava još nije razrešena ostaje dok se prijava ne razreši.
- **Brisanje naloga** odmah briše poruke korisnika, njihove priloge i prijave na njih.
- Isključena opcija „Prikazuj istoriju razgovora” (`ChatHistoryConsent`) samo sakriva staru istoriju, ne briše je.

---

## Plaćanje (Paddle)

Kupovina ide kroz Paddle inline checkout. Backend kreira transakciju (`POST /api/payments/create-payment`) i
upisuje `userId`/`planId` u `custom_data` na serveru; korisnik se dodjeljuje tek kada Paddle pošalje potpisan
webhook (`POST /api/payments/paddle/webhook`, event `transaction.paid` ili `transaction.completed`).
Webhook potpis se provjerava nad sirovim tijelom zahtjeva. Obrada je idempotentna po ID-u transakcije:
porudžbina se prvo "zauzme" (unique ključ), pa tek onda dodijeli, tako da dva istovremena webhook-a za istu
transakciju ne mogu dodijeliti dvaput.

**Refundacije i chargeback-ovi:** događaji `adjustment.created` / `adjustment.updated` sa statusom `approved`
poništavaju kupovinu (tokeni i krediti se oduzimaju, ne ispod nule; trajanje analitike/isticanja/boosta/priority
inbox-a se skraćuje). Obrađuje se samo **potpuni** povraćaj; **djelimični** se samo upisuje u log
(`PARTIAL ... review manually`) i rješava ručno. Poništavanje je idempotentno (`ReversedAt` na porudžbini).

Lokalni test (Paddle **sandbox**):
1. U Paddle sandbox nalogu napravi API ključ, client-side token i notification destination.
2. Katalog (12 jednokratnih cijena) kreira `tools/seed-paddle-catalog.ps1` (traži `PADDLE_API_KEY`).
   Dobijene `pri_...` ID-jeve upiši u `Paddle:PriceIds`.
3. Webhook mora biti javno dostupan; lokalno koristi tunel (npr. `cloudflared tunnel --url https://localhost:7092 --no-tls-verify`)
   i njegov URL + `/api/payments/paddle/webhook` upiši kao destination. Pretplati ga na **`transaction.paid`**,
   **`transaction.completed`**, **`adjustment.created`** i **`adjustment.updated`** (bez zadnja dva refundacije
   neće oduzimati kupljeno).
4. Test kartica: `4242 4242 4242 4242`.

Produkcija zahtijeva odobren **live** Paddle nalog, live ključeve i live `pri_...` ID-jeve (razlikuju se od sandbox-a).

---

## Baza i migracije

Migracije svih 12 DbContext-a se primjenjuju automatski pri startu (`DatabaseMigrationService`). Prazna baza se
u cijelosti može izgraditi iz migracija (provjereno i protiv postojeće baze). Napomene:

- Ne oslanjaj se na konkretan `RoleId`: ID-jevi uloga se razlikuju između baza (kod baze izgrađene iz migracija je
  `Tenant` = 1). Admin se prepoznaje po **imenu** uloge (`Admin`), i na backendu i u frontendu.
- Prava ne zavise od uloge (osim `Admin`): o tuđim prijavama, terminima i oglasima odlučuje **vlasništvo**
  (`Apartment.LandlordId`), a o premium funkcijama kupljene oznake (`HasPersonalAnalytics`, `AnalyticsUntil`...).
  Uloge `TenantLandlord` (dobija se objavom prvog oglasa) i `Premium Tenant` / `Premium Landlord` (kupovina
  analitike) su samo opis naloga. Kada analitika istekne ili se otkaže, `Premium Landlord` se vraća na
  `TenantLandlord`; uloga `Landlord` postoji u bazi, ali je aplikacija nikome ne dodeljuje.
- Uklonjeno: kolona `UsersRoles.Users.IsLookingForRoommate` i endpoint za nju (traženje cimera ide preko
  oglasa/profila cimera); migracija `RemoveUserLookingForRoommate` je briše pri startu.
- Tabele `payments.Subscriptions` i `payments.Transactions` su zaostale iz Monri perioda i više nisu u modelu;
  namjerno se **ne brišu** automatski jer `Transactions` može sadržavati historijske podatke.
- Šema termina (`appointments`) se sada kreira EF migracijom; stari `001_CreateAppointmentsTables.sql` više nije potreban.

## Skaliranje na više instanci

- Za više instanci obavezno podesi `Redis__Configuration`: koristi se za SignalR backplane, distribuirani cache i
  **OutputCache** (da `EvictByTagAsync` poništi keš na svim instancama). Bez Redisa svaka instanca ima svoj keš.
- **Rate limiting je po instanci** (`System.Threading.RateLimiting` nema distribuiranu varijantu): sa N instanci
  efektivni limiti su do N puta veći. Zaključavanje naloga nakon pogrešnih lozinki je u bazi i važi globalno.
- `/health` uključuje `background-workers`: ako pozadinski servis (npr. outbox) padne 3+ puta zaredom, status je
  `Degraded`, a u logu se pojavljuje `Critical` zapis — postavi alarm na to.

## Testovi

```bash
dotnet test LandlordApp.Tests              # backend (E2E testovi traže Docker, podižu pravi SQL Server)
cd front-land && npm test                  # frontend (Vitest)
cd front-land && npm run lint:ci           # ESLint, greške obaraju build
```

Testovi ne zovu spoljne servise: Brevo, geokodiranje, gRPC i model za pretragu su zamenjeni lažnim
implementacijama, a E2E testovi dobijaju sopstveni `index.html` u izlaznom folderu testova.

---

## Varijable okoline (Production)

Nikad ne commitovati stvarne vrijednosti. U produkciji koristiti environment varijable:

- `ConnectionStrings__DefaultConnection`
- `Jwt__Secret` (jak, nasumičan; aplikacija ne starta sa placeholder vrijednošću)
- `Jwt__Issuer`, `Jwt__Audience`
- `Brevo__ApiKey`, `Brevo__SenderEmail`, `Brevo__SenderName`
- `Paddle__Environment` (`production`), `Paddle__ApiKey`, `Paddle__ClientToken`, `Paddle__WebhookSecret`
- `Paddle__PriceIds__<planId>` (npr. `Paddle__PriceIds__tokens-50`)
- `Metrics__ScrapeToken` (za `/metrics` izvan loopback-a)
- `ForwardedHeaders__BehindAzureAppService` = `true` (već u `appsettings.Production.json`): Azure App Service
  front-endovi nemaju stalne IP adrese, pa se veruje samo poslednjoj adresi u `X-Forwarded-For`, onoj koju
  dopisuje Azure (`ForwardLimit` = 1); šta god klijent sam upiše ispred se ignoriše.
  Bez ovoga rate limit i zaključavanje naloga vide IP Azure-a umesto IP korisnika.
- `ForwardedHeaders__KnownProxies` / `ForwardedHeaders__KnownNetworks` (samo ako aplikacija NIJE na App Service-u,
  već iza sopstvenog load balancera sa poznatim IP-om)
- `AzureBlobStorage__ConnectionString`, `Redis__Configuration` (za više instanci)
