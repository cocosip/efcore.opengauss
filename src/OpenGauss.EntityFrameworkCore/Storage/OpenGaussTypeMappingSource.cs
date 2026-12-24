using System.Data;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Storage.Json;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using OpenGaussConnector;
using OpenGaussConnector.Types;
using NodaTime;

namespace OpenGauss.EntityFrameworkCore.Storage
{
    internal sealed class OpenGaussTypeMappingSource : RelationalTypeMappingSource
    {
        private readonly OpenGaussCompatibilityMode _compatibilityMode;
        private readonly bool _useNodaTime;
        private readonly IReadOnlyDictionary<Type, string> _enumMappings;
        private readonly IReadOnlyDictionary<Type, string> _compositeMappings;
        private readonly IReadOnlyDictionary<Type, string> _domainMappings;

        private static readonly Regex TimestampPattern = new(
            @"^timestamp(?:\s*\(\s*(?<precision>\d+)\s*\))?(?:\s+(?<zone>with|without)\s+time\s+zone)?$",
            RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex TimestampTzAliasPattern = new(
            @"^timestamptz(?:\s*\(\s*(?<precision>\d+)\s*\))?$",
            RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex TimePattern = new(
            @"^time(?:\s*\(\s*(?<precision>\d+)\s*\))?(?:\s+(?<zone>with|without)\s+time\s+zone)?$",
            RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex IntervalPattern = new(
            @"^interval(?:\s*\(\s*(?<precision>\d+)\s*\))?$",
            RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex NumericPattern = new(
            @"^(?:numeric|decimal)(?:\s*\(\s*(?<precision>\d+)(?:\s*,\s*(?<scale>\d+))?\s*\))?$",
            RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex CharacterPattern = new(
            @"^(?<base>character\s+varying|varchar|character|char|bpchar)(?:\s*\(\s*(?<size>\d+)\s*\))?$",
            RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Compiled);

        public OpenGaussTypeMappingSource(
            TypeMappingSourceDependencies dependencies,
            RelationalTypeMappingSourceDependencies relationalDependencies,
            OpenGaussCompatibilityMode compatibilityMode,
            bool useNodaTime,
            IReadOnlyDictionary<Type, string> enumMappings,
            IReadOnlyDictionary<Type, string> compositeMappings,
            IReadOnlyDictionary<Type, string> domainMappings)
            : base(dependencies, relationalDependencies)
        {
            _compatibilityMode = compatibilityMode;
            _useNodaTime = useNodaTime;
            _enumMappings = enumMappings;
            _compositeMappings = compositeMappings;
            _domainMappings = domainMappings;
        }

        public override CoreTypeMapping? FindMapping(IProperty property)
        {
            ArgumentNullException.ThrowIfNull(property);
            var clrType = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
            if (clrType == typeof(char))
            {
                return null;
            }

            return base.FindMapping(property);
        }

        protected override RelationalTypeMapping? FindCollectionMapping(
            RelationalTypeMappingInfo info,
            Type modelType,
            Type? providerType,
            CoreTypeMapping? elementMapping)
        {
            if (providerType is not null)
            {
                return null;
            }

            var elementType = ElementType(modelType);
            if (elementType is null)
            {
                return null;
            }

            if (elementType.IsArray && elementType != typeof(byte[]))
            {
                var storeType = info.StoreTypeName?.Trim();
                if (!string.IsNullOrEmpty(storeType) && storeType is not ("json" or "jsonb"))
                {
                    return null;
                }

                return new OpenGaussJaggedArrayTypeMapping(modelType, string.IsNullOrEmpty(storeType) ? "jsonb" : storeType);
            }

            var providerElement = Nullable.GetUnderlyingType(elementType) ?? elementType;
            if (providerElement == typeof(char))
            {
                return null;
            }

            RelationalTypeMapping? resolvedElement = null;
            if (info.StoreTypeName is not null)
            {
                var storeType = info.StoreTypeName.Trim();
                if (!storeType.EndsWith("[]", StringComparison.Ordinal))
                {
                    return null;
                }

                var elementStoreType = storeType[..^2].Trim();
                if (elementStoreType.Length == 0 || elementStoreType.EndsWith("[]", StringComparison.Ordinal))
                {
                    return null;
                }

                resolvedElement = base.FindMapping(providerElement, elementStoreType);
            }

            resolvedElement ??= elementMapping as RelationalTypeMapping
                ?? FindMapping(providerElement) as RelationalTypeMapping;
            return resolvedElement is null
                ? null
                : new OpenGaussPrimitiveCollectionTypeMapping(modelType, resolvedElement);
        }

        private static Type? ElementType(Type collectionType)
        {
            if (collectionType.IsArray)
            {
                return collectionType.GetArrayRank() == 1 ? collectionType.GetElementType() : null;
            }

            if (collectionType.IsGenericType
                && collectionType.GetGenericTypeDefinition() is var definition
                && (definition == typeof(List<>) || definition == typeof(IEnumerable<>)
                    || definition == typeof(IReadOnlyList<>) || definition == typeof(IReadOnlyCollection<>)
                    || definition == typeof(ICollection<>) || definition == typeof(IList<>)))
            {
                return collectionType.GetGenericArguments()[0];
            }

            return collectionType.GetInterfaces()
                .FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEnumerable<>))
                ?.GetGenericArguments()[0];
        }

        protected override string? ParseStoreTypeName(
            string? storeTypeName,
            ref bool? unicode,
            ref int? size,
            ref int? precision,
            ref int? scale)
        {
            if (storeTypeName is null)
            {
                return null;
            }

            var normalized = NormalizeWhitespace(storeTypeName);

            var timestamp = TimestampPattern.Match(normalized);
            if (timestamp.Success)
            {
                precision = ParseInt(timestamp.Groups["precision"].Value) ?? precision;
                return timestamp.Groups["zone"].Value.Equals("with", StringComparison.OrdinalIgnoreCase)
                    ? "timestamp with time zone"
                    : "timestamp without time zone";
            }

            var timestamptz = TimestampTzAliasPattern.Match(normalized);
            if (timestamptz.Success)
            {
                precision = ParseInt(timestamptz.Groups["precision"].Value) ?? precision;
                return "timestamp with time zone";
            }

            var time = TimePattern.Match(normalized);
            if (time.Success)
            {
                precision = ParseInt(time.Groups["precision"].Value) ?? precision;
                return time.Groups["zone"].Value.Equals("with", StringComparison.OrdinalIgnoreCase)
                    ? "time with time zone"
                    : "time without time zone";
            }

            var interval = IntervalPattern.Match(normalized);
            if (interval.Success)
            {
                precision = ParseInt(interval.Groups["precision"].Value) ?? precision;
                return "interval";
            }

            var numeric = NumericPattern.Match(normalized);
            if (numeric.Success)
            {
                precision = ParseInt(numeric.Groups["precision"].Value) ?? precision;
                scale = ParseInt(numeric.Groups["scale"].Value) ?? scale;
                return "numeric";
            }

            var character = CharacterPattern.Match(normalized);
            if (character.Success)
            {
                size = ParseInt(character.Groups["size"].Value) ?? size;
                var baseName = character.Groups["base"].Value.ToLowerInvariant();
                return baseName is "character varying" or "varchar" ? "character varying" : "character";
            }

            return normalized switch
            {
                "boolean" or "bool" => "boolean",
                "smallint" or "int2" => "smallint",
                "integer" or "int" or "int4" => "integer",
                "bigint" or "int8" => "bigint",
                "real" or "float4" => "real",
                "double precision" or "float8" => "double precision",
                "text" => "text",
                "bytea" => "bytea",
                "uuid" => "uuid",
                "date" => "date",
                _ => normalized
            };
        }

        protected override RelationalTypeMapping? FindMapping(in RelationalTypeMappingInfo mappingInfo)
        {
            var clrType = mappingInfo.ClrType is { } declaredType
                ? Nullable.GetUnderlyingType(declaredType) ?? declaredType
                : null;
            var hasStoreType = !string.IsNullOrWhiteSpace(mappingInfo.StoreTypeName);
            string? storeBase = null;
            int? size = mappingInfo.Size;
            int? precision = mappingInfo.Precision;
            int? scale = mappingInfo.Scale;

            if (hasStoreType)
            {
                bool? unicode = null;
                storeBase = ParseStoreTypeName(mappingInfo.StoreTypeName, ref unicode, ref size, ref precision, ref scale);
                storeBase = storeBase is null ? null : NormalizeStoreBase(storeBase);

                if (storeBase is null)
                {
                    return null;
                }
            }

            if (mappingInfo.IsRowVersion == true)
            {
                return null;
            }

            if (clrType is not null && storeBase is not null)
            {
                var configuredStore = mappingInfo.StoreTypeName?.Trim();
                if (_enumMappings.TryGetValue(clrType, out var enumStore)
                    && string.Equals(enumStore, configuredStore, StringComparison.OrdinalIgnoreCase))
                {
                    return new OpenGaussUserTypeMapping(clrType, enumStore);
                }

                if (_compositeMappings.TryGetValue(clrType, out var compositeStore)
                    && string.Equals(compositeStore, configuredStore, StringComparison.OrdinalIgnoreCase))
                {
                    return new OpenGaussUserTypeMapping(clrType, compositeStore);
                }

                if (_domainMappings.Values.Any(domainStore =>
                        string.Equals(domainStore, configuredStore, StringComparison.OrdinalIgnoreCase))
                    && _domainMappings.TryGetValue(clrType, out var domainStore))
                {
                    return new OpenGaussUserTypeMapping(clrType, domainStore);
                }
            }

            if (clrType == typeof(System.Text.Json.JsonElement)
                && storeBase is null or "json" or "jsonb")
            {
                return new OpenGaussStructuralJsonTypeMapping(storeBase ?? "jsonb");
            }

            if (storeBase is "json" or "jsonb"
                && (clrType == typeof(string) || clrType is null))
            {
                return new OpenGaussJsonStringTypeMapping(storeBase);
            }

            if (_useNodaTime && clrType is not null)
            {
                var nodaTimeMapping = CreateNodaTimeMapping(clrType, storeBase);
                if (nodaTimeMapping is not null)
                {
                    return nodaTimeMapping;
                }
            }

            if (clrType is { IsGenericType: true } rangeType
                && rangeType.GetGenericTypeDefinition() == typeof(OpenGaussRange<>))
            {
                return CreateRangeMapping(rangeType, storeBase);
            }

            if (clrType is { IsArray: true } multidimensionalArrayType
                && multidimensionalArrayType.GetArrayRank() == 2)
            {
                return CreateMultidimensionalArrayMapping(multidimensionalArrayType, storeBase);
            }

            if (clrType is null && storeBase is not null && storeBase.EndsWith("[]", StringComparison.Ordinal))
            {
                var elementStoreType = storeBase[..^2].Trim();
                if (elementStoreType.Length == 0
                    || elementStoreType.EndsWith("[]", StringComparison.Ordinal)
                    || elementStoreType is "json" or "jsonb")
                {
                    return null;
                }

                var elementMapping = FindMapping(elementStoreType) as RelationalTypeMapping;
                if (elementMapping is null || elementMapping.ClrType.IsArray)
                {
                    return null;
                }

                return new OpenGaussPrimitiveCollectionTypeMapping(
                    elementMapping.ClrType.MakeArrayType(),
                    elementMapping);
            }

            if (clrType is null)
            {
                clrType = storeBase is null ? null : DefaultClrType(storeBase);
                if (clrType is null)
                {
                    return null;
                }
            }

            if (clrType == typeof(bool))
            {
                return storeBase is null || storeBase == "boolean" ? CreateBoolean() : null;
            }

            if (clrType == typeof(sbyte) || clrType == typeof(byte) || clrType == typeof(short)
                || clrType == typeof(ushort) || clrType == typeof(int) || clrType == typeof(uint)
                || clrType == typeof(long))
            {
                var effectiveStore = storeBase ?? DefaultIntegerStore(clrType);
                return effectiveStore is "smallint" or "integer" or "bigint"
                    ? CreateInteger(clrType, effectiveStore)
                    : null;
            }

            if (clrType == typeof(ulong))
            {
                return storeBase is null || storeBase == "numeric"
                    ? CreateUnsignedLongMapping(precision, scale)
                    : null;
            }

            if (clrType == typeof(decimal))
            {
                return storeBase is null || storeBase == "numeric"
                    ? CreateDecimal(precision, scale)
                    : null;
            }

            if (clrType == typeof(float))
            {
                return storeBase is null || storeBase == "real" ? CreateReal() : null;
            }

            if (clrType == typeof(double))
            {
                return storeBase is null || storeBase == "double precision" ? CreateDouble() : null;
            }

            if (clrType == typeof(string))
            {
                if (storeBase is null || storeBase is "text" or "character varying" or "character")
                {
                    return CreateString(storeBase, size, mappingInfo.IsFixedLength == true);
                }

                return null;
            }

            if (clrType == typeof(byte[]))
            {
                return storeBase is null || storeBase == "bytea" ? CreateByteArray() : null;
            }

            if (clrType == typeof(Guid))
            {
                return storeBase is null || storeBase == "uuid" ? CreateGuid() : null;
            }

            if (clrType == typeof(DateTime))
            {
                return storeBase switch
                {
                    null or "timestamp without time zone" => CreateTimestamp(precision),
                    "timestamp with time zone" => CreateTimestampTzDate(precision),
                    _ => null
                };
            }

            if (clrType == typeof(DateTimeOffset))
            {
                return storeBase is null or "timestamp with time zone"
                    ? CreateTimestampTzOffset(precision)
                    : null;
            }

            if (clrType == typeof(DateOnly))
            {
                if (_compatibilityMode == OpenGaussCompatibilityMode.A)
                {
                    return storeBase is null or "date" or "timestamp without time zone"
                        ? CreateDateAsTimestamp()
                        : null;
                }

                return storeBase is null or "date" ? CreateDate() : null;
            }

            if (clrType == typeof(TimeOnly))
            {
                return storeBase is null or "time without time zone" ? CreateTime(precision) : null;
            }

            if (clrType == typeof(TimeSpan))
            {
                return storeBase switch
                {
                    null or "interval" => CreateInterval(precision),
                    "time without time zone" => CreateTimeSpanTime(precision),
                    _ => null
                };
            }

            return null;
        }

        private static string NormalizeStoreBase(string storeTypeNameBase)
        {
            var normalized = NormalizeWhitespace(storeTypeNameBase);
            return normalized switch
            {
                "bool" or "boolean" => "boolean",
                "int2" or "smallint" => "smallint",
                "int" or "int4" or "integer" => "integer",
                "int8" or "bigint" => "bigint",
                "decimal" or "numeric" => "numeric",
                "float4" or "real" => "real",
                "float8" or "double precision" => "double precision",
                "varchar" or "character varying" => "character varying",
                "char" or "bpchar" or "character" => "character",
                "text" or "bytea" or "uuid" or "date" or "interval" => normalized,
                "time" or "time without time zone" => "time without time zone",
                "time with time zone" => "time with time zone",
                "timestamp" or "timestamp without time zone" => "timestamp without time zone",
                "timestamptz" or "timestamp with time zone" => "timestamp with time zone",
                _ => normalized
            };
        }

        private static string NormalizeWhitespace(string value)
            => Regex.Replace(value.Trim().ToLowerInvariant(), @"\s+", " ");

        private static int? ParseInt(string value)
            => int.TryParse(value, out var parsed) ? parsed : null;

        private static Type? DefaultClrType(string storeBase)
            => storeBase switch
            {
                "boolean" => typeof(bool),
                "smallint" => typeof(short),
                "integer" => typeof(int),
                "bigint" => typeof(long),
                "numeric" => typeof(decimal),
                "real" => typeof(float),
                "double precision" => typeof(double),
                "text" or "character varying" or "character" => typeof(string),
                "bytea" => typeof(byte[]),
                "uuid" => typeof(Guid),
                "date" => typeof(DateOnly),
                "time without time zone" => typeof(TimeOnly),
                "timestamp without time zone" => typeof(DateTime),
                "timestamp with time zone" => typeof(DateTime),
                "interval" => typeof(TimeSpan),
                _ => null
            };

        private static string DefaultIntegerStore(Type clrType)
            => clrType == typeof(sbyte) || clrType == typeof(byte) || clrType == typeof(short)
                ? "smallint"
                : clrType == typeof(ushort) || clrType == typeof(int)
                    ? "integer"
                    : "bigint";

        private static OpenGaussRangeTypeMapping? CreateRangeMapping(Type clrType, string? storeBase)
        {
            var subtype = clrType.GetGenericArguments()[0];
            return (subtype, storeBase) switch
            {
                (Type t, null) when t == typeof(int) => new OpenGaussRangeTypeMapping(clrType, "int4range"),
                (Type t, null) when t == typeof(long) => new OpenGaussRangeTypeMapping(clrType, "int8range"),
                (Type t, null) when t == typeof(decimal) => new OpenGaussRangeTypeMapping(clrType, "numrange"),
                (Type t, null) when t == typeof(DateTime) => new OpenGaussRangeTypeMapping(clrType, "tsrange"),
                (Type t, "int4range") when t == typeof(int) => new OpenGaussRangeTypeMapping(clrType, "int4range"),
                (Type t, "int8range") when t == typeof(long) => new OpenGaussRangeTypeMapping(clrType, "int8range"),
                (Type t, "numrange") when t == typeof(decimal) => new OpenGaussRangeTypeMapping(clrType, "numrange"),
                (Type t, "daterange" or "tsrange" or "tstzrange") when t == typeof(DateTime)
                    => new OpenGaussRangeTypeMapping(clrType, storeBase!),
                _ => null
            };
        }

        private RelationalTypeMapping? CreateMultidimensionalArrayMapping(Type arrayType, string? storeBase)
        {
            var elementType = arrayType.GetElementType()!;
            if (elementType.IsArray || elementType == typeof(char))
            {
                return null;
            }

            if (FindMapping(elementType) is not RelationalTypeMapping elementMapping
                || elementMapping.ClrType.IsArray)
            {
                return null;
            }

            var expectedStoreType = elementMapping.StoreType + "[]";
            if (storeBase is not null && !string.Equals(storeBase, expectedStoreType, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            return new OpenGaussMultidimensionalArrayTypeMapping(arrayType, elementMapping);
        }

        private RelationalTypeMapping? CreateNodaTimeMapping(Type clrType, string? storeBase)
        {
            if (clrType == typeof(Instant))
            {
                return storeBase is null or "timestamp with time zone"
                    ? OpenGaussNodaTimeTypeMapping.CreateInstant()
                    : null;
            }

            if (clrType == typeof(LocalDateTime))
            {
                return storeBase is null or "timestamp without time zone"
                    ? OpenGaussNodaTimeTypeMapping.CreateLocalDateTime()
                    : null;
            }

            if (clrType == typeof(LocalDate))
            {
                if (_compatibilityMode == OpenGaussCompatibilityMode.A)
                {
                    return storeBase is null or "date" or "timestamp without time zone"
                        ? OpenGaussNodaTimeTypeMapping.CreateLocalDateAsTimestamp()
                        : null;
                }

                return storeBase is null or "date"
                    ? OpenGaussNodaTimeTypeMapping.CreateLocalDate()
                    : null;
            }

            if (clrType == typeof(LocalTime))
            {
                return storeBase is null or "time without time zone"
                    ? OpenGaussNodaTimeTypeMapping.CreateLocalTime()
                    : null;
            }

            if (clrType == typeof(OffsetTime))
            {
                return storeBase is null or "time with time zone"
                    ? OpenGaussNodaTimeTypeMapping.CreateOffsetTime()
                    : null;
            }

            if (clrType == typeof(OffsetDateTime) || clrType == typeof(ZonedDateTime))
            {
                return storeBase is null or "timestamp with time zone"
                    ? OpenGaussNodaTimeTypeMapping.CreateTimestampTz(clrType)
                    : null;
            }

            if (clrType == typeof(Duration) || clrType == typeof(Period))
            {
                return storeBase is null or "interval"
                    ? OpenGaussNodaTimeTypeMapping.CreateInterval(clrType)
                    : null;
            }

            return null;
        }

        private static OpenGaussScalarTypeMapping CreateBoolean()
            => OpenGaussScalarTypeMapping.Create(
                OpenGaussScalarKind.Boolean,
                typeof(bool),
                JsonBoolReaderWriter.Instance,
                "boolean",
                DbType.Boolean);

        private static RelationalTypeMapping? CreateInteger(Type modelClrType, string storeBase)
        {
            var (providerClrType, dbType, kind, readerWriter) = storeBase switch
            {
                "smallint" => (typeof(short), DbType.Int16, OpenGaussScalarKind.SmallInt, (Microsoft.EntityFrameworkCore.Storage.Json.JsonValueReaderWriter)JsonInt16ReaderWriter.Instance),
                "integer" => (typeof(int), DbType.Int32, OpenGaussScalarKind.Integer, JsonInt32ReaderWriter.Instance),
                _ => (typeof(long), DbType.Int64, OpenGaussScalarKind.BigInt, JsonInt64ReaderWriter.Instance)
            };

            RelationalTypeMapping mapping = providerClrType == typeof(int)
                ? new OpenGaussIntTypeMapping(storeBase)
                : OpenGaussScalarTypeMapping.Create(
                    kind,
                    providerClrType,
                    readerWriter,
                    storeBase,
                    dbType);

            if (modelClrType == providerClrType)
            {
                return mapping;
            }

            var converter = CreateIntegerConverter(modelClrType, providerClrType);
            if (converter is null)
            {
                return null;
            }

            return (RelationalTypeMapping)mapping.WithComposedConverter(converter);
        }

        private static ValueConverter? CreateIntegerConverter(Type modelType, Type providerType)
        {
            if (providerType == typeof(short))
            {
                if (modelType == typeof(byte))
                {
                    return new ValueConverter<byte, short>(v => v, v => checked((byte)v));
                }

                if (modelType == typeof(sbyte))
                {
                    return new ValueConverter<sbyte, short>(v => v, v => checked((sbyte)v));
                }
            }
            else if (providerType == typeof(int))
            {
                if (modelType == typeof(byte))
                {
                    return new ValueConverter<byte, int>(v => v, v => checked((byte)v));
                }

                if (modelType == typeof(sbyte))
                {
                    return new ValueConverter<sbyte, int>(v => v, v => checked((sbyte)v));
                }

                if (modelType == typeof(short))
                {
                    return new ValueConverter<short, int>(v => v, v => checked((short)v));
                }

                if (modelType == typeof(ushort))
                {
                    return new ValueConverter<ushort, int>(v => v, v => checked((ushort)v));
                }
            }
            else if (providerType == typeof(long))
            {
                if (modelType == typeof(byte))
                {
                    return new ValueConverter<byte, long>(v => v, v => checked((byte)v));
                }

                if (modelType == typeof(sbyte))
                {
                    return new ValueConverter<sbyte, long>(v => v, v => checked((sbyte)v));
                }

                if (modelType == typeof(short))
                {
                    return new ValueConverter<short, long>(v => v, v => checked((short)v));
                }

                if (modelType == typeof(ushort))
                {
                    return new ValueConverter<ushort, long>(v => v, v => checked((ushort)v));
                }

                if (modelType == typeof(int))
                {
                    return new ValueConverter<int, long>(v => v, v => checked((int)v));
                }

                if (modelType == typeof(uint))
                {
                    return new ValueConverter<uint, long>(v => v, v => checked((uint)v));
                }
            }

            return null;
        }

        private OpenGaussScalarTypeMapping? CreateUnsignedLongMapping(int? precision, int? scale)
        {
            if (precision is not null && precision != 20 || scale is not null && scale != 0)
            {
                throw new ArgumentException("ulong maps to numeric(20,0); incompatible precision or scale was configured.");
            }

            var providerMapping = CreateDecimal(20, 0);
            var converter = new ValueConverter<ulong, decimal>(v => v, v => checked((ulong)v));
            return (OpenGaussScalarTypeMapping)providerMapping.WithComposedConverter(converter);
        }

        private OpenGaussScalarTypeMapping CreateDecimal(int? precision, int? scale)
        {
            if (_compatibilityMode == OpenGaussCompatibilityMode.B
                && precision is null
                && scale is null)
            {
                precision = 38;
                scale = 18;
            }

            if (precision is not null and (< 1 or > 38))
            {
                throw new ArgumentOutOfRangeException(nameof(precision), precision, "Numeric precision must be between 1 and 38.");
            }

            if (scale is not null and (< 0 or > 38)
                || precision is not null && scale is not null && scale > precision)
            {
                throw new ArgumentOutOfRangeException(nameof(scale), scale, "Numeric scale must be between 0 and precision.");
            }

            return OpenGaussScalarTypeMapping.Create(
                OpenGaussScalarKind.Decimal,
                typeof(decimal),
                JsonDecimalReaderWriter.Instance,
                precision is null ? "numeric" : scale is null ? $"numeric({precision})" : $"numeric({precision},{scale})",
                DbType.Decimal,
                precision: precision,
                scale: scale);
        }

        private static OpenGaussScalarTypeMapping CreateReal()
            => OpenGaussScalarTypeMapping.Create(
                OpenGaussScalarKind.Real,
                typeof(float),
                JsonFloatReaderWriter.Instance,
                "real",
                DbType.Single);

        private static OpenGaussScalarTypeMapping CreateDouble()
            => OpenGaussScalarTypeMapping.Create(
                OpenGaussScalarKind.Double,
                typeof(double),
                JsonDoubleReaderWriter.Instance,
                "double precision",
                DbType.Double);

        private static OpenGaussScalarTypeMapping CreateString(
            string? storeBase,
            int? size,
            bool isFixedLength)
        {
            if (size < 0)
            {
                size = null;
            }

            var effectiveFixed = storeBase == "character" || isFixedLength;
            var effectiveStore = storeBase switch
            {
                "character" => "character",
                "character varying" => "character varying",
                "text" when isFixedLength => "character",
                "text" => "text",
                _ when effectiveFixed || size is not null => effectiveFixed ? "character" : "character varying",
                _ => "text"
            };

            var postfix = effectiveStore == "text" ? StoreTypePostfix.None : StoreTypePostfix.Size;
            var effectiveSize = effectiveStore == "character" && size is null ? 1 : size;
            return OpenGaussScalarTypeMapping.Create(
                OpenGaussScalarKind.String,
                typeof(string),
                JsonStringReaderWriter.Instance,
                effectiveStore,
                DbType.String,
                size: effectiveSize,
                fixedLength: effectiveFixed,
                postfix: postfix);
        }

        private static OpenGaussScalarTypeMapping CreateByteArray()
            => OpenGaussScalarTypeMapping.Create(
                OpenGaussScalarKind.ByteArray,
                typeof(byte[]),
                JsonByteArrayReaderWriter.Instance,
                "bytea",
                DbType.Binary);

        private static OpenGaussScalarTypeMapping CreateGuid()
            => OpenGaussScalarTypeMapping.Create(
                OpenGaussScalarKind.Guid,
                typeof(Guid),
                JsonGuidReaderWriter.Instance,
                "uuid",
                DbType.Guid);

        private static OpenGaussScalarTypeMapping CreateTimestamp(int? precision)
        {
            ValidateTemporalPrecision(precision);
            return OpenGaussScalarTypeMapping.Create(
                OpenGaussScalarKind.Timestamp,
                typeof(DateTime),
                JsonDateTimeReaderWriter.Instance,
                precision is null
                    ? "timestamp without time zone"
                    : $"timestamp({precision}) without time zone",
                DbType.DateTime2,
                precision: precision);
        }

        private static OpenGaussScalarTypeMapping CreateTimestampTzDate(int? precision)
        {
            ValidateTemporalPrecision(precision);
            return OpenGaussScalarTypeMapping.Create(
                OpenGaussScalarKind.TimestampTzDate,
                typeof(DateTime),
                JsonDateTimeReaderWriter.Instance,
                precision is null
                    ? "timestamp with time zone"
                    : $"timestamp({precision}) with time zone",
                dbType: null,
                precision: precision,
                converter: new ValueConverter<DateTimeOffset, DateTimeOffset>(
                    value => value.ToUniversalTime(),
                    value => value));
        }

        private static OpenGaussScalarTypeMapping CreateTimestampTzOffset(int? precision)
        {
            ValidateTemporalPrecision(precision);
            return OpenGaussScalarTypeMapping.Create(
                OpenGaussScalarKind.TimestampTzOffset,
                typeof(DateTimeOffset),
                JsonDateTimeOffsetReaderWriter.Instance,
                precision is null
                    ? "timestamp with time zone"
                    : $"timestamp({precision}) with time zone",
                dbType: null,
                precision: precision);
        }

        private static OpenGaussScalarTypeMapping CreateDate()
            => OpenGaussScalarTypeMapping.Create(
                OpenGaussScalarKind.Date,
                typeof(DateOnly),
                JsonDateOnlyReaderWriter.Instance,
                "date",
                DbType.Date);

        private OpenGaussScalarTypeMapping CreateDateAsTimestamp()
        {
            var timestamp = CreateTimestamp(precision: null);
            var converter = new ValueConverter<DateOnly, DateTime>(
                date => date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified),
                dateTime => DateOnly.FromDateTime(dateTime));
            return (OpenGaussScalarTypeMapping)timestamp.WithComposedConverter(converter);
        }

        private static OpenGaussScalarTypeMapping CreateTime(int? precision)
        {
            ValidateTemporalPrecision(precision);
            return OpenGaussScalarTypeMapping.Create(
                OpenGaussScalarKind.Time,
                typeof(TimeOnly),
                JsonTimeOnlyReaderWriter.Instance,
                precision is null
                    ? "time without time zone"
                    : $"time({precision}) without time zone",
                DbType.Time,
                precision: precision);
        }

        private OpenGaussScalarTypeMapping CreateInterval(int? precision)
        {
            ValidateTemporalPrecision(precision);
            var isBMode = _compatibilityMode == OpenGaussCompatibilityMode.B;
            return OpenGaussScalarTypeMapping.Create(
                OpenGaussScalarKind.Interval,
                typeof(TimeSpan),
                JsonTimeSpanReaderWriter.Instance,
                isBMode || precision is null ? "interval" : $"interval({precision})",
                dbType: null,
                precision: isBMode ? null : precision);
        }

        private static OpenGaussScalarTypeMapping CreateTimeSpanTime(int? precision)
        {
            ValidateTemporalPrecision(precision);
            return OpenGaussScalarTypeMapping.Create(
                OpenGaussScalarKind.TimeSpanTime,
                typeof(TimeSpan),
                JsonTimeSpanReaderWriter.Instance,
                precision is null
                    ? "time without time zone"
                    : $"time({precision}) without time zone",
                DbType.Time,
                precision: precision);
        }

        private static void ValidateTemporalPrecision(int? precision)
        {
            if (precision is < 0 or > 6)
            {
                throw new ArgumentOutOfRangeException(nameof(precision), precision, "Temporal precision must be between 0 and 6.");
            }
        }

    }
}
