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

Efter skärmbilderna från Windows i CI:

- I kontoplanen behövde formuläret för ett använt konto en rullningslist i fönstrets startstorlek, och rullningslisten skar av slutet av kryssrutan "Kontot är aktivt". Nummer och namn står nu på samma rad, kryssrutans text radbryts, och texten om ett använt konto upprepar inte längre det som kryssrutan säger.
- Listor är vita under raderna i stället för grå.
- Fönstret startar inte större än huvudskärmens arbetsyta. Ett centrerat fönster som är högre än skärmen får annars namnlisten ovanför skärmens överkant, där den inte går att dra i.
- Skärmbilderna visar de formulär som rullar i sin helhet, och de ritas i storleken på fönstrets insida, utan namnlist och ram.

Efter granskningen av de ändringarna med `/simplify` och `/code-review`:

- Kryssrutans text är fortfarande en sträng, så att en skärmläsare får rutans namn. Listans kant behåller WPF:s färg, som syns tydligare mot vitt än den ljusa linjen.
- Fönstrets minsta storlek begränsas också, eftersom den annars vinner över startstorleken.
- Inte ändrat: felen för nummer och namn står under båda fälten, eftersom varje fel säger vilket fält det gäller. På en dator med flera skärmar används huvudskärmens storlek, eftersom skärmen som fönstret öppnas på bara går att få fram med anrop direkt till Windows. Skärmbilderna kan vara några bildpunkter större än fönstrets verkliga insida.

Efter skärmbilderna av hela formulären:

- Felen för ett startkonto står direkt under dess fält. Förut hamnade de under de två eller tre raderna som förklarar kontot, långt från fälten. Förklaringarna har också fått mer plats.
- Formuläret för en ny fil och inställningarna är högre än fönstret. Knapparna och det de gjorde ligger nu i en list under formuläret som inte rullar bort, så att ett klick eller Enter aldrig ser ut att inte göra något. Listen kommer efter fälten, så att Tab når fälten först.
- När filen inte skapas eller inställningarna inte sparas säger en mening i listen det, och att felen visas ovanför.
- Meddelandet om sparade inställningar säger när de sparades ("Inställningarna sparades kl. 16.42."), eftersom det syns kvar medan fälten ändras igen.

Granskningen av de ändringarna med `/simplify` och `/code-review` ledde till listen som inte rullar bort, att Tab når fälten före knapparna, en egen mening för varje formulär och tiden i meddelandet. Inte ändrat: markören flyttas inte till det första fältet med fel, eftersom det kräver mer kod och listen redan säger vad som hände. Meddelandena i listen läses inte upp av en skärmläsare när de ändras. Att inställningarna inte kan skrivas, till exempel på en skrivskyddad disk, visar fortfarande rutan för oväntade fel, som tidigare.

Efter ägarens provkörning på Windows:

- Långa kontonamn klipptes av i kontoplanens lista, till exempel "Utgående moms, omvänd skatteskyldighet". Kolumnerna för nummer, typ och status är nu lika breda som sin text, namnet får resten av bredden, och ett namn som ändå inte får plats radbryts i stället för att klippas av. Namnfältet i formuläret radbryts också.
- Skärmbilderna lägger till två påhittade konton med långa namn, så att det syns hur listan och formuläret visar dem.

Granskningen med `/simplify` ledde till att skärmbildsverktyget lägger till kontona med tre anrop i stället för en lista och en slinga, och att det längsta namnet läggs till sist, så att det är det valda kontot och formulärets radbrytning också syns. `/code-review` hittade inget. Inte ändrat: kolumnerna mäts efter de rader som syns, så i en lång kontoplan kan typkolumnen bli lite bredare när man rullar. Vid fönstrets minsta bredd radbryts långa namn mitt i ord. Listrutorna under Inställningar visar fortfarande bara början av ett långt kontonamn när de är stängda.
