// SPDX-License-Identifier: EPL-1.0
// The shape of a bank document without its content: every word outside a list of general banking
// words becomes Xxxx, every digit 9. What remains shows the layout, so a document can be discussed
// or a reader written without anyone seeing names, amounts or account numbers.
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

static class Mask
{
    static readonly HashSet<string> GeneralWords = new(@"
        saldo alt alter neu neuer kontostand übertrag vortrag summe zwischensumme gesamt gesamtbetrag buchung
        buchungen buchungstag buchungsdatum valuta wert wertstellung datum betrag soll haben eur usd chf gbp
        gutschrift lastschrift überweisung dauerauftrag kartenzahlung zahlung zinsen zins entgelt entgelte
        abschluss rechnungsabschluss kontoabschluss seite von bis vom zum am per auszug kontoauszug konto
        kontonummer kontotyp kontoinhaber iban bic blz bankleitzahl wkn isin kauf verkauf dividende ertrag
        ausschüttung depot depotauszug depotnummer stück st stk kurs kurswert provision steuer steuern
        kapitalertragsteuer solidaritätszuschlag kirchensteuer endbetrag nr nummer und der die das den dem des
        mit für auf an in im zu aus bei ihr ihre sie wir mitteilung information informationen preis
        verwahrart lagerland währung anzahl wertpapier wertpapiere bezeichnung nominal devisenkurs
        ertragsgutschrift brutto netto zugunsten zulasten abzgl. zzgl. bestand bestände position positionen
        gesamtwert stichtag text/verwendungszweck pnnr blatt kontowährung verrechnungskonto tagesgeldkonto
        effekten zins/divid. wp-abrechnung hinweis kurswert
        ".Split((char[])null, System.StringSplitOptions.RemoveEmptyEntries));

    static string Shape(string word) => Regex.Replace(Regex.Replace(Regex.Replace(word, @"\p{Lu}", "X"), @"\p{Ll}", "x"), @"\d", "9");

    static string Word(string word)
    {
        string core = Regex.Replace(word.ToLowerInvariant(), @"^[^\p{L}\d]+|[^\p{L}\d.]+$", "");
        return GeneralWords.Contains(core) || GeneralWords.Contains(core.TrimEnd('.')) ? word : Shape(word);
    }

    /// <summary>A line in its shape: general banking words stay, everything else becomes Xxxx and 9.</summary>
    public static string Line(string line) => string.Join(" ", line.Split(' ').Select(Word));
}
