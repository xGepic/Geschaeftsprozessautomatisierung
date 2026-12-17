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

    /// <summary>Ereignisse innerhalb von Ausgelesen, keine Zustände: Routing-Entscheidung und zweites Auslesen mit dem großen Modell.</summary>
    public const string GeprueftEreignis = "Geprüft", EskaliertEreignis = "Eskaliert";

    /// <summary>Pipeline eines Vorgangs, den der E-Rechnungs-Fast-Path ohne Modell aus dem XML gelesen hat.</summary>
    public const string FastPath = "fastpath";

    /// <summary>Ereignis im Prüffall: Der Sachbearbeiter hat Felder korrigiert.</summary>
    public const string KorrigiertEreignis = "Korrigiert";

    /// <summary>Ereignis vor Ausgelesen: das erste Auslesen ohne Beispiele, bevor mit Korrekturen desselben Lieferanten erneut ausgelesen wird.</summary>
    public const string ErstesAuslesenEreignis = "ErstesAuslesen";

    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public required string Hash { get; init; }
    public required string Dateiname { get; init; }
    public required string Inhaltstyp { get; init; }
    public Guid? LaufId { get; init; }  // gesetzt, wenn der Vorgang zu einem Evaluationslauf gehört
    public DateTimeOffset EingegangenAm { get; private set; } = DateTimeOffset.UtcNow;
    public Zustand Zustand { get; private set; } = Zustand.Eingegangen;
    public string? Extraktion { get; private set; }  // Antwort des Extraktionsdienstes mit dem kleinen Modell (JSON)
    public string? Eskalation { get; private set; }  // Antwort mit dem großen Modell (JSON), gesetzt nach einer Eskalation
    public string? Korrektur { get; private set; }  // vom Sachbearbeiter korrigierte Rechnung (JSON); die ausgelesene bleibt oben erhalten
    public string? KorrekturLieferant { get; private set; }  // Lieferant der Korrektur (Formate.Kompakt): Auswahl der Few-Shot-Beispiele
    public DateTimeOffset? KorrigiertAm { get; private set; }
    public string? Pipeline { get; private set; }  // ocr oder vision (vom Extraktionsdienst tatsächlich genutzt) oder fastpath
    public string? Buchungsnummer { get; private set; }
    public string? Pruefgruende { get; private set; }  // Verstöße als JSON-Array, gesetzt mit dem Wechsel in den Prüffall
    public bool Betrugsverdacht { get; private set; }
    public Zustand? ZustandVorFehler { get; private set; }  // gesetzt, solange der Vorgang Fehlgeschlagen ist
    public List<Vorgangsereignis> Ereignisse { get; private set; } = [];

    public static Vorgang Eingehen(string hash, string dateiname, string inhaltstyp, Guid? laufId = null)
    {
        var vorgang = new Vorgang { Hash = hash, Dateiname = dateiname, Inhaltstyp = inhaltstyp, LaufId = laufId };
        vorgang.Ereignis(nameof(Zustand.Eingegangen), new JsonObject { ["hash"] = hash, ["dateiname"] = dateiname });
        return vorgang;
    }

    /// <param name="beispiele">Vorgänge, deren Korrekturen als Few-Shot-Beispiele mitgingen.</param>
    public void Ausgelesen(string extraktion, IReadOnlyList<Guid>? beispiele = null)
    {
        var messwerte = MitBeispielen(Messwerte(extraktion), beispiele);
        Wechsle(Zustand.Ausgelesen, messwerte);
        Extraktion = extraktion;
        Pipeline = (string?)messwerte["pipeline"];
    }

    /// <summary>Regeln und Confidence sind bewertet: Confidence, Schwellwert, Verstöße und die Entscheidung für den Audit-Trail.</summary>
    public void Geprueft(JsonObject bewertung) => Ereignis(GeprueftEreignis, bewertung);

    /// <summary>Das erste Auslesen ohne Beispiele; es wird gleich mit Korrekturen desselben Lieferanten wiederholt, hier bleiben die Messwerte.</summary>
    public void ErstesAuslesen(string extraktion) => Ereignis(ErstesAuslesenEreignis, Messwerte(extraktion));

    /// <summary>Das große Modell hat den Vorgang ein zweites Mal ausgelesen; ab jetzt gilt sein Ergebnis.</summary>
    public void Eskaliert(string extraktion, IReadOnlyList<Guid>? beispiele = null)
    {
        Ereignis(EskaliertEreignis, MitBeispielen(Messwerte(extraktion), beispiele));
        Eskalation = extraktion;
    }

    private static JsonObject MitBeispielen(JsonObject daten, IReadOnlyList<Guid>? beispiele)
    {
        if (beispiele is [_, ..]) daten["beispiele"] = new JsonArray([.. beispiele.Select(b => JsonValue.Create(b.ToString()))]);
        return daten;
    }

    /// <summary>Lieferant als Vergleichsschlüssel (ohne Leerraum und Groß-/Kleinschreibung); null, wenn er fehlt.</summary>
    public static string? Lieferantenschluessel(JsonObject rechnung) =>
        (string?)rechnung["kopfdaten"]?["lieferant"]?["name"] is { } name && !string.IsNullOrWhiteSpace(name) ? Lieferantenschluessel(name) : null;

    /// <summary>Schlüssel zum Lieferantennamen, wie er in <see cref="KorrekturLieferant"/> steht (kompakt, höchstens 200 Zeichen).</summary>
    public static string Lieferantenschluessel(string name) => Formate.Kompakt(name) is var k && k.Length > 200 ? k[..200] : k;

    private JsonObject Ergebnis() =>
        JsonNode.Parse(Eskalation ?? Extraktion ?? throw new InvalidOperationException($"Vorgang {Id} ist noch nicht ausgelesen."))!.AsObject();

    /// <summary>Die maschinell ausgelesene Rechnung, ohne Korrektur: die des großen Modells nach einer Eskalation, sonst die erste.</summary>
    public JsonObject AusgeleseneRechnung() => Ergebnis()["rechnung"]!.AsObject();

    /// <summary>Die geltende Rechnung nach schema/rechnung.schema.json: korrigiert, sonst die des großen Modells nach einer Eskalation, sonst die ausgelesene.</summary>
    public JsonObject Rechnung() => Korrektur is null ? Ergebnis()["rechnung"]!.AsObject() : JsonNode.Parse(Korrektur)!.AsObject();

    /// <summary>JSON-Pointer → Fundstelle im Original (seite, links, oben, rechts, unten als Anteile der Seite); nur im OCR-Pfad.</summary>
    public JsonObject Fundstellen() => Ergebnis()["fundstellen"]?.AsObject() ?? [];

    public bool IstFastPath => Pipeline == FastPath;

    /// <summary>Das Modell, das die geltende Rechnung ausgelesen hat; null im Fast-Path.</summary>
    public string? Modell() =>
        (string?)Ergebnis()["modell"] ?? (IstFastPath ? null : throw new InvalidOperationException($"Vorgang {Id}: Antwort ohne Modell."));

    /// <summary>Formatfehler der E-Rechnung (XSD, Profil, nicht lesbar); nur im Fast-Path.</summary>
    public IReadOnlyList<string> XmlFehler() => [.. (Ergebnis()["xml_fehler"]?.AsArray() ?? []).Select(f => (string)f!)];

    /// <summary>JSON-Pointer → Modell-Wahrscheinlichkeit zur geltenden Rechnung.</summary>
    public JsonObject Wahrscheinlichkeiten() => Ergebnis()["wahrscheinlichkeiten"]?.AsObject() ?? [];

    /// <summary>Die Antwort des Extraktionsdienstes ohne Rechnung und Feldwerte: Pipeline, Modell, Laufzeit, Tokens.</summary>
    private static JsonObject Messwerte(string extraktion)
    {
        var messwerte = JsonNode.Parse(extraktion)!.AsObject();
        messwerte.Remove("rechnung");
        messwerte.Remove("wahrscheinlichkeiten");
        messwerte.Remove("fundstellen");
        return messwerte;
    }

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

    /// <summary>Nur Rechnung und Gutschrift bucht das Zielsystem; Mahnung und Sonstiges werden abgelehnt bzw. erledigt.</summary>
    public bool Buchbar => (string?)Rechnung()["dokumenttyp"] is "Rechnung" or "Gutschrift";

    /// <summary>Der Sachbearbeiter korrigiert die Rechnung eines Prüffalls; das Ereignis hält jedes geänderte Feld mit altem und neuem Wert.</summary>
    /// <param name="verstoesse">Verstöße, die nach der Korrektur bleiben und die der Sachbearbeiter in Kauf nimmt.</param>
    public void Korrigieren(JsonObject rechnung, IReadOnlyList<Verstoss> verstoesse)
    {
        if (Zustand != Zustand.Prüffall)
            throw new InvalidOperationException($"Vorgang {Id}: Nur ein Prüffall lässt sich korrigieren, nicht {Zustand}.");
        var vorher = Rechnungsschema.Blaetter(Rechnung()).ToDictionary();
        var nachher = Rechnungsschema.Blaetter(rechnung).ToDictionary();
        var aenderungen = vorher.Keys.Union(nachher.Keys)
            .Where(f => !JsonNode.DeepEquals(vorher.GetValueOrDefault(f), nachher.GetValueOrDefault(f)))
            .Select(f => new JsonObject { ["feld"] = f, ["vorher"] = vorher.GetValueOrDefault(f)?.DeepClone(), ["nachher"] = nachher.GetValueOrDefault(f)?.DeepClone() });
        Ereignis(KorrigiertEreignis, new JsonObject
        {
            ["aenderungen"] = new JsonArray([.. aenderungen]),
            ["modell"] = Modell(),  // Korrektur-Testset: wessen Lesefehler hier korrigiert wurde
            ["pipeline"] = Pipeline,
            ["verstoesse"] = new JsonArray([.. verstoesse.Select(v => JsonValue.Create(v.Kennung))]),
        });
        Korrektur = rechnung.ToJsonString();
        KorrekturLieferant = Lieferantenschluessel(rechnung);
        KorrigiertAm = DateTimeOffset.UtcNow;
    }

    /// <summary>Der Sachbearbeiter gibt den Prüffall zur Buchung frei.</summary>
    /// <param name="bearbeitungszeit">Vom Öffnen des Prüffalls bis zur Entscheidung, falls gemessen.</param>
    public void Freigeben(TimeSpan? bearbeitungszeit)
    {
        // Nur aus dem Prüffall: Ein Fehlgeschlagener käme sonst an Regeln und Routing vorbei zur Buchung.
        if (Zustand != Zustand.Prüffall)
            throw new InvalidOperationException($"Vorgang {Id}: Nur ein Prüffall lässt sich freigeben, nicht {Zustand}.");
        if (!Buchbar)
            throw new InvalidOperationException($"Vorgang {Id}: Ein Dokument vom Typ {Rechnung()["dokumenttyp"]} wird nie gebucht, nur abgelehnt.");
        Wechsle(Zustand.Freigegeben, BearbeitungszeitDaten(bearbeitungszeit));
    }

    /// <summary>Der Sachbearbeiter lehnt den Prüffall ab; die Begründung steht im Audit-Trail.</summary>
    /// <exception cref="ArgumentException">Begründung fehlt, oder die Bearbeitungszeit ist negativ.</exception>
    public void Ablehnen(string? begruendung, TimeSpan? bearbeitungszeit)
    {
        if (string.IsNullOrWhiteSpace(begruendung)) throw new ArgumentException("Eine Ablehnung braucht eine Begründung.");
        var daten = BearbeitungszeitDaten(bearbeitungszeit);
        daten["begruendung"] = begruendung.Trim();
        Wechsle(Zustand.Abgelehnt, daten);
    }

    // shortcut: Die Zeit misst der Aufrufer (Oberfläche ab dem Öffnen der Seite, ein Neuladen beginnt von vorn); über die API ist sie optional.
    // Upgrade: Öffnen als eigenes Ereignis speichern und die Zeit im Kern berechnen.
    private static JsonObject BearbeitungszeitDaten(TimeSpan? bearbeitungszeit) =>
        bearbeitungszeit is not { } zeit ? []
        : zeit < TimeSpan.Zero ? throw new ArgumentException("Die Bearbeitungszeit kann nicht negativ sein.")
        : new JsonObject { ["bearbeitungszeit_s"] = Math.Round(zeit.TotalSeconds, 1) };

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
        Ereignis(ziel.ToString(), daten);
    }

    private void Ereignis(string art, JsonObject daten) =>
        Ereignisse.Add(new Vorgangsereignis { Art = art, Daten = daten.ToJsonString() });
}

public sealed class Vorgangsereignis
{
    public long Id { get; private set; }
    public Guid VorgangId { get; private set; }
    public DateTimeOffset Zeitpunkt { get; init; } = DateTimeOffset.UtcNow;
    public required string Art { get; init; }
    public required string Daten { get; init; }
}
