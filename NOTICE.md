# Herkunft und Lizenzen

BankPdfReaders ist ein unabhängiges Projekt. Es stammt nicht von Portfolio Performance oder Andreas Buchen
und wird von ihnen weder betreut noch unterstützt. Der Quellcode steht unter
<https://github.com/korneliuscode/BankPdfReaders>.

Das ganze Repository steht unter der [Eclipse Public License 1.0](https://www.eclipse.org/legal/epl-v10.html)
(`LICENSE`). Es wird ohne jede Gewährleistung bereitgestellt, wie die Lizenz in Abschnitt 5 und 6 sagt.

## Portfolio Performance

Copyright (c) Andreas Buchen and the Portfolio Performance contributors.
<https://github.com/portfolio-performance/portfolio>, Eclipse Public License 1.0.

- `src/Generated/` und `tests/Generated/` sind automatisch nach C# übersetzte Quellen von Portfolio
  Performance, Stand: Commit in `tools/transpiler/PP_COMMIT`. Jede Datei nennt im Kopf ihre Quelldatei.
  Geändert gegenüber dem Original ist nur die Sprache (Java nach C#); was dabei wegfällt oder ersetzt wird
  (die Online-Suche nach Krypto-Werten, eine anonyme Klasse), steht in `tools/transpiler/known.txt`.
- `src/Runtime/Model.cs`, `src/Runtime/Extractor.cs` und `tests/ImportChecks.cs` sind von Hand nach C#
  portierte Teile von Portfolio Performance.
- `tests/TestData/` sind die anonymisierten Testtexte von Portfolio Performance, unverändert kopiert.

## Eigene Teile

Copyright (c) the BankPdfReaders contributors, Eclipse Public License 1.0: alle übrigen Dateien, darunter
`src/Extensions/`, `src/Checks/`, `src/Import/`, `src/PdfText/`, die Java-Laufzeit in `src/Runtime/`,
`tools/` und die Tests außerhalb von `tests/Generated/`.

## Fremde Bibliotheken und Vorbilder

Nicht im Repository enthalten, sondern als Paket oder Werkzeug bezogen:

| Komponente | Verwendung | Lizenz |
|---|---|---|
| [PdfPig](https://github.com/UglyToad/PdfPig) | liest die PDF-Dateien (NuGet) | Apache License 2.0 |
| [xUnit.net](https://github.com/xunit/xunit) | Tests (NuGet) | Apache License 2.0 |
| [JavaParser](https://github.com/javaparser/javaparser) | liest beim Übersetzen die Java-Quellen | Apache License 2.0 oder LGPL 3.0 |

Nachgebildet, ohne Code zu übernehmen:

- `src/PdfText/PdfTextStripper.cs` legt den Text nach den Regeln von
  [Apache PDFBox](https://pdfbox.apache.org/) `PDFTextStripper` aus (Apache License 2.0,
  Copyright The Apache Software Foundation).
- `tests/Hamcrest.cs` bietet den Teil der Schnittstelle von [Hamcrest](https://hamcrest.org/)
  (BSD 3-Clause), den die übersetzten Tests aufrufen, neu geschrieben.

## Marken

Die Namen von Banken, Brokern und Produkten in Dateien und Texten benennen nur, wessen Dokumente ein Reader
liest. Alle Marken gehören ihren Inhabern; das Projekt steht mit keinem von ihnen in Verbindung.
