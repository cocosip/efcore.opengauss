#pragma warning disable EF1001 // Design-time provider seam; IOperationReporter is the public design-time reporting contract.
using System.Data;
using System.Data.Common;
using System.Globalization;
using Microsoft.EntityFrameworkCore.Design.Internal;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Scaffolding;
using Microsoft.EntityFrameworkCore.Scaffolding.Metadata;
using Microsoft.EntityFrameworkCore.Storage;
using OpenGaussConnector;

namespace OpenGauss.EntityFrameworkCore.Design
{
    internal sealed class OpenGaussDatabaseModelFactory : DatabaseModelFactory
    {
        private const string UserSchemaFilter = """
            n.nspname NOT IN ('pg_catalog', 'information_schema', 'coverage', 'db4ai',
                'snapshot', 'blockchain', 'sqladvisor', 'pkg_service', 'sys',
                'performance_schema', 'mysql')
            AND n.nspname NOT LIKE 'dbe_%'
            AND n.nspname NOT LIKE 'pg_toast%'
            AND n.nspname NOT LIKE 'pg_temp_%'
            AND n.nspname NOT LIKE 'pg_toast_temp_%'
            """;

        private readonly IOperationReporter _reporter;
        private readonly IRelationalTypeMappingSource _typeMappingSource;

        public OpenGaussDatabaseModelFactory(
            IOperationReporter reporter,
            IRelationalTypeMappingSource typeMappingSource)
        {
            _reporter = reporter;
            _typeMappingSource = typeMappingSource;
        }

        public override DatabaseModel Create(string connectionString, DatabaseModelFactoryOptions options)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
            ArgumentNullException.ThrowIfNull(options);
            using var connection = new OpenGaussConnection(connectionString);
            return Create(connection, options);
        }

        public override DatabaseModel Create(DbConnection connection, DatabaseModelFactoryOptions options)
        {
            ArgumentNullException.ThrowIfNull(connection);
            ArgumentNullException.ThrowIfNull(options);
            if (connection is not OpenGaussConnection openGaussConnection)
            {
                throw new ArgumentException(
                    $"Reverse engineering requires an {nameof(OpenGaussConnection)} instance.",
                    nameof(connection));
            }

            if (openGaussConnection.Settings.Multiplexing)
            {
                throw new InvalidOperationException(
                    "Reverse engineering cannot use a multiplexing connection.");
            }

            var wasOpen = connection.State == ConnectionState.Open;
            if (connection.State != ConnectionState.Open && connection.State != ConnectionState.Closed)
            {
                throw new InvalidOperationException(
                    "Reverse engineering requires an open or closed connection.");
            }

            try
            {
                if (!wasOpen)
                {
                    connection.Open();
                }

                return ReadModel(connection, options);
            }
            finally
            {
                if (!wasOpen && connection.State != ConnectionState.Closed)
                {
                    connection.Close();
                }
            }
        }

        internal DatabaseModel ReadModel(DbConnection connection, DatabaseModelFactoryOptions options)
        {
            var database = new DatabaseModel
            {
                DatabaseName = connection.Database,
                DefaultSchema = QueryScalar(connection, "SELECT current_schema()") as string
            };

            var schemaFilter = options.Schemas.ToList();
            var tableFilters = options.Tables.Select(ParseTableName).ToList();
            bool Inclusion(string schema, string table)
                => (schemaFilter.Count == 0 || schemaFilter.Contains(schema, StringComparer.Ordinal))
                    && (tableFilters.Count == 0
                        || tableFilters.Any(f => f.Name == table
                            && (f.Schema is null || f.Schema == schema)));

            var tables = new Dictionary<(string Schema, string Name), DatabaseTable>();
            var tableSql = $"""
                SELECT n.nspname AS schema_name,
                       c.relname AS table_name,
                       c.relkind::text AS rel_kind,
                       pg_catalog.obj_description(c.oid, 'pg_class') AS comment
                FROM pg_catalog.pg_class AS c
                JOIN pg_catalog.pg_namespace AS n ON n.oid = c.relnamespace
                WHERE c.relkind IN ('r', 'p', 'v', 'm', 'f')
                  AND NOT (n.nspname = 'public'
                      AND c.relname IN ('index_statistic', 'pg_type_nonstrict_basic_value'))
                  AND {UserSchemaFilter}
                ORDER BY n.nspname, c.relname
                """;
            foreach (var row in Query(connection, tableSql))
            {
                var schema = RowString(row, "schema_name")!;
                var name = RowString(row, "table_name")!;
                if (!Inclusion(schema, name))
                {
                    continue;
                }

                var relKind = RowString(row, "rel_kind");
                DatabaseTable table = relKind is "v" ? new DatabaseView() : new DatabaseTable();
                table.Schema = schema;
                table.Name = name;
                table.Comment = RowString(row, "comment");
                database.Tables.Add(table);
                tables[(schema, name)] = table;
            }

            var columnsByAttnum = ReadColumns(connection, tables);
            ReadConstraints(connection, tables, columnsByAttnum);
            ReadIndexes(connection, tables);
            ReadSequences(connection, database, schemaFilter);
            return database;
        }

        private Dictionary<(string Schema, string Table, int Attnum), DatabaseColumn> ReadColumns(
            DbConnection connection,
            Dictionary<(string Schema, string Name), DatabaseTable> tables)
        {
            var columnsByAttnum = new Dictionary<(string Schema, string Table, int Attnum), DatabaseColumn>();
            var columnSql = $"""
                SELECT n.nspname AS schema_name,
                       c.relname AS table_name,
                       a.attnum AS attnum,
                       a.attname AS column_name,
                       pg_catalog.format_type(a.atttypid, a.atttypmod) AS store_type,
                       a.attnotnull AS not_null,
                       pg_catalog.pg_get_expr(d.adbin, d.adrelid) AS default_expr,
                       pg_catalog.col_description(c.oid, a.attnum) AS comment,
                       CASE WHEN ic.is_identity = 'YES' THEN true ELSE false END AS is_identity
                FROM pg_catalog.pg_attribute AS a
                JOIN pg_catalog.pg_class AS c ON c.oid = a.attrelid
                JOIN pg_catalog.pg_namespace AS n ON n.oid = c.relnamespace
                LEFT JOIN pg_catalog.pg_attrdef AS d
                       ON d.adrelid = a.attrelid AND d.adnum = a.attnum
                LEFT JOIN information_schema.columns AS ic
                       ON ic.table_schema = n.nspname
                       AND ic.table_name = c.relname
                       AND ic.column_name = a.attname
                WHERE a.attnum > 0
                  AND NOT a.attisdropped
                AND c.relkind IN ('r', 'p', 'v', 'm', 'f')
                AND NOT (n.nspname = 'public'
                    AND c.relname IN ('index_statistic', 'pg_type_nonstrict_basic_value'))
                AND {UserSchemaFilter}
                ORDER BY n.nspname, c.relname, a.attnum
                """;

            foreach (var row in Query(connection, columnSql))
            {
                var key = (RowString(row, "schema_name")!, RowString(row, "table_name")!);
                if (!tables.TryGetValue(key, out var table))
                {
                    continue;
                }

                var name = RowString(row, "column_name")!;
                var attnum = Convert.ToInt32(RowValue(row, "attnum"), CultureInfo.InvariantCulture);
                var storeType = RowString(row, "store_type")!;
                if (_typeMappingSource.FindMapping(storeType) is null)
                {
                    _reporter.WriteWarning(
                        $"Skipping column '{key.Item1}.{key.Item2}.{name}' with unsupported openGauss type '{storeType}'.");
                    continue;
                }

                var column = new DatabaseColumn
                {
                    Table = table,
                    Name = name,
                    StoreType = storeType,
                    IsNullable = !Convert.ToBoolean(RowValue(row, "not_null"), CultureInfo.InvariantCulture),
                    Comment = RowString(row, "comment")
                };

                var defaultExpr = RowString(row, "default_expr");
                if (RowValue(row, "is_identity") is true)
                {
                    column.ValueGenerated = ValueGenerated.OnAdd;
                }
                else if (defaultExpr is not null)
                {
                    if (IsSerialDefault(defaultExpr, storeType))
                    {
                        column.ValueGenerated = ValueGenerated.OnAdd;
                    }
                    else
                    {
                        column.DefaultValueSql = defaultExpr;
                    }
                }

                table.Columns.Add(column);
                columnsByAttnum[(key.Item1, key.Item2, attnum)] = column;
            }

            return columnsByAttnum;
        }

        private void ReadConstraints(
            DbConnection connection,
            Dictionary<(string Schema, string Name), DatabaseTable> tables,
            Dictionary<(string Schema, string Table, int Attnum), DatabaseColumn> columnsByAttnum)
        {
            var constraintSql = $"""
                SELECT n.nspname AS schema_name,
                       c.relname AS table_name,
                       con.conname AS constraint_name,
                       con.contype::text AS constraint_type,
                       pg_catalog.array_to_string(con.conkey, ',') AS conkey,
                       COALESCE(pg_catalog.array_to_string(con.confkey, ','), '') AS confkey,
                       rn.nspname AS principal_schema,
                       rc.relname AS principal_table,
                       con.confdeltype::text AS delete_action
                FROM pg_catalog.pg_constraint AS con
                JOIN pg_catalog.pg_class AS c ON c.oid = con.conrelid
                JOIN pg_catalog.pg_namespace AS n ON n.oid = c.relnamespace
                LEFT JOIN pg_catalog.pg_class AS rc ON rc.oid = con.confrelid
                LEFT JOIN pg_catalog.pg_namespace AS rn ON rn.oid = rc.relnamespace
                WHERE con.contype IN ('p', 'u', 'f')
                  AND {UserSchemaFilter}
                ORDER BY n.nspname, c.relname, con.conname
                """;

            foreach (var row in Query(connection, constraintSql))
            {
                var schema = RowString(row, "schema_name")!;
                var tableName = RowString(row, "table_name")!;
                var name = RowString(row, "constraint_name")!;
                var type = RowString(row, "constraint_type")!;
                if (!tables.TryGetValue((schema, tableName), out var table))
                {
                    continue;
                }

                var localAttnums = ParseOrdinalList(RowString(row, "conkey"));
                var localColumns = new List<DatabaseColumn>();
                foreach (var attnum in localAttnums)
                {
                    if (columnsByAttnum.TryGetValue((schema, tableName, attnum), out var column))
                    {
                        localColumns.Add(column);
                    }
                }

                if (localColumns.Count != localAttnums.Count)
                {
                    _reporter.WriteWarning(
                        $"Skipping constraint '{name}' on '{schema}.{tableName}' because a referenced column is unsupported.");
                    continue;
                }

                if (type == "p")
                {
                    if (table.PrimaryKey is not null)
                    {
                        continue;
                    }

                    var pk = new DatabasePrimaryKey
                    {
                        Table = table,
                        Name = name
                    };
                    foreach (var column in localColumns)
                    {
                        pk.Columns.Add(column);
                    }

                    table.PrimaryKey = pk;
                }
                else if (type == "u")
                {
                    var constraint = new DatabaseUniqueConstraint
                    {
                        Table = table,
                        Name = name
                    };
                    foreach (var column in localColumns)
                    {
                        constraint.Columns.Add(column);
                    }

                    table.UniqueConstraints.Add(constraint);
                }
                else if (type == "f")
                {
                    var principalSchema = RowString(row, "principal_schema");
                    var principalTableName = RowString(row, "principal_table");
                    if (principalSchema is null
                        || principalTableName is null
                        || !tables.TryGetValue((principalSchema, principalTableName), out var principalTable))
                    {
                        _reporter.WriteWarning(
                            $"Skipping foreign key '{name}' on '{table.Schema}.{table.Name}' because principal table '{principalSchema}.{principalTableName}' was not scaffolded.");
                        continue;
                    }

                    var principalAttnums = ParseOrdinalList(RowString(row, "confkey"));
                    var principalColumns = new List<DatabaseColumn>();
                    foreach (var attnum in principalAttnums)
                    {
                        if (columnsByAttnum.TryGetValue((principalSchema, principalTableName, attnum), out var column))
                        {
                            principalColumns.Add(column);
                        }
                    }

                    if (principalColumns.Count != principalAttnums.Count
                        || principalColumns.Count != localColumns.Count)
                    {
                        _reporter.WriteWarning(
                            $"Skipping foreign key '{name}' on '{table.Schema}.{table.Name}' because a referenced column is unsupported.");
                        continue;
                    }

                    var foreignKey = new DatabaseForeignKey
                    {
                        Table = table,
                        PrincipalTable = principalTable,
                        Name = name,
                        OnDelete = ParseReferentialAction(RowString(row, "delete_action"))
                    };

                    for (var i = 0; i < localColumns.Count; i++)
                    {
                        foreignKey.Columns.Add(localColumns[i]);
                        foreignKey.PrincipalColumns.Add(principalColumns[i]);
                    }

                    table.ForeignKeys.Add(foreignKey);
                }
            }
        }

        private void ReadIndexes(
            DbConnection connection,
            Dictionary<(string Schema, string Name), DatabaseTable> tables)
        {
            var indexSql = $"""
                SELECT n.nspname AS schema_name,
                       t.relname AS table_name,
                       i.relname AS index_name,
                       ix.indisunique AS is_unique,
                       pg_catalog.pg_get_expr(ix.indpred, ix.indrelid) AS filter_expression,
                       trim(both from ix.indkey::text) AS index_keys,
                       trim(both from ix.indoption::text) AS index_options
                FROM pg_catalog.pg_index AS ix
                JOIN pg_catalog.pg_class AS t ON t.oid = ix.indrelid
                JOIN pg_catalog.pg_namespace AS n ON n.oid = t.relnamespace
                JOIN pg_catalog.pg_class AS i ON i.oid = ix.indexrelid
                WHERE NOT ix.indisprimary
                  AND t.relkind IN ('r', 'p', 'm', 'f')
                  AND {UserSchemaFilter}
                  AND NOT EXISTS (
                      SELECT 1 FROM pg_catalog.pg_constraint AS con
                      WHERE con.conindid = ix.indexrelid AND con.contype IN ('p', 'u'))
                ORDER BY n.nspname, t.relname, i.relname
                """;

            var columnsByAttnum = Query(connection, $"""
                SELECT n.nspname AS schema_name,
                       c.relname AS table_name,
                       a.attnum AS attnum,
                       a.attname AS column_name
                FROM pg_catalog.pg_attribute AS a
                JOIN pg_catalog.pg_class AS c ON c.oid = a.attrelid
                JOIN pg_catalog.pg_namespace AS n ON n.oid = c.relnamespace
                WHERE a.attnum > 0 AND NOT a.attisdropped
                  AND c.relkind IN ('r', 'p', 'm', 'f')
                  AND {UserSchemaFilter}
                """)
                .ToDictionary(
                    row => (
                        Schema: RowString(row, "schema_name")!,
                        Table: RowString(row, "table_name")!,
                        Attnum: Convert.ToInt32(RowValue(row, "attnum"), CultureInfo.InvariantCulture)),
                    row => RowString(row, "column_name")!);

            foreach (var row in Query(connection, indexSql))
            {
                var schema = RowString(row, "schema_name")!;
                var tableName = RowString(row, "table_name")!;
                var name = RowString(row, "index_name")!;
                if (!tables.TryGetValue((schema, tableName), out var table)
                    || table is DatabaseView)
                {
                    continue;
                }

                var index = new DatabaseIndex
                {
                    Table = table,
                    Name = name,
                    IsUnique = Convert.ToBoolean(RowValue(row, "is_unique"), CultureInfo.InvariantCulture),
                    Filter = RowString(row, "filter_expression")
                };

                var keys = ParseOrdinalList(RowString(row, "index_keys"));
                var options = ParseOrdinalList(RowString(row, "index_options"));
                var supported = true;
                for (var i = 0; i < keys.Count; i++)
                {
                    if (!columnsByAttnum.TryGetValue((schema, tableName, keys[i]), out var columnName)
                        || FindColumn(table, columnName) is not { } column)
                    {
                        supported = false;
                        break;
                    }

                    index.Columns.Add(column);
                    index.IsDescending.Add(i < options.Count && (options[i] & 1) == 1);
                }

                if (supported && index.Columns.Count > 0)
                {
                    table.Indexes.Add(index);
                }
                else
                {
                    _reporter.WriteWarning(
                        $"Skipping index '{schema}.{tableName}.{name}' because it uses an unsupported expression or column.");
                }
            }
        }

        private static void ReadSequences(
            DbConnection connection,
            DatabaseModel database,
            IReadOnlyCollection<string> schemaFilter)
        {
            var sequenceSql = $"""
                SELECT n.nspname AS sequence_schema,
                       c.relname AS sequence_name,
                       'bigint' AS data_type,
                       ((pg_catalog.pg_sequence_parameters(c.oid)).start_value)::text AS start_value,
                       ((pg_catalog.pg_sequence_parameters(c.oid)).increment)::text AS increment,
                       ((pg_catalog.pg_sequence_parameters(c.oid)).minimum_value)::text AS minimum_value,
                       ((pg_catalog.pg_sequence_parameters(c.oid)).maximum_value)::text AS maximum_value,
                       CASE WHEN (pg_catalog.pg_sequence_parameters(c.oid)).cycle_option
                           THEN 'YES' ELSE 'NO' END AS cycle_option
                FROM pg_catalog.pg_class AS c
                JOIN pg_catalog.pg_namespace AS n ON n.oid = c.relnamespace
                WHERE c.relkind IN ('L', 'S', 'z', 'Z')
                  AND {UserSchemaFilter}
                  AND NOT EXISTS (
                      SELECT 1
                      FROM pg_catalog.pg_depend AS d
                      WHERE d.classid = ('pg_catalog.pg_class'::regclass)::oid
                        AND d.objid = c.oid
                        AND d.deptype = 'i'
                  )
                ORDER BY n.nspname, c.relname
                """;

            foreach (var row in Query(connection, sequenceSql))
            {
                var schema = RowString(row, "sequence_schema");
                if (schemaFilter.Count > 0
                    && (schema is null || !schemaFilter.Contains(schema, StringComparer.Ordinal)))
                {
                    continue;
                }

                database.Sequences.Add(new DatabaseSequence
                {
                    Database = database,
                    Schema = schema,
                    Name = RowString(row, "sequence_name")!,
                    StoreType = RowString(row, "data_type"),
                    StartValue = ParseNullableLong(RowString(row, "start_value")),
                    IncrementBy = ParseNullableInt(RowString(row, "increment")),
                    MinValue = ParseNullableLong(RowString(row, "minimum_value")),
                    MaxValue = ParseNullableLong(RowString(row, "maximum_value")),
                    IsCyclic = string.Equals(RowString(row, "cycle_option"), "YES", StringComparison.OrdinalIgnoreCase)
                });
            }
        }

        private static bool IsSerialDefault(string defaultExpr, string storeType)
        {
            if (!defaultExpr.StartsWith("nextval(", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            var baseType = storeType.Trim().ToLowerInvariant();
            return baseType is "smallint" or "integer" or "bigint"
                or "int2" or "int4" or "int8";
        }

        private static ReferentialAction? ParseReferentialAction(string? action)
            => action switch
            {
                "a" => ReferentialAction.NoAction,
                "r" => ReferentialAction.Restrict,
                "c" => ReferentialAction.Cascade,
                "n" => ReferentialAction.SetNull,
                "d" => ReferentialAction.SetDefault,
                _ => null
            };

        private static DatabaseColumn? FindColumn(DatabaseTable table, string? name)
            => name is null ? null : table.Columns.FirstOrDefault(c => c.Name == name);

        private static List<int> ParseOrdinalList(string? value)
            => string.IsNullOrWhiteSpace(value)
                ? []
                : value.Split([' ', ','], StringSplitOptions.RemoveEmptyEntries)
                    .Select(part => int.TryParse(part, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number)
                        ? number
                        : 0)
                    .ToList();

        private static (string? Schema, string Name) ParseTableName(string table)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(table);
            var text = table.Trim();
            var separator = text.LastIndexOf('.');
            if (separator < 0)
            {
                return (null, Unquote(text));
            }

            return (Unquote(text[..separator]), Unquote(text[(separator + 1)..]));
        }

        private static string Unquote(string identifier)
        {
            identifier = identifier.Trim();
            if (identifier.Length >= 2
                && (identifier[0] == '"' && identifier[^1] == '"'
                    || identifier[0] == '`' && identifier[^1] == '`'))
            {
                var quote = identifier[0];
                return identifier[1..^1].Replace(new string(quote, 2), quote.ToString(), StringComparison.Ordinal);
            }

            return identifier;
        }

        private static long? ParseNullableLong(string? value)
            => long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
                ? parsed
                : null;

        private static int? ParseNullableInt(string? value)
            => int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
                ? parsed
                : null;

        private static object? QueryScalar(DbConnection connection, string sql)
        {
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            return command.ExecuteScalar();
        }

        private static List<Dictionary<string, object?>> Query(
            DbConnection connection,
            string sql,
            params (string Name, object? Value)[] parameters)
        {
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            foreach (var (name, value) in parameters)
            {
                var parameter = command.CreateParameter();
                parameter.ParameterName = name;
                parameter.DbType = DbType.String;
                parameter.Value = value ?? DBNull.Value;
                command.Parameters.Add(parameter);
            }

            using var reader = command.ExecuteReader();
            var rows = new List<Dictionary<string, object?>>();
            while (reader.Read())
            {
                var row = new Dictionary<string, object?>(StringComparer.Ordinal);
                for (var i = 0; i < reader.FieldCount; i++)
                {
                    row[reader.GetName(i)] = reader.IsDBNull(i) ? null : reader.GetValue(i);
                }

                rows.Add(row);
            }

            return rows;
        }

        private static object? RowValue(Dictionary<string, object?> row, string name)
            => row.TryGetValue(name, out var value) ? value : null;

        private static string? RowString(Dictionary<string, object?> row, string name)
            => RowValue(row, name) is { } value && value is not DBNull
                ? Convert.ToString(value, CultureInfo.InvariantCulture)
                : null;
    }
}
#pragma warning restore EF1001
