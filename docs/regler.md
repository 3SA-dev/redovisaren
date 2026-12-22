# Kontrollerade lag- och skatteregler

Här samlas de regler som programmet bygger på, med källa och datum då de kontrollerades. Enligt CLAUDE.md får ingen regel kodas utan att stå här med källa. Status är antingen **kontrollerad** (läst i officiell källa) eller **att kontrollera** (känd men inte läst i aktuell källa än).

Senast genomgången: 10.12.2026.

## Mervärdesskatt (moms)

### Skattesatser (lagras med giltighetsdatum i programmet)

| Typ | Sats | Gäller | Status |
|---|---|---|---|
| Allmän | 24 % | till 31.8.2024 | kontrollerad |
| Allmän | 25,5 % | från 1.9.2024 | kontrollerad |
| Nedsatt (livsmedel, restaurang och catering, från 2025 även böcker, läkemedel, idrottstjänster, persontransport, inkvartering m.m.) | 14 % | till 31.12.2025 | kontrollerad |
| Nedsatt, samma varor och tjänster | 13,5 % | från 1.1.2026 | kontrollerad |
| Tidningar och tidskrifter | 10 % | gäller | kontrollerad |
| Nollskattesats (t.ex. export utanför EU) | 0 % | gäller | kontrollerad |

Inga ändringar för 2027 nämns på sidan. Källa: [vero.fi, Arvonlisäveroprosentit](https://vero.fi/yritykset-ja-yhteisot/verot-ja-maksut/arvonlisaverotus/arvonlisaveroprosentit/) (uppdaterad 1.1.2026).

### Skatteperiod kalenderår

- Deklaration och betalning senast sista dagen i februari året efter. Infaller dagen på en lördag, söndag eller helgdag flyttas den till nästa vardag. Förlängd tid beviljas inte. Momsen för 2026 ska alltså deklareras och betalas senast **1.3.2027**. **Kontrollerad.** Källa: [vero.fi, Deklarera och betala moms](https://vero.fi/sv/foretag-och-samfund/skatter-och-avgifter/momsbeskattning/deklarera-och-betala-moms/) (uppdaterad 1.1.2026).
- Omsättningsgräns för kalenderår: högst 30 000 euro. **Att kontrollera** i aktuell källa (uppgiften kommer från en äldre deklarationsanvisning).

### Rättelse av fel i momsdeklarationen

- Ett fel rättas med en ersättande deklaration för den skatteperiod som felet gäller. Är felet i en periods moms högst 500 euro får det i stället rättas i deklarationen för nästa period, före den deklarationens förfallodag. Fel ska rättas inom 3 år från utgången av den räkenskapsperiod eller det skatteår som momsen gäller. **Kontrollerad** 16.12.2026. Källa: [vero.fi, Instructions for filing](https://www.vero.fi/en/businesses-and-corporations/taxes-and-charges/vat/when-to-file-and-pay/) (uppdaterad 1.1.2026).
- Därför får ett rättelseverifikat samma datum som verifikatet det rättar, om ägaren inte skriver ett annat. Då hamnar rättelsen i samma skatteperiod som felet.

### Lättnad vid nedre gränsen (alarajahuojennus)

- Avskaffad från 1.1.2025. Gäller inte räkenskapsperioder som börjar 1.1.2025 eller senare. Programmet behöver alltså inte räkna ut den. **Kontrollerad.** Källa: [vero.fi, Alarajahuojennus](https://vero.fi/yritykset-ja-yhteisot/verot-ja-maksut/arvonlisaverotus/alarajahuojennus/) (uppdaterad 15.4.2026).

### Åland: köp av tjänster från utlandet

- Köper ett momsskyldigt åländskt företag en tjänst av en säljare som är etablerad utanför Finland, och tjänsten anses såld i Finland, betalar köparen momsen (omvänd momsskyldighet, MomsL 9 §). Det gäller inte om säljaren har ett fast driftställe i Finland som deltar i försäljningen eller är momsregistrerad i Finland. I praktiken: står det finsk moms på fakturan är det ett vanligt inhemskt köp. **Kontrollerad.**
- Ett företag som bara är etablerat på Åland redovisar **inte** köp av tjänster från EU-länder i EU-fälten ("Inköp av tjänster från andra EU-länder"). Köpen redovisas på samma sätt som köp från länder utanför EU. Företaget får inte heller använda sitt FI-momsnummer mot säljare i andra EU-länder. **Kontrollerad.**
- Köp från länder utanför EU (och alltså även EU-köp för ett åländskt företag): momsen enligt omvänd momsskyldighet redovisas i fältet **Skatt på inhemsk försäljning enligt skattesatserna** och, om köpet är avdragsgillt, samma belopp i **Moms som ska dras av för skatteperioden**. Nettoeffekten blir noll vid full avdragsrätt, men båda beloppen måste deklareras. **Kontrollerad.**
- Ordet: programmet och de här anteckningarna säger *omvänd momsskyldighet*, som Skatteförvaltningens [Handbok för den momsskyldiga](https://www.vero.fi/sv/Detaljerade_skatteanvisningar/anvisningar/335806/handbok-f%C3%B6r-den-momsskyldiga/) (VH/6955/00.01.00/2025, given 1.1.2026) gör. Några äldre sidor, som [Internationell tjänstehandel](https://vero.fi/sv/foretag-och-samfund/skatter-och-avgifter/momsbeskattning/utrikeshandel/internationell-tjanstehandel/) (uppdaterad 26.8.2025), säger *omvänd skattskyldighet* om samma sak. **Kontrollerad** 19.12.2026.

Källor: [anvisning 48654, Den åländska skattegränsen i mervärdesbeskattningen](https://vero.fi/sv/Detaljerade_skatteanvisningar/anvisningar/48654/) (VH/1343/00.01.00/2023, gäller från 26.9.2024, avsnitt 4.2 och 4.4) och [anvisning 48679, Momsbeskattningen av tjänster vid utrikeshandel](https://vero.fi/sv/Detaljerade_skatteanvisningar/anvisningar/48679/) (VH/4150/00.01.00/2021, gäller från 15.11.2021).

### Fälten i momsdeklarationen

Momsdeklarationen i MinSkatt har fem delar, i den här ordningen. Inom parentes står fältets kod i Skatteförvaltningens postbeskrivning. **Kontrollerad** 18.12.2026.

1. **Skatt på inhemsk försäljning enligt skattesatserna**, uppdelad per skattesats: 25,5 % (301, även 24 %), 13,5 % (302, även 14 %) och 10 % (303). Hit hör också momsen på tjänster som köpts från en säljare utanför Finland med omvänd momsskyldighet.
2. **Moms på inköp och import**: Moms på varuinköp från andra EU-länder (305), Moms på inköp av tjänster från andra EU-länder (306), Moms på import av varor från områden utanför EU (304) och Moms på inköp av byggtjänster och metallskrot (318).
3. **Moms som ska dras av**: Moms som ska dras av för skatteperioden (307), det sammanlagda beloppet av de avdragbara momserna, också den moms som betalats på grund av omvänd momsskyldighet.
4. **Moms att betala eller moms som berättigar till återbäring** (308): skatterna i del 1 och 2 minus momsen som ska dras av. Ett negativt belopp berättigar till återbäring. MinSkatt räknar ut beloppet själv.
5. **Försäljningar, inköp och importer**: Omsättning enligt 0-skattesats (309), Varuförsäljningar till andra EU-länder (311), Försäljningar av tjänster till andra EU-länder (312), Varuinköp från andra EU-länder (313), Inköp av tjänster från andra EU-länder (314), Import av varor från områden utanför EU (310), Försäljningar av byggtjänster och metallskrot (319) och Inköp av byggtjänster och metallskrot (320).

Fälten för lättnad vid nedre gränsen (315–317) och för kontantprincipen gäller bara skatteperioder till och med 12/2024.

Källor: [vero.fi, Deklarera och betala moms](https://vero.fi/sv/foretag-och-samfund/skatter-och-avgifter/momsbeskattning/deklarera-och-betala-moms/) (uppdaterad 1.1.2026), för delarna, ordningen och vad som hör till varje fält, och [Skatteförvaltningens postbeskrivning VSRALVKV](https://vero.fi/contentassets/ef5905e0f5b74bcba89aa9ba9c34015d/skatteforvaltningen_postbeskrivning_vsralvkv_290824.pdf) (version 1.10, 27.2.2026), för fältens namn och koder.

### Momskoderna i momsrapporten

| Momskod | Fält |
|---|---|
| Inhemsk försäljning | Utgående moms i fältet för sin skattesats (301–303). |
| Inhemskt köp | Ingående moms i Moms som ska dras av för skatteperioden (307). |
| Tjänst köpt från utlandet | Samma belopp både i fältet för sin skattesats (301–303) och i Moms som ska dras av för skatteperioden (307), enligt avsnittet om Åland ovan. Fälten för inköp av tjänster från andra EU-länder (306 och 314) används inte. |
| Ingen moms | Inget fält. |

Programmet fyller inte i fälten för köp av varor från utlandet, import, försäljning utanför Finland, nollskattesats och byggtjänster, eftersom det inte har momskoder för sådana händelser. Momsrapporten säger det vid varje sådant fält.

### Fakturor

- En faktura ska ha utfärdandedatum, ett löpnummer som identifierar den, säljarens momsnummer, säljarens och köparens namn och adress, mängd och slag av de varor eller tjänster som sålts, leveransdagen, skattegrunden för varje skattesats med à-priset exklusive skatt och eventuella rabatter, skattesatsen och skattebeloppet (MomsL 209 e §). I inhemsk handel räcker FO-numret i stället för momsnumret med FI. Momsnumret behövs mot köpare i andra EU-länder (avsnitt 5.1.3). Särskilda anteckningar, som skattefrihet eller omvänd momsskyldighet, behövs bara för försäljning som programmet inte fakturerar. **Kontrollerad** 21.12.2026.
- Löpnumren ska vara unika och följa varandra. Flera serier får användas. Programmet har en enda serie som fortsätter från räkenskapsperiod till räkenskapsperiod, med början från det första numret i inställningarna. **Kontrollerad** 21.12.2026.
- Skattebeloppet anges med två decimaler och avrundas på fakturans summa, inte rad för rad. Den totala momsen ska alltid synas, och per skattesats rekommenderas. Programmet tar priserna inklusive moms, som på kvittona, och räknar momsen en gång ur fakturans summa med samma avrundning som annars (Rounding). À-priset exklusive moms räknas ur priset inklusive moms och visas avrundat till hela cent. **Kontrollerad** 21.12.2026.
- En förenklad faktura får användas när summan är högst 400 euro, men inte vid omvänd momsskyldighet eller försäljning till andra EU-länder. Programmet gör alltid en fullständig faktura, som duger även för små belopp. **Kontrollerad** 21.12.2026.
- Förfallodag, betalningsvillkor och IBAN är inga krav i momslagen. Programmet skriver ut dem så att kunden kan betala, med fakturanumret som meddelande.

Källa för punkterna ovan: [anvisning 48090, Faktureringskraven vid mervärdesbeskattningen](https://www.vero.fi/sv/Detaljerade_skatteanvisningar/anvisningar/48090/faktureringskraven-vid-mervardesbeskattningen2/) (VH/3634/00.01.00/2023, given 1.9.2023, gäller tills vidare).

- Det är dagen då tjänsten utförs som avgör skattesatsen, och momsen hör till den period då tjänsten utfördes (prestationsprincipen). Därför bokförs fakturans försäljning på leveransdagen, med skattesatsen den dagen. Leveransdagen får inte vara efter fakturadatumet: en faktura i förskott stöds inte. **Kontrollerad** 21.12.2026. Källor: [Skatteförvaltningens meddelande 30.5.2024 om höjningen av den allmänna skattesatsen](https://vero.fi/sv/skatteforvaltningen/nyhetsrummet/pressmeddelanden/2024/den-allm%C3%A4nna-momssatsen-stiger-i-september--tidpunkten-n%C3%A4r-tj%C3%A4nsten-har-utf%C3%B6rts-eller-varan-levererats-till-kunden-fastst%C3%A4ller-skattebeloppet/) och [vero.fi, Små företag kan redovisa moms enligt kontantprincipen](https://vero.fi/sv/foretag-och-samfund/skatter-och-avgifter/momsbeskattning/smaforetag_kan_redovisa_moms_enligt_bet/) (uppdaterad 29.5.2026).
- Ett åländskt företags försäljning av tjänster till ett företag på Åland eller i övriga Finland är inhemsk försäljning med finsk moms (avsnitt 4.1), och så är försäljning av tjänster till privatpersoner, var de än bor (avsnitt 4.3). Försäljning till företag i andra EU-länder beskattas i köparens land, och ett åländskt företag får inte använda sitt FI-nummer där. Programmet fakturerar därför bara tjänster med finsk moms till den allmänna skattesatsen, och formuläret säger att försäljning till företag utomlands och varor över skattegränsen inte stöds. **Kontrollerad** 21.12.2026. Källa: [anvisning 48654, Den åländska skattegränsen i mervärdesbeskattningen](https://vero.fi/sv/Detaljerade_skatteanvisningar/anvisningar/48654/den-alandska-skattegransen-i--mervardesbeskattningen3/) (VH/1343/00.01.00/2023, gäller från 26.9.2024).
- FO-numret skrivs som sju siffror, ett bindestreck och en kontrollsiffra, till exempel 6606611-7. Programmet kontrollerar formen men inte kontrollsiffran, eftersom regeln för kontrollsiffran inte fanns i den officiella källan som lästes. **Kontrollerad** 21.12.2026. Källa: [Skatteförvaltningen, Sähköinen ilmoittaminen, Yleiskuvaus](https://vero.fi/globalassets/tietoa-verohallinnosta/ohjelmistokehittajille/verohallinto_s%C3%A4hk%C3%B6isen-ilmoittamisen-yleiskuvaus.pdf) (version 6.12, avsnitt 3.2), som hänvisar till en separat anvisning om kontrollen.
- Lagen om elektronisk fakturering (241/2019) ger en näringsidkare rätt att på begäran få e-fakturor av en annan näringsidkare. Som näringsidkare räknas där bara den som har en omsättning över 10 000 euro per räkenskapsperiod (2 § 3 punkten). Programmet gör bara PDF-fakturor. Går bolagets omsättning över gränsen och en kund begär e-faktura, behövs något annat sätt att skicka den. **Kontrollerad** 21.12.2026. Källa: [lagen 241/2019 på finlex.fi](https://www.finlex.fi/sv/lagstiftning/2019/241/jamfor-sprakversioner).

## Inkomstskatt för aktiebolaget

- Skattedeklarationen lämnas i MinSkatt ("Lämna en inkomstskattedeklaration för samfund") inom 4 månader från utgången av räkenskapsperiodens sista kalendermånad. Bokslutsuppgifterna bifogas. För kalenderåret 2026: senast **30.4.2027**. **Kontrollerad.** Källa: [vero.fi, Aktiebolag: skattedeklaration](https://vero.fi/sv/foretag-och-samfund/skatter-och-avgifter/aktiebolag-och-andelslag/skattedeklaration/) (uppdaterad 1.1.2026).
- Samfundsskattesats och hur länge förluster kan dras av mot senare vinster: **att kontrollera.**

## Bokslut och handelsregistret

- Aktiebolaget ska registrera bokslutet hos handelsregistret (PRH) inom 8 månader från räkenskapsperiodens slut, efter att bolagsstämman fastställt det. Det kan göras på ytj.fi eller tillsammans med skattedeklarationen. Det gäller även om bolaget inte haft verksamhet. **Kontrollerad.** Källor: [PRH, Filing financial statements](https://prh.fi/en/financial_statements.html) och vero.fi (ovan).

### Bokslut för mikroföretag

- Ett bolag är mikroföretag när högst ett av tre gränsvärden överskrids både under den avslutade och under den föregående räkenskapsperioden: balansomslutning 450 000 euro, omsättning 900 000 euro och i medeltal 10 anställda (bokföringslagen 1 kap. 4 b §). Gränserna gäller räkenskapsperioder som börjar 1.1.2025 eller senare. Tidigare var de 350 000 och 700 000 euro. **Kontrollerad** 19.12.2026. Källor: [lagen om ändring av 1 och 7 kap. i bokföringslagen 605/2024](https://finlex.fi/api/media/statute/1697/mainPdf/main.pdf), i kraft 15.11.2024, och för de tidigare gränserna [1620/2015](https://www.finlex.fi/api/media/statute/74282/mainPdf/main.pdf). Programmet räknar inte på gränserna utan förutsätter att bolaget är ett mikroföretag.
- Ett mikroföretags bokslut följer statsrådets förordning om uppgifter som ska tas upp i små- och mikroföretags bokslut (1753/2015) i stället för bokföringsförordningen (1 kap. 1 §). **Kontrollerad** 19.12.2026. Källor: [förordningen på svenska](https://finlex.fi/api/media/statute/59861/mainPdf/main.pdf), given 30.12.2015 och i kraft från 1.1.2016, och den [inofficiella engelska översättningen](https://data.finlex.fi/api/media/statute-foreign-language-translation/74384/mainPdf/main.pdf). Ingen ändring av 4 kap. eller bilagorna I och V hittades. [Rättelsen av förordningen](https://data.finlex.fi/api/media/statute-consolidated/44216/corrigenda/fs20151753_1.pdf?revision=3) ändrar bara en hänvisning i 4 kap. 2 § 3 mom. Den sammanställda texten på finlex.fi gick inte att läsa, eftersom sidan bara visas med JavaScript.
  - **Resultaträkningen** (4 kap. 1 §) följer schemat efter kostnadsslag i bilaga I, utan de underpunkter som har bokstäver, som ett mikroföretag får utelämna: Omsättning, Förändring av lager av färdiga varor och varor under tillverkning, Tillverkning för eget bruk, Övriga rörelseintäkter, Material och tjänster, Personalkostnader, Avskrivningar och nedskrivningar, Övriga rörelsekostnader, Rörelsevinst (-förlust), Finansiella intäkter och kostnader, Vinst (förlust) före bokslutsdispositioner och skatter, Bokslutsdispositioner, Inkomstskatt, Övriga direkta skatter och Räkenskapsperiodens vinst (förlust). Ett mikroföretag får också slå ihop punkterna 1–5 till en post, Bruttoresultat. Programmet erbjuder inte det.
  - **Balansräkningen** (4 kap. 2 §) visar separat bland bestående aktiva immateriella tillgångar, materiella tillgångar och placeringar, bland rörliga aktiva omsättningstillgångar, fordringar, finansiella värdepapper samt kassa och bank, och bland passiva eget kapital, ackumulerade bokslutsdispositioner, avsättningar och främmande kapital, med beloppet av de kortfristiga skulderna. Därför delar programmet främmande kapital i långfristigt och kortfristigt.
  - **Omsättningen** är intäkterna från försäljning av produkter och tjänster, med avdrag för beviljade rabatter och för mervärdesskatt och andra skatter som grundar sig direkt på försäljningens belopp (bokföringslagen 4 kap. 1 §, i lydelsen från lagen 1620/2015). Ett konto för försäljningen som ägaren lägger till från Fakturering i inställningarna får därför raden Omsättning, och ett konto för kundfordringar raden Fordringar bland rörliga aktiva. Ägaren kan flytta dem till en annan rad under Kontoplan. **Kontrollerad** 22.12.2026. Källa: [lagen om ändring av bokföringslagen 1620/2015](https://www.finlex.fi/api/media/statute/74282/mainPdf/main.pdf), i kraft 1.1.2016.
  - **Eget kapital** (4 kap. 2 § 3 mom.) visar de poster som hör till det egna kapitalet enligt lagen om bolagsformen, och balanserad vinst (förlust) från tidigare räkenskapsperioder och räkenskapsperiodens vinst (förlust). För ett aktiebolag är det bundna egna kapitalet aktiekapitalet, uppskrivningsfonden, fonden för verkligt värde och omvärderingsfonden, och det fria egna kapitalet övriga fonder och vinsten (aktiebolagslagen 8 kap. 1 §). Programmet namnger raderna som schemat för små företag (bilaga V): Aktiekapital, Överkursfond, Uppskrivningsfond, Övriga fonder (där bilaga V också har fonden för verkligt värde, fonden för inbetalt fritt eget kapital och reservfonden), Balanserad vinst (förlust) från tidigare räkenskapsperioder och Räkenskapsperiodens vinst (förlust). Överkursfonden finns bara kvar i äldre bolag. Omvärderingsfonden har ingen rad, eftersom den bara uppstår när tillgångar värderas till verkligt värde, vilket programmet inte gör. **Kontrollerad** 19.12.2026. Källa: [aktiebolagslagen 624/2006](https://data.finlex.fi/api/assets/extra/statute-book-of-finland-pdf/swe/2006/20060100.pdf), lydelsen från 2006.
  - En post som saknar belopp både för räkenskapsperioden och för den föregående tas inte upp, och benämningarna får anpassas (2 kap. 8 §). Delsummor och nya poster får läggas till (2 kap. 6 §). Därför visar rapporterna bara rader med belopp, och programmet har en egen rad för konton som ännu inte har någon rad i bokslutet.
  - Bokslutet ska ha jämförelseuppgifter för den föregående räkenskapsperioden (1 kap. 1 §). De kommer med importen från Briox i fas 2. Tills dess säger rapporterna att de saknas.
  - Förordningen säger inget om tecknen. Rapporterna visar intäkter, tillgångar, eget kapital och skulder över noll och kostnader och förluster under noll, som finländska bokslut brukar göra.

## Bokföring

- Företag ska normalt föra dubbel bokföring enligt prestationsprincipen. **Kontrollerad.**
- Räkenskapsperioden är vanligtvis 12 månader. När verksamheten inleds eller läggs ned kan den vara längre eller kortare, men högst 18 månader. Programmet godtar därför ingen räkenskapsperiod som är längre än 18 månader. **Kontrollerad** 10.12.2026. Källa: [vero.fi, Bokföring, räkenskapsperiod och skatteperiod](https://www.vero.fi/sv/foretag-och-samfund/foretagsverksamhet/etablering/bokforing-rakenskapsperiod-och-skatteperiod/) (uppdaterad 16.5.2025).
- Bokslut, verksamhetsberättelse, bokföringar, kontoplan och förteckning sparas minst 10 år efter räkenskapsperiodens utgång. Verifikationer, korrespondens och annat bokföringsmaterial sparas minst 6 år från utgången av det år då räkenskapsperioden upphörde. **Kontrollerad.** Källa: [vero.fi, Bokföring, räkenskapsperiod och skatteperiod](https://www.vero.fi/sv/foretag-och-samfund/foretagsverksamhet/etablering/bokforing-rakenskapsperiod-och-skatteperiod/) (uppdaterad 16.5.2025). Lagtexten i bokföringslagen 2 kap. 10 § ska läsas innan arkiveringen byggs.
- Varje bokföringspost ska grunda sig på en daterad och systematiskt numrerad verifikation, och sambandet mellan affärshändelsen, verifikationen och bokföringsposten ska lätt kunna kontrolleras (bokföringslagen 2 kap. 5 § 1 mom.). Kan bolaget inte få en verifikation från en utomstående, grundar sig posten på en verifikation som bolaget självt har upprättat och vederbörligen godkänt (4 mom.). Verifikationer för rättelser ska vara vederbörligen godkända (5 mom.). Verifieringskedjan ska gå att följa åt båda hållen (6 §). **Kontrollerad** 17.12.2026. Källor: bokföringslagen 1336/1997 i [Arbets- och näringsministeriets inofficiella engelska översättning på finlex.fi](https://data.finlex.fi/api/media/statute-foreign-language-translation/253761/mainPdf/main.pdf) (2017, med ändringar till och med 1376/2016), och [lagen om ändring av bokföringslagen 1620/2015](https://www.finlex.fi/api/media/statute/74282/mainPdf/main.pdf), som gav 2 kap. 5 § 1 och 2 mom. deras nuvarande lydelse och upphävde 6 mom.
  - Ägarens val (17.12.2026): varje verifikat utom en rättelse bokförs med minst ett bifogat underlag, och bokföringsfilen vägrar ett sådant verifikat utan underlag. En verifikation som bolaget självt upprättar, till exempel en promemoria, bifogas som PDF.
  - En rättelse är bolagets egen verifikation: den har datum, nummer och beskrivning, hänvisar till verifikatet den rättar och bokförs av ägaren själv. Därför bokförs den utan bifogad fil. Hur ett godkännande bör synas när en enda person bokför är **att kontrollera**, till exempel i Bokföringsnämndens allmänna anvisningar.
- Bokföringen ska ordnas så att noteringarna kan granskas kronologiskt och systematiskt. Kontantbetalningar ska bokföras utan dröjsmål, och andra noteringar i så god tid att deklarationerna till Skatteförvaltningen kan lämnas och den som ansvarar för bokföringen kan sköta sin tillsyn (bokföringslagen 2 kap. 4 §). Verifikationer, bokföringar och annat bokföringsmaterial ska behandlas och förvaras så att innehållet utan svårighet kan granskas och vid behov skrivas ut i läsbar form (2 kap. 7 § 1 mom.). **Kontrollerad** 18.12.2026. Källa: [lagen om ändring av bokföringslagen 1620/2015](https://www.finlex.fi/api/media/statute/74282/mainPdf/main.pdf), som gav 2 kap. 4 och 7 § deras nuvarande lydelse från 1.1.2016. Den inofficiella engelska översättningen (ovan, med ändringar till och med 1376/2016) har samma lydelse. Den sammanställda lagtexten på finlex.fi gick inte att läsa, eftersom sidan bara visas med JavaScript.
  - Därför visar programmet dagboken, med verifikaten i datumordning och verifikat från samma dag i nummerordning, och huvudboken, med samma verifikat konto för konto. Båda kan visa hela räkenskapsperioden eller valda datum inom den. Huvudbokens ingående saldo för valda datum är räkenskapsperiodens ingående balans plus verifikaten före det första datumet, så att utgående saldo för hela räkenskapsperioden är kontots saldo i bokföringen. Utskrift och PDF kommer med arkivexporten i fas 2.
- Formatet för verifikationer, bokföringar och annat bokföringsmaterial får ändras om det är nödvändigt för behandlingen, överföringen eller förvaringen. Innehållet och verifieringskedjan måste då säkerställas (bokföringslagen 2 kap. 7 § 3 mom.). **Kontrollerad** 18.12.2026. Källa: [lagen om ändring av bokföringslagen 1620/2015](https://www.finlex.fi/api/media/statute/74282/mainPdf/main.pdf), i kraft från 1.1.2016.
  - Därför sparar programmet varje underlag byte för byte som det lades i inkorgen eller bifogades, och visar det alltid så. Inkorgen påminner om att ett foto av ett papperskvitto ska visa hela kvittot, så att allt på det går att läsa (7 § 1 och 3 mom.).
  - Om papperskvittot får slängas när det har fotograferats, och vad som i så fall krävs av bilden: **att kontrollera**. Lagtexten säger det inte uttryckligen. Bokföringsnämndens allmänna anvisning om bokföringens metoder och material (20.4.2021) och motiveringen till 7 § i regeringens proposition RP 89/2015 rd behöver läsas. Ingen av dem gick att hämta 18.12.2026. Tills det är utrett säger programmet ingenting om att papperet kan slängas.

## Resekostnader (ägarens privata bil)

- Ett aktiebolag får betala skattefria resekostnadsersättningar, till exempel kilometerersättning, till en delägare som arbetar i bolaget utan lön, för arbetsresor som delägaren gjort för bolaget. **Kontrollerad.** Källor: [anvisning 48013, Ersättningar för arbetsresekostnader i beskattningen](https://vero.fi/sv/Detaljerade_skatteanvisningar/anvisningar/48013/) (VH/630/00.01.00/2026, gäller från 5.3.2026) och inkomstregistrets sida nedan.
- Resor mellan bostaden och den egentliga arbetsplatsen ger inte rätt till skattefria resekostnadsersättningar. **Kontrollerad.** Källa: anvisning 48013, avsnitt 3.8.1.
- Kilometerersättningens belopp fastställs i Skatteförvaltningens årliga beslut. Beloppen för 2026 och 2027: **att kontrollera.**
- Skattefria kilometerersättningar ska anmälas till inkomstregistret (inkomstslag 311, Kilometerersättning (skattefri)), senast den femte dagen i månaden efter betalningsmånaden. Det gäller även en delägare utan lön. **Kontrollerad.** Källa: [Inkomstregistret, Kostnadsersättningar](https://vero.fi/sv/inkomstregistret/f%C3%B6retag-och-organisationer/prestationsbetalare/l%C3%B6neuppgifter/kostnadsers%C3%A4ttningar/) (uppdaterad 18.5.2026).
- Vilken dag som räknas som betalningsdag när ersättningen läggs till bolagets skuld till delägaren i stället för att betalas ut: **att kontrollera.**
- Avdrag för delägarens resor mellan bostad och arbetsplats kräver enligt en äldre anvisning att delägaren fått lön ([anvisning 48858](https://www.vero.fi/sv/Detaljerade_skatteanvisningar/anvisningar/48858/avdrag_av_delagarforetagares_kostnader_/), från 2010).

## Frågor för ägaren att reda ut (påverkar konton, inte programmets logik)

- **Hyra av arbetsrum i egen bostad:** krav på marknadsmässig hyra och avtal, och hur hyran beskattas hos ägaren. Uthyrning av bostadsutrymme är normalt momsfri, så hyran har ingen avdragsgill moms. **Att kontrollera.**
- **Fika och representation:** särskilda regler för avdrag i inkomstskatten och momsen. **Att kontrollera.**
