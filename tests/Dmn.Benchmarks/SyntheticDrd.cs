using System.Globalization;
using System.Text;

namespace Hasseware.AspNetCore.Components.Dmn.Benchmarks;

/// <summary>Builds a DRD whose decisions form a chain fed by one input each, all laid out on a grid.</summary>
internal static class SyntheticDrd
{
    public static string Create(int decisionCount)
    {
        var model = new StringBuilder();
        var shapes = new StringBuilder();
        for (var index = 0; index < decisionCount; index++)
        {
            var x = (index % 20) * 220;
            var y = (index / 20) * 260;
            model.Append(CultureInfo.InvariantCulture, $"""
                <inputData id="input_{index}" name="Input {index}"><variable name="input{index}" typeRef="string"/></inputData>
                <decision id="decision_{index}" name="Decision {index}"><variable name="decision{index}" typeRef="string"/>
                <informationRequirement id="ir_input_{index}"><requiredInput href="#input_{index}"/></informationRequirement>
                """);
            if (index > 0)
            {
                model.Append(CultureInfo.InvariantCulture, $"""<informationRequirement id="ir_chain_{index}"><requiredDecision href="#decision_{index - 1}"/></informationRequirement>""");
            }

            model.Append("""<literalExpression typeRef="string"><text>"ok"</text></literalExpression></decision>""");
            shapes.Append(CultureInfo.InvariantCulture, $"""
                <dmndi:DMNShape id="shape_input_{index}" dmnElementRef="input_{index}"><dc:Bounds x="{x}" y="{y + 140}" width="125" height="45"/></dmndi:DMNShape>
                <dmndi:DMNShape id="shape_decision_{index}" dmnElementRef="decision_{index}"><dc:Bounds x="{x}" y="{y}" width="180" height="80"/></dmndi:DMNShape>
                <dmndi:DMNEdge id="edge_input_{index}" dmnElementRef="ir_input_{index}"><di:waypoint x="{x + 62}" y="{y + 140}"/><di:waypoint x="{x + 62}" y="{y + 80}"/></dmndi:DMNEdge>
                """);
            if (index > 0)
            {
                var previousX = ((index - 1) % 20) * 220;
                var previousY = ((index - 1) / 20) * 260;
                shapes.Append(CultureInfo.InvariantCulture, $"""<dmndi:DMNEdge id="edge_chain_{index}" dmnElementRef="ir_chain_{index}"><di:waypoint x="{previousX + 180}" y="{previousY + 40}"/><di:waypoint x="{x}" y="{y + 40}"/></dmndi:DMNEdge>""");
            }
        }

        return $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/"
                         xmlns:dmndi="https://www.omg.org/spec/DMN/20230324/DMNDI/"
                         xmlns:dc="http://www.omg.org/spec/DMN/20180521/DC/"
                         xmlns:di="http://www.omg.org/spec/DMN/20180521/DI/"
                         id="definitions_bench" name="Benchmark" namespace="urn:dmn-benchmarks">
            {model}
            <dmndi:DMNDI><dmndi:DMNDiagram id="diagram_bench" name="Benchmark">{shapes}</dmndi:DMNDiagram></dmndi:DMNDI>
            </definitions>
            """;
    }
}
