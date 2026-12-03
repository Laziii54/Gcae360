#!/usr/bin/env node
/**
 * Builds data/dtc-map.json from the enriched DTC catalog.
 *
 * Usage (from the repo root):
 *   node Backend/CarScanner.Api/wwwroot/carview-next/tools/build-dtc-map.js
 *
 * Input : DtcCatalog/en/generic/*_enriched.yaml  (the English catalog; ka is a mirror)
 *         data/parts.json, data/component-map.json
 * Output: data/dtc-map.json  — { "P0171": { "p": ["maf_sensor:c", ...], "s": ["fuel","intake"] } }
 *         data/build-report.json — coverage + the components that fell back
 *
 * Every code must end up with at least one system; a code whose components are all
 * unknown still gets a system-level answer, never an empty page.
 */
const fs = require('fs');
const path = require('path');

const root = path.resolve(__dirname, '..');
const catalog = path.resolve(root, '../../../../DtcCatalog/en/generic');
const partsFile = path.join(root, 'data/parts.json');
const mapFile = path.join(root, 'data/component-map.json');
const outFile = path.join(root, 'data/dtc-map.json');
const reportFile = path.join(root, 'data/build-report.json');

const parts = JSON.parse(fs.readFileSync(partsFile, 'utf8'));
const map = JSON.parse(fs.readFileSync(mapFile, 'utf8'));

const partById = new Map(parts.parts.map((p) => [p.id, p]));
const exact = new Map(Object.entries(map.exact));
const patterns = map.patterns.map((r) => ({ re: new RegExp(r.re), parts: r.parts }));
const titles = (map.titles || []).map((r) => ({ re: new RegExp(r.re, 'i'), parts: r.parts }));
const systems = map.systems.map((r) => ({ re: new RegExp(r.re), system: r.system }));

const CONF = { c: 0, l: 1, p: 2 };
const unknownComponents = new Map();
const usedParts = new Map();
const systemHits = new Map();

function mapComponent(id) {
  if (exact.has(id)) return { parts: exact.get(id), how: 'exact' };
  for (const rule of patterns) if (rule.re.test(id)) return { parts: rule.parts, how: 'pattern' };
  return null;
}

function systemFor(id) {
  for (const rule of systems) if (rule.re.test(id)) return rule.system;
  return null;
}

/**
 * Last resort for a code whose catalog record lists no usable component.
 * The SAE/Powertrain family still identifies the system, which is honest:
 * the page shows the area, not a guessed part.
 */
function codeFallback(code) {
  const family = code[0];
  if (family === 'P') {
    if (/^P0[0-2]/.test(code)) return { system: 'fuel', parts: [['fuel_injectors', 'p']] };
    if (/^P03/.test(code)) return { system: 'ignition', parts: [['spark_plugs', 'p']] };
    if (/^P04/.test(code)) return { system: 'emissions', parts: [['catalytic_converter', 'p']] };
    if (/^P0A/.test(code)) return { system: 'hybrid', parts: [['hv_battery_pack', 'p']] };
    if (/^P2A/.test(code)) return { system: 'hybrid', parts: [['inverter', 'p']] };
    if (/^P2[0-4]/.test(code)) return { system: 'emissions', parts: [['dpf', 'p']] };
    if (/^P0[789]/.test(code)) return { system: 'transmission', parts: [['gearbox', 'p']] };
    if (/^P06/.test(code)) return { system: 'electrical', parts: [['ecm', 'p']] };
    return { system: 'engine', parts: [['engine_block', 'p']] };
  }
  // C codes are the whole chassis family (ABS, ESP, steering, suspension);
  // without components we show the system, not a guessed brake part.
  if (family === 'C') return { system: 'chassis', parts: [] };
  if (family === 'B') return { system: 'body', parts: [['bcm', 'p']] };
  return { system: 'electrical', parts: [['can_bus', 'p']] };
}

function parseCatalog() {
  const codes = new Map();
  const files = fs.readdirSync(catalog).filter((f) => f.endsWith('_enriched.yaml')).sort();
  for (const name of files) {
    const text = fs.readFileSync(path.join(catalog, name), 'utf8');
    // Each record starts with "- code: XXXXX".
    const re = /^- code: ([A-Z0-9]{5})[ \t]*$/gm;
    const starts = [];
    let m;
    while ((m = re.exec(text)) !== null) starts.push({ code: m[1], index: m.index });
    for (let i = 0; i < starts.length; i++) {
      const from = starts[i].index;
      const to = i + 1 < starts.length ? starts[i + 1].index : text.length;
      const block = text.slice(from, to);
      if (codes.has(starts[i].code)) continue;
      const comp = /^  affected_components:[ \t]*\r?\n((?:    - [^\n]*\r?\n?)+)/m.exec(block);
      const list = [];
      if (comp) {
        for (const line of comp[1].split('\n')) {
          const id = line.replace(/^\s*-\s*/, '').trim();
          if (id) list.push(id);
        }
      }
      const title = /^  title:[ \t]*\r?\n    en:[ \t]*(.+)$/m.exec(block);
      codes.set(starts[i].code, {
        components: list,
        title: title ? title[1].trim() : ''
      });
    }
  }
  return codes;
}

const codes = parseCatalog();

// A component can be listed twice (different spellings); keep the strongest confidence.
function addPart(bucket, id, conf) {
  if (!partById.has(id)) return; // a typo in the map must never break the page
  const previous = bucket.get(id);
  if (previous === undefined || CONF[conf] < CONF[previous]) bucket.set(id, conf);
}

const out = {};
let withParts = 0;
let withSystemOnly = 0;
let empty = 0;

for (const [code, record] of codes) {
  const { components, title } = record;
  const bucket = new Map();
  const systemsFound = new Set();

  // The catalog's component list is often only wiring/module ids. The English
  // title names the actual subsystem ("Motor Electronics Coolant Temperature"),
  // so it refines the location without inventing anything.
  for (const rule of titles) {
    if (rule.re.test(title)) for (const [partId, conf] of rule.parts) addPart(bucket, partId, conf);
  }
  for (const rule of systems) if (rule.re.test(title)) systemsFound.add(rule.system);

  for (const id of components) {
    const hit = mapComponent(id);
    if (hit) {
      for (const [partId, conf] of hit.parts) addPart(bucket, partId, conf);
    } else {
      if (!unknownComponents.has(id)) unknownComponents.set(id, 0);
      unknownComponents.set(id, unknownComponents.get(id) + 1);
    }
    const system = systemFor(id);
    if (system) systemsFound.add(system);
  }

  // No usable component: fall back to the system inferred from the ids we do have.
  if (bucket.size === 0 && systemsFound.size === 0 && components.length > 0) {
    for (const id of components) {
      const system = systemFor(id);
      if (system) systemsFound.add(system);
    }
  }

  // Nothing usable? The SAE code families still tell us the system, so every
  // code gets at least a system-level answer (never an empty page).
  if (bucket.size === 0 && systemsFound.size === 0) {
    const fallback = codeFallback(code);
    for (const [partId, conf] of fallback.parts) addPart(bucket, partId, conf);
    systemsFound.add(fallback.system);
  }

  // The part's own system is part of the answer too (a harness is electrical).
  for (const [partId] of bucket) {
    const system = partById.get(partId)?.system;
    if (system) systemsFound.add(system);
  }

  const partsList = [...bucket.entries()].map(([id, conf]) => `${id}:${conf}`);
  for (const [id] of bucket) usedParts.set(id, (usedParts.get(id) || 0) + 1);
  for (const s of systemsFound) systemHits.set(s, (systemHits.get(s) || 0) + 1);

  if (partsList.length > 0) withParts++;
  else if (systemsFound.size > 0) withSystemOnly++;
  else empty++;

  out[code] = { p: partsList, s: [...systemsFound] };
}

fs.writeFileSync(outFile, JSON.stringify(out), 'utf8');

const unknownTop = [...unknownComponents.entries()].sort((a, b) => b[1] - a[1]).slice(0, 25);
const unusedParts = parts.parts.map((p) => p.id).filter((id) => !usedParts.has(id));
const report = {
  generatedAt: new Date().toISOString(),
  codes: codes.size,
  withParts,
  withSystemOnly,
  empty,
  partsUsed: usedParts.size,
  partsDeclared: parts.parts.length,
  unusedParts,
  unknownComponents: unknownTop.map(([id, n]) => ({ id, n })),
  systems: Object.fromEntries([...systemHits.entries()].sort((a, b) => b[1] - a[1]))
};
fs.writeFileSync(reportFile, JSON.stringify(report, null, 2), 'utf8');

console.log(`codes=${codes.size} withParts=${withParts} systemOnly=${withSystemOnly} empty=${empty}`);
console.log(`parts used ${usedParts.size}/${parts.parts.length}; unused: ${unusedParts.length}`);
console.log(`systems: ${JSON.stringify(report.systems)}`);
console.log('unknown components (top 10):', unknownTop.slice(0, 10).map(([id, n]) => `${id}:${n}`).join(', '));
