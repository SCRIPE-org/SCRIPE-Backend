// Regenerates the vendored reference-data catalogs under
// src/Core/Core.Domain/ReferenceData/ from their upstream sources.
//
// Run from the repository root:   node tools/reference-data/generate-reference-data.mjs
//
// WHY A SCRIPT AND NOT A HAND-EDITED FILE
// ---------------------------------------
// The three catalogs are 586 rows of externally-owned data. Hand-editing them on the next
// revision would mean re-deriving the membership rules from prose, and the membership rules are
// the part that is easy to get wrong -- see the ISO 3166-1 derivation below, which lands on
// exactly 249 rows only because three independent filters are applied in the right order. This
// script encodes those rules so the next revision is a re-run, not a re-derivation.
//
// The upstream files are NOT vendored: they are 1.4 MB of JSON and XML that nothing in the build
// reads, and pinning them by release tag here makes the fetch reproducible without them.
//
// SOURCES, LICENCES AND REVISIONS
// Recorded in full in src/Core/Core.Domain/ReferenceData/THIRD_PARTY_NOTICES.md and pinned in
// ReferenceDataProvenance.cs, which the integrity tests assert against.
//
//   ISO 3166-1 and ISO 4217   Unicode CLDR, release 48 (cldr-json tag 48.2.1, cldr tag
//                             release-48-1). Licence: Unicode-3.0 -- permits redistribution
//                             provided the notice ships with the data or in associated
//                             documentation, which THIRD_PARTY_NOTICES.md does.
//
//   BCP 47                    IANA Language Subtag Registry, the registry RFC 5646 defines.
//                             Public IANA registry; the file carries no licence restricting
//                             reuse. Revision is its own File-Date field.
//
// Deliberately NOT used: the ISO 4217 list published by SIX Group (the ISO 4217 maintenance
// agency). It is the most authoritative source and it is the only one carrying a complete
// current numeric-code mapping, but SIX states only that the lists are "available online and
// free of charge" -- there is no redistribution grant. Free-of-charge is not a licence, so it is
// not vendored. The cost of that decision is recorded in Iso4217CurrencyData.cs: four currently
// active currencies have no numeric code because CLDR 48's mapping has not caught up with them.

import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { fileURLToPath } from "node:url";

const CLDR_JSON_TAG = "48.2.1";
const CLDR_TAG = "release-48-1";
const CLDR_RELEASE = "48";

const CLDR_JSON_BASE = `https://raw.githubusercontent.com/unicode-org/cldr-json/${CLDR_JSON_TAG}/cldr-json`;
const CLDR_BASE = `https://raw.githubusercontent.com/unicode-org/cldr/${CLDR_TAG}`;
const IANA_REGISTRY =
  "https://www.iana.org/assignments/language-subtag-registry/language-subtag-registry";

const here = path.dirname(fileURLToPath(import.meta.url));
const repoRoot = path.resolve(here, "..", "..");
const outDir = path.join(repoRoot, "src", "Core", "Core.Domain", "ReferenceData");
// Outside the repository on purpose: the cache is a fetch optimisation, not an artifact, and a
// cache directory inside tools/ would show up as untracked noise on every run.
const cacheDir = path.join(os.tmpdir(), `scripe-reference-data-${CLDR_JSON_TAG}`);

// ── fetch with an on-disk cache, so a re-run while iterating does not hammer the sources ──────
async function get(url, name) {
  fs.mkdirSync(cacheDir, { recursive: true });
  const cached = path.join(cacheDir, name);
  if (fs.existsSync(cached)) return fs.readFileSync(cached, "utf8");

  const res = await fetch(url);
  if (!res.ok) throw new Error(`${url} -> HTTP ${res.status}`);
  const body = await res.text();
  fs.writeFileSync(cached, body);
  return body;
}

const getJson = async (url, name) => JSON.parse(await get(url, name));

// ── ISO 3166-1 ────────────────────────────────────────────────────────────────────────────────
//
// CLDR does not publish "the ISO 3166-1 list" as such. It publishes an M49 containment tree, a
// code mapping, and localized names, and the officially-assigned list has to be derived. Three
// filters, and all three are load-bearing:
//
//   1. Leaves of the M49 containment tree rooted at "001" (world). Interior nodes are continents
//      and sub-regions, which are M49 groupings and not ISO 3166-1 countries.
//   2. Has a numeric code in codeMappings. This is what removes the seven exceptionally-reserved
//      alpha-2 codes CLDR carries as containment leaves -- AC, CP, CQ, DG, EA, IC, TA -- none of
//      which ISO 3166-1 assigns a numeric code to.
//   3. Not in an ISO 3166-1 user-assigned alpha-2 range (AA, QM-QZ, XA-XZ, ZZ). Today this
//      removes exactly one row: XK, CLDR's user-assigned code for Kosovo, which has no ISO
//      3166-1 assignment at all.
//
// Together these produce 249 rows, which is the ISO 3166-1 officially-assigned count.
async function buildCountries() {
  const codeMappings = (
    await getJson(`${CLDR_JSON_BASE}/cldr-core/supplemental/codeMappings.json`, "codeMappings.json")
  ).supplemental.codeMappings;

  const containment = (
    await getJson(
      `${CLDR_JSON_BASE}/cldr-core/supplemental/territoryContainment.json`,
      "territoryContainment.json",
    )
  ).supplemental.territoryContainment;

  const namesEn = (
    await getJson(
      `${CLDR_JSON_BASE}/cldr-localenames-full/main/en/territories.json`,
      "territories-en.json",
    )
  ).main.en.localeDisplayNames.territories;

  const namesAr = (
    await getJson(
      `${CLDR_JSON_BASE}/cldr-localenames-full/main/ar/territories.json`,
      "territories-ar.json",
    )
  ).main.ar.localeDisplayNames.territories;

  const leaves = new Set();
  const walk = (code) => {
    const node = containment[code];
    if (!node) {
      leaves.add(code);
      return;
    }
    for (const child of node._contains) walk(child);
  };
  walk("001");

  const userAssigned = (c) =>
    c === "AA" || c === "ZZ" || c[0] === "X" || (c[0] === "Q" && c[1] >= "M" && c[1] <= "Z");

  const rows = [...leaves]
    .filter((c) => codeMappings[c]?._numeric && codeMappings[c]?._alpha3)
    .filter((c) => !userAssigned(c))
    .map((alpha2) => ({
      alpha2,
      alpha3: codeMappings[alpha2]._alpha3,
      numeric: codeMappings[alpha2]._numeric.padStart(3, "0"),
      // The base key only. CLDR also carries "GB-alt-short": "UK" and similar variants; the
      // canonical name is the one an ISO 3166-1 list is expected to show.
      nameEn: namesEn[alpha2],
      nameAr: namesAr[alpha2] ?? null,
    }))
    .sort((a, b) => a.alpha2.localeCompare(b.alpha2, "en"));

  const missing = rows.filter((r) => !r.nameEn);
  if (missing.length) throw new Error(`no English name for ${missing.map((r) => r.alpha2)}`);
  if (rows.length !== 249) throw new Error(`expected 249 ISO 3166-1 rows, derived ${rows.length}`);

  return rows;
}

// ── ISO 4217 ──────────────────────────────────────────────────────────────────────────────────
//
// Membership comes from CLDR's currencyData region usage: a code counts as current when at least
// one region still uses it (no "_to" end date) as legal tender ("_tender" is not "false"). The
// tender filter is what removes the fund codes -- BOV, CHE, CHW, CLF, COU, MXV, USN, UYI, UYW --
// and, because they appear in no region at all, the precious metals (XAU, XAG, XPD, XPT), the
// supranationals (XDR, XUA, XSU, XBA-XBD) and the two placeholders (XTS, XXX).
//
// Decimal digits come from currencyData.fractions, defaulting to the DEFAULT entry's 2. Digits,
// not cashDigits: cashDigits is a rounding rule for physical notes and coins only.
//
// THESE ARE NOT ISO 4217 MINOR UNITS, and the emitted field is named displayDigits to stop anyone
// treating them as such. CLDR publishes the digits a currency is normally FORMATTED with, which
// deliberately departs from ISO 4217 wherever the minor unit has fallen out of practical use:
// CLDR says 0 for AFN, ALL, COP, HUF, IDR, IRR, KPW, LAK, LBP, MGA, MMK, PKR, SOS, SYP and YER
// where ISO 4217 assigns 2, and -- the sharp one -- 0 for IQD where ISO 4217 assigns 3. Using
// these for money rounding would silently truncate Iraqi fils. ISO 4217's own minor-unit column
// is not vendorable from any source with a redistribution licence, so it is not vendored, and
// nothing in the pricing path should read this field.
//
// Numeric codes come from the <codeMappings><currencyCodes> block in CLDR's own
// supplementalData.xml, which cldr-json does not carry. That mapping is STALE in CLDR 48 -- see
// the emitted file's header for the four codes it lacks.
async function buildCurrencies() {
  const currencyData = (
    await getJson(`${CLDR_JSON_BASE}/cldr-core/supplemental/currencyData.json`, "currencyData.json")
  ).supplemental.currencyData;

  const namesEn = (
    await getJson(
      `${CLDR_JSON_BASE}/cldr-numbers-full/main/en/currencies.json`,
      "currencies-en.json",
    )
  ).main.en.numbers.currencies;

  const namesAr = (
    await getJson(
      `${CLDR_JSON_BASE}/cldr-numbers-full/main/ar/currencies.json`,
      "currencies-ar.json",
    )
  ).main.ar.numbers.currencies;

  const supplementalXml = await get(
    `${CLDR_BASE}/common/supplemental/supplementalData.xml`,
    "supplementalData.xml",
  );

  const numeric = {};
  for (const m of supplementalXml.matchAll(
    /<currencyCodes\s+type="([A-Z]{3})"\s+numeric="(\d+)"\s*\/>/g,
  )) {
    numeric[m[1]] = m[2].padStart(3, "0");
  }

  const active = new Set();
  for (const usages of Object.values(currencyData.region)) {
    for (const usage of usages) {
      for (const [code, meta] of Object.entries(usage)) {
        if (meta._to) continue;
        if (meta._tender === "false") continue;
        active.add(code);
      }
    }
  }

  const defaultDigits = Number(currencyData.fractions.DEFAULT._digits);

  const rows = [...active]
    .map((code) => ({
      code,
      numeric: numeric[code] ?? null,
      displayDigits: currencyData.fractions[code]
        ? Number(currencyData.fractions[code]._digits)
        : defaultDigits,
      nameEn: namesEn[code]?.displayName ?? code,
      nameAr: namesAr[code]?.displayName ?? null,
    }))
    .sort((a, b) => a.code.localeCompare(b.code, "en"));

  return rows;
}

// ── BCP 47 ────────────────────────────────────────────────────────────────────────────────────
//
// BCP 47 is a grammar, not a list: "en", "en-GB" and "en-Latn-GB-u-ca-gregory" are all valid
// tags, so there is nothing to enumerate exhaustively. What a locale select actually needs is the
// primary-language subtag layer, and specifically the two-letter (ISO 639-1) subtags -- the ~184
// languages every language picker in the world offers. Three-letter subtags are the other 8,000
// ISO 639-3 entries, which no select can usefully render.
//
// Deprecated subtags are dropped: the registry marks six two-letter subtags deprecated (bh, in,
// iw, ji, jw, mo) and each names its replacement, so offering them would let a tenant store a tag
// the standard has already retired.
//
// English names are the registry's own first Description -- the registry gives several for some
// subtags ("Spanish", "Castilian") and the first is the conventional one. Arabic names come from
// CLDR, keyed by the same subtag, so both label columns are populated from a real source rather
// than transliterated here.
async function buildLanguages() {
  const registry = (await get(IANA_REGISTRY, "language-subtag-registry.txt")).replace(
    /\r\n/g,
    "\n",
  );

  const [header, ...records] = registry.split("\n%%\n");
  const fileDate = header.match(/^File-Date:\s*(\S+)/m)[1];

  const parse = (record) => {
    const fields = {};
    let key = null;
    for (const line of record.split("\n")) {
      if (/^\s/.test(line) && key) {
        // Registry field values fold onto continuation lines that begin with whitespace.
        fields[key][fields[key].length - 1] += ` ${line.trim()}`;
        continue;
      }
      const m = line.match(/^([A-Za-z-]+):\s*(.*)$/);
      if (!m) continue;
      key = m[1];
      (fields[key] ??= []).push(m[2]);
    }
    return fields;
  };

  const namesAr = (
    await getJson(
      `${CLDR_JSON_BASE}/cldr-localenames-full/main/ar/languages.json`,
      "languages-ar.json",
    )
  ).main.ar.localeDisplayNames.languages;

  const rows = records
    .map(parse)
    .filter((r) => r.Type?.[0] === "language")
    .filter((r) => /^[a-z]{2}$/.test(r.Subtag?.[0] ?? ""))
    .filter((r) => !r.Deprecated)
    .map((r) => ({
      subtag: r.Subtag[0],
      nameEn: r.Description[0],
      nameAr: namesAr[r.Subtag[0]] ?? null,
      // "macrolanguage" and "collection" are real BCP 47 scopes and stay in the list; a caller
      // that wants only individual languages can filter on this. "special" and "private-use"
      // scopes never appear on a two-letter subtag.
      scope: r.Scope?.[0] ?? null,
    }))
    .sort((a, b) => a.subtag.localeCompare(b.subtag, "en"));

  return { rows, fileDate };
}

// ── emit ──────────────────────────────────────────────────────────────────────────────────────
const cs = (s) => (s === null || s === undefined ? "null" : `"${s.replace(/(["\\])/g, "\\$1")}"`);

const banner = (summary) => `// <auto-generated>
// GENERATED FILE -- do not edit by hand.
// Regenerate with:  node tools/reference-data/generate-reference-data.mjs
${summary
  .split("\n")
  .map((l) => `// ${l}`.trimEnd())
  .join("\n")}
// </auto-generated>
`;

async function main() {
  fs.mkdirSync(outDir, { recursive: true });

  const countries = await buildCountries();
  const currencies = await buildCurrencies();
  const { rows: languages, fileDate } = await buildLanguages();

  const missingNumeric = currencies.filter((c) => !c.numeric).map((c) => c.code);

  fs.writeFileSync(
    path.join(outDir, "Iso3166CountryData.cs"),
    `${banner(
      `Source:   Unicode CLDR ${CLDR_RELEASE} (cldr-json ${CLDR_JSON_TAG})
Licence:  Unicode-3.0 -- see THIRD_PARTY_NOTICES.md in this folder
Rows:     ${countries.length} ISO 3166-1 officially-assigned codes
Rule:     M49 containment leaves under "001", intersected with codeMappings entries carrying
          both a numeric and an alpha-3 code, minus the ISO 3166-1 user-assigned alpha-2
          ranges. The numeric-code filter is what excludes the exceptionally-reserved codes
          (AC, CP, CQ, DG, EA, IC, TA); the user-assigned filter excludes XK, CLDR's code for
          Kosovo, which ISO 3166-1 does not assign.`,
    )}
namespace Core.Domain.ReferenceData;

public static partial class Iso3166
{
    private static readonly Iso3166Country[] Rows =
    [
${countries
  .map(
    (c) =>
      `        new(${cs(c.alpha2)}, ${cs(c.alpha3)}, ${cs(c.numeric)}, ${cs(c.nameEn)}, ${cs(c.nameAr)}),`,
  )
  .join("\n")}
    ];
}
`,
  );

  fs.writeFileSync(
    path.join(outDir, "Iso4217CurrencyData.cs"),
    `${banner(
      `Source:   Unicode CLDR ${CLDR_RELEASE} (cldr-json ${CLDR_JSON_TAG}, cldr ${CLDR_TAG})
Licence:  Unicode-3.0 -- see THIRD_PARTY_NOTICES.md in this folder
Rows:     ${currencies.length} currencies in current use as legal tender
Rule:     codes used by at least one region with no end date and not marked non-tender. Fund
          codes, precious metals, supranationals and the XTS/XXX placeholders are all excluded
          by that rule.

DisplayDigits are CLDR FORMATTING digits, NOT ISO 4217 minor units. CLDR departs from ISO
wherever the minor unit has fallen out of use -- 0 for AFN, ALL, COP, HUF, IDR, IRR, KPW, LAK,
LBP, MGA, MMK, PKR, SOS, SYP, YER where ISO assigns 2, and 0 for IQD where ISO assigns 3.
Money rounding must not read this field; ISO 4217's minor-unit column has no redistributable
source and is deliberately not vendored.

KNOWN GAP: ${missingNumeric.length} of these carry no ISO 4217 numeric code -- ${missingNumeric.join(", ")} -- because
CLDR ${CLDR_RELEASE}'s <currencyCodes> mapping still lists their predecessors (BYR, SLL) or has not added
them at all. The complete mapping exists only in the SIX Group list, which publishes no
redistribution licence, so it is not vendored. Numeric is nullable for exactly this reason.`,
    )}
namespace Core.Domain.ReferenceData;

public static partial class Iso4217
{
    private static readonly Iso4217Currency[] Rows =
    [
${currencies
  .map(
    (c) =>
      `        new(${cs(c.code)}, ${cs(c.numeric)}, ${c.displayDigits}, ${cs(c.nameEn)}, ${cs(c.nameAr)}),`,
  )
  .join("\n")}
    ];
}
`,
  );

  fs.writeFileSync(
    path.join(outDir, "Bcp47LanguageData.cs"),
    `${banner(
      `Source:   IANA Language Subtag Registry (the registry defined by RFC 5646)
Licence:  public IANA registry -- no licence restricting reuse; see THIRD_PARTY_NOTICES.md
Revision: File-Date ${fileDate}
Arabic:   Unicode CLDR ${CLDR_RELEASE} (cldr-json ${CLDR_JSON_TAG}), Unicode-3.0
Rows:     ${languages.length} non-deprecated two-letter primary-language subtags
Rule:     BCP 47 is a grammar and cannot be enumerated. What is enumerated here is the
          primary-language subtag layer restricted to the two-letter (ISO 639-1) forms, which
          is what a locale select can actually render; the ~8,000 three-letter ISO 639-3
          subtags are deliberately excluded.`,
    )}
namespace Core.Domain.ReferenceData;

public static partial class Bcp47
{
    private static readonly Bcp47Language[] Rows =
    [
${languages
  .map((l) => `        new(${cs(l.subtag)}, ${cs(l.nameEn)}, ${cs(l.nameAr)}, ${cs(l.scope)}),`)
  .join("\n")}
    ];
}
`,
  );

  console.log(
    `countries=${countries.length} currencies=${currencies.length} (numeric gaps: ${
      missingNumeric.join(",") || "none"
    }) languages=${languages.length} ianaFileDate=${fileDate}`,
  );
}

await main();
