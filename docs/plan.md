# Plan för Redovisaren

Status: **godkänd 9.12.2026**, med ägarens ändringar samma dag (WPF i stället för Avalonia, ingen molntjänst, inga egna måldatum för faserna). Ordningen för resten av fas 1 godkänd 18.12.2026, se fas 1. Fakturering flyttad från fas 3 till nu 21.12.2026, se fas 1.

## Mål

Ett eget, enkelt bokföringsprogram som ersätter Briox för bolagets bokföring, med start från räkenskapsperioden 2026. Programmet täcker bara bolagets egna behov: ett ensamägt åländskt aktiebolag med årsmoms, ingen lön, få transaktioner och de flesta kostnader betalda privat av ägaren. Inget i bygget får ändå hindra att programmet säljs till andra senare.

Datum som styr planen (se `docs/regler.md`):

| Vad | Senast |
|---|---|
| Moms för 2026 deklarerad och betald | 1.3.2027 |
| Skattedeklaration för 2026, med bokslutsuppgifter | 30.4.2027 |
| Bokslutet för 2026 registrerat hos PRH | 31.8.2027 |

## Så här ska det fungera i vardagen

1. **Kvitto:** kvitton hamnar i programmets **Inkorg** på två sätt, utan molntjänst:
   - **Från mobilen:** programmet visar en QR-kod. Du skannar den med mobilkameran, tar ett foto av kvittot och bilden hamnar direkt i inkorgen. Det går via ditt eget wifi till programmet på datorn, utan app och utan konto. Datorn och programmet behöver vara igång.
   - **PDF-kvitton** (de flesta IT-tjänster skickar sådana per e-post): dra och släpp filen i programmet.
2. **Bokföra:** du öppnar kvittot i inkorgen och fyller i datum, belopp, vad det gäller och om det är betalt av bolaget eller av dig privat. Programmet föreslår konto och moms. Kvittot sparas ihop med verifikationen.
3. **Månadsavgifter:** mallar för det som återkommer (Office, mejl, IT-leverantörer, Nordeas kontoavgift, kontorshyran). En mall fyller i verifikatet, och du lägger till datum och kvitto, eftersom varje verifikat ska ha sitt underlag (planen sade först att de bokförs med ett klick).
4. **loca.ax:** en gång i månaden bokför du provisionerna och Stripes avgifter från Stripes månadsrapport med två mallar, en för provisionerna och en för avgifterna, med samma rapport som underlag. Stripe sköter själva hyrespengarna, så de syns inte i bolagets bokföring.
5. **Året slut:** momsrapporten visar exakt de belopp som ska in i varje fält i MinSkatt. Sedan bokslut och underlag till skattedeklarationen.

## Tekniska val

- **Ett riktigt Windows-program i C# (.NET 10, LTS-version med stöd till november 2028) med WPF, Microsofts eget ramverk för Windows-program.**
  - C# har en exakt decimaltyp för pengar, och det finns mogna bibliotek för databas, tabeller och PDF.
  - Visual Studio Community är gratis för enskilda utvecklare, även för program som säljs, och för små företag med upp till fem användare. Formulärdesignern för WPF ingår.
  - Avalonia valdes bort: ramverket är gratis, men Avalonias tillägg för Visual Studio kostar sedan april 2026 299 € per år för kommersiellt bruk. Priset för WPF är att programmet bara går på Windows. Vill du sälja till Mac-användare senare behöver fönstren skrivas om, men inte bokföringslogiken.
  - All bokföringslogik ligger i egna projekt utan WPF, så att den kan testas var som helst. Skärmbilder av fönstren tas automatiskt på en Windows-maskin på GitHub, så att jag ser resultatet medan du provar programmet på din dator.
  - Rust är också ett bra val men går långsammare för formulär, tabeller och rapporter. C++ ger mycket extra arbete utan vinst.
- **Data:** en SQLite-fil per bolag ("bokföringsfilen"), med kvittona inuti. Bilder och PDF:er är redan komprimerade, så de sparas som de är. En enda fil gör backup enkel. Filen har ett versionsnummer. När en nyare version av programmet behöver mer i filen, som mallarna, uppgraderar den filen när filen öppnas, och en äldre version av programmet vägrar sedan att öppna den i stället för att läsa den fel. En backupkopia som bara läses lämnas som den är.
- **Backup:** programmet kopierar automatiskt bokföringsfilen till en mapp du väljer (till exempel ett USB-minne, en extern disk eller en annan dator i nätverket) när du stänger filen eller programmet, och sparar de senaste 30 kopiorna. Kopian görs bara om något har ändrats sedan förra backupen, och den läses tillbaka och kontrolleras. Medan kopian görs står det "Tar backup…" i fönstret, eftersom filen måste vara öppen tills kopian är klar och ett fel ska kunna visas innan programmet stängs (planen sade först att kopian görs i bakgrunden). Ingen molntjänst behövs. Överst i fönstret påminner programmet när det senast ändrade inte finns i någon kopia. Återställning görs från startsidan och sparar kopian som en ny bokföringsfil. Vid årets slut gör programmet dessutom en arkivexport (PDF, CSV och kvittofiler) som går att läsa utan programmet, för lagens krav på 6 och 10 års arkivering.
- **Kod:** i ett privat GitHub-repo som jag skapar, och som du hämtar till `c:\projects\redovisaren` med git. Bokföringsdata hamnar aldrig i repot.
- **Språk:** kod och commitar på engelska. All text i programmet på svenska, samlad på ett ställe så att finska kan läggas till om du säljer.
- **Leverans:** först en körbar fil. Installationsprogram och kodsignering först om programmet ska säljas.

## Bokföringsmodell

Inget som gäller just ditt bolag är hårdkodat. Konton, mallar, motkonton (till exempel om något läggs på skulden till dig eller betalas från banken) och momskoder är inställningar som du kan ändra, och på varje verifikation kan du välja annorlunda. Exemplen nedan är bara hur det ser ut i dag.

- **Kontoplan:** samma kontonummer som i Briox, men bara de konton du faktiskt använder. Varje konto kopplas till en rad i resultat- och balansräkningen.
- **Verifikationer:** ett utkast kan ändras fritt. En bokförd verifikation kan inte ändras, och fel rättas med en rättelseverifikation. Numren löper utan luckor. En avslutad period låses.
- **Betalt privat:** en kostnad som du betalar privat bokförs mot bolagets skuld till dig. Pengar du för över från ditt privata konto till Nordea ökar samma skuld, och i dag läggs även kontorshyran där i stället för att betalas ut. Programmet visar alltid hur mycket bolaget är skyldigt dig.
- **Stripe:** ett eget konto för pengarna som ligger hos Stripe. Provisionerna bokförs som försäljning och Stripes avgifter (bland annat 2 € per aktivt användarkonto och månad) som kostnader.
- **Bilen:** eftersom bilen är din privata bokförs inga bensinkvitton. I stället får bolaget betala skattefri kilometerersättning för arbetsresor du gör för bolaget (inte resor mellan hemmet och kontoret), även om du inte får lön. Ersättningen grundar sig på en reseräkning och läggs till bolagets skuld till dig. Den måste anmälas till inkomstregistret.
- **Momskoder** (satserna lagras med giltighetsdatum):
  - Inhemskt köp 25,5 %, 13,5 % eller 10 %
  - Utländsk tjänst utan finsk moms (omvänd momsskyldighet, 25,5 %, samma för EU och länder utanför EU eftersom bolaget är åländskt)
  - Ingen moms (till exempel bankavgifter och hyra för arbetsrum i bostaden)
  - Försäljning 25,5 %
- **Rapporter:** dagbok (alla verifikationer i datumordning) och huvudbok (samma verifikationer sorterade per konto), som båda är lagkrav, samt resultaträkning, balansräkning och momsrapport.

## Faser

Vi bygger så fort det går. Faserna har inga egna måldatum, bara de lagstadgade datumen i tabellen ovan.

### Fas 1: Bokföring och moms (behövs före 1.3.2027)

- Bolag, räkenskapsperiod 2026 och kontoplan
- Ingående balanser 1.1.2026, inskrivna för hand från bokslutet för 2025
- Verifikationer med momskoder, bifogade kvitton och mallar (månadsavgifter, kontorshyra, Stripe)
- Inkorg: kvitton från mobilen via QR-kod, och PDF-kvitton med dra och släpp
- Dagbok, huvudbok, resultaträkning och balansräkning
- Momsrapport för året, med fälten i MinSkatt
- Automatisk backup och återställning

Sedan bokför du 2026 i programmet och deklarerar momsen före 1.3.2027.

Ordningen för resten av fas 1, godkänd 18.12.2026. Steg 1–3 kom från planen "De första fönstren i Redovisaren": bokföringsfilen och kontoplanen, de ingående balanserna och verifikaten. Varje steg blir en pull request som läggs in i programmet först när ägaren har sagt ja.

4. Backup och återställning, så att den riktiga bokföringen är skyddad från det första verifikatet.
5. Dagbok och huvudbok.
6. Momsrapport för året, med fälten i MinSkatt.
7. Mallar för det som återkommer.
8. Inkorg: dra och släpp först, QR-koden sist, eller i fas 3 om papperskvittona är få.
9. Resultaträkning och balansräkning, med raderna i ett mikroföretags bokslut.

Efter steg 9 går jag igenom hela koden och fönstrens layout: upprepad kod, kod som bör delas eller brytas ut till egna filer, hur filerna är ordnade och hur fönstren ser ut. Det som hittas rättas.

Efter genomgången frågar programmet innan ändringar som inte sparats försvinner: när en annan del väljs, när filen stängs och när programmet stängs. Ägaren valde det 19.12.2026, som ett eget steg.

Sedan kommer fakturering, som var i fas 3. Ägaren behövde fakturera en kund och godkände planen för det 21.12.2026: fakturor för tjänster som säljs i Finland, Åland medräknat, med moms enligt den allmänna skattesatsen, som PDF på en sida, med en nummerserie som fortsätter från fakturorna före programmet. Försäljningen bokförs mot kundfordringarna på leveransdagen, med fakturan som underlag. Kundens betalning bokförs som ett vanligt verifikat.

**Reservplan:** om fas 1 inte är klar och provad i god tid före 1.3.2027 räknar vi ut momsen för 2026 i Briox eller för hand, så att datumet hålls. Vi bestämmer oss senast 15.2.2027.

### Fas 2: Bokslut och skatt (behövs före 30.4.2027)

- Import från Briox: saldon för 2025 som jämförelsetal i bokslutet, och 2025 års verifikationer om exporten tillåter det (formatet avgörs när Briox är återaktiverat)
- Låsning av räkenskapsperiod
- Nästa räkenskapsperiod (2027), med ingående balanser från 2026. Programmet visar i dag bara den nyaste räkenskapsperioden, så rapporterna, och särskilt momsrapporten, måste då kunna visa en tidigare period: momsen för 2026 deklareras senast 1.3.2027, och verifikat för 2027 kan vara bokförda före det.
- Bokslut för mikroföretag som PDF: resultaträkning och balansräkning med jämförelsetal, noter och balansspecifikationer
- Hjälpblad med siffrorna till skattedeklarationen
- Reseräkning med kilometerersättning, och en påminnelse om anmälan till inkomstregistret (2026 års arbetsresor tas med i bokslutet)
- Import av kontoutdrag från Nordea
- Arkivexport

### Fas 3: Bekvämlighet (i den här ordningen, och gärna tidigare om det hinns)

- Automatisk avläsning av kvitton: text direkt ur PDF:er, och för foton den gratis textigenkänning som finns inbyggd i Windows. Programmet föreslår datum, belopp och moms, och du godkänner.
- Kvitton per e-post: du mejlar kvittot till dig själv och programmet hämtar det, så att det fungerar även när datorn är avstängd
- Import av Stripes rapporter
- Mer fakturering: kreditfakturor, fakturor till andra länder och fakturor på flera sidor (fakturor för tjänster i Finland finns sedan 21.12.2026, se fas 1)
- Finska, licenshantering och installationsprogram, om programmet ska säljas

## Så här arbetar vi

- Jag bygger i små steg, en sak i taget, med tester för bokföringslogiken. Varje steg blir en pull request som du kan läsa och prova.
- Du provar programmet på din dator. Jag kör tester och tar skärmbilder automatiskt på GitHub.
- Reglerna i `CLAUDE.md` gäller, och lag- och skatteregler förs in i `docs/regler.md` med källa innan de kodas.

## Kvar att göra utanför programmet

- **Briox:** exportera hela arkivet (alla år, med verifikationer och kvitton) innan abonnemanget avslutas, eftersom materialet ska sparas i 6 respektive 10 år. Vilka exportformat Briox har ser vi när kontot är återaktiverat (efter 15.12).
- **Kilometerersättningens belopp** för 2026 och hur anmälan till inkomstregistret görs när ersättningen läggs till skulden i stället för att betalas ut kontrolleras innan reseräkningen byggs.
