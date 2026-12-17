using System.Text.Json;
using System.Text.Json.Nodes;
using Eingangsrechnungen.Kern.Pruefung;

namespace Eingangsrechnungen.Kern.Vorgaenge;

public enum Zustand { Eingegangen, Ausgelesen, Gebucht, Prüffall, Freigegeben, Abgelehnt, Fehlgeschlagen }

/// <summary>Die Verarbeitung genau eines eingegangenen Dokuments. Jeder Zustandswechsel schreibt ein Vorgangsereignis.</summary>
public sealed class Vorgang
{
    private static readonly Dictionary<Zustand, Zustand[]> Erlaubt = new()
    {
        [Zustand.Eingegangen] = [Zustand.Ausgelesen, Zustand.Fehlgeschlagen],
        [Zustand.Ausgelesen] = [Zustand.Gebucht, Zustand.Prüffall, Zustand.Fehlgeschlagen],
        [Zustand.Prüffall] = [Zustand.Freigegeben, Zustand.Abgelehnt],
        [Zustand.Freigegeben] = [Zustand.Gebucht, Zustand.Prüffall, Zustand.Fehlgeschlagen],
        // Ein Neustart (Hangfire-Dashboard) kehrt in den Zustand vor dem Fehler zurück.
        [Zustand.Fehlgeschlagen] = [Zustand.Eingegangen, Zustand.Ausgelesen, Zustand.Freigegeben],
    };

    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public required string Hash { get; init; }
    public required string Dateiname { get; init; }
    public required string Inhaltstyp { get; init; }
    public DateTimeOffset EingegangenAm { get; private set; } = DateTimeOffset.UtcNow;
    public Zustand Zustand { get; private set; } = Zustand.Eingegangen;
    public string? Extraktion { get; private set; }  // Antwort des Extraktionsdienstes (JSON)
    public string? Pipeline { get; private set; }  // vom Extraktionsdienst tatsächlich genutzt: ocr oder vision
    public string? Buchungsnummer { get; private set; }
    public string? Pruefgruende { get; private set; }  // Verstöße als JSON-Array, gesetzt mit dem Wechsel in den Prüffall
    public bool Betrugsverdacht { get; private set; }
    public Zustand? ZustandVorFehler { get; private set; }  // gesetzt, solange der Vorgang Fehlgeschlagen ist
    public List<Vorgangsereignis> Ereignisse { get; private set; } = [];

    public static Vorgang Eingehen(string hash, string dateiname, string inhaltstyp)
    {
        var vorgang = new Vorgang { Hash = hash, Dateiname = dateiname, Inhaltstyp = inhaltstyp };
        vorgang.Ereignis(Zustand.Eingegangen, new JsonObject { ["hash"] = hash, ["dateiname"] = dateiname });
        return vorgang;
    }

    public void Ausgelesen(string extraktion)
    {
        var messwerte = JsonNode.Parse(extraktion)!.AsObject().DeepClone().AsObject();
        messwerte.Remove("rechnung");
        messwerte.Remove("wahrscheinlichkeiten");
        messwerte.Remove("fundstellen");
        Wechsle(Zustand.Ausgelesen, messwerte);
        Extraktion = extraktion;
        Pipeline = (string?)messwerte["pipeline"];
    }

    /// <summary>Die ausgelesene Rechnung nach schema/rechnung.schema.json.</summary>
    public JsonObject Rechnung() =>
        JsonNode.Parse(Extraktion ?? throw new InvalidOperationException($"Vorgang {Id} ist noch nicht ausgelesen."))!["rechnung"]!.AsObject();

    public void Gebucht(string buchungsnummer)
    {
        Wechsle(Zustand.Gebucht, new JsonObject { ["buchungsnummer"] = buchungsnummer });
        Buchungsnummer = buchungsnummer;
    }

    public IReadOnlyList<Verstoss> Gruende() =>
        Pruefgruende is null ? [] : JsonSerializer.Deserialize<List<Verstoss>>(Pruefgruende, JsonSerializerOptions.Web)!;

    /// <summary>Legt den Vorgang einem Sachbearbeiter vor. Das System lehnt nie selbst ab.</summary>
    public void ZurPruefung(IReadOnlyList<Verstoss> verstoesse)
    {
        var gruende = JsonSerializer.SerializeToNode(verstoesse, JsonSerializerOptions.Web)!.AsArray();
        var betrugsverdacht = verstoesse.Any(v => v.Betrugsverdacht);
        Wechsle(Zustand.Prüffall, new JsonObject { ["gruende"] = gruende.DeepClone(), ["betrugsverdacht"] = betrugsverdacht });
        Pruefgruende = gruende.ToJsonString();
        Betrugsverdacht = betrugsverdacht;
    }

    public bool KannFehlschlagen => Erlaubt.GetValueOrDefault(Zustand, []).Contains(Zustand.Fehlgeschlagen);

    /// <summary>Ein Hintergrundschritt ist auch nach allen Wiederholungen gescheitert.</summary>
    public void Fehlgeschlagen(string schritt, string fehler)
    {
        var vorher = Zustand;
        Wechsle(Zustand.Fehlgeschlagen, new JsonObject { ["von"] = vorher.ToString(), ["schritt"] = schritt, ["fehler"] = fehler });
        ZustandVorFehler = vorher;
    }

    /// <summary>Nimmt einen fehlgeschlagenen Vorgang im Zustand vor dem Fehler wieder auf.</summary>
    public void Wiederaufnehmen()
    {
        Wechsle(ZustandVorFehler!.Value, new JsonObject { ["wiederaufgenommen"] = true });
        ZustandVorFehler = null;
    }

    private void Wechsle(Zustand ziel, JsonObject daten)
    {
        if (!Erlaubt.GetValueOrDefault(Zustand, []).Contains(ziel))
            throw new InvalidOperationException($"Vorgang {Id}: Wechsel von {Zustand} nach {ziel} ist nicht erlaubt.");
        Zustand = ziel;
        Ereignis(ziel, daten);
    }

    private void Ereignis(Zustand art, JsonObject daten) =>
        Ereignisse.Add(new Vorgangsereignis { Art = art.ToString(), Daten = daten.ToJsonString() });
}

public sealed class Vorgangsereignis
{
    public long Id { get; private set; }
    public Guid VorgangId { get; private set; }
    public DateTimeOffset Zeitpunkt { get; init; } = DateTimeOffset.UtcNow;
    public required string Art { get; init; }
    public required string Daten { get; init; }
}
