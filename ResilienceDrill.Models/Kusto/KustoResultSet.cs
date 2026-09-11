using System;
using System.Collections.Generic;
using System.Text.Json;

namespace ResilienceDrill.Models.Kusto
{
    /// <summary>
    /// Reader for the native Kusto "v1" result shape:
    /// <c>{ "TableName": "...", "Columns": [{ "ColumnName": "...", "DataType": "..." }], "Rows": [[v1, v2, ...]] }</c>
    /// Values are positional, so this type resolves them by column name and exposes
    /// typed accessors that tolerate nulls and type drift.
    /// </summary>
    public sealed class KustoResultSet
    {
        private readonly Dictionary<string, int> _columnIndex;
        private readonly List<JsonElement[]> _rows;

        private KustoResultSet(Dictionary<string, int> columnIndex, List<JsonElement[]> rows)
        {
            _columnIndex = columnIndex;
            _rows = rows;
        }

        /// <summary>Number of rows in the result set.</summary>
        public int RowCount => _rows.Count;

        /// <summary>Rows, each addressable by column name via <see cref="KustoRow"/>.</summary>
        public IEnumerable<KustoRow> Rows
        {
            get
            {
                foreach (var row in _rows)
                {
                    yield return new KustoRow(_columnIndex, row);
                }
            }
        }

        /// <summary>Returns whether the result set declares the given column.</summary>
        public bool HasColumn(string name) => _columnIndex.ContainsKey(name);

        /// <summary>
        /// Parses a Kusto v1 JSON payload. Accepts either the full response object or
        /// a bare array of row objects, the latter being what some export tools emit.
        /// </summary>
        /// <exception cref="FormatException">The payload is not a recognized shape.</exception>
        public static KustoResultSet Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                throw new FormatException("Kusto payload is empty.");
            }

            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;

            return root.ValueKind switch
            {
                JsonValueKind.Object => ParseTable(root),
                JsonValueKind.Array => ParseObjectArray(root),
                _ => throw new FormatException(
                    $"Unsupported Kusto payload root kind '{root.ValueKind}'.")
            };
        }

        private static KustoResultSet ParseTable(JsonElement root)
        {
            // Some exports nest the table under a "Tables" array; unwrap it.
            if (!root.TryGetProperty("Columns", out _) &&
                root.TryGetProperty("Tables", out var tables) &&
                tables.ValueKind == JsonValueKind.Array &&
                tables.GetArrayLength() > 0)
            {
                root = tables[0];
            }

            if (!root.TryGetProperty("Columns", out var columns) ||
                columns.ValueKind != JsonValueKind.Array)
            {
                throw new FormatException("Kusto payload is missing a 'Columns' array.");
            }

            var columnIndex = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var ordinal = 0;
            foreach (var column in columns.EnumerateArray())
            {
                var name = column.TryGetProperty("ColumnName", out var columnName)
                    ? columnName.GetString()
                    : null;

                if (!string.IsNullOrEmpty(name))
                {
                    columnIndex[name!] = ordinal;
                }

                ordinal++;
            }

            var rows = new List<JsonElement[]>();
            if (root.TryGetProperty("Rows", out var rowsElement) &&
                rowsElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var row in rowsElement.EnumerateArray())
                {
                    if (row.ValueKind != JsonValueKind.Array)
                    {
                        continue;
                    }

                    var values = new JsonElement[ordinal];
                    var i = 0;
                    foreach (var value in row.EnumerateArray())
                    {
                        if (i >= values.Length)
                        {
                            break;
                        }

                        values[i++] = value.Clone();
                    }

                    rows.Add(values);
                }
            }

            return new KustoResultSet(columnIndex, rows);
        }

        private static KustoResultSet ParseObjectArray(JsonElement root)
        {
            var columnIndex = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var rows = new List<JsonElement[]>();
            var buffers = new List<Dictionary<int, JsonElement>>();

            foreach (var item in root.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                var buffer = new Dictionary<int, JsonElement>();
                foreach (var property in item.EnumerateObject())
                {
                    if (!columnIndex.TryGetValue(property.Name, out var index))
                    {
                        index = columnIndex.Count;
                        columnIndex[property.Name] = index;
                    }

                    buffer[index] = property.Value.Clone();
                }

                buffers.Add(buffer);
            }

            foreach (var buffer in buffers)
            {
                var values = new JsonElement[columnIndex.Count];
                foreach (var pair in buffer)
                {
                    values[pair.Key] = pair.Value;
                }

                rows.Add(values);
            }

            return new KustoResultSet(columnIndex, rows);
        }
    }

    /// <summary>
    /// A single Kusto result row, addressable by column name with tolerant typed
    /// accessors. Unknown columns and null values yield defaults rather than throwing.
    /// </summary>
    public readonly struct KustoRow
    {
        private readonly Dictionary<string, int> _columnIndex;
        private readonly JsonElement[] _values;

        internal KustoRow(Dictionary<string, int> columnIndex, JsonElement[] values)
        {
            _columnIndex = columnIndex;
            _values = values;
        }

        /// <summary>
        /// Gets the raw element for a column, or null when the column is absent or
        /// the value is JSON null.
        /// </summary>
        public JsonElement? Element(string column)
        {
            if (!_columnIndex.TryGetValue(column, out var index) ||
                index >= _values.Length)
            {
                return null;
            }

            var value = _values[index];
            return value.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null
                ? null
                : value;
        }

        /// <summary>Reads a column as a string, returning empty when absent or null.</summary>
        public string String(string column)
        {
            var element = Element(column);
            if (element is null)
            {
                return string.Empty;
            }

            return element.Value.ValueKind == JsonValueKind.String
                ? element.Value.GetString() ?? string.Empty
                : element.Value.GetRawText();
        }

        /// <summary>Reads a column as an int, returning zero when absent or unparsable.</summary>
        public int Int(string column) => (int)Long(column);

        /// <summary>Reads a column as a long, returning zero when absent or unparsable.</summary>
        public long Long(string column)
        {
            var element = Element(column);
            if (element is null)
            {
                return 0;
            }

            return element.Value.ValueKind switch
            {
                JsonValueKind.Number when element.Value.TryGetInt64(out var number) => number,
                JsonValueKind.Number when element.Value.TryGetDouble(out var real) => (long)real,
                JsonValueKind.String when long.TryParse(element.Value.GetString(), out var parsed) => parsed,
                JsonValueKind.True => 1,
                JsonValueKind.False => 0,
                _ => 0
            };
        }

        /// <summary>Reads a column as a bool, returning false when absent or unparsable.</summary>
        public bool Bool(string column) => NullableBool(column) ?? false;

        /// <summary>
        /// Reads a column as a nullable bool. Returns null when the column is absent
        /// or the value is JSON null, which the catalog uses to mean "no expectation set".
        /// </summary>
        public bool? NullableBool(string column)
        {
            var element = Element(column);
            if (element is null)
            {
                return null;
            }

            return element.Value.ValueKind switch
            {
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                JsonValueKind.Number => element.Value.TryGetDouble(out var number) && number != 0,
                JsonValueKind.String when bool.TryParse(element.Value.GetString(), out var parsed) => parsed,
                _ => null
            };
        }

        /// <summary>Reads a column as a nullable UTC timestamp.</summary>
        public DateTime? DateTime(string column)
        {
            var element = Element(column);
            if (element is null)
            {
                return null;
            }

            if (element.Value.ValueKind == JsonValueKind.String &&
                System.DateTime.TryParse(
                    element.Value.GetString(),
                    System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.AdjustToUniversal |
                    System.Globalization.DateTimeStyles.AssumeUniversal,
                    out var parsed))
            {
                return parsed;
            }

            return null;
        }

        /// <summary>
        /// Reads a column holding a dynamic array of property bags, such as the
        /// partition <c>Replicas</c> column. Tolerates the value being a JSON string
        /// containing escaped JSON, which some export paths produce.
        /// </summary>
        public IReadOnlyList<JsonElement> Bags(string column)
        {
            var element = Element(column);
            if (element is null)
            {
                return Array.Empty<JsonElement>();
            }

            var value = element.Value;

            if (value.ValueKind == JsonValueKind.String)
            {
                var text = value.GetString();
                if (string.IsNullOrWhiteSpace(text))
                {
                    return Array.Empty<JsonElement>();
                }

                try
                {
                    using var nested = JsonDocument.Parse(text!);
                    return CollectArray(nested.RootElement);
                }
                catch (JsonException)
                {
                    return Array.Empty<JsonElement>();
                }
            }

            return CollectArray(value);
        }

        private static IReadOnlyList<JsonElement> CollectArray(JsonElement element)
        {
            if (element.ValueKind != JsonValueKind.Array)
            {
                return Array.Empty<JsonElement>();
            }

            var items = new List<JsonElement>(element.GetArrayLength());
            foreach (var item in element.EnumerateArray())
            {
                items.Add(item.Clone());
            }

            return items;
        }
    }

    /// <summary>
    /// Tolerant accessors for the property bags nested inside a dynamic column.
    /// </summary>
    public static class KustoBagExtensions
    {
        /// <summary>Reads a bag property as a string, returning empty when absent or null.</summary>
        public static string BagString(this JsonElement bag, string property)
        {
            if (bag.ValueKind != JsonValueKind.Object ||
                !bag.TryGetProperty(property, out var value) ||
                value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
            {
                return string.Empty;
            }

            return value.ValueKind == JsonValueKind.String
                ? value.GetString() ?? string.Empty
                : value.GetRawText();
        }
    }
}
