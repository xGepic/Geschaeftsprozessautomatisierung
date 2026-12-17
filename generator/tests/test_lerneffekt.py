import json

from testdaten.lerneffekt import durchfuehren


def test_korrigiert_die_prueffaelle_von_phase_1_auf_die_ground_truth_und_reicht_phase_2_in_denselben_lauf_nach(tmp_path):
    (tmp_path / "phase1").mkdir()
    (tmp_path / "phase1" / "lern-0001.json").write_text(json.dumps({"rechnung": {"dokumenttyp": "Rechnung"}}), encoding="utf-8")
    aufrufe = []
    staende = iter([False, True, True])

    def anfrage(methode, pfad, inhalt):
        aufrufe.append((methode, pfad, inhalt))
        if (methode, pfad) == ("POST", "/api/laeufe"):
            return {"id": "L1"}
        if methode == "GET":
            return {"id": "L1", "kennzahlen": {"abgeschlossen": next(staende), "lerneffekt": {}}, "dokumente": [
                {"dokument": "lern-0001", "vorgangId": "V1", "ergebnis": "Prüffall"},
                {"dokument": "lern-0002", "vorgangId": "V2", "ergebnis": "Fehlgeschlagen"}]}
        return {}

    durchfuehren(anfrage, "lerneffekt", tmp_path, "m", warten=0)

    start = aufrufe[0]
    assert start[2]["ordner"] == "lerneffekt/phase1" and start[2]["teil"] == "lerneffekt-1" and start[2]["ohneEskalation"] and start[2]["schwellwerte"] == {"m": 1.0}
    posts = [a for a in aufrufe[1:] if a[0] == "POST"]
    assert posts == [("POST", "/api/vorgaenge/V1/korrektur", {"rechnung": {"dokumenttyp": "Rechnung"}}),
                     ("POST", "/api/laeufe/L1/dokumente", {"ordner": "lerneffekt/phase2"})]
    assert aufrufe[-1][0] == "GET"
