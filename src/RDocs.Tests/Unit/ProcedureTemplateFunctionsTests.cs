using RDocs.Dynamic;

namespace RDocs.Tests.Unit;

/// <summary>Exercises safe helpers used by the built-in YAML procedure template.</summary>
[TestClass]
[TestCategory("Unit")]
public sealed class ProcedureTemplateFunctionsTests
{
    /// <summary>Validates exact mapping keys and required YAML values.</summary>
    [TestMethod]
    public void ValidateMap_RejectsMissingAndUnknownKeys()
    {
        var valid = new Dictionary<string, object?> { ["title"] = "Build", ["steps"] = new List<object?>() };
        Assert.IsTrue(ProcedureTemplateFunctions.ValidateMap(valid, "title,steps", "title,steps", "procedure"));
        Assert.ThrowsExactly<ArgumentException>(() =>
            ProcedureTemplateFunctions.ValidateMap(valid, "title", "title", "procedure"));
        Assert.ThrowsExactly<ArgumentException>(() =>
            ProcedureTemplateFunctions.ValidateMap(new Dictionary<string, object?> { ["extra"] = true },
                "title", "title", "procedure"));
    }

    /// <summary>Detects optional fields and returns validated text, booleans and sequences.</summary>
    [TestMethod]
    public void Helpers_ValidateOptionalValuesAndSequences()
    {
        var mapping = new Dictionary<string, object?> { ["name"] = "serial" };
        Assert.IsTrue(ProcedureTemplateFunctions.HasKey(mapping, "name"));
        Assert.IsFalse(ProcedureTemplateFunctions.HasKey(mapping, "required"));
        Assert.AreEqual("serial", ProcedureTemplateFunctions.GetText(mapping["name"], "input.name"));
        Assert.AreEqual("false", ProcedureTemplateFunctions.GetBooleanText(false, "input.required"));
        Assert.HasCount(1, ProcedureTemplateFunctions.GetSequence(new List<object?> { "step" }, "steps").Cast<object?>());
        Assert.IsEmpty(ProcedureTemplateFunctions.GetSequence(Array.Empty<object>(), "step.inputs").Cast<object>());
        Assert.ThrowsExactly<ArgumentException>(() => ProcedureTemplateFunctions.GetSequence("[]", "step.inputs"));
        Assert.ThrowsExactly<ArgumentException>(() => ProcedureTemplateFunctions.GetText(true, "input.label"));
        Assert.ThrowsExactly<ArgumentException>(() => ProcedureTemplateFunctions.GetSingleLine("first\nsecond", "title"));
    }

    /// <summary>Encodes directive values with JSON escapes and validates nonempty steps.</summary>
    [TestMethod]
    public void Helpers_EncodeDirectiveStringsAndValidateSteps()
    {
        string encoded = ProcedureTemplateFunctions.JsonString("a\"b\\c\n", "input.label");
        Assert.AreEqual("a\\u0022b\\\\c\\n", encoded);
        Assert.IsTrue(ProcedureTemplateFunctions.ValidateStep("", "", new object[] { "input" }, "step"));
        Assert.ThrowsExactly<ArgumentException>(() =>
            ProcedureTemplateFunctions.ValidateStep("", "", Array.Empty<object>(), "step"));
    }

    /// <summary>Exposes only the explicitly registered helpers through the expression engine.</summary>
    [TestMethod]
    public void ExpressionParser_ProcedureTemplateHelpers_AreCallable()
    {
        var data = new Dictionary<string, object?> { ["mapping"] = new Dictionary<string, object?> { ["label"] = "A\"B" } };
        var expression = new RDocs.Dynamic.ExpressionParser("ProcedureTemplate.JsonString(mapping[\"label\"], \"label\")", data).Parse(typeof(string));
        string result = (string)System.Linq.Expressions.Expression.Lambda<Func<object>>(
            System.Linq.Expressions.Expression.Convert(expression, typeof(object))).Compile()()!;
        Assert.AreEqual("A\\u0022B", result);
    }
}
