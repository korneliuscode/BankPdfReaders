# BankPdfReaders

Liest Belege von Banken und Brokern als PDF in .NET: die PDF-Reader von
[Portfolio Performance](https://github.com/portfolio-performance/portfolio) (PP), mechanisch von
Java nach C# übersetzt und mit allen ihren PP-Tests, auf einer Textschicht über
[PdfPig](https://github.com/UglyToad/PdfPig), die den Text so liefert wie PDFBox in PP.

Enthalten sind heute die Reader für **Consorsbank** und **DAB**.

## Aufbau

| Ordner | Inhalt | Von Hand geändert? |
|---|---|---|
| `src/Generated/` | übersetzter Parser-Rahmen (`PDFParser`, `AbstractPDFExtractor`, `ExtractorUtils`, …), die Reader `ConsorsbankPDFExtractor` und `DABPDFExtractor`, Meldungstexte und Währungen | nie, wird neu erzeugt |
| `src/Runtime/` | Java-Bibliothek unter Java-Namen (Collections, Regex, BigDecimal, Datum, Zahlenformate) und ein schlankes PP-Modell | ja |
| `src/PdfText/` | Text aus dem PDF (PdfPig) im Layout von PDFBox | ja |
| `tests/Generated/` | übersetzte PP-Tests und Prüf-Matcher | nie, wird neu erzeugt |
| `tests/TestData/` | Testtexte von PP | nie, wird kopiert |
| `tools/transpiler/` | Übersetzer (JavaParser) und seine Einstellungen `known.txt` | ja |
| `tools/belege/` | Kommandozeile zum Ausprobieren mit echten PDFs | ja |

## Prüfen

```bash
dotnet test tests/PdfBelege.Tests.csproj
```

Ergebnis heute: 216 von 216 Tests grün (134 Consorsbank, 82 DAB), dieselbe Zahl wie in PP.

## Echte Belege ausprobieren

```bash
dotnet run --project tools/belege -- read Belege/*.pdf
```

Zeigt je Datei, welcher Reader sie erkennt, und die gelesenen Buchungen mit Datum, Betrag,
Stück, Wertpapier, Steuern und Gebühren. Weitere Befehle:

| Befehl | zeigt |
|---|---|
| `text <datei.pdf>` | den Text, wie die Reader ihn sehen |
| `compare <datei.pdf> <debug.txt>` | jede Zeile des Texts, den PP unter **Datei › Importieren › Debug: Text aus PDF extrahieren** speichert: gleich, nur Leerzeichen anders, anders aufgeteilt oder anders |
| `glyphs <datei.pdf>` | jede Glyphe mit den Feldern von PDFBox' `TextPosition`, zum Vergleich Glyphe für Glyphe mit PDFBox |

Belege enthalten persönliche Daten: Sie gehören nie in dieses Repository, auch nicht ihre Texte.

## Neu übersetzen

Nach einem Update von PP (Commit in `tools/transpiler/PP_COMMIT` anpassen):

```bash
export PP_SRC=<checkout>/name.abuchen.portfolio/src/name/abuchen/portfolio
export PP_TESTS=<checkout>/name.abuchen.portfolio.tests/src/name/abuchen/portfolio
export JAVAPARSER_JAR=<pfad>/javaparser-core-3.26.4.jar
tools/transpiler/run.sh
dotnet test tests/PdfBelege.Tests.csproj
```

Was der Übersetzer nicht ausdrücken kann, schreibt er als `#error TRANSPILE` in die Ausgabe;
der Build schlägt dann fehl, statt still falsch zu übersetzen. Sonderfälle (eine anonyme Klasse,
die Krypto-Suche von PP, Arität von Methodenreferenzen) stehen in `tools/transpiler/known.txt`.

## Lizenz

Die übersetzten Teile von PP stehen wie PP unter der Eclipse Public License 1.0 (`LICENSE`),
die Herkunft der einzelnen Teile steht in `NOTICE.md`.

## Nicht enthalten

- `AssertImportActions` (der Import in eine PP-Datei) ist leer; geprüft werden die gelesenen Werte.
- Weitere Banken: in `tools/transpiler/files.txt` und `test-files.txt` eintragen und neu übersetzen.
