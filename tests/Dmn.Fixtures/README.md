# Original DMN 1.6 fixtures

All `.dmn` files in this directory were authored for this repository and are covered by its
MIT license. `fixtures.json` is the index of purposes and expected XML/schema outcomes. None
was copied from an OMG or third-party example.

The corpus covers literal expressions, all decision-table hit policies and orientations,
collect aggregators, every standard DRD element and connection kind, multiple diagrams,
DMNDI styles/labels and precise geometry, imports, namespaces, comments, vendor content,
missing IDs/DI, and unsupported 1.6 expressions. Several documents intentionally describe
incomplete drafts, unresolved external imports, invalid semantics, invalid XSD, an unsupported
older namespace, malformed XML, or a prohibited DTD. A zero-byte file is deliberately distinct
from the valid empty definitions document.

Run the dependency-free PowerShell checker from the repository root:

```powershell
pwsh -NoProfile -File tests\Dmn.Fixtures\Validate-Fixtures.ps1
pwsh -NoProfile -File tests\Dmn.Fixtures\Validate-Fixtures.ps1 -RequireSchema
pwsh -NoProfile -File tests\Dmn.Fixtures\Validate-Fixtures.ps1 -SchemaDirectory C:\path\to\authorized-schemas -RequireSchema
```

Without a schema set, the first command verifies XML and reports that XSD checks were skipped.
The second fails instead of silently passing if the schema chain is absent. The third accepts
only the exact pinned OMG files. See `schemas\dmn\1.6\README.md` for provenance and the
redistribution blocker. The checker disables external XML resolution and ignores
`xsi:schemaLocation`; it performs no network access. A PowerShell test harness can also pass
hash-checked raw byte arrays by filename using `-SchemaBytes`, without writing schema copies.

XSD validity does not establish DMN semantic validity, reference resolution, executable FEEL,
or complete diagram geometry. In particular, the XSD accepts the deliberately invalid
`invalid-semantics-*` files and permits the missing bounds in `missing-di-geometry.dmn`.
