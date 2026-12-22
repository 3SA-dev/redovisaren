# 2026-12-22: Nytt konto i Fakturering

Saknades kontot för kundfordringar, eller för försäljningen, i kontoplanen gick det inte att välja i Fakturering, och inställningarna kunde inte sparas utan det. Ägaren fick lämna sidan och lägga till kontot under Kontoplan, och då försvann det som redan var skrivet i Fakturering.

- Bredvid listorna för försäljningen och för kundfordringarna finns nu knappen Nytt konto…, som öppnar ett litet formulär under listan med nummer och namn. Kontot läggs till i kontoplanen direkt och väljs i listan, och det som är skrivet på sidan finns kvar tills inställningarna sparas.
- Kontot får den typ som listan tar och den rad i bokslutet som ett sådant konto har: en intäkt på raden Omsättning för försäljningen och en tillgång på raden Fordringar för kundfordringarna. Formuläret säger det, och raden kan ändras senare under Kontoplan. Raden för försäljningen är kontrollerad mot bokföringslagen 4 kap. 1 § (docs/regler.md).
- Namnet är Försäljning eller Kundfordringar från början och kan ändras. Ett nummer som ett annat konto har vägras med samma fel som under Kontoplan.
- Enter i formuläret lägger till kontot i stället för att spara inställningarna, och Esc eller Avbryt stänger det. Markören går till numret när formuläret öppnas och tillbaka till listan när kontot är tillagt.
- Alla listor med konton på sidan görs om när ett konto läggs till, också listorna för momsen och betalsätten, och det som är valt i dem står kvar. Har något skrivits i formuläret utan att kontot lagts till frågar programmet innan det försvinner, som för resten av sidan. Lämnar ägaren sidan utan att spara säger frågan att kontona som redan lagts till finns kvar i kontoplanen, eftersom de sparas direkt.
- Hjälptexterna i Fakturering och på sidan Fakturor säger att ett konto som saknas läggs till med Nytt konto, i stället för under Kontoplan först.
- Skärmbildsverktyget lägger till kontot för kundfordringar på det nya sättet, först med numret på ett annat konto, och tar en bild av formuläret.
