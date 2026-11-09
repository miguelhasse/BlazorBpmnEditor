namespace Hasseware.AspNetCore.Components.Dmn.Serialization;

/// <summary>Formal DMN 1.6 and its imported diagram namespaces.</summary>
public static class DmnNamespaces
{
    /// <summary>DMN 1.6 semantic model namespace.</summary>
    public const string Model = "https://www.omg.org/spec/DMN/20240513/MODEL/";

    /// <summary>DMN 1.6 default FEEL language URI.</summary>
    public const string Feel = "https://www.omg.org/spec/DMN/20240513/FEEL/";

    /// <summary>DMNDI namespace imported by the formal DMN 1.6 schema.</summary>
    public const string Diagram = "https://www.omg.org/spec/DMN/20230324/DMNDI/";

    /// <summary>Diagram interchange namespace imported by DMNDI.</summary>
    public const string DiagramInterchange = "http://www.omg.org/spec/DMN/20180521/DI/";

    /// <summary>Diagram common namespace imported by DMNDI.</summary>
    public const string DiagramCommon = "http://www.omg.org/spec/DMN/20180521/DC/";
}
