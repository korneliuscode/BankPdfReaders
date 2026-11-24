# BankPdfReaders

Liest Belege von Banken und Brokern als PDF in .NET: die PDF-Reader von
[Portfolio Performance](https://github.com/portfolio-performance/portfolio) (PP), mechanisch von
Java nach C# übersetzt und mit allen ihren PP-Tests, auf einer Textschicht über
[PdfPig](https://github.com/UglyToad/PdfPig), die den Text so liefert wie PDFBox in PP.

Enthalten sind die 68 Reader von PP für Banken und Broker mit deutschsprachigen Wertpapierbelegen, in der
Reihenfolge, in der PDFImportAssistant sie versucht. Nicht enthalten sind Reader für Belege in anderen Sprachen,
für reine Tages- und Festgeldkonten und für Krypto-Börsen, deren Belege ohne PPs Online-Suche wenig hergeben.
Welche übersetzt werden, steht in `tools/transpiler/files.txt`.

## Aufbau

| Ordner | Inhalt | Von Hand geändert? |
|---|---|---|
| `src/Generated/` | übersetzter Parser-Rahmen (`PDFParser`, `AbstractPDFExtractor`, `ExtractorUtils`, …), alle Reader von PP, Meldungstexte und Währungen | nie, wird neu erzeugt |
| `src/Runtime/` | Java-Bibliothek unter Java-Namen (Collections, Regex, BigDecimal, Datum, Zahlenformate) und ein schlankes PP-Modell | ja |
| `src/PdfText/` | Text aus dem PDF (PdfPig) im Layout von PDFBox 3 oder 1.8 | ja |
| `src/Import/` | `PdfImport` liest wie PP mit dem Text von PDFBox 3 und, wenn kein Reader etwas findet, mit dem von PDFBox 1.8; `Receipt` ist ein Beleg in neutraler Form; `DocumentSet` liest viele Dokumente auf einmal und ordnet jedes ein | ja |
| `src/Extensions/` | eigene Reader, wo PP nicht alles liest: Kontoauszug von Consorsbank und DAB mit allen Buchungen und Salden, Depotauszug von Consorsbank mit allen Positionen, Wertpapiereingang und steuerpflichtiger Fondsumtausch von Consorsbank | ja |
| `src/Checks/` | `Calculator` prüft die gelesenen Zahlen, ohne selbst Dokumente zu lesen; `Reconciliation` hält Kontoauszüge, Belege und Depotauszüge gegeneinander | ja |
| `tests/Generated/` | übersetzte PP-Tests und Prüf-Matcher | nie, wird neu erzeugt |
| `tests/TestData/` | Testtexte von PP | nie, wird kopiert |
| `tools/transpiler/` | Übersetzer (JavaParser) und seine Einstellungen `known.txt` | ja |
| `tools/belege/` | Kommandozeile zum Ausprobieren mit echten PDFs | ja |

## Prüfen

```bash
dotnet test tests/PdfBelege.Tests.csproj
```

Ergebnis heute: 3.079 Tests grün, 17 übersprungen. Die übersprungenen sind Krypto-Tests (Bison, BSDEX, Trade Republic
und andere), die Name und Kursquelle aus PPs Online-Suche nach Coins prüfen; die Übersetzung hat keine Online-Suche,
der Name des Wertpapiers bleibt so, wie er im Dokument steht. Sie stehen mit `online` in `tools/transpiler/known.txt`.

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
| `statement <datei.pdf>` | einen Kontoauszug mit allen Buchungen und der Prüfung Saldo alt + Buchungen = Saldo neu |
| `check <dateien oder ordner>` | viele Dokumente auf einmal: was jedes ist, die Prüfungen jedes einzelnen, welche Belege zu den Wertpapierbuchungen der Kontoauszüge fehlen, und den Bestand der Depotauszüge gegen die Käufe und Verkäufe |
| `depot <datei.pdf>` | einen Depotauszug mit allen Positionen und den Prüfungen Anzahl, Summe und Stück × Kurs |
| `mask <datei.pdf>` | den Text in seiner Form: allgemeine Bankwörter bleiben, alles andere wird zu Xxxx und 9, Ziffern zu 9; so lässt sich der Aufbau eines Belegs zeigen, ohne Inhalte preiszugeben |
| `glyphs <datei.pdf>` | jede Glyphe mit den Feldern von PDFBox' `TextPosition`, zum Vergleich Glyphe für Glyphe mit PDFBox |

`text`, `depot`, `mask` und `glyphs` nehmen `1.8` als zweites Argument für den Text von PDFBox 1.8.

Belege enthalten persönliche Daten: Sie gehören nie in dieses Repository, auch nicht ihre Texte.
Lokale Messungen gehören nach `belege-lokal/`, das Git ignoriert. Mit `BANKPDF_BELEGE` (Ordner,
getrennt durch `;`) prüfen die Tests zusätzlich, dass jeder Kontoauszug darin aufgeht; sie
geben dabei nur Anzahlen aus.

## Ergänzungen

Der übersetzte Code von PP wird nie von Hand geändert, damit ein Update von PP ihn einfach neu
erzeugen kann. Was PP nicht liest, steht in eigenen Readern unter `src/Extensions/`, die nicht
vom übersetzten Code abhängen. Heute: der Kontoauszug von Consorsbank und DAB mit jeder Buchung,
auch den Wertpapierbuchungen, die PP den Abrechnungen überlässt, der Depotauszug von
Consorsbank, den PP gar nicht liest, und zwei Schreiben der Consorsbank, die Stück ohne Kauf
bewegen: der Wertpapiereingang (WERTPAPIER EINGANG) und der steuerpflichtige Umtausch einer
Fondsfusion (UMT.AUSGANG STEUERR.), der die Stück zum Kurswert ausbucht und die Steuer belastet.

## Prüfungen

Der Rechner liest nichts selbst, er rechnet mit dem, was die Reader geliefert haben:

| Dokument | Prüfung |
|---|---|
| Kontoauszug | Saldo alt + alle Buchungen = Saldo neu |
| Depotauszug | Anzahl Posten, Summe der Kurswerte = Gesamtkurswert, Stück × Kurs = Kurswert |
| Beleg nach PP | Endbetrag, Stück und der daraus errechnete Kurswert bzw. Bruttobetrag stehen als Zahl im Beleg; Brutto in Fremdwährung × Devisenkurs = Brutto |
| alle zusammen | jede Wertpapierbuchung im Kontoauszug hat ihren Beleg (gleiche WKN, gleicher Betrag, höchstens zehn Tage Abstand), sonst fehlt er; der Bestand eines Depotauszugs gegen die Käufe und Verkäufe bis zu seinem Stichtag |

PP leitet den Kurswert aus Endbetrag, Gebühren und Steuern ab. Steht der abgeleitete Wert nicht im
Beleg, hat ein Reader einen Betrag für etwas anderes gehalten.

## Neu übersetzen

Nach einem Update von PP, in einem sauberen Checkout des gewünschten Commits:

```bash
export PP_SRC=<checkout>/name.abuchen.portfolio/src/name/abuchen/portfolio
export PP_TESTS=<checkout>/name.abuchen.portfolio.tests/src/name/abuchen/portfolio
export JAVAPARSER_JAR=<pfad>/javaparser-core-3.26.4.jar
tools/transpiler/run.sh   # braucht ein JDK ab Version 21; läuft auch in Git Bash unter Windows
dotnet test tests/PdfBelege.Tests.csproj
```

`run.sh` schreibt den Commit des Checkouts nach `tools/transpiler/PP_COMMIT` und ersetzt die alte
Ausgabe erst, wenn alles übersetzt ist. Es bricht mit einer Meldung ab, wenn eine Datei aus `files.txt`,
`test-files.txt` oder `test-data.txt` in PP fehlt, wenn ein übersetzter Reader nicht in der Liste von
`PDFImportAssistant` steht oder wenn ein Eintrag in `known.txt` auf nichts mehr passt.
Was der Übersetzer nicht ausdrücken kann, schreibt er als `#error TRANSPILE` in die Ausgabe;
der Build schlägt dann fehl, statt still falsch zu übersetzen. Sonderfälle (eine anonyme Klasse,
die Krypto-Suche von PP, Arität von Methodenreferenzen, was Schnittstellen aus anderen Dateien
zurückgeben) stehen in `tools/transpiler/known.txt`.

## Lizenz

Eclipse Public License 1.0 (`LICENSE`), wie Portfolio Performance, aus dem die Reader übersetzt sind.
Herkunft, Urheber und fremde Bibliotheken stehen in `NOTICE.md`. BankPdfReaders ist ein unabhängiges
Projekt und wird von Portfolio Performance weder betreut noch unterstützt.

## Nicht enthalten

- `AssertImportActions` (der Import in eine PP-Datei) ist leer; geprüft werden die gelesenen Werte.
- Weitere Banken: in `tools/transpiler/files.txt` und `test-files.txt` eintragen und neu übersetzen.
