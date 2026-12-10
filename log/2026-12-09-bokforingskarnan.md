# 2026-12-09: Bokföringskärnan och programskelettet

- Lösningen satt upp: .NET 10, WPF-program, bokföringskärna utan beroenden, tester och CI.
- Kärnan: belopp i cent, konton, räkenskapsperiod, verifikationer som måste balansera, löpande nummer utan luckor, rättelseverifikationer, låsning av räkenskapsperiod.
- Moms: satser med giltighetsdatum från 1.1.2024, momskoder för inhemska köp och försäljningar, momsfritt och utländska tjänster med omvänd moms (samma för EU och utanför EU eftersom bolaget är åländskt).
- Programfönstret visar bara att grunden finns. Det går inte att bokföra i programmet än.
