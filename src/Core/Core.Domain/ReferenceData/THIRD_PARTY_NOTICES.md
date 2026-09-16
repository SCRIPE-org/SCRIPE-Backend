# Third-party notices — vendored reference data

The catalogs in this folder are derived from third-party data. This file is the "associated
documentation" the Unicode licence permits the notice to appear in, and it is the record of what
each source is, where it came from, under what licence, and at which revision.

Regenerate everything with `node tools/reference-data/generate-reference-data.mjs` from the
repository root. The revisions below are pinned in `ReferenceDataProvenance.cs`, which the
integrity tests assert against — so a catalog cannot be refreshed without the revision moving with
it.

## Sources

| Catalog | Standard | Source | Licence | Revision |
|---|---|---|---|---|
| `Iso3166CountryData.cs` | ISO 3166-1 (alpha-2, alpha-3, numeric, names) | Unicode CLDR — `unicode-org/cldr-json`, files `cldr-core/supplemental/codeMappings.json`, `cldr-core/supplemental/territoryContainment.json`, `cldr-localenames-full/main/{en,ar}/territories.json` | Unicode-3.0 | CLDR 48, tag `48.2.1` |
| `Iso4217CurrencyData.cs` | ISO 4217 (code, numeric, display digits, names) | Unicode CLDR — `cldr-core/supplemental/currencyData.json`, `cldr-numbers-full/main/{en,ar}/currencies.json`, plus `common/supplemental/supplementalData.xml` from `unicode-org/cldr` for the numeric-code mapping cldr-json omits | Unicode-3.0 | CLDR 48, tags `48.2.1` and `release-48-1` |
| `Bcp47LanguageData.cs` | BCP 47 primary-language subtags | IANA Language Subtag Registry (the registry RFC 5646 defines), plus `cldr-localenames-full/main/ar/languages.json` for Arabic labels | public IANA registry; CLDR portion Unicode-3.0 | registry `File-Date: 2026-08-08`; CLDR 48, tag `48.2.1` |

## Sources considered and rejected

**ISO's own standards documents** (ISO 3166-1, ISO 4217 as published by ISO). Not redistributable.
Never fetched.

**SIX Group's ISO 4217 list** (`list-one.xml`). SIX is the ISO 4217 maintenance agency and this is
the single most authoritative source — and the only one carrying a complete, current alpha-to-numeric
mapping. It is *not* vendored: SIX states only that the lists are "available online and free of
charge", which is a statement about price, not a grant of permission to redistribute. Refusing it
costs four numeric codes (BYN, SLE, XCG, ZWG), which is recorded in `Iso4217CurrencyData.cs` and
pinned by a test.

**Debian `iso-codes`.** Carries clean ISO 3166-1 and ISO 4217 lists, including the numeric codes
CLDR lacks, but under LGPL-2.1+. A permissively-licensed source covering the same ground exists, so
the copyleft one was not needed.

## Unicode licence — verbatim

    UNICODE LICENSE V3

    COPYRIGHT AND PERMISSION NOTICE

    Copyright © 2004-2026 Unicode, Inc.

    NOTICE TO USER: Carefully read the following legal agreement. BY
    DOWNLOADING, INSTALLING, COPYING OR OTHERWISE USING DATA FILES, AND/OR
    SOFTWARE, YOU UNEQUIVOCALLY ACCEPT, AND AGREE TO BE BOUND BY, ALL OF THE
    TERMS AND CONDITIONS OF THIS AGREEMENT. IF YOU DO NOT AGREE, DO NOT
    DOWNLOAD, INSTALL, COPY, DISTRIBUTE OR USE THE DATA FILES OR SOFTWARE.

    Permission is hereby granted, free of charge, to any person obtaining a
    copy of data files and any associated documentation (the "Data Files") or
    software and any associated documentation (the "Software") to deal in the
    Data Files or Software without restriction, including without limitation
    the rights to use, copy, modify, merge, publish, distribute, and/or sell
    copies of the Data Files or Software, and to permit persons to whom the
    Data Files or Software are furnished to do so, provided that either (a)
    this copyright and permission notice appear with all copies of the Data
    Files or Software, or (b) this copyright and permission notice appear in
    associated Documentation.

    THE DATA FILES AND SOFTWARE ARE PROVIDED "AS IS", WITHOUT WARRANTY OF ANY
    KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF
    MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT OF
    THIRD PARTY RIGHTS.

    IN NO EVENT SHALL THE COPYRIGHT HOLDER OR HOLDERS INCLUDED IN THIS NOTICE
    BE LIABLE FOR ANY CLAIM, OR ANY SPECIAL INDIRECT OR CONSEQUENTIAL DAMAGES,
    OR ANY DAMAGES WHATSOEVER RESULTING FROM LOSS OF USE, DATA OR PROFITS,
    WHETHER IN AN ACTION OF CONTRACT, NEGLIGENCE OR OTHER TORTIOUS ACTION,
    ARISING OUT OF OR IN CONNECTION WITH THE USE OR PERFORMANCE OF THE DATA
    FILES OR SOFTWARE.

    Except as contained in this notice, the name of a copyright holder shall
    not be used in advertising or otherwise to promote the sale, use or other
    dealings in these Data Files or Software without prior written
    authorization of the copyright holder.

    SPDX-License-Identifier: Unicode-3.0

## IANA Language Subtag Registry

The registry is maintained by IANA under the procedures RFC 5646 defines. Its contents are
published for public use and carry no licence terms restricting reuse or redistribution; the file
itself asserts no copyright. It versions itself by a `File-Date` field rather than a release
number, which is why `ReferenceDataProvenance.IanaSubtagRegistryFileDate` is a date.
