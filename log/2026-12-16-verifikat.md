# 2026-12-16: Verifikat

Steg 3 i planen "De första fönstren i Redovisaren": verifikationerna.

- Verifikat är nu den första delen i listan till vänster. Sidan visar räkenskapsperiodens verifikat i nummerordning med datum, beskrivning och belopp. Panelen bredvid listan visar formuläret för ett nytt verifikat, det valda verifikatet eller formuläret som rättar det.
- Formuläret har två flikar. På Kvitto skriver ägaren beloppet på kvittot och väljer momskod, konto och vem som betalade, och fliken visar raderna som programmet gör av dem. Kontot avgör om pengarna kommer in eller går ut: på ett intäktskonto kommer de in, på alla andra går de ut. På Fri skriver ägaren raderna själv, och Bokför går att trycka på först när debet och kredit är lika.
- Ctrl+N ger ett nytt verifikat och Ctrl+Enter bokför det, var markören än står i formuläret, också på en knapp. I en öppen lista väljer Ctrl+Enter först det markerade, och nästa Ctrl+Enter bokför. Fel visas som en mening vid fältet de gäller, och en mening vid knappen säger att inget bokfördes.
- Efter bokföringen står datumet och betalsättet kvar, eftersom flera kvitton ofta kommer från samma dag och samma kontoutdrag. De räknas inte som något att bokföra: på Kvitto går Bokför att trycka på först när beskrivningen, kvittot eller underlaget har något i sig. Det tömda formuläret efter en bokföring går alltså inte att trycka på, så ett dubbelklick bokför en gång.
- Rätta bokför ett rättelseverifikat med det valda verifikatets rader på motsatt sida. Rättelsen får verifikatets datum om ägaren inte skriver ett annat, så att den hamnar i samma momsperiod som felet. Regeln och källan står i `docs/regler.md`. Ett verifikat kan rättas en gång, och båda verifikaten säger vilket som rättar vilket.
- Underlag: formuläret och ett bokfört verifikat har en lista med bifogade filer. Bifoga fil tar en PDF, JPEG eller PNG som inte är tom och är högst 20 MB, och bokföringsfilen sparar den direkt. Formuläret kopplar filerna till verifikatet när det bokförs, och ett nytt verifikat bokförs bara med minst ett underlag (CLAUDE.md regel 8). Bokföringsfilen vägrar också ett verifikat utan underlag. En rättelse är bolagets egen verifikation, hänvisar till verifikatet den rättar och bokförs utan bifogad fil. En fil som formuläret sparade och som inget verifikat använder försvinner igen när dess rad tas bort. Ett bokfört verifikat kan få en fil som hittas senare medan räkenskapsperioden är öppen, men ingen fil kan tas bort från det.
- Öppna skriver filen i Windows mapp för tillfälliga filer och öppnar den med datorns eget program för filtypen. Filen jämförs med underlaget varje gång, så ett program som sparar i filen kan inte ändra vad som visas nästa gång.
- Kärnan: ett verifikat ger sin summa och de rader som vänder det, och huvudboken hittar rättelsen av ett verifikat. Listan med aktiva konton att välja bland och stilarna för belopp delas nu av flera sidor.
- Skärmbildsverktyget bokför inte längre inköpet direkt i filen. Det går igenom verifikatsidan som ägaren skulle göra: ett kvitto med en bifogad PDF, obalanserade rader på fliken Fri, ett kvitto med fel, det bokförda kvittot och dess rättelse. Datumen skrivs in, så bilderna beror inte på dagens datum, och filnamnen har två siffror så att de kommer i ordning.

Det som inte stöds ännu:

- Ett kvitto har en momssats och inget fält för momsbeloppet: programmet räknar ut momsen av beloppet och satsen. Ett kvitto med flera momssatser bokförs som ett verifikat per sats på fliken Kvitto, med samma kvitto bifogat till vart och ett. Raderna på fliken Fri får ingen momskod, så moms bokförs inte där.
- Omvänd moms bokförs på samma momskonton som annan moms, de som inställningarna anger. Raderna är märkta med momskoden, så att momsrapporten ska kunna hålla isär dem.
- Underlag som programmet inte tar, till exempel en rapport i CSV eller Excel, måste sparas som PDF innan verifikatet kan bokföras.
- Om formuläret lämnas utan att verifikatet bokförs stannar de bifogade filerna i bokföringsfilen, tills programmet kan visa filer som väntar på ett verifikat (inkorgen, senare i fas 1).
- Det som skrivits i formuläret försvinner när man väljer en annan del till vänster.
- När Verifikat väljs till vänster flyttas markören till formuläret, så den som går i listan med piltangenterna får gå tillbaka till listan.
- Filer som har öppnats ligger kvar i Windows mapp för tillfälliga filer tills Windows rensar den.
- Fönstren har inget testprojekt. Skärmbilderna i CI visar att sidans mallar och bindningar fungerar, men de trycker inte på tangenter.

Efter granskningen med `/simplify` (fyra granskare: återanvändning, förenkling, effektivitet och om problemen löses på rätt nivå):

- Talformatet med decimalkomma fanns både i `Money` och i texten för momssatserna. Nu finns det på ett ställe, `NumberText` i kärnan bredvid `DateText`.
- Typ, storlek och att underlaget inte är tomt kontrollerades bara när en fil lästes från datorn, medan `AddAttachment` tog emot vad som helst. Ett foto från mobilen, som inkorgen ska ta emot senare, kommer utan fil och hade gått förbi kontrollerna. Nu kontrollerar bokföringsfilen varje underlag där det kommer in, och testet prövar båda vägarna. Underlagets fingeravtryck räknas ut på ett ställe.
- Sidan och bokföringsfilen frågade på var sitt sätt om ett underlag redan hör till ett verifikat eller väntar i inkorgen. Nu frågar båda underlaget självt.
- Fliken Fri hade en kopia av de ingående balansernas summor, meningen om skillnaden och sättet som en rad läser sitt belopp på. Nu delar sidorna `DebitCreditRow` och `DebitCreditSums`, och linjen ovanför summorna är en gemensam stil.
- Formuläret: fliken Fri säger själv om den är vald, så formuläret beror inte längre på flikarnas ordning. Kvittots rader görs av det datum som fliken redan följer, de fyra fälten som raderna görs av har en gemensam setter, och fliken Fri räknar ut sina ifyllda rader när den behöver dem i stället för att spara dem.
- Formulären talar om för sidan vilket verifikat de bokförde, i stället för att sidan antar att det är den sista raden, och sidan rullar fram ett bokfört verifikat på ett enda sätt.
- Listorna, kontoplanen och verifikaten, har sina gemensamma inställningar i en stil i App.xaml.
- Inte ändrat: att öppna eller bifoga ett underlag nära gränsen på 20 MB låser fönstret en kort stund (granskaren uppskattade 0,1–0,4 sekunder). Att göra det i bakgrunden skulle låta två trådar dela anslutningen till bokföringsfilen, vilket gör programmet krångligare än pausen är värd (regel 17). Varje bokföring läser räkenskapsperioden två gånger, en gång för att kontrollera och en gång för listan, vilket följer regeln att allt läses från filen när det behövs.
- Inte ändrat: listan med momsval finns bara i fönstret, och kärnan räknar också ut fall som listan inte erbjuder, till exempel försäljning med 13,5 %. Kärnan räknar rätt på dem, och listan begränsar bara vad ägaren erbjuds.
- Inte ändrat: bokföringsfilen säger nej till att bifoga samma underlag två gånger, eller till att ta bort ett underlag som ett verifikat använder, med ett undantag i stället för ett typat värde, så sidan frågar först. Metoderna fanns före den här ändringen, så det hör hemma i en egen ändring.
- Inte ändrat: Bokför på fliken Fri går inte att trycka på förrän raderna balanserar, eftersom planen säger så. Kärnan har kvar sin egen kontroll.
- Inte ändrat: rättelseformulärets knapprad liknar knappraden i formuläret för en ny bokföringsfil, men de skiljer sig (den nya filens knapp är förvald för Enter, och raden har en största bredd), så en gemensam mall skulle behöva ett val för varje skillnad. Texterna "Konto {0} finns inte i kontoplanen." och "Ta bort" står under två namn var i Strings.resx, så att texten för varje ställe kan ändras för sig.

Efter buggranskningen med `/code-review`:

- Ctrl+Enter med markören på en knapp tryckte på knappen i stället för att bokföra. På "Bifoga fil…" öppnades filfönstret igen, och på ett underlags "Ta bort" togs underlaget bort ur bokföringsfilen. Den första rättelsen lät formuläret ta tangenten före alla kontroller, och då bokförde Ctrl+Enter i en öppen lista det som var valt innan i stället för det markerade. Det hittade nästa granskning, och nu tar formuläret tangenten först bara när markören står på en knapp.
- Ett andra tryck på Bokför direkt efter en bokföring kontrollerade det tömda formuläret och ersatte "Verifikat 5 bokfördes" med fel, så att ägaren kunde tro att inget bokfördes och bokföra kvittot igen. Först fick formuläret en spärr som jämförde det med hur bokföringen lämnade det. Nu går Bokför inte att trycka på i det tömda formuläret, se nästa granskning.
- Efter en bokförd eller avbruten rättelse hade ingen kontroll markören, så Tab började om från fönstrets början. Nu får verifikatets rullningsyta markören, där piltangenterna rullar och Enter inte gör något. En första rättelse gav markören till verifikatets första knapp, "Bifoga fil…", där ett andra Ctrl+Enter hade öppnat filfönstret.
- Formuläret bokförde ett verifikat utan underlag, fast regel 8 kräver kopplingen. Först fick formuläret säga till efter bokföringen, men den meningen försvann vid nästa bokföring, så nu vägrar Bokför tills ett underlag är bifogat. Ägaren fick frågan om programmet hellre skulle tillåta det och valde att kräva underlag (se nedan).
- Loggen sade att ett kvitto med flera momssatser bokförs på fliken Fri, men där får raderna ingen momskod. Nu säger den att det bokförs som ett verifikat per sats på fliken Kvitto.
- Inte ändrat: en tom beskrivning visas först när datumet och raderna är rätt, så ägaren kan behöva rätta formuläret i två omgångar. Regeln om beskrivningen finns i kärnan, och formuläret skulle annars behöva en egen kopia av den.
- Inte ändrat: rättelserna ovan har inga tester som misslyckas utan dem, fast regel 33 säger att en buggfix bör ha det. Fönstren har inget testprojekt, eftersom de bara kan köras på Windows medan testerna körs även på Linux, och skärmbilderna prövar inte tangenterna eller ett andra tryck.

Efter den andra granskningen med `/simplify`, på rättelserna från buggranskningen:

- Spärren mot ett andra tryck på Bokför sparade datumet och betalsättet från bokföringen och jämförde formuläret med dem. Nu är knappen gråtonad tills något finns att bokföra: på Kvitto när beskrivningen, kvittot eller underlaget har något i sig, och på Fri när raderna balanserar, som förut. Det tömda formuläret har inget av det, så spärren behövs inte.
- Formuläret töms för nästa verifikat i en egen metod. Meningen som ber om underlag är kortare, "Bifoga underlaget innan du bokför.", eftersom tipset ovanför listan redan ger exemplen. Kommentarerna om Ctrl+Enter och om var markören hamnar står på ett ställe var.
- Effektivitetsgranskaren hittade inget som var värt att ändra.
- Kravet på underlag fanns då bara i formuläret. Granskaren föreslog att bokföringsfilen skulle upprepa det om ägaren ville behålla kravet. Det gjordes efter ägarens svar, se nedan.

Den sista buggranskningen med `/code-review`, på ändringarna efter den andra granskningen med `/simplify`, hittade inga fel. En kommentar sade att Bokför på Kvitto går att trycka på så snart något är ifyllt, fast datumet och vem som betalade inte räknas. Den säger nu vilka fält som räknas. Granskaren påpekade också att Ctrl+Enter i ett tomt formulär inte gör något synligt. Det är avsiktligt: knappen är gråtonad, som på fliken Fri när raderna inte balanserar.

Efter ägarens beslut om underlag:

- Ägaren valde att kräva underlag. Bokföringsfilen vägrar nu att bokföra ett verifikat utan minst ett underlag, så att inget annat sätt att bokföra kan gå förbi formuläret. Underlagen är inte längre valfria i metoden som bokför, och en tom lista ger samma slags fel som ett okänt underlag. Formuläret frågar först och säger det vid listan med underlag, som förut.
- Kontrollen ligger i programmets kod och inte i en trigger i filen, eftersom kopplingarna till underlagen skrivs efter verifikatet. Kopplingarna kan aldrig tas bort, så ett verifikat som bokfördes med underlag behåller det.
- En rättelse bokförs utan bifogad fil, eftersom den är bolagets egen verifikation och hänvisar till verifikatet den rättar. Regeln i bokföringslagen (2 kap. 5 §), källorna och vad som är ägarens eget val står i `docs/regler.md`. Hur en rättelse ska synas som godkänd när en enda person bokför är kvar att kontrollera.
- Testerna för bokföringsfilen som handlar om annat än underlag bokför med ett påhittat kvitto. Ett nytt test visar att ett verifikat utan underlag vägras, och det misslyckas utan ändringen.
- Granskningen med `/simplify` hittade inget att ändra i koden, men två kommentarer: den ena sade att filen upprepar regeln som dess triggers gör, fast ingen trigger håller den, och den andra förklarade rättelsen på fel ställe. Båda är rättade, och testet för ett vägrat verifikat kontrollerar nu också att kvittot väntar i inkorgen.
- Buggranskningen med `/code-review` hittade inga fel. Den påpekade att `docs/regler.md` lät som att lagen kräver ett bifogat underlag till varje verifikat, fast det är ägarens val och en rättelse bokförs utan, och att loggen fortfarande sade att kravet bara fanns i formuläret. Båda är rättade.
