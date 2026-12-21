// Rundgang durch aufgezeichnete Vorgänge (rundgang.json, erzeugt von Eingangsrechnungen.Demo). Kein Server, kein Modell:
// Alles, was die Seite zeigt, hat der Kern so gespeichert. Einzige Ausnahme ist der Fall "faelschung", ein Versuch.
'use strict';

const EN = document.documentElement.lang === 'en';
const SPRACHE = EN ? 'en-GB' : 'de-DE';

const TEXTE = {
  de: {
    titel: 'Eingangsrechnungen · Rundgang', marke: 'Eingangsrechnungen', zusatz: 'Aufgezeichnete Fälle, ohne Server',
    nav: 'Fälle', ueberblick: 'Überblick',
    h1: 'Eingangsrechnungen lesen, prüfen und buchen. Lokal, ohne Cloud.',
    einleitung: 'Ein lokales Sprachmodell liest PDF, Scan und E-Rechnung aus. Prüfregeln und ein Bildabgleich gegen das Original entscheiden, ob die Rechnung gleich ins ERP gebucht wird oder ein Mensch sie prüft. Diese Seite zeigt acht echte Vorgänge, so wie das System sie gespeichert hat. Es läuft dafür kein Modell und kein Server.',
    starten: 'Rundgang starten',
    stufen: [
      ['Eingang', 'PDF, Scan oder E-Rechnung'],
      ['Auslesen', 'E-Rechnung aus dem XML, sonst lokales Modell'],
      ['Prüfen', 'Summen, Pflichtangaben, Lieferant, Bestellung, Dubletten'],
      ['Bildabgleich', 'Zweites Modell schreibt ab, jeder wichtige Wert muss darin stehen'],
      ['Buchen oder Prüffall', 'Nur Unklares landet bei einem Menschen'],
    ],
    gemessen: n => `Gemessen an ${n} synthetischen Testrechnungen`,
    kOhneMensch: 'Ohne Mensch gebucht', kOhneMenschText: (d, n, f) => `${d} von ${n}. Digital ${f.digital}, Scan leicht ${f.scan_leicht}, Scan stark ${f.scan_stark}.`,
    kFalsch: 'Falsche Felder beim Buchen', kFalschText: 'Ziel: höchstens 1 %, so viel wie beim Abtippen. Kein kritisches Feld wie IBAN, Betrag oder Rechnungsnummer war falsch.',
    kFaelschung: 'Verfälschungen erkannt', kFaelschungText: f => `Versuch an allen gebuchten Rechnungen: Rechnungsnummer oder -datum verfälscht. ${f} Fehlalarme.`,
    kKosten: 'Prüfkosten je Rechnung', kKostenText: (vorher, min) => `Vorher etwa ${vorher} für das Abtippen (Studien). Gemessen: ${min} je Prüffall.`,
    quelle: (b, d) => `Messlauf „${b}“ vom ${d}: qwen3.6:27b und deepseek-ocr lokal auf einer Grafikkarte mit 24 GB.`,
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
  },
  en: {
    titel: 'Incoming invoices · Walkthrough', marke: 'Incoming invoices', zusatz: 'Recorded cases, no server',
    nav: 'Cases', ueberblick: 'Overview',
    h1: 'Read, check and book incoming invoices. Locally, without a cloud.',
    einleitung: 'A local language model reads PDFs, scans and e-invoices. Check rules and an image comparison against the original decide whether the invoice is booked into the ERP straight away or a person checks it. This page shows eight real cases exactly as the system stored them. No model and no server run for it. The invoices and the system are German, so field values and the original messages stay in German.',
    starten: 'Start the walkthrough',
    stufen: [
      ['Receipt', 'PDF, scan or e-invoice'],
      ['Reading', 'E-invoices from the XML, everything else by a local model'],
      ['Checking', 'Totals, mandatory details, supplier, order, duplicates'],
      ['Image check', 'A second model transcribes, every key value must be in it'],
      ['Book or review', 'Only unclear invoices reach a person'],
    ],
    gemessen: n => `Measured on ${n} synthetic test invoices`,
    kOhneMensch: 'Booked without a person', kOhneMenschText: (d, n, f) => `${d} of ${n}. Digital ${f.digital}, light scans ${f.scan_leicht}, heavy scans ${f.scan_stark}.`,
    kFalsch: 'Wrong fields when booked', kFalschText: 'Target: at most 1 %, as much as manual typing. No critical field such as IBAN, amount or invoice number was wrong.',
    kFaelschung: 'Falsifications caught', kFaelschungText: f => `Test on all booked invoices: invoice number or date falsified. ${f} false alarms.`,
    kKosten: 'Review cost per invoice', kKostenText: (vorher, min) => `Before: about ${vorher} for typing it in (studies). Measured: ${min} per review case.`,
    quelle: (b, d) => `Test run “${b}” of ${d}: qwen3.6:27b and deepseek-ocr running locally on one 24 GB graphics card.`,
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
    mahnung: ['Mahnung: nicht gebucht', () => 'Eine Zahlungserinnerung zu einer früheren Rechnung. Das Modell hat sie in diesem Lauf als Rechnung gelesen, ein Lesefehler. Gebucht wurde sie trotzdem nicht: Leistungsdatum und Bestellnummer fehlen, zwei Prüfregeln schlagen an. Im ersten Messlauf, mit einem älteren Prompt, hatte das Modell die Mahnung als Mahnung erkannt.'],
  },
  en: {
    'e-rechnung': ['E-invoice: read without a model', (f, k) => `An XRechnung from the public KoSIT test suite. The core reads it straight from the XML, in ${sekunden(f.ereignisse[1].daten.laufzeit_s)} and without a language model. The check rules still run: the test invoice is from 2016, its supplier is not in the master data, and its VAT ID is a placeholder. So it becomes a review case.`],
    gebucht: ['No errors: booked without a person', () => 'A digital PDF invoice. The model reads the fields, no check rule fires, and a second model finds every key value in the image of the invoice too. The system books it into the test ERP on its own.'],
    scan: ['Poor scan: booked anyway', (f, k) => `A scan with heavy noise. Text recognition gets enough out of it for all rules and the image check to pass. With heavily noisy scans that works for only ${prozent(k.nachForm.scan_stark.automatisierungsquote)} of the invoices; the rest go to a person.`],
    summe: ['Wrong total: review case', () => 'Net plus tax does not add up to the gross amount printed on the invoice. The error really is in the document; the test data generator put it there on purpose. The totals rule stops the invoice before it is booked.'],
    lieferant: ['Unknown supplier: review case', () => 'The supplier is not in the ERP master data. It may be a new supplier, or an attempt at fraud. A person has to check it before the invoice is booked.'],
    dublette: ['Duplicate: the same invoice twice', () => 'The same invoice came in a second time, as a blurry photo. The ERP already knows the supplier and invoice number, so it became a review case. A person approved it anyway. When booking, the ERP refused the second booking, the case came back and was rejected. Recorded with an earlier version that still read images with the small model qwen3.5:4b.'],
    faelschung: ['Wrong invoice number: the image check catches it', (f, k, d) => `What if the model misreads the invoice number? No check rule notices, only the image check. For this experiment the number from case 2 is falsified (${f.versuch.richtig} → ${f.versuch.verfaelscht}), and the core's image check runs again over the stored transcript of the checking model. The wrong number is not in the image, so the invoice would become a review case. Across all booked invoices this experiment caught ${d.versuch28.erkannt} of ${d.versuch28.verfaelscht} falsifications.`],
    mahnung: ['Payment reminder: not booked', () => 'A payment reminder for an earlier invoice. In this run the model read it as an invoice, a reading error. It was still not booked: the service date and the order number are missing, so two check rules fire. In the first test run, with an older prompt, the model had recognised the reminder as a reminder.'],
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

function ueberblick() {
  const k = daten.kennzahlen, n = daten.nachher, v = daten.versuch28;
  const form = Object.fromEntries(Object.entries(k.nachForm).map(([f, x]) => [f, prozent(x.automatisierungsquote, 0)]));
  return [
    el('section', { class: 'start-kopf rundgang-kopf' },
      el('div', { class: 'start-text' },
        el('h1', {}, T.h1),
        el('p', { class: 'einleitung' }, T.einleitung),
        el('div', { class: 'knopfreihe' }, el('a', { class: 'knopf primaer', href: `?fall=${daten.faelle[0].id}`, onclick: gehe(daten.faelle[0].id) }, T.starten)))),
    el('section', { class: 'flaeche ablauf' },
      el('ol', { class: 'prozessleiste' }, T.stufen.map(([name, t]) => el('li', {}, el('span', { class: 'stufe-name' }, name), el('span', { class: 'stufe-text' }, t))))),
    el('section', { class: 'messung' },
      el('div', { class: 'abschnittskopf' }, el('h2', {}, T.gemessen(k.dokumente))),
      el('div', { class: 'kacheln' },
        kachel(T.kOhneMensch, prozent(k.automatisierungsquote), T.kOhneMenschText(k.verteilung.dunkelverarbeitung, k.dokumente, form)),
        kachel(T.kFalsch, prozent(k.fehlerquote.felder), T.kFalschText),
        kachel(T.kFaelschung, `${v.erkannt} / ${v.verfaelscht}`, T.kFaelschungText(v.fehlalarme)),
        kachel(T.kKosten, euro(n.personalkosten.wert), T.kKostenText(euro(daten.vorher.personalkosten), `${zahl(n.pruefminuten.wert * 60, 0)} s`))),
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

function tabelle(titel, zeilen, spalten) {
  if (!zeilen?.length) return null;
  return [el('h2', {}, titel), el('div', { class: 'tabellenansicht' }, el('table', { class: 'feldtabelle' },
    el('thead', {}, el('tr', {}, spalten.map(([, de, en]) => el('th', { scope: 'col' }, EN ? en : de)))),
    el('tbody', {}, zeilen.map(z => el('tr', {}, spalten.map(([feld]) => el('td', {}, text(z[feld]))))))))];
}

// ---------- Navigation ----------
function gehe(id) {
  return e => { e.preventDefault(); history.pushState(null, '', location.pathname + (id ? `?fall=${id}` : '')); zeichne(); window.scrollTo(0, 0); };
}

function zeichne() {
  const id = new URLSearchParams(location.search).get('fall');
  const fall = daten.faelle.find(f => f.id === id);
  $('ansicht').replaceChildren(...[fall ? fallansicht(fall) : ueberblick()].flat(3).filter(Boolean));
  $('navleiste').replaceChildren(
    el('a', { href: '?', class: fall ? null : 'active', 'aria-current': fall ? null : 'page', onclick: gehe(null) }, T.ueberblick),
    ...daten.faelle.map((f, i) => el('a', { href: `?fall=${f.id}`, class: f === fall ? 'active' : null, 'aria-current': f === fall ? 'page' : null, onclick: gehe(f.id) },
      el('span', { class: 'nummer' }, String(i + 1)), FAELLE[f.id][0].split(':')[0])));
  document.title = fall ? `${FAELLE[fall.id][0]} · ${T.titel}` : T.titel;
}

$('marke').textContent = T.marke;
$('zusatz').textContent = T.zusatz;
$('navleiste').setAttribute('aria-label', T.nav);
$('fuss').prepend(el('p', {}, T.fuss));
document.title = T.titel;
window.addEventListener('popstate', zeichne);
fetch('rundgang.json').then(r => r.ok ? r.json() : Promise.reject(r.status)).then(d => { daten = d; zeichne(); })
  .catch(() => $('ansicht').replaceChildren(el('p', { class: 'leer' }, T.fehler)));
