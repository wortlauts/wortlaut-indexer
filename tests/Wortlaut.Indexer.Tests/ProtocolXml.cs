using System.Globalization;
using System.Text;

namespace Wortlaut.Indexer.Tests;

internal static class ProtocolXml
{
    public static string Create(int legislativePeriod, int session, string isoDate, params (int Number, string Text)[] speeches)
    {
        var plenum = new StringBuilder();
        foreach (var (number, text) in speeches)
        {
            plenum.Append($"""
                <rede id="ID{legislativePeriod}{session:000}{number:00000}">
                  <p klasse="redner"><redner id="42"><name><vorname>Anna</vorname><nachname>Muster</nachname><fraktion>SPD</fraktion></name></redner>Anna Muster (SPD):</p>
                  <p klasse="J_1">{text}</p>
                </rede>
                """);
        }

        return $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <!DOCTYPE dbtplenarprotokoll SYSTEM "dbtplenarprotokoll.dtd">
            <dbtplenarprotokoll wahlperiode="{legislativePeriod}" sitzung-nr="{session}" sitzung-datum="{GermanDate(isoDate)}">
              <sitzungsverlauf>
                <tagesordnungspunkt top-id="Tagesordnungspunkt 1">{plenum}</tagesordnungspunkt>
              </sitzungsverlauf>
              <anlagen/>
            </dbtplenarprotokoll>
            """;
    }

    private static string GermanDate(string isoDate) =>
        DateOnly.ParseExact(isoDate, "yyyy-MM-dd").ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
}
