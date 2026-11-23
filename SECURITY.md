# Sicherheit

Eine Sicherheitslücke bitte nicht als öffentliches Issue melden, sondern über
**Security › Report a vulnerability** in diesem Repository (private Meldung an die Betreuer).

## Echte Belege

Kontoauszüge und Abrechnungen enthalten Namen, Adressen, IBANs und Depotnummern. Bitte nie einen
echten Beleg, seinen Text oder einen Screenshot davon in ein Issue, einen Pull Request oder einen Commit
stellen. Den Aufbau eines Belegs zeigt

```bash
dotnet run --project tools/belege -- mask <datei.pdf>
```

ohne seinen Inhalt: allgemeine Bankwörter bleiben, alles andere wird zu `Xxxx` und `9`. Auch diese
Ausgabe vor dem Hochladen durchlesen.
