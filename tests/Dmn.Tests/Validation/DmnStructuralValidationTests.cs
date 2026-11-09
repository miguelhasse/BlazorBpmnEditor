using System.Text;
using System.Xml;
using System.Xml.Schema;
using Hasseware.AspNetCore.Components.Dmn.Hosting;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;
using Hasseware.AspNetCore.Components.Dmn.Serialization;
using Hasseware.AspNetCore.Components.Dmn.Validation;
using DmnDiagramModel = Hasseware.AspNetCore.Components.Dmn.Model.Di.DmnDiagram;
using ValidationSeverity = Hasseware.AspNetCore.Components.Dmn.Validation.DmnDiagnosticSeverity;

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Validation;

public sealed class DmnStructuralValidationTests
{
    [Fact]
    public async Task MissingOptionalValidatorsNeverReportCompleteSuccess()
    {
        var document = LiteralDocument(" = exact ");

        var report = await DmnStructuralValidation.ValidateAsync(document, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(DmnValidationCheckStatus.NotChecked, Check(report, "schema").Status);
        Assert.Equal(DmnValidationCheckStatus.NotChecked, Check(report, "expressions").Status);
        Assert.False(report.IsComplete);
        Assert.Null(report.IsValid);
    }

    [Fact]
    public async Task ExpressionValidationPassesExactTextKindLanguageAndProfile()
    {
        var table = new DmnDecisionTable
        {
            Inputs =
            [
                new DmnInputClause
                {
                    InputExpression = new DmnLiteralExpression { Text = " amount ", ExpressionLanguage = "urn:custom" },
                    InputValues = new DmnUnaryTests { Text = "[1..10]" },
                },
            ],
            Outputs = [new DmnOutputClause()],
            Rules =
            [
                new DmnDecisionRule
                {
                    InputEntries = [new DmnUnaryTests { Text = "> 5" }],
                    OutputEntries = [new DmnLiteralExpression { Text = "\"ok\"" }],
                },
            ],
        };
        var document = new DmnDocument
        {
            Definitions = new DmnDefinitions { Name = "D", Namespace = "urn:d" },
            DrgElements = [new DmnDecision { Id = "decision", Name = "Decision", Logic = table }],
        };
        var validator = new RecordingValidator();

        var report = await DmnStructuralValidation.ValidateAsync(
            document,
            expressionValidator: validator,
            schemas: PermissiveSchemas(),
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(report.IsComplete);
        Assert.True(report.IsValid);
        Assert.Equal(DmnValidationCheckStatus.Completed, Check(report, "schema").Status);
        Assert.Equal(DmnValidationCheckStatus.Completed, Check(report, "expressions").Status);
        Assert.Contains(validator.Requests, request => request.Text == " amount "
            && request.Kind == DmnExpressionKind.Expression && request.Language == "urn:custom");
        Assert.Contains(validator.Requests, request => request.Text == "[1..10]"
            && request.Kind == DmnExpressionKind.UnaryTests && request.Language == DmnNamespaces.Feel);
        Assert.All(report.Checks.Where(check => check.Key.StartsWith("expression:", StringComparison.Ordinal)),
            check => Assert.Equal("Host FEEL 1.6", check.Profile));
    }

    [Fact]
    public async Task InvalidSyntaxPreservesProviderDiagnosticsAndOffsets()
    {
        var document = LiteralDocument("bad");
        var validator = new RecordingValidator(_ =>
            new DmnExpressionValidationResult(DmnExpressionValidationStatus.Invalid, [new("Unexpected value.", 1, 2)])
            {
                Profile = "Host FEEL 1.6",
            });

        var report = await DmnStructuralValidation.ValidateAsync(
            document, expressionValidator: validator, cancellationToken: TestContext.Current.CancellationToken);

        var diagnostic = Assert.Single(report.Diagnostics, item => item.Code == "DMN_EXPRESSION_SYNTAX");
        Assert.Equal(1, diagnostic.Offset);
        Assert.Equal(2, diagnostic.Length);
        Assert.Equal(ValidationSeverity.Error, diagnostic.Severity);
        Assert.False(report.IsValid);
        Assert.Equal(DmnValidationCheckStatus.Completed, Check(report, "expressions").Status);
    }

    [Fact]
    public async Task ProviderFailureAndUnsupportedSyntaxStayIncomplete()
    {
        var document = LiteralDocument("x");
        var failed = new RecordingValidator(_ => throw new InvalidOperationException("Provider unavailable."));
        var unsupported = new RecordingValidator(_ => new(DmnExpressionValidationStatus.Unsupported, []) { Detail = "Dialect unsupported." });

        var failedReport = await DmnStructuralValidation.ValidateAsync(
            document, expressionValidator: failed, cancellationToken: TestContext.Current.CancellationToken);
        var unsupportedReport = await DmnStructuralValidation.ValidateAsync(
            document, expressionValidator: unsupported, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(DmnValidationCheckStatus.Failed, Check(failedReport, "expressions").Status);
        Assert.Contains(failedReport.Diagnostics, item => item.Code == "DMN_EXPRESSION_VALIDATOR_FAILED");
        Assert.Equal(DmnValidationCheckStatus.Unsupported, Check(unsupportedReport, "expressions").Status);
        Assert.Null(failedReport.IsValid);
        Assert.Null(unsupportedReport.IsValid);
    }

    [Fact]
    public async Task UnresolvedImportKeepsReferenceAndCycleChecksIncomplete()
    {
        var document = ImportedReferenceDocument();

        var report = await DmnStructuralValidation.ValidateAsync(document, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(DmnValidationCheckStatus.NotChecked, Check(report, "imports").Status);
        Assert.Equal(DmnValidationCheckStatus.NotChecked, Check(report, "references").Status);
        Assert.Equal(DmnValidationCheckStatus.NotChecked, Check(report, "requirement-cycles").Status);
        Assert.Contains(report.Diagnostics, item => item.Code == "DMN_IMPORT_UNRESOLVED");
        Assert.DoesNotContain(report.Diagnostics, item => item.Code == "DMN_REFERENCE_TARGET_MISSING");
        Assert.Null(report.IsValid);
    }

    [Theory]
    [InlineData("<definitions", "DMN_IMPORT_INVALID")]
    [InlineData("""
        <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" name="Wrong" namespace="urn:wrong"/>
        """, "DMN_IMPORT_NAMESPACE_MISMATCH")]
    public async Task InvalidResolvedContentIsNeverUsedForReferenceResolution(string xml, string code)
    {
        var document = ImportedReferenceDocument();
        var resolver = new StaticResolver(xml);

        var report = await DmnStructuralValidation.ValidateAsync(
            document, importResolver: resolver, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(DmnValidationCheckStatus.Failed, Check(report, "imports").Status);
        Assert.Equal(DmnValidationCheckStatus.NotChecked, Check(report, "references").Status);
        Assert.Contains(report.Diagnostics, item => item.Code == code);
        Assert.DoesNotContain(report.Diagnostics, item => item.Code == "DMN_REFERENCE_TARGET_MISSING");
        Assert.Null(report.IsValid);
    }

    [Fact]
    public async Task ValidHostImportResolvesReferencesWithoutFetchingItsLocation()
    {
        var document = ImportedReferenceDocument();
        var resolver = new StaticResolver("""
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" name="External" namespace="urn:external">
              <decision id="external" name="External"><literalExpression><text>1</text></literalExpression></decision>
            </definitions>
            """);

        var report = await DmnStructuralValidation.ValidateAsync(
            document, importResolver: resolver, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(DmnValidationCheckStatus.Completed, Check(report, "imports").Status);
        Assert.Equal(DmnValidationCheckStatus.Completed, Check(report, "references").Status);
        Assert.Equal(DmnValidationCheckStatus.Completed, Check(report, "requirement-cycles").Status);
        Assert.Equal("https://example.invalid/never-fetch.dmn", resolver.Reference!.LocationUri);
        Assert.DoesNotContain(report.Diagnostics, item => item.Code is "DMN_REFERENCE_TARGET_MISSING" or "DMN_REFERENCE_UNRESOLVED");
    }

    [Fact]
    public async Task TransitiveImportsRemainExplicitlyUnchecked()
    {
        var document = ImportedReferenceDocument();
        var resolver = new StaticResolver("""
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" name="External" namespace="urn:external">
              <import name="Nested" namespace="urn:nested" importType="urn:test"/>
              <decision id="external" name="External"><literalExpression><text>1</text></literalExpression></decision>
            </definitions>
            """);

        var report = await DmnStructuralValidation.ValidateAsync(
            document, importResolver: resolver, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(DmnValidationCheckStatus.NotChecked, Check(report, "imports").Status);
        Assert.Equal(DmnValidationCheckStatus.NotChecked, Check(report, "requirement-cycles").Status);
        Assert.Contains(report.Diagnostics, item => item.Code == "DMN_TRANSITIVE_IMPORTS_UNCHECKED");
    }

    [Fact]
    public async Task DuplicateIdsAndAmbiguousReferencesAreReported()
    {
        var document = new DmnDocument
        {
            Definitions = new DmnDefinitions { Name = "D", Namespace = "urn:d" },
            DrgElements =
            [
                new DmnInputData { Id = "duplicate", Name = "A" },
                new DmnInputData { Id = "duplicate", Name = "B" },
                new DmnDecision
                {
                    Id = "decision",
                    Name = "D",
                    Logic = new DmnLiteralExpression { Text = "1" },
                    Requirements = [Requirement(DmnRequirementKind.Information, DmnRequirementSourceKind.Input, "#duplicate")],
                },
            ],
        };

        var report = await DmnStructuralValidation.ValidateAsync(document, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Contains(report.Diagnostics, item => item.Code == "DMN_ID_DUPLICATE");
        Assert.Contains(report.Diagnostics, item => item.Code == "DMN_REFERENCE_AMBIGUOUS");
        Assert.Equal(DmnValidationCheckStatus.NotChecked, Check(report, "requirement-cycles").Status);
        Assert.False(report.IsValid);
    }

    [Fact]
    public async Task TableDimensionsPolicyAndMissingReferenceAreDiagnosed()
    {
        var table = new DmnDecisionTable
        {
            HitPolicy = "FIRST",
            Aggregation = "SUM",
            Inputs = [new DmnInputClause { InputExpression = new DmnLiteralExpression { Text = "x" } }],
            Outputs = [new DmnOutputClause()],
            Rules = [new DmnDecisionRule { OutputEntries = [new DmnLiteralExpression { Text = "1" }] }],
        };
        var document = new DmnDocument
        {
            Definitions = new DmnDefinitions { Name = "D", Namespace = "urn:d" },
            DrgElements =
            [
                new DmnDecision
                {
                    Id = "decision",
                    Name = "D",
                    Logic = table,
                    Requirements = [Requirement(DmnRequirementKind.Information, DmnRequirementSourceKind.Input, "#missing")],
                },
            ],
        };

        var report = await DmnStructuralValidation.ValidateAsync(document, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Contains(report.Diagnostics, item => item.Code == "DMN_TABLE_DIMENSIONS");
        Assert.Contains(report.Diagnostics, item => item.Code == "DMN_AGGREGATION_POLICY");
        Assert.Contains(report.Diagnostics, item => item.Code == "DMN_REFERENCE_TARGET_MISSING");
        Assert.False(report.IsValid);
    }

    [Fact]
    public async Task RequirementAndDecisionServiceDependencyCyclesAreDiagnosed()
    {
        var document = new DmnDocument
        {
            Definitions = new DmnDefinitions { Name = "D", Namespace = "urn:d" },
            DrgElements =
            [
                new DmnDecision
                {
                    Id = "result",
                    Name = "Result",
                    Logic = new DmnLiteralExpression { Text = "1" },
                    Requirements = [Requirement(DmnRequirementKind.Knowledge, DmnRequirementSourceKind.Knowledge, "#service")],
                },
                new DmnDecision { Id = "inside", Name = "Inside", Logic = new DmnLiteralExpression { Text = "2" } },
                new DmnDecisionService
                {
                    Id = "service",
                    Name = "Service",
                    OutputDecisions = [new DmnElementReference { Href = "#result" }],
                    EncapsulatedDecisions = [new DmnElementReference { Href = "#inside" }],
                },
            ],
        };

        var report = await DmnStructuralValidation.ValidateAsync(document, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Contains(report.Diagnostics, item => item.Code == "DMN_REQUIREMENT_CYCLE");
        Assert.Equal(DmnValidationCheckStatus.Completed, Check(report, "requirement-cycles").Status);
        Assert.False(report.IsValid);
    }

    [Fact]
    public async Task EmptyDecisionServiceListsAreDiagnosedWithoutRewritingTheDraft()
    {
        var service = new DmnDecisionService { Id = "service", Name = "Service" };
        var document = new DmnDocument
        {
            Definitions = new DmnDefinitions { Name = "D", Namespace = "urn:d" },
            DrgElements = [service],
        };

        var report = await DmnStructuralValidation.ValidateAsync(document, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Contains(report.Diagnostics, item => item.Code == "DMN_SERVICE_OUTPUT_MISSING");
        Assert.Contains(report.Diagnostics, item => item.Code == "DMN_SERVICE_INPUT_MISSING");
        Assert.Empty(service.OutputDecisions);
        Assert.Empty(service.EncapsulatedDecisions);
        Assert.Empty(service.InputDecisions);
    }

    [Fact]
    public async Task InvalidDiagramReferenceAndMissingBoundsAreReportedWithoutCreatingGeometry()
    {
        var shape = new DmnShape { DmnElementRef = new DmnQualifiedName("tns:missing", "urn:d") };
        var document = LiteralDocument("1") with
        {
            DiagramInterchange = new DmnDiagramInterchange
            {
                Diagrams = [new DmnDiagramModel { Elements = [shape] }],
            },
        };

        var report = await DmnStructuralValidation.ValidateAsync(document, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Contains(report.Diagnostics, item => item.Code == "DMN_REFERENCE_TARGET_MISSING");
        Assert.Contains(report.Diagnostics, item => item.Code == "DMN_DI_BOUNDS_MISSING");
        Assert.Equal(DmnValidationCheckStatus.NotChecked, Check(report, "diagram-references").Status);
        Assert.Null(shape.Bounds);
    }

    [Fact]
    public async Task SharedDiagramStyleReferencesUsePreservedSourceAndReportMissingOrDuplicateIds()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "drd-multiple-diagrams.dmn");
        var xml = File.ReadAllText(path);
        var original = DmnXmlReader.Read(xml).Document;
        var missing = DmnXmlReader.Read(xml.Replace("sharedStyle=\"style_basic\"", "sharedStyle=\"absent\"", StringComparison.Ordinal)).Document;
        var duplicate = DmnXmlReader.Read(xml.Replace("</dmndi:DMNDI>", "<dmndi:DMNStyle id=\"style_basic\"/></dmndi:DMNDI>", StringComparison.Ordinal)).Document;

        var validReport = await DmnStructuralValidation.ValidateAsync(original, cancellationToken: TestContext.Current.CancellationToken);
        var missingReport = await DmnStructuralValidation.ValidateAsync(missing, cancellationToken: TestContext.Current.CancellationToken);
        var duplicateReport = await DmnStructuralValidation.ValidateAsync(duplicate, cancellationToken: TestContext.Current.CancellationToken);

        Assert.DoesNotContain(validReport.Diagnostics, item => item.Code.StartsWith("DMN_DI_STYLE_", StringComparison.Ordinal));
        Assert.Equal(DmnValidationCheckStatus.Unsupported, Check(validReport, "unsupported-structures").Status);
        Assert.Contains(missingReport.Diagnostics, item => item.Code == "DMN_DI_STYLE_MISSING");
        Assert.Contains(duplicateReport.Diagnostics, item => item.Code == "DMN_ID_DUPLICATE");
        Assert.Contains(duplicateReport.Diagnostics, item => item.Code == "DMN_DI_STYLE_AMBIGUOUS");
        Assert.Equal(DmnValidationCheckStatus.NotChecked, Check(duplicateReport, "diagram-references").Status);
    }

    [Fact]
    public async Task DiagramReferencesRejectIncompatibleSemanticAndEndpointKinds()
    {
        var requirement = Requirement(DmnRequirementKind.Information, DmnRequirementSourceKind.Input, "#input") with { Id = "requirement" };
        var document = new DmnDocument
        {
            Definitions = new DmnDefinitions { Name = "D", Namespace = "urn:d" },
            DrgElements =
            [
                new DmnInputData { Id = "input", Name = "Input" },
                new DmnDecision { Id = "decision", Name = "Decision", Requirements = [requirement], Logic = new DmnLiteralExpression { Text = "1" } },
            ],
            DiagramInterchange = new DmnDiagramInterchange
            {
                Diagrams =
                [
                    new DmnDiagramModel
                    {
                        Elements =
                        [
                            new DmnShape { Id = "shape", DmnElementRef = new DmnQualifiedName("tns:requirement", "urn:d") },
                            new DmnEdge
                            {
                                Id = "edge",
                                DmnElementRef = new DmnQualifiedName("tns:decision", "urn:d"),
                                SourceElement = new DmnQualifiedName("tns:otherEdge", "urn:d"),
                            },
                            new DmnEdge { Id = "otherEdge", DmnElementRef = new DmnQualifiedName("tns:requirement", "urn:d") },
                        ],
                    },
                ],
            },
        };

        var report = await DmnStructuralValidation.ValidateAsync(document, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(2, report.Diagnostics.Count(item => item.Code == "DMN_DI_REFERENCE_KIND"));
        Assert.Contains(report.Diagnostics, item => item.Code == "DMN_DI_ENDPOINT_KIND");
    }

    [Fact]
    public async Task DiagramStyleChecksCoverDiagramElementsLabelsAndDividers()
    {
        var document = LiteralDocument("1") with
        {
            DiagramInterchange = new DmnDiagramInterchange
            {
                Diagrams =
                [
                    new DmnDiagramModel
                    {
                        SharedStyle = "missing",
                        Elements =
                        [
                            new DmnShape
                            {
                                SharedStyle = "missing",
                                Label = new DmnDiagramLabel { SharedStyle = "missing" },
                                DividerLine = new DmnDividerLine { SharedStyle = "missing" },
                            },
                        ],
                    },
                ],
            },
        };

        var report = await DmnStructuralValidation.ValidateAsync(document, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(4, report.Diagnostics.Count(item => item.Code == "DMN_DI_STYLE_MISSING"));
    }

    [Fact]
    public async Task SharedDiagramStyleWithoutSourceIdentityRemainsUnchecked()
    {
        var document = LiteralDocument("1") with
        {
            DiagramInterchange = new DmnDiagramInterchange
            {
                Diagrams = [new DmnDiagramModel { SharedStyle = "maybe" }],
                Styles = [new DmnOpaqueElement { LocalName = "DMNStyle", NamespaceUri = "urn:di", SourceXml = "<DMNStyle id=\"maybe\"/>" }],
            },
        };

        var report = await DmnStructuralValidation.ValidateAsync(document, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Contains(report.Diagnostics, item => item.Code == "DMN_DI_STYLE_UNCHECKED");
        Assert.DoesNotContain(report.Diagnostics, item => item.Code == "DMN_DI_STYLE_MISSING");
        Assert.Equal(DmnValidationCheckStatus.NotChecked, Check(report, "diagram-references").Status);
    }

    [Fact]
    public async Task UnmodeledInlineDiagramStylesPreventFalseMissingReferenceErrors()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "drd-multiple-diagrams.dmn");
        var xml = File.ReadAllText(path)
            .Replace("sharedStyle=\"style_basic\"", "sharedStyle=\"inline\"", StringComparison.Ordinal)
            .Replace("<dc:Bounds x=\"-12.125\" y=\"210.3456789012345\"",
                "<dmndi:DMNStyle id=\"inline\"/><dc:Bounds x=\"-12.125\" y=\"210.3456789012345\"", StringComparison.Ordinal);
        var document = DmnXmlReader.Read(xml).Document;

        var report = await DmnStructuralValidation.ValidateAsync(document, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Contains(report.Diagnostics, item => item.Code == "DMN_DI_STYLE_UNCHECKED");
        Assert.DoesNotContain(report.Diagnostics, item => item.Code == "DMN_DI_STYLE_MISSING");
        Assert.Equal(DmnValidationCheckStatus.NotChecked, Check(report, "diagram-references").Status);
    }

    [Fact]
    public async Task UnmodeledVendorIdsKeepSharedStyleAmbiguityUnchecked()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "drd-multiple-diagrams.dmn");
        var xml = File.ReadAllText(path).Replace("<text>true</text>",
            "<text>true</text><v:payload id=\"style_basic\"/>", StringComparison.Ordinal);
        var document = DmnXmlReader.Read(xml).Document;

        var report = await DmnStructuralValidation.ValidateAsync(document, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Contains(report.Diagnostics, item => item.Code == "DMN_DI_STYLE_UNCHECKED");
        Assert.Equal(DmnValidationCheckStatus.NotChecked, Check(report, "diagram-references").Status);
    }

    [Fact]
    public async Task UnsupportedExpressionsArePreservedAndReportedUnchecked()
    {
        var document = DmnXmlReader.Read("""
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" name="D" namespace="urn:d">
              <decision id="decision" name="D"><context><contextEntry/></context></decision>
            </definitions>
            """).Document;

        var report = await DmnStructuralValidation.ValidateAsync(
            document, expressionValidator: new RecordingValidator(), schemas: PermissiveSchemas(),
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(DmnValidationCheckStatus.Unsupported, Check(report, "expressions").Status);
        Assert.Equal(DmnValidationCheckStatus.Unsupported, Check(report, "unsupported-structures").Status);
        Assert.Null(report.IsValid);
        Assert.IsType<DmnOpaqueExpression>(Assert.IsType<DmnDecision>(document.DrgElements[0]).Logic);
    }

    [Fact]
    public async Task ReferenceIntoUnmodeledContentIsUncheckedRatherThanFalselyMissing()
    {
        var document = DmnXmlReader.Read("""
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" name="D" namespace="urn:d">
              <itemDefinition id="type" name="Type"/>
              <decision id="decision" name="D"><literalExpression><text>1</text></literalExpression></decision>
              <association id="association"><sourceRef href="#type"/><targetRef href="#decision"/></association>
            </definitions>
            """).Document;

        var report = await DmnStructuralValidation.ValidateAsync(document, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Contains(report.Diagnostics, item => item.Code == "DMN_REFERENCE_TARGET_UNCHECKED");
        Assert.DoesNotContain(report.Diagnostics, item => item.Code == "DMN_REFERENCE_TARGET_MISSING");
        Assert.Equal(DmnValidationCheckStatus.NotChecked, Check(report, "references").Status);
        Assert.Null(report.IsValid);
    }

    [Fact]
    public async Task DuplicateIdsInsidePreservedSemanticContentAreReportedAsAmbiguous()
    {
        var document = DmnXmlReader.Read("""
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" name="D" namespace="urn:d">
              <itemDefinition id="decision" name="Type"/>
              <decision id="decision" name="D"><literalExpression><text>1</text></literalExpression></decision>
              <association id="association"><sourceRef href="#decision"/><targetRef href="#decision"/></association>
            </definitions>
            """).Document;

        var report = await DmnStructuralValidation.ValidateAsync(document, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Contains(report.Diagnostics, item => item.Code == "DMN_ID_DUPLICATE");
        Assert.Contains(report.Diagnostics, item => item.Code == "DMN_REFERENCE_AMBIGUOUS");
        Assert.Equal(DmnValidationCheckStatus.NotChecked, Check(report, "references").Status);
        Assert.False(report.IsValid);
    }

    [Fact]
    public async Task UnmodeledVendorIdsKeepReferenceAmbiguityUnchecked()
    {
        var document = DmnXmlReader.Read("""
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" xmlns:v="urn:vendor" name="D" namespace="urn:d">
              <decision id="first" name="First"><literalExpression><text>1</text><v:payload id="second"/></literalExpression></decision>
              <decision id="second" name="Second"><literalExpression><text>2</text></literalExpression></decision>
              <association id="association"><sourceRef href="#first"/><targetRef href="#second"/></association>
            </definitions>
            """).Document;

        var report = await DmnStructuralValidation.ValidateAsync(document, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Contains(report.Diagnostics, item => item.Code == "DMN_REFERENCE_TARGET_UNCHECKED");
        Assert.Equal(DmnValidationCheckStatus.NotChecked, Check(report, "references").Status);
        Assert.Equal(DmnValidationCheckStatus.Unsupported, Check(report, "unsupported-structures").Status);
        Assert.Null(report.IsValid);
    }

    [Fact]
    public async Task CancelledValidationDoesNotAcceptLateProviderResult()
    {
        using var cancellation = new CancellationTokenSource();
        var validator = new RecordingValidator(_ =>
        {
            cancellation.Cancel();
            return new(DmnExpressionValidationStatus.Valid, []) { Profile = "Host FEEL 1.6" };
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await DmnStructuralValidation.ValidateAsync(LiteralDocument("1"), expressionValidator: validator, cancellationToken: cancellation.Token));
    }

    [Theory]
    [InlineData("empty.dmn")]
    [InlineData("decision-tables.dmn")]
    [InlineData("drd-multiple-diagrams.dmn")]
    [InlineData("missing-ids-no-di.dmn")]
    [InlineData("missing-di-geometry.dmn")]
    public async Task ValidFixturesDoNotAcquireStructuralErrors(string file)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", file);
        var document = DmnXmlReader.Read(File.ReadAllBytes(path).AsMemory()).Document;

        var report = await DmnStructuralValidation.ValidateAsync(document, cancellationToken: TestContext.Current.CancellationToken);

        Assert.False(report.HasErrors, string.Join("; ", report.Diagnostics.Where(static diagnostic => diagnostic.Severity == ValidationSeverity.Error)
            .Select(static diagnostic => $"{diagnostic.Code}: {diagnostic.Message}")));
    }

    [Theory]
    [InlineData("invalid-semantics-aggregation.dmn", "DMN_AGGREGATION_POLICY")]
    [InlineData("invalid-semantics-reference.dmn", "DMN_REFERENCE_TARGET_MISSING")]
    [InlineData("invalid-semantics-table-dimensions.dmn", "DMN_TABLE_DIMENSIONS")]
    public async Task InvalidFixturesProduceSpecificStructuralDiagnostics(string file, string code)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", file);
        var document = DmnXmlReader.Read(File.ReadAllBytes(path).AsMemory()).Document;

        var report = await DmnStructuralValidation.ValidateAsync(document, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Contains(report.Diagnostics, diagnostic => diagnostic.Code == code);
        Assert.False(report.IsValid);
    }

    private static DmnDocument LiteralDocument(string text) => new()
    {
        Definitions = new DmnDefinitions { Name = "D", Namespace = "urn:d" },
        DrgElements = [new DmnDecision { Id = "decision", Name = "Decision", Logic = new DmnLiteralExpression { Text = text } }],
    };

    private static DmnDocument ImportedReferenceDocument() => new()
    {
        Definitions = new DmnDefinitions { Name = "D", Namespace = "urn:d" },
        Imports =
        [
            new DmnImport
            {
                Name = "External",
                Namespace = "urn:external",
                LocationUri = "https://example.invalid/never-fetch.dmn",
                ImportType = DmnNamespaces.Model,
            },
        ],
        DrgElements =
        [
            new DmnDecision
            {
                Id = "decision",
                Name = "Decision",
                Logic = new DmnLiteralExpression { Text = "1" },
                Requirements =
                [
                    Requirement(DmnRequirementKind.Information, DmnRequirementSourceKind.Decision,
                        "https://example.invalid/never-fetch.dmn#external"),
                ],
            },
        ],
    };

    private static DmnRequirement Requirement(DmnRequirementKind kind, DmnRequirementSourceKind sourceKind, string href) =>
        new() { Kind = kind, SourceKind = sourceKind, Source = new DmnElementReference { Href = href } };

    private static DmnValidationCheck Check(DmnValidationReport report, string key) =>
        Assert.Single(report.Checks, item => item.Key == key);

    private static XmlSchemaSet PermissiveSchemas()
    {
        const string schema = """
            <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema"
                       targetNamespace="https://www.omg.org/spec/DMN/20240513/MODEL/"
                       elementFormDefault="qualified">
              <xs:element name="definitions">
                <xs:complexType mixed="true">
                  <xs:sequence><xs:any processContents="skip" minOccurs="0" maxOccurs="unbounded"/></xs:sequence>
                  <xs:anyAttribute processContents="skip"/>
                </xs:complexType>
              </xs:element>
            </xs:schema>
            """;
        var schemas = new XmlSchemaSet { XmlResolver = null };
        using var text = new StringReader(schema);
        using var reader = XmlReader.Create(text, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
        schemas.Add(DmnNamespaces.Model, reader);
        schemas.Compile();
        return schemas;
    }

    private sealed class RecordingValidator(
        Func<DmnExpressionValidationRequest, DmnExpressionValidationResult>? validate = null) : IDmnExpressionValidator
    {
        public List<DmnExpressionValidationRequest> Requests { get; } = [];

        public ValueTask<DmnExpressionValidationResult> ValidateAsync(
            DmnExpressionValidationRequest request,
            CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            return ValueTask.FromResult(validate?.Invoke(request)
                ?? new DmnExpressionValidationResult(DmnExpressionValidationStatus.Valid, []) { Profile = "Host FEEL 1.6" });
        }
    }

    private sealed class StaticResolver(string xml) : IDmnImportResolver
    {
        public DmnImportReference? Reference { get; private set; }

        public ValueTask<DmnImportResolutionResult> ResolveAsync(
            DmnImportReference reference,
            CancellationToken cancellationToken = default)
        {
            Reference = reference;
            return ValueTask.FromResult(new DmnImportResolutionResult(
                DmnImportResolutionStatus.Found,
                new DmnResolvedImport("host-import", reference.NamespaceUri, Encoding.UTF8.GetBytes(xml))));
        }
    }
}
