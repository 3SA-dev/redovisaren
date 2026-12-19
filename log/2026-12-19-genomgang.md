# 2026-12-19: Genomgång av koden och fönstren

Efter steg 9 i planen "Plan: resten av fas 1 i Redovisaren" gick jag igenom all kod och alla fönster, som planen säger och som ägaren bad om 18.12: kod som upprepas, kod som kan återanvändas eller brytas ut i egna filer, konstanter och namn, och fönstrens layout. Ändringen ligger ovanpå steg 9. Flyttningar och beteendeändringar ligger i egna commitar (CLAUDE.md regel 21), och en commit som ändrar beteendet säger det i sitt meddelande.

## Det ägaren märker

- **Kontoplanen.** Panelen bredvid listan visar antingen formuläret för ett nytt konto eller det valda kontot, som verifikatsidan gör. Förut stod det valda kontot under formuläret, så dess rad i bokslutet och knapparna Spara och Ta bort hamnade nedanför fönstrets kant. Knappen **Nytt konto (Ctrl+N)** ovanför panelen visar formuläret. Meningen efter en ändring säger klockslaget, som de andra sidorna gör ("Konto 2620 … lades till kl. 16.42."). Kolumnerna Nummer, Typ och Status har bredden av sin längsta text från början och växer inte längre medan listan rullas.
- **Ctrl+N** visar formuläret för ett nytt verifikat eller ett nytt konto på de sidorna också när markören står i listan till vänster.
- **Listan till vänster.** Den som går igenom delarna med piltangenterna får behålla markören i listan när Verifikat passeras. Förut hoppade markören in i datumfältet. Efter ett klick på Verifikat, när en rapport öppnar ett verifikat och när en fil öppnas går markören till formuläret som förut.
- **Bifoga filer…** under ett verifikats underlag väljer flera filer på en gång, som Lägg till filer… i inkorgen, och en fil som inte tas emot får en mening med sitt namn.
- **Kolumnsummor.** Medan ett fält i de ingående balanserna eller på fliken Fri inte är ett belopp är summorna tomma, och meningen säger "Summorna kan inte räknas ut, eftersom ett fält inte är ett belopp." Förut visades summor som såg rätt ut men lämnade bort fältet (CLAUDE.md regel 14).
- **Mallar.** En mall vars momskod inte passar kontot, till exempel moms på försäljning på ett kostnadskonto, sparas inte, och ett konto kan inte byta till en typ som en malls momskod inte passar. Meningen är densamma som kvittoformuläret visar. En mall som sparades före regeln finns kvar. Inställningar visar felet bredvid den från början och sparar först när den är rättad eller borttagen, som ägaren valde 19.12, medan kontoplanen och nya mallar från kvitton går att spara som förut. Ett kvitto som fylls i från den visar felet under raderna och bokförs inte förrän momskoden eller kontot ändras. Mallen rättas genom att kvittot sparas som mall igen med samma namn, eller tas bort under Inställningar.
- **Omvänd momsskyldighet.** Programmet säger "omvänd momsskyldighet", som Skatteförvaltningens handbok för den momsskyldiga gör, i stället för "omvänd moms". Källan står i `docs/regler.md`.
- **Listorna.** Kolumnerna med datum och verifikatnummer har fasta bredder, så att de inte växer medan raderna rullas. Verifikatlistans belopp visas utan eurotecken i en fast kolumn, som i rapporterna. Alla listor rullar med pixlar, också med långa beskrivningar som radbryts.
- **Skärmläsare.** Delarna till vänster, momskoderna, betalsätten och mallarna har ett namn som en skärmläsare kan säga. Förut sade den till exempel typens namn.
- **Backup när fönstret stängs.** Ett oväntat fel under backupen när fönstret stängs, till exempel en bokföringsfil som inte längre går att läsa, visas nu som felmeddelande i stället för att fönstret stängs utan ett ord.
- **Mindre layout.** Startsidan börjar där de andra sidorna före en öppen fil börjar, så rubriken står 8 pixlar högre. Alla datumfält är lika breda, 110 pixlar, och periodens datumfält står på sin egen höjd. Ett verifikats datum och beskrivning visas som återställningssidans uppgifter.

## Rättat i bokföringskärnan och filen

- Kvittoformuläret räknade ut om pengarna gick ut eller kom in av typen på det valda kontot och antog en kostnad om kontot inte fanns. Nu tar bokföringskärnan kontoplanen, vägrar ett konto som inte finns med ett typat fel och läser riktningen av kontot. Vilka momskoder som passar vilka konton är en regel på ett ställe (`EntryVat.Fits`), som mallarna också använder.
- Listan över de momskoder och satser som kvittoformuläret erbjuder ligger i bokföringskärnan (`EntryVat.Supported`), och ett test bokför ett kvitto med var och en och kontrollerar att momsen hamnar i momsrapportens fält.
- Momsbeloppet som ett kvitto kunde ta i stället för den uträknade momsen togs bort, med sina två feltyper och tre tester. Inget formulär har haft ett fält för det (CLAUDE.md regel 16 och 42). Ett kvitto vars tryckta moms skiljer sig med en cent bokförs som förut på fliken Fri.
- Tabellen med momssatser vägrar två sorters satser med samma procentsats, så alla tester stoppar om en ändring av de finländska satserna skulle göra en procentsats tvetydig, innan något bokförs med den. En verifikatrad sparar momssatsens procentsats men inte dess sort, och momsrapporten läser sorten ur procentsatsen. Loggen för momsrapporten sade att raden skulle spara sorten vid nästa formatändring, och loggen för resultaträkningen att det skulle göras i den här genomgången. Sorten behövs på raden först när två sorter får samma procentsats, och då med en ny version av bokföringsfilen. Att fylla i sorten på gamla rader skulle ändå kräva samma uppslag ur procentsatsen.
- Varje sorts ändring svarar för det den rör. Sidan Inställningar sparar bara inställningar som är rätt. En ändring av kontoplanen vägras bara för det den själv bryter, eftersom inställningarna är desamma före och efter (`CompanySettingsValidator.ChartChangeErrors`). Spara som mall sparar mallen för sig och vägras bara för det som är fel med den (`BookkeepingFile.SaveTemplate` och `CompanySettingsValidator.TemplateErrors`).

## Flyttat och förenklat utan att ändra beteendet

- Långa filer är delade efter ämne: bokföringsfilen, programmets texter, testerna av bokföringsfilen och huvudboken, och skärmbildsverktyget. Varje inställnings-, fel- och momstyp och de gemensamma rad- och summatyperna har en egen fil, och vymodellerna ligger i mappar efter ämne. Namnrymden för vymodellerna är fortfarande en, så att XAML-filerna inte behöver fler prefix.
- Namn: ett sparat underlag heter Document överallt i koden, hjälpmetoderna som öppnar bokföringsfilen heter efter vad de gör, och formuläret för det valda kontot heter ChosenAccount, som det andra heter NewAccount.
- Regler som fanns på flera ställen finns nu på ett: ett kontos värden i filen, vilka undantag som betyder att en fil inte kunde användas, vad en version av filen förde med sig, nycklarna för uppgifterna om filen, kontonumrens ordning, bokslutets tecken, radernas nivå i bokslutet (nu en enum), vilka konton som tar en ingående balans, rättelsens datum, ett underlags verifikat under en räkenskapsperiod, momsrapportens procentsatser för varje fält, vilken del av inställningarna ett fel gäller och om ett kontonummer är upptaget.
- Fönstren: en sorts val för listorna över typer, rader och konton, kvittoformulärets tre val på ett ställe, varje rapportrad säger själv vad den öppnar, sidornas marginaler, bredder och kolumner har namn (`PageMargin`, `FormColumn`, `WelcomeColumn` och fler), Ctrl+Enter bokför genom ett gemensamt beteende, en sorts beloppskolumn, varje mening och format finns en gång i texterna, färgerna finns på ett ställe, och verifikatsidan och kontoplanen följer sin lista och panel på samma sätt (`IListWithPanel`).

## Tester och skärmbildsverktyget

- Momsens belopp och procentsatser i testerna är decimaltal i stället för flyttal (CLAUDE.md regel 6).
- Testet av filens egna regler kontrollerar för varje ändring vilken regel som vägrar den. Fallet med en lucka i numreringen har nu balanserade rader, så att det är luckan som vägras, och nya fall är en verifikation med en enda rad, ändrade datum för en räkenskapsperiod och en ändrad koppling till ett underlag. Ett nytt test visar att de ingående balanserna för en låst räkenskapsperiod inte kan ändras, varken genom programmet eller direkt i filen.
- Nya tester: en halv cent moms avrundas bort från noll, ett konto utan rad på skuldsidan, kontoplanen, inställningarna och en sparad mall när en mall från före mallregeln finns, och tecknet på betalningen för varje kontotyp med ett eget konto.
- Testet av namnen som sparas i filen jämför utan ordning men är fortfarande strikt: ett nytt värde måste läggas till i listan, så att dess namn också skyddas.
- Ett nytt test kontrollerar att tabellerna i varje utgiven version av filen aldrig ändras, med ett fingeravtryck av SQL-texten. Version 1 är densamma som i main.
- Testerna delar de påhittade bokföringarna och hjälpmetoderna för att bokföra, och ett test misslyckas genast med orsaken när en bokföring det bygger på vägras.
- Skärmbildsverktyget går igenom programmet del för del, numrerar bilderna själv och stannar om ett steg som ska vägras inte vägras eller ett steg som sparar vägras. De 35 skärmbilderna har samma namn och ordning som förut. En hel sida läggs ut igen tills den slutar växa, så att momsrapportens lista kommer med helt på bilden.
- Efter ändringen: 313 tester, 312 går igenom och ett hoppas över på Linux när testerna körs som root (skrivskyddet).

## Inte ändrat, och varför

- En gemensam typ för en period med två datum. Två egenskaper och en kontroll upprepas, men en ny typ skulle röra 22 filer för lite vinst. Den tas upp om en tredje sorts period behövs.
- Typade fel när ett underlag bifogas ett bokfört verifikat. Programmet frågar redan samma regler före filfönstret, och en resultattyp skulle ha en enda användare.
- En gemensam ram för rapportsidorna. Två sidor delar ett rutnät på sju rader, och en gemensam kontroll skulle ge mer kod än den tar bort.
- En gemensam typ för vad en sida sparade och varför något vägrades. Inkorgen visar båda på en gång, och SaveBar visar redan paret på ett sätt.
- Backupen när fönstret stängs och när filen stängs är inte sammanslagna, eftersom de slutar olika: fönstret stängs, eller startsidan visas med problemet.
- Att flytta regeln om markören i listan till vänster till hjälpmetoden som flyttar markören när en sida visas. Bara verifikatsidan tar markören när den visas bland bokföringens delar, och hjälpmetodens andra sidor (start, återställning och ny fil) kan inte provas på Linux.
- Att låta skärmbildsverktyget rita i ett och samma fönster, och att kontrollera programmets texter i ett test. Det första ändrar hur alla 35 skärmbilder ritas och behöver provas på Windows. Det andra behöver ett testprojekt för fönstren, som programmet inte har.
- Att föra en förlust till nästa års ingående balanser. Det hör till fas 2, där nästa räkenskapsperiod öppnas.
- Mindre förslag: en överlagring av ReadWithoutChanging för en läsning utan värde finns kvar, så att Restore inte returnerar ett värde som ingen läser. Momsrapportens procentsatser sätts en gång för alla sorters fält i stället för i varje konstruktion. Summorna av debet och kredit har kvar sin flagga för fält som inte är belopp, eftersom typen är äldre än genomgången och delsummorna testas. Underlagen läses om en gång per bifogad fil, vilket inte märks.
- Att sätta tillbaka eurotecknet i verifikatlistans beloppskolumn. Kolumnens rubrik säger vad den håller, som i rapporterna, och meningar och panelen bredvid listan skriver beloppen med €, som CLAUDE.md regel 26 visar.

## Kvar att avgöra eller göra

- Att programmet frågar innan text som inte sparats försvinner när en annan del väljs till vänster. Ägaren valde 19.12 att det görs som ett eget steg efter genomgången.
- När Windows loggar ut eller stängs av bryr sig WPF inte om att stängningen avbryts, så backupen vid stängningen hinner inte göras. Bokföringen är ändå säker, eftersom varje ändring skrivs i filen i en transaktion, och nästa gång filen öppnas säger meddelandet överst att det som senast ändrades inte finns i någon kopia.
- När en rapport visar ett konto i huvudboken flyttas markören inte till huvudbokens valda rad, så Tab behövs. Det kräver att listans aktuella cell sätts och behöver provas på Windows.

## Efter granskningen med /simplify

Fyra granskare gick igenom hela ändringen en gång till: återanvändning, förenkling, effektivitet och om problemen löses på rätt nivå. Det som rättades ligger i egna commitar:

- Fel: en mall från före mallregeln stoppade varje ändring av kontoplanen och varje sparad mall, och kontoplanen skyllde på kontot som ändrades. Ctrl+N fungerade inte när markören stod i listan till vänster. Kontoplanens kolumner växte medan listan rullades. Skärmbildsverktyget kontrollerade inte alla steg som sparar.
- Upprensningar: verifikatsidan och kontoplanen följer sin lista och panel på ett ställe, regeln om upptagna kontonummer finns på ett ställe, en rapportrads verifikat och det första felet om en del av inställningarna tas fram på ett ställe, verifikatsidan har sidans marginal som de andra, formulärsidornas kolumn har ett namn, radernas nivå i bokslutet är en enum, skärmbildernas ritning ligger i klassen som numrerar dem, och testet av betalningens tecken har ett eget konto.
- Inte ändrat: förslagen under "Mindre förslag" ovan, och två förslag som rör äldre kod för skärmläsare och testernas hastighet.

## Efter buggranskningen med `/code-review` (nivå high)

Granskningen gick igenom hela ändringen mot steg 9 och hittade ett viktigt fel och två mindre saker:

- Viktigt: inställningarna jämförde felen före och efter en ändring med radens plats i listan. Togs en mall före en gammal felaktig mall bort, flyttade den gamla upp och räknades som ett nytt fel, och en ny felaktig mall på en gammal malls plats släpptes igenom. Den första rättelsen kände igen raden i stället, men en andra granskning hittade två hål i den: en sådan rad som bytte namn räknades som ny, och en exakt kopia av en rad som redan var fel släpptes igenom. Efter två försök frågade jag ägaren (CLAUDE.md regel 37), som valde att sidan Inställningar visar felet tills det rättas. Nu svarar varje sorts ändring för det den rör, se ovan, och ingen jämförelse av rader behövs. Delen av testet av bokföringsfilen som gäller sidan Inställningar misslyckades före ändringen.
- Mindre: verifikatlistans belopp utan eurotecken. Inte ändrat, se ovan.
- Mindre: en loggfil saknades. Det är den här.
