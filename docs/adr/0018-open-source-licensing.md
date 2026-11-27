# ADR-0018: Apache-2.0 and data licensing

Status: Accepted · 2026-11-26

## Context
A commercial closed model was considered. Key findings: open dictionaries are free but carry conditions; VESUM (dict_uk) is CC BY-NC-SA 4.0 (non-commercial); OpenCorpora and OpenSubtitles-derived frequency lists are CC BY-SA; Hunspell uk_UA is GPL/LGPL/MPL tri-licensed; Lebedev ru is BSD-like with unusual wording; SCOWL is MIT-like; Leipzig Corpora prohibit commercial use without consent.

## Decision
- Code: **Apache-2.0**. No licensing/activation module.
- Language packs are separate artifacts under the licenses their sources require (CC BY-SA 4.0 / MPL 1.1), with full attribution in About and in each manifest.
- No NC/ND sources in shipped packs (enforced by CI). VESUM only with explicit permission from its authors compatible with free redistribution.
- Open items: legal check of the Lebedev license wording; VESUM permission request.

## Consequences
- Open source supports user trust for an app that observes all keystrokes.
- Third parties may reuse packs under their licenses.
- Not legal advice; re-check before each release that adds a source.
