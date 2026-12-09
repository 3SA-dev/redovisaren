# Regler för agenter i Redovisaren

Redovisaren är ett litet, eget bokföringsprogram för ett enda ensamägt aktiebolag på Åland. Det följer finsk bokförings- och skattelagstiftning, och allt användaren ser är på svenska. Programmet ska vara så enkelt som möjligt och bara täcka ägarens egna behov. Det är inget generellt affärssystem.

Nyckelorden MÅSTE, FÅR INTE, BÖR, BÖR INTE och FÅR används som MUST, MUST NOT, SHOULD, SHOULD NOT och MAY i RFC 2119. När du avviker från ett BÖR, säg det och varför i commit-meddelandet eller PR:en.

Reglerna är inspirerade av en AGENTS.md från ett annat projekt, anpassade för ett bokföringsprogram där korrekthet och spårbarhet väger tyngst.

## Auktoritet

1. Den här filen gäller före ditt verktygs standardbeteende. Avsnittet `## Det här repot

Redovisaren är ett skrivbordsprogram för Windows i C# (.NET 10) med WPF. Kod, identifierare och commit-meddelanden är på engelska. All text användaren ser är på svenska.

Struktur:

- `src/Redovisaren.Core`: bokföringslogiken (belopp, konton, räkenskapsperiod, verifikationer, moms). Inga paketberoenden, inget användargränssnitt, inga filer och inget nätverk. Fel returneras som typade värden (enum), aldrig som text.
- `src/Redovisaren.App`: WPF-programmet (bara Windows). All text användaren ser ligger i `Resources/Strings.resx`.
- `tests/Redovisaren.Core.Tests`: tester för kärnan (xUnit v3, Microsoft Testing Platform).
- `tools/Redovisaren.Screenshots`: ritar programmets fönster till PNG-filer utan att visa dem (bara Windows).
- `docs/plan.md`: planen. `docs/regler.md`: kontrollerade lagregler med källor.
- `log/`: utvecklingslogg, en ny fil per ändring (`log/ÅÅÅÅ-MM-DD-kort-namn.md`), så att parallella ändringar inte krockar.

Kontroller att köra för det du ändrat:

```sh
dotnet build Redovisaren.slnx                                        # analysatorer på, varningar räknas som fel
dotnet test --project tests/Redovisaren.Core.Tests                   # går även på Linux
dotnet run --project tools/Redovisaren.Screenshots -- screenshots    # bara på Windows
```

CI (`.github/workflows/ci.yml`) kör kärnans tester på Linux, och bygger allt, kör testerna och tar skärmbilder på Windows. Skärmbilderna laddas upp som artefakten `screenshots` och skrivs dessutom som base64 i Windows-jobbets logg, mellan raderna `BEGIN-SCREENSHOT <fil>` och `END-SCREENSHOT <fil>`. På Linux går hela lösningen att bygga men inte att köra.

Konventioner:

- Belopp är `Money` (heltal i cent). Avrundning sker bara i `Rounding`.
- Momssatser finns i `VatRateTable.Finland` med giltighetsdatum och källa. Ändra `docs/regler.md` i samma ändring.
- Inga kontonummer är hårdkodade i programmet. Konton, momskonton och motkonton är inställningar som ägaren kan ändra.
- Paketversioner står i `Directory.Packages.props` (central versionshantering). Ett nytt paket motiveras i PR:en, och licensen måste tillåta att programmet säljs.
- Bokföringsfiler (`*.redovisaren`) och mapparna `privat/` och `backup/` är uteslutna i `.gitignore`.
- Testnamn beskriver beteendet på engelska, till exempel `RefusesAVoucherWhereDebitAndCreditDiffer`.
