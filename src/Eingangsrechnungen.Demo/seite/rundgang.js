// Rundgang durch aufgezeichnete Vorgänge (rundgang.json, erzeugt von Eingangsrechnungen.Demo). Kein Server, kein Modell:
// Alles, was die Seite zeigt, hat der Kern so gespeichert. Einzige Ausnahme ist der Fall "faelschung", ein Versuch.
'use strict';

const EN = document.documentElement.lang === 'en';
const SPRACHE = EN ? 'en-GB' : 'de-DE';

const TEXTE = {
  de: {
    titel: 'Eingangsrechnungen · Rundgang', marke: 'Eingangsrechnungen', zusatz: 'Demo mit aufgezeichneten Beispielen',
    nav: 'Bereiche', ueberblick: 'Start', navErgebnisse: 'Ergebnisse', navDemo: 'Demo', navEntwickler: 'Für Entwickler',
    h1: 'Rechnungen, die sich selbst erfassen.',
    einleitung: 'Eine Rechnung kommt herein, als PDF, Scan oder E-Rechnung. Das System liest sie aus, prüft sie und bucht sie selbst in die Buchhaltung. Stimmt etwas nicht, legt es sie einem Menschen vor. Die KI läuft auf einem eigenen Rechner, keine Rechnung geht in eine Cloud.',
    einleitung2: 'Die Demo zeigt acht Beispiele, genau so, wie das System sie bearbeitet hat.',
    starten: 'Demo ansehen', ergebnisseAnsehen: 'Ergebnisse ansehen',
    fallwahl: 'Fall wählen',
    erg: {
      h1: 'So gut arbeitet das System',
      satz: (n, d, l, s) => `${n} erfundene Rechnungen: ${d} digitale PDFs, ${l} leicht und ${s} stark verrauschte Scans. Für jede war vorab festgelegt, ob das System sie selbst buchen darf oder ein Mensch sie ansehen muss.`,
      kaestchen: 'Jedes Kästchen ist eine Rechnung',
      kaestchenText: 'Ausgefüllt heißt: Das System hat richtig entschieden, ob es selbst bucht oder die Rechnung einem Menschen vorlegt.',
      gebucht: n => `${n} selbst gebucht, wie erwartet`, mensch: n => `${n} einem Menschen vorgelegt, wie erwartet`,
      vorsicht: n => `${n} vorgelegt, obwohl unnötig`, falsch: n => `${n} gebucht, obwohl ein Mensch hätte prüfen sollen`,
      zeile: (r, n) => `${r} von ${n} wie erwartet`,
      kaestchenHinweis: 'Fast jede Abweichung geht auf die sichere Seite: Die Rechnung landet einmal zu oft bei einem Menschen, statt falsch gebucht zu werden.',
      dubletteHinweis: 'Die eine Rechnung, die ein Mensch hätte prüfen sollen, ist eine Dublette. Ihr erstes Exemplar war nicht unter den Testrechnungen, das System konnte sie also nicht als Dublette erkennen.',
      felder: 'Welche Angaben die KI richtig liest',
      felderText: 'Anteil richtig ausgelesener Werte je Feld, getrennt nach Art der Rechnung. Die schwierigsten stehen oben.',
      vergleich: 'Verglichen mit der Bearbeitung von Hand',
      kosten: 'Kosten pro Rechnung', fehler: 'Falsche Angaben in der Buchhaltung', hand: 'Von Hand', system: 'System',
      vergleichHinweis: (min, quote, klaer) => `Von Hand: nicht selbst gemessen, sondern aus Studien hergeleitet. Rund 10 Minuten für die ganze Bearbeitung einer Rechnung (APQC 2026, Billentis 2017) zu 45 €/h (Destatis, Arbeitskosten 2025). System: die Zeit, die ein Mensch für die vorgelegten Rechnungen braucht (rund ${min} pro Rechnung, vom Entwickler selbst gemessen; ein Sachbearbeiter braucht anfangs länger), dazu Rückfragen bei Lieferanten, die auch mit KI bleiben (bei etwa ${quote} der Rechnungen laut Ardent Partners 2025, einer US-Umfrage; je rund ${klaer} laut IOFM 2024).`,
      fehlerText: (q, f, n, h) => `${q} der Angaben in den selbst gebuchten Rechnungen waren falsch (${f} von ${n}), von Hand ist es rund ${h} (Barchard & Pace 2011, ein Laborversuch zum Abtippen). Bei so wenigen Rechnungen heißt das: etwa gleich gut, nicht nachweislich besser.`,
      blick: 'Der zweite Blick fängt Lesefehler ab',
      blickText: (e, v) => `Für einen Versuch wurden in den gebuchten Rechnungen ${v} wichtige Werte absichtlich verfälscht, so als hätte sich die KI verlesen. Der Bildabgleich hat ${e} davon bemerkt.`,
      erkannt: 'erkannt', fehlalarme: n => `Fehlalarme bei richtigen Werten: ${n}`,
      verweis: 'Für Entwickler: alle Kennzahlen, Messwerte und Modelle →',
    },
    ent: {
      h1: 'Für Entwickler',
      satz: 'Alle Kennzahlen des Messlaufs mit ihren Fachbegriffen, so wie der Kern sie gespeichert hat.',
      messHinweis: 'Dieselbe Stichprobe von 80 Testrechnungen wurde beim Entwickeln mehrmals gemessen (Fassungen V3, V5 und V6). V6 behebt einen Fehler, der dabei auffiel (Mahnungen und Lieferscheine als Rechnung gelesen), und wurde vorher am Kalibrierungsteil mit 200 anderen Rechnungen geprüft. Für diesen Lauf wurde der Datensatz neu erzeugt: Bei 50 der 80 Rechnungen sind Lieferant oder Inhalt anders, die Mischung der Fälle ist gleich. Die Tokens des Prüfmodells (deepseek-ocr) sind nicht gezählt, seine GPU-Zeit schon.',
      felder: 'Felder: Kopfdaten und Positionen', feld: 'Feld', vorhanden: 'vorhanden', ausgelesen: 'ausgelesen', richtig: 'richtig',
      form: 'Nach Art der Rechnung', art: 'Art', gesamt: 'Gesamt', dokumente: 'Dokumente', auto: 'Dunkelverarbeitung', ergebnis: 'Ergebnis richtig', verstoesse: 'Verstöße richtig', fehlerquote: 'Feldfehler gebucht',
      abgleich: 'Bildabgleich', messung: 'Laufzeit, Modelle und Kosten',
      w: {
        lauf: 'Messlauf', vorgaenge: 'Gebuchte Vorgänge geprüft', bestaetigt: 'Werte im Bild bestätigt', abgefangen: 'Schon von Regeln abgefangen',
        erkannt: 'Lesefehler erkannt / übersehen', fehlalarm: 'Fehlalarme', versuch: 'Versuch: verfälschte Werte erkannt',
        laufzeit: 'Laufzeit gesamt', gpu: 'GPU-Zeit', laden: 'Modelle laden', tokens: 'Tokens ein / aus (nur Auslesemodell)', dunkel: 'Durchlaufzeit ohne Mensch (Mittel, mit Wartezeit: alle Rechnungen kamen auf einmal)',
        pruefminuten: 'Prüfzeit pro vorgelegter Rechnung', personal: 'Personalkosten pro Rechnung', klaerung: 'davon Rückfragen bei Ausnahmen', rechen: 'Rechenkosten pro Rechnung', cloud: 'Dasselbe in der Cloud (nur Auslesemodell)',
        durchlauf: 'Durchlaufzeit bis gebucht', tage: 'Tage', modelle: 'Modelle', versionen: 'Versionen',
      },
    },
    stufen: [
      ['Rechnung kommt an', 'als PDF, Scan oder E-Rechnung'],
      ['KI liest aus', 'Lieferant, Betrag, IBAN und mehr'],
      ['Regeln prüfen', 'Stimmt die Summe? Ist der Lieferant bekannt? Schon einmal gebucht?'],
      ['Zweiter Blick', 'Eine zweite KI liest gegen: Steht das wirklich auf der Rechnung?'],
      ['Gebucht oder Mensch', 'Nur Unklares landet auf einem Schreibtisch'],
    ],
    gemessen: n => `Ergebnis aus ${n} Testrechnungen`,
    kOhneMensch: 'Ohne Menschen erledigt', kOhneMenschText: (d, n) => `${d} von ${n} Rechnungen wurden ohne einen Handgriff gebucht.`,
    kFalsch: 'Falsche Angaben', kFalschText: (f, n, r, g) => `der gebuchten Angaben waren falsch (${f} von ${n}), etwa so viele wie von Hand. Betroffen waren ${r} der ${g} gebuchten Rechnungen. Betrag, IBAN und Rechnungsnummer stimmten immer.`,
    kKosten: 'Kosten pro Rechnung', kKostenText: (vorher, min, quote) => `im Schnitt, statt etwa ${vorher} von Hand. Eingerechnet sind die Prüfung unklarer Rechnungen (rund ${min} je Rechnung) und Rückfragen bei Lieferanten, die auch mit KI bleiben (bei etwa ${quote} der Rechnungen).`,
    quelle: (b, d) => `Gemessen am ${d} an erfundenen Rechnungen, mit den KI-Modellen qwen3.6:27b und deepseek-ocr auf einer Grafikkarte mit 24 GB.`,
    von: (i, n) => `Fall ${i} von ${n}`, nr: 'Nr.', zurueck: 'Zurück', weiter: 'Weiter',
    ausLauf: d => `Aufgezeichnet im Messlauf vom ${d}`, einzeln: d => `Einzeln hochgeladen am ${d}`,
    versuchKopf: 'Versuch, nicht im Betrieb aufgezeichnet',
    ablauf: 'Ablauf', gruende: 'Prüfgründe', original: 'Original', felder: 'Ausgelesene Felder', steuern: 'Steuern', positionen: 'Positionen',
    hinweisFeld: 'Ein Feld anklicken: Seine Fundstelle wird im Beleg umrahmt.',
    bestaetigt: 'im Bild bestätigt', nichtBestaetigt: 'nicht im Bild bestätigt', sicherheit: p => `Sicherheit des Modells ${p}`,
    xml: 'E-Rechnung (XML), so wie sie hereinkam',
    seite: (i, d) => `Seite ${i} von ${d}`,
    zustand: { Gebucht: 'Gebucht', Prüffall: 'Prüffall', Abgelehnt: 'Abgelehnt', Freigegeben: 'Freigegeben' },
    form: { digital: 'digitales PDF', scan_leicht: 'Scan, leicht verrauscht', scan_stark: 'Scan, stark verrauscht' },
    eRechnung: 'E-Rechnung', bild: 'Foto',
    s: {
      eingang: 'Eingang', ausgelesen: 'Ausgelesen', geprueft: 'Regeln geprüft', abgleich: 'Bildabgleich', gebucht: 'Gebucht',
      prueffall: 'Prüffall', freigegeben: 'Von Hand freigegeben', abgelehnt: 'Von Hand abgelehnt',
      ohneModell: t => `aus dem XML, ohne Modell, ${t}`, mitModell: (m, t) => `${m}, ${t}`,
      keine: 'keine Verstöße', verstoesse: n => n === 1 ? '1 Verstoß' : `${n} Verstöße`,
      bestaetigt: (b, n) => `${b} von ${n} Werten im Bild gefunden`, fehlt: w => `„${w}“ nicht im Bild`,
      zurPruefung: 'an einen Menschen', nach: t => `nach ${t} Bearbeitung`, versuch: 'würde Prüffall',
    },
    nichtImBild: w => `Im Bild nicht bestätigt: „${w}“ steht nicht im Text, den das Prüfmodell vom Dokument abgeschrieben hat.`,
    fuss: 'Alle Rechnungen sind erfunden, erzeugt vom Testdatengenerator des Projekts. Die E-Rechnung stammt aus der öffentlichen Testsuite der KoSIT (Apache-2.0).',
    fehler: 'Die Daten des Rundgangs konnten nicht geladen werden.',
    sprache: 'Sprache', zuHell: 'Zum hellen Design wechseln', zuDunkel: 'Zum dunklen Design wechseln',
  },
  en: {
    titel: 'Incoming invoices · Walkthrough', marke: 'Incoming invoices', zusatz: 'Demo with recorded examples',
    nav: 'Sections', ueberblick: 'Start', navErgebnisse: 'Results', navDemo: 'Demo', navEntwickler: 'For developers',
    h1: 'Invoices that enter themselves.',
    einleitung: 'An invoice comes in, as a PDF, a scan or an e-invoice. The system reads it, checks it and books it into the accounts on its own. If something is off, it hands the invoice to a person. The AI runs on a computer of its own; no invoice goes to a cloud.',
    einleitung2: 'The demo shows eight examples, exactly as the system handled them. The invoices and the system are German, so the invoices\' contents stay in German.',
    starten: 'Open the demo', ergebnisseAnsehen: 'See the results',
    fallwahl: 'Pick a case',
    erg: {
      h1: 'How well the system works',
      satz: (n, d, l, s) => `${n} invented invoices: ${d} digital PDFs, ${l} lightly and ${s} heavily noisy scans. For each one it was set beforehand whether the system may book it on its own or a person has to look at it.`,
      kaestchen: 'Each box is one invoice',
      kaestchenText: 'Filled means: the system decided correctly whether to book it itself or hand it to a person.',
      gebucht: n => `${n} booked on its own, as expected`, mensch: n => `${n} handed to a person, as expected`,
      vorsicht: n => `${n} handed over, though not needed`, falsch: n => `${n} booked, though a person should have checked`,
      zeile: (r, n) => `${r} of ${n} as expected`,
      kaestchenHinweis: 'Almost every deviation errs on the safe side: the invoice lands with a person once too often instead of being booked wrongly.',
      dubletteHinweis: 'The one invoice a person should have checked is a duplicate. Its first copy was not among the test invoices, so the system could not recognise it as a duplicate.',
      felder: 'Which details the AI reads correctly',
      felderText: 'Share of correctly read values per field, split by kind of invoice. The hardest are at the top.',
      vergleich: 'Compared with handling invoices by hand',
      kosten: 'Cost per invoice', fehler: 'Wrong details in the accounts', hand: 'By hand', system: 'System',
      vergleichHinweis: (min, quote, klaer) => `By hand: not measured here but derived from studies. About 10 minutes for handling an invoice end to end (APQC 2026, Billentis 2017) at €45 an hour (Destatis, labour costs 2025). System: the time a person needs for the invoices handed over (about ${min} each, measured by the developer; a clerk will take longer at first), plus queries to suppliers, which remain with AI too (for about ${quote} of invoices according to Ardent Partners 2025, a US survey; roughly ${klaer} each according to IOFM 2024).`,
      fehlerText: (q, f, n, h) => `${q} of the details in the invoices booked on their own were wrong (${f} of ${n}); by hand it is about ${h} (Barchard & Pace 2011, a lab experiment on data entry). With this few invoices that means roughly as good, not demonstrably better.`,
      blick: 'The second look catches misreadings',
      blickText: (e, v) => `For an experiment, ${v} key values in the booked invoices were falsified on purpose, as if the AI had misread them. The image check noticed ${e} of them.`,
      erkannt: 'caught', fehlalarme: n => `False alarms on correct values: ${n}`,
      verweis: 'For developers: all metrics, measurements and models →',
    },
    ent: {
      h1: 'For developers',
      satz: 'All metrics of the test run with their technical terms, as the core stored them.',
      messHinweis: 'The same sample of 80 test invoices was measured several times during development (versions V3, V5 and V6). V6 fixes an error found there (payment reminders and delivery notes read as invoices) and was checked beforehand on the calibration part, 200 other invoices. The dataset was generated again for this run: 50 of the 80 invoices have a different supplier or content, the mix of cases is the same. The checking model\'s (deepseek-ocr) tokens are not counted; its GPU time is.',
      felder: 'Fields: header data and line items', feld: 'Field', vorhanden: 'present', ausgelesen: 'read', richtig: 'correct',
      form: 'By kind of invoice', art: 'Kind', gesamt: 'Total', dokumente: 'Documents', auto: 'Straight-through', ergebnis: 'Outcome correct', verstoesse: 'Violations correct', fehlerquote: 'Field errors booked',
      abgleich: 'Image check', messung: 'Run time, models and cost',
      w: {
        lauf: 'Test run', vorgaenge: 'Booked cases checked', bestaetigt: 'Values confirmed in the image', abgefangen: 'Already caught by rules',
        erkannt: 'Misreadings caught / missed', fehlalarm: 'False alarms', versuch: 'Experiment: falsified values caught',
        laufzeit: 'Total run time', gpu: 'GPU time', laden: 'Loading models', tokens: 'Tokens in / out (reading model only)', dunkel: 'Time without a person (mean, including waiting: all invoices arrived at once)',
        pruefminuten: 'Review time per invoice handed over', personal: 'Staff cost per invoice', klaerung: 'of which supplier queries', rechen: 'Compute cost per invoice', cloud: 'The same in the cloud (reading model only)',
        durchlauf: 'Time until booked', tage: 'days', modelle: 'Models', versionen: 'Versions',
      },
    },
    stufen: [
      ['An invoice arrives', 'as a PDF, a scan or an e-invoice'],
      ['AI reads it', 'supplier, amount, IBAN and more'],
      ['Rules check it', 'Does the total add up? Is the supplier known? Booked before?'],
      ['A second look', 'A second AI reads it again: is that really on the invoice?'],
      ['Booked, or a person', 'Only unclear invoices land on a desk'],
    ],
    gemessen: n => `Results from ${n} test invoices`,
    kOhneMensch: 'Done without a person', kOhneMenschText: (d, n) => `${d} of ${n} invoices were booked without anyone touching them.`,
    kFalsch: 'Wrong details', kFalschText: (f, n, r, g) => `of the booked details were wrong (${f} of ${n}), about as many as by hand. They affected ${r} of the ${g} booked invoices. Amount, IBAN and invoice number were always right.`,
    kKosten: 'Cost per invoice', kKostenText: (vorher, min, quote) => `on average, instead of about ${vorher} by hand. This includes checking unclear invoices (about ${min} each) and queries to suppliers, which remain with AI too (for about ${quote} of invoices).`,
    quelle: (b, d) => `Measured on ${d} on invented invoices, with the AI models qwen3.6:27b and deepseek-ocr on one 24 GB graphics card.`,
    von: (i, n) => `Case ${i} of ${n}`, nr: 'No.', zurueck: 'Back', weiter: 'Next',
    ausLauf: d => `Recorded in the test run of ${d}`, einzeln: d => `Uploaded on its own on ${d}`,
    versuchKopf: 'Experiment, not recorded in operation',
    ablauf: 'Steps', gruende: 'Reasons for review', original: 'Original', felder: 'Fields read', steuern: 'Taxes', positionen: 'Line items',
    hinweisFeld: 'Click a field: its location in the document is outlined.',
    bestaetigt: 'confirmed in the image', nichtBestaetigt: 'not confirmed in the image', sicherheit: p => `Model confidence ${p}`,
    xml: 'E-invoice (XML) as it arrived',
    seite: (i, d) => `Page ${i} of ${d}`,
    zustand: { Gebucht: 'Booked', Prüffall: 'Review case', Abgelehnt: 'Rejected', Freigegeben: 'Approved' },
    form: { digital: 'digital PDF', scan_leicht: 'scan, light noise', scan_stark: 'scan, heavy noise' },
    eRechnung: 'e-invoice', bild: 'photo',
    s: {
      eingang: 'Received', ausgelesen: 'Read', geprueft: 'Rules checked', abgleich: 'Image check', gebucht: 'Booked',
      prueffall: 'Review case', freigegeben: 'Approved by hand', abgelehnt: 'Rejected by hand',
      ohneModell: t => `from the XML, no model, ${t}`, mitModell: (m, t) => `${m}, ${t}`,
      keine: 'no violations', verstoesse: n => n === 1 ? '1 violation' : `${n} violations`,
      bestaetigt: (b, n) => `${b} of ${n} values found in the image`, fehlt: w => `“${w}” not in the image`,
      zurPruefung: 'to a person', nach: t => `after ${t} of review`, versuch: 'would be a review case',
    },
    nichtImBild: w => `Not confirmed in the image: “${w}” is not in the text the checking model transcribed from the document.`,
    fuss: 'All invoices are fictional, made by the project\'s test data generator. The e-invoice comes from the public KoSIT test suite (Apache-2.0).',
    fehler: 'Could not load the walkthrough data.',
    sprache: 'Language', zuHell: 'Switch to the light theme', zuDunkel: 'Switch to the dark theme',
  },
};
const T = TEXTE[EN ? 'en' : 'de'];

// Die acht Fälle; Reihenfolge wie in Rundgang.Faelle. Zahlen kommen aus den Daten (k: Kennzahlen, f: der Fall).
const FAELLE = {
  de: {
    'e-rechnung': ['E-Rechnung: ohne Modell gelesen', (f, k) => `Eine XRechnung aus der öffentlichen Testsuite der KoSIT. Der Kern liest sie direkt aus dem XML, in ${sekunden(f.ereignisse[1].daten.laufzeit_s)} und ohne Sprachmodell. Die Prüfregeln laufen trotzdem: Die Testrechnung ist von 2016, ihr Lieferant steht nicht in den Stammdaten, ihre USt-IdNr. ist ein Platzhalter. Deshalb wird sie ein Prüffall.`],
    gebucht: ['Fehlerfrei: ohne Mensch gebucht', () => 'Eine digitale PDF-Rechnung. Das Modell liest die Felder aus, keine Prüfregel schlägt an, und ein zweites Modell findet jeden wichtigen Wert auch im Bild der Rechnung wieder. Das System bucht sie selbst ins Test-ERP.'],
    scan: ['Schlechter Scan: trotzdem gebucht', (f, k) => `Ein stark verrauschter Scan. Die Texterkennung liefert genug, damit alle Regeln und der Bildabgleich bestehen. Bei stark verrauschten Scans gelingt das nur bei ${prozent(k.nachForm.scan_stark.automatisierungsquote)} der Rechnungen, die übrigen gehen an einen Menschen.`],
    summe: ['Summenfehler: Prüffall', () => 'Netto plus Steuer ergibt nicht den Bruttobetrag, der auf der Rechnung steht. Der Fehler steckt wirklich im Dokument, der Testdatengenerator hat ihn absichtlich eingebaut. Die Summenregel stoppt die Rechnung, bevor sie gebucht wird.'],
    lieferant: ['Unbekannter Lieferant: Prüffall', () => 'Der Lieferant steht nicht in den Stammdaten des ERP. Das kann ein neuer Lieferant sein, aber auch ein Betrugsversuch. Ein Mensch muss ihn erst prüfen, bevor die Rechnung gebucht wird.'],
    dublette: ['Dublette: dieselbe Rechnung zweimal', () => 'Dieselbe Rechnung kam ein zweites Mal herein, als unscharfes Foto. Das ERP kennt Lieferant und Rechnungsnummer schon, deshalb wurde sie ein Prüffall. Ein Mensch gab sie trotzdem frei. Beim Buchen lehnte das ERP die zweite Buchung ab, der Vorgang kam zurück und wurde abgelehnt. Aufgezeichnet mit einer früheren Version, die Bilder noch mit dem kleinen Modell qwen3.5:4b las.'],
    faelschung: ['Falsche Rechnungsnummer: der Bildabgleich findet sie', (f, k, d) => `Was, wenn das Modell die Rechnungsnummer falsch liest? Keine Prüfregel merkt das, nur der Bildabgleich. Für diesen Versuch ist die Nummer aus Fall 2 verfälscht (${f.versuch.richtig} → ${f.versuch.verfaelscht}), und der Bildabgleich des Kerns läuft noch einmal über die gespeicherte Abschrift des Prüfmodells. Die falsche Nummer steht nicht im Bild, die Rechnung würde ein Prüffall. Über alle gebuchten Rechnungen erkannte dieser Versuch ${d.versuch28.erkannt} von ${d.versuch28.verfaelscht} Verfälschungen.`],
    mahnung: ['Mahnung: nicht gebucht', () => 'Eine Zahlungserinnerung zu einer früheren Rechnung. Das Modell erkennt sie als Mahnung, und eine Mahnung wird nie gebucht. Die Prüfregel sucht stattdessen die gemahnte Rechnung im ERP: Sie ist dort nicht gebucht. Ein Mensch muss klären, ob sie je eingegangen ist.'],
  },
  en: {
    'e-rechnung': ['E-invoice: read without a model', (f, k) => `An XRechnung from the public KoSIT test suite. The core reads it straight from the XML, in ${sekunden(f.ereignisse[1].daten.laufzeit_s)} and without a language model. The check rules still run: the test invoice is from 2016, its supplier is not in the master data, and its VAT ID is a placeholder. So it becomes a review case.`],
    gebucht: ['No errors: booked without a person', () => 'A digital PDF invoice. The model reads the fields, no check rule fires, and a second model finds every key value in the image of the invoice too. The system books it into the test ERP on its own.'],
    scan: ['Poor scan: booked anyway', (f, k) => `A scan with heavy noise. Text recognition gets enough out of it for all rules and the image check to pass. With heavily noisy scans that works for only ${prozent(k.nachForm.scan_stark.automatisierungsquote)} of the invoices; the rest go to a person.`],
    summe: ['Wrong total: review case', () => 'Net plus tax does not add up to the gross amount printed on the invoice. The error really is in the document; the test data generator put it there on purpose. The totals rule stops the invoice before it is booked.'],
    lieferant: ['Unknown supplier: review case', () => 'The supplier is not in the ERP master data. It may be a new supplier, or an attempt at fraud. A person has to check it before the invoice is booked.'],
    dublette: ['Duplicate: the same invoice twice', () => 'The same invoice came in a second time, as a blurry photo. The ERP already knows the supplier and invoice number, so it became a review case. A person approved it anyway. When booking, the ERP refused the second booking, the case came back and was rejected. Recorded with an earlier version that still read images with the small model qwen3.5:4b.'],
    faelschung: ['Wrong invoice number: the image check catches it', (f, k, d) => `What if the model misreads the invoice number? No check rule notices, only the image check. For this experiment the number from case 2 is falsified (${f.versuch.richtig} → ${f.versuch.verfaelscht}), and the core's image check runs again over the stored transcript of the checking model. The wrong number is not in the image, so the invoice would become a review case. Across all booked invoices this experiment caught ${d.versuch28.erkannt} of ${d.versuch28.verfaelscht} falsifications.`],
    mahnung: ['Payment reminder: not booked', () => 'A payment reminder for an earlier invoice. The model recognises it as a reminder, and a reminder is never booked. Instead, the check rule looks for the reminded invoice in the ERP: it has not been booked there. A person has to find out whether it ever arrived.'],
  },
}[EN ? 'en' : 'de'];

const FELDER_EN = {
  '/kopfdaten/lieferant/name': 'Supplier', '/kopfdaten/lieferant/anschrift': 'Supplier address', '/kopfdaten/ust_idnr': 'VAT ID',
  '/kopfdaten/steuernummer': 'Tax number', '/kopfdaten/empfaenger/name': 'Recipient', '/kopfdaten/empfaenger/anschrift': 'Recipient address',
  '/kopfdaten/empfaenger/uid': 'Recipient VAT ID', '/kopfdaten/rechnungsnummer': 'Invoice number', '/kopfdaten/rechnungsdatum': 'Invoice date',
  '/kopfdaten/leistungszeitraum/von': 'Service from', '/kopfdaten/leistungszeitraum/bis': 'Service until', '/kopfdaten/bestellnummer': 'Order number',
  '/kopfdaten/waehrung': 'Currency', '/kopfdaten/bruttobetrag': 'Gross amount', '/kopfdaten/iban': 'IBAN', '/kopfdaten/faelligkeitsdatum': 'Due date',
};
const REGELN_EN = {
  pflichtangaben: 'Mandatory details missing', ust_idnr_format: 'VAT ID invalid', datum_plausibel: 'Date implausible',
  lieferant_unbekannt: 'Supplier unknown', summe: 'Totals do not add up', dublette: 'Already booked (duplicate)',
  bestellnummer_fehlt: 'No order number', mahnung: 'Payment reminder', nicht_im_bild_bestaetigt: 'Not confirmed in the image',
};
const SPALTEN = {
  steuern: [['steuersatz', 'Steuersatz %', 'Tax rate %'], ['nettobetrag', 'Netto', 'Net'], ['steuerbetrag', 'Steuer', 'Tax']],
  positionen: [['beschreibung', 'Beschreibung', 'Description'], ['menge', 'Menge', 'Qty'], ['einheit', 'Einheit', 'Unit'],
    ['einzelpreis_netto', 'Einzelpreis', 'Unit price'], ['betrag_netto', 'Betrag netto', 'Net amount']],
};

// ---------- Hilfen ----------
const $ = id => document.getElementById(id);
function el(tag, attrs = {}, ...kinder) {
  const e = document.createElement(tag);
  for (const [k, v] of Object.entries(attrs)) {
    if (v == null || v === false) continue;
    if (k === 'class') e.className = v; else if (k.startsWith('on')) e.addEventListener(k.slice(2), v); else e.setAttribute(k, v === true ? '' : v);
  }
  e.append(...kinder.flat().filter(k => k != null && k !== false)); // Strings als Text, nie als HTML
  return e;
}
const SVG = 'http://www.w3.org/2000/svg';
// Wie Components/Zeichen.razor: Zustand nicht nur über die Farbe.
function zeichen(art) {
  const s = document.createElementNS(SVG, 'svg');
  s.setAttribute('class', `zeichen zeichen-${art}`); s.setAttribute('viewBox', '0 0 16 16'); s.setAttribute('width', '16'); s.setAttribute('height', '16'); s.setAttribute('aria-hidden', 'true');
  const pfade = {
    ok: ['M5 8.25l2 2 4-4.25'], verstoss: ['M5.5 5.5l5 5M10.5 5.5l-5 5'], unsicher: [],
  }[art];
  const kreis = document.createElementNS(SVG, 'circle');
  Object.entries({ cx: 8, cy: 8, r: 6.25, fill: 'none', stroke: 'currentColor', 'stroke-width': 1.5 }).forEach(([k, v]) => kreis.setAttribute(k, v));
  s.append(kreis);
  for (const d of pfade) {
    const p = document.createElementNS(SVG, 'path');
    Object.entries({ d, fill: 'none', stroke: 'currentColor', 'stroke-width': 1.5, 'stroke-linecap': 'round', 'stroke-linejoin': 'round' }).forEach(([k, v]) => p.setAttribute(k, v));
    s.append(p);
  }
  if (art === 'unsicher') { const p = document.createElementNS(SVG, 'path'); p.setAttribute('d', 'M8 1.75a6.25 6.25 0 0 1 0 12.5z'); p.setAttribute('fill', 'currentColor'); s.append(p); }
  return s;
}
const prozent = (x, stellen = 1) => x == null ? '–' : new Intl.NumberFormat(SPRACHE, { style: 'percent', maximumFractionDigits: stellen }).format(x);
const euro = (x, stellen = 2) => new Intl.NumberFormat(SPRACHE, { style: 'currency', currency: 'EUR', maximumFractionDigits: stellen }).format(x);
const zahl = (x, stellen = 2) => new Intl.NumberFormat(SPRACHE, { maximumFractionDigits: stellen }).format(x);
const sekunden = s => s < 1 ? `${zahl(s * 1000, 0)} ms` : `${zahl(s, 1)} s`;
const datum = d => new Date(d).toLocaleDateString(SPRACHE, { day: '2-digit', month: '2-digit', year: 'numeric' });
const wert = (wurzel, zeiger) => zeiger.split('/').filter(Boolean).reduce((k, t) => k?.[t], wurzel);
function text(v) {
  if (v == null) return '';
  // Ganze Zahlen (Mengen, Sätze) ohne, Beträge mit zwei Nachkommastellen.
  if (typeof v === 'number') return Number.isInteger(v) ? zahl(v, 0) : new Intl.NumberFormat(SPRACHE, { minimumFractionDigits: 2, maximumFractionDigits: 2 }).format(v);
  if (/^\d{4}-\d{2}-\d{2}$/.test(v)) return datum(v);
  return String(v);
}
const regel = g => EN ? (REGELN_EN[g.kennung] ?? g.kennung) : g.meldung;

// ---------- Ansichten ----------
let daten;

/** Falsche Felder in den selbst gebuchten Rechnungen, gezählt aus den Dokumenten des Messlaufs. */
function fehlerzahlen() {
  const gebucht = daten.dokumente.filter(d => d.ergebnis === 'Dunkelverarbeitung');
  return {
    falsch: gebucht.reduce((s, d) => s + d.falscheFelder, 0), felder: gebucht.reduce((s, d) => s + d.verglicheneFelder, 0),
    rechnungen: gebucht.filter(d => d.falscheFelder > 0).length, gebucht: gebucht.length,
  };
}

function ueberblick() {
  const k = daten.kennzahlen, n = daten.nachher;
  return [
    el('section', { class: 'start-kopf rundgang-kopf' },
      el('div', { class: 'start-text' },
        el('h1', {}, T.h1),
        el('p', { class: 'einleitung' }, T.einleitung),
        el('p', { class: 'einleitung' }, T.einleitung2),
        el('div', { class: 'knopfreihe' },
          el('a', { class: 'knopf primaer', href: `?fall=${daten.faelle[0].id}`, onclick: gehe(daten.faelle[0].id) }, T.starten),
          el('a', { class: 'knopf', href: '?seite=ergebnisse', onclick: gehe(null, 'ergebnisse') }, T.ergebnisseAnsehen)))),
    el('section', { class: 'flaeche ablauf' },
      el('ol', { class: 'prozessleiste' }, T.stufen.map(([name, t]) => el('li', {}, el('span', { class: 'stufe-name' }, name), el('span', { class: 'stufe-text' }, t))))),
    el('section', { class: 'messung' },
      el('div', { class: 'abschnittskopf' }, el('h2', {}, T.gemessen(k.dokumente))),
      el('div', { class: 'kacheln' },
        kachel(T.kOhneMensch, prozent(k.automatisierungsquote), T.kOhneMenschText(k.verteilung.dunkelverarbeitung, k.dokumente)),
        kachel(T.kFalsch, prozent(k.fehlerquote.felder, 2), (z => T.kFalschText(zahl(z.falsch, 0), zahl(z.felder, 0), z.rechnungen, z.gebucht))(fehlerzahlen())),
        kachel(T.kKosten, euro(n.personalkosten.wert), T.kKostenText(euro(daten.vorher.personalkosten), `${zahl(n.pruefminuten.wert * 60, 0)} s`, prozent(daten.vorher.ausnahmequote, 0)))),
      el('p', { class: 'hinweistext' }, T.quelle(daten.messlauf.bezeichnung, datum(daten.messlauf.gestartet)))),
  ];
}

function kachel(titel, gross, hinweis) {
  return el('article', { class: 'flaeche kachel' }, el('h3', {}, titel), el('p', { class: 'grosszahl' }, el('strong', {}, gross)), el('p', { class: 'hinweis' }, hinweis));
}

/** Der Fall, wie er gespeichert ist; beim Versuch mit verfälschter Nummer und dem Ergebnis des erneuten Bildabgleichs. */
function sicht(f) {
  if (!f.versuch) return { rechnung: f.rechnung, gruende: f.gruende, ereignisse: f.ereignisse, zustand: f.zustand };
  const { feld, verfaelscht } = f.versuch;
  const rechnung = structuredClone(f.rechnung);
  rechnung.kopfdaten.rechnungsnummer = verfaelscht;
  const bis = f.ereignisse.findIndex(e => e.art === 'Abgeglichen');
  const abgleich = structuredClone(f.ereignisse[bis]);
  abgleich.daten.felder = abgleich.daten.felder.map(x => x.feld === feld ? { ...x, wert: verfaelscht, bestaetigt: false } : x);
  abgleich.versuch = true;
  return {
    rechnung, zustand: 'Prüffall',
    gruende: [{ kennung: 'nicht_im_bild_bestaetigt', art: 'auslesebedingt', felder: [feld], meldung: T.nichtImBild(verfaelscht) }],
    ereignisse: [...f.ereignisse.slice(0, bis), abgleich, { art: 'Prüffall', daten: {}, versuch: true }],
  };
}

function schritte(f, s) {
  const liste = [];
  for (const e of s.ereignisse) {
    const d = e.daten;
    if (e.art === 'Eingegangen') liste.push([T.s.eingang, f.datei]);
    else if (e.art === 'Ausgelesen') liste.push([T.s.ausgelesen, d.pipeline === 'fastpath' ? T.s.ohneModell(sekunden(d.laufzeit_s)) : T.s.mitModell(d.modell, sekunden(d.laufzeit_s))]);
    else if (e.art === 'Geprüft') liste.push([T.s.geprueft, d.verstoesse.length ? T.s.verstoesse(d.verstoesse.length) : T.s.keine]);
    else if (e.art === 'Abgeglichen') {
      const falsch = d.felder.find(x => !x.bestaetigt);
      liste.push([T.s.abgleich, falsch ? T.s.fehlt(falsch.wert) : T.s.bestaetigt(d.felder.length, d.felder.length)]);
    }
    else if (e.art === 'Gebucht') liste.push([T.s.gebucht, d.buchungsnummer]);
    else if (e.art === 'Prüffall') liste.push([T.s.prueffall, e.versuch ? T.s.versuch : T.s.zurPruefung]);
    else if (e.art === 'Freigegeben') liste.push([T.s.freigegeben, T.s.nach(sekunden(d.bearbeitungszeit_s))]);
    else if (e.art === 'Abgelehnt') liste.push([T.s.abgelehnt, [d.begruendung && `„${d.begruendung}“`, T.s.nach(sekunden(d.bearbeitungszeit_s))].filter(Boolean).join(' · ')]);
  }
  return el('ol', { class: 'prozessleiste schritte', 'aria-label': T.ablauf },
    liste.map(([name, t], i) => el('li', { class: i === liste.length - 1 ? 'aktiv' : null }, el('span', { class: 'stufe-name' }, name), el('span', { class: 'stufe-text' }, t))));
}

function fallansicht(f) {
  const i = daten.faelle.indexOf(f), s = sicht(f), [titel, erklaerung] = FAELLE[f.id];
  const r = s.rechnung, kopf = r.kopfdaten;
  const herkunft = f.messlauf ? T.ausLauf(datum(daten.messlauf.gestartet)) : T.einzeln(datum(f.eingegangen));
  const art = f.pipeline === 'fastpath' ? T.eRechnung : f.form ? T.form[f.form] : T.bild;
  const abgleich = s.ereignisse.find(e => e.art === 'Abgeglichen')?.daten.felder ?? [];
  const vorher = daten.faelle[i - 1], nachher = daten.faelle[i + 1];

  const fokus = el('div', { class: 'fundstelle', hidden: true, 'aria-hidden': 'true' });
  const original = el('section', { class: 'original', 'aria-label': T.original },
    f.xml ? [el('h2', { class: 'visuell-versteckt' }, T.xml), el('pre', { class: 'xml-quelle' }, f.xml)]
      : f.seiten.map((src, n) => el('div', { class: 'seite', 'data-seite': n + 1 },
        el('img', { src, alt: `${T.seite(n + 1, f.seiten.length)}: ${f.datei}`, loading: n ? 'lazy' : null }))));

  // Fundstelle: zuerst die des Auslesens (Rechteck), sonst der Streifen des Bildabgleichs (volle Breite).
  function zeige(zeiger) {
    const a = f.fundstellen?.[zeiger], b = abgleich.find(x => x.feld === zeiger)?.fundstelle;
    const ort = a ?? (b && { seite: b.seite, links: 0, rechts: 1, oben: b.oben, unten: b.unten });
    const seite = ort && original.querySelector(`.seite[data-seite="${ort.seite}"]`);
    if (!seite) { fokus.hidden = true; return; }
    Object.assign(fokus.style, { left: `${ort.links * 100}%`, top: `${ort.oben * 100}%`, width: `${(ort.rechts - ort.links) * 100}%`, height: `${(ort.unten - ort.oben) * 100}%` });
    fokus.hidden = false; seite.append(fokus);
    fokus.scrollIntoView({ block: 'nearest', behavior: 'smooth' });
  }

  const felder = daten.felder.filter(x => wert(r, x.zeiger) != null).map(({ zeiger, name }) => {
    // Wie im Kern: „nicht im Bild bestätigt“ macht das Feld gelb, nicht rot, und steht nicht als Regelverstoß am Feld.
    const verstoesse = s.gruende.filter(g => g.kennung !== 'nicht_im_bild_bestaetigt' && g.felder?.includes(zeiger));
    const ab = abgleich.find(x => x.feld === zeiger);
    const unsicher = ab && !ab.bestaetigt;
    const p = f.wahrscheinlichkeiten?.[zeiger];
    const id = 'feld' + zeiger.replaceAll('/', '-');
    const beschreibung = [verstoesse.length && id + '-m', ab && id + '-b'].filter(Boolean).join(' ') || null;
    return el('div', { class: ['feld', verstoesse.length ? 'verstoss' : null, unsicher ? 'unsicher' : null].filter(Boolean).join(' ') },
      el('label', { for: id }, EN ? FELDER_EN[zeiger] ?? name : name),
      el('input', { id, readonly: true, value: text(wert(r, zeiger)), title: p != null ? T.sicherheit(prozent(p, 0)) : null, 'aria-describedby': beschreibung, onfocus: () => zeige(zeiger), onclick: () => zeige(zeiger) }),
      ab ? el('span', { class: 'meldung abgleich', id: id + '-b' }, zeichen(ab.bestaetigt ? 'ok' : 'unsicher'), ab.bestaetigt ? T.bestaetigt : T.nichtBestaetigt) : null,
      verstoesse.length ? el('span', { class: 'meldung', id: id + '-m' }, zeichen('verstoss'), verstoesse.map(regel).join(' ')) : null);
  });

  return [
    el('nav', { class: 'fallwahl', 'aria-label': T.fallwahl }, daten.faelle.map((x, n) =>
      el('a', { href: `?fall=${x.id}`, class: x === f ? 'aktiv' : null, 'aria-current': x === f ? 'page' : null, onclick: gehe(x.id) },
        el('span', { class: 'nummer' }, String(n + 1)), FAELLE[x.id][0].split(':')[0]))),
    el('div', { class: 'fallkopf' },
      el('p', { class: 'fallnummer' }, T.von(i + 1, daten.faelle.length)),
      el('div', { class: 'falltitel' },
        el('div', {},
          el('h1', {}, titel),
          el('p', { class: 'unterzeile' }, [f.datei, art, herkunft].join(' · '), ' ',
            el('span', { class: `zustand zustand-${s.zustand.toLowerCase()}` }, T.zustand[s.zustand] ?? s.zustand))),
        el('div', { class: 'rueckenschild', 'aria-label': 'Beleg' },
          el('span', { class: 'lieferant' }, kopf.lieferant?.name ?? ''),
          kopf.rechnungsnummer ? el('span', { class: 'nebenbei' }, `${T.nr} ${kopf.rechnungsnummer}`) : null,
          kopf.bruttobetrag != null ? el('span', { class: 'betrag' }, new Intl.NumberFormat(SPRACHE, { style: 'currency', currency: kopf.waehrung ?? 'EUR' }).format(kopf.bruttobetrag)) : null)),
      f.versuch ? el('div', { class: 'warnbanner', role: 'note' }, zeichen('unsicher'), el('div', {}, el('strong', {}, T.versuchKopf + '. '), erklaerung(f, daten.kennzahlen, daten)))
        : el('p', { class: 'einleitung' }, erklaerung(f, daten.kennzahlen, daten)),
      el('h2', {}, T.ablauf), schritte(f, s),
      s.gruende.length ? [el('h2', {}, T.gruende), el('ul', { class: 'gruende' },
        s.gruende.map(g => el('li', {}, zeichen(g.art === 'fachlich' ? 'verstoss' : 'unsicher'), el('span', {}, regel(g)))))] : null,
      f.seiten && (Object.keys(f.fundstellen ?? {}).length || abgleich.some(x => x.fundstelle)) ? el('p', { class: 'hinweistext' }, T.hinweisFeld) : null),
    el('div', { class: 'pruefung' },
      original,
      el('section', { class: 'felder', 'aria-label': T.felder },
        el('h2', {}, T.felder), felder,
        tabelle(T.steuern, kopf.steuern, SPALTEN.steuern),
        tabelle(T.positionen, r.positionen, SPALTEN.positionen))),
    el('div', { class: 'knopfreihe blaettern' },
      el('a', { class: 'knopf', href: vorher ? `?fall=${vorher.id}` : '?', onclick: gehe(vorher?.id) }, '← ', vorher ? T.zurueck : T.ueberblick),
      nachher ? el('a', { class: 'knopf primaer', href: `?fall=${nachher.id}`, onclick: gehe(nachher.id) }, T.weiter, ' →') : null),
  ];
}

// ---------- Ergebnisse: Bilder statt Tabellen ----------
const FORMEN = ['digital', 'scan_leicht', 'scan_stark'];
const feldname = zeiger => { const f = daten.felder.find(x => x.zeiger === zeiger); return f ? (EN ? FELDER_EN[zeiger] ?? f.name : f.name) : null; };
const breite = x => `${Math.round(x * 1000) / 10}%`;

/** Wie die Rechnung ausging, gemessen an dem, was vorab festgelegt war. */
function ausgang(d) {
  const gebucht = d.ergebnis === 'Dunkelverarbeitung', sollGebucht = d.erwartet === 'Dunkelverarbeitung';
  return gebucht ? (sollGebucht ? 'gebucht' : 'falsch') : (sollGebucht ? 'vorsicht' : 'mensch');
}

function ergebnisse() {
  const k = daten.kennzahlen, E = T.erg, docs = daten.dokumente;
  const anzahl = a => docs.filter(d => ausgang(d) === a).length;
  const proForm = form => docs.filter(d => d.form === form).length;

  const raster = el('section', { class: 'flaeche diagramm' },
    el('h2', {}, E.kaestchen), el('p', { class: 'diagramm-text' }, E.kaestchenText),
    el('div', { class: 'kaestchen-raster' }, FORMEN.map(form => {
      const zeile = docs.filter(d => d.form === form);
      const richtig = zeile.filter(d => ['gebucht', 'mensch'].includes(ausgang(d))).length;
      return el('div', { class: 'kaestchen-zeile' },
        el('span', { class: 'kaestchen-name' }, T.form[form][0].toUpperCase() + T.form[form].slice(1)),
        el('span', { class: 'kaestchen-reihe' }, zeile.map(d => el('i', { class: `kaestchen ${ausgang(d)}`, title: `${d.dokument}: ${E[ausgang(d)](1).replace(/^1 /, '')}` }))),
        el('span', { class: 'kaestchen-zahl' }, E.zeile(richtig, zeile.length)));
    })),
    el('ul', { class: 'kaestchen-legende' }, ['gebucht', 'mensch', 'vorsicht', 'falsch'].filter(a => anzahl(a)).map(a =>
      el('li', {}, el('i', { class: `kaestchen ${a}` }), E[a](anzahl(a))))),
    el('p', { class: 'hinweistext' }, E.kaestchenHinweis),
    // Die eine Fehlbuchung des Messlaufs V6: doc-0441 ist Dublette von doc-0432, das nicht in der Stichprobe liegt (TICKETS.md, Ticket 27).
    docs.some(d => ausgang(d) === 'falsch' && d.dokument === 'doc-0441') ? el('p', { class: 'hinweistext' }, E.dubletteHinweis) : null);

  // Ein Punkt je Art der Rechnung auf derselben Linie.
  const zeiger = Object.keys(k.felder).filter(feldname);
  const quote = (f, z) => { const w = f.felder[z]; return w && w.vorhanden ? w.richtig / w.vorhanden : null; };
  const felder = el('section', { class: 'flaeche diagramm' },
    el('h2', {}, E.felder), el('p', { class: 'diagramm-text' }, E.felderText),
    el('div', { class: 'punktdiagramm' },
      zeiger.sort((a, b) => quote(k, a) - quote(k, b)).map(z => el('div', { class: 'punkt-zeile' },
        el('span', { class: 'punkt-name' }, feldname(z)),
        el('span', { class: 'punkt-spur' }, FORMEN.map(form => {
          const q = quote(k.nachForm[form], z);
          return q == null ? null : el('i', { class: `form-${form}`, style: `left:${breite(q)}`, title: `${T.form[form]}: ${prozent(q, 0)}` });
        })),
        el('span', { class: 'punkt-wert' }, prozent(quote(k, z), 0)))),
      el('div', { class: 'punkt-zeile punkt-achse', 'aria-hidden': 'true' }, el('span'), el('span', {}, ...['0 %', '25 %', '50 %', '75 %', '100 %'].map(t => el('span', {}, EN ? t.replace(' ', '') : t))), el('span'))),
    el('ul', { class: 'kaestchen-legende' }, FORMEN.map(form => el('li', {}, el('i', { class: `punkt-zeichen form-${form}` }), `${T.form[form]} (${proForm(form)})`))));

  const n = daten.nachher;
  const paar = (titel, vorher, nachher, text) => el('div', {},
    el('h3', {}, titel),
    el('div', { class: 'paar' }, [[E.hand, vorher, 'vorher'], [E.system, nachher, 'nachher']].map(([name, w, cls]) =>
      el('div', { class: `paar-zeile ${cls}` },
        el('span', { class: 'paar-name' }, name),
        el('div', { class: 'bahn' }, el('span', { class: 'paar-balken', style: `width:${breite(Math.max(w / Math.max(vorher, nachher), 0.01))}` })),
        el('span', { class: 'paar-wert' }, el('strong', {}, text(w)))))));
  const vergleich = el('section', { class: 'flaeche diagramm' },
    el('h2', {}, E.vergleich),
    el('div', { class: 'diagrammreihe' },
      paar(E.kosten, daten.vorher.personalkosten, n.personalkosten.wert, w => euro(w)),
      (z => el('div', {}, el('h3', {}, E.fehler),
        el('p', { class: 'diagramm-text' }, E.fehlerText(prozent(k.fehlerquote.felder, 2), zahl(z.falsch, 0), zahl(z.felder, 0), prozent(daten.vorher.fehlerquote, 0)))))(fehlerzahlen())),
    el('p', { class: 'hinweistext' }, E.vergleichHinweis(`${zahl(n.pruefminuten.wert * 60, 0)} s`, prozent(daten.vorher.ausnahmequote, 0), `${zahl(daten.vorher.klaerungMinuten, 0)} min`)));

  const v = daten.versuch28;
  const blick = el('section', { class: 'flaeche diagramm' },
    el('h2', {}, E.blick),
    el('div', { class: 'blick' },
      el('p', { class: 'grosszahl' }, el('strong', {}, prozent(v.erkannt / v.verfaelscht)), E.erkannt),
      el('div', {}, el('p', { class: 'diagramm-text' }, E.blickText(v.erkannt, v.verfaelscht)),
        el('div', { class: 'bahn blick-bahn' }, el('span', { class: 'paar-balken', style: `width:${breite(v.erkannt / v.verfaelscht)}` })),
        el('p', { class: 'hinweistext' }, E.fehlalarme(v.fehlalarme)))));

  return [
    el('header', { class: 'ergebnis-kopf' }, el('h1', {}, E.h1), el('p', { class: 'einleitung' }, E.satz(k.dokumente, ...FORMEN.map(proForm)))),
    raster, felder, el('div', { class: 'raster-2' }, vergleich, blick),
    el('p', {}, el('a', { class: 'verweis', href: '?seite=entwickler', onclick: gehe(null, 'entwickler') }, E.verweis)),
  ];
}

// ---------- Für Entwickler: alle Zahlen mit Fachbegriffen ----------
function entwickler() {
  const k = daten.kennzahlen, n = daten.nachher, D = T.ent, W = D.w;
  const tab = (kopf, zeilen) => el('div', { class: 'tabellenansicht' }, el('table', { class: 'feldtabelle zahlen' },
    el('thead', {}, el('tr', {}, kopf.map(h => el('th', { scope: 'col' }, h)))),
    el('tbody', {}, zeilen.map(z => el('tr', {}, z.map((c, i) => el(i ? 'td' : 'th', i ? {} : { scope: 'row' }, c)))))));
  const liste = paare => el('dl', { class: 'werteliste' }, paare.flatMap(([a, b]) => [el('dt', {}, a), el('dd', {}, b)]));
  const spanne = w => `${zahl(w.wert)} (${zahl(w.von)}–${zahl(w.bis)})`;

  const feldzeilen = [...Object.entries(k.felder), ...Object.entries(k.positionen)].map(([z, w]) =>
    [el('span', {}, feldname(z) ?? '', el('code', {}, z)), w.vorhanden, w.ausgelesen, w.richtig, zahl(w.precision, 3), zahl(w.recall, 3)]);
  const formzeile = (name, f) => [name, f.dokumente, prozent(f.automatisierungsquote), prozent(f.ergebnisRichtig), prozent(f.verstoesseRichtig), prozent(f.fehlerquote.felder, 2)];
  const b = k.bildabgleich, v = daten.versuch28, m = k.messung;

  return [
    el('header', { class: 'ergebnis-kopf' }, el('h1', {}, D.h1), el('p', { class: 'einleitung' }, D.satz)),
    el('section', { class: 'flaeche diagramm' }, el('h2', {}, D.form),
      tab([D.art, D.dokumente, D.auto, D.ergebnis, D.verstoesse, D.fehlerquote], [...FORMEN.map(f => formzeile(T.form[f], k.nachForm[f])), formzeile(D.gesamt, k)])),
    el('section', { class: 'flaeche diagramm' }, el('h2', {}, D.felder),
      tab([D.feld, D.vorhanden, D.ausgelesen, D.richtig, 'Precision', 'Recall'], feldzeilen)),
    el('div', { class: 'raster-2' },
      el('section', { class: 'flaeche diagramm' }, el('h2', {}, D.abgleich), liste([
        [W.vorgaenge, b.vorgaenge], [W.bestaetigt, b.bestaetigt], [W.abgefangen, b.vonRegelnAbgefangen],
        [W.erkannt, `${b.erkannt} / ${b.uebersehen}`], [W.fehlalarm, b.fehlalarm], [W.versuch, `${v.erkannt} / ${v.verfaelscht}, ${W.fehlalarm} ${v.fehlalarme}`]])),
      el('section', { class: 'flaeche diagramm' }, el('h2', {}, D.messung), liste([
        [W.lauf, `${daten.messlauf.bezeichnung}, ${datum(daten.messlauf.gestartet)}`],
        [W.laufzeit, sekunden(m.laufzeitS)], [W.gpu, sekunden(m.gpuSekunden)], [W.laden, sekunden(m.ladezeitS)],
        [W.tokens, `${zahl(m.eingabetokens, 0)} / ${zahl(m.ausgabetokens, 0)}`], [W.dunkel, sekunden(m.durchlaufzeitDunkelS)],
        [W.pruefminuten, `${spanne(n.pruefminuten)} min`], [W.personal, `${spanne(n.personalkosten)} €`], [W.klaerung, `${spanne(n.klaerungskosten)} €`], [W.rechen, euro(n.rechenkosten, 5)],
        [W.cloud, `${zahl(n.cloudUsd, 5)} USD`], [W.durchlauf, `${spanne(n.durchlaufzeitTage)} ${W.tage}`],
        [W.modelle, el('span', {}, Object.entries(k.modelle).map(([name, digest]) => el('span', { class: 'modell' }, name, ' ', el('code', {}, digest.slice(0, 12)))))],
        [W.versionen, Object.entries(k.versionen).map(([a, b]) => `${a} ${b}`).join(' · ')]]),
        el('p', { class: 'hinweistext' }, D.messHinweis))),
  ];
}

function tabelle(titel, zeilen, spalten) {
  if (!zeilen?.length) return null;
  return [el('h2', {}, titel), el('div', { class: 'tabellenansicht' }, el('table', { class: 'feldtabelle' },
    el('thead', {}, el('tr', {}, spalten.map(([, de, en]) => el('th', { scope: 'col' }, EN ? en : de)))),
    el('tbody', {}, zeilen.map(z => el('tr', {}, spalten.map(([feld]) => el('td', {}, text(z[feld]))))))))];
}

// ---------- Sprache und Thema ----------
// Ohne gespeicherte Wahl folgt das Thema dem System (rundgang.css); der Schalter legt es fest.
// shortcut: die Wahl wird erst mit diesem (defer-)Skript gesetzt, wer gegen sein System gewählt hat, sieht kurz das andere Thema.
const THEMA = 'demo-thema';
const html = document.documentElement;
try { const t = localStorage.getItem(THEMA); if (t === 'hell' || t === 'dunkel') html.dataset.thema = t; } catch { /* kein Speicher, dann wie das System */ }
const dunkel = () => (html.dataset.thema ?? (matchMedia('(prefers-color-scheme: dark)').matches ? 'dunkel' : 'hell')) === 'dunkel';

function symbol(d) {
  const s = document.createElementNS(SVG, 'svg');
  Object.entries({ viewBox: '0 0 20 20', width: 18, height: 18, 'aria-hidden': 'true', fill: 'none', stroke: 'currentColor', 'stroke-width': 1.5, 'stroke-linecap': 'round', 'stroke-linejoin': 'round' }).forEach(([k, v]) => s.setAttribute(k, v));
  const p = document.createElementNS(SVG, 'path'); p.setAttribute('d', d); s.append(p);
  return s;
}
const MOND = 'M16 12.5A6.5 6.5 0 0 1 7.5 4a6.5 6.5 0 1 0 8.5 8.5z';
const SONNE = 'M10 6.5a3.5 3.5 0 1 1 0 7 3.5 3.5 0 0 1 0-7zM10 2v1.5M10 16.5V18M2 10h1.5M16.5 10H18M4.3 4.3l1.1 1.1M14.6 14.6l1.1 1.1M4.3 15.7l1.1-1.1M14.6 5.4l1.1-1.1';

function schalter() {
  // Die Links gelten relativ zu base (dem Ordner der Demo); der gewählte Fall bleibt.
  const sprache = (code, ziel, aktiv) => el('a', { href: ziel, hreflang: code, lang: code, 'aria-current': aktiv ? 'true' : null,
    onclick: e => { e.currentTarget.href = ziel + location.search; } }, code.toUpperCase());
  const knopf = el('button', { type: 'button', class: 'thema-knopf' });
  const zeige = () => { const d = dunkel(); knopf.replaceChildren(symbol(d ? SONNE : MOND)); knopf.setAttribute('aria-label', d ? T.zuHell : T.zuDunkel); knopf.title = knopf.getAttribute('aria-label'); };
  knopf.addEventListener('click', () => {
    html.dataset.thema = dunkel() ? 'hell' : 'dunkel';
    try { localStorage.setItem(THEMA, html.dataset.thema); } catch { /* gilt dann nur für diese Seite */ }
    zeige();
  });
  matchMedia('(prefers-color-scheme: dark)').addEventListener('change', zeige);
  zeige();
  return el('div', { class: 'schalter' },
    el('nav', { 'aria-label': T.sprache }, sprache('de', './', !EN), el('span', { class: 'trenner', 'aria-hidden': 'true' }, '/'), sprache('en', 'en/', EN)),
    knopf);
}

// ---------- Navigation ----------
function gehe(id, seite) {
  return e => { e.preventDefault(); history.pushState(null, '', location.pathname + (id ? `?fall=${id}` : seite ? `?seite=${seite}` : '')); zeichne(); window.scrollTo(0, 0); };
}
const NAV_SYMBOLE = {
  start: 'M3.5 9 10 3.5 16.5 9v7.5h-4v-5h-5v5h-4z', ergebnisse: 'M3.5 16.5h13M6 13.5V9M10 13.5V4.5M14 13.5V11',
  demo: 'M6 4v12l10-6z', entwickler: 'M7 6 3 10l4 4M13 6l4 4-4 4',
};

// Wie die beiden anderen Demos: Start, Ergebnisse, Demo (die acht Fälle) und Für Entwickler.
function zeichne() {
  const such = new URLSearchParams(location.search);
  const fall = daten.faelle.find(f => f.id === such.get('fall'));
  const bereich = fall ? 'demo' : ['ergebnisse', 'entwickler'].includes(such.get('seite')) ? such.get('seite') : 'start';
  const ansicht = { start: ueberblick, ergebnisse, entwickler, demo: () => fallansicht(fall) }[bereich]();
  $('ansicht').replaceChildren(...[ansicht].flat(3).filter(Boolean));
  const eintrag = (b, href, onclick, name) => el('a', { href, class: b === bereich ? 'active' : null, 'aria-current': b === bereich ? 'page' : null, onclick },
    el('span', { class: 'symbol' }, symbol(NAV_SYMBOLE[b])), name);
  $('navleiste').replaceChildren(
    eintrag('start', '?', gehe(null), T.ueberblick),
    eintrag('ergebnisse', '?seite=ergebnisse', gehe(null, 'ergebnisse'), T.navErgebnisse),
    eintrag('demo', `?fall=${daten.faelle[0].id}`, gehe(daten.faelle[0].id), T.navDemo),
    eintrag('entwickler', '?seite=entwickler', gehe(null, 'entwickler'), T.navEntwickler));
  document.title = fall ? `${FAELLE[fall.id][0]} · ${T.titel}` : bereich === 'start' ? T.titel : `${{ ergebnisse: T.navErgebnisse, entwickler: T.navEntwickler }[bereich]} · ${T.titel}`;
}

$('marke').textContent = T.marke;
$('zusatz').textContent = T.zusatz;
$('zusatz').after(schalter());
$('navleiste').setAttribute('aria-label', T.nav);
$('fuss').prepend(el('p', {}, T.fuss));
document.title = T.titel;
window.addEventListener('popstate', zeichne);
fetch('rundgang.json').then(r => r.ok ? r.json() : Promise.reject(r.status)).then(d => { daten = d; zeichne(); })
  .catch(() => $('ansicht').replaceChildren(el('p', { class: 'leer' }, T.fehler)));
