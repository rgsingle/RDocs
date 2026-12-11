using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace RDocs.Dynamic
{
    /// <summary>Exposes pure, narrowly scoped helpers to reusable RDoc procedure templates.</summary>
    public static class ProcedureTemplateFunctions
    {
        /// <summary>Validates that a value is a mapping with only allowed keys and all required keys.</summary>
        public static bool ValidateMap(object? value, string allowedKeys, string requiredKeys, string path)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(path);
            IReadOnlyDictionary<string, object?> mapping = GetMapping(value, path);
            var allowed = SplitKeys(allowedKeys);
            var required = SplitKeys(requiredKeys);
            foreach (string key in mapping.Keys)
                if (!allowed.Contains(key, StringComparer.Ordinal))
                    throw new ArgumentException($"{path} contains unknown key '{key}'.");
            foreach (string key in required)
                if (!mapping.ContainsKey(key))
                    throw new ArgumentException($"{path} requires key '{key}'.");
            return true;
        }

        /// <summary>Checks whether a case-sensitive key exists in a string-keyed mapping.</summary>
        public static bool HasKey(object? value, string key)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(key);
            return GetMapping(value, "mapping").ContainsKey(key);
        }

        /// <summary>Returns a string-valued YAML field or reports its schema path.</summary>
        public static string GetText(object? value, string path)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(path);
            return value as string ?? throw new ArgumentException($"{path} must be a YAML string.");
        }

        /// <summary>Returns a single-line YAML string suitable for a procedure title.</summary>
        public static string GetSingleLine(object? value, string path)
        {
            string text = GetText(value, path);
            if (text.IndexOfAny(new[] { '\r', '\n' }) >= 0)
                throw new ArgumentException($"{path} must be a single line.");
            return text;
        }

        /// <summary>Returns an actual YAML boolean as directive-compatible lowercase text.</summary>
        public static string GetBooleanText(object? value, string path)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(path);
            return value is bool boolean
                ? boolean ? "true" : "false"
                : throw new ArgumentException($"{path} must be a YAML boolean.");
        }

        /// <summary>Returns a YAML sequence and rejects strings, mappings and null values.</summary>
        public static IEnumerable GetSequence(object? value, string path)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(path);
            if (value is IEnumerable sequence && value is not string && value is not IDictionary &&
                value is not IReadOnlyDictionary<string, object?>)
                return sequence;
            throw new ArgumentException($"{path} must be a YAML sequence.");
        }

        /// <summary>Returns a safe JSON string-body encoding for one procedure directive value.</summary>
        public static string JsonString(object? value, string path)
        {
            string text = GetText(value, path);
            string encoded = JsonSerializer.Serialize(text);
            return encoded.Substring(1, encoded.Length - 2);
        }

        /// <summary>Validates one step's nonempty title, body, or input sequence.</summary>
        public static bool ValidateStep(string title, string body, IEnumerable inputs, string path)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(path);
            if (string.IsNullOrWhiteSpace(title) && string.IsNullOrWhiteSpace(body) && !inputs.Cast<object?>().Any())
                throw new ArgumentException($"{path} must have a title, non-empty body, or at least one input.");
            return true;
        }

        /// <summary>Gets a mapping using only built-in dictionary implementations.</summary>
        private static IReadOnlyDictionary<string, object?> GetMapping(object? value, string path)
        {
            if (value is IReadOnlyDictionary<string, object?> readOnly) return readOnly;
            if (value is IDictionary<string, object?> generic)
                return new Dictionary<string, object?>(generic, StringComparer.Ordinal);
            if (value is IDictionary dictionary)
            {
                var result = new Dictionary<string, object?>(StringComparer.Ordinal);
                foreach (DictionaryEntry entry in dictionary)
                {
                    if (entry.Key is not string key)
                        throw new ArgumentException($"{path} must use string keys.");
                    result.Add(key, entry.Value);
                }
                return result;
            }
            throw new ArgumentException($"{path} must be a YAML mapping.");
        }

        /// <summary>Splits a fixed comma-delimited key list into exact case-sensitive names.</summary>
        private static string[] SplitKeys(string keys) =>
            string.IsNullOrEmpty(keys) ? Array.Empty<string>() : keys.Split(',');
    }
}
