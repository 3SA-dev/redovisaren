# 2026-12-09: Bokföringsfilen

- Ingående balanser i bokföringskärnan: bara balanskonton, måste gå jämnt ut, kan inte ändras i en låst period.
- Bolagsinställningar: bolagets namn, FO-nummer, momskonton och betalsätt (till exempel "Bolagets bankkonto" och "Betalt privat"), som alla kan ändras.
- Bokföringsfilen: en SQLite-fil per bolag med konton, räkenskapsperioder, verifikationer, ingående balanser och kvitton. Filen själv vägrar ändra eller ta bort bokförda verifikationer, låsa upp en låst period eller ta bort ett kvitto som hör till en verifikation. Allt kontrolleras igen när filen öppnas, och en fil kan bara vara öppen på ett ställe i taget.
- Kvitton väntar i en inkorg tills de bokförs. Samma kvitto sparas bara en gång, och programmet vet vilken verifikation det redan hör till.
- Backup: en komplett kopia av filen kan skrivas medan den är öppen.
- CLAUDE.md: nya regler om läsbar kod, att inte upprepa kod och att granska varje ändring före en PR.
