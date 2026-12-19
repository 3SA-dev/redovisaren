# 2026-12-19: Frågan innan osparade ändringar försvinner

Ägaren valde 19.12 att programmet frågar innan ändringar som inte sparats försvinner, för alla sidor med formulär, som ett eget steg efter genomgången av koden och fönstren.

- Under Verifikat, Ingående balanser, Kontoplan och Inställningar frågar programmet i en egen ruta innan en annan del väljs till vänster, innan Stäng filen och innan fönstret stängs, om sidan har ändringar som inte sparats. Rutan frågar till exempel "Vill du lämna Verifikat utan att spara?" och säger "Det du har ändrat under Verifikat har inte sparats och försvinner." Knapparna är Stanna kvar och Lämna utan att spara (Stäng utan att spara när filen eller programmet stängs). Stanna kvar har markören och svarar på både Enter och Esc, så att bara ett medvetet val tar bort ändringarna.
- Det här räknas som ändringar som inte sparats:
  - Verifikat: beskrivningen, kvittots belopp, momskod och konto, underlagen och raderna på fliken Fri i formuläret för ett nytt verifikat, också medan panelen visar ett bokfört verifikat. Datumet och vem som betalade räknas inte, eftersom de står kvar från förra verifikatet. Underlag sparas i bokföringsfilen så fort de bifogas, så rutan säger då att de finns kvar.
  - Verifikat: en rättelse vars datum eller beskrivning har ändrats. Samma datum skrivet på ett annat sätt och mellanslag runt beskrivningen räknas inte.
  - Ingående balanser: en rad vars text inte är saldot i filen, också text som inte är ett belopp. Samma belopp skrivet på ett annat sätt räknas inte.
  - Kontoplan: det som skrivits eller valts i formuläret för ett nytt konto, och ett valt konto vars fält skiljer sig från kontot. Mellanslag runt nummer och namn räknas inte, eftersom kontot sparas utan dem.
  - Inställningar: allt som har ändrats sedan sidan öppnades eller sparades. Mellanslag runt det som skrivits räknas inte, eftersom inställningarna sparas utan dem.
- Väljer ägaren att stanna kvar, väljer listan till vänster den del som visas igen, och markören följer med, så att piltangenterna fortsätter därifrån.
- Skärmbildsverktyget svarar på frågan enligt ett manus och stannar om programmet frågar där inget steg väntar sig det. Varje gång verktyget lämnar en sida kontrolleras alltså också att sidan inte har något osparat. Nya kontroller: de ingående balanserna innan de sparats, ett valt konto med ändrad rad i bokslutet, ett ändrat namn under Inställningar, verifikatet från inkorgen, Stäng filen och fönstrets kryss. En ny skärmbild visar frågan, så bilderna efter den får ett högre nummer.

Det som inte stöds ännu:

- Inom en sida frågar programmet inte. Ett valt konto som har ändrats men inte sparats försvinner om ett annat konto väljs eller Nytt konto trycks. En ändrad rättelse försvinner om ett annat verifikat väljs eller om Nytt verifikat trycks (eller Ctrl+N). Formulären för ett nytt verifikat och ett nytt konto finns kvar inom sidan som förut.
- Formuläret för en ny bokföringsfil frågar inte när fönstret stängs. Avbryt tar bort det med avsikt.
- Fönstren har inget testprojekt. Skärmbildsverktyget prövar när programmet frågar och vad svaret gör, men inte rutan på skärmen, klick och tangenter i den eller att listan till vänster väljer om sin del. Det går bara att prova på Windows.
