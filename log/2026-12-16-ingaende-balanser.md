# 2026-12-16: Ingående balanser

Steg 2 i planen "De första fönstren i Redovisaren": de ingående balanserna.

- Till vänster finns nu Ingående balanser, först i listan och den del som visas när filen öppnas, i den ordning som planen anger. Verifikationer kommer före den i nästa steg.
- Sidan är en tabell med alla aktiva balanskonton och deras saldon per den första dagen i filens första räkenskapsperiod. Varje saldo skrivs i debet eller i kredit, och ett konto utan saldo lämnas tomt. Ett inaktivt konto som har ett sparat saldo visas också, så att inget sparat saldo försvinner när balanserna sparas igen.
- Under tabellen visas summan av varje kolumn och en mening om skillnaden mellan debet och kredit, medan du skriver. Ett fält som inte är ett belopp räknas inte med, och då säger meningen att skillnaden inte kan räknas ut.
- Balanserna sparas bara när debet och kredit går jämnt ut och varje rad har högst ett belopp, utan minustecken. Fel visas som en mening under raden, och en mening vid knappen säger att inget sparades. Efter sparandet visas beloppen som programmet skriver dem, till exempel 3 000,00 i stället för 3000.
- Sidan förklarar var saldona kommer ifrån, och att räkenskapsperiodens vinst eller förlust i bokslutet räknas ihop med saldot på kontot för vinst eller förlust från tidigare räkenskapsperioder. Namnen på posterna är desamma som i balansräkningens schema på finlex.fi. Programmet kontrollerar inte den regeln, det är en förklaring.
- Kärnan har fått `DebitCredit`, det enda stället som gör om debet och kredit till ett belopp med tecken och tillbaka. Den har tester för tecknet, tomma fält och nollor, minusbelopp, belopp i båda kolumnerna och att ett skrivet belopp läses tillbaka lika. Verifikationsraderna i steg 3 ska använda den också.
- Listen under sidan, med meddelandena och spara-knappen, är nu en stil som inställningarna och de ingående balanserna delar. Tiden i "sparades kl. 16.42" skrivs på ett ställe.
- Startsidan och listan till vänster säger nu att verifikat kommer i nästa version.
- Skärmbildsverktyget skriver in påhittade balanser: först med ett fel av varje slag, sedan med två siffror som bytt plats, och sist rätt. Skärmbilderna efter dem har fått nya nummer.

Efter granskningen med `/simplify` (fyra granskare: återanvändning, förenkling, effektivitet och om problemen löses på rätt nivå):

- Kärnan vägrade varje ingående balans på ett inaktivt konto, också en som inte hade ändrats. När ett konto med saldo hade gjorts inaktivt, till exempel ett avslutat bankkonto, gick inga andra balanser att spara igen förrän kontot gjordes aktivt. Nu behåller ett inaktivt konto sitt saldo, och bara ett nytt eller ändrat saldo vägras. Två tester skyddar det.
- Ett saldo på noll räknas som inget saldo redan innan reglerna kontrolleras, så en tömd rad tar bort saldot, också på ett inaktivt konto.
- Ett belopp som skrivs in läses bara upp till 999 999 999 999,99 €. Annars kunde två orimligt stora belopp få summorna att flöda över, och då visade programmet rutan för oväntade fel. Ett test skyddar gränsen.
- Summorna av kolumnerna räknas i kärnan (`DebitCredit.Totals`), där de testas, och meningen om skillnaden finns i `Texts`. Verifikationerna i steg 3 kan använda båda.
- Raderna i tabellen är enklare: sidan lyssnar på ändringar i raderna, i stället för att varje rad får en metod att anropa.
- Ett test som läste tillbaka skrivna belopp i en slinga togs bort, eftersom det mest upprepade ett test för `Money`.
- Inte ändrat: sidan läser hela årets bokföring för att få de ingående balanserna, vilket inte märks förrän det finns många verifikationer. Status, problem och spara-knappens kommando finns både i inställningarna och här, eftersom en gemensam basklass för två sidor vore mer kod än den sparar. Tabellens fyra kolumner står tre gånger i sidans XAML, eftersom WPF inte kan dela kolumner mellan flera rutnät.

Efter buggranskningen med `/code-review`:

- I en låst räkenskapsperiod kunde sidan först be om rättelser av raderna eller av skillnaden och säga att perioden är låst först efteråt, eller inte alls. Nu säger den det direkt. Låsning kommer i fas 2, så det kan inte hända ännu. Det finns inget test för det, eftersom fönstren saknar testprojekt.

Efter skärmbilderna från Windows i CI:

- Rubrikerna och summorna i beloppskolumnerna slutade 2 bildpunkter till höger om siffrorna i fälten, eftersom WPF håller 2 bildpunkter fritt inne i varje textruta. Nu slutar de på samma ställe. Granskningen med `/simplify` ledde till att kommentaren räknar upp varifrån talet 7 kommer. `/code-review` hittade inget.
