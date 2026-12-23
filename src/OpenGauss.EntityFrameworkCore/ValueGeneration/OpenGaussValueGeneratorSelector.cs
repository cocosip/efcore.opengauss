using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Update;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using OpenGauss.EntityFrameworkCore.Metadata;

namespace OpenGauss.EntityFrameworkCore.ValueGeneration
{
    internal sealed class OpenGaussValueGeneratorSelector : RelationalValueGeneratorSelector
    {
        private readonly IRelationalConnection _connection;
        private readonly IRawSqlCommandBuilder _rawSqlCommandBuilder;
        private readonly IUpdateSqlGenerator _sqlGenerator;
        private readonly IRelationalCommandDiagnosticsLogger _commandLogger;
        private readonly OpenGaussHiLoValueGeneratorStateCache _hiLoStateCache;

        public OpenGaussValueGeneratorSelector(
            ValueGeneratorSelectorDependencies dependencies,
            IRelationalConnection connection,
            IRawSqlCommandBuilder rawSqlCommandBuilder,
            IUpdateSqlGenerator sqlGenerator,
            IRelationalCommandDiagnosticsLogger commandLogger,
            OpenGaussHiLoValueGeneratorStateCache hiLoStateCache)
            : base(dependencies)
        {
            _connection = connection;
            _rawSqlCommandBuilder = rawSqlCommandBuilder;
            _sqlGenerator = sqlGenerator;
            _commandLogger = commandLogger;
            _hiLoStateCache = hiLoStateCache;
        }

        public override bool TrySelect(IProperty property, ITypeBase typeBase, out ValueGenerator? valueGenerator)
        {
            if (property.FindAnnotation(OpenGaussAnnotationNames.HiLoSequenceName)?.Value is not string sequenceName)
            {
                return base.TrySelect(property, typeBase, out valueGenerator);
            }

            var sequenceSchema = property.FindAnnotation(OpenGaussAnnotationNames.HiLoSequenceSchema)?.Value as string;
            var sequence = property.DeclaringType.Model.FindSequence(sequenceName, sequenceSchema)
                ?? throw new InvalidOperationException(
                    $"The hi-lo sequence '{sequenceName}' was not found in the model. Configure it with UseHiLo('{sequenceName}', ...).");
            var blockSize = checked((int)sequence.IncrementBy);
            var state = _hiLoStateCache.GetOrAdd(property, blockSize);
            var clrType = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
            if (clrType.IsEnum)
            {
                clrType = Enum.GetUnderlyingType(clrType);
            }

            valueGenerator = clrType switch
            {
                Type type when type == typeof(int) => new OpenGaussSequenceHiLoValueGenerator<int>(
                    state, _rawSqlCommandBuilder, _sqlGenerator, _connection, _commandLogger, sequenceName, sequenceSchema),
                Type type when type == typeof(long) => new OpenGaussSequenceHiLoValueGenerator<long>(
                    state, _rawSqlCommandBuilder, _sqlGenerator, _connection, _commandLogger, sequenceName, sequenceSchema),
                Type type when type == typeof(short) => new OpenGaussSequenceHiLoValueGenerator<short>(
                    state, _rawSqlCommandBuilder, _sqlGenerator, _connection, _commandLogger, sequenceName, sequenceSchema),
                _ => throw new InvalidOperationException(
                    $"Hi-lo value generation is only supported for short, int and long integer keys; property '{property.Name}' has CLR type '{property.ClrType.Name}'.")
            };
            return true;
        }
    }
}
