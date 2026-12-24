using System;
using System.Linq;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using OpenGauss.EntityFrameworkCore.Metadata;
using OpenGauss.EntityFrameworkCore.Metadata.Conventions;
using OpenGaussConnector;

namespace OpenGauss.EntityFrameworkCore.UnitTests
{
    public sealed class HistoryAndMigrationSqlTests
    {
        public static TheoryData<OpenGaussCompatibilityMode> Modes
            => OptionsAndMappingsTests.Modes;

        [Theory]
        [MemberData(nameof(Modes))]
        public void History_repository_scripts_quote_with_mode(OpenGaussCompatibilityMode mode)
        {
            using var context = new TestContext(mode, viaCallback: true);
            var history = context.GetService<IHistoryRepository>();
            var quote = mode == OpenGaussCompatibilityMode.B ? "`" : "\"";
            var table = $"{quote}__EFMigrationsHistory{quote}";

            Assert.Equal(LockReleaseBehavior.Transaction, history.LockReleaseBehavior);
            var create = history.GetCreateScript();
            Assert.Contains($"CREATE TABLE {table}", create, StringComparison.Ordinal);
            Assert.Contains("character varying(150)", create, StringComparison.Ordinal);
            Assert.Contains("character varying(32)", create, StringComparison.Ordinal);

            var ifNotExists = history.GetCreateIfNotExistsScript();
            Assert.StartsWith($"CREATE TABLE IF NOT EXISTS {table}", ifNotExists, StringComparison.Ordinal);

            var migrationId = "20261221_01'quoted";
            var begin = history.GetBeginIfNotExistsScript("20261221_01'quoted");
            Assert.Contains($"IF NOT EXISTS(SELECT 1 FROM {table}", begin, StringComparison.Ordinal);
            Assert.Contains("= '20261221_01''quoted'", begin, StringComparison.Ordinal);
            Assert.Contains("END $EF$", history.GetEndIfScript(), StringComparison.Ordinal);
            Assert.Contains("IF EXISTS(SELECT 1 FROM", history.GetBeginIfExistsScript(migrationId), StringComparison.Ordinal);

            var insert = history.GetInsertScript(new HistoryRow(migrationId, "10.0.0"));
            Assert.Contains($"INSERT INTO {table}", insert, StringComparison.Ordinal);
            Assert.Contains("'20261221_01''quoted'", insert, StringComparison.Ordinal);
            Assert.Contains("'10.0.0'", insert, StringComparison.Ordinal);
            var delete = history.GetDeleteScript(migrationId);
            Assert.Contains($"DELETE FROM {table}", delete, StringComparison.Ordinal);
            Assert.Contains("'20261221_01''quoted'", delete, StringComparison.Ordinal);
        }

        [Fact]
        public void History_repository_existence_check_uses_pg_catalog()
        {
            var sql = OpenGauss.EntityFrameworkCore.Migrations.OpenGaussHistoryRepository.BuildExistsSql(
                "__EFMigrationsHistory",
                null);
            Assert.DoesNotContain("to_regclass", sql, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("pg_catalog.pg_class", sql, StringComparison.Ordinal);
            Assert.Contains("c.relname = '__EFMigrationsHistory'", sql, StringComparison.Ordinal);
            Assert.Contains("n.nspname = current_schema()", sql, StringComparison.Ordinal);

            var schemaSql = OpenGauss.EntityFrameworkCore.Migrations.OpenGaussHistoryRepository.BuildExistsSql(
                "History",
                "app");
            Assert.Contains("c.relname = 'History'", schemaSql, StringComparison.Ordinal);
            Assert.Contains("n.nspname = 'app'", schemaSql, StringComparison.Ordinal);
        }

        [Theory]
        [MemberData(nameof(Modes))]
        public void Migration_generator_handles_comments_serial_and_ddl_renames(OpenGaussCompatibilityMode mode)
        {
            using var context = new TestContext(mode, viaCallback: true);
            var generator = context.GetService<IMigrationsSqlGenerator>();
            var quote = mode == OpenGaussCompatibilityMode.B ? "`" : "\"";
            string Q(string identifier) => $"{quote}{identifier}{quote}";

            var create = new CreateTableOperation
            {
                Name = "items",
                Schema = "s",
                Comment = "table's comment"
            };
            var id = new AddColumnOperation
            {
                Name = "id",
                Table = "items",
                Schema = "s",
                ClrType = typeof(int),
                ColumnType = "integer",
                IsNullable = false,
                Comment = "id's comment"
            };
            id.AddAnnotation(OpenGaussAnnotationNames.ValueGenerationStrategy,
                OpenGaussValueGenerationStrategyConvention.SerialStrategy);
            var name = new AddColumnOperation
            {
                Name = "name",
                Table = "items",
                Schema = "s",
                ClrType = typeof(string),
                ColumnType = "character varying(20)",
                IsNullable = true,
                DefaultValueSql = "'x'"
            };
            create.Columns.Add(id);
            create.Columns.Add(name);

            var createSql = Generate(generator, create);
            Assert.Contains($"CREATE TABLE {Q("s")}.{Q("items")}", createSql, StringComparison.Ordinal);
            Assert.Contains($"{Q("id")} serial NOT NULL", createSql, StringComparison.Ordinal);
            Assert.Contains($"{Q("name")} character varying(20) NULL DEFAULT ('x')", createSql, StringComparison.Ordinal);
            Assert.Contains($"COMMENT ON TABLE {Q("s")}.{Q("items")} IS 'table''s comment'", createSql, StringComparison.Ordinal);
            Assert.Contains($"COMMENT ON COLUMN {Q("s")}.{Q("items")}.{Q("id")} IS 'id''s comment'", createSql, StringComparison.Ordinal);

            var ensure = Generate(generator, new EnsureSchemaOperation { Name = "app" });
            Assert.Contains($"CREATE SCHEMA IF NOT EXISTS {Q("app")}", ensure, StringComparison.Ordinal);

            var dropIndex = Generate(generator, new DropIndexOperation { Name = "ix", Schema = "s" });
            Assert.Contains($"DROP INDEX {Q("s")}.{Q("ix")}", dropIndex, StringComparison.Ordinal);

            var renameTable = Generate(generator, new RenameTableOperation
            {
                Schema = "old",
                Name = "t",
                NewSchema = "new",
                NewName = "t2"
            });
            Assert.Contains($"ALTER TABLE {Q("old")}.{Q("t")} RENAME TO {Q("t2")}", renameTable, StringComparison.Ordinal);
            Assert.Contains($"ALTER TABLE {Q("old")}.{Q("t2")} SET SCHEMA {Q("new")}", renameTable, StringComparison.Ordinal);

            var renameColumn = Generate(generator, new RenameColumnOperation
            {
                Schema = "s",
                Table = "t",
                Name = "a",
                NewName = "b"
            });
            Assert.Contains($"ALTER TABLE {Q("s")}.{Q("t")} RENAME COLUMN {Q("a")} TO {Q("b")}", renameColumn, StringComparison.Ordinal);

            var renameIndex = Generate(generator, new RenameIndexOperation
            {
                Schema = "s",
                Name = "i1",
                NewName = "i2"
            });
            Assert.Contains($"ALTER INDEX {Q("s")}.{Q("i1")} RENAME TO {Q("i2")}", renameIndex, StringComparison.Ordinal);

            var renameSequence = Generate(generator, new RenameSequenceOperation
            {
                Schema = "s",
                Name = "q1",
                NewName = "q2"
            });
            Assert.Contains($"ALTER SEQUENCE {Q("s")}.{Q("q1")} RENAME TO {Q("q2")}", renameSequence, StringComparison.Ordinal);
        }

        [Fact]
        public void Alter_column_generates_type_nullability_default_and_comment_changes()
        {
            using var context = new TestContext(OpenGaussCompatibilityMode.PG);
            var generator = context.GetService<IMigrationsSqlGenerator>();
            var alter = new AlterColumnOperation
            {
                Schema = "s",
                Table = "t",
                Name = "c",
                ClrType = typeof(string),
                ColumnType = "character varying(30)",
                IsNullable = false,
                DefaultValueSql = "'new'",
                Comment = "new comment"
            };
            alter.OldColumn.ColumnType = "character varying(20)";
            alter.OldColumn.IsNullable = true;
            alter.OldColumn.DefaultValueSql = "'old'";
            alter.OldColumn.Comment = "old comment";

            var sql = Generate(generator, alter);
            Assert.Contains("\"t\" ALTER COLUMN \"c\" TYPE character varying(30)", sql, StringComparison.Ordinal);
            Assert.Contains("\"t\" ALTER COLUMN \"c\" SET NOT NULL", sql, StringComparison.Ordinal);
            Assert.Contains("\"t\" ALTER COLUMN \"c\" DROP DEFAULT", sql, StringComparison.Ordinal);
            Assert.Contains("\"t\" ALTER COLUMN \"c\" SET DEFAULT 'new'", sql, StringComparison.Ordinal);
            Assert.Contains("COMMENT ON COLUMN \"s\".\"t\".\"c\" IS 'new comment'", sql, StringComparison.Ordinal);

            var nullable = new AlterColumnOperation
            {
                Schema = "s",
                Table = "t",
                Name = "c",
                ClrType = typeof(string),
                ColumnType = "character varying(30)",
                IsNullable = true
            };
            nullable.OldColumn.ColumnType = "character varying(30)";
            nullable.OldColumn.IsNullable = false;
            Assert.Contains("DROP NOT NULL", Generate(generator, nullable), StringComparison.Ordinal);
        }

        [Fact]
        public void Alter_column_rejects_computed_changes_and_invalid_serial_columns()
        {
            using var context = new TestContext(OpenGaussCompatibilityMode.PG);
            var generator = context.GetService<IMigrationsSqlGenerator>();

            var computed = new AlterColumnOperation
            {
                Schema = "s",
                Table = "t",
                Name = "c",
                ClrType = typeof(string),
                ColumnType = "text",
                ComputedColumnSql = "a || b"
            };
            computed.OldColumn.ComputedColumnSql = null;
            Assert.Throws<NotSupportedException>(() => generator.Generate([computed], context.Model));

            var nullableSerial = new AddColumnOperation
            {
                Name = "id",
                Table = "t",
                ClrType = typeof(int),
                ColumnType = "integer",
                IsNullable = true
            };
            nullableSerial.AddAnnotation(OpenGaussAnnotationNames.ValueGenerationStrategy,
                OpenGaussValueGenerationStrategyConvention.SerialStrategy);
            Assert.Throws<NotSupportedException>(() => generator.Generate([nullableSerial], context.Model));

            var serialTable = new CreateTableOperation { Name = "t" };
            serialTable.Columns.Add(nullableSerial);
            Assert.Throws<NotSupportedException>(() => generator.Generate([serialTable], context.Model));

            var textSerial = new AddColumnOperation
            {
                Name = "id",
                Table = "t",
                ClrType = typeof(string),
                ColumnType = "text",
                IsNullable = false
            };
            textSerial.AddAnnotation(OpenGaussAnnotationNames.ValueGenerationStrategy,
                OpenGaussValueGenerationStrategyConvention.SerialStrategy);
            var badTable = new CreateTableOperation { Name = "bad" };
            badTable.Columns.Add(textSerial);
            Assert.Throws<NotSupportedException>(() => generator.Generate([badTable], context.Model));
        }

        [Fact]
        public void Alter_table_comment_change_is_generated()
        {
            using var context = new TestContext(OpenGaussCompatibilityMode.PG);
            var generator = context.GetService<IMigrationsSqlGenerator>();
            var alter = new AlterTableOperation { Name = "t", Schema = "s", Comment = null };
            alter.OldTable.Comment = "old";
            var sql = Generate(generator, alter);
            Assert.Contains("COMMENT ON TABLE \"s\".\"t\" IS NULL", sql, StringComparison.Ordinal);
        }

        [Fact]
        public void Unsupported_store_types_return_no_mapping()
        {
            using var context = new TestContext(OpenGaussCompatibilityMode.PG);
            var mappings = context.GetService<Microsoft.EntityFrameworkCore.Storage.IRelationalTypeMappingSource>();
            Assert.NotNull(mappings.FindMapping("character varying(30)"));
            Assert.NotNull(mappings.FindMapping("numeric(10,2)"));
            Assert.NotNull(mappings.FindMapping("timestamp with time zone"));
            Assert.NotNull(mappings.FindMapping("timestamp without time zone"));
            Assert.NotNull(mappings.FindMapping("time without time zone"));
            Assert.NotNull(mappings.FindMapping("interval"));

            Assert.NotNull(mappings.FindMapping("jsonb"));
            Assert.NotNull(mappings.FindMapping("integer[]"));
            Assert.Null(mappings.FindMapping("integer[][]"));
            Assert.Null(mappings.FindMapping("jsonb[]"));
            Assert.NotNull(mappings.FindMapping("char(2)"));
            Assert.Null(mappings.FindMapping("xml"));
            Assert.Null(mappings.FindMapping("USER-DEFINED"));
        }

        [Theory]
        [MemberData(nameof(Modes))]
        public void Migration_generator_covers_sequences_constraints_indexes_and_schema_drop(
            OpenGaussCompatibilityMode mode)
        {
            using var context = new TestContext(mode, viaCallback: true);
            var generator = context.GetService<IMigrationsSqlGenerator>();
            var quote = mode == OpenGaussCompatibilityMode.B ? "`" : "\"";
            string Q(string identifier) => $"{quote}{identifier}{quote}";
            var table = $"{Q("s")}.{Q("t")}";
            var sequence = $"{Q("s")}.{Q("seq")}";

            var createSequence = Generate(generator, new CreateSequenceOperation
            {
                Name = "seq",
                Schema = "s",
                ClrType = typeof(long),
                StartValue = 5,
                IncrementBy = 2,
                MinValue = 1,
                MaxValue = 100,
                IsCyclic = true
            });
            Assert.Contains($"CREATE SEQUENCE {sequence}", createSequence, StringComparison.Ordinal);
            Assert.Contains("START WITH 5 INCREMENT BY 2", createSequence, StringComparison.Ordinal);
            Assert.Contains("MINVALUE 1 MAXVALUE 100 CYCLE", createSequence, StringComparison.Ordinal);

            var alterSequence = Generate(generator, new AlterSequenceOperation
            {
                Name = "seq",
                Schema = "s",
                IncrementBy = 3
            });
            Assert.Contains($"ALTER SEQUENCE {sequence} INCREMENT BY 3", alterSequence, StringComparison.Ordinal);

            var dropSequence = Generate(generator, new DropSequenceOperation
            {
                Name = "seq",
                Schema = "s"
            });
            Assert.Contains($"DROP SEQUENCE {sequence}", dropSequence, StringComparison.Ordinal);

            var addPrimaryKey = Generate(generator, new AddPrimaryKeyOperation
            {
                Name = "pk",
                Table = "t",
                Schema = "s",
                Columns = ["Id"]
            });
            Assert.Contains($"ALTER TABLE {table} ADD CONSTRAINT {Q("pk")} PRIMARY KEY ({Q("Id")})",
                addPrimaryKey, StringComparison.Ordinal);

            var addForeignKey = Generate(generator, new AddForeignKeyOperation
            {
                Name = "fk",
                Table = "t",
                Schema = "s",
                Columns = ["ParentId"],
                PrincipalTable = "p",
                PrincipalSchema = "s",
                PrincipalColumns = ["Id"],
                OnDelete = Microsoft.EntityFrameworkCore.Migrations.ReferentialAction.Cascade
            });
            Assert.Contains(
                $"ALTER TABLE {table} ADD CONSTRAINT {Q("fk")} FOREIGN KEY ({Q("ParentId")}) "
                + $"REFERENCES {Q("s")}.{Q("p")} ({Q("Id")}) ON DELETE CASCADE",
                addForeignKey,
                StringComparison.Ordinal);

            var addUnique = Generate(generator, new AddUniqueConstraintOperation
            {
                Name = "u",
                Table = "t",
                Schema = "s",
                Columns = ["Name"]
            });
            Assert.Contains($"ALTER TABLE {table} ADD CONSTRAINT {Q("u")} UNIQUE ({Q("Name")})",
                addUnique, StringComparison.Ordinal);

            var createIndex = Generate(generator, new CreateIndexOperation
            {
                Name = "ix",
                Table = "t",
                Schema = "s",
                Columns = ["Name"],
                IsUnique = true,
                Filter = $"{Q("Active")} = true"
            });
            Assert.Contains($"CREATE UNIQUE INDEX {Q("ix")} ON {table} ({Q("Name")})",
                createIndex, StringComparison.Ordinal);
            Assert.Contains($"WHERE {Q("Active")} = true", createIndex, StringComparison.Ordinal);

            var dropSchema = Generate(generator, new DropSchemaOperation { Name = "old" });
            Assert.Contains($"DROP SCHEMA {Q("old")}", dropSchema, StringComparison.Ordinal);
        }

        [Theory]
        [MemberData(nameof(Modes))]
        public void Migration_generator_covers_table_column_constraint_and_raw_sql_operations(
            OpenGaussCompatibilityMode mode)
        {
            using var context = new TestContext(mode, viaCallback: true);
            var generator = context.GetService<IMigrationsSqlGenerator>();
            var quote = mode == OpenGaussCompatibilityMode.B ? "`" : "\"";
            string Q(string identifier) => $"{quote}{identifier}{quote}";
            var table = $"{Q("s")}.{Q("t")}";

            var addColumn = Generate(generator, new AddColumnOperation
            {
                Name = "c",
                Table = "t",
                Schema = "s",
                ClrType = typeof(string),
                ColumnType = "character varying(20)",
                IsNullable = true
            });
            Assert.Contains($"ALTER TABLE {table} ADD {Q("c")} character varying(20) NULL",
                addColumn, StringComparison.Ordinal);

            var dropColumn = Generate(generator, new DropColumnOperation
            {
                Name = "c",
                Table = "t",
                Schema = "s"
            });
            Assert.Contains($"ALTER TABLE {table} DROP COLUMN {Q("c")}",
                dropColumn, StringComparison.Ordinal);

            var dropTable = Generate(generator, new DropTableOperation
            {
                Name = "t",
                Schema = "s"
            });
            Assert.Contains($"DROP TABLE {table}", dropTable, StringComparison.Ordinal);

            var dropUnique = Generate(generator, new DropUniqueConstraintOperation
            {
                Name = "u",
                Table = "t",
                Schema = "s"
            });
            Assert.Contains($"ALTER TABLE {table} DROP CONSTRAINT {Q("u")}",
                dropUnique, StringComparison.Ordinal);

            var dropPrimaryKey = Generate(generator, new DropPrimaryKeyOperation
            {
                Name = "pk",
                Table = "t",
                Schema = "s"
            });
            Assert.Contains($"ALTER TABLE {table} DROP CONSTRAINT {Q("pk")}",
                dropPrimaryKey, StringComparison.Ordinal);

            var dropForeignKey = Generate(generator, new DropForeignKeyOperation
            {
                Name = "fk",
                Table = "t",
                Schema = "s"
            });
            Assert.Contains($"ALTER TABLE {table} DROP CONSTRAINT {Q("fk")}",
                dropForeignKey, StringComparison.Ordinal);

            var rawSql = Generate(generator, new SqlOperation { Sql = "SELECT 1" });
            Assert.Contains("SELECT 1", rawSql, StringComparison.Ordinal);
        }

        [Theory]
        [MemberData(nameof(Modes))]
        public void Seed_data_operations_generate_insert_update_delete_sql(OpenGaussCompatibilityMode mode)
        {
            using var context = new TestContext(mode, viaCallback: true);
            var generator = context.GetService<IMigrationsSqlGenerator>();
            var quote = mode == OpenGaussCompatibilityMode.B ? "`" : "\"";
            string Q(string name) => $"{quote}{name}{quote}";

            var insert = new InsertDataOperation
            {
                Table = "Blogs",
                Columns = ["Id", "Name"],
                Values = new object?[,] { { 7, "seed" } }
            };
            var update = new UpdateDataOperation
            {
                Table = "Blogs",
                KeyColumns = ["Id"],
                KeyValues = new object?[,] { { 7 } },
                Columns = ["Name"],
                Values = new object?[,] { { "updated" } }
            };
            var delete = new DeleteDataOperation
            {
                Table = "Blogs",
                KeyColumns = ["Id"],
                KeyValues = new object?[,] { { 7 } }
            };

            var insertSql = string.Join("\n", generator.Generate([insert], context.Model).Select(c => c.CommandText));
            Assert.Contains($"INSERT INTO {Q("Blogs")}", insertSql, StringComparison.Ordinal);
            Assert.Contains(Q("Id"), insertSql, StringComparison.Ordinal);
            Assert.Contains("'seed'", insertSql, StringComparison.Ordinal);

            var updateSql = string.Join("\n", generator.Generate([update], context.Model).Select(c => c.CommandText));
            Assert.Contains($"UPDATE {Q("Blogs")}", updateSql, StringComparison.Ordinal);
            Assert.Contains("'updated'", updateSql, StringComparison.Ordinal);
            Assert.Contains("WHERE", updateSql, StringComparison.OrdinalIgnoreCase);

            var deleteSql = string.Join("\n", generator.Generate([delete], context.Model).Select(c => c.CommandText));
            Assert.Contains($"DELETE FROM {Q("Blogs")}", deleteSql, StringComparison.Ordinal);
            Assert.Contains("WHERE", deleteSql, StringComparison.OrdinalIgnoreCase);
        }

        private static string Generate(IMigrationsSqlGenerator generator, MigrationOperation operation)
            => string.Join("\n", generator.Generate([operation], null).Select(c => c.CommandText));
    }
}
