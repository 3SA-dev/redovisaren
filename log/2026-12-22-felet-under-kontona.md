# 2026-12-22: Felet under kontona i Fakturering

Sparade ägaren inställningarna innan kontot för kundfordringar fanns, stod "Välj ett konto." kvar under listorna i Fakturering också sedan kontot hade lagts till med Nytt konto och var valt. Felen på sidan kontrolleras när den sparas, så felet försvann först vid nästa försök att spara.

- När ett konto väljs i listan för försäljningen eller för kundfordringarna kontrolleras felet under kontona igen. Det står kvar bara medan ett konto fortfarande saknas, och nästa försök att spara säger om det valda kontot går att använda.
- När ett konto läggs till med Nytt konto försvinner också raden "Inställningarna sparades inte." längst ner, eftersom den oftast gällde kontot som saknades. Nästa försök att spara kontrollerar hela sidan igen. Väljs ett konto som redan finns står raden kvar tills sidan sparas igen, som efter andra rättelser på sidan.
- Felen under momskontona och betalsätten står kvar tills sidan sparas igen, som förut. De listorna har ingen Nytt konto-knapp.
- Skärmbildsverktyget försöker nu spara innan kontot för kundfordringar finns, kontrollerar att felet visas och att felet och raden längst ner försvinner när kontot har lagts till.
