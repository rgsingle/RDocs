using RDocs.Core;
using RDocs.Core.Parsing.Yaml;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;

namespace RDocs.Tests.Core;

/// <summary>
/// Verifies the supported YAML data subset through parsed documents.
/// </summary>
[TestClass]
public sealed class RDocYamlDeserializerTests
{
    /// <summary>
    /// Verifies mappings, sequences, comments, strings, and block scalars.
    /// </summary>
    [TestMethod]
    public void Load_CompleteYaml_DeserializesStructuredValues()
    {
        var document = new RDocDocument(Fixture("complete.rdoc"));
        var person = (Dictionary<string, object?>)document.Header.Data["person"]!;
        var tags = (List<object?>)person["tags"]!;

        Assert.AreEqual("It's RDocs", document.Header.Data["name"]);
        Assert.AreEqual("C:\\Windows\\System32", document.Header.Data["path"]);
        Assert.AreEqual(42, person["age"]);
        CollectionAssert.AreEqual(new object?[] { "parser", "yaml" }, tags.ToArray());
        Assert.AreEqual("Roses are red\nViolets are blue\n", document.Header.Data["poem"]);
        Assert.AreEqual("A long paragraph split across lines\n", document.Header.Data["description"]);
    }

    /// <summary>
    /// Verifies boolean, null, integer, floating-point, and radix scalar conversion.
    /// </summary>
    [TestMethod]
    public void Load_CompleteYaml_ConvertsScalars()
    {
        var document = new RDocDocument(Fixture("complete.rdoc"));

        Assert.AreEqual(true, document.Header.Data["enabled"]);
        Assert.AreEqual(false, document.Header.Data["disabled"]);
        Assert.IsNull(document.Header.Data["nil"]);
        Assert.IsNull(document.Header.Data["tilde"]);
        Assert.IsNull(document.Header.Data["missing"]);
        Assert.AreEqual(19.99d, document.Header.Data["price"]);
        Assert.AreEqual(6.022e23d, document.Header.Data["scientific"]);
        Assert.AreEqual(26, document.Header.Data["hex"]);
        Assert.AreEqual(10, document.Header.Data["octal"]);
        Assert.AreEqual(10, document.Header.Data["binary"]);
    }

    /// <summary>Parses empty flow sequences without confusing quoted strings with collections.</summary>
    [TestMethod]
    public void Deserialize_EmptySequences_PreserveQuotedStrings()
    {
        var result = new SimpleYamlDeserializer("inputs: []\nspaced: [ ]\nquoted: '[]'\nTemplate: ordinary\n",
            "empty-sequences.rdoc").Deserialize();
        Assert.IsEmpty((List<object?>)result.Data["inputs"]!);
        Assert.IsEmpty((List<object?>)result.Data["spaced"]!);
        Assert.AreEqual("[]", result.Data["quoted"]);
        Assert.AreEqual("ordinary", result.Data["Template"]);
    }

    /// <summary>
    /// Verifies timestamp conversion with and without an explicit offset.
    /// </summary>
    [TestMethod]
    public void Load_CompleteYaml_ConvertsTimestamps()
    {
        var document = new RDocDocument(Fixture("complete.rdoc"));

        var created = (DateTime)document.Header.Data["created"]!;
        var when = (DateTimeOffset)document.Header.Data["occurred"]!;
        Assert.AreEqual(new DateTime(2025, 1, 2, 3, 4, 5, DateTimeKind.Unspecified), created);
        Assert.AreEqual(TimeSpan.FromHours(5.5), when.Offset);
        Assert.AreEqual(new DateTimeOffset(2025, 1, 2, 3, 4, 5, TimeSpan.FromHours(5.5)), when);
    }

    /// <summary>
    /// Verifies that duplicate mapping keys are source-located errors.
    /// </summary>
    [TestMethod]
    public void Load_DuplicateKey_ThrowsDocumentParseException()
    {
        var path = Fixture("duplicate.rdoc");

        var exception = Assert.ThrowsExactly<DocumentParseException>(() => new RDocDocument(path));

        Assert.IsNotNull(exception.Location);
        Assert.AreEqual(2, exception.Location.Value.Line);
        StringAssert.Contains(exception.Message, "Duplicate YAML mapping key");
    }

    /// <summary>
    /// Verifies that malformed indentation is rejected as YAML.
    /// </summary>
    [TestMethod]
    public void Load_MalformedYaml_ThrowsDocumentParseException()
    {
        var exception = Assert.ThrowsExactly<DocumentParseException>(() => new RDocDocument(Fixture("malformed.rdoc")));

        Assert.IsNotNull(exception.Location);
        Assert.AreEqual(3, exception.Location.Value.Line);
    }

    /// <summary>
    /// Verifies YAML data and generic directives are returned separately.
    /// </summary>
    [TestMethod]
    public void Deserialize_Directives_AreSeparatedFromData()
    {
        var result = new SimpleYamlDeserializer(
            "\uFEFFname: RDocs\n%CONFIG:\n  - shared.rdoc\nitems:\n  - parser\n",
            "metadata.rdoc").Deserialize();

        Assert.HasCount(2, result.Data);
        Assert.IsFalse(result.Data.ContainsKey("%CONFIG"));
        Assert.HasCount(1, result.Directives);
        Assert.AreEqual("%CONFIG", result.Directives[0].Name);
        Assert.AreEqual("shared.rdoc", ((List<object?>)result.Directives[0].Value!)[0]);
        Assert.AreEqual(2, result.Directives[0].Location.Line);
        Assert.AreEqual(3, result.Directives[0].ItemLocations[0].Line);
        Assert.AreEqual(5, result.Directives[0].ItemLocations[0].Column);
        Assert.AreEqual("parser", ((List<object?>)result.Data["items"]!)[0]);
    }

    /// <summary>
    /// Verifies registered types are reserved at the root but allowed as nested keys.
    /// </summary>
    [TestMethod]
    public void Deserialize_RegisteredTypeNames_RejectsOnlyRootKeys()
    {
        const string names = "bool char string sbyte byte short ushort int uint long ulong float double decimal DateTime TimeSpan Guid Math Convert Uri ProcedureTemplate";
        foreach (var name in names.Split(' '))
        {
            var error = Assert.ThrowsExactly<DocumentParseException>(
                () => new SimpleYamlDeserializer($"'{name}': 1\n", "types.rdoc").Deserialize(), name);
            StringAssert.Contains(error.Message, $"'{name}'");
            Assert.AreEqual(0, error.Location?.Offset, name);
            var nested = new SimpleYamlDeserializer($"container:\n  '{name}': 1\n", "types.rdoc").Deserialize();
            Assert.AreEqual(1, ((Dictionary<string, object?>)nested.Data["container"]!)[name], name);
        }

        var valid = new SimpleYamlDeserializer("math: 1\n'True': 2\ncontainer:\n  'true': nested\n", "case.rdoc").Deserialize();
        Assert.AreEqual("nested", ((Dictionary<string, object?>)valid.Data["container"]!)["true"]);
        Assert.AreEqual(1, valid.Data["math"]);
        Assert.AreEqual(2, valid.Data["True"]);
    }

    /// <summary>
    /// Verifies YAML results own a read-only top-level data snapshot.
    /// </summary>
    [TestMethod]
    public void Deserialize_Data_IsReadOnlyTopLevelSnapshot()
    {
        var input = new Dictionary<string, object?>
        {
            ["name"] = "RDocs",
        };
        var result = new YamlDeserializationResult(input, []);

        input["name"] = "Changed";

        Assert.AreEqual("RDocs", result.Data["name"]);
        Assert.IsInstanceOfType<ReadOnlyDictionary<string, object?>>(result.Data);
    }

    /// <summary>
    /// Verifies a leading character remains part of a YAML key.
    /// </summary>
    [TestMethod]
    public void Deserialize_LeadingCharacter_IsPartOfKey()
    {
        var result = new SimpleYamlDeserializer("\uFEFFname: first\nname: second\n", "source.rdoc").Deserialize();
        Assert.AreEqual("first", result.Data["\uFEFFname"]);
        Assert.AreEqual("second", result.Data["name"]);
    }

    /// <summary>
    /// Verifies repeated generic directives retain their values and source positions.
    /// </summary>
    [TestMethod]
    public void Deserialize_RepeatedDirectives_PreservesEveryOccurrenceInSourceOrder()
    {
        var result = Deserialize(
            "%OTHER: 42\n%CONFIG:\n  - first.rdoc\n%CONFIG:\n  - second.rdoc\n");

        CollectionAssert.AreEqual(
            new[] { "%OTHER", "%CONFIG", "%CONFIG" },
            result.Directives.Select(item => item.Name).ToArray());
        Assert.AreEqual(42, result.Directives[0].Value);
        Assert.AreEqual("first.rdoc", ((List<object?>)result.Directives[1].Value!)[0]);
        Assert.AreEqual("second.rdoc", ((List<object?>)result.Directives[2].Value!)[0]);
        CollectionAssert.AreEqual(
            new[] { 1, 2, 4 },
            result.Directives.Select(item => item.Location.Line).ToArray());
        Assert.AreEqual(3, result.Directives[1].ItemLocations[0].Line);
        Assert.AreEqual(5, result.Directives[2].ItemLocations[0].Line);
    }

    /// <summary>
    /// Verifies generic directive values are parsed without application-specific validation.
    /// </summary>
    [TestMethod]
    [DataRow("%CONFIG: shared.rdoc\n")]
    [DataRow("%CONFIG:\n  source: shared.rdoc\n")]
    [DataRow("%CONFIG:\n  - 42\n")]
    [DataRow("%CONFIG:\n  - \"  \"\n")]
    [DataRow("%CONFIG:\n")]
    [DataRow("%CONFIG:\n  - first.rdoc\n%CONFIG:\n")]
    public void Deserialize_DirectiveValues_AreNotInterpreted(string yaml)
    {
        Assert.IsNotEmpty(Deserialize(yaml).Directives);
    }

    /// <summary>
    /// Verifies arbitrary directives support mapping values and nested data remains ordinary data.
    /// </summary>
    [TestMethod]
    public void Deserialize_GenericDirective_PreservesMappingValue()
    {
        var result = Deserialize("%CONFIG:\n  enabled: true\nnested:\n  %OTHER: value\n");

        Assert.AreEqual(true, ((Dictionary<string, object?>)result.Directives[0].Value!)["enabled"]);
        Assert.AreEqual("value", ((Dictionary<string, object?>)result.Data["nested"]!)["%OTHER"]);
    }

    /// <summary>
    /// Verifies directives retain their own sequence location snapshot.
    /// </summary>
    [TestMethod]
    public void Directive_ItemLocations_AreReadOnlySnapshot()
    {
        var key = new SourceLocation("source.rdoc", 0, 1, 1);
        var item = new SourceLocation("source.rdoc", 15, 2, 5);
        var locations = new List<SourceLocation> { item };
        var directive = new YamlDirective("%CONFIG", "value", key, item, locations);

        locations.Clear();

        Assert.AreEqual("%CONFIG", directive.Name);
        Assert.AreEqual("value", directive.Value);
        Assert.AreEqual(key, directive.Location);
        Assert.AreEqual(item, directive.ValueLocation);
        Assert.AreEqual(item, directive.ItemLocations[0]);
        Assert.IsInstanceOfType<ReadOnlyCollection<SourceLocation>>(directive.ItemLocations);
    }

    /// <summary>
    /// Verifies plain comments and quoted comment markers are distinguished.
    /// </summary>
    [TestMethod]
    public void Deserialize_CommentsAndQuotes_PreservesQuotedText()
    {
        var result = Deserialize(
            "plain: value # ignored\nsingle: 'It''s # data' # ignored\nquoted: \"hash # and \\\"quote\\\"\"\n");

        Assert.AreEqual("value", result.Data["plain"]);
        Assert.AreEqual("It's # data", result.Data["single"]);
        Assert.AreEqual("hash # and \"quote\"", result.Data["quoted"]);
    }

    /// <summary>
    /// Verifies quote delimiters are recognized according to the parity of preceding backslashes.
    /// </summary>
    [TestMethod]
    public void Deserialize_QuotedComments_UsesEscapeParity()
    {
        var result = Deserialize(
            "even: \"trailing\\\\\" # ignored\nodd: \"escaped\\\" # still quoted\" # ignored\n");

        Assert.AreEqual("trailing\\", result.Data["even"]);
        Assert.AreEqual("escaped\" # still quoted", result.Data["odd"]);
    }

    /// <summary>
    /// Verifies malformed quotes fail at their source location.
    /// </summary>
    [TestMethod]
    [DataRow("entry: 'unterminated\n", "Unterminated single-quoted")]
    [DataRow("entry: 'closed' trailing\n", "must end")]
    [DataRow("entry: \"unterminated\n", "Unterminated double-quoted")]
    [DataRow("entry: \"closed\" trailing\n", "Unexpected text")]
    public void Deserialize_InvalidQuote_ThrowsLocatedDocumentParseException(string yaml, string message)
    {
        var exception = Assert.ThrowsExactly<DocumentParseException>(() => Deserialize(yaml));

        Assert.AreEqual(1, exception.Location?.Line);
        Assert.AreEqual(8, exception.Location?.Column);
        StringAssert.Contains(exception.Message, message);
    }

    /// <summary>
    /// Verifies indentation tabs are rejected as located YAML syntax errors.
    /// </summary>
    [TestMethod]
    [DataRow("root:\n\tchild: value\n", 2, 1)]
    [DataRow("root:\n \tchild: value\n", 2, 2)]
    public void Deserialize_TabIndentation_ThrowsLocatedDocumentParseException(string yaml, int line, int column)
    {
        var exception = Assert.ThrowsExactly<DocumentParseException>(() => Deserialize(yaml));

        Assert.AreEqual(line, exception.Location?.Line);
        Assert.AreEqual(column, exception.Location?.Column);
        StringAssert.Contains(exception.Message, "Tabs are not supported");
    }

    /// <summary>
    /// Verifies literal and folded block scalar chomping produces documented line endings.
    /// </summary>
    [TestMethod]
    [DataRow("|-", "one\ntwo")]
    [DataRow("|", "one\ntwo\n")]
    [DataRow("|+", "one\ntwo\n")]
    [DataRow(">-", "one two")]
    [DataRow(">", "one two\n")]
    [DataRow(">+", "one two\n")]
    public void Deserialize_BlockScalarChomping_ReturnsExpectedNewlines(string indicator, string expected)
    {
        var result = Deserialize($"entry: {indicator}\n  one\n  two\n");

        Assert.AreEqual(expected, result.Data["entry"]);
    }

    /// <summary>
    /// Verifies folded scalars preserve blank-line counts and supported chomping modes.
    /// </summary>
    [TestMethod]
    public void Deserialize_BlockScalars_PreservesFoldingAndChomping()
    {
        var result = Deserialize(
            "literal: |\n  one\n  two\n\n\n" +
            "folded: >\n  one\n  two\n\n  four\n\n\n" +
            "stripped: >-\n  one\n\n\n" +
            "kept: |+\n  one\n\n\n");

        Assert.AreEqual("one\ntwo\n", result.Data["literal"]);
        Assert.AreEqual("one two\n\nfour\n", result.Data["folded"]);
        Assert.AreEqual("one", result.Data["stripped"]);
        Assert.AreEqual("one\n\n\n", result.Data["kept"]);
    }

    /// <summary>
    /// Verifies block scalar chomping does not invent a line break absent from the source.
    /// </summary>
    [TestMethod]
    public void Deserialize_BlockScalarWithoutFinalLineBreak_DoesNotInventOne()
    {
        var result = Deserialize("clipped: |\n  one\nkept: |+\n  two");

        Assert.AreEqual("one\n", result.Data["clipped"]);
        Assert.AreEqual("two", result.Data["kept"]);
    }

    /// <summary>
    /// Verifies eight-digit escapes decode Unicode scalars and reject invalid scalar values.
    /// </summary>
    [TestMethod]
    public void Deserialize_UnicodeScalarEscape_DecodesSupplementaryCharacters()
    {
        var result = Deserialize("face: \"\\U0001F600\"\nmaximum: \"\\U0010FFFF\"\n");

        Assert.AreEqual(char.ConvertFromUtf32(0x1F600), result.Data["face"]);
        Assert.AreEqual(char.ConvertFromUtf32(0x10FFFF), result.Data["maximum"]);
    }

    /// <summary>
    /// Verifies eight-digit escapes reject values outside the Unicode scalar range.
    /// </summary>
    [TestMethod]
    [DataRow("\\U00110000")]
    [DataRow("\\U0000D800")]
    [DataRow("\\U0000DFFF")]
    public void Deserialize_InvalidUnicodeScalarEscape_ThrowsLocatedParseException(string escape)
    {
        var exception = Assert.ThrowsExactly<DocumentParseException>(
            () => Deserialize($"entry: \"{escape}\"\n"));

        Assert.AreEqual(1, exception.Location?.Line);
        StringAssert.Contains(exception.Message, "Unicode scalar");
    }

    /// <summary>
    /// Verifies a block scalar dedents consistently after optional blank lines.
    /// </summary>
    [TestMethod]
    public void Deserialize_BlockScalarInconsistentIndentation_ThrowsDocumentParseException()
    {
        var exception = Assert.ThrowsExactly<DocumentParseException>(
            () => Deserialize("entry: |\n  first\n\n line\n"));

        Assert.AreEqual(4, exception.Location?.Line);
        Assert.AreEqual(2, exception.Location?.Column);
        StringAssert.Contains(exception.Message, "inconsistent indentation");
    }

    /// <summary>
    /// Verifies invalid and overflowing YAML numbers are diagnosed instead of silently stringified.
    /// </summary>
    [TestMethod]
    [DataRow("0xNOPE")]
    [DataRow("0b102")]
    [DataRow("9223372036854775808")]
    [DataRow("1e309")]
    [DataRow("1.2.3")]
    public void Deserialize_InvalidOrOverflowNumber_ThrowsDocumentParseException(string value)
    {
        var exception = Assert.ThrowsExactly<DocumentParseException>(
            () => Deserialize($"entry: {value}\n"));

        Assert.AreEqual(1, exception.Location?.Line);
        StringAssert.Contains(exception.Message, "number");
    }

    /// <summary>
    /// Verifies timestamp-shaped invalid values report their original line and column.
    /// </summary>
    [TestMethod]
    [DataRow("2025-13-01")]
    [DataRow("2025-02-30T10:00:00")]
    [DataRow("2025-01-01T10:00:00+19:00")]
    public void Deserialize_InvalidTimestamp_ThrowsLocatedDocumentParseException(string timestamp)
    {
        var exception = Assert.ThrowsExactly<DocumentParseException>(
            () => Deserialize($"date: {timestamp}\n"));

        Assert.AreEqual(1, exception.Location?.Line);
        Assert.AreEqual(7, exception.Location?.Column);
        StringAssert.Contains(exception.Message, "timestamp");
    }

    /// <summary>
    /// Verifies YAML input is restricted to one root mapping with no trailing content.
    /// </summary>
    [TestMethod]
    [DataRow("")]
    [DataRow("- one\n- two\n")]
    [DataRow("scalar\n")]
    [DataRow("name: valid\ntrailing\n")]
    public void Deserialize_InvalidRootOrExtraContent_ThrowsDocumentParseException(string yaml)
    {
        Assert.ThrowsExactly<DocumentParseException>(() => Deserialize(yaml));
    }

    /// <summary>
    /// Verifies CRLF and leading characters retain original diagnostic coordinates.
    /// </summary>
    [TestMethod]
    public void Deserialize_CrLfLeadingCharacterError_PreservesSourceLocation()
    {
        var exception = Assert.ThrowsExactly<DocumentParseException>(
            () => Deserialize("\uFEFFname: first\r\n\uFEFFname: second\r\n"));

        Assert.AreEqual(2, exception.Location?.Line);
        Assert.AreEqual(1, exception.Location?.Column);
        Assert.AreEqual("name: first\r\n".Length + 1, exception.Location?.Offset);
    }

    /// <summary>
    /// Deserializes inline YAML using a stable source name.
    /// </summary>
    private static YamlDeserializationResult Deserialize(string yaml) =>
        new SimpleYamlDeserializer(yaml, "inline.rdoc").Deserialize();

    /// <summary>
    /// Gets a copied YAML fixture path.
    /// </summary>
    private static string Fixture(
        string fileName
    ) => Path.Combine(AppContext.BaseDirectory, "Fixtures", "Yaml", fileName);
}
