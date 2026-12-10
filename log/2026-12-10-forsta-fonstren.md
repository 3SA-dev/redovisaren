# 2026-12-10: De första fönstren

Steg 1 i planen "De första fönstren i Redovisaren": bokföringsfilen och kontoplanen.

- Programmet startar på en startsida där du skapar en ny bokföringsfil eller öppnar en som finns. Filen som var öppen sist öppnas igen när programmet startar nästa gång.
- En ny fil får bolagets namn och FO-nummer, den första räkenskapsperioden och de fyra konton som momsen och de två första betalsätten bokförs på: bankkontot, skulden till dig, ingående moms och utgående moms. Programmet vägrar spara filen i en mapp som OneDrive synkar.
- Kontoplanen: du lägger till konton, ändrar allt i ett konto som inget är bokfört på eller tar bort det, och byter namn på ett använt konto eller gör det inaktivt. Ett använt kontos nummer och typ ligger fast.
- Inställningarna: bolagets namn och FO-nummer, momskontona och betalsätten.
- Varje fel visas som en mening bredvid fältet det gäller, aldrig bara som en färg.
- Kärnan kontrollerar ett nytt kontos nummer och namn, att en räkenskapsperiod är högst 18 månader (vero.fi, se `docs/regler.md`) och datum som skrivs som d.m.åååå.
- Bokföringsfilen låter ett oanvänt konto få nytt nummer och ny typ, eller tas bort. Filens egna triggers hindrar att ett använt konto ändrar nummer eller typ eller tas bort.
- Skärmbildsverktyget går igenom programmet steg för steg med det påhittade bolaget från testerna.
- Tabellernas version är fortfarande 1 trots ändringarna, eftersom ingen tidigare version av programmet kunde skapa en bokföringsfil.

Efter granskningen med `/simplify` (fyra granskare: återanvändning, förenkling, effektivitet och om problemen löses på rätt nivå):

- När ett oanvänt konto får nytt nummer flyttar filen själv inställningarna till det nya numret (`ON UPDATE CASCADE`). Det ersatte att programmet lade till ett nytt konto, skrev om inställningarna och tog bort det gamla kontot.
- Samma kontroll av upptagna kontonummer används när ett konto läggs till och när det ändras, och ett test täcker den.
- När bokföringen i en fil bryter mot en regel säger felet med ett typat värde vilken verifikation det gäller. Programmet letar inte längre i ett inre undantag.
- Resurserna genereras före varje kompilering. Det täcker den tillfälliga kopia av projektet som WPF kompilerar först, utan att bero på en intern WPF-egenskap.
- Upprepade texter slogs ihop, rubriker och rader delar sina bredder, och klasser som aldrig ändras är vanliga klasser.
- Inte ändrat: bokföringsfilen kastar fortfarande undantag när ett använt konto ändras på ett förbjudet sätt, eftersom fönstren inte låter dig göra det. OneDrive-kontrollen görs bara när en fil skapas. Kontonumren i verifikationsraderna har inget index, eftersom det inte märks med ett litet bolags bokföring.

Efter buggranskningen med `/code-review`:

- En räkenskapsperiod som började nära år 9999 gav ett oväntat fel i stället för en kontroll. Nu kontrolleras den, och ett test skyddar fallet.
- Ett gammalt fel- eller statusmeddelande i kontoplanen stod kvar efter nästa försök. Nu töms de först.
- Rutan för oväntade fel säger att texten efter meningen är en teknisk beskrivning för felsökning.
- Inte ändrat: två fynd gällde filer från en tidigare version, och sådana filer finns inte. Ett fynd om mellanslag runt kontonamn stämde inte, eftersom kontot tar bort dem självt. Att två startkonton med samma nummer bara upptäcks när ett annat fel i det första är rättat lämnades, eftersom det kräver två fel samtidigt.
