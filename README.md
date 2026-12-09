# Redovisaren

Ett litet, eget bokföringsprogram för ett ensamägt åländskt aktiebolag. Programmet följer finsk bokförings- och skattelagstiftning, och all text i programmet är på svenska.

- Plan: [docs/plan.md](docs/plan.md)
- Kontrollerade lag- och skatteregler med källor: [docs/regler.md](docs/regler.md)
- Regler för den som utvecklar (människa eller AI): [CLAUDE.md](CLAUDE.md)

Bokföringsdata hör aldrig hemma i det här repot.

## Köra programmet

1. Installera [Visual Studio 2026 Community](https://visualstudio.microsoft.com/vs/community/) med arbetsbelastningen **.NET-skrivbordsutveckling**.
2. Öppna `Redovisaren.slnx` och tryck F5. Projektet `Redovisaren.App` är programmet.

Från kommandoraden på Windows: `dotnet run --project src/Redovisaren.App`.

## Testa

```sh
dotnet test --project tests/Redovisaren.Core.Tests
```

Testerna för bokföringskärnan går även på Linux och Mac.
