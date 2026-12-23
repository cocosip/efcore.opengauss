using System.Globalization;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Update;
using Microsoft.EntityFrameworkCore.ValueGeneration;

namespace OpenGauss.EntityFrameworkCore.ValueGeneration
{
    internal sealed class OpenGaussSequenceHiLoValueGenerator<TValue> : HiLoValueGenerator<TValue>
    {
        private readonly IRawSqlCommandBuilder _rawSqlCommandBuilder;
        private readonly IUpdateSqlGenerator _sqlGenerator;
        private readonly IRelationalConnection _connection;
        private readonly IRelationalCommandDiagnosticsLogger _commandLogger;
        private readonly string _sequenceName;
        private readonly string? _sequenceSchema;

        public OpenGaussSequenceHiLoValueGenerator(
            HiLoValueGeneratorState generatorState,
            IRawSqlCommandBuilder rawSqlCommandBuilder,
            IUpdateSqlGenerator sqlGenerator,
            IRelationalConnection connection,
            IRelationalCommandDiagnosticsLogger commandLogger,
            string sequenceName,
            string? sequenceSchema)
            : base(generatorState)
        {
            _rawSqlCommandBuilder = rawSqlCommandBuilder;
            _sqlGenerator = sqlGenerator;
            _connection = connection;
            _commandLogger = commandLogger;
            _sequenceName = sequenceName;
            _sequenceSchema = sequenceSchema;
        }

        public override bool GeneratesTemporaryValues => false;

        protected override long GetNewLowValue()
            => (long)Convert.ChangeType(
                _rawSqlCommandBuilder
                    .Build(_sqlGenerator.GenerateNextSequenceValueOperation(_sequenceName, _sequenceSchema))
                    .ExecuteScalar(new RelationalCommandParameterObject(
                        _connection,
                        null,
                        null,
                        null,
                        _commandLogger)),
                typeof(long),
                CultureInfo.InvariantCulture)!;

        protected override async Task<long> GetNewLowValueAsync(CancellationToken cancellationToken = default)
            => (long)Convert.ChangeType(
                await _rawSqlCommandBuilder
                    .Build(_sqlGenerator.GenerateNextSequenceValueOperation(_sequenceName, _sequenceSchema))
                    .ExecuteScalarAsync(
                        new RelationalCommandParameterObject(
                            _connection,
                            null,
                            null,
                            null,
                            _commandLogger),
                        cancellationToken)
                    .ConfigureAwait(false),
                typeof(long),
                CultureInfo.InvariantCulture)!;
    }
}
