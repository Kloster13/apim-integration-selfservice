# Testoversigt

Oversigt over de automatiske tests i løsningen: hvad der er testet, hvordan testene køres, og hvad der ikke er dækket.

Alle .NET-tests bruger kun xUnit og Moq. Frontendens tests bruger Vitest og Testing Library. Unit testene bruger hverken Postgres, Service Bus eller Azure. Integrationstestene i portal-backenden kører mod en lokal Postgres (se [Integrationstests mod databasen](#integrationstests-mod-databasen)).

| Testprojekt | Tester | Antal tests |
|---|---|---|
| `src/PortalBackend/PortalBackend.Tests` | Portal-backenden: 156 unit tests (flow, ordrer, step-orkestrering, timeout, gensendelse og API-fejl) og 64 integrationstests mod databasen | 220 |
| `src/apim-service/apim-service-tests` | APIM-workeren: subscriptions og secrets | 99 |
| `src/key-vault-service/key-vault-service-tests` | Key Vault-workeren: partner-secret og tags | 46 |
| `src/portal-frontend/testing` | Frontendens hooks (Vitest og Testing Library) | 30 |

Antallet tæller hver kombination af input i en `[Theory]` for sig, sådan som `dotnet test` gør.

## Sådan køres testene

Alle tests på én gang:

```powershell
dotnet test apim-integration-selfservice.sln -c Release
```

Kun ét projekt:

```powershell
dotnet test src/PortalBackend/PortalBackend.Tests -c Release
```

Brug `-c Release`, når PortalWebApi kører lokalt. Den kørende API låser Debug-DLL'erne, så et Debug-build fejler.

Kun unit testene (kræver ikke Postgres):

```powershell
dotnet test src/PortalBackend/PortalBackend.Tests -c Release --filter "Category!=Integration"
```

Kun integrationstestene:

```powershell
dotnet test src/PortalBackend/PortalBackend.Tests -c Release --filter "Category=Integration"
```

## Portal-backenden

Projekt: `src/PortalBackend/PortalBackend.Tests`

- `UnitTests/` indeholder unit testene.
- `IntegrationTests/` indeholder testene mod databasen, beskrevet i [Integrationstests mod databasen](#integrationstests-mod-databasen).
- `TestData/` indeholder fælles testhjælp:
  - `TestFlows`: et lille 3PL-flow i hukommelsen. Det bruger de rigtige id'er for partnernavn, PartnerID og miljøer og har både forgrening og et URL-spørgsmål.
  - `TestOrders`: en 3PL-ordre med de tre steps (apim, entra-id, key-vault) i en valgt status, plus JSON til step-resultater.
  - `OrderServiceHarness`: en rigtig `OrderService` og `FlowService` bygget på mockede repositories. Den tæller, hvor mange gange der gemmes, og kan få et bestemt save til at fejle.
  - `PublisherSpy`: en `IOrderMessagePublisher`, der husker, hvad der blev sendt, og kan fås til at fejle.

Der er ingen ændringer i produktionskoden for testenes skyld. `AnswerValidator` og `StatusTransitions` er `internal` og testes gennem `FlowService` og `OrderService`.

| Testklasse | Hvad den dækker |
|---|---|
| `FlowServiceTests` | Første og næste spørgsmål og forgrening. Ugyldige svar giver en fejl på det rigtige spørgsmål: ukendt spørgsmål, svar uden for stien, tom tekst, URL uden https, forkert option, for mange svar, dubletter, cyklus og manglende startspørgsmål. Trimning af tekst. Partnernavnets maksimale længde. Mapping af miljøer. Partner-konfiguration fra ordrens svar. |
| `PartnerTagMapperTests` | Tags til Key Vault: OAuth med client credentials, ROPC, basic og pull-partner. `-` for spørgsmål der ikke blev stillet. Faste tags. PartnerID. |
| `OrderResultMapperTests` | Resultater vises kun for færdige ordrer og grupperes per miljø med læsbare navne. Ugyldig JSON springes over. Entra ID-resultatet vises ikke. |
| `OrderServiceCreateTests` | Oprettelse af ordren: tre steps i rækkefølge, `CreateSubscription` med de valgte miljøer og `OrderCreatedAt`, gem før afsendelse, første step og ordren sat til InProgress. Ugyldige ordrer afvises, uden at noget gemmes eller sendes. Fejler afsendelsen eller markeringen af første step, får partneren alligevel sin ordre, og ordren bliver i Received. Fejler gemningen, sendes intet. Annullering kastes videre. |
| `OrderServiceStepUpdateTests` | Svar fra workers: næste step starter, ordren bliver færdig eller fejler. Svar fra en hurtig worker. Gensendte beskeder giver samme resultat uden at gemme igen. En sen fejl eller succes efter en timeout ignoreres. Ugyldige overgange. Ukendt ordre eller step. |
| `OrderServiceTimeoutTests` | Timeout: det aktuelle step og ordren fejles med `TIMEOUT`. Færdige ordrer og nyligt opdaterede steps lades være. En concurrency-konflikt betyder, at workeren nåede at svare først. Læsning af gemte step-resultater. |
| `OrderServiceStatusTests` | Ordreoversigten: navne på steps, status, fejltekster og resultater. |
| `OrderUpdatedHandlerTests` | Handleren og dens strategier: dispatch til Entra ID og Key Vault med data fra tidligere steps og svarene, `OrderCompleted`, `OrderFailed`, faste MessageIds og at en fejl ved afsendelse kastes videre, så beskeden leveres igen. |
| `OrderServiceDispatchTests` | Gensendelse af første kommando for en ordre, der blev gemt, men aldrig startet: `CreateSubscription` bygges fra den gemte ordre (miljøer fra det gemte svar, partner, bestiller, `OrderCreatedAt` og fast MessageId), og ordren og første step sættes til InProgress. Ordrer der er startet, færdige eller ukendte, lades være. En fejl ved afsendelse kastes, og ordren forbliver Received. |
| `OrderDispatchRetryServiceTests` | Den rigtige baggrundsservice med et interval på få millisekunder: en ikke-startet ordre sendes og startes, kun ordrer ældre end `RetryAfter` hentes, en fejl for én ordre stopper ikke den næste, et fejlet tjek prøves igen, og intet sendes, når der intet er at gøre. |
| `StepTimeoutWatchdogTests` | Den rigtige watchdog med en timeout på få millisekunder: ordrer der er gået i stå, fejles og meldes. En fejl ved afsendelse stopper ikke næste ordre. Et fejlet tjek prøves igen ved næste tick. Testene venter med en grænse på 5 sekunder, så en langsom maskine ikke giver ustabile tests. |
| `ExceptionHandlingMiddlewareTests` | HTTP-statuskoder: 400 for ugyldigt input (med `questionId` ved fejl i et svar), 404, 422 og 500. En uventet fejl viser ikke sin egen tekst. |
| `IntegrationServiceTests` | Startsiden viser kun integrationstyper, der kan bestilles. |
| `OrderStepCatalogTests` | Navne og beskrivelser på steps, og fallback for et ukendt step. |

Testprojektet refererer `Microsoft.EntityFrameworkCore.Relational` 10.0.13, så det bruger samme EF Core-version som PortalWebApi.

## Integrationstests mod databasen

Mappe: `src/PortalBackend/PortalBackend.Tests/IntegrationTests`. Alle klasser har `[Trait("Category", "Integration")]`.

### Krav

En Postgres, som testene må oprette og droppe tabeller i. Som standard bruges den lokale dev-database fra `appsettings.Development.json` (`localhost:5432/apim_selfservice`). En anden database vælges med miljøvariablen `PORTAL_TEST_DB`:

```powershell
$env:PORTAL_TEST_DB = "Host=localhost;Port=5432;Database=apim_selfservice;Username=postgres;Password=1234"
```

Kører Postgres ikke, fejler integrationstestene med en besked om det. Unit testene kan stadig køres alene med filteret ovenfor.

### Testtabellerne

`Infrastructure/DatabaseFixture` opretter tabellerne ved start af testkørslen og dropper dem igen bagefter.

- **UUID i navnene:** hver kørsel får en ny UUID, og alle tabeller, enum-typer og unikke indekser får den som suffix, for eksempel `orders_3f2a9c…`, `order_step_3f2a9c…` og `order_status_3f2a9c…`. De rigtige tabeller (`orders` osv.) bliver aldrig rørt.
- **Håndskrevet DDL:** tabellerne oprettes med SQL, der er skrevet i hånden i `CreateSchemaSql()`. Den følger migrationerne: kolonner, typer, længder, fremmednøgler, delete-regler og de to unikke indekser. Når en entity-konfiguration eller migration ændres, skal SQL'en rettes tilsvarende.
- **Oprydning:** efter kørslen droppes alle tabeller og typer med `DROP TABLE … CASCADE` og `DROP TYPE`.
- **Rester fra en kørsel der gik ned:** alle testtabeller og -typer får en kommentar (`portal-backend-integration-test <tidspunkt>`). Ved næste start droppes de, hvis de er over en time gamle. Kun objekter med den kommentar bliver rørt.
- **Rene data per test:** før hver test tømmes tabellerne med `TRUNCATE`, og de rigtige seed-data indlæses med `DatabaseSeeder.SeedAsync`. Testene deler tabeller og kører derfor efter hinanden i samme xUnit-collection.

`Infrastructure/TestAppDbContext` er den rigtige `AppDbContext` med suffixet på tabelnavnene og enum-typerne. `DatabaseFixture.CreateServices` bruger portalens egne registreringer (`AddDatabase`) og skifter kun contexten ud. Repositories og `UnitOfWork` er derfor de rigtige. Hvert scope svarer til ét request eller én besked i portalen.

### Testklasser

| Testklasse | Hvad den dækker |
|---|---|
| `SeedDataTests` | Seed-dataene kan indlæses uden at bryde constraints, og en ekstra kørsel giver ingen dubletter. Alle `QuestionIds` og typer, der kan bestilles, findes. Alle spørgsmål kan nås. Miljø-options kendes af koden. Komplette 3PL-svar (pull, og push med OAuth) godkendes af det rigtige flow og giver de rigtige tags. |
| `IntegrationTypeRepositoryTests` | Hentning af typer, spørgsmål i rækkefølge med options og transitions, startspørgsmål, enums og tekstformat, ukendte id'er og `QuestionRepository`. |
| `OrderRepositoryTests` | En ordre gemmes og læses uændret (enums, tidspunkter, jsonb og fejltekster). Enum-labels i databasen. Tracking og no-tracking. Ordrer per bruger, nyeste først. Ordrer der er gået i stå, til timeouten. Ordrer hvis første kommando aldrig blev sendt, til gensendelsen. Læsning af ordre med type, svar og steps. |
| `ConstraintTests` | Kun ét startspørgsmål per type og én default-transition per spørgsmål. En type med ordrer kan ikke slettes. Sletning af en ordre sletter svar og steps. Ukendt type og for langt partnernavn afvises. |
| `ConcurrencyTests` | To samtidige ændringer af status på en ordre eller et step: den anden giver `ConcurrencyConflictException`. Ændringer af forskellige steps går begge igennem. |
| `OrderFlowDatabaseTests` | Hele ordreflowet på databasen med `OrderService`, `OrderUpdatedHandler` og strategierne, kun med Service Bus udskiftet: oprettelse, alle tre steps, fejl, gensendte beskeder, timeout, og kapløbet mellem watchdog og worker, hvor workeren vinder. Service Bus nede ved oprettelse: ordren gemmes som Received og startes senere af gensendelsen, og en startet ordre sendes ikke igen. |

## Frontenden

Fil: `src/portal-frontend/testing/hooks.test.tsx`. Kun hooks testes. Al logik i UI'et ligger i dem, og komponenterne viser bare deres tilstand.

```powershell
cd src/portal-frontend
npm test
```

Opsætningen ligger i `vite.config.ts` (`test`-blokken): jsdom som miljø, Vitests globals og kun filer i `testing/`. Testene er ikke med i `tsconfig.app.json`, så `npm run build` påvirkes ikke.

`apiService` mockes med `vi.mock`. Klassen `ApiRequestError` holdes ægte, fordi `useQuestionFlow` tjekker fejl med `instanceof`. Testene bruger `renderHook`, `act` og `waitFor` fra `@testing-library/react`. Polling testes med Vitests fake timers.

| Hook | Hvad testene dækker |
|---|---|
| `useIntegrations` | Henter integrationer ved mount, er tom før svaret kommer, og viser fejlbeskeden. |
| `useOrderStatus` | Henter ordrer for brugeren, henter intet uden bruger, viser fejl, og `reload` henter igen og rydder fejlen. Poller hvert 3. sekund, mens en ordre er Received eller InProgress. Stopper, når ordren er færdig, og ved unmount. |
| `useQuestionFlow` | Start, tekst- og valgsvar (ét svar per valgt option, labels samlet), komplet flow, almindelige fejl og fejl på ét svar (`fieldError`), redigering hvor tidligere svar genbruges og der stoppes ved et nyt spørgsmål, nulstilling og bestilling. Bestillingen dækker beskyttelsen mod dobbeltklik, fejl, et nyt forsøg efter en fejl, og at et nyt flow nulstiller ordren. |

## APIM-workeren

Projekt: `src/apim-service/apim-service-tests`, klassen `SubscriptionHandlerTests`.

Den dækker:
- Oprettelse af subscriptions og navngivning (`3PL-PartnerName`).
- Tags på APIM-key-secret'en.
- Manglende konfiguration.
- En subscription der allerede findes: den afvises med `ALREADY_EXISTS`, medmindre den er oprettet af samme ordre. Det afgøres ved at sammenligne med ordrens tidspunkt.
- Gensendte beskeder.
- Permanente og midlertidige fejl.
- Rollback.
- Annullering.
- Fejl ved afsendelse.

## Key Vault-workeren

Projekt: `src/key-vault-service/key-vault-service-tests`, klassen `KeyVaultHandlerTests`.

Den dækker:
- Oprettelse og tagging af partner-secret'en, inklusive content type og SystemID.
- Manglende konfiguration.
- En partner-secret der allerede findes: den afvises med `ALREADY_EXISTS`, medmindre den er oprettet efter ordren (med 5 minutters tolerance for uret), og intet ændres.
- Permanente og midlertidige fejl.
- Rollback.
- Annullering.
- Fejl ved afsendelse.

## Ikke dækket

| Område | Hvorfor |
|---|---|
| Selve migrationerne | Integrationstestene bruger håndskrevet DDL og kører ikke migrationerne. Forskelle mellem de to opdages ikke automatisk. |
| `OrderUpdatedConsumer` og `ServiceBusPublisher` | Afhænger direkte af Service Bus-klienten. |
| Controllere | De kalder kun servicen videre. Statuskoderne testes i middlewaren. |
| `KeyVaultClient` og `AzureManagementClient` | Taler direkte med Azure. Workerne testes mod mocks af dem. |
| Entra ID-workeren og notification-workeren | Har ingen tests endnu. |
| Frontendens komponenter og `apiService` | Kun hooks er testet. Komponenterne har ingen egen logik ud over visning, og `apiService` er mocket i testene. |

## Gensendelse når Service Bus fejler ved oprettelse

Ordren gemmes, før første kommando sendes. Fejler afsendelsen, får partneren alligevel sin ordre, og ordren bliver i Received. `OrderDispatchRetryService` finder hvert minut ordrer, der er ældre end `RetryAfter` (1 minut), stadig er Received og ikke har et startet step, og sender første kommando igen. Indstillingerne ligger i `DispatchRetry` i `appsettings.json`.

Testet i `OrderServiceCreateTests`, `OrderServiceDispatchTests`, `OrderDispatchRetryServiceTests`, `OrderRepositoryTests` og `OrderFlowDatabaseTests`.

Ikke testet: et smalt kapløb, hvor watchdogen fejler en Received-ordre efter 15 minutter, samtidig med at gensendelsen sender dens kommando. Sker det, går ordren til Failed, og workerens senere svar ignoreres. Det kræver, at Service Bus har været nede i 15 minutter.
