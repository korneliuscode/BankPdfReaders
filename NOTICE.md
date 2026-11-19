# Herkunft und Lizenzen

- `src/Generated/` und `tests/Generated/` sind automatisch übersetzte Quellen von
  [Portfolio Performance](https://github.com/portfolio-performance/portfolio)
  (Stand in `tools/transpiler/PP_COMMIT`), lizenziert unter der
  [Eclipse Public License 1.0](https://www.eclipse.org/legal/epl-v10.html).
- `src/Runtime/Model.cs`, `src/Runtime/Extractor.cs` und `tests/Hamcrest.cs` sind von Hand
  portierte Teile von Portfolio Performance und stehen ebenfalls unter EPL 1.0.
- `tests/TestData/` sind die anonymisierten Testtexte von Portfolio Performance (EPL 1.0).
- `src/PdfText/PdfTextStripper.cs` folgt den Regeln von PDFBox `PDFTextStripper`
  (Apache License 2.0) für Zeilen und Wortabstände.
