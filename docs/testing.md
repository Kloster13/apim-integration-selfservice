# Testoversigt

Oversigt over de automatiske tests i løsningen: hvad der er testet, hvordan testene køres, og hvad der ikke er dækket.

Alle .NET-tests bruger kun xUnit og Moq. Frontendens tests bruger Vitest og Testing Library. Unit testene bruger hverken Postgres, Service Bus eller Azure. Integrationstestene i portal-backenden kører mod en lokal Postgres (se [Integrationstests mod databasen](#integrationstests-mod-databasen)). Integrationstestene over Service Bus kører mod den lokale Service Bus-emulator og, for portalens del, Postgres (se [Integrationstests over Service Bus](#integrationstests-over-service-bus)).

| Testprojekt | Tester | Antal tests |
|---|---|---|
| `src/PortalBackend/PortalBackend.Tests` | Portal-backenden: 156 unit tests (flow, ordrer, step-orkestrering, timeout, gensendelse og API-fejl) og 64 integrationstests mod databasen | 220 |
| `src/apim-service/apim-service-tests` | APIM-workeren: subscriptions og secrets | 99 |
| `src/key-vault-service/key-vault-service-tests` | Key Vault-workeren: partner-secret og tags | 46 |
| `src/ServiceBus.IntegrationTests` | Service Bus-grænsen: routing, workernes og portalens consumers, settlement, gensendelse, dead-letter og konfiguration | 43 |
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

## Integrationstests over Service Bus

Projekt: `src/ServiceBus.IntegrationTests`. Alle klasser har `[Trait("Category", "ServiceBusIntegration")]`.

Testene kører de rigtige consumers, handlers og `ServiceBusPublisher` i processen mod Service Bus-emulatoren. Kun Azure-klienterne (`IAzureManagementClient` og de to `IKeyVaultClient`) er mocket, så der kaldes aldrig rigtig Azure. De bruger de faste entiteter i `servicebus-config.json` og ikke administrationsklienten.

### Krav og kørsel

Start emulatoren (og dens SQL Server) fra repositoryets rod, og Postgres til portaltestene:

```powershell
docker compose up -d
```

Kør testene:

```powershell
dotnet test src/ServiceBus.IntegrationTests -c Release --filter "Category=ServiceBusIntegration"
```

- Emulatorens connection string er den fra projekternes `appsettings.json`. En anden vælges med miljøvariablen `SERVICEBUS_TEST_CONNECTION`. Postgres vælges som i databasetestene med `PORTAL_TEST_DB`.
- **Spring over:** kører emulatoren ikke, springes testene over med en besked om hvorfor, i stedet for at fejle. Det samme gælder portaltestene, når Postgres ikke kører. Tjekket sker én gang per kørsel: et peek på `sbts-portal-service` (beviser at emulatoren er klar og har indlæst entiteterne) og en forbindelse til Postgres. `ConfigurationConsistencyTests` kræver ingen af dem og kører altid. Bemærk at databasetestene i `PortalBackend.Tests` stadig fejler (og ikke springes over), når Postgres ikke kører.
- Emulatoren tager lidt tid om at starte. Kører testene, før den er klar, springes de over.

### Isolation

- **Én ad gangen:** alle emulatortests ligger i xUnit-collectionen `ServiceBus` med `DisableParallelization = true`, så de kører efter hinanden og efter alle andre tests i projektet. De ligger alle i ét projekt, fordi `dotnet test` på hele løsningen kører testprojekter parallelt.
- **Tømning før hver test:** alle fem subscriptions og deres dead-letter-køer tømmes (receive-and-delete), før hver test starter.
- **Unikt OrderId:** hver test bruger sit eget OrderId og ser kun på beskeder med det (i body, eller i MessageId for bodies der ikke er JSON). Rester fra en tidligere kørsel kan derfor ikke forveksles med testens egne.
- **Begrænsede ventetider:** en forventet besked ventes på i højst 20 sekunder (60 ved fem leveringer). At en besked ikke kommer, konkluderes efter 2 sekunders lytning. Der er ingen ubegrænsede løkker, og ingen test venter på at en lock på 2 minutter udløber.
- **Settlement:** værten stoppes, før det tjekkes, om en besked er completed. `StopProcessingAsync` venter på beskeden, som er i gang, så et peek kan ikke se en besked, der stadig er låst.
- **Genstart:** testene forudsætter ikke en frisk emulator. En besked, som en vært holdt låst, da en kørsel blev afbrudt, kommer først frem igen efter 2 minutter. Den bliver ignoreret af testene (andet OrderId), men en worker i en senere test kan nå at behandle den. Opfører emulatoren sig mærkeligt efter mange kørsler, så genstart den med `docker compose restart servicebus-emulator`.

### Værterne

`Infrastructure/TestHosts` bygger hver worker og portalen som en vært i processen med `Host.CreateApplicationBuilder` uden appsettings, user secrets og miljøvariabler. Konfigurationen ligger i hukommelsen og har samme form som projektets `appsettings.json`. Registreringerne er de samme som i projektets `Program.cs`, kun med Azure-klienterne skiftet ud, og for portalen med `AppDbContext` på testtabellerne. **Når en `Program.cs` ændres, skal `TestHosts` rettes tilsvarende.** Der er ingen ændringer i produktionskoden for testenes skyld.

Portalens vært har kun databasen, services, `OrderUpdatedHandler` og `OrderUpdatedConsumer`. `StepTimeoutWatchdog` og `OrderDispatchRetryService` registreres ikke, så intet andet ændrer ordrerne under en test.

Portaltestene genbruger `DatabaseFixture`, `TestAppDbContext`, `DbOrders` og testdataene fra `PortalBackend.Tests`. Filerne er linket ind i projektet (`<Compile Include="…" Link="…" />`), så den håndskrevne DDL kun findes ét sted. Testtabellerne oprettes først, når en portaltest kører.

`Infrastructure/LogCapture` gemmer værternes logs med deres strukturerede værdier og skriver dem til testens output. Testene læser derfra, hvilken `DeliveryCount` Service Bus gav ved hvert nyt forsøg.

### Testklasser

| Testklasse | Hvad den dækker |
|---|---|
| `RoutingTests` | Hver af de syv event types sendt med den rigtige `ServiceBusPublisher` lander på sin egen subscription og ingen andre, med `MessageId`, content type og `EventType` som eneste application property. En ukendt eller manglende `EventType` lander ingen steder. |
| `WorkerRoundTripTests` | APIM (to miljøer), Key Vault og Entra ID: en kommando på topic'en giver præcis én `StepCompleted` på `sbts-portal-service` med rigtig `ServiceName`, `OrderId` og et resultat per miljø, og kommandoen er completed (hverken tilbage på subscriptionen eller i dead-letter-køen). |
| `FailureTests` | Midlertidig fejl (503) ved hver levering: beskeden abandones og leveres igen med stigende `DeliveryCount` (1–4), hver levering ruller tilbage, og 5. levering giver `StepFailed` med `TEMPORARY_FAILURE` og den faste tekst. Midlertidig fejl kun første gang: præcis én `StepCompleted` og ingen `StepFailed`. Permanent fejl (subscription fra før ordren): straks `StepFailed` med `ALREADY_EXISTS`, ingen ny levering og intet slettet. Ulæselig body til hver worker ender i dens dead-letter-kø (se nedenfor). |
| `DuplicateDeliveryTests` | Samme `CreateSubscription` to gange: subscriptionen oprettes én gang, nøglen gemmes begge gange, og begge leveringer svarer `StepCompleted`. |
| `PortalRoundTripTests` | APIM `StepCompleted` gemmes på steppet, Entra ID-steppet startes, og `CreateEntraIdAccess` lander på `sbts-entra-id-service` med fast MessageId. Sidste steps `StepCompleted` gør ordren Completed og sender `OrderCompleted` til `sbts-notification-service`. Samme svar to gange er en replay (`OrderService.Replay`): intet gemmes igen, og den samme `CreateEntraIdAccess` (samme MessageId og body) sendes igen, så Entra ID-subscriptionen får den to gange, fordi duplicate detection er slået fra. Et gentaget svar efter ordren er gået videre ignoreres og completes. Et svar for en ukendt ordre forsøges fem gange og dead-letteres. |
| `ConfigurationConsistencyTests` | Uden emulator: APIM- og Key Vault-workerens `MaxDeliveryCount` (fra `appsettings.json`, ellers standardværdien) svarer til subscriptionens i `servicebus-config.json`. Hver consumers subscription og topic findes i emulatorens konfiguration, og alle subscriptions, et projekt nævner, findes. Hver event type filtreres til præcis én subscription, og alle filtre er correlation-filtre på `EventType`. Alle subscriptions har `MaxDeliveryCount` 5 og en lock på 2 minutter, og duplicate detection er slået fra. |

### Sådan opfører koden sig, testet som den er

- **Ulæselig body:** en body med JSON `null` dead-letteres straks af APIM-, Key Vault- og notification-workeren med årsagen `InvalidPayload`. Tekst, der ikke er JSON, får `ToObjectFromJson` til at kaste i alle workers. Processoren abandoner så beskeden, og efter 5. levering dead-letterer Service Bus den med årsagen `MaxDeliveryCountExceeded`. Entra ID-workeren kaster også ved `null` og ender derfor også med `MaxDeliveryCountExceeded`.
- **Portalens consumer** dead-letterer aldrig selv. En fejl (ukendt ordre, ulæselig body, databasefejl) giver fem leveringer og derefter dead-letter.
- **Beskedformat:** `ServiceBusPublisher` bruger `BinaryData.FromObjectAsJson` uden options, så selve beskeden har PascalCase-navne (`OrderId`). Kun step-resultatet (`Result`) er camelCase, fordi workerne serialiserer det med web-standarderne.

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
| Controllere | De kalder kun servicen videre. Statuskoderne testes i middlewaren. |
| `KeyVaultClient` og `AzureManagementClient` | Taler direkte med Azure. Workerne testes mod mocks af dem, også i Service Bus-testene. |
| Entra ID-workeren og notification-workeren | Har ingen unit tests. Service Bus-testene dækker Entra ID's svar og begge workers' dead-letter af ulæselige bodies. Notification-workerens konsoludskrift tjekkes ikke. |
| Workernes dead-letter af en ukendt `EventType` | Kan ikke nås: subscription-filtrene sender kun den rigtige `EventType` videre, så en ukendt type når aldrig en worker. `RoutingTests` viser, at den ikke lander nogen steder. |
| Lock, der udløber (2 minutter), og dead-letter ved udløb af TTL (1 time) | For langsomt til automatiske tests. Kun abandon, som leverer igen med det samme, er testet. |
| `MaxDeliveryCount` sat i user secrets eller miljøvariabler | `ConfigurationConsistencyTests` læser kun `appsettings.json` og `appsettings.Development.json`. |
| Om `TestHosts` svarer til `Program.cs` | Registreringerne er skrevet af i testene. Ændres en `Program.cs`, opdages det ikke automatisk. |
| Watchdog og gensendelse over den rigtige Service Bus | Testes med en spy i `PortalBackend.Tests` og er slået fra i Service Bus-testene. |
| Hele ordreflowet i én test over Service Bus | Ikke skrevet endnu (oprettelse, APIM, Entra ID og Key Vault i processen til `OrderCompleted`). Hvert led er testet for sig. |
| Notification-workeren som modtager af `OrderFailed` og `OrderCompleted` | Kun routingen dertil er testet, ikke at workeren completer beskederne. |
| Frontendens komponenter og `apiService` | Kun hooks er testet. Komponenterne har ingen egen logik ud over visning, og `apiService` er mocket i testene. |

## Gensendelse når Service Bus fejler ved oprettelse

Ordren gemmes, før første kommando sendes. Fejler afsendelsen, får partneren alligevel sin ordre, og ordren bliver i Received. `OrderDispatchRetryService` finder hvert minut ordrer, der er ældre end `RetryAfter` (1 minut), stadig er Received og ikke har et startet step, og sender første kommando igen. Indstillingerne ligger i `DispatchRetry` i `appsettings.json`.

Testet i `OrderServiceCreateTests`, `OrderServiceDispatchTests`, `OrderDispatchRetryServiceTests`, `OrderRepositoryTests` og `OrderFlowDatabaseTests`.

Ikke testet: et smalt kapløb, hvor watchdogen fejler en Received-ordre efter 15 minutter, samtidig med at gensendelsen sender dens kommando. Sker det, går ordren til Failed, og workerens senere svar ignoreres. Det kræver, at Service Bus har været nede i 15 minutter.
