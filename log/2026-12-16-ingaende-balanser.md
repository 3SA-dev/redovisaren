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
