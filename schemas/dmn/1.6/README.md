# DMN 1.6 schema provenance and redistribution blocker

No OMG schema is included here. The [formal DMN 1.6 catalogue](https://www.omg.org/spec/DMN/1.6/)
identifies the following normative, version-specific chain (checked 2026-11-09). SHA-256 values
are for the exact downloaded bytes, not normalized XML.

| File | OMG file ID | Official URL | SHA-256 |
| --- | --- | --- | --- |
| `DMN16.xsd` | `dtc/24-05-20` | https://www.omg.org/spec/DMN/20240513/DMN16.xsd | `861483990d3df4c771c16e8516bc36a5120ee2051decc1146fcb18e4f0a4a318` |
| `DMNDI15.xsd` | `dtc/23-02-15` | https://www.omg.org/spec/DMN/20230324/DMNDI15.xsd | `6e78fe9621d7360c96609523afef3da5ba4fee6a2ad53ec4cd12d126c7795c50` |
| `DC.xsd` | `dtc/18-05-07` | https://www.omg.org/spec/DMN/20180521/DC.xsd | `9f57b8e99b00163a65dfaf5de2a3e3ea4be041a1bb23228044c50693334d59e6` |
| `DI.xsd` | `dtc/18-05-06` | https://www.omg.org/spec/DMN/20180521/DI.xsd | `73a5908426f12021da85c9cce74ae70db5ddac1ebe9c9d28d8495f34bea60f07` |

`DMN16.xsd` imports `DMNDI15.xsd`; that file imports `DC.xsd` and `DI.xsd`; `DI.xsd`
also imports `DC.xsd`. The MODEL and DMNDI namespaces use HTTPS, but the DC and DI
namespaces use **HTTP**:

- `https://www.omg.org/spec/DMN/20240513/MODEL/`
- `https://www.omg.org/spec/DMN/20230324/DMNDI/`
- `http://www.omg.org/spec/DMN/20180521/DC/`
- `http://www.omg.org/spec/DMN/20180521/DI/`

The DMN 1.6 default FEEL expression and type language is
`https://www.omg.org/spec/DMN/20240513/FEEL/`.

The schema locations are relative filenames, but the catalogue artifacts have different date
paths. In particular, resolving `DMNDI15.xsd` relative to the official DMN16 URL returned
404. Supply the four exact artifacts together or register them by namespace; never resolve
imports over the network during application use.

The DMNDI XSD places `useAlternativeInputDataShape` on `DMNDiagram`; the specification PDF
describes it among `DMNShape` attributes (§14.4.5). The schema-valid fixtures use the XSD
placement and retain the distinction.

## Permission required

The XSD files have no separate license notice. The
[OMG website copyright terms](https://www.omg.org/legal/#copyright) restrict distribution of
website content without prior express written permission. The
[formal specification](https://www.omg.org/spec/DMN/1.6/PDF), `formal/25-12-02`, page ii,
permits creating software based on the specification but conditions copies of the specification
on notices and restricts network posting and commercial transfers. Its application to the
separately published XSDs is not clear. Neither source establishes permission to vendor these
four files in this repository. Obtain an explicit redistribution grant covering the XSD chain
and preserve whatever notices that grant requires before adding them; the repository's MIT
license cannot be assumed to cover OMG artifacts.

The fixture checker in `tests\Dmn.Fixtures` can validate offline using separately authorized,
hash-matching copies. It never downloads schemas or follows document schema-location hints.
