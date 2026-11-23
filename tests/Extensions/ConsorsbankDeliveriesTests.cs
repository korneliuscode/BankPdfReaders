// SPDX-License-Identifier: EPL-1.0
// Notices of Consorsbank that move shares without a trade. The texts follow the layout of the
// bank's notices; names, numbers and the address are made up.
using System;
using System.Linq;
using PdfBelege.Extensions;
using PdfBelege.Import;
using Xunit;

namespace PdfBelege.Tests.Extensions
{
    public sealed class ConsorsbankDeliveriesTests
    {
        const string Head = "Consorsbank  90318 Nürnberg\nDepotnummer 0123456789\nErika Mustermann\nMusterweg 1\n12345 Musterstadt\n";

        [Fact]
        public void SharesPutIntoTheDepot_AreADeliveryIn_WithTheDateBeforeTheTitle()
        {
            string text = Head +
                "26.01.2023\nWERTPAPIER EINGANG\nBelegnummer: 12345678\n" +
                "Folg. Positionen haben wir per o.g.Datum Ihrem Bestand gutgeschrieben.\n" +
                "Bezeichnung WKN\nMuster Small Cap ETF Reg.Shs.USD Dis. o.N. ABC123\n" +
                "Einheit Nennwert Verwahrart\nST 1.234,00000 Wertpapierrechnung in Großbritannien\n" +
                "FONDSFUSION I.V. 1:1 AUS WKN XYZ987 PER EX-TAG 20.01.2023\n";

            Receipt r = Assert.Single(ConsorsbankDeliveries.Read(text));

            Assert.Equal(ReceiptKind.DeliveryInbound, r.Kind);
            Assert.Equal(new DateTime(2023, 1, 26), r.Date);
            Assert.Equal(1234m, r.Shares);
            Assert.Equal("ABC123", r.Wkn);
            Assert.Equal("Muster Small Cap ETF Reg.Shs.USD Dis. o.N.", r.Name);
            Assert.Equal(0m, r.Amount);
            Assert.Contains("FONDSFUSION", r.Note);
        }

        [Fact]
        public void TheTaxedExchange_TakesTheSharesOut_AtTheirValue_AndChargesTheTax()
        {
            string text = Head +
                "ORDERABRECHNUNG\nUMT.AUSGANG STEUERR. AM 19.01.2023 NR. 123456789.001\n" +
                "Bezeichnung WKN ISIN\nMUSTER SMALLCAP ETF I XYZ987 LU0392496005\n" +
                "Einheit Umsatz\nST 1.234,00000\nPreis pro Anteil 50,000000 EUR NETTO\nKurswert 61.700,00 EUR\n" +
                "abzgl. Kapitalertragssteuer 25,00% 20.000,00 EUR 5.000,00 EUR\n" +
                "abzgl. Solidaritätszuschlag 5,50% 5.000,00 EUR 275,00 EUR\n" +
                "zulasten Konto-Nr. 0123456780 5.275,00 EUR\nValuta 26.01.2023\n" +
                "STEUERWIRKSAME FONDSFUSION I.V. 1:1 IN WKN ABC123 PER EX-TAG 20.01.23\n";

            Receipt r = Assert.Single(ConsorsbankDeliveries.Read(text));

            Assert.Equal(ReceiptKind.DeliveryOutbound, r.Kind);
            Assert.Equal(new DateTime(2023, 1, 19), r.Date);
            Assert.Equal(1234m, r.Shares);
            Assert.Equal("XYZ987", r.Wkn);
            Assert.Equal("LU0392496005", r.Isin);
            Assert.Equal(61700m, r.GrossValue);
            Assert.Equal(5275m, r.Taxes);
            Assert.Equal(-5275m, r.Amount);
        }

        [Fact]
        public void OtherTexts_AreNoDelivery()
        {
            Assert.Empty(ConsorsbankDeliveries.Read(Head + "ORDERABRECHNUNG\nKAUF AM 02.03.2026\n"));
            Assert.Empty(ConsorsbankDeliveries.Read("WERTPAPIER EINGANG\n"));
        }
    }
}
