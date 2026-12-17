import jsonschema

from conftest import SCHEMA
from extraktion.rechnung import Rechnung


def struktur(schema: dict, defs: dict) -> object:
    """Eigenschaftsbaum eines JSON-Schemas: Namen, Pflichtfelder, Verschachtelung und Blatttypen."""
    if "$ref" in schema:
        return struktur(defs[schema["$ref"].split("/")[-1]], defs)
    for variante in schema.get("anyOf", []):
        if variante.get("type") != "null":
            return struktur(variante, defs)
    if "items" in schema:
        return ["array", struktur(schema["items"], defs)]
    if "properties" in schema:
        return {
            "required": sorted(schema["required"]),
            **{name: struktur(sub, defs) for name, sub in schema["properties"].items()},
        }
    typ = schema.get("type")
    return {  # Blatt: Typ ohne null, Format und Wertebereich
        "typ": [t for t in typ if t != "null"][0] if isinstance(typ, list) else typ or "string",
        "format": schema.get("format"),
        "enum": sorted(schema["enum"]) if "enum" in schema else None,
    }


def test_pydantic_modell_hat_dieselbe_struktur_wie_das_json_schema():
    pyd = Rechnung.model_json_schema()
    assert struktur(pyd, pyd.get("$defs", {})) == struktur(SCHEMA, {})


def test_beispielrechnung_ist_fuer_beide_gueltig_und_ueberlebt_den_rundweg(beispiel):
    jsonschema.validate(beispiel, SCHEMA, format_checker=jsonschema.FormatChecker())
    rundweg = Rechnung.model_validate(beispiel).model_dump(mode="json")
    jsonschema.validate(rundweg, SCHEMA, format_checker=jsonschema.FormatChecker())
    assert rundweg == beispiel


def test_unbekannte_felder_werden_wie_im_schema_abgelehnt(beispiel):
    beispiel["kopfdaten"]["skonto"] = 2
    try:
        Rechnung.model_validate(beispiel)
    except ValueError:
        return
    raise AssertionError("unbekanntes Feld wurde angenommen")
