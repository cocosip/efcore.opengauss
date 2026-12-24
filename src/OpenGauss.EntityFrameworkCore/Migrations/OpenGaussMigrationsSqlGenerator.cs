using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.EntityFrameworkCore.Storage;
using OpenGauss.EntityFrameworkCore.Metadata;
using OpenGauss.EntityFrameworkCore.Metadata.Conventions;

namespace OpenGauss.EntityFrameworkCore.Migrations
{
    internal sealed class OpenGaussMigrationsSqlGenerator : MigrationsSqlGenerator
    {
        public OpenGaussMigrationsSqlGenerator(MigrationsSqlGeneratorDependencies dependencies)
            : base(dependencies)
        {
        }

        private ISqlGenerationHelper Helper => Dependencies.SqlGenerationHelper;

        protected override void Generate(
            CreateTableOperation operation,
            IModel? model,
            MigrationCommandListBuilder builder,
            bool terminate = true)
        {
            var hasComments = operation.Comment is not null
                || operation.Columns.Any(c => c.Comment is not null);
            if (!hasComments)
            {
                base.Generate(operation, model, builder, terminate);
                return;
            }

            if (!terminate)
            {
                throw new NotSupportedException(
                    "Creating a table with comments cannot be generated as an unterminated statement.");
            }

            base.Generate(operation, model, builder, terminate: false);
            builder.AppendLine(Helper.StatementTerminator);
            EndStatement(builder);

            if (operation.Comment is not null)
            {
                AppendTableComment(operation.Schema, operation.Name, operation.Comment, builder);
            }

            foreach (var column in operation.Columns.Where(c => c.Comment is not null))
            {
                AppendColumnComment(operation.Schema, operation.Name, column.Name, column.Comment, builder);
            }
        }

        protected override void Generate(
            AddColumnOperation operation,
            IModel? model,
            MigrationCommandListBuilder builder,
            bool terminate = true)
        {
            if (operation.Comment is null)
            {
                base.Generate(operation, model, builder, terminate);
                return;
            }

            if (!terminate)
            {
                throw new NotSupportedException(
                    "Adding a column with a comment cannot be generated as an unterminated statement.");
            }

            base.Generate(operation, model, builder, terminate: true);
            AppendColumnComment(operation.Schema, operation.Table, operation.Name, operation.Comment, builder);
        }

        protected override void Generate(
            AlterTableOperation operation,
            IModel? model,
            MigrationCommandListBuilder builder)
        {
            if (operation.Comment != operation.OldTable.Comment)
            {
                AppendTableComment(operation.Schema, operation.Name, operation.Comment, builder);
            }
        }

        protected override void Generate(
            AlterColumnOperation operation,
            IModel? model,
            MigrationCommandListBuilder builder)
        {
            if (operation.ComputedColumnSql != operation.OldColumn.ComputedColumnSql
                || operation.IsStored != operation.OldColumn.IsStored)
            {
                throw new NotSupportedException(
                    "Altering a computed column is not supported by the openGauss provider; create a new migration that drops and re-adds the column explicitly.");
            }

            var columnType = operation.ColumnType
                ?? GetColumnType(operation.Schema, operation.Table, operation.Name, operation, model);
            var oldColumnType = IsOldColumnSupported(model)
                ? operation.OldColumn.ColumnType
                    ?? GetColumnType(operation.Schema, operation.Table, operation.Name, operation.OldColumn, model)
                : null;
            if (columnType is null)
            {
                throw new InvalidOperationException(
                    $"Could not determine the column type for '{operation.Table}.{operation.Name}'.");
            }

            var alterBase = new StringBuilder()
                .Append("ALTER TABLE ")
                .Append(Helper.DelimitIdentifier(operation.Table, operation.Schema))
                .Append(" ALTER COLUMN ")
                .Append(Helper.DelimitIdentifier(operation.Name))
                .Append(' ');

            if (columnType != oldColumnType || operation.Collation != operation.OldColumn.Collation)
            {
                builder
                    .Append(alterBase.ToString())
                    .Append("TYPE ")
                    .Append(columnType);

                if (operation.Collation is not null)
                {
                    builder.Append(" COLLATE ").Append(Helper.DelimitIdentifier(operation.Collation));
                }

                builder.AppendLine(Helper.StatementTerminator);
                EndStatement(builder);
            }

            if (operation.IsNullable != operation.OldColumn.IsNullable)
            {
                builder
                    .Append(alterBase.ToString())
                    .Append(operation.IsNullable ? "DROP NOT NULL" : "SET NOT NULL")
                    .AppendLine(Helper.StatementTerminator);
                EndStatement(builder);
            }

            var hasOldDefault = operation.OldColumn.DefaultValueSql is not null
                || operation.OldColumn.DefaultValue is not null;
            var hasNewDefault = operation.DefaultValueSql is not null || operation.DefaultValue is not null;
            if (operation.DefaultValueSql != operation.OldColumn.DefaultValueSql
                || !Equals(operation.DefaultValue, operation.OldColumn.DefaultValue))
            {
                if (hasOldDefault)
                {
                    builder
                        .Append(alterBase.ToString())
                        .Append("DROP DEFAULT")
                        .AppendLine(Helper.StatementTerminator);
                    EndStatement(builder);
                }

                if (hasNewDefault)
                {
                    builder
                        .Append(alterBase.ToString())
                        .Append("SET DEFAULT ")
                        .Append(GetDefaultSql(operation, columnType))
                        .AppendLine(Helper.StatementTerminator);
                    EndStatement(builder);
                }
            }

            if (operation.Comment != operation.OldColumn.Comment)
            {
                AppendColumnComment(operation.Schema, operation.Table, operation.Name, operation.Comment, builder);
            }
        }

        protected override void Generate(
            EnsureSchemaOperation operation,
            IModel? model,
            MigrationCommandListBuilder builder)
        {
            builder
                .Append("CREATE SCHEMA IF NOT EXISTS ")
                .Append(Helper.DelimitIdentifier(operation.Name))
                .AppendLine(Helper.StatementTerminator);
            EndStatement(builder);
        }

        protected override void Generate(
            DropIndexOperation operation,
            IModel? model,
            MigrationCommandListBuilder builder,
            bool terminate = true)
        {
            builder
                .Append("DROP INDEX ")
                .Append(Helper.DelimitIdentifier(operation.Name, operation.Schema));

            if (terminate)
            {
                builder.AppendLine(Helper.StatementTerminator);
                EndStatement(builder);
            }
        }

        protected override void Generate(
            RenameIndexOperation operation,
            IModel? model,
            MigrationCommandListBuilder builder)
        {
            builder
                .Append("ALTER INDEX ")
                .Append(Helper.DelimitIdentifier(operation.Name, operation.Schema))
                .Append(" RENAME TO ")
                .Append(Helper.DelimitIdentifier(operation.NewName))
                .AppendLine(Helper.StatementTerminator);
            EndStatement(builder);
        }

        protected override void Generate(
            RenameColumnOperation operation,
            IModel? model,
            MigrationCommandListBuilder builder)
        {
            builder
                .Append("ALTER TABLE ")
                .Append(Helper.DelimitIdentifier(operation.Table, operation.Schema))
                .Append(" RENAME COLUMN ")
                .Append(Helper.DelimitIdentifier(operation.Name))
                .Append(" TO ")
                .Append(Helper.DelimitIdentifier(operation.NewName))
                .AppendLine(Helper.StatementTerminator);
            EndStatement(builder);
        }

        protected override void Generate(
            RenameTableOperation operation,
            IModel? model,
            MigrationCommandListBuilder builder)
        {
            var newName = operation.NewName ?? operation.Name;
            if (newName != operation.Name)
            {
                builder
                    .Append("ALTER TABLE ")
                    .Append(Helper.DelimitIdentifier(operation.Name, operation.Schema))
                    .Append(" RENAME TO ")
                    .Append(Helper.DelimitIdentifier(newName))
                    .AppendLine(Helper.StatementTerminator);
                EndStatement(builder);
            }

            if (operation.NewSchema is not null && operation.NewSchema != operation.Schema)
            {
                builder
                    .Append("ALTER TABLE ")
                    .Append(Helper.DelimitIdentifier(newName, operation.Schema))
                    .Append(" SET SCHEMA ")
                    .Append(Helper.DelimitIdentifier(operation.NewSchema))
                    .AppendLine(Helper.StatementTerminator);
                EndStatement(builder);
            }
        }

        protected override void Generate(
            RenameSequenceOperation operation,
            IModel? model,
            MigrationCommandListBuilder builder)
        {
            var newName = operation.NewName ?? operation.Name;
            if (newName != operation.Name)
            {
                builder
                    .Append("ALTER SEQUENCE ")
                    .Append(Helper.DelimitIdentifier(operation.Name, operation.Schema))
                    .Append(" RENAME TO ")
                    .Append(Helper.DelimitIdentifier(newName))
                    .AppendLine(Helper.StatementTerminator);
                EndStatement(builder);
            }

            if (operation.NewSchema is not null && operation.NewSchema != operation.Schema)
            {
                builder
                    .Append("ALTER SEQUENCE ")
                    .Append(Helper.DelimitIdentifier(newName, operation.Schema))
                    .Append(" SET SCHEMA ")
                    .Append(Helper.DelimitIdentifier(operation.NewSchema))
                    .AppendLine(Helper.StatementTerminator);
                EndStatement(builder);
            }
        }

        protected override void ColumnDefinition(
            string? schema,
            string table,
            string name,
            ColumnOperation operation,
            IModel? model,
            MigrationCommandListBuilder builder)
        {
            var strategy = operation[OpenGaussAnnotationNames.ValueGenerationStrategy] as string;
            if (strategy is not OpenGaussValueGenerationStrategyConvention.SerialStrategy)
            {
                base.ColumnDefinition(schema, table, name, operation, model, builder);
                return;
            }

            if (operation.IsNullable)
            {
                throw new NotSupportedException("Serial/identity key columns cannot be nullable.");
            }

            if (operation.DefaultValue is not null || operation.DefaultValueSql is not null)
            {
                throw new NotSupportedException("A serial column cannot also define an explicit default.");
            }

            if (operation.ColumnType is null)
            {
                operation.ColumnType = GetColumnType(schema, table, name, operation, model)
                    ?? throw new InvalidOperationException(
                        $"Could not determine the column type for '{table}.{name}'.");
            }

            var columnType = operation.ColumnType;
            var serialType = columnType.ToLowerInvariant() switch
            {
                "smallint" or "int2" => "smallserial",
                "integer" or "int" or "int4" => "serial",
                "bigint" or "int8" => "bigserial",
                _ => throw new NotSupportedException(
                    $"Value generation strategy 'SerialColumn' is not supported for store type '{columnType}'.")
            };

            var original = columnType;
            operation.ColumnType = serialType;
            try
            {
                base.ColumnDefinition(schema, table, name, operation, model, builder);
            }
            finally
            {
                operation.ColumnType = original;
            }
        }

        private void AppendTableComment(
            string? schema,
            string table,
            string? comment,
            MigrationCommandListBuilder builder)
        {
            builder
                .Append("COMMENT ON TABLE ")
                .Append(Helper.DelimitIdentifier(table, schema))
                .Append(" IS ")
                .Append(comment is null ? "NULL" : GetStringLiteral(comment))
                .AppendLine(Helper.StatementTerminator);
            EndStatement(builder);
        }

        private void AppendColumnComment(
            string? schema,
            string table,
            string column,
            string? comment,
            MigrationCommandListBuilder builder)
        {
            builder
                .Append("COMMENT ON COLUMN ")
                .Append(Helper.DelimitIdentifier(table, schema))
                .Append(".")
                .Append(Helper.DelimitIdentifier(column))
                .Append(" IS ")
                .Append(comment is null ? "NULL" : GetStringLiteral(comment))
                .AppendLine(Helper.StatementTerminator);
            EndStatement(builder);
        }

        private string GetStringLiteral(string value)
            => Dependencies.TypeMappingSource.GetMapping(typeof(string)).GenerateSqlLiteral(value);

        private string GetDefaultSql(ColumnOperation operation, string columnType)
        {
            if (operation.DefaultValueSql is not null)
            {
                return operation.DefaultValueSql;
            }

            var defaultValue = operation.DefaultValue
                ?? throw new InvalidOperationException("No default value is configured.");
            var mapping = Dependencies.TypeMappingSource.FindMapping(defaultValue.GetType(), columnType)
                ?? Dependencies.TypeMappingSource.GetMappingForValue(defaultValue);
            return mapping.GenerateSqlLiteral(defaultValue);
        }
    }
}
