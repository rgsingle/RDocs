using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace RDocs.Core.Parsing.Markdown
{
    /// <summary>Identifies a supported procedure input control.</summary>
    public enum ProcedureInputType
    {
        /// <summary>A checkbox that passes when checked.</summary>
        Checkbox,
        /// <summary>A finite number validated by a boolean expression.</summary>
        Number,
        /// <summary>A string validated by regular-expression conditions.</summary>
        String,
        /// <summary>A local text file validated by regular-expression conditions.</summary>
        File
    }

    /// <summary>Represents one validated, source-located procedure input directive.</summary>
    public sealed class MarkdownProcedureInputNode : MarkdownNode
    {
        /// <summary>Gets the input's control type.</summary>
        public ProcedureInputType InputType { get; }
        /// <summary>Gets the optional logical name supplied by the author.</summary>
        public string? Name { get; }
        /// <summary>Gets the human-readable accessible label.</summary>
        public string Label { get; }
        /// <summary>Gets whether this input must pass before moving to the next step.</summary>
        public bool Required { get; }
        /// <summary>Gets the compiled numeric expression JSON, when this is a numeric input.</summary>
        public string? NumericRuleJson { get; }
        /// <summary>Gets the optional regular-expression pass rule.</summary>
        public string? PassPattern { get; }
        /// <summary>Gets the optional regular-expression fail rule.</summary>
        public string? FailPattern { get; }
        /// <summary>Gets the ECMAScript regular-expression flags.</summary>
        public string RegexFlags { get; }
        /// <summary>Gets spans for explicitly supplied directive attributes.</summary>
        public IReadOnlyDictionary<string, MarkdownSpan> AttributeSpans { get; }

        /// <summary>Creates an immutable validated procedure input node.</summary>
        internal MarkdownProcedureInputNode(
            MarkdownSpan span,
            ProcedureInputType inputType,
            string? name,
            string label,
            bool required,
            string? numericRuleJson,
            string? passPattern,
            string? failPattern,
            string regexFlags,
            IDictionary<string, MarkdownSpan> attributeSpans)
            : base(MarkdownKind.ProcedureInput, span)
        {
            InputType = inputType;
            Name = name;
            Label = label;
            Required = required;
            NumericRuleJson = numericRuleJson;
            PassPattern = passPattern;
            FailPattern = failPattern;
            RegexFlags = regexFlags;
            AttributeSpans = new ReadOnlyDictionary<string, MarkdownSpan>(
                new Dictionary<string, MarkdownSpan>(attributeSpans, StringComparer.Ordinal));
        }
    }
}
