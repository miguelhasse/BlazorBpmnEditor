[CmdletBinding()]
param(
    [string] $SchemaDirectory,
    [System.Collections.IDictionary] $SchemaBytes,
    [switch] $RequireSchema
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

if ($PSBoundParameters.ContainsKey('SchemaDirectory') -and $PSBoundParameters.ContainsKey('SchemaBytes')) {
    throw 'Specify either SchemaDirectory or SchemaBytes, not both.'
}

$schemaInfo = @(
    @{
        Name = 'DC.xsd'
        Namespace = 'http://www.omg.org/spec/DMN/20180521/DC/'
        Sha256 = '9f57b8e99b00163a65dfaf5de2a3e3ea4be041a1bb23228044c50693334d59e6'
    }
    @{
        Name = 'DI.xsd'
        Namespace = 'http://www.omg.org/spec/DMN/20180521/DI/'
        Sha256 = '73a5908426f12021da85c9cce74ae70db5ddac1ebe9c9d28d8495f34bea60f07'
    }
    @{
        Name = 'DMNDI15.xsd'
        Namespace = 'https://www.omg.org/spec/DMN/20230324/DMNDI/'
        Sha256 = '6e78fe9621d7360c96609523afef3da5ba4fee6a2ad53ec4cd12d126c7795c50'
    }
    @{
        Name = 'DMN16.xsd'
        Namespace = 'https://www.omg.org/spec/DMN/20240513/MODEL/'
        Sha256 = '861483990d3df4c771c16e8516bc36a5120ee2051decc1146fcb18e4f0a4a318'
    }
)

if (-not $PSBoundParameters.ContainsKey('SchemaBytes')) {
    if (-not $SchemaDirectory) {
        $repositoryRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
        $SchemaDirectory = Join-Path (Join-Path (Join-Path $repositoryRoot 'schemas') 'dmn') '1.6'
    }

    $present = @($schemaInfo | Where-Object { Test-Path -LiteralPath (Join-Path $SchemaDirectory $_.Name) -PathType Leaf })
    if ($present.Count -eq $schemaInfo.Count) {
        $SchemaBytes = @{}
        foreach ($schema in $schemaInfo) {
            $SchemaBytes[$schema.Name] = [System.IO.File]::ReadAllBytes((Join-Path $SchemaDirectory $schema.Name))
        }
    }
    elseif ($present.Count -gt 0 -or $PSBoundParameters.ContainsKey('SchemaDirectory')) {
        throw "Incomplete schema chain in '$SchemaDirectory': all four pinned XSD files are required."
    }
}

$schemaSet = $null
if ($null -ne $SchemaBytes) {
    $schemaSet = [System.Xml.Schema.XmlSchemaSet]::new()
    $schemaSet.XmlResolver = $null
    foreach ($schema in $schemaInfo) {
        if (-not $SchemaBytes.Contains($schema.Name)) {
            throw "Missing schema bytes for '$($schema.Name)'."
        }

        [byte[]] $bytes = $SchemaBytes[$schema.Name]
        if ($null -eq $bytes -or $bytes.Length -eq 0) {
            throw "Schema '$($schema.Name)' is empty."
        }

        $hash = [Convert]::ToHexString([System.Security.Cryptography.SHA256]::HashData($bytes)).ToLowerInvariant()
        if ($hash -cne $schema.Sha256) {
            throw "SHA-256 mismatch for '$($schema.Name)': expected $($schema.Sha256), got $hash."
        }

        $stream = [System.IO.MemoryStream]::new($bytes)
        $settings = [System.Xml.XmlReaderSettings]::new()
        $settings.DtdProcessing = [System.Xml.DtdProcessing]::Prohibit
        $settings.XmlResolver = $null
        $reader = [System.Xml.XmlReader]::Create($stream, $settings)
        try {
            [void] $schemaSet.Add($schema.Namespace, $reader)
        }
        finally {
            $reader.Dispose()
            $stream.Dispose()
        }
    }
    $schemaSet.Compile()
}

function Read-FixtureXml {
    param(
        [string] $Path,
        [bool] $AllowDtd = $false,
        [System.Xml.Schema.XmlSchemaSet] $Schemas = $null
    )

    $errors = [System.Collections.Generic.List[string]]::new()
    $settings = [System.Xml.XmlReaderSettings]::new()
    $settings.XmlResolver = $null
    $settings.MaxCharactersInDocument = 5000000
    $settings.MaxCharactersFromEntities = 1024
    $settings.DtdProcessing = if ($AllowDtd) {
        [System.Xml.DtdProcessing]::Parse
    }
    else {
        [System.Xml.DtdProcessing]::Prohibit
    }

    if ($null -ne $Schemas) {
        $settings.Schemas = $Schemas
        $settings.ValidationType = [System.Xml.ValidationType]::Schema
        $settings.ValidationFlags = [System.Xml.Schema.XmlSchemaValidationFlags]::ProcessIdentityConstraints
        $handler = {
            param($sender, $eventArgs)
            if ($eventArgs.Severity -eq [System.Xml.Schema.XmlSeverityType]::Error) {
                $errors.Add($eventArgs.Message)
            }
        }.GetNewClosure()
        $settings.add_ValidationEventHandler([System.Xml.Schema.ValidationEventHandler] $handler)
    }

    $rootLocalName = $null
    $rootNamespace = $null
    $parseError = $null
    $reader = $null
    try {
        $reader = [System.Xml.XmlReader]::Create($Path, $settings)
        while ($reader.Read()) {
            if ($reader.NodeType -eq [System.Xml.XmlNodeType]::Element -and $reader.Depth -eq 0) {
                $rootLocalName = $reader.LocalName
                $rootNamespace = $reader.NamespaceURI
            }
        }
    }
    catch {
        $parseError = $_.Exception.Message
    }
    finally {
        if ($null -ne $reader) {
            $reader.Dispose()
        }
    }

    return [PSCustomObject] @{
        ParseError = $parseError
        SchemaErrors = $errors.ToArray()
        RootLocalName = $rootLocalName
        RootNamespace = $rootNamespace
    }
}

$manifest = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'fixtures.json') -Raw | ConvertFrom-Json
$cases = @($manifest.fixtures)
$names = @($cases | ForEach-Object { $_.file })
if ($cases.Count -eq 0 -or @($names | Group-Object | Where-Object Count -gt 1).Count -gt 0) {
    throw 'Fixture index is empty or contains duplicate filenames.'
}

foreach ($name in $names) {
    if ([System.IO.Path]::GetFileName($name) -cne $name -or -not $name.EndsWith('.dmn')) {
        throw "Invalid fixture filename in index: '$name'."
    }
    if (-not (Test-Path -LiteralPath (Join-Path $PSScriptRoot $name) -PathType Leaf)) {
        throw "Indexed fixture '$name' is missing."
    }
}
$unlisted = @(Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.dmn' -File | Where-Object { $_.Name -notin $names })
if ($unlisted.Count -gt 0) {
    throw "Unindexed fixtures: $(($unlisted.Name) -join ', ')."
}

$failures = [System.Collections.Generic.List[string]]::new()
foreach ($case in $cases) {
    $path = Join-Path $PSScriptRoot $case.file
    $document = Read-FixtureXml -Path $path

    switch ($case.xml) {
        'invalid' {
            if ($null -eq $document.ParseError -or $case.schema -cne 'not-run') {
                $failures.Add("$($case.file): expected malformed XML and no schema check.")
            }
            else {
                Write-Host "PASS $($case.file): malformed XML rejected"
            }
        }
        'prohibited-dtd' {
            $withDtd = Read-FixtureXml -Path $path -AllowDtd $true
            if ($null -eq $document.ParseError -or $null -ne $withDtd.ParseError -or $case.schema -cne 'not-run') {
                $failures.Add("$($case.file): expected well-formed XML that the secure DTD policy rejects.")
            }
            else {
                Write-Host "PASS $($case.file): well-formed XML, DTD rejected"
            }
        }
        'valid' {
            if ($null -ne $document.ParseError) {
                $failures.Add("$($case.file): XML parse failed: $($document.ParseError)")
                continue
            }
            if ($case.schema -cnotin @('valid', 'invalid')) {
                $failures.Add("$($case.file): invalid schema expectation '$($case.schema)'.")
                continue
            }
            if ($null -eq $schemaSet) {
                Write-Host "PASS $($case.file): XML valid; XSD skipped"
                continue
            }

            $validated = Read-FixtureXml -Path $path -Schemas $schemaSet
            $errors = [System.Collections.Generic.List[string]]::new()
            if ($null -ne $validated.ParseError) {
                $errors.Add($validated.ParseError)
            }
            $errors.AddRange([string[]] $validated.SchemaErrors)
            if ($validated.RootLocalName -cne 'definitions' -or
                $validated.RootNamespace -cne 'https://www.omg.org/spec/DMN/20240513/MODEL/') {
                $errors.Add('Root is not a DMN 1.6 definitions element.')
            }

            $actual = if ($errors.Count -eq 0) { 'valid' } else { 'invalid' }
            if ($actual -cne $case.schema) {
                $detail = if ($errors.Count -gt 0) { $errors -join '; ' } else { 'no schema errors' }
                $failures.Add("$($case.file): expected XSD $($case.schema), got $actual`: $detail")
            }
            else {
                Write-Host "PASS $($case.file): XML valid; XSD $actual"
            }
        }
        default {
            $failures.Add("$($case.file): invalid XML expectation '$($case.xml)'.")
        }
    }
}

if ($failures.Count -gt 0) {
    throw "Fixture validation failed:`n$($failures -join "`n")"
}

if ($null -eq $schemaSet) {
    Write-Host 'SKIP XSD: authorized, hash-matching DMN 1.6 schema chain not available.'
    if ($RequireSchema) {
        throw 'XSD validation is required but the schema chain is unavailable.'
    }
}
else {
    Write-Host "PASS $($cases.Count) fixture cases, including offline XSD expectations."
}
