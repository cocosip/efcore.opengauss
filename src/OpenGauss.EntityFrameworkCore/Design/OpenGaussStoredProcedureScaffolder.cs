using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using OpenGaussConnector;

namespace OpenGauss.EntityFrameworkCore.Design
{
    /// <summary>One parameter of a server routine discovered by the design-time scaffolder.</summary>
    public sealed record OpenGaussRoutineParameter(string Name, string StoreType, ParameterDirection Direction);

    /// <summary>Metadata for a stored procedure or function discovered in openGauss.</summary>
    public sealed record OpenGaussStoredProcedureInfo(
        string Schema,
        string Name,
        string Kind,
        IReadOnlyList<OpenGaussRoutineParameter> Parameters,
        string ReturnType);

    /// <summary>
    /// Provider design-time extension that reads stored-procedure and function metadata from
    /// public Connector APIs. Entity-specific INSERT/UPDATE/DELETE mappings still require the
    /// entity/property association because EF's relational DatabaseModel has no routine shape.
    /// </summary>
    public static class OpenGaussStoredProcedureScaffolder
    {
        /// <summary>Reads procedure and function signatures from the openGauss catalog.</summary>
        public static async Task<IReadOnlyList<OpenGaussStoredProcedureInfo>> ReadAsync(
            string connectionString,
            string? schema = null,
            CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
            await using var connection = new OpenGaussConnection(connectionString);
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

            var typeNames = new Dictionary<uint, string>();
            await using (var typeCommand = connection.CreateCommand())
            {
                typeCommand.CommandText = "SELECT oid, format_type(oid, NULL) FROM pg_type";
                await using var reader = await typeCommand.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
                while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                {
                    typeNames[Convert.ToUInt32(reader.GetValue(0), CultureInfo.InvariantCulture)] =
                        Convert.ToString(reader.GetValue(1), CultureInfo.InvariantCulture) ?? "unknown";
                }
            }

            var routines = new List<OpenGaussStoredProcedureInfo>();
            await using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT n.nspname, p.proname, p.prokind, p.proargnames, p.proargmodes,
                       p.proallargtypes, p.proargtypes, p.prorettype
                FROM pg_proc AS p
                JOIN pg_namespace AS n ON n.oid = p.pronamespace
                WHERE p.prokind IN ('p', 'f')
                  AND n.nspname NOT IN ('pg_catalog', 'information_schema', 'pg_toast')
                  AND (@schema IS NULL OR n.nspname = @schema)
                ORDER BY n.nspname, p.proname, p.oid
                """;
            var schemaParameter = command.CreateParameter();
            schemaParameter.ParameterName = "schema";
            schemaParameter.Value = (object?)schema ?? DBNull.Value;
            command.Parameters.Add(schemaParameter);
            await using (var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false))
            {
                while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                {
                    var routineSchema = Convert.ToString(reader.GetValue(0), CultureInfo.InvariantCulture)!;
                    var routineName = Convert.ToString(reader.GetValue(1), CultureInfo.InvariantCulture)!;
                    var kind = Convert.ToString(reader.GetValue(2), CultureInfo.InvariantCulture)!;
                    var names = ReadStrings(reader.GetValue(3));
                    var modes = ReadStrings(reader.GetValue(4));
                    var allTypes = ReadUInts(reader.GetValue(5));
                    var inputTypes = ReadUInts(reader.GetValue(6));
                    var types = allTypes.Count > 0 ? allTypes : inputTypes;
                    var parameters = new List<OpenGaussRoutineParameter>(types.Count);
                    for (var index = 0; index < types.Count; index++)
                    {
                        var parameterName = index < names.Count && names[index].Length > 0
                            ? names[index]
                            : "p" + (index + 1).ToString(CultureInfo.InvariantCulture);
                        var mode = index < modes.Count ? modes[index].ToLowerInvariant() : "i";
                        var direction = mode switch
                        {
                            "o" => ParameterDirection.Output,
                            "b" => ParameterDirection.InputOutput,
                            "t" => ParameterDirection.Output,
                            _ => ParameterDirection.Input
                        };
                        parameters.Add(new OpenGaussRoutineParameter(
                            parameterName,
                            typeNames.TryGetValue(types[index], out var typeName) ? typeName : "unknown",
                            direction));
                    }

                    var returnOid = Convert.ToUInt32(reader.GetValue(7), CultureInfo.InvariantCulture);
                    routines.Add(new OpenGaussStoredProcedureInfo(
                        routineSchema,
                        routineName,
                        kind,
                        parameters,
                        typeNames.TryGetValue(returnOid, out var returnType) ? returnType : "unknown"));
                }
            }

            return routines;
        }

        /// <summary>
        /// Emits compilable scalar DbFunction mappings for functions with input-only parameters,
        /// and entity-mapping templates/comments for procedures and routines with OUT parameters.
        /// </summary>
        public static string GenerateModelCode(
            IEnumerable<OpenGaussStoredProcedureInfo> routines,
            string @namespace = "OpenGauss.Scaffolded")
        {
            ArgumentNullException.ThrowIfNull(routines);
            ArgumentException.ThrowIfNullOrWhiteSpace(@namespace);
            var builder = new StringBuilder();
            builder.AppendLine("// <auto-generated />");
            builder.AppendLine("using System;");
            builder.AppendLine("using Microsoft.EntityFrameworkCore;");
            builder.AppendLine();
            builder.AppendLine($"namespace {@namespace};");
            builder.AppendLine();
            builder.AppendLine("public static class OpenGaussScaffoldedRoutines");
            builder.AppendLine("{");
            builder.AppendLine("    public static void Configure(ModelBuilder modelBuilder)");
            builder.AppendLine("    {");
            var mappedMethods = new List<(OpenGaussStoredProcedureInfo Routine, string MethodName)>();
            foreach (var routine in routines.Where(routine => routine.Kind == "f"
                         && routine.Parameters.All(parameter => parameter.Direction == ParameterDirection.Input)))
            {
                var methodName = routine.Schema + "_" + routine.Name;
                mappedMethods.Add((routine, methodName));
                builder.AppendLine($"        modelBuilder.HasDbFunction(typeof(OpenGaussScaffoldedRoutines).GetMethod(nameof({methodName}))!)");
                builder.AppendLine($"            .HasName(\"{Escape(routine.Name)}\").HasSchema(\"{Escape(routine.Schema)}\");");
            }
            foreach (var routine in routines.Where(routine => routine.Kind == "p"
                         || routine.Parameters.Any(parameter => parameter.Direction != ParameterDirection.Input)))
            {
                builder.AppendLine($"        // {routine.Schema}.{routine.Name}: map to an entity using Insert/Update/DeleteUsingStoredProcedure.");
                builder.AppendLine($"        // Parameters: {string.Join(", ", routine.Parameters.Select(p => $"{p.Direction} {p.Name} {p.StoreType}"))}");
            }
            builder.AppendLine("    }");
            foreach (var (routine, methodName) in mappedMethods)
            {
                var parameters = string.Join(", ", routine.Parameters.Select(p => $"{ClrType(p.StoreType)} {SanitizeIdentifier(p.Name)}"));
                builder.AppendLine();
                builder.AppendLine($"    public static {ClrType(routine.ReturnType)} {methodName}({parameters})");
                builder.AppendLine("        => throw new NotSupportedException(\"Translated by EF Core.\");");
            }
            builder.AppendLine("}");
            return builder.ToString();
        }

        private static List<string> ReadStrings(object value)
        {
            var result = new List<string>();
            if (value is Array array)
            {
                foreach (var item in array)
                {
                    result.Add(Convert.ToString(item, CultureInfo.InvariantCulture) ?? string.Empty);
                }
            }

            return result;
        }

        private static List<uint> ReadUInts(object value)
        {
            var result = new List<uint>();
            if (value is Array array)
            {
                foreach (var item in array)
                {
                    if (item is not null && item is not DBNull)
                    {
                        result.Add(Convert.ToUInt32(item, CultureInfo.InvariantCulture));
                    }
                }
            }

            return result;
        }

        private static string Escape(string value) => value.Replace("\\", "\\\\").Replace("\"", "\\\"");

        private static string SanitizeIdentifier(string value)
        {
            var identifier = value.Replace("$", "_").Replace("-", "_");
            return identifier.Length == 0 || !char.IsLetter(identifier[0])
                ? "_" + identifier
                : identifier;
        }

        private static string ClrType(string storeType) => storeType switch
        {
            "smallint" or "int2" => "short",
            "integer" or "int4" => "int",
            "bigint" or "int8" => "long",
            "real" or "float4" => "float",
            "double precision" or "float8" => "double",
            "numeric" or "decimal" => "decimal",
            "boolean" or "bool" => "bool",
            "date" => "DateOnly",
            "timestamp without time zone" or "timestamp" => "DateTime",
            "timestamp with time zone" or "timestamptz" => "DateTimeOffset",
            "time without time zone" or "time" => "TimeOnly",
            "text" or "character varying" or "character" or "varchar" => "string",
            "uuid" => "Guid",
            _ => "object"
        };
    }
}
