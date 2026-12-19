# 2026-12-19: Resultaträkning och balansräkning

Steg 9 i planen "Plan: resten av fas 1 i Redovisaren": resultaträkningen och balansräkningen, med raderna i ett mikroföretags bokslut.

- Varje konto får en **rad i bokslutet**, som ägaren väljer i kontoplanen i den nya listan **Rad i bokslutet**. Listan visar bara de rader som ett konto av den valda typen kan stå på: en intäkt eller en kostnad på en rad i resultaträkningen, och en tillgång, eget kapital eller en skuld på en rad i sin del av balansräkningen. Byts typen försvinner en rad som inte passar. Ett konto som det är bokfört på kan byta rad, som det kan byta namn. Kontoplanens lista har en kolumn med raden, och "Ingen rad" för ett konto som saknar en.
- Raderna och deras ordning kommer från förordningen om uppgifter i små- och mikroföretags bokslut (1753/2015): resultaträkningen efter kostnadsslag utan underpunkterna, och balansräkningen med främmande kapital delat i långfristigt och kortfristigt. Eget kapital har aktiebolagets poster, med namnen i schemat för små företag. Källorna står i `docs/regler.md` under Bokslut för mikroföretag, kontrollerade 19.12.2026.
- Bokföringsfilen sparar raden och får version 3. En fil från förut uppgraderas när den öppnas, och dess konton har ingen rad förrän ägaren väljer en. En backupkopia från förut, som bara läses, visas utan rader.
- En ny fil sätter bankkontot på Kassa och bank, ingående moms på Fordringar och utgående moms på Kortfristigt främmande kapital. Skulden till delägaren får ingen rad, eftersom det beror på bolaget om den betalas tillbaka inom ett år.
- Två nya delar, **Resultaträkning** och **Balansräkning**, ligger efter Huvudbok i listan till vänster. De visar samma dagar som dagboken och huvudboken, så att ett konto som en rapport visar har samma belopp i huvudboken.
- Resultaträkningen visar varje rad med intäkterna minus kostnaderna för dess konton under dagarna, och formelns tre resultat: Rörelsevinst (-förlust), Vinst (förlust) före bokslutsdispositioner och skatter och Räkenskapsperiodens vinst (förlust). Intäkter är över noll och kostnader under noll.
- Balansräkningen visar saldona vid slutet av den sista dagen: Aktiva och Passiva, deras delar och summorna. Räkenskapsperiodens vinst (förlust) från räkenskapsperiodens början står alltid under eget kapital, så att Aktiva och Passiva alltid är lika. En förlust från tidigare år följer med från de ingående balanserna, på kontot för balanserad vinst (förlust). Det första datumet ändrar ingenting i balansräkningen, så en mening ovanför listan säger vilken dag den visar och varifrån vinsten räknas.
- En rad utan belopp tas inte upp, som förordningen säger. Raderna under en rubrik är indragna, och rubrikerna, resultaten och summorna är i fetstil.
- Ett konto utan rad hamnar på en egen rad, **Konton utan rad i bokslutet**: i resultaträkningen före räkenskapsperiodens vinst, och i balansräkningen sist på sin sida, före sidans summa. Så försvinner inget belopp och summorna stämmer. En mening överst nämner kontona med nummer och säger var raden väljs.
- Väljs en rad visar panelen bredvid listan vad raden består av och kontona bakom beloppet. Enter eller dubbelklick på ett konto visar kontot i huvudboken för samma dagar, där varje rad öppnar sitt verifikat med underlaget. Så går det att följa en post i bokslutet till verifikatet och underlaget (CLAUDE.md regel 8).
- Båda sidorna påminner om att uppställningen följer ett mikroföretags bokslut, att jämförelsetal och noter kommer i en senare version och att ägaren själv kontrollerar beloppen.
- Startsidan räknar upp allt som den här versionen kan, nu också mallar, inkorg, resultaträkning och balansräkning.
- Tester: räkenskapsperiodens resultat, att en period bara har sina verifikat, att en rättelse tar bort det den rättar ur båda rapporterna, att balansräkningen balanserar med vinsten i eget kapital, att en förlust från tidigare år förs vidare tillsammans med periodens förlust, balansräkningen för valda dagar, konton utan rad i båda rapporterna och att eget kapital alltid visar vinsten. Dessutom att varje rad finns på ett enda ställe i formlerna och bara går att välja för sin kontotyp, och i bokföringsfilen att raden sparas, att en fil från förut uppgraderas och att ett konto som det är bokfört på kan byta rad.
- Skärmbilder: skärmbild 04 visar kontoplanen med kolumnen Rad i bokslutet. Skärmbild 23 visar resultaträkningen för hela räkenskapsperioden med omsättningen vald, 24 balansräkningen där skulden till delägaren ännu inte har någon rad, 25 det kontot i huvudboken efter Enter i panelen, 26 kontoplanen när kontot får sin rad och 27 balansräkningen med räkenskapsperiodens vinst vald. Skärmbilderna efter dem har fått fem högre nummer.
- Flyttat utan att ändra beteendet, i egna commitar: varje rapport säger själv vad dess rader öppnar; panelen bredvid listan i momsrapporten och i de två nya rapporterna har en gemensam stil, och tipset medan ingen rad är vald ges som noten för en tom rapport; meningen som nämner verifikat med nummer nämner också konton; att visa ett konto i huvudboken går till som att visa ett verifikat; och testerna delar en påhittad försäljning, ett inköp och rapportens dagar.

Det som inte stöds ännu:

- Jämförelsetal för 2025. De kommer med importen från Briox i fas 2, och tills dess säger rapporterna att de saknas.
- Noter, balansspecifikationer och bokslutet som PDF. De kommer i fas 2.
- Bruttoresultat, som ett mikroföretag får visa i stället för de fem första raderna i resultaträkningen, erbjuds inte. Omvärderingsfonden har ingen rad, eftersom programmet inte värderar tillgångar till verkligt värde.
- Programmet räknar inte på gränserna för ett mikroföretag utan förutsätter att bolaget är ett.
- Balansräkningen har inga egna dagar. Den visar ställningen vid slutet av dagarna som dagboken och huvudboken visar, och det första datumet används inte.
- När ett konto visas i huvudboken från en rapport flyttas markören inte dit, så Tab behövs för att komma till huvudbokens lista. Det tas upp med markören när en del väljs med tangentbordet, i genomgången av hela koden efter steg 9.
- Fönstren har inget testprojekt. Skärmbilderna går igenom kontoplanen, de två rapporterna och vägen till huvudboken.

## Efter granskningen med /simplify

Fyra granskare gick igenom ändringen: återanvändning, förenkling, effektivitet och om problemen löses på rätt nivå. Det som rättades är inarbetat i commitarna ovan, med flyttningar för sig:

- Balansräkningen räknade räkenskapsperiodens vinst själv ur saldona. Nu tar den vinsten från resultaträkningen för dagarna från räkenskapsperiodens början, så att vinsten räknas på ett enda ställe.
- Resultaträkningen och balansräkningen byggde var för sig raderna för en dels konton och raden för konton utan rad. Nu gör en gemensam hjälpklass båda, och balansräkningen lägger till varje del, eget kapital med vinsten och raden för konton utan rad med samma metod.
- Rapporterna hade en egen lista över konton utan rad bredvid raderna. Nu tar sidan kontona från raden för konton utan rad, så att samma uppgift inte finns på två ställen.
- Rubrikerna i de nya rapporterna var i fetstil med en egen stil. Nu är de i fetstil på samma sätt som summorna i alla rapporter.
- En rad på sidan tar sitt namn och sitt belopp direkt från raden i bokföringskärnan, och raden för räkenskapsperiodens vinst har sin plats i formeln på ett ställe.
- Typbytet i formuläret för ett konto tar bort en rad med samma regel som listan över rader.
- De flyttningar som står ovan: panelen och tipset, meningen med nummer, vägen till huvudboken och testernas hjälpmetoder.

Inte ändrat:

- Att varje rad själv säger vad den öppnar, och att verifikatets nummer flyttas bort från rapportens rader. Det ändrar alla rapporter och hör till genomgången av hela koden.
- Summorna Aktiva sammanlagt och Passiva sammanlagt finns kvar som egna värden, eftersom de uttrycker att balansräkningen balanserar, vilket testerna kontrollerar.
- En gemensam typ för val i listor, som kontotyp och rad, och en hjälpmetod för frågorna om konton i bokföringsfilen. Båda berör äldre kod och tas upp i genomgången av hela koden.
- Tre förslag om effektivitet. Bokföringen för ett år är liten, så vinsten skulle inte märkas. Balansräkningen läser nu huvudboken två gånger, en gång för vinsten, vilket inte heller märks.
- Att spara momssatsens slag på en verifikatrad, som loggen för momsrapporten sade skulle ske vid nästa formatändring. Det är en egen ändring med en egen version av bokföringsfilen och görs i genomgången av hela koden.
- Rapportsidornas gemensamma ram, med rubrik, datum, meningar, lista och panel, är fortfarande skriven i varje sida.

## Efter buggranskningen med `/code-review` (nivå high)

Granskningen gick igenom hela ändringen mot steg 8 och hittade inga viktiga fel.
