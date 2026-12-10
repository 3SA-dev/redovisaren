# 2026-12-09: Bokföringsfilen

- Ingående balanser i bokföringskärnan: bara balanskonton, måste gå jämnt ut, kan inte ändras i en låst period.
- Bolagsinställningar: bolagets namn, FO-nummer, momskonton och betalsätt (till exempel "Bolagets bankkonto" och "Betalt privat"), som alla kan ändras.
- Bokföringsfilen: en SQLite-fil per bolag med konton, räkenskapsperioder, verifikationer, ingående balanser och kvitton. Filen själv vägrar ändra eller ta bort bokförda verifikationer, låsa upp en låst period eller ta bort ett kvitto som hör till en verifikation. Allt kontrolleras igen när filen öppnas, och en fil kan bara vara öppen på ett ställe i taget.
- Kvitton väntar i en inkorg tills de bokförs. Samma kvitto sparas bara en gång, och programmet vet vilka verifikationer det redan hör till.
- Backup: en komplett kopia av filen kan skrivas medan den är öppen.
- CLAUDE.md: nya regler om läsbar kod, att inte upprepa kod och att granska varje ändring före en PR.

Efter granskningen med `/simplify` (fyra granskare: återanvändning, förenkling, effektivitet och om problemen löses på rätt nivå):

- CLAUDE.md hade tappat regel 2–37 när avsnittet "Det här repot" fylldes i. De är tillbaka, och rättelsen ligger också i PR 1.
- Bokföringsfilen håller inget eget minne längre: allt läses från filen när det behövs och varje ändring skrivs i en transaktion. Därmed försvann tre olika sätt att återställa minnet efter ett misslyckat skrivförsök.
- Kärnan skiljer på regler som alltid gäller för en bokförd verifikation och regler som bara gäller när något nytt bokförs (öppen period, aktiva konton). Det tog bort ett trick där perioden tillfälligt låstes upp.
- Filen kontrollerar nu själv att en verifikation balanserar och har minst två rader när den skrivs, och att den sedan inte får fler rader. Det ersatte en kolumn med radantal.
- Kvittots innehåll ligger sist i tabellen, så att listan över kvitton inte läser in själva bilderna.
- CI körs bara på Windows, där allt testas, och en körning avbryts när en nyare push till samma PR kommer.
- Testkonton och testhändelser finns på ett ställe för båda testprojekten.

Efter buggranskningen med `/code-review` (tio fynd, alla rättade):

- En rättelse gick inte att bokföra om ett av verifikationens konton hade gjorts inaktivt efteråt. Nu går det, eftersom rättelsen bara vänder på rader som redan är bokförda.
- Ett underlag kunde kopplas till en verifikation i en låst period. Nu vägrar både programmet och filen.
- Ett underlag kan höra till flera verifikationer, till exempel ett kvitto som bokförs på nytt efter en rättelse, eller ett kontoutdrag bakom flera bankavgifter.
- Ett konto som inställningarna använder som momskonto eller betalsätt kan inte göras inaktivt, och inställningarna tar inte emot inaktiva konton.
- När bokföringen i en fil bryter mot en regel säger felet vilken verifikation och vilken regel det gäller, som typade värden, så att programmet kan förklara det på svenska.
- En skrivskyddad fil gick att öppna, och felet kom först vid första bokföringen. Nu säger programmet det direkt. En skadad fil eller en fil från ett annat program ger ett begripligt fel, och filen från det andra programmet lämnas orörd.
- En backup skrev över det som redan fanns på målet, till exempel ett annat bolags fil. Nu skriver varken en ny fil eller en backup över något, och bara en fil som programmet själv har börjat skriva tas bort om något går fel.

Efter en andra buggranskning av själva rättelserna:

- Låset på filen kunde misslyckas utan att något sades, om ett annat program läste filen just då. SQLite-biblioteket rapporterar inte fel i en sats som kommer efter en sats som returnerar rader. Nu körs varje sats för sig och varje fel rapporteras.
- En ny fil hålls låst från början, och om något går fel när en ny fil eller en backup skrivs döljer städningen aldrig det första felet.
- När filen öppnas prövar programmet att skriva (och ångrar det direkt), så att en skrivskyddad fil eller mapp upptäcks innan något bokförs.

Efter en andra granskning med `/simplify`, av rättelserna:

- Om en ny fil eller en backup inte kan skrivas klart, till exempel för att disken är full, säger programmet det med samma fel som när en fil inte kan öppnas, och den halvfärdiga filen tas bort.
- Ett värde i filen som programmet inte kan läsa, till exempel ett datum som inte finns, ger alltid felet "skadad fil", var i filen det än står.
- Kopplingen mellan underlag och verifikationer går snabbt att slå upp åt båda hållen.
- Testerna har färre upprepningar: en hjälpmetod för felens typ och en för att skapa en fil på en viss plats.

Efter en sista buggranskning av städningen:

- Städningen hade gjort att en fil med belopp som inte går att summera, något som bara ett annat program kan skriva, gav ett okontrollerat fel när den öppnades. Nu säger programmet att filen är skadad, och ett test skyddar fallet.

Efter första körningen i CI på Windows:

- En backup som inte kunde skrivas på Windows gav ett okontrollerat fel i stället för "ingen åtkomst". SQLite rapporterar där en utökad felkod (526) som programmet inte kände igen. Nu läses alltid grundkoden ur felkoden. Testet som hittade felet går bara att få att misslyckas på Windows, där CI kör det.
