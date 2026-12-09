# 2026-12-09: Bokföringsfilen

- Ingående balanser i bokföringskärnan: bara balanskonton, måste gå jämnt ut, kan inte ändras i en låst period.
- Bolagsinställningar: bolagets namn, FO-nummer, momskonton och betalsätt (till exempel "Bolagets bankkonto" och "Betalt privat"), som alla kan ändras.
- Bokföringsfilen: en SQLite-fil per bolag med konton, räkenskapsperioder, verifikationer, ingående balanser och kvitton. Filen själv vägrar ändra eller ta bort bokförda verifikationer, låsa upp en låst period eller ta bort ett kvitto som hör till en verifikation. Allt kontrolleras igen när filen öppnas, och en fil kan bara vara öppen på ett ställe i taget.
- Kvitton väntar i en inkorg tills de bokförs. Samma kvitto sparas bara en gång, och programmet vet vilken verifikation det redan hör till.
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
